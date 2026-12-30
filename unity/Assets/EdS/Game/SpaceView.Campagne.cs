using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.29.0 (campagne des Vallons, défauts relevés sur les photos du jeu) : les pierres taillées de la carrière, des ruines et des ponts
    /// (<see cref="CutStones"/>) à la place de boîtes beiges, les éboulis des crêtes (<see cref="CragLooks"/>), la maison du berger en pierre du pays, le pied des
    /// failles vers l'Envers. Affichage seulement : aucun obstacle, aucune règle ne change.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static Material _cutStone, _cragStone;
        private bool _cragsAsked;

        /// <summary>La roche du catalogue (<see cref="StyleWorld.Rock"/>), teintée : une copie partagée par toutes les vues, jamais refaite.</summary>
        private static Material Tinted(ref Material cache, string name, (double R, double G, double B) tint)
        {
            if (cache != null) return cache;
            Material rock = StyleWorld.Rock(out _);
            cache = rock != null ? new Material(rock) { name = name } : ArenaView.MakeMaterial(Color.white);
            ArenaView.ApplyColor(cache, RockColor(tint));
            return cache;
        }

        private static Material CutStoneMaterial() => Tinted(ref _cutStone, "Pierre taillée (V3.29.0)", CutStones.Tint);

        private static Material CragMaterial() => Tinted(ref _cragStone, "Rochers des crêtes (V3.29.0)", CragLooks.Tint);

        /// <summary>Ajoute la forme <paramref name="shape"/>, posée en <paramref name="at"/>, à des listes de sommets communes.</summary>
        internal static void Append(StyleMesh shape, Vector3 at, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            int start = vertices.Count;
            foreach (StyleVector v in shape.Vertices) vertices.Add(at + new Vector3((float)v.X, (float)v.Y, (float)v.Z));
            foreach ((double u, double v) in shape.Uvs) uvs.Add(new Vector2((float)u, (float)v));
            foreach (int t in shape.Triangles) triangles.Add(start + t);
        }

        /// <summary>Le maillage Unity d'une forme de pierre (à rendre par qui le demande).</summary>
        internal static Mesh StoneMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.RecalculateUVDistributionMetrics();
            return mesh;
        }

        /// <summary>
        /// Dessine l'obstacle <paramref name="o"/> s'il est de pierre taillée (piles et blocs de la carrière, front de taille, murs des ruines, pierres de la mine
        /// et des ponts) ou si c'est la maison du berger ; faux sinon. Même emprise et même hauteur que ce qui était là ; posé sur son sol comme
        /// tout obstacle bâti (<see cref="Obstacle"/> le monte sur son replat).
        /// </summary>
        private bool CampagneObstacle(SpaceObstacle o, List<Vector3> points)
        {
            if (_envers || _cave || _treeMap == null) return false;
            if (!_cragsAsked)   // les rochers des crêtes se tirent pendant que le reste du décor se pose
            {
                _cragsAsked = true;
                if (ValleyReady(ValleyPiece.Cliff)) CragLayout(_treeMap.Whole, StyleWorld.Relief);
            }
            if (o.Id == ShepherdHouse) return ShepherdHouseLook(o, points);
            if (CutStones.KindOf(o.Id) == CutStoneKind.None) return false;
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            (int X, int Z) facing = TownModels.OwnFacing(o.Id, TownRules.FacingOf(o.Id, x0, z0, x1, z1, _roads, _doors));
            StyleMesh shape = CutStones.Shape(o.Id, x0, z0, x1, z1, facing);
            if (shape.Triangles.Count == 0) return false;
            GameObject go = Shape(o.Id + " (pierre taillée)", shape, CutStoneMaterial());
            _occluders.Add(new Occluder { Transform = go.transform, Renderer = go.GetComponent<Renderer>(), Lower = true, Min = new Vector3(x0, 0f, z0),
                Max = new Vector3(x1, (float)CutStones.HeightOf(o.Id), z1) });
            if (CutStones.KindOf(o.Id) == CutStoneKind.Face) _quarryFront = (x0, z0, x1, z1, facing);   // ses outils et sa chèvre (QuarryDecor)
            return true;
        }

        /// <summary>Le tas d'éclats de la carrière (un disque presque blanc), en vraies pierrailles, à la place du modèle ; faux pour un autre décor.</summary>
        private bool QuarrySpoil(DecorSpot spot)
        {
            if (spot.Piece == null || !spot.Piece.Contains("tas_eclats")) return false;
            float x = (float)spot.X, z = (float)spot.Z;
            GameObject go = Shape("Tas d'éclats (carrière)", CutStones.Spoil(spot.Piece, 1.5), CutStoneMaterial());
            go.transform.position = new Vector3(x, Ground(x, z, 1.2f), z);
            AddModelOccluders(go);
            return true;
        }

        // --- Crêtes ---------------------------------------------------------------------------------------------------------------------------------------

        private static System.Threading.Tasks.Task<IReadOnlyList<CragStone>> _crags;
        private static GroundRelief _cragRelief;
        private static string _cragKey;
        private static DeviceTier _cragTier;

        /// <summary>
        /// Les rochers d'éboulis de l'aire entière sur son relief, tirés une fois sur un fil de calcul (la zone et les cases lisent la même liste) : refaits
        /// seulement si le sol des crêtes change (<see cref="CragLooks.GroundKey"/>), pas quand un pont s'ouvre ailleurs.
        /// </summary>
        private static System.Threading.Tasks.Task<IReadOnlyList<CragStone>> CragLayout(AdventureMap whole, GroundRelief relief)
        {
            DeviceTier tier = DeviceQuality.Tier;
            if (_crags != null && ReferenceEquals(_cragRelief, relief) && !relief.IsFlat && _cragTier == tier) return _crags;   // un relief n'est qu'à une aire
            string key = CragLooks.GroundKey(whole, relief);
            if (_crags == null || _cragKey != key || _cragTier != tier) _crags = System.Threading.Tasks.Task.Run(() => CragLooks.Layout(whole, tier, relief));
            _cragRelief = relief;
            _cragKey = key;
            _cragTier = tier;
            return _crags;
        }

        /// <summary>Ombres des éboulis : aucune sans ombres de décor (téléphone) ; les pierrailles n'en ont pas non plus sur un PC modeste.</summary>
        private static bool CragShadow(bool tall)
        {
            DeviceTier tier = DeviceQuality.Tier;
            return StreamingProfile.For(tier).DetailShadows && (tall || !PerfRules.Reduced(tier));
        }

        /// <summary>
        /// Les éboulis des crêtes sous la fenêtre de la zone, chaque rocher sur son sol : les pierrailles en un dessin ; les grands rochers, tronçon par tronçon
        /// (<see cref="CragLooks.Groups"/>), inscrits parmi ce qui s'efface entre la caméra et le héros. Rien sans les pans du kit.
        /// </summary>
        private void CragDecor(AdventureMap map)
        {
            if (_envers || _cave || map == null || !ValleyReady(ValleyPiece.Cliff)) return;
            System.Func<double, double, double> height = null;
            if (StyleWorld.HasRelief) height = (x, z) => StyleWorld.StandHeight((float)x, (float)z);
            foreach ((bool tall, IReadOnlyList<CragStone> stones) in CragLooks.Groups(CragLooks.ForZone(CragLayout(map.Whole, StyleWorld.Relief).Result, ValleyWindow())))
            {
                StyleMesh shape = CragLooks.Shape(stones, height);
                if (shape.Triangles.Count == 0) continue;
                GameObject go = Shape(tall ? "Grands rochers (" + stones[0].Id + ")" : "Pierrailles des crêtes", shape, CragMaterial());
                if (!CragShadow(tall)) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (tall) AddModelOccluders(go);
            }
        }

        /// <summary>
        /// Les éboulis des crêtes d'une case, hors de la fenêtre de la zone, donnés à <paramref name="add"/> (sommets, triangles, matière, ombre, textures) : un seul
        /// dessin, deux si les pierrailles n'ont pas d'ombre. La caméra n'y passe pas : rien à effacer.
        /// </summary>
        internal static void CragCell(AdventureMap whole, GroundRelief relief, CellDecorSet set, (double, double, double, double)? hole,
            System.Action<List<Vector3>, List<int>, Material, bool, List<Vector2>> add)
        {
            if (whole == null || whole.Envers || !ValleyReady(ValleyPiece.Cliff)) return;
            List<CragStone> stones = CragLooks.ForCell(CragLayout(whole, relief).Result, set.MinX, set.MinZ, set.MaxX, set.MaxZ, hole).ToList();
            if (CragShadow(true) == CragShadow(false)) CragMesh(stones, relief, CragShadow(true), add);
            else
            {
                CragMesh(stones.Where(s => s.Height >= CragLooks.TallStone), relief, CragShadow(true), add);
                CragMesh(stones.Where(s => s.Height < CragLooks.TallStone), relief, CragShadow(false), add);
            }
        }

        private static void CragMesh(IEnumerable<CragStone> stones, GroundRelief relief, bool shadow, System.Action<List<Vector3>, List<int>, Material, bool, List<Vector2>> add)
        {
            StyleMesh shape = CragLooks.Shape(stones, (x, z) => relief.Height(x, z));
            if (shape.Triangles.Count == 0) return;
            var vertices = new List<Vector3>(shape.Vertices.Count);
            var uvs = new List<Vector2>(shape.Vertices.Count);
            var triangles = new List<int>(shape.Triangles.Count);
            Append(shape, Vector3.zero, vertices, uvs, triangles);
            add(vertices, triangles, CragMaterial(), shadow, uvs);
        }

        // --- Maison du berger ------------------------------------------------------------------------------------------------------------------------------

        private const string ShepherdHouse = "maison_du_berger_bergers";

        /// <summary>
        /// La maison du berger, au-dessus de la bergerie : elle avait un pavillon de ville du catalogue (colombages en façade, pignons d'un enduit uni, et un
        /// soubassement peint en noir qui se lisait comme un vide sous la maison). Elle prend la maison de pierre et de lauzes du refuge du col : des
        /// murs de pierre jusqu'au sol, un peu enfoncés. Faux sans ce modèle.
        /// </summary>
        private bool ShepherdHouseLook(SpaceObstacle o, List<Vector3> points)
        {
            if (!FortMineReady(FortMinePiece.Refuge)) return false;
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            (int X, int Z) facing = FortMineLooks.DoorSide(FortMineLooks.RefugeModel, x0, z0, x1, z1, _roads);
            FortMineProp house = FortMineLooks.Fitted(o.Id, FortMinePiece.Refuge, FortMineLooks.RefugeModel, x0, z0, x1, z1, facing, 0.08);
            if (FortMinePlace(house) == null) return false;
            DoorLantern(TownRules.BuildingFor(o.Id), o.Id, x0, z0, x1, z1, facing);
            _draped = true;   // posée sur son sol : pas de relèvement d'ensemble (Obstacle)
            return true;
        }

        // --- Failles vers l'Envers -------------------------------------------------------------------------------------------------------------------------

        private static Material _riftFoot;

        /// <summary>
        /// La fente du modèle, entre ses deux piliers, telle qu'elle est une fois posée (mesurée dans le fichier, rétréci de 0,72 en largeur et 0,48 en épaisseur) :
        /// son haut penche vers +x et vers +z (degrés), son milieu est décalé (m). Une lame de chaque côté du voile qui la ferme, à <see cref="RiftOff"/> m.
        /// </summary>
        private const float RiftSlant = 5.4f, RiftTip = 3.8f, RiftShift = 0.03f, RiftOff = 0.07f;

        /// <summary>
        /// Le pied d'une faille vers l'Envers, à la surface : le modèle, seul dans l'herbe, se lisait comme un poteau noir et violet. Des dalles noires soulevées
        /// tout autour (la terre s'est ouverte) et, dans la fente même, la déchirure des failles du Seuil (« EdS/Faille » : bords irréguliers, fondus). La porte (sa place, son cercle) ne change pas.
        /// </summary>
        private void RiftFoot(MapDoor door)
        {
            if (_envers || _cave) return;
            float x = (float)door.X, z = (float)door.Z, ground = Ground(x, z, 0.4f);
            GameObject slabs = Shape(door.Id + " (dalles soulevées)", RiftSlabs(door.Id), Tinted(ref _riftFoot, "Roche de la faille (V3.29.0)", (0.13, 0.12, 0.16)));
            slabs.transform.position = new Vector3(x, ground, z);
            Material tear = WorldEventsView.NewTear(StyleRules.Variant(door.Id, 1000) / 37f, false);
            if (tear == null) return;
            Own(tear);
            tear.SetFloat(WorldEventsView.OpeningId, 0.8f);
            tear.SetFloat(WorldEventsView.IntensityId, 0.75f);
            for (int side = -1; side <= 1; side += 2)
            {
                Transform quad = WorldEventsView.TearQuad(door.Id + " (lumière)", _root.transform, tear);
                quad.position = new Vector3(x - RiftShift, ground + 2.45f, z + RiftShift + RiftOff * side);
                quad.rotation = Quaternion.Euler(RiftTip, 0f, -RiftSlant);
                quad.localScale = new Vector3(1.5f, 4.9f, 1f);   // ouverte de 25 cm : les piliers cachent ce qui dépasse
            }
        }

        /// <summary>Treize dalles et pierres autour de (0, 0, 0), penchées vers le dehors, à hauteur de genou au plus : on passe entre elles.</summary>
        private static StyleMesh RiftSlabs(string id)
        {
            var mesh = new StyleMesh();
            var dice = new StoneDice(id + "/pied");
            for (int i = 0; i < 13; i++)
            {
                double a = i * 2.39996 + dice.Range(-0.25, 0.25), d = 0.75 + 1.35 * i / 13.0, r = dice.Range(0.2, 0.42) * (1.15 - 0.3 * i / 13.0);
                var at = new StyleVector(System.Math.Cos(a) * d * 1.35, 0, System.Math.Sin(a) * d);
                StoneShapes.Boulder(mesh, dice, at, r * 1.25, r * 0.7, r * dice.Range(0.7, 1.3), -a * 180 / System.Math.PI, 0.12, 1.2);
            }
            return mesh;
        }
    }
}
