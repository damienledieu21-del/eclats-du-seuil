using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Globalization;
using EdS.Data.Zones;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.27 (docs/PLAN_GRANDE_CARTE.md, § 6) : montre dans Unity le terrain de la région chargé par cases autour de la caméra
    /// (<see cref="RegionTerrain"/> décide et construit, sans Unity). Réglages selon la classe de la machine (<see cref="DeviceQuality.Tier"/>,
    /// <see cref="StreamingProfile"/>). Au plus <see cref="StreamingProfile.BudgetMs"/> ms de construction par image ; une case et son bloc
    /// lointain changent à la même image (jamais de trou). Objets et maillages <b>recyclés</b> : une case quittée rend son objet, la suivante
    /// le reprend. Montrer un changement (copie des maillages) est le premier pas d'une image, compté dans son budget. Le terrain est gardé tant que la zone ne change pas : ressortir d'une maison ne le refait pas. Hauteurs : le relief
    /// affiché de la zone (<see cref="StyleWorld.Relief"/>, V2.24) ; le terrain peint de la zone reste au-dessus (<see cref="SpaceView.Covered"/>).
    /// Affichage seulement.
    /// </summary>
    public sealed class CellStreamView : ITerrainSink
    {
        private static CellStreamView _current;

        /// <summary>V2.44.3 : racine du terrain de la région affiché (neige posée, SnowCover), ou null.</summary>
        public static Transform CurrentRoot => _current != null && _current._root != null ? _current._root.transform : null;

        private readonly string _key;
        private readonly GameObject _root;
        private readonly RegionTerrain _terrain;
        private readonly Material _material;
        private readonly Dictionary<RegionCell, MeshRenderer> _cells = new Dictionary<RegionCell, MeshRenderer>();
        private readonly Stack<MeshRenderer> _pool = new Stack<MeshRenderer>();
        private readonly Dictionary<int, MeshRenderer> _far = new Dictionary<int, MeshRenderer>();
        private readonly HashSet<Mesh> _meshes = new HashSet<Mesh>();
        private readonly Stopwatch _watch = new Stopwatch();
        private Vector3[] _vertices = new Vector3[0];
        private Vector3[] _normals = new Vector3[0];
        private Vector2[] _uvs = new Vector2[0];
        private float _worstMs, _lastMs;
        private int _frames;

        // Sous-lot V2.28d (1) : décor de la région par cases (CellDecor), pour les cases de l'anneau de détail (0) seulement.
        private readonly AdventureMap _whole;
        private readonly RegionGrid _grid;
        private readonly GroundRelief _relief;
        private readonly (double, double, double, double)? _hole;
        private readonly Dictionary<RegionCell, GameObject> _decor = new Dictionary<RegionCell, GameObject>();
        private readonly Material _water, _ravine, _road, _trunk, _leaves, _needles;
        private readonly Material _ice;   // V2.44.3

        /// <summary>
        /// V2.94 (essai joué du 2 décembre 2026, défaut 28 : « grands éclats sombres et anguleux » dans la forêt de l'Envers, un modèle cassé
        /// d'après Damien) : dans l'Envers, les arbres simplifiés de la région (pyramides des feuillus et des résineux, assombries par
        /// l'Envers) ne sont pas posés : ils montaient tout près de l'aire de jeu. Les arbres des modèles de l'arène restent.
        /// </summary>
        private readonly bool _envers;

        /// <summary>V3.00 : distance au centre de la fenêtre jusqu'où la vue de la zone dessine les grandes forêts (-1 : nulle part).</summary>
        private readonly double _zoneForest;

        private CellStreamView(string key, AdventureMap whole, RegionGrid grid, StreamingProfile profile, GroundRelief relief, Rect covered, bool envers,
            double zoneForest)
        {
            _envers = envers;
            _zoneForest = zoneForest;
            _key = key;
            _root = new GameObject("Terrain de la région");
            (double, double, double, double)? hole = null;
            if (covered.width > 0f && covered.height > 0f) hole = (covered.x, covered.y, covered.x + covered.width, covered.y + covered.height);
            _whole = whole;
            _edges = SpaceView.EdgesOf(whole);
            _grid = grid;
            _relief = relief;
            _hole = hole;
            _water = StyleWorld.Water() ?? ArenaView.MakeMaterial(new Color(0.18f, 0.36f, 0.62f));
            _ice = SpaceView.IceOf(_water);   // V2.44.3 : la bande du lac gelé
            _ravine = ArenaView.MakeMaterial(new Color(0.22f, 0.2f, 0.18f));
            // V3.00 (défaut 18 de l'essai du 3 décembre 2026 : « un fossé gris sans eau ») : terre et cailloux des chemins, plus sombres.
            StyleCatalog earth = StyleCatalog.Loaded;
            if (earth != null && earth.RoadColor != null)
            {
                _ravine.SetTexture("_BaseMap", earth.RoadColor);
                _ravine.SetTexture("_MainTex", earth.RoadColor);
                _ravine.SetColor("_BaseColor", new Color(0.55f, 0.5f, 0.44f));
                if (earth.RoadNormal != null)
                {
                    _ravine.SetTexture("_BumpMap", earth.RoadNormal);
                    _ravine.EnableKeyword("_NORMALMAP");
                }
            }
            _ravine.SetFloat("_Smoothness", 0.05f);
            _road = ArenaView.MakeMaterial(new Color(0.48f, 0.4f, 0.28f));
            // V2.94 (essai joué du 2 décembre 2026, défaut 20 : « routes noires comme de l'asphalte ») : la terre battue des chemins du
            // catalogue (celle du terrain de l'arène), répétée tous les RoadTile m ; sans elle, la couleur unie d'avant.
            StyleCatalog roads = StyleCatalog.Loaded;
            if (roads != null && roads.RoadColor != null)
            {
                _road.SetTexture("_BaseMap", roads.RoadColor);
                _road.SetTexture("_MainTex", roads.RoadColor);
                _road.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.86f));
                if (roads.RoadNormal != null)
                {
                    _road.SetTexture("_BumpMap", roads.RoadNormal);
                    _road.EnableKeyword("_NORMALMAP");
                }
            }
            _road.SetFloat("_Smoothness", 0.05f);
            _trunk = ArenaView.MakeMaterial(new Color(0.3f, 0.21f, 0.13f));
            _leaves = ArenaView.MakeMaterial(new Color(0.22f, 0.36f, 0.16f));
            _needles = ArenaView.MakeMaterial(new Color(0.13f, 0.26f, 0.15f));
            _terrain = new RegionTerrain(grid, profile, (x, z) => relief.Height(x, z), hole);
            _material = ArenaView.MakeMaterial(new Color(0.36f, 0.45f, 0.26f));
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog != null && catalog.GrassColor != null)
            {
                _material.SetTexture("_BaseMap", catalog.GrassColor);
                _material.SetTexture("_MainTex", catalog.GrassColor);
                _material.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.78f));
            }
            _material.SetFloat("_Smoothness", 0.05f);
            // V3.26.5 : le même sol que la zone (couleurs du pré, neige), sans couture entre les deux.
            Material skin = GroundSkin.Far(catalog);
            if (skin != null)
            {
                Object.Destroy(_material);
                _material = skin;
            }
            Apron(grid, profile, relief);   // V3.16 : le sol continue au-delà du bord de la région
        }

        /// <summary>
        /// V3.16 (défaut 17 de l'essai complet du 10 décembre 2026 : « depuis la lisière des terres grises, la fin du sol et un plan d'eau se
        /// voient à l'horizon ») : le tablier (<see cref="WorldApron"/>) prolonge le sol tout autour de la région jusqu'au-delà de la vue ; la
        /// brume l'efface au loin. Même matière que le terrain ; sans ombre portée ; montré avec le terrain de la région.
        /// </summary>
        private void Apron(RegionGrid grid, StreamingProfile profile, GroundRelief relief)
        {
            double minX = grid.OriginX, minZ = grid.OriginZ;
            double maxX = minX + grid.Columns * (double)RegionGrid.CellMeters, maxZ = minZ + grid.Rows * (double)RegionGrid.CellMeters;
            var apron = new WorldApron(minX, minZ, maxX, maxZ, StreamingProfile.FarStep, (x, z) => relief.Height(x, z), WorldApron.ReachFor(profile.ViewMeters));
            int n = apron.VertexCount;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(apron.Positions[3 * i], apron.Positions[3 * i + 1], apron.Positions[3 * i + 2]);
                normals[i] = new Vector3(apron.Normals[3 * i], apron.Normals[3 * i + 1], apron.Normals[3 * i + 2]);
                uvs[i] = new Vector2(apron.Uvs[2 * i], apron.Uvs[2 * i + 1]);
            }
            var mesh = new Mesh { name = "Tablier au-delà du bord" };
            mesh.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices, 0, n);
            mesh.SetNormals(normals, 0, n);
            mesh.SetUVs(0, uvs, 0, n);
            mesh.SetTriangles(apron.Indices, 0, apron.Indices.Length, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject("Tablier au-delà du bord (V3.16)");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>V3.02 : demandes de <see cref="UseSteps"/> faites (la dernière seule continue entre deux morceaux).</summary>
        private static int _requests;

        /// <summary>
        /// Zone affichée : <paramref name="map"/> dehors avec une région (schéma de zone 13), sinon null (pièce, arène) : le terrain est caché
        /// (gardé). <paramref name="covered"/> : rectangle du sol de la zone (x, z, largeur, profondeur).
        /// </summary>
        /// <param name="zoneForest">V3.00 : <see cref="SpaceView.RegionForestRadius"/> de la vue de la zone (-1 : elle ne dessine pas les forêts).</param>
        public static void Use(AdventureMap map, Rect covered, double zoneForest = -1)
        {
            foreach (bool _ in UseSteps(map, covered, zoneForest)) { }
        }

        /// <summary>
        /// V3.02 (6/n) (relevé du 4 décembre 2026 : 1,5 s d'une seule image pour les cases du sol au lancement) : comme <see cref="Use"/>, les
        /// cases proches construites par morceaux d'au plus <see cref="SpaceView.LoadSliceMs"/> ms, un <c>true</c> après chacun (même budget
        /// total, <see cref="StreamingProfile.WarmBudgetMs"/>).
        /// </summary>
        /// <param name="center">V3.05 (6e partie) : point autour duquel les cases se construisent d'abord (le personnage à l'arrivée d'une
        /// porte) ; null : le centre de l'aire.</param>
        /// <param name="warmBudgetMs">V3.05 (6e partie) : budget total des cases au chargement (<see cref="StreamingProfile.DoorWarmBudgetMs"/>
        /// pour une porte) ; négatif : <see cref="StreamingProfile.WarmBudgetMs"/>.</param>
        /// <param name="decorKey">V3.05 (8e partie) : clé du décor de la carte (<see cref="SpaceView.KeyOf"/>), à la place de la signature de la carte
        /// (qui suit les places des PNJ : elle change d'une visite à l'autre sans que le sol change) ; null : la signature.</param>
        /// <param name="keepAside">V3.05 (8e partie) : le décor quitté a été gardé de côté : la vue montrée, si elle change, l'est aussi (sinon
        /// détruite : fenêtre voisine reprise en marchant, intérieur ou dessous quitté).</param>
        public static IEnumerable<bool> UseSteps(AdventureMap map, Rect covered, double zoneForest = -1, Vector2? center = null, double warmBudgetMs = -1,
            string decorKey = null, bool keepAside = false)
        {
            double budget = warmBudgetMs >= 0 ? warmBudgetMs : StreamingProfile.WarmBudgetMs;
            int request = ++_requests;   // V3.02 (relecture indépendante) : une autre demande entre deux morceaux arrête celle-ci
            FrameProbe.Lap("zone : avant les cases du sol");   // V3.05 (5e partie)
            Forget();
            if (map == null || map.Indoor || map.Region == null)
            {
                if (_current != null) _current._root.SetActive(false);
                CountryView.Hide();   // V3.29.2
                StyleWorld.ViewDistance = 0f;
                yield break;
            }
            StreamingProfile profile = StreamingProfile.For(DeviceQuality.Tier);
            GroundRelief relief = StyleWorld.Relief;
            CountryView.Prepare(map.Whole, relief);   // V3.29.2 : son calcul avance pendant que les cases se font
            string key = KeyOf(decorKey ?? map.Signature, map.Envers, covered, zoneForest, profile, relief);
            // V3.05 (7e partie) : les cases de la fenêtre voisine, préparées en marchant (StepNext) ; V3.05 (8e partie) (portes sans écran) :
            // ou celles d'une zone du dehors gardées de côté en passant une porte (une seule vue) : reprises.
            CellStreamView reuse = null;
            if (_current == null || _current._key != key)
            {
                if (_next != null && _next._key == key)
                {
                    reuse = _next;
                    _next = null;
                    reuse._concealment.Show();
                }
                else if (_aside != null && _aside._key == key && _aside._root != null)
                {
                    reuse = _aside;
                    _aside = null;
                    reuse._concealment.Show();
                }
            }
            if (_current != null && _current._key != key)
            {
                // Gardée de côté avec son décor (essai du 7 décembre 2026 : décidé ici à part, le décor et ses cases gardés pouvaient différer).
                if (keepAside)
                {
                    DropAside();
                    _aside = _current;
                    // Essai du 7 décembre 2026 (1,3 s d'une image en reprenant les cases du village) : la racine reste active (réactivée, elle
                    // refaisait chaque terrain) ; rien n'est montré (Concealment).
                    _aside._concealment.Hide(_aside._root);
                }
                else _current.Destroy();
                _current = null;
            }
            if (_current == null && reuse != null)
            {
                // Le sol n'a jamais de trou (une case pas encore faite est couverte par le terrain lointain) : seul un terrain lointain
                // inachevé est fini ici ; le détail suit en marchant (essai du 7 décembre 2026 : attendre l'horizon, puis le détail autour
                // d'un point d'arrivée loin de là où l'on était, prenait tout le budget, jusqu'à 0,5 s).
                CellStreamView view = reuse;
                _current = view;
                view._terrain.Update(center.HasValue ? center.Value.x : (map.MinX + map.MaxX) / 2,
                    center.HasValue ? center.Value.y : (map.MinZ + map.MaxZ) / 2, Time.unscaledTime);
                FrameProbe.Lap("zone : cases du sol préparées reprises");
                var total = System.Diagnostics.Stopwatch.StartNew();
                while (!view._terrain.FarReady && total.Elapsed.TotalMilliseconds < budget)
                {
                    var slice = System.Diagnostics.Stopwatch.StartNew();
                    view._terrain.Warm(view, () => slice.Elapsed.TotalMilliseconds >= SpaceView.LoadSliceMs
                        || total.Elapsed.TotalMilliseconds >= budget);
                    FrameProbe.Lap("zone : cases du sol (morceau)");
                    yield return true;
                    if (_current != view || _requests != request) yield break;
                }
            }
            if (_current == null)
            {
                _current = new CellStreamView(key, map.Whole, map.Region, profile, relief, covered, map.Envers, zoneForest);
                FrameProbe.Lap("zone : cases du sol, vue");   // V3.05 (5e partie) : relevé à part
                // Chargement de la zone (l'écran se construit déjà) : terrain lointain et anneaux autour du centre de l'aire, sans budget.
                // V3.05 (6e partie) : autour du personnage à l'arrivée d'une porte (les cases sous ses pieds d'abord).
                _current._terrain.Update(center.HasValue ? center.Value.x : (map.MinX + map.MaxX) / 2,
                    center.HasValue ? center.Value.y : (map.MinZ + map.MaxZ) / 2, Time.unscaledTime);
                FrameProbe.Lap("zone : cases du sol, demandes");
                // V2.90 : au plus StreamingProfile.WarmBudgetMs au chargement, le reste en marchant (les cases proches d'abord). V3.02 (6/n) :
                // par morceaux d'au plus SpaceView.LoadSliceMs (une image chacun).
                CellStreamView view = _current;
                var total = System.Diagnostics.Stopwatch.StartNew();
                while (!view._terrain.Idle && total.Elapsed.TotalMilliseconds < budget)
                {
                    var slice = System.Diagnostics.Stopwatch.StartNew();
                    view._terrain.Warm(view, () => slice.Elapsed.TotalMilliseconds >= SpaceView.LoadSliceMs
                        || total.Elapsed.TotalMilliseconds >= budget);
                    FrameProbe.Lap("zone : cases du sol (morceau)");   // V3.05 (2e partie)
                    yield return true;
                    if (_current != view || _requests != request) yield break;   // une autre demande entre deux morceaux
                }
            }
            _current._root.SetActive(true);
            CountryView.Use(_current._whole, _current._relief, _current._hole, zoneForest);   // V3.29.2 : la rase campagne, et les forêts des cases
            FrameProbe.Lap("zone : cases du sol montrées");   // V3.05 (8e partie) : relevé à part
            StyleWorld.ViewDistance = (float)profile.ViewMeters;
        }

        private static string KeyOf(string signature, bool envers, Rect covered, double zoneForest, StreamingProfile profile, GroundRelief relief) =>
            signature + "|" + profile.Tier + "|" + (relief.IsFlat ? "plat" : "relief") + (envers ? "|envers" : "") + "|"
            + covered.x.ToString(CultureInfo.InvariantCulture) + "," + covered.y.ToString(CultureInfo.InvariantCulture) + ","
            + covered.width.ToString(CultureInfo.InvariantCulture) + "," + covered.height.ToString(CultureInfo.InvariantCulture)
            + "|" + zoneForest.ToString("R", CultureInfo.InvariantCulture);   // V3.00 : forêts de la zone

        /// <summary>
        /// V3.05 (7e partie) : cases du sol de la fenêtre voisine (celle du décor caché, <see cref="ArenaView.PrepareNext"/>), préparées en
        /// marchant, racine inactive (rien à l'écran) ; reprises par <see cref="UseSteps"/> au passage si c'est la même vue. Null : aucune.
        /// </summary>
        private static CellStreamView _next;

        private double _prepMs;
        private int _prepFrames;
        private bool _prepLogged;

        /// <summary>
        /// V3.05 (7e partie) : une image de préparation des cases de la fenêtre voisine (<paramref name="map"/>, sol de son décor
        /// <paramref name="covered"/>), autour de <paramref name="center"/> (le personnage), au plus <paramref name="budgetMs"/>.
        /// </summary>
        public static void StepNext(AdventureMap map, Rect covered, double zoneForest, Vector2 center, double budgetMs, string decorKey = null)
        {
            Forget();
            if (_current == null || map == null || map.Indoor || map.Region == null) return;
            StreamingProfile profile = StreamingProfile.For(DeviceQuality.Tier);
            GroundRelief relief = StyleWorld.Relief;
            string key = KeyOf(decorKey ?? map.Signature, map.Envers, covered, zoneForest, profile, relief);
            if (key == _current._key) return;
            if (_next != null && (_next._key != key || _next._root == null)) DropNext();
            if (_next == null)
            {
                _next = new CellStreamView(key, map.Whole, map.Region, profile, relief, covered, map.Envers, zoneForest);
            }
            CellStreamView view = _next;
            view._terrain.Update(center.x, center.y, Time.unscaledTime);
            if (view._terrain.Idle)
            {
                // Relevé (journal du jeu, essai des portes) : les cases de la fenêtre voisine prêtes, en combien d'images et de temps.
                if (!view._prepLogged)
                    UnityEngine.Debug.Log("Cases du sol de la fenêtre voisine prêtes : " + view._prepFrames + " images, travail "
                        + (view._prepMs / 1000.0).ToString("0.0") + " s");
                view._prepLogged = true;
                return;
            }
            var clock = Stopwatch.StartNew();
            view._terrain.Work(() => clock.Elapsed.TotalMilliseconds >= budgetMs, view);
            view.LateStep();
            // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,8 s d'une image en montrant les cases du village préparées racine inactive) :
            // racine active, rien de montré (Concealment) ; ce qui vient d'être fait est caché aussitôt.
            view._concealment.Hide(view._root);
            view._prepMs += clock.Elapsed.TotalMilliseconds;
            view._prepFrames++;
        }

        /// <summary>
        /// V3.05 (8e partie) (portes sans écran) : cases du sol d'une zone du dehors gardées de côté en passant une porte (racine inactive),
        /// reprises au retour (même clé) ; null : aucune.
        /// </summary>
        private static CellStreamView _aside;

        /// <summary>V3.05 (8e partie) : ce que ces cases gardées de côté ne montrent plus.</summary>
        private readonly Concealment _concealment = new Concealment();

        /// <summary>V3.05 (8e partie) : jette les cases gardées de côté.</summary>
        public static void DropAside()
        {
            if (_aside == null) return;
            _aside.Destroy();
            _aside = null;
        }

        /// <summary>V3.05 (7e partie) : jette les cases préparées de la fenêtre voisine (sans toucher à la vue montrée).</summary>
        public static void DropNext()
        {
            if (_next == null) return;
            _next.Destroy();
            _next = null;
        }

        /// <summary>Une image : la caméra en <paramref name="camera"/> ; construit au plus le budget de temps de la machine.</summary>
        public static void Frame(Vector3 camera)
        {
            Forget();
            CellStreamView view = _current;
            if (view == null || !view._root.activeSelf) return;
            view._terrain.Update(camera.x, camera.z, Time.unscaledTime);
            double budget = view._terrain.Profile.BudgetMs;
            view._watch.Reset();
            view._watch.Start();
            Stopwatch watch = view._watch;
            view._terrain.Work(() => watch.Elapsed.TotalMilliseconds >= budget, view);
            view.LateStep();
            view._watch.Stop();
            view._lastMs = (float)view._watch.Elapsed.TotalMilliseconds;
            // Pire image des 300 dernières (environ 10 s), pour la ligne de mesure.
            if (++view._frames % 300 == 0) view._worstMs = 0f;
            view._worstMs = Mathf.Max(view._worstMs, view._lastMs);
        }

        /// <summary>Ligne de mesure (vérification, essais sur téléphone et PC modeste) : cases, mémoire, temps de construction.</summary>
        public static string Stats
        {
            get
            {
                CellStreamView v = _current;
                if (v == null) return "terrain de la région : aucun";
                CellStreamer s = v._terrain.Streamer;
                return string.Format(CultureInfo.InvariantCulture,
                    "cases {0} (ancrage {1}, détail prêt : {2}), {3:0.0} Mo, dernière image {4:0.00} ms, pire {5:0.00} ms (budget {6} ms), {7} changements",
                    s.Loaded.Count, s.Anchor.Name, s.DetailReady ? "oui" : "non", s.Bytes / 1048576.0, v._lastMs, v._worstMs, v._terrain.Profile.BudgetMs,
                    v._terrain.Commits);
            }
        }

        /// <summary>Réglages d'une classe de machine, en une ligne.</summary>
        public static string Describe(StreamingProfile p) => string.Format(CultureInfo.InvariantCulture,
            "{0} : détail {1} case(s) autour ({2} points par côté), vue {3} cases ({4} points), brume à {5:0} m, {6} ms par image, {7} Mo",
            p.Tier, p.DetailRadius, p.DetailResolution, p.ViewRadius, p.SimpleResolution, p.ViewMeters, p.BudgetMs, p.MemoryBudgetBytes >> 20);

        private MeshRenderer Make(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var mesh = new Mesh();
            mesh.MarkDynamic();
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            return renderer;
        }

        private void Fill(MeshRenderer renderer, TerrainPatch patch)
        {
            int n = patch.VertexCount;
            if (_vertices.Length < n)
            {
                _vertices = new Vector3[n];
                _normals = new Vector3[n];
                _uvs = new Vector2[n];
            }
            float[] p = patch.Positions, q = patch.Normals, t = patch.Uvs;
            for (int i = 0; i < n; i++)
            {
                _vertices[i] = new Vector3(p[3 * i], p[3 * i + 1], p[3 * i + 2]);
                _normals[i] = new Vector3(q[3 * i], q[3 * i + 1], q[3 * i + 2]);
                _uvs[i] = new Vector2(t[2 * i], t[2 * i + 1]);
            }
            Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            mesh.Clear();
            mesh.indexFormat = patch.WideIndices ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices, 0, n);
            mesh.SetNormals(_normals, 0, n);
            mesh.SetUVs(0, _uvs, 0, n);
            mesh.SetTriangles(patch.Indices, 0, patch.IndexCount, 0);
            renderer.gameObject.SetActive(false);   // préparé, pas encore montré
        }

        // Revue Codex de la PR #154 : publication atomique. Préparer remplit un objet de réserve (inactif, rien ne change à l'écran) ;
        // publier échange d'un coup les objets préparés avec ceux montrés (activer, désactiver, rendre au recyclage : rien qui puisse
        // échouer) ; oublier rend les objets préparés au recyclage.
        private readonly List<(bool Far, RegionCell Cell, int Block, MeshRenderer Renderer, bool Visible)> _staged =
            new List<(bool, RegionCell, int, MeshRenderer, bool)>();

        // Sous-lot V2.28d (1) : décor préparé avec sa case (calculé et construit, inactif, pendant la préparation de la case), montré à la
        // publication ; null : la case n'a plus de décor (quittée, déchargée ou hors de l'anneau de détail). Relecture de la PR #173 : la
        // publication n'échange que des objets déjà faits (rien qui puisse échouer) ; un échec de préparation est rattrapé par Discard.
        private readonly Dictionary<RegionCell, GameObject> _stagedDecor = new Dictionary<RegionCell, GameObject>();

        private MeshRenderer Spare() => _pool.Count > 0 ? _pool.Pop() : Make("Terrain");

        void ITerrainSink.StageCell(RegionCell cell, int ring, TerrainPatch patch)
        {
            MeshRenderer renderer = null;
            if (patch != null)
            {
                renderer = Spare();
                _staged.Add((false, cell, 0, renderer, patch.IndexCount > 0));   // inscrit avant de remplir : un échec le rend au recyclage (Discard)
                renderer.gameObject.name = "Case " + cell.Name + " anneau " + ring;
                Fill(renderer, patch);
                bool shadows = ring == 0 && _terrain.Profile.DetailShadows;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = ring == 0;
                // Sous-lot V2.28d (1) : le décor des cases de détail, calculé et construit ici, inactif (pendant la préparation de la case : le
                // budget de l'image est compté entre deux préparations, une case de forêt peut le dépasser de quelques millisecondes).
                if (ring == 0 && !_decor.ContainsKey(cell)) StageDecor(cell, BuildDecor(CellDecor.For(_whole, _grid, cell, _hole, abbeyKit: SpaceView.AbbeyReady, tier: DeviceQuality.Tier)));
                else if (ring == 0) StageDecor(cell, null, keep: true);
                else StageDecor(cell, null);
            }
            else
            {
                _staged.Add((false, cell, 0, null, false));
                StageDecor(cell, null);
            }
        }

        void ITerrainSink.StageFarBlock(int column, int row, TerrainPatch patch)
        {
            MeshRenderer renderer = Spare();
            _staged.Add((true, default(RegionCell), row * 1000 + column, renderer, patch.IndexCount > 0));
            renderer.gameObject.name = "Terrain lointain " + column + "," + row;
            Fill(renderer, patch);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void ITerrainSink.Publish()
        {
            foreach ((bool far, RegionCell cell, int block, MeshRenderer next, bool visible) in _staged)
            {
                MeshRenderer old;
                bool had = far ? _far.TryGetValue(block, out old) : _cells.TryGetValue(cell, out old);
                if (next != null)
                {
                    next.gameObject.SetActive(visible);
                    if (far) _far[block] = next;
                    else _cells[cell] = next;
                }
                else if (!far) _cells.Remove(cell);
                if (had)
                {
                    old.gameObject.SetActive(false);
                    _pool.Push(old);   // recyclage : le prochain morceau reprend l'objet et son maillage
                }
            }
            _staged.Clear();
            // Sous-lot V2.28d (1) : décor montré avec sa case de détail, retiré quand la case quitte l'anneau de détail ou se décharge.
            foreach (KeyValuePair<RegionCell, GameObject> d in _stagedDecor)
            {
                _decor.TryGetValue(d.Key, out GameObject old);
                if (old != null) DestroyDecor(old);
                if (d.Value == null) _decor.Remove(d.Key);
                else
                {
                    d.Value.SetActive(true);
                    _decor[d.Key] = d.Value;
                }
            }
            _stagedDecor.Clear();
        }

        /// <summary>Décor préparé d'une case (inactif) ; <paramref name="keep"/> : la case garde son décor actuel (rien à préparer).</summary>
        private void StageDecor(RegionCell cell, GameObject decor, bool keep = false)
        {
            if (_stagedDecor.TryGetValue(cell, out GameObject previous) && previous != null) DestroyDecor(previous);
            if (keep) _stagedDecor.Remove(cell);
            else _stagedDecor[cell] = decor;
        }

        /// <summary>
        /// Sous-lot V2.28d (1) : objets du décor d'une case : eau et ravins (plats, posés sur le relief), routes (rubans drapés sur le relief),
        /// arbres (un maillage de troncs et un de houppiers par case : cônes pour la forêt des Loups, boules taillées pour les feuillus),
        /// rochers des parois (modèles de l'atelier). Affichage seulement.
        /// </summary>
        private GameObject BuildDecor(CellDecorSet set)
        {
            var root = new GameObject("Décor " + set.Cell.Name);
            root.SetActive(false);   // préparé, pas encore montré
            root.transform.SetParent(_root.transform, false);
            // V3.15.4 : les pièces du kit de la vallée et de la forêt dont le centre est dans la case, hors de la fenêtre de la zone (falaises,
            // cabanes, tanière, pierres des druides, souches et troncs couchés) ; rien dans l'Envers. Une case peut n'avoir qu'elles.
            List<ValleyProp> valley = _envers ? new List<ValleyProp>()
                : ValleyLooks.ForCell(SpaceView.ValleyLayout(_whole), set.MinX, set.MinZ, set.MaxX, set.MaxZ, _hole).Where(p => SpaceView.ValleyReady(p.Piece)).ToList();
            // V3.15.6 : les pièces du kit de la mine, du fort, des terres corrompues et des passages dont le centre est dans la case, hors de
            // la fenêtre de la zone ; rien dans l'Envers. Une case peut n'avoir qu'elles.
            List<FortMineProp> fortMine = _envers ? new List<FortMineProp>()
                : FortMineLooks.ForCell(SpaceView.FortMineLayout(_whole), set.MinX, set.MinZ, set.MaxX, set.MaxZ, _hole).Where(p => SpaceView.FortMineReady(p.Piece)).ToList();
            // V3.15.5 : les pièces du kit des coteaux et des collines dont le centre est dans la case, hors de la fenêtre de la zone (château,
            // bergerie, enclos, cairns, cuves, charrettes, bêtes) ; rien dans l'Envers. Une case peut n'avoir qu'elles.
            List<CoteauxProp> coteaux = CoteauxProps(set);
            // V3.29.1 : la rive qui serpente et les chemins usés, avec la matière de la berge ; sans elle, l'eau nue et les rubans droits d'avant.
            bool soft = StyleWorld.RiverBank() != null && StyleWorld.SoftBank;
            if (soft) Soft(root, set);
            if (set.IsEmpty && valley.Count == 0 && fortMine.Count == 0 && coteaux.Count == 0) return root;
            var flat = new List<Vector3>();
            var flatTris = new List<int>();
            foreach (IReadOnlyList<(double X, double Z)> poly in set.Water) Fan(poly, 0.03f, false, flat, flatTris);
            // V3.00 (défaut 18 de l'essai du 3 décembre 2026 : « ruban bleu plat, sans reflet ni bord ») : l'eau des cases a des coordonnées de
            // texture (le sol, en mètres), comme celle de la zone : les rides de l'eau du catalogue s'y dessinent.
            AddMesh(root, "Eau", flat, flatTris, _water, false, StyleWorld.GroundUv(flat, StyleWorld.WaterUvMeters));
            flat = new List<Vector3>();
            flatTris = new List<int>();
            foreach (IReadOnlyList<(double X, double Z)> poly in set.Ice) Fan(poly, 0.03f, false, flat, flatTris);   // V2.44.3 : la bande du lac gelé
            AddMesh(root, "Glace du lac", flat, flatTris, _ice, false, StyleWorld.GroundUv(flat, StyleWorld.WaterUvMeters));
            flat = new List<Vector3>();
            flatTris = new List<int>();
            foreach (IReadOnlyList<(double X, double Z)> poly in set.Ravines) Fan(poly, 0.1f, true, flat, flatTris);
            // V3.00 (défaut 18 : « un fossé gris sans eau ») : le ravin a la terre des chemins, assombrie, au lieu d'un gris uni.
            AddMesh(root, "Ravins", flat, flatTris, _ravine, false, StyleWorld.GroundUv(flat, RavineUvMeters));
            var road = new List<Vector3>();
            var roadTris = new List<int>();
            var roadUv = new List<Vector2>();
            foreach (CellRoad r in set.Roads)
                if (!soft || r.Paved) Ribbon(r, road, roadTris, roadUv);
            AddMesh(root, "Routes", road, roadTris, _road, false, roadUv);
            var trunks = new List<Vector3>();
            var trunkTris = new List<int>();
            var crowns = new List<Vector3>();
            var crownTris = new List<int>();
            var needles = new List<Vector3>();
            var needleTris = new List<int>();
            foreach (CellTree t in set.Trees)
            {
                if (_envers) break;   // V2.94 : pas d'arbres simplifiés dans l'Envers (défaut 28)
                if (CountryView.Draws(_envers)) break;   // V3.29.2 : la campagne dessine les forêts, de près et de loin (sans elle, ces arbres simples restent)
                // V3.00 (défaut 17) : sous la fenêtre de la zone, près de son centre, les arbres des grandes forêts sont ceux, détaillés, de la
                // vue de la zone (SpaceView.RegionForest).
                if (CellDecor.ZoneOwns(t.X, t.Z, _hole, _zoneForest)) continue;
                float y = (float)_relief.Height(t.X, t.Z), s = (float)t.Scale;
                var foot = new Vector3((float)t.X, y, (float)t.Z);
                // V2.99 (défaut 17 de l'essai du 3 décembre 2026 : « sapins en cônes plats » à quelques mètres du héros, à l'ouest de la plaine) :
                // des arbres simplifiés plus vrais, toujours peu coûteux : tronc à six pans ; sapin en trois étages de cônes à huit pans, ombrés
                // en douceur ; feuillu en deux houppiers ronds décalés (au lieu de pyramides à quatre faces plates). Chacun tourné et étiré selon sa place.
                float turn = (float)((t.X * 12.9898 + t.Z * 78.233) % 6.283);
                Cone(foot, 0.22f * s, 0.16f * s, 2.4f * s, 6, turn, trunks, trunkTris);
                if (t.Wolves)
                {
                    for (int tier = 0; tier < 3; tier++)
                        Cone(foot + Vector3.up * ((1.5f + 1.9f * tier) * s), (2.1f - 0.5f * tier) * s, 0f, (3.4f - 0.4f * tier) * s, 8, turn + 0.4f * tier, needles, needleTris);
                }
                else
                {
                    Crown(foot + Vector3.up * (3.6f * s), 2.5f * s, 2.0f * s, turn, crowns, crownTris);
                    Crown(foot + new Vector3(0.9f * Mathf.Cos(turn), 4.6f, 0.9f * Mathf.Sin(turn)) * s, 1.7f * s, 1.5f * s, turn + 1f, crowns, crownTris);
                }
            }
            AddMesh(root, "Troncs", trunks, trunkTris, _trunk, true);
            AddMesh(root, "Feuillus", crowns, crownTris, _leaves, true);
            AddMesh(root, "Résineux", needles, needleTris, _needles, true);
            // Posées d'abord hors de toute racine (les bornes du modèle se mesurent sur ses rendus visibles, et la case est cachée pendant sa
            // préparation), puis rangées sous la case, à la même place : rien n'est dessiné entre les deux.
            System.Func<float, float, float> ground = (x, z) => (float)_relief.Height(x, z);
            foreach (ValleyProp prop in valley)
            {
                GameObject look = SpaceView.ValleyPose(null, prop, ground);
                if (look != null) look.transform.SetParent(root.transform, true);
            }
            // V3.29.0 : les éboulis des crêtes de la case, un seul dessin.
            if (!_envers) SpaceView.CragCell(_whole, _relief, set, _hole, (vertices, triangles, material, shadows, uvs) => AddMesh(root, "Éboulis", vertices, triangles, material, shadows, uvs));
            // La chute d'eau de la cascade, quand son pied est dans la case et hors de la fenêtre de la zone.
            if (!_envers)
                foreach (Waterfall fall in SpaceView.ValleyFalls(_whole))
                    if (WaterfallLooks.InCell(fall, set.MinX, set.MinZ, set.MaxX, set.MaxZ, _hole)) SpaceView.FallPose(root.transform, fall, ground, (float)WaterfallLooks.WaterSurface(true, false));
            foreach (CellRock rock in set.Rocks)
            {
                // V3.15.8 : le kit n'est interrogé (et ne parle dans le journal) que pour un rocher de paroi de falaise : rien dans les zones sans falaise.
                bool wall = !_envers && ValleyLooks.CliffRock(rock.Id);
                bool cliffs = wall && SpaceView.ValleyReady(ValleyPiece.Cliff);
                if (cliffs && ValleyLooks.CliffRock(rock.Id)) continue;   // V3.15.4 : la falaise a ses pans de roche
                if (wall && !cliffs) SpaceView.ValleyFallback(rock.Id.LastIndexOf('/') < 0 ? rock.Id : rock.Id.Substring(0, rock.Id.LastIndexOf('/')), "case");   // V3.15.8
                var at = new Vector3((float)rock.X, (float)_relief.Height(rock.X, rock.Z), (float)rock.Z);
                GameObject cellRock = StyleLook.Decor(root.transform, StyleSlot.Rock, rock.Id, at, 0f, (float)rock.Size * (1.0f + 0.003f * StyleRules.Variant(rock.Id + "/taille", 100)));
                RockLook(rock.Id, cellRock);   // V3.15.8 : même teinte que les rochers de la zone
            }
            // V3.15.1 : les modules de l'abbaye en ruine hors de la fenêtre de la zone. Posés d'abord hors de toute racine (les bornes du
            // modèle se mesurent sur ses rendus visibles, et la case comme la racine des cases peuvent être cachées pendant la préparation),
            // puis rangés sous la case, à la même place : rien n'est dessiné entre les deux.
            foreach (CellRuin ruin in set.Ruins)
            {
                GameObject look = SpaceView.AbbeyPose(null, ruin.Obstacle, ruin.Module, (x, z) => (float)_relief.Height(x, z));
                if (look != null) look.transform.SetParent(root.transform, true);
            }
            // V3.15.6 : de même pour les pièces du kit de la mine et du fort (posées hors de toute racine, puis rangées sous la case).
            System.Func<float, float, float> fortMineGround = (x, z) => (float)_relief.Height(x, z);
            foreach (FortMineProp prop in fortMine)
            {
                GameObject look = SpaceView.FortMinePose(null, prop, fortMineGround);
                if (look != null) look.transform.SetParent(root.transform, true);
            }
            // V3.15.5 : de même pour les pièces du kit des coteaux et des collines.
            if (coteaux.Count > 0)
            {
                foreach (CoteauxProp prop in coteaux)   // même sol que la vallée (ground, plus haut)
                {
                    GameObject look = SpaceView.CoteauxPose(null, prop, ground);
                    if (look != null) look.transform.SetParent(root.transform, true);
                }
            }
            return root;
        }

        /// <summary>V3.29.1 : rives et chemins de l'aire entière, en calcul ou prêts ; décors de cases posés avant eux, à compléter.</summary>
        private readonly System.Threading.Tasks.Task<SpaceView.Edges> _edges;
        private readonly List<(GameObject Root, CellDecorSet Set)> _late = new List<(GameObject, CellDecorSet)>();

        /// <summary>
        /// V3.29.1 : la rive de l'eau de la case et ses chemins de terre, un seul maillage chacun : la même ligne d'eau et le même tracé que de près
        /// (<see cref="ShoreLooks.Far"/>, <see cref="PathLooks.Far"/>), fondus dans l'herbe. Pas encore calculés : la case les reçoit plus tard
        /// (<see cref="LateStep"/>), le fil du jeu ne les attend pas.
        /// </summary>
        private void Soft(GameObject root, CellDecorSet set)
        {
            if (!_edges.IsCompleted)
            {
                _late.Add((root, set));
                return;
            }
            if (_edges.Status != System.Threading.Tasks.TaskStatus.RanToCompletion) return;
            var rect = (set.MinX, set.MinZ, set.MaxX, set.MaxZ);
            Place("Rives", _edges.Result.Shore.Far(rect, _hole, WaterfallLooks.CellWater), StyleWorld.FarBank());
            Place("Chemins", _edges.Result.Paths.Far(rect, _hole, (x, z) => _relief.Height(x, z)), StyleWorld.RiverBank());

            void Place(string name, ShoreMesh shape, Material material)
            {
                if (shape.Triangles.Count == 0) return;
                Mesh mesh = SpaceView.MeshOf(root.name + " " + name, shape);
                _meshes.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>V3.29.1 : une case par image reçoit la rive et les chemins qui n'étaient pas prêts avec elle.</summary>
        private void LateStep()
        {
            if (_late.Count == 0 || !_edges.IsCompleted) return;
            (GameObject root, CellDecorSet set) = _late[_late.Count - 1];
            _late.RemoveAt(_late.Count - 1);
            if (root != null) Soft(root, set);   // nulle : la case a été quittée entre-temps
        }

        /// <summary>V3.15.5 : les pièces du kit des coteaux et des collines de la case (<see cref="CoteauxLooks.ForCell"/>) dont le modèle est là ; aucune dans l'Envers.</summary>
        private List<CoteauxProp> CoteauxProps(CellDecorSet set)
        {
            var result = new List<CoteauxProp>();
            if (_envers) return result;   // rien du kit dans l'Envers
            foreach (CoteauxProp prop in CoteauxLooks.ForCell(SpaceView.CoteauxLayout(_whole), set.MinX, set.MinZ, set.MaxX, set.MaxZ, _hole))
                if (SpaceView.CoteauxReady(prop.Piece)) result.Add(prop);
            return result;
        }

        /// <summary>Pas de la subdivision des polygones drapés (m) : revue Codex de la PR #173, le ravin suit le relief au lieu de le couper.</summary>
        private const double DrapeStep = 4.0;

        private void Fan(IReadOnlyList<(double X, double Z)> poly, float lift, bool drape, List<Vector3> vertices, List<int> triangles)
        {
            if (poly.Count < 3) return;
            // Revue Codex de la PR #173 : un polygone drapé est subdivisé (même nombre de pas pour tous ses triangles, donc sans fente entre
            // eux), chaque sommet posé sur le relief ; l'eau, plate, garde ses grands triangles.
            int steps = 1;
            if (drape)
            {
                double longest = 0;
                for (int i = 0; i < poly.Count; i++)
                    for (int k = i + 1; k < poly.Count; k++)
                    {
                        double dx = poly[k].X - poly[i].X, dz = poly[k].Z - poly[i].Z;
                        longest = System.Math.Max(longest, dx * dx + dz * dz);
                    }
                steps = Mathf.Clamp(Mathf.CeilToInt((float)(System.Math.Sqrt(longest) / DrapeStep)), 1, 64);
            }
            (double X, double Z) o = poly[0];
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                (double X, double Z) p1 = poly[i], p2 = poly[i + 1];
                // Vers le haut quel que soit le sens du polygone. Revue Codex de la PR #173 : dans Unity, la face avant de (a, b, c) a pour
                // normale Cross(b − a, c − a) ; on garde l'ordre quand elle monte, on l'inverse sinon (Eau.shader : Cull Back).
                bool up = (p1.Z - o.Z) * (p2.X - o.X) - (p1.X - o.X) * (p2.Z - o.Z) > 0;
                int start = vertices.Count;
                // Grille barycentrique : rangée r (0 à steps), colonne c (0 à steps − r) ; sommet = o + (p1 − o)·c/n + (p2 − o)·r/n.
                for (int r = 0; r <= steps; r++)
                    for (int c = 0; c <= steps - r; c++)
                    {
                        double x = o.X + (p1.X - o.X) * c / steps + (p2.X - o.X) * r / steps;
                        double z = o.Z + (p1.Z - o.Z) * c / steps + (p2.Z - o.Z) * r / steps;
                        vertices.Add(new Vector3((float)x, (drape ? (float)_relief.Height(x, z) : 0f) + lift, (float)z));
                    }
                int Index(int r, int c) => start + r * (steps + 1) - r * (r - 1) / 2 + c;
                void Tri(int a, int b, int c)
                {
                    triangles.Add(a);
                    triangles.Add(up ? b : c);
                    triangles.Add(up ? c : b);
                }
                for (int r = 0; r < steps; r++)
                    for (int c = 0; c < steps - r; c++)
                    {
                        Tri(Index(r, c), Index(r, c + 1), Index(r + 1, c));
                        if (c + 1 < steps - r) Tri(Index(r, c + 1), Index(r + 1, c + 1), Index(r + 1, c));
                    }
            }
        }

        /// <summary>V2.94 : longueur (m) d'une répétition de la terre battue sur les routes de la région.</summary>
        private const float RoadTile = 4f;

        private void Ribbon(CellRoad road, List<Vector3> vertices, List<int> triangles, List<Vector2> uvs)
        {
            float half = (float)road.Width / 2f;
            var samples = new List<(double X, double Z, double Nx, double Nz, double Along)>();
            double along = 0;
            for (int i = 0; i + 1 < road.Points.Count; i++)
            {
                var a = road.Points[i];
                var b = road.Points[i + 1];
                double len = System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                if (len < 1e-6) continue;
                double nx = -(b.Z - a.Z) / len, nz = (b.X - a.X) / len;
                int n = Mathf.Max(1, Mathf.CeilToInt((float)(len / 4.0)));
                for (int k = samples.Count == 0 ? 0 : 1; k <= n; k++) samples.Add((a.X + (b.X - a.X) * k / n, a.Z + (b.Z - a.Z) * k / n, nx, nz, along + len * k / n));
                along += len;
            }
            if (samples.Count < 2) return;
            int start = vertices.Count;
            foreach ((double x, double z, double nx, double nz, double d) in samples)
                for (int k = 0; k < 2; k++)
                {
                    float side = k == 0 ? -half : half;
                    double px = x + nx * side, pz = z + nz * side;
                    vertices.Add(new Vector3((float)px, (float)_relief.Height(px, pz) + 0.06f, (float)pz));
                    uvs.Add(new Vector2(k == 0 ? 0f : (float)road.Width / RoadTile, (float)d / RoadTile));   // V2.94 : terre battue répétée
                }
            for (int k = 0; k + 1 < samples.Count; k++)
            {
                int a = start + 2 * k;
                // Normale vers le haut (revue Codex de la PR #173 : Cross(b − a, c − a) monte) : a et a + 2 du côté −normale, a + 1 et a + 3
                // du côté +normale, la normale étant la perpendiculaire à gauche de la route.
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
                triangles.Add(a + 1); triangles.Add(a + 3); triangles.Add(a + 2);
            }
        }

        /// <summary>
        /// V2.99 (défaut 17) : cône (ou tronc de cône si <paramref name="top"/> &gt; 0) à <paramref name="sides"/> pans, posé en
        /// <paramref name="foot"/> ; les pans partagent leurs sommets (ombre douce, plus de faces plates).
        /// </summary>
        private static void Cone(Vector3 foot, float radius, float top, float height, int sides, float turn, List<Vector3> vertices, List<int> triangles)
        {
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = turn + i * Mathf.PI * 2f / sides;
                vertices.Add(foot + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            if (top > 0f)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = turn + i * Mathf.PI * 2f / sides;
                    vertices.Add(foot + new Vector3(Mathf.Cos(a) * top, height, Mathf.Sin(a) * top));
                }
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    triangles.Add(start + i); triangles.Add(start + sides + i); triangles.Add(start + j);
                    triangles.Add(start + j); triangles.Add(start + sides + i); triangles.Add(start + sides + j);
                }
                return;
            }
            int tip = vertices.Count;
            vertices.Add(foot + Vector3.up * height);
            for (int i = 0; i < sides; i++)
            {
                triangles.Add(start + i);
                triangles.Add(tip);
                triangles.Add(start + (i + 1) % sides);
            }
            // Le dessous (vu d'en bas sur une pente) : un disque.
            int under = vertices.Count;
            vertices.Add(foot);
            for (int i = 0; i < sides; i++)
            {
                triangles.Add(under);
                triangles.Add(start + i);
                triangles.Add(start + (i + 1) % sides);
            }
        }

        /// <summary>V2.99 (défaut 17) : houppier rond à huit pans (deux cônes base contre base), de rayon <paramref name="radius"/>, centré en <paramref name="center"/>.</summary>
        private static void Crown(Vector3 center, float radius, float half, float turn, List<Vector3> vertices, List<int> triangles)
        {
            const int sides = 8;
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = turn + i * Mathf.PI * 2f / sides;
                vertices.Add(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            int up = vertices.Count;
            vertices.Add(center + Vector3.up * half);
            int down = vertices.Count;
            vertices.Add(center - Vector3.up * half * 0.8f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                triangles.Add(start + i); triangles.Add(up); triangles.Add(start + j);
                triangles.Add(start + j); triangles.Add(down); triangles.Add(start + i);
            }
        }

        /// <summary>V3.00 : pas (m) de la terre des ravins.</summary>
        private const float RavineUvMeters = 4f;

        private void AddMesh(GameObject parent, string name, List<Vector3> vertices, List<int> triangles, Material material, bool shadows, List<Vector2> uvs = null)
        {
            if (vertices.Count == 0 || triangles.Count == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var mesh = new Mesh { name = parent.name + " " + name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            if (uvs != null && uvs.Count == vertices.Count) mesh.uv = uvs.ToArray();   // V2.94 : routes texturées
            mesh.RecalculateNormals();
            if (uvs != null && uvs.Count == vertices.Count) mesh.RecalculateTangents();   // relief de la terre battue
            mesh.RecalculateBounds();
            if (uvs != null && uvs.Count == vertices.Count) mesh.RecalculateUVDistributionMetrics();   // V3.02 (1/n) : mesure des UV pour le chargement progressif des mipmaps
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows && _terrain.Profile.DetailShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private void DestroyDecor(GameObject root)
        {
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && _meshes.Remove(f.sharedMesh)) Object.Destroy(f.sharedMesh);
            Object.Destroy(root);
        }

        void ITerrainSink.Discard()
        {
            foreach (GameObject decor in _stagedDecor.Values) if (decor != null) DestroyDecor(decor);
            _stagedDecor.Clear();
            foreach ((bool far, RegionCell cell, int block, MeshRenderer renderer, bool visible) in _staged)
                if (renderer != null)
                {
                    renderer.gameObject.SetActive(false);
                    _pool.Push(renderer);
                }
            _staged.Clear();
        }

        /// <summary>
        /// Relecture indépendante de la PR #154 : la racine a été détruite par Unity (changement de scène, arrêt du mode jeu) alors que le
        /// statique la garde : on libère les maillages et le matériau, et le terrain sera refait au prochain <see cref="Use"/>.
        /// </summary>
        private static void Forget()
        {
            if (_current == null || _current._root != null) return;
            _current.Destroy();
            _current = null;
            StyleWorld.ViewDistance = 0f;
        }

        private readonly Dictionary<Material, Material> _rockMaterials = new Dictionary<Material, Material>();
        private readonly List<Material> _rockOwned = new List<Material>();

        /// <summary>V3.15.8 : un rocher du catalogue d'une case prend la teinte des rochers (<see cref="RockLooks"/>), une copie par matériau, rendue avec la vue.</summary>
        private void RockLook(string id, GameObject rock)
        {
            if (rock == null || !RockLooks.Tinted(id)) return;
            StyleLook.Retint(rock, SpaceView.RockTint, _rockMaterials, _rockOwned, "rocher, V3.15.8");
        }

        private void Destroy()
        {
            _terrain.Cancel();
            foreach (Mesh mesh in _meshes) if (mesh != null) Object.Destroy(mesh);   // objets recyclés (inactifs) compris
            _meshes.Clear();
            _staged.Clear();
            _stagedDecor.Clear();
            _decor.Clear();   // leurs objets sont sous la racine, détruite ci-dessous ; leurs maillages, avec les autres
            _cells.Clear();
            _far.Clear();
            _pool.Clear();
            if (_root != null) Object.Destroy(_root);
            if (_material != null) Object.Destroy(_material);
            foreach (Material m in _rockOwned) if (m != null) Object.Destroy(m);
            _rockOwned.Clear();
            _rockMaterials.Clear();
            foreach (Material m in new[] { _ravine, _road, _trunk, _leaves, _needles }) if (m != null) Object.Destroy(m);
            if (_water != null && _water != StyleWorld.Water()) Object.Destroy(_water);
            if (_ice != null && _ice != _water && _ice != StyleWorld.Water()) Object.Destroy(_ice);
        }
    }
}
