using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.30.2 : le Bourg d'Aube fortifié habillé des modèles de l'atelier (<see cref="BourgModels"/>) : palissade en modules, tours,
    /// portes ouvertes, ronde couverte aux portes, tours de guet. Un obstacle n'est habillé que si toutes ses pièces sont au catalogue
    /// (<see cref="StyleCatalog.OwnDecorPiece"/>) ; sinon la forme faite par le code reste. Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>Habillage du Bourg calculé sur les obstacles de l'espace (vide hors du Bourg).</summary>
        private BourgDress _bourg = BourgDress.Empty;

        /// <summary>Marge (m) autour de la fenêtre dans laquelle les pièces du Bourg sont posées.</summary>
        private const float BourgMargin = 40f;

        /// <summary>V2.30.2 : l'obstacle <paramref name="id"/> est-il habillé par des modèles du Bourg tous présents au catalogue ?</summary>
        private bool BourgCovers(string id)
        {
            if (_bourg == null || !_bourg.Needs.TryGetValue(id, out System.Collections.Generic.IReadOnlyList<string> needs)) return false;
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return false;
            bool all = true;
            foreach (string piece in needs)
                if (catalog.OwnDecorPiece(piece) == null) all = false;
            if (all) return true;
            // Kit du Bourg (25 novembre 2026) : une maison du kit absente laisse l'ancienne maison type de l'atelier.
            return _bourg.Fallbacks.TryGetValue(id, out string old) && catalog.OwnDecorPiece(old) != null;
        }

        /// <summary>V2.59 : pièces du Bourg retenues au chargement, posées ensuite par lots (<see cref="BourgStep"/>).</summary>
        private readonly System.Collections.Generic.List<(BourgPiece Piece, GameObject Prefab)> _bourgPending = new System.Collections.Generic.List<(BourgPiece, GameObject)>();

        /// <summary>V2.59 : ordre de pose des pièces en attente (<see cref="BourgBuild.Order"/>), calculé à la première image ; rang suivant.</summary>
        private int[] _bourgOrder;

        /// <summary>V3.16 : bâtiments à moins de <see cref="BourgBuild.WarmMeters"/> de la caméra au calcul de l'ordre (posés en premier).</summary>
        private int _bourgNearTall;

        /// <summary>V3.16 : pièces en attente qui sont des bâtiments proches (rang dans <see cref="_bourgPending"/>).</summary>
        private bool[] _bourgNearFlags;
        private int _bourgNext;
        private readonly System.Diagnostics.Stopwatch _bourgWatch = new System.Diagnostics.Stopwatch();

        /// <summary>V2.59 : sonde de reflets de la rivière (reprise une fois le Bourg entier posé, pour qu'elle le voie comme avant).</summary>
        private ReflectionProbe _reflections;

        /// <summary>V2.92 : la place du marché a-t-elle des dalles (sinon, ni emprise ni place pavée) ?</summary>
        private bool _hasSquare;

        /// <summary>
        /// V2.71 : emprise de la place pavée du Bourg (3 m autour de chaque dalle) ; faux sans place, sans catalogue ou sans Bourg. V3.05
        /// (3e partie) : partagée avec <see cref="PrepareGrass"/>.
        /// </summary>
        private static (bool Square, (double X0, double Z0, double X1, double Z1) Bounds) SquareOf(BourgDress bourg)
        {
            var bounds = (X0: double.MaxValue, Z0: double.MaxValue, X1: double.MinValue, Z1: double.MinValue);
            if (StyleCatalog.Loaded == null || bourg == null || bourg.Pieces.Count == 0) return (false, bounds);
            bool square = false;
            foreach (BourgPiece q in bourg.Pieces)
            {
                if (q.Piece != BourgModels.Paving) continue;
                square = true;
                bounds = (System.Math.Min(bounds.X0, q.X - 3), System.Math.Min(bounds.Z0, q.Z - 3), System.Math.Max(bounds.X1, q.X + 3), System.Math.Max(bounds.Z1, q.Z + 3));
            }
            return (square, bounds);
        }

        /// <summary>V2.71 : emprise des dalles de la place (X0, Z0, X1, Z1) : ni herbe ni plante n'y poussent.</summary>
        private (double X0, double Z0, double X1, double Z1) _squareBounds;

        /// <summary>
        /// V2.86 (essai du 1er décembre 2026 : touffes d'herbe et fougères au milieu des dalles de la place du marché) : le point est sur la
        /// place pavée du Bourg (à <paramref name="margin"/> m près) ; ni herbe ni plante n'y poussent.
        /// </summary>
        private bool OnSquare(float x, float z, float margin) =>
            _hasSquare && x >= _squareBounds.X0 - margin && x <= _squareBounds.X1 + margin && z >= _squareBounds.Z0 - margin && z <= _squareBounds.Z1 + margin;

        /// <summary>
        /// V2.30.2 : retient les pièces du Bourg proches de la fenêtre ; V2.59 (suite de l'audit des performances) : elles sont posées
        /// ensuite par lots à chaque image, les plus proches de la caméra d'abord (<see cref="BourgStep"/>), au lieu d'un bloc au
        /// chargement (119 maisons instanciées deux fois : saccade à l'entrée de la zone). Les lanternes de porte et les boîtes qui
        /// arrêtent la caméra ne dépendent que des pièces : elles restent prêtes dès le chargement (avant le décor de nuit).
        /// </summary>
        private void BourgDecor()
        {
            _bourgPending.Clear();
            _bourgOrder = null;
            _bourgNearFlags = null;
            _bourgNearTall = 0;
            _bourgNext = 0;
            _hasSquare = false;
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || _bourg == null || _bourg.Pieces.Count == 0) return;
            // V2.71 : emprise de la place pavée (l'herbe et les plantes n'y poussent pas). V2.92 : les dalles ne sont plus posées sur un
            // plan commun (voir Drape).
            (_hasSquare, _squareBounds) = SquareOf(_bourg);
            float minX = Raw(_space.Min.X.Raw) - BourgMargin, maxX = Raw(_space.Max.X.Raw) + BourgMargin;
            float minZ = Raw(_space.Min.Z.Raw) - BourgMargin, maxZ = Raw(_space.Max.Z.Raw) + BourgMargin;
            var walled = new System.Collections.Generic.Dictionary<string, float>();
            foreach (BourgPiece near in _bourg.Near(minX, minZ, maxX, maxZ, 0))
            {
                if (near.Covers != null && !BourgCovers(near.Covers)) continue;
                BourgPiece p = near;
                // Kit du Bourg : repli sur l'ancienne maison type, à sa propre place, quand le modèle du kit manque ; sa lanterne de porte
                // suit (BourgFallback.When : la maison dont elle dépend).
                if (p.Fallback != null && catalog.OwnDecorPiece(p.Fallback.When ?? p.Piece) == null) p = p.Fallback.For(near);
                GameObject prefab = catalog.OwnDecorPiece(p.Piece);
                if (prefab == null) continue;
                _bourgPending.Add((p, prefab));
                BourgLamps(p);
                // V2.30.3 : un bâtiment habillé arrête la caméra à son emprise (comme un modèle de l'atelier), jusqu'au haut de ses pièces.
                if (p.Covers != null && Blocks(TownRules.BuildingFor(p.Covers)) && TownRules.BuildingFor(p.Covers) != StyleBuilding.None)
                {
                    var box = BourgModels.Box(p.Piece);
                    float top = box != null ? (float)box.Value.Top : 8f;
                    walled[p.Covers] = walled.TryGetValue(p.Covers, out float seen) ? Mathf.Max(seen, top) : top;
                }
            }
            foreach (SpaceObstacle o in _space.Obstacles)
            {
                if (!walled.TryGetValue(o.Id, out float top)) continue;
                float x0 = Raw(o.Points.Min(q => q.X.Raw)), x1 = Raw(o.Points.Max(q => q.X.Raw));
                float z0 = Raw(o.Points.Min(q => q.Z.Raw)), z1 = Raw(o.Points.Max(q => q.Z.Raw));
                float ground = Ground((x0 + x1) / 2f, (z0 + z1) / 2f, 0.4f);
                _cameraBoxes.Add(new CameraBox(x0, ground, z0, x1, ground + top, z1));
            }
        }

        /// <summary>
        /// V2.59 : une image de construction du Bourg : l'ordre (le plus proche de <paramref name="camera"/> d'abord) est pris à la
        /// première image, puis les pièces sont posées tant que <see cref="BourgBuild.Continue"/> le permet (budget de la machine,
        /// <see cref="StreamingProfile.BudgetMs"/>). La dernière pièce posée, la sonde de reflets est reprise une fois.
        /// </summary>
        private void BourgStep(Vector3 camera)
        {
            if (_bourgPending.Count == 0) return;
            if (_bourgOrder == null)
            {
                var spots = new System.Collections.Generic.List<(double X, double Z)>(_bourgPending.Count);
                var weights = new System.Collections.Generic.List<double>(_bourgPending.Count);
                _bourgNearTall = 0;
                _bourgNearFlags = new bool[_bourgPending.Count];
                for (int i = 0; i < _bourgPending.Count; i++)
                {
                    BourgPiece piece = _bourgPending[i].Piece;
                    spots.Add((piece.X, piece.Z));
                    // V3.16 (défaut 4 de l'essai complet du 10 décembre : place du marché vide, maisons après 15 s) : les bâtiments d'abord.
                    double weight = BourgBuild.Weight(BourgModels.Box(piece.Piece)?.Top);
                    weights.Add(weight);
                    double dx = piece.X - camera.x, dz = piece.Z - camera.z;
                    if (weight >= BourgBuild.TallWeight && dx * dx + dz * dz <= BourgBuild.WarmMeters * BourgBuild.WarmMeters)
                    {
                        _bourgNearFlags[i] = true;
                        _bourgNearTall++;
                    }
                }
                _bourgOrder = BourgBuild.Order(spots, weights, camera.x, camera.z);
                _bourgNext = 0;
            }
            // V3.16 : tant qu'un bâtiment proche reste à poser (ils passent en premier), un budget plus large.
            double budget = BourgBuild.Budget(_bourgNearTall, StreamingProfile.For(DeviceQuality.Tier).BudgetMs);
            _bourgWatch.Reset();
            _bourgWatch.Start();
            int built = 0;
            while (_bourgNext < _bourgOrder.Length && BourgBuild.Continue(built, _bourgWatch.Elapsed.TotalMilliseconds, budget))
            {
                int index = _bourgOrder[_bourgNext++];
                var pending = _bourgPending[index];
                BourgPlace(pending.Piece, pending.Prefab);
                built++;
                if (_bourgNearFlags != null && _bourgNearFlags[index])
                {
                    _bourgNearFlags[index] = false;
                    _bourgNearTall--;
                    budget = BourgBuild.Budget(_bourgNearTall, StreamingProfile.For(DeviceQuality.Tier).BudgetMs);
                }
            }
            _bourgWatch.Stop();
            if (_bourgNext < _bourgOrder.Length) return;
            _bourgPending.Clear();
            _bourgOrder = null;
            _bourgNext = 0;
            _drapeHeights.Clear();   // V2.96 (relecture) : la grille du drapé ne sert plus une fois le Bourg posé
            _drapeSmooth.Clear();
            if (_reflections != null) _reflections.RenderProbe();
        }

        /// <summary>
        /// V2.30.2 : pose une pièce du Bourg sur le sol affiché (au plus bas sous son pied, V2.24), tournée vers l'extérieur ; les portes ont
        /// leurs vantaux rabattus vers la ville et la herse levée (<see cref="BourgModels.OpenParts"/>). Aucune collision (le moteur garde
        /// ses obstacles) ; elles s'effacent quand elles cachent le joueur. V2.59 : posée après coup, elle reçoit ce que le décor posé au
        /// chargement reçoit à la fin (petits objets sans ombre, assombrissement de l'Envers).
        /// </summary>
        private void BourgPlace(BourgPiece p, GameObject prefab)
        {
            if (_root == null || prefab == null) return;
            StyleCatalog catalog = StyleCatalog.Loaded;
            var holder = new GameObject(prefab.name + " (Bourg)");
            holder.transform.SetParent(_root.transform, false);
            float x = (float)p.X, z = (float)p.Z;
            // V2.30.5 : fossé et ponts au niveau du bord (pas au fond creusé) ; pièces murales à leur hauteur de pose sur la façade.
            float ground = BourgModels.OnRim(p.Piece) ? RimGround(p) : Ground(x, z, (float)BourgModels.Foot(p.Piece));
            holder.transform.position = new Vector3(x, ground + (float)p.Height, z);
            holder.transform.rotation = Quaternion.Euler(0f, (float)p.Yaw, 0f);
            GameObject model = Object.Instantiate(prefab, holder.transform, false);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // Kit du Bourg : sols (place, rue pavée, ruelle, bordure). V2.92 (essai de Damien du 2 décembre 2026 : « le chemin en pavé est
            // totalement buggé ») : chaque sommet suit le sol affiché (Drape). Le plan commun de la V2.71 (252 dalles, une place de 90 m)
            // passait jusqu'à 4,6 m au-dessus du sol, et le héros marchait dessous ; couchées chacune sur leur pente, les dalles des rues
            // flottaient. Repli (maillage illisible dans un jeu construit) : la pente, comme avant.
            if (BourgModels.IsGround(p.Piece))
            {
                holder.transform.position = new Vector3(x, 0f, z);
                if (!Drape(model, p.Piece)) GroundOnSlope(holder.transform, p.Piece, x, z, (float)p.Yaw);
                if (p.Piece == BourgModels.Paving) PavingLook(model);
            }
            var panes = new System.Collections.Generic.List<Renderer>();
            BourgOpen(holder.transform, model.transform, p.Piece);
            // Relecture indépendante : occulteurs pour les grandes pièces seulement (tours, portes, bâtiments).
            if (BourgModels.Occludes(p.Piece)) AddModelOccluders(model);
            else if (!BourgModels.IsGround(p.Piece)) Prop(holder);   // V3.27.1 : bancs, tonneaux, caisses
            BourgWindows(p, holder.transform, model, panes);
            if (catalog != null) KitLod(model, p.Piece, catalog, panes);
            SmallCasters(holder);   // V2.53 : comme le décor posé au chargement
            if (_envers) DarkenUnder(holder);   // V2.51b : comme le décor posé au chargement (EnversDecor)
        }

        /// <summary>
        /// V2.95 (essai joué du 2 décembre 2026, défaut 26 : place du Bourg « en gravier gris clair ») : teinte des dalles de la place. Le
        /// relevé de l'essai de 23 h 38 donne le sol au centre de l'écran : la dalle « r01_paves_place », dont la zone des pavés de la
        /// texture est un gris clair à grains fins (moyenne 148 / 139 / 121), rendu à 216 sur 255 au soleil du matin (aucune neige :
        /// plaine 0, col au-dessus de 195 m, place à 13,5 m).
        /// </summary>
        internal static readonly Color PavingTint = new Color(0.7f, 0.66f, 0.6f);

        private readonly System.Collections.Generic.Dictionary<Material, Material> _pavingMaterials = new System.Collections.Generic.Dictionary<Material, Material>();

        /// <summary>V2.95 : les matériaux d'une dalle de la place remplacés par leur copie teintée (une copie par matériau, partagée).</summary>
        private void PavingLook(GameObject model)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null) continue;
                    if (!_pavingMaterials.TryGetValue(source, out Material tinted) || tinted == null)
                    {
                        tinted = Own(new Material(source) { name = source.name + " (place, V2.95)" });
                        ArenaView.ApplyColor(tinted, StyleLook.BaseColor(source) * PavingTint);
                        _pavingMaterials[source] = tinted;
                    }
                    shared[i] = tinted;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        /// <summary>
        /// Kit du Bourg (décision de Damien du 25 novembre 2026) : une maison du kit reçoit sa version lointaine (« …_lod1 », même place) et
        /// un LODGroup : détaillée de près, lointaine plus loin, rien au-delà (seuils de <see cref="BourgKit.LodHeights"/> selon la machine).
        /// Sans version lointaine au catalogue, la maison détaillée reste seule.
        /// </summary>
        private static void KitLod(GameObject model, string piece, StyleCatalog catalog, System.Collections.Generic.List<Renderer> windows)
        {
            if (BourgKit.Find(piece) == null) return;
            GameObject farPrefab = catalog.OwnDecorPiece(BourgKit.Far(piece));
            if (farPrefab == null) return;
            GameObject far = Object.Instantiate(farPrefab, model.transform.parent, false);
            far.name = farPrefab.name;
            foreach (Collider c in far.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // Relecture de la PR #255 : les vitres de nuit de la maison (sous le support) s'effacent avec la maison détaillée.
            var nearList = new System.Collections.Generic.List<Renderer>(model.GetComponentsInChildren<Renderer>());
            nearList.AddRange(windows);
            Renderer[] near = nearList.ToArray(), distant = far.GetComponentsInChildren<Renderer>();
            if (near.Length == 0 || distant.Length == 0) return;
            // V2.59 (suite de l'audit des performances) : la version lointaine ne projette plus d'ombre sur une machine allégée.
            if (!PerfRules.FarHouseShadow(DeviceQuality.Tier))
                foreach (Renderer r in distant) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject owner = model.transform.parent.gameObject;
            LODGroup group = owner.GetComponent<LODGroup>();
            if (group == null) group = owner.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.1f, near), new LOD(0.01f, distant) });
            group.RecalculateBounds();
            Camera camera = Camera.main;
            var h = BourgKit.LodHeights(group.size, DeviceQuality.Tier, camera != null ? camera.fieldOfView : 60f);
            group.SetLODs(new[] { new LOD((float)h.Far, near), new LOD((float)h.Cull, distant) });
        }

        /// <summary>
        /// Kit du Bourg : un sol plat de l'atelier (modules de 6 m) couché sur la pente du sol affiché, monté juste assez pour qu'aucun coin ne
        /// passe sous le sol (<see cref="BourgGround.OnSlope"/>).
        /// </summary>
        private static void GroundOnSlope(Transform holder, string piece, float x, float z, float yaw)
        {
            // Revue Codex de la PR #255 : calcul pur et testé (BourgGround.OnSlope) ; ici, seulement la pose.
            var pose = BourgGround.OnSlope((px, pz) => StyleWorld.StandHeight((float)px, (float)pz), piece, x, z, yaw);
            Vector3 normal = new Vector3((float)pose.Nx, (float)pose.Ny, (float)pose.Nz);
            holder.position = new Vector3(x, (float)pose.Y, z);
            holder.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// V2.92 : pose un sol du kit (<paramref name="model"/>, déjà sous son support, à hauteur 0 et tourné de son seul cap) sur le sol
        /// affiché : chaque sommet descend ou monte de la hauteur du sol sous lui (<see cref="StyleWorld.StandHeight"/>), le dessus à
        /// <see cref="BourgGround.DrapeTop"/> au-dessus du sol (une bordure un peu plus haut). Deux dalles voisines, découpées pareil, ont les
        /// mêmes sommets sur leur bord commun : pas de trou, aucune dalle en l'air, et personnages et objets posés au sol restent sur les pavés. Les maillages faits sont détruits
        /// avec le décor. Faux (rien changé) si un maillage n'est pas lisible (jeu construit sans « Read/Write » : EdsBuildingTextures le coche).
        /// </summary>
        private bool Drape(GameObject model, string piece)
        {
            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>();
            foreach (MeshFilter f in filters)
                if (f.sharedMesh != null && !f.sharedMesh.isReadable && !Application.isEditor) return false;
            var box = BourgModels.Box(piece);
            float lift = (float)BourgGround.DrapeTop(piece) - (box != null ? (float)box.Value.Top : 0f);
            foreach (MeshFilter f in filters)
            {
                Mesh source = f.sharedMesh;
                if (source == null) continue;
                Transform t = f.transform;
                // Une grande face (le dessus d'une dalle de 6 m n'a que ses coins) est d'abord découpée en triangles d'un mètre au plus :
                // entre deux coins, le sol bombé perçait les pavés.
                Mesh draped = Tessellate(source, t, KitDrapeStep);
                draped.name = source.name + " (sur le sol)";
                Vector3[] vertices = draped.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 w = t.TransformPoint(vertices[i]);
                    w.y += DrapeHeight(w.x, w.z) + lift;
                    vertices[i] = t.InverseTransformPoint(w);
                }
                draped.vertices = vertices;
                draped.RecalculateBounds();
                f.sharedMesh = draped;
                _meshes.Add(draped);
            }
            return true;
        }

        /// <summary>
        /// V2.96 (essai joué du 2 décembre 2026, défaut 35 : le Bourg à 12 images/s, « Bourg posé par lots » à 100 ms par image) : une dalle
        /// demandait la hauteur du sol de chacun de ses sommets (un millier, découpe comprise). La hauteur est maintenant prise aux nœuds d'une
        /// grille du monde de <see cref="DrapeGrid"/> m, gardés tant que le Bourg se pose, et chaque sommet prend celle interpolée entre les
        /// quatre nœuds qui l'entourent : deux dalles voisines lisent les mêmes nœuds (aucune fente). Relecture indépendante de la PR #312 :
        /// sur une berge raide (fossé du Bourg, raccord d'un replat à la rive), l'interpolation s'écarterait de plus de dix centimètres ; une
        /// case dont la hauteur exacte au centre s'écarte de plus de <see cref="DrapeTolerance"/> m de l'interpolée prend la hauteur exacte de
        /// chaque sommet, comme avant.
        /// </summary>
        private float DrapeHeight(float x, float z)
        {
            float gx = x / DrapeGrid, gz = z / DrapeGrid;
            int i = Mathf.FloorToInt(gx), j = Mathf.FloorToInt(gz);
            if (!DrapeCellSmooth(i, j)) return StyleWorld.StandHeight(x, z);
            float fx = gx - i, fz = gz - j;
            return Mathf.Lerp(Mathf.Lerp(DrapeNode(i, j), DrapeNode(i + 1, j), fx), Mathf.Lerp(DrapeNode(i, j + 1), DrapeNode(i + 1, j + 1), fx), fz);
        }

        /// <summary>V2.96 : hauteur du sol affiché au nœud (i, j) de la grille du drapé, calculée une fois.</summary>
        private float DrapeNode(int i, int j)
        {
            long key = DrapeKey(i, j);
            if (!_drapeHeights.TryGetValue(key, out float h))
            {
                h = StyleWorld.StandHeight(i * DrapeGrid, j * DrapeGrid);
                _drapeHeights[key] = h;
            }
            return h;
        }

        /// <summary>V2.96 (relecture) : la case (i, j) est-elle assez douce pour l'interpolation (écart au centre d'au plus DrapeTolerance m) ?</summary>
        private bool DrapeCellSmooth(int i, int j)
        {
            long key = DrapeKey(i, j);
            if (!_drapeSmooth.TryGetValue(key, out bool smooth))
            {
                float center = StyleWorld.StandHeight((i + 0.5f) * DrapeGrid, (j + 0.5f) * DrapeGrid);
                float estimate = (DrapeNode(i, j) + DrapeNode(i + 1, j) + DrapeNode(i, j + 1) + DrapeNode(i + 1, j + 1)) / 4f;
                smooth = Mathf.Abs(center - estimate) <= DrapeTolerance;
                _drapeSmooth[key] = smooth;
            }
            return smooth;
        }

        private static long DrapeKey(int i, int j) => ((long)i << 32) | (uint)j;

        /// <summary>V2.96 : pas (m) de la grille des hauteurs du drapé.</summary>
        private const float DrapeGrid = 0.5f;

        /// <summary>V2.96 (relecture) : écart (m) au centre d'une case au-delà duquel ses sommets prennent la hauteur exacte.</summary>
        private const float DrapeTolerance = 0.01f;

        private readonly System.Collections.Generic.Dictionary<long, float> _drapeHeights = new System.Collections.Generic.Dictionary<long, float>();
        private readonly System.Collections.Generic.Dictionary<long, bool> _drapeSmooth = new System.Collections.Generic.Dictionary<long, bool>();

        /// <summary>V2.92 : côté le plus long (m, une fois placé par <paramref name="t"/>) du triangle (a, b, c).</summary>
        private static float Longest(Transform t, Vector3 a, Vector3 b, Vector3 c) =>
            Mathf.Max(t.TransformVector(b - a).magnitude, Mathf.Max(t.TransformVector(c - b).magnitude, t.TransformVector(a - c).magnitude));

        /// <summary>V2.92 : côté (m) le plus long d'un triangle d'un sol du kit posé sur le sol affiché.</summary>
        private const float KitDrapeStep = 1f;

        /// <summary>
        /// V2.92 : copie de <paramref name="source"/> dont chaque triangle plus long que <paramref name="step"/> (mesuré une fois placé par
        /// <paramref name="t"/>) est découpé en petits triangles (grille dans le triangle, sommets interpolés : place, normale, coordonnées de
        /// texture, couleur), même sens de face, mêmes sous-maillages ; tangentes recalculées s'il en avait.
        /// </summary>
        private static Mesh Tessellate(Mesh source, Transform t, float step)
        {
            Vector3[] pos = source.vertices;
            Vector3[] nor = source.normals;
            Vector2[] uv = source.uv, uv2 = source.uv2;
            Color[] col = source.colors;
            bool hasN = nor != null && nor.Length == pos.Length, hasUv = uv != null && uv.Length == pos.Length;
            bool hasUv2 = uv2 != null && uv2.Length == pos.Length, hasC = col != null && col.Length == pos.Length;
            var P = new System.Collections.Generic.List<Vector3>(pos.Length);
            var N = new System.Collections.Generic.List<Vector3>();
            var U = new System.Collections.Generic.List<Vector2>();
            var U2 = new System.Collections.Generic.List<Vector2>();
            var C = new System.Collections.Generic.List<Color>();
            var subs = new System.Collections.Generic.List<int[]>();
            // Relecture indépendante de la PR #307 : un même nombre de découpes pour toutes les grandes faces du maillage (le dessus et les
            // côtés d'une dalle, deux dalles voisines) : une arête commune est coupée aux mêmes points des deux côtés, sans fente.
            float longest = 0f;
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] tri = source.GetTriangles(sub);
                for (int k = 0; k + 2 < tri.Length; k += 3) longest = Mathf.Max(longest, Longest(t, pos[tri[k]], pos[tri[k + 1]], pos[tri[k + 2]]));
            }
            int cuts = Mathf.Clamp(Mathf.CeilToInt(longest / step), 1, 12);
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] tri = source.GetTriangles(sub);
                var outTri = new System.Collections.Generic.List<int>(tri.Length);
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    int a = tri[k], b = tri[k + 1], c = tri[k + 2];
                    int n = Longest(t, pos[a], pos[b], pos[c]) > step ? cuts : 1;   // les petites faces (pierres, rebords) restent entières
                    int first = P.Count;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n - i; j++)
                        {
                            float wb = i / (float)n, wc = j / (float)n, wa = 1f - wb - wc;
                            P.Add(pos[a] * wa + pos[b] * wb + pos[c] * wc);
                            if (hasN) N.Add((nor[a] * wa + nor[b] * wb + nor[c] * wc).normalized);
                            if (hasUv) U.Add(uv[a] * wa + uv[b] * wb + uv[c] * wc);
                            if (hasUv2) U2.Add(uv2[a] * wa + uv2[b] * wb + uv2[c] * wc);
                            if (hasC) C.Add(col[a] * wa + col[b] * wb + col[c] * wc);
                        }
                    // Sommet (i, j) : i pas vers b, j pas vers c ; la rangée i compte n − i + 1 sommets.
                    int At(int i, int j) => first + i * (n + 1) - i * (i - 1) / 2 + j;
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n - i; j++)
                        {
                            outTri.Add(At(i, j));
                            outTri.Add(At(i + 1, j));
                            outTri.Add(At(i, j + 1));
                            if (j + 1 >= n - i) continue;
                            outTri.Add(At(i + 1, j));
                            outTri.Add(At(i + 1, j + 1));
                            outTri.Add(At(i, j + 1));
                        }
                }
                subs.Add(outTri.ToArray());
            }
            var mesh = new Mesh();
            if (P.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = P.ToArray();
            if (hasN) mesh.normals = N.ToArray();
            if (hasUv) mesh.uv = U.ToArray();
            if (hasUv2) mesh.uv2 = U2.ToArray();
            if (hasC) mesh.colors = C.ToArray();
            mesh.subMeshCount = subs.Count;
            for (int sub = 0; sub < subs.Count; sub++) mesh.SetTriangles(subs[sub], sub);
            if (hasN && hasUv) mesh.RecalculateTangents();
            if (hasUv) mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            return mesh;
        }

        /// <summary>V2.30.5 : sol d'une pièce du fossé : le plus bas des deux bords (de part et d'autre de son axe, au-delà du creux).</summary>
        private static float RimGround(BourgPiece p)
        {
            var box = BourgModels.Box(p.Piece);
            float reach = box != null ? (float)System.Math.Max(-box.Value.Y0, box.Value.Y1) + 0.3f : 4f;
            float a = (float)p.Yaw * Mathf.Deg2Rad, ox = Mathf.Sin(a) * reach, oz = Mathf.Cos(a) * reach;
            float x = (float)p.X, z = (float)p.Z;
            return Mathf.Min(StyleWorld.StandHeight(x + ox, z + oz), StyleWorld.StandHeight(x - ox, z - oz));
        }

        /// <summary>
        /// V2.30.5 (décision de Damien du 16 novembre 2026 : façades vivantes) : la nuit d'un bâtiment habillé. Une lanterne sur potence (R21)
        /// reçoit la lumière de porte ; un monument habillé (église, halle, écuries, chaque bâtiment de la cour du prévôt) a la lanterne de
        /// porte faite par le code, sur la façade de son modèle (<see cref="BourgModels.DoorLanternOf"/>) ; les fenêtres de façade d'un bâtiment habillé (entre ses volets « Volet_…_G » et « …_D », rez-de-chaussée
        /// et premier étage côté rue, deux au plus) prennent le fond de fenêtre qui s'allume la nuit.
        /// </summary>
        private void BourgLamps(BourgPiece p)
        {
            if (p.Piece == BourgModels.WallLantern)
            {
                string id = "lanterne/" + p.X.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "," + p.Z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                var lamp = new NightLamp(id, NightLampKind.DoorLantern, p.X, p.Height + 0.6, p.Z, p.Yaw);   // hauteur au-dessus du sol (posée sur le sol affiché par NightDecor)
                _lampSpots.Add(lamp);
                _lightOnly.Add(lamp.Id);
                return;
            }
            if (p.Covers == null || BourgModels.IsWall(p.Covers) || BourgModels.IsTower(p.Covers) || BourgModels.IsDitch(p.Covers)) return;
            // Revue Codex de la PR #204 : la lanterne de porte d'un monument va sur la façade de la pièce posée (pas sur la boîte de l'obstacle).
            if (BourgModels.HasDoorLantern(p.Piece))
            {
                (double lx, double lz) = BourgModels.DoorLanternOf(p);
                _lampSpots.Add(new NightLamp("porte/" + p.Covers + "/" + p.Piece, NightLampKind.DoorLantern, lx, NightLamps.DoorLanternHeight, lz, p.Yaw));
            }
        }

        /// <summary>V2.30.5 : les fenêtres de façade de la pièce posée (V2.59 : séparées des lanternes, posées avec le modèle).</summary>
        private void BourgWindows(BourgPiece p, Transform holder, GameObject model, System.Collections.Generic.List<Renderer> windows)
        {
            if (p.Piece == BourgModels.WallLantern) return;
            if (p.Covers == null || BourgModels.IsWall(p.Covers) || BourgModels.IsTower(p.Covers) || BourgModels.IsDitch(p.Covers)) return;
            float a = (float)p.Yaw * Mathf.Deg2Rad;
            (int X, int Z) facing = (Mathf.RoundToInt(Mathf.Sin(a)), Mathf.RoundToInt(Mathf.Cos(a)));
            int lit = 0;
            foreach (Renderer left in model.GetComponentsInChildren<Renderer>())
            {
                string name = left.transform.name;
                if (lit >= 2 || !name.StartsWith("Volet_", System.StringComparison.Ordinal) || !name.EndsWith("_G", System.StringComparison.Ordinal)
                    || !(name.Contains("_av") || name.Contains("rdc"))) continue;
                Transform right = FindChild(model.transform, name.Substring(0, name.Length - 2) + "_D");
                Renderer r = right != null ? right.GetComponent<Renderer>() : null;
                if (r == null) continue;
                Vector3 c = (left.bounds.center + r.bounds.center) / 2f;
                float width = Mathf.Max(0.4f, Vector3.Distance(left.bounds.center, r.bounds.center) - 0.5f);
                Vector3 size = facing.X != 0 ? new Vector3(0.06f, 1f, width) : new Vector3(width, 1f, 0.06f);
                Pane(Box(p.Covers + " (fenêtre " + lit + ")", c, size, WindowGlass(), 1f), holder, windows);
                lit++;
            }
            // Revue Codex de la PR #204 : un modèle sans volets séparés (boutiques, prévôt, corps de garde, écuries) : ses fenêtres de façade.
            if (lit == 0)
                foreach (var w in BourgModels.FacadeWindows(p.Piece))
                {
                    Vector3 c = holder.TransformPoint(new Vector3((float)w.X, (float)w.Y, (float)w.Z));
                    Vector3 size = facing.X != 0 ? new Vector3(0.06f, (float)w.Height, (float)w.Width) : new Vector3((float)w.Width, (float)w.Height, 0.06f);
                    Pane(Box(p.Covers + " (fenêtre " + lit++ + ")", c, size, WindowGlass(), 1f), holder, windows);
                }
        }

        /// <summary>Relecture de la PR #255 : une vitre de nuit rangée sous le support du bâtiment (même place), son rendu gardé pour le LOD.</summary>
        private static void Pane(GameObject pane, Transform holder, System.Collections.Generic.List<Renderer> windows)
        {
            if (pane == null) return;
            pane.transform.SetParent(holder, true);
            Renderer r = pane.GetComponent<Renderer>();
            if (r != null) windows.Add(r);
        }

        /// <summary>Vantaux tournés autour de leur charnière (repère du support), herse levée.</summary>
        private static void BourgOpen(Transform holder, Transform model, string piece)
        {
            foreach (BourgModels.OpenPart part in BourgModels.OpenParts(piece))
            {
                Transform t = FindChild(model, part.Name);
                if (t == null) continue;
                // Le support n'est tourné qu'autour de la verticale : sa verticale est celle du monde.
                if (part.Turn != 0)
                {
                    Vector3 hinge = holder.TransformPoint(new Vector3((float)part.X, 0f, (float)part.Z));
                    Quaternion turn = Quaternion.Euler(0f, (float)part.Turn, 0f);
                    t.position = hinge + turn * (t.position - hinge);
                    t.rotation = turn * t.rotation;
                }
                if (part.Lift != 0) t.position += Vector3.up * (float)part.Lift;
            }
        }

        private static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChild(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
