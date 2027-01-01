using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Chantier V2.46 (grotte derrière la cascade) : décor d'un dessous. Sol de roche, parois, stalagmites, pilier, bassin, cristaux,
    /// éboulis et coffre d'après les obstacles (<see cref="CaveLooks.PieceFor"/>), rideau d'eau sur la porte qui mène dehors ; pénombre
    /// (<see cref="StyleWorld.SetCave"/>) : ni ciel, ni soleil, ni pluie, ni neige, ni glace. Les modèles du kit de grotte sont pris dans
    /// <c>Resources/Grotte/&lt;nom&gt;</c> (<see cref="CaveLooks.Models"/>) ; en repli (modèle absent), des
    /// formes simples les remplacent.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static readonly Dictionary<string, GameObject> CaveModels = new Dictionary<string, GameObject>();

        /// <summary>
        /// V2.63 (mémoire du PC modeste) : oublie les modèles des dessous gardés en cache (grotte, crypte, mine), à chaque changement de
        /// zone : sinon, gardés pour toute la partie, ils empêchent Unity de rendre leur mémoire (maillages, textures). Le prochain dessous
        /// les recharge.
        /// </summary>
        internal static void ForgetZoneModels()
        {
            CaveModels.Clear();
            CryptModels.Clear();
            MineModels.Clear();
            ForgetFortMine();   // V3.15.6 : pièces prêtes, bornes et mise en place du kit de la mine et du fort
            GearLook.KitModels.Clear();   // V3.15.3 : le kit du héros aussi (CI de la PR #354 : garde de V263PcModesteTests)
            ForgetCoteaux();   // V3.15.5 : ce qui dépend des modèles du kit des coteaux et des collines
            ForgetValley();   // V3.15.8 : de même pour le kit de la vallée et de la forêt (pièces prêtes, bornes, mise en place, avertissements)
            HomeOwnModels.Clear();   // V3.24.10 : les modèles propres aux meubles de la maison
            WaterfallFlow.ForgetSculpture();   // V3.23.17 : la cascade de glace sculptée
        }

        /// <summary>
        /// V2.87 (essai joué du 1er décembre 2026, défaut 12 : rocher de la grotte de la cascade blanc, sans texture) : un modèle d'un kit des
        /// dessous dont aucune matière n'a de texture n'a pas encore reçu ses matières (menu « Préparer l'essai de style » pas refait depuis
        /// son arrivée) : il serait blanc. Il est écarté (null), et la forme de remplacement, de la couleur de la roche, le remplace ; un
        /// avertissement le dit une fois par modèle.
        /// </summary>
        internal static GameObject Dressed(GameObject model)
        {
            if (model == null) return null;
            if (Wears(model)) return model;
            Debug.LogWarning("Modèle « " + model.name + " » sans texture (matières pas encore posées : relancer « Préparer l'essai de style ») : forme de remplacement.");
            return null;
        }

        /// <summary>
        /// La règle de <see cref="Dressed"/>, sans avertissement : le modèle a-t-il reçu ses matières (une texture, ou une couleur unie qui
        /// n'est pas blanche) ? V3.23.19 : l'éditeur s'en sert avant de construire le jeu (<c>EdsStyle.PrepareForBuild</c>) pour préparer ce
        /// que le jeu écarterait.
        /// </summary>
        public static bool Wears(GameObject model)
        {
            if (model == null) return false;
            // Relecture indépendante de la PR #301 : n'importe quelle texture compte (Shader Graph, autres noms), et une matière de couleur
            // unie (pas blanche) aussi : seul un modèle tout blanc et sans texture est écarté.
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    foreach (string t in m.GetTexturePropertyNames() ?? new string[0])
                        if (m.GetTexture(t) != null) return true;
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    if (c.r < 0.95f || c.g < 0.95f || c.b < 0.95f) return true;
                }
            return false;
        }

        /// <summary>Le modèle du kit nommé <paramref name="name"/>, ou null (cherché une seule fois).</summary>
        private static GameObject CaveModel(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            GameObject found;
            if (!CaveModels.TryGetValue(name, out found))
            {
                found = Dressed(Resources.Load<GameObject>(CaveLooks.Folder + name));
                CaveModels[name] = found;
            }
            return found;
        }

        /// <summary>Construit la grotte de <paramref name="map"/> (un dessous).</summary>
        /// <remarks>V3.05 (8e partie) (essai du 7 décembre 2026 : 0,3 à 0,35 s d'une image pour les égouts et les galeries) : par morceaux.</remarks>
        private IEnumerable<bool> Cave(CombatSpace space, AdventureMap map)
        {
            _cave = true;
            _mine = MineLooks.IsMine(space.Obstacles);   // V2.47.2 : la mine de la carrière (pièces du kit de mine)
            _crypt = CryptLooks.IsCrypt(space.Obstacles);   // V2.48.2 : les cryptes de l'abbaye et de la chapelle
            _cryptRoom = _crypt && map != null && map.Places.Count > 0 ? map.Places[0].Id : null;   // V3.23.27 : meubles du lot C de la crypte de la chapelle
            _sewer = SewerLooks.IsSewer(space.Obstacles);   // V2.49.2 : les égouts du Bourg
            _gallery = GalleryLooks.IsGallery(space.Obstacles);   // V2.50b : les galeries sous les pierres du Seuil
            _drowned = DrownedLooks.IsDrowned(space.Obstacles);   // V2.50.1b : les grottes noyées du lac
            if (!Concealed) StyleWorld.SetCave(true);   // V3.05 (8e partie) : caché, à la place du décor montré (Reassert)
            foreach (bool step in Shell(space, map)) yield return step;   // V3.28.0 : murs, voûte et sol ; sans eux, la boîte qui suit
            float minX = Raw(space.Min.X.Raw), minZ = Raw(space.Min.Z.Raw), maxX = Raw(space.Max.X.Raw), maxZ = Raw(space.Max.Z.Raw);
            Material rock = Built(StyleSurface.Stone, new Color(0.3f, 0.29f, 0.28f), out float rockTile);
            Material dark = Tinted(rock, new Color(0.55f, 0.55f, 0.6f), "roche sombre");
            Material crystal = _caveCrystal = ArenaView.MakeMaterial(new Color(0.45f, 0.75f, 0.95f));
            Material wood = Built(StyleSurface.Wood, new Color(0.4f, 0.28f, 0.18f), out float woodTile);

            // Sol de roche, un peu plus grand que l'aire ; tout autour, la roche monte (on ne voit jamais le vide).
            // V2.50b (relecture indépendante des PR #256 et #258) : dans les galeries, le sol est découpé autour du gouffre, qui reste un creux.
            if (_shell != null) { }   // V3.28.0 : l'enveloppe est posée
            else if (_gallery)
            {
                int piece = 0;
                foreach (var f in GalleryLooks.FloorPieces(minX - 2f, minZ - 2f, maxX + 2f, maxZ + 2f, GalleryLooks.ChasmHoles(space.Obstacles)))
                    Box("Sol de la grotte (" + (++piece) + ")", new Vector3((float)(f.MinX + f.MaxX) / 2f, -0.05f, (float)(f.MinZ + f.MaxZ) / 2f),
                        new Vector3((float)(f.MaxX - f.MinX), 0.1f, (float)(f.MaxZ - f.MinZ)), dark, rockTile);
            }
            else
                Box("Sol de la grotte", new Vector3((minX + maxX) / 2f, -0.05f, (minZ + maxZ) / 2f), new Vector3(maxX - minX + 4f, 0.1f, maxZ - minZ + 4f), dark, rockTile);
            float h = (float)CaveLooks.WallHeight;
            if (_shell == null)
            {
            RockWall("Roche ouest", new Vector3(minX - 1f, h / 2f, (minZ + maxZ) / 2f), new Vector3(2f, h, maxZ - minZ + 4f), rock, rockTile);
            RockWall("Roche est", new Vector3(maxX + 1f, h / 2f, (minZ + maxZ) / 2f), new Vector3(2f, h, maxZ - minZ + 4f), rock, rockTile);
            RockWall("Roche nord", new Vector3((minX + maxX) / 2f, h / 2f, maxZ + 1f), new Vector3(maxX - minX + 4f, h, 2f), rock, rockTile);
            RockWall("Roche sud", new Vector3((minX + maxX) / 2f, h / 2f, minZ - 1f), new Vector3(maxX - minX + 4f, h, 2f), rock, rockTile);
            }
            FrameProbe.Lap("zone : grotte, sol et parois");
            yield return true;

            var caveSlice = System.Diagnostics.Stopwatch.StartNew();
            foreach (SpaceObstacle o in space.Obstacles)
            {
                if (caveSlice.Elapsed.TotalMilliseconds >= SliceMs)
                {
                    FrameProbe.Lap("zone : grotte (morceau)");
                    yield return true;
                    caveSlice.Restart();
                }
                if (_shell != null && _shell.Draws(o.Id))   // V3.28.0 : paroi, pilier ou gouffre, déjà dans l'enveloppe ; la lueur du gouffre reste pour les objets
                {
                    if (GalleryLooks.PieceFor(o.Id) == GalleryPiece.Chasm) ChasmGlow(o);
                    continue;
                }
                CavePiece piece = CaveLooks.PieceFor(o.Id);
                if (piece == CavePiece.None && GalleryObstacle(o, rock, rockTile)) continue;   // V2.50b : pièces des galeries cristallines
                if (piece == CavePiece.None && DrownedObstacle(o, rock, rockTile, wood, woodTile)) continue;   // V2.50.1b : pièces des grottes noyées
                if (piece == CavePiece.None && SewerObstacle(o, rock, rockTile, wood, woodTile)) continue;   // V2.49.2 : pièces des égouts
                if (piece == CavePiece.None && CryptObstacle(o, rock, rockTile, wood, woodTile)) continue;   // V2.48.2 : pièces des cryptes
                if (piece == CavePiece.None && MineObstacle(o, rock, rockTile, wood, woodTile)) continue;   // V2.47.2 : pièces de la mine
                var points = o.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList();
                float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
                // Le bassin garde son eau, avec ou sans le modèle de sa margelle.
                if (piece == CavePiece.Pool) _waters.Add(DungeonWater(o.Id, CaveLooks.ModelFor(piece), points, false));   // V3.28.1
                if (Bedded(o.Id)) continue;   // V3.28.1 : dans le creux de l'enveloppe, sans margelle
                if (CaveProp(piece, o.Id, x0, z0, x1, z1)) continue;
                // Formes de remplacement (repli sans le modèle du kit).
                switch (piece)
                {
                    case CavePiece.Pool:
                        break;
                    case CavePiece.Crystals:
                        Prism(o.Id, points, (float)CaveLooks.HeightOf(piece), crystal, false, 1f);
                        CaveGlow(o.Id, (x0 + x1) / 2f, (z0 + z1) / 2f, new Color(0.5f, 0.8f, 1f), 1.2f, 5f);
                        break;
                    case CavePiece.Chest:
                        Prism(o.Id, points, (float)CaveLooks.HeightOf(piece), wood, false, woodTile);
                        break;
                    case CavePiece.Stalagmite:
                        StalagmiteShape(o.Id, (x0 + x1) / 2f, (z0 + z1) / 2f, Mathf.Max(x1 - x0, z1 - z0) / 2f, rock);
                        break;
                    default:
                        Prism(o.Id, points, (float)CaveLooks.HeightOf(piece), rock, piece == CavePiece.Wall || piece == CavePiece.Pillar, rockTile);
                        break;
                }
            }

            if (_mine) MineBridges(space, wood, woodTile);   // V2.47.2 : passerelles sur la rivière souterraine
            if (_crypt && _shell == null) CryptArches(space, rock, rockTile);   // V2.48.2 : voûtes des passages entre deux grilles
            if (_sewer) SewerBridgesAndArches(space, rock, rockTile, wood, woodTile);   // V2.49.2 : passerelles du canal, voûtes
            if (_gallery) GalleryBridges(space, rock, rockTile);   // V2.50b : ponts de pierre sur le gouffre
            if (_shell == null)
                if (_drowned) DrownedStalactites(space, rock, rockTile);   // V2.50.1b : stalactites au plafond des grottes noyées
            FrameProbe.Lap("zone : grotte, pièces");
            yield return true;

            // Le rideau d'eau, vu de dedans, sur les portes qui mènent dehors, tourné vers la grotte ; le jour du dehors passe à travers.
            foreach (MapDoor door in map.Doors)
            {
                // V2.50b : dans les galeries, ni rideau d'eau : le jour des pierres levées et la faille.
                if (_gallery)
                {
                    GalleryDoor(door, minX, minZ, maxX, maxZ);
                    continue;
                }
                // V2.50.1b : dans les grottes noyées, ni rideau d'eau : le jour du marais et les passages noyés.
                if (_drowned)
                {
                    DrownedDoor(door, minX, minZ, maxX, maxZ, rock, rockTile);
                    continue;
                }
                // V2.49.2 : dans les égouts, ni rideau d'eau : le jour du Bourg et l'échelle.
                if (_sewer)
                {
                    SewerDoor(door, minX, minZ, maxX, maxZ, wood, woodTile);
                    continue;
                }
                // V2.48.2 : dans une crypte, ni rideau d'eau : l'escalier de crypte (et le jour de la nef sur la porte du dehors).
                if (_crypt)
                {
                    CryptDoor(door, minX, minZ, maxX, maxZ, rock, rockTile);
                    continue;
                }
                // V2.47.2 : dans la mine, ni rideau d'eau : le jour de la bouche, l'ascenseur, les échelles.
                if (_mine)
                {
                    MineDoor(door, minX, minZ, maxX, maxZ, wood, woodTile);
                    continue;
                }
                if (!door.Outside) continue;
                var facing = CaveLooks.CurtainFacing(door.X, door.Z, minX, minZ, maxX, maxZ);
                Vector3 at = new Vector3((float)door.X, 0f, (float)door.Z);
                Vector3 outward = new Vector3((float)facing.OutX, 0f, (float)facing.OutZ);
                Quaternion turn = Quaternion.Euler(0f, (float)facing.Yaw, 0f);
                // V3.28.2 : avec l'enveloppe, un voile d'eau au travers duquel on voit sa bouche ; le modèle, éclairé de tout près par le jour, était un mur blanc.
                GameObject veil = _shell != null ? DungeonMood.Curtain(_root.transform, at + outward * 0.8f, -outward, "Rideau d'eau (" + door.Id + ")") : null;
                GameObject model = veil == null ? CaveModel(CaveLooks.CurtainModel) : null;
                if (veil != null) _curtainWater.Add(veil);
                else if (model != null)
                {
                    GameObject copy = Object.Instantiate(model, _root.transform, false);
                    copy.name = "Rideau d'eau (" + door.Id + ")";
                    foreach (Collider c in copy.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                    copy.transform.rotation = turn;
                    copy.transform.position = at + outward * 0.8f;
                    _curtainWater.Add(copy);   // V3.23.15 : caché quand la chute est gelée
                }
                else
                {
                    GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sheet.name = "Rideau d'eau (" + door.Id + ")";
                    Object.Destroy(sheet.GetComponent<Collider>());
                    sheet.transform.SetParent(_root.transform, false);
                    sheet.transform.rotation = turn;
                    sheet.transform.position = at + outward * 0.9f + new Vector3(0f, h / 2f, 0f);
                    sheet.transform.localScale = new Vector3(5f, h, 0.15f);
                    sheet.GetComponent<Renderer>().sharedMaterial = _water;
                    _waters.Add(sheet);
                    _curtainWater.Add(sheet);   // V3.23.15
                }
                // V3.23.15 (essai du 17 décembre 2026) : le même rideau, pris par la glace (montré quand la chute du dehors est gelée).
                Waterfall frozen = FrozenFallLooks.CaveCurtain(door.Id, door.X, door.Z, facing.OutX, facing.OutZ, h);
                GameObject ice = WaterfallFlow.Pose(_root.transform, "Rideau de glace (" + door.Id + ")", out Mesh iceMesh);
                WaterfallFlow.Fill(iceMesh, FrozenFallLooks.Mesh(frozen, WaterfallLooks.Segments(DeviceQuality.Tier), FrozenFallLooks.Columns(DeviceQuality.Tier), 1.0, false), 0f);
                _meshes.Add(iceMesh);   // détruit avec le décor
                ice.SetActive(false);
                _curtainIce.Add(ice);
                _curtainFrozen = -1;
                Vector3 glow = at - outward * 1.5f;
                _curtains.Add(CaveGlow("Jour du rideau (" + door.Id + ")", glow.x, glow.z, new Color(0.75f, 0.85f, 1f), 0f, (float)CaveLooks.CurtainReach));
            }
        }

        /// <summary>
        /// Revue Codex de la PR #245 : mur de roche du pourtour (6 m), enregistré comme occulteur (fondu ou coupé comme les autres murs
        /// quand il cache le personnage), à la différence de <see cref="Box"/>.
        /// </summary>
        private GameObject RockWall(string name, Vector3 center, Vector3 size, Material material, float tile)
        {
            float y = center.y - size.y / 2f, hx = size.x / 2f, hz = size.z / 2f;
            var points = new List<Vector3>
            {
                new Vector3(center.x - hx, y, center.z - hz), new Vector3(center.x + hx, y, center.z - hz),
                new Vector3(center.x + hx, y, center.z + hz), new Vector3(center.x - hx, y, center.z + hz),
            };
            return Prism(name, points, size.y, material, true, tile);
        }

        /// <summary>Le modèle du kit pour cette pièce, posé dans l'emprise de l'obstacle ; faux sans lui.</summary>
        private bool CaveProp(CavePiece piece, string id, float x0, float z0, float x1, float z1)
        {
            GameObject model = CaveModel(CaveLooks.ModelFor(piece));
            if (model == null) return false;
            var look = new GameObject(id + " (" + model.name + ")");
            GameObject copy = Object.Instantiate(model, look.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            look.transform.SetParent(_root.transform, false);
            if (StyleLook.VisibleBounds(look, out Bounds b) && b.size.x > 0.01f && b.size.z > 0.01f)
            {
                // Étiré à l'emprise de l'obstacle (le modèle remplit son rocher), hauteur gardée en proportion du plus grand côté.
                float sx = (x1 - x0) / b.size.x, sz = (z1 - z0) / b.size.z;
                float sy = Mathf.Max(sx, sz);
                look.transform.localScale = new Vector3(sx, sy, sz);
                StyleLook.VisibleBounds(look, out b);
                look.transform.position += new Vector3((x0 + x1) / 2f - b.center.x, -b.min.y, (z0 + z1) / 2f - b.center.z);
            }
            KitLook(look, model.name);   // V3.28.1
            if (piece == CavePiece.Wall || piece == CavePiece.Pillar) AddModelOccluders(look);
            if (piece == CavePiece.Crystals) CaveGlow(id, (x0 + x1) / 2f, (z0 + z1) / 2f, new Color(0.5f, 0.8f, 1f), 1.2f, 5f);
            return true;
        }

        /// <summary>Stalagmite de remplacement : trois cônes de roche (cylindres effilés) de hauteurs différentes.</summary>
        private void StalagmiteShape(string id, float x, float z, float radius, Material rock)
        {
            float top = (float)CaveLooks.HeightOf(CavePiece.Stalagmite);
            for (int i = 0; i < 3; i++)
            {
                float k = 1f - 0.25f * i;
                GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = id + " " + (i + 1);
                Object.Destroy(cone.GetComponent<Collider>());
                cone.transform.SetParent(_root.transform, false);
                float dx = i == 0 ? 0f : (i == 1 ? 0.35f : -0.3f) * radius, dz = i == 2 ? 0.3f * radius : -0.2f * radius;
                cone.transform.position = new Vector3(x + dx, top * k / 2f, z + dz);
                cone.transform.localScale = new Vector3(radius * k, top * k / 2f, radius * k);
                cone.GetComponent<Renderer>().sharedMaterial = rock;
            }
        }

        /// <summary>V3.28.0 : la lueur d'un gouffre dont l'enveloppe fait le creux.</summary>
        private void ChasmGlow(SpaceObstacle o)
        {
            var glow = GalleryLooks.GlowOf(GalleryPiece.Chasm);
            CaveGlow(o.Id, (float)(o.Points.Average(p => (double)Raw(p.X.Raw))), (float)(o.Points.Average(p => (double)Raw(p.Z.Raw))), GalleryGlowColor, (float)glow.Intensity, (float)glow.Range);
        }

        /// <summary>Lumière ponctuelle de la grotte (cristaux, jour du rideau d'eau).</summary>
        private Light CaveGlow(string name, float x, float z, Color color, float intensity, float range)
        {
            var go = new GameObject("Lumière " + name);
            go.transform.SetParent(_root.transform, false);
            go.transform.position = new Vector3(x, 2.2f, z);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            if (_shell != null) light.cullingMask = ~(1 << DungeonSkin.Layer);   // V3.28.0 : cette lumière est déjà cuite dans l'enveloppe
            return light;
        }

        /// <summary>
        /// Chantier V2.46 : le jour qui passe par le rideau d'eau suit la lumière du dehors (nuit : éteint). <paramref name="daylight"/> de
        /// 0 à 1 ; appelé à chaque image par le jeu.
        /// </summary>
        private void CaveDaylight(float daylight)
        {
            if (!_cave) return;
            if (_shell != null) DungeonSkin.Show(daylight);   // V3.28.0
            foreach (Light light in _curtains)
                if (light != null) light.intensity = 2.2f * (float)CaveLooks.CurtainLight(0, daylight);
            // V3.23.15 : le rideau d'eau de la grotte de la cascade gèle avec la chute du dehors (même à l'abri : SeasonView.OutsideIce).
            int frozen = FrozenFallLooks.CurtainShown(SeasonView.OutsideIce) ? 1 : 0;
            if (frozen == _curtainFrozen) return;
            _curtainFrozen = frozen;
            foreach (GameObject water in _curtainWater)
                if (water != null) water.SetActive(frozen == 0);
            foreach (GameObject ice in _curtainIce)
                if (ice != null) ice.SetActive(frozen == 1);
        }

        private readonly List<GameObject> _curtainWater = new List<GameObject>(), _curtainIce = new List<GameObject>();
        private int _curtainFrozen = -1;

        private bool _cave;
        private Material _caveCrystal;
        private readonly List<Light> _curtains = new List<Light>();
    }
}
