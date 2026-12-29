using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// V2.44.3 (décision de Damien du 20 novembre 2026 : toits enneigés par shader sur tous les bâtiments, sans crédit) : neige posée sur
    /// le décor. Tant qu'il neige (<see cref="SeasonView.SnowShown"/>), chaque modèle opaque du décor (bâtiments, toits, rochers, murets,
    /// objets, sol de la région) reçoit un double qui le redessine avec « EdS/Neige » (une fois par sous-maillage) : le shader ne blanchit
    /// que les faces tournées vers le haut. Règles (portables, testées) : <see cref="WinterLook"/>. Relecture indépendante de la PR #232 :
    /// le double suit son modèle à chaque image (coupé, en fondu parce qu'il cache le joueur : sa neige aussi) et le fondu des obstacles
    /// l'ignore ; aucun modèle animé (bêtes, objets tenus) ; aucune allocation par image. Affichage seulement.
    /// </summary>
    public sealed class SnowCover
    {
        private readonly Dictionary<MeshRenderer, MeshRenderer> _overlays = new Dictionary<MeshRenderer, MeshRenderer>();
        private readonly HashSet<MeshRenderer> _refused = new HashSet<MeshRenderer>();
        private readonly List<MeshRenderer> _dead = new List<MeshRenderer>();
        private readonly List<(string Shader, int Queue)> _materials = new List<(string Shader, int Queue)>();
        private Material _material;
        private bool _tried;
        private float _sinceScan = float.MaxValue;

        /// <summary>
        /// Chaque image : chaque double suit son modèle (montré seulement s'il neige, le modèle affiché et opaque) ; toutes les
        /// <see cref="WinterLook.RescanSeconds"/> s, les nouveaux modèles des deux racines en reçoivent un. Rien dans une pièce.
        /// </summary>
        /// <param name="stalls">Essai du 22 décembre 2026 : les bâches et le dehors des étals d'artisan (<see cref="StallView.SnowRoot"/>), ou null.</param>
        /// <param name="feast">V3.25.5 : le décor des noces dehors (<see cref="WeddingView.SnowRoot"/>), ou null.</param>
        public void Sync(float deltaTime, bool indoors, Transform decor, Transform region, Transform stalls = null, Transform feast = null)
        {
            bool snowing = !indoors && SeasonView.SnowShown > 0.001f && Material() != null;
            if (snowing) Lay();
            Follow(snowing);
            if (!snowing) return;
            // V2.89 (essai automatique du 1er décembre 2026 : dehors, une saccade de plus de 100 ms toutes les 2,0 s, l'hiver) : la recherche
            // ne parcourt plus toute la hiérarchie du décor et de la région d'un coup ; elle avance par morceaux, au plus
            // WinterLook.ScanBudgetMs par image, et la suivante part RescanSeconds après la fin de la précédente.
            if (_walk.Count > 0)
            {
                Walk();
                return;
            }
            _sinceScan += deltaTime;
            if (_sinceScan < WinterLook.RescanSeconds) return;
            _sinceScan = 0f;
            Prune();
            if (decor != null) _walk.Push((decor, true));
            if (region != null) _walk.Push((region, false));
            if (stalls != null) _walk.Push((stalls, false));
            if (feast != null) _walk.Push((feast, false));
            Walk();
        }

        /// <summary>V2.89 : nœuds du décor et de la région qui restent à examiner dans la recherche en cours (parcours en profondeur).</summary>
        private readonly Stack<(Transform Node, bool Decor)> _walk = new Stack<(Transform, bool)>();

        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

        /// <summary>
        /// V2.89 : avance la recherche en cours, au plus <see cref="WinterLook.ScanBudgetMs"/> ms : chaque nœud actif reçoit sa neige s'il a un
        /// modèle (Consider), sa couche s'il est un Terrain du décor (Layer), et ses enfants actifs passent dans la file. Un nœud détruit entre-temps est
        /// sauté ; un nœud inactif et ses enfants aussi (comme la recherche d'avant, qui ne prenait que les modèles actifs).
        /// </summary>
        private void Walk()
        {
            _clock.Restart();
            int done = 0;
            while (_walk.Count > 0)
            {
                // Le chronomètre est lu tous les 8 nœuds, et après chaque double créé (relecture indépendante de la PR #303 : créer un
                // double coûte bien plus qu'examiner un nœud).
                if ((++done & 7) == 0 && _clock.Elapsed.TotalMilliseconds >= WinterLook.ScanBudgetMs) break;
                (Transform t, bool decor) = _walk.Pop();
                // Relecture indépendante de la PR #303 : l'activité dans la hiérarchie (un ancêtre désactivé après l'empilement de ses
                // enfants les écarte, comme la recherche d'avant) ; TryGetComponent n'alloue rien quand le composant manque (éditeur).
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (t.TryGetComponent(out MeshRenderer r) && Consider(r)) done |= 7;   // le prochain tour relit le chronomètre
                if (decor && t.TryGetComponent(out Terrain terrain)) Layer(terrain);   // le sol du catalogue n'est cherché que dans le décor
                for (int i = t.childCount - 1; i >= 0; i--) _walk.Push((t.GetChild(i), decor));
            }
        }

        /// <summary>
        /// La neige d'un sol peint (un <c>Terrain</c>). Relecture indépendante de la PR #429 (230 000 triangles d'un bloc, dessinés en entier à chaque
        /// image et posés en une seule) : des tuiles, triées par la caméra, chacune dans la finesse de sa distance ; les maillages se font un à un, les
        /// plus proches d'abord, au plus <see cref="LayBudgetMs"/> par image, et leur mémoire est rendue au processeur.
        /// </summary>
        private sealed class Cover
        {
            public GameObject Root;
            public Material Ground, Paving;
            public SnowSheet Sheet;
            public MeshFilter[] Filters;
            public MeshRenderer[] Drawn;
            public Mesh[][] Meshes;     // par tuile, par finesse ; null : pas encore faite
            public int[] Wanted, Shown;
            public float OwnError;      // finesse du sol hors de l'hiver
            public bool On;
        }

        private readonly Dictionary<Terrain, Cover> _terrains = new Dictionary<Terrain, Cover>();
        private readonly List<Terrain> _deadTerrains = new List<Terrain>();

        /// <summary>Nappes en calcul sur un fil (les hauteurs du sol, copiées au départ).</summary>
        private readonly Dictionary<Terrain, System.Threading.Tasks.Task<SnowSheet>> _sheets = new Dictionary<Terrain, System.Threading.Tasks.Task<SnowSheet>>();

        /// <summary>Calculs en échec par sol : refait une fois, puis ce sol reste sans neige (jamais de relance sans fin).</summary>
        private readonly Dictionary<Terrain, int> _failures = new Dictionary<Terrain, int>();
        private const int MostFailures = 2;

        private readonly List<Terrain> _done = new List<Terrain>();
        private readonly System.Diagnostics.Stopwatch _laying = new System.Diagnostics.Stopwatch();

        /// <summary>Temps (ms) donné par image aux maillages de la neige du sol (au moins un).</summary>
        private const double LayBudgetMs = 1.0;

        private static readonly int GroundId = Shader.PropertyToID("_Sol"), PlaceId = Shader.PropertyToID("_CheminsPlace");

        private static SnowDetail Detail => SnowDetail.For(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);

        /// <summary>
        /// Revue Codex de la PR #232 : le sol du catalogue est un Terrain d'Unity (pas de MeshRenderer) : il reçoit une nappe de neige, une fois par
        /// terrain. Essai du 23 décembre 2026 (« la neige trouée ») : elle prend les points mêmes du sol (<see cref="SnowSheet"/>) au lieu d'une
        /// hauteur tous les 2,4 m ; calculée sur un fil de calcul ; un sol encore plat, en calcul lui-même, ou caché, est revu à la recherche suivante.
        /// </summary>
        private void Layer(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null || _terrains.ContainsKey(terrain) || _sheets.ContainsKey(terrain)) return;
            if (_failures.TryGetValue(terrain, out int failures) && failures >= MostFailures) return;
            if (GroundSkin.Ours(terrain.materialTemplate)) return;   // V3.26.5 : « EdS/Sol » porte sa neige : ni nappe à dessiner, ni sol plus fin
            TerrainData data = terrain.terrainData;
            if (!terrain.drawHeightmap || !StyleWorld.GroundReady(data)) return;
            Vector3 size = data.size;
            int side = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, side, side);
            SnowDetail detail = Detail;
            _sheets[terrain] = System.Threading.Tasks.Task.Run(() => SnowSheet.Build(heights, size.x, size.z, size.y, detail));
        }

        /// <summary>Prend les nappes calculées, puis fait les maillages qui manquent autour de la caméra, dans le budget de l'image.</summary>
        private void Lay()
        {
            if (_sheets.Count > 0)
            {
                _done.Clear();
                foreach (KeyValuePair<Terrain, System.Threading.Tasks.Task<SnowSheet>> e in _sheets)
                    if (e.Key == null || e.Value.IsCompleted) _done.Add(e.Key);
                foreach (Terrain terrain in _done)
                {
                    System.Threading.Tasks.Task<SnowSheet> work = _sheets[terrain];
                    _sheets.Remove(terrain);
                    if (terrain == null || terrain.terrainData == null) continue;   // décor quitté entre-temps
                    if (work.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) Spread(terrain, work.Result);
                    else
                    {
                        _failures[terrain] = _failures.TryGetValue(terrain, out int before) ? before + 1 : 1;
                        Debug.LogWarning("Neige du sol non calculée (essai " + _failures[terrain] + " sur " + MostFailures + " : "
                            + work.Exception?.GetBaseException().Message + ")");
                    }
                }
            }
            if (_terrains.Count == 0) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            SnowDetail detail = Detail;
            _laying.Restart();
            foreach (KeyValuePair<Terrain, Cover> e in _terrains)
                if (e.Key != null && e.Key.drawHeightmap && e.Value.Root != null) Tiles(e.Value, eye - e.Key.transform.position, detail);   // un décor caché attend
        }

        /// <summary>La finesse de chaque tuile d'après la caméra (<paramref name="eye"/>, depuis le coin du sol), et les maillages qui manquent, les plus proches d'abord.</summary>
        private void Tiles(Cover c, Vector3 eye, SnowDetail detail)
        {
            IReadOnlyList<SnowTile> tiles = c.Sheet.Tiles;
            for (int i = 0; i < c.Drawn.Length; i++)
            {
                c.Wanted[i] = detail.LevelAt(tiles[i].Distance(eye.x, eye.y, eye.z), c.Shown[i]);
                if (c.Shown[i] != c.Wanted[i] && c.Meshes[i][c.Wanted[i]] != null) Show(c, i);
            }
            while (_laying.Elapsed.TotalMilliseconds < LayBudgetMs)
            {
                int next = -1;
                double near = double.MaxValue;
                for (int i = 0; i < c.Drawn.Length; i++)
                {
                    if (c.Shown[i] == c.Wanted[i]) continue;
                    double d = tiles[i].Distance(eye.x, eye.y, eye.z);
                    if (d >= near) continue;
                    near = d;
                    next = i;
                }
                if (next < 0) return;
                c.Meshes[next][c.Wanted[next]] = MeshOf(tiles[next], c.Wanted[next]);
                Show(c, next);
            }
        }

        private static void Show(Cover c, int tile)
        {
            c.Shown[tile] = c.Wanted[tile];
            c.Filters[tile].sharedMesh = c.Meshes[tile][c.Shown[tile]];
            if (!c.Drawn[tile].enabled) c.Drawn[tile].enabled = c.On;
        }

        private static Mesh MeshOf(SnowTile tile, int level)
        {
            SnowMesh m = tile.Levels[level];
            int n = m.VertexCount;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(m.Positions[3 * i], m.Positions[3 * i + 1], m.Positions[3 * i + 2]);
                normals[i] = new Vector3(m.Normals[3 * i], m.Normals[3 * i + 1], m.Normals[3 * i + 2]);
            }
            var mesh = new Mesh { name = "Neige du sol" };
            if (n > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = m.Triangles;
            // La boîte compte la hauteur que le shader ajoute au loin : la caméra ne coupe pas une tuile encore visible.
            float lift = (float)(SnowSheet.FarLiftMost + 0.1);
            var low = new Vector3(tile.MinX, tile.MinY - 0.1f, tile.MinZ);
            var high = new Vector3(tile.MaxX, tile.MaxY + lift, tile.MaxZ);
            mesh.bounds = new Bounds((low + high) * 0.5f, high - low);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Crée les tuiles, vides : leurs maillages viennent image après image (<see cref="Tiles"/>).</summary>
        private void Spread(Terrain terrain, SnowSheet sheet)
        {
            int n = sheet.Tiles.Count;
            var root = new GameObject(WinterLook.OverlayName + " (sol)");
            root.transform.SetParent(terrain.transform.parent, false);
            root.transform.position = terrain.transform.position;
            (Material ground, Material paving) = GroundMaterials(terrain, _material);
            var c = new Cover
            {
                Root = root, Ground = ground, Paving = paving, Sheet = sheet, Filters = new MeshFilter[n], Drawn = new MeshRenderer[n], Meshes = new Mesh[n][],
                Wanted = new int[n], Shown = new int[n], OwnError = terrain.heightmapPixelError,
            };
            for (int i = 0; i < n; i++)
            {
                var tile = new GameObject(WinterLook.OverlayName);
                tile.transform.SetParent(root.transform, false);
                c.Filters[i] = tile.AddComponent<MeshFilter>();
                MeshRenderer drawn = c.Drawn[i] = tile.AddComponent<MeshRenderer>();
                drawn.sharedMaterial = ground;
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                drawn.receiveShadows = true;
                drawn.enabled = false;
                c.Meshes[i] = new Mesh[sheet.Tiles[i].Levels.Count];
                c.Shown[i] = -1;
            }
            _terrains[terrain] = c;
            foreach (KeyValuePair<MeshRenderer, MeshRenderer> e in _overlays)   // les rues pavées de ce décor, enneigées avant lui
                if (e.Key != null && e.Value != null && Paving(e.Key) && e.Key.transform.parent == terrain.transform.parent) Dress(e.Value, paving);
        }

        private static (Material Ground, Material Paving) GroundMaterials(Terrain terrain, Material model)
        {
            TerrainData data = terrain.terrainData;
            var ground = new Material(model);
            var paving = new Material(model);
            Texture2D[] paint = data.alphamapLayers >= WinterLook.PathLayers ? data.alphamapTextures : null;
            bool paths = paint != null && paint.Length > 0 && paint[0] != null;
            Vector3 at = terrain.transform.position, size = data.size;
            foreach (Material m in new[] { ground, paving })
            {
                if (paths) m.SetTexture("_Chemins", paint[0]);
                m.SetVector(PlaceId, new Vector4(at.x, at.z, 1f / size.x, 1f / size.z));
            }
            float error = Mathf.Min(terrain.heightmapPixelError, SnowSheet.GroundError);
            ground.SetVector(GroundId, new Vector4((float)Detail.Lift, error * (float)SnowSheet.FarLiftShare, (float)SnowSheet.FarLiftMost, paths ? 1f : 0f));
            paving.SetVector(GroundId, new Vector4(0f, 0f, 0f, paths ? 1f : 0f));
            return (ground, paving);
        }

        /// <summary>Tant qu'il neige : les tuiles faites se montrent, et le sol se dessine plus finement (la neige est à 3 cm de lui) ; ensuite, comme avant.</summary>
        private static void Switch(Terrain terrain, Cover c, bool snowing)
        {
            if (c.On == snowing) return;
            c.On = snowing;
            terrain.heightmapPixelError = snowing ? Mathf.Min(c.OwnError, SnowSheet.GroundError) : c.OwnError;
            for (int i = 0; i < c.Drawn.Length; i++)
                if (c.Drawn[i] != null) c.Drawn[i].enabled = snowing && c.Shown[i] >= 0;
        }

        private static void Drop(Terrain terrain, Cover c)
        {
            if (terrain != null) terrain.heightmapPixelError = c.OwnError;
            if (c.Root != null) Object.Destroy(c.Root);
            foreach (Mesh[] levels in c.Meshes)   // même quand leur décor les a déjà quittés (revue Codex de la PR #232)
                foreach (Mesh m in levels)
                    if (m != null) Object.Destroy(m);
            if (c.Ground != null) Object.Destroy(c.Ground);
            if (c.Paving != null) Object.Destroy(c.Paving);
        }

        private static bool Paving(MeshRenderer r) => r.gameObject.name.StartsWith(WinterLook.PavingName, System.StringComparison.Ordinal);

        private static void Dress(MeshRenderer overlay, Material material)
        {
            Material[] all = overlay.sharedMaterials;
            for (int i = 0; i < all.Length; i++) all[i] = material;
            overlay.sharedMaterials = all;
        }

        /// <summary>La neige de <paramref name="r"/> : tassée sur les rues pavées dont le sol a déjà sa nappe, ordinaire ailleurs.</summary>
        private Material MaterialFor(MeshRenderer r)
        {
            if (Paving(r))
                foreach (KeyValuePair<Terrain, Cover> e in _terrains)
                    if (e.Key != null && e.Key.transform.parent == r.transform.parent) return e.Value.Paving;
            return _material;
        }

        /// <summary>Détruit les doubles et le matériau (décor quitté).</summary>
        public void Clear()
        {
            foreach (MeshRenderer o in _overlays.Values)
                if (o != null) Object.Destroy(o.gameObject);
            _overlays.Clear();
            _refused.Clear();
            foreach (KeyValuePair<Terrain, Cover> e in _terrains) Drop(e.Key, e.Value);
            _terrains.Clear();
            _sheets.Clear();
            _failures.Clear();
            if (_material != null) Object.Destroy(_material);
            _material = null;
            _tried = false;
            _sinceScan = float.MaxValue;
            _walk.Clear();
        }

        private Material Material()
        {
            if (_tried) return _material;
            _tried = true;
            Material loaded = Resources.Load<Material>("EdsNeige");
            if (loaded != null) _material = new Material(loaded);
            else
            {
                Shader shader = Shader.Find("EdS/Neige");
                if (shader != null && shader.isSupported) _material = new Material(shader);
            }
            if (_material != null) _material.enableInstancing = true;
            return _material;
        }

        private void Follow(bool snowing)
        {
            foreach (KeyValuePair<Terrain, Cover> e in _terrains)
                if (e.Key != null) Switch(e.Key, e.Value, snowing);
            foreach (KeyValuePair<MeshRenderer, MeshRenderer> e in _overlays)
            {
                if (e.Key == null || e.Value == null) continue;
                Material first = e.Key.sharedMaterial;
                bool shown = WinterLook.OverlayShown(snowing, e.Key.enabled, first != null ? first.renderQueue : WinterLook.CutoutQueue);
                if (e.Value.enabled != shown) e.Value.enabled = shown;
            }
        }

        private void Prune()
        {
            _dead.Clear();
            foreach (KeyValuePair<MeshRenderer, MeshRenderer> e in _overlays)
                if (e.Key == null || e.Value == null) _dead.Add(e.Key);
            foreach (MeshRenderer r in _dead) _overlays.Remove(r);
            _refused.RemoveWhere(r => r == null);
            _deadTerrains.Clear();
            foreach (KeyValuePair<Terrain, Cover> e in _terrains)
                if (e.Key == null || e.Value.Root == null) _deadTerrains.Add(e.Key);
            foreach (Terrain t in _deadTerrains)
            {
                Drop(t, _terrains[t]);
                _terrains.Remove(t);
            }
            _deadTerrains.Clear();
            foreach (Terrain t in _failures.Keys)
                if (t == null) _deadTerrains.Add(t);
            foreach (Terrain t in _deadTerrains) _failures.Remove(t);
        }

        /// <summary>Pose la neige sur <paramref name="r"/> s'il le faut ; vrai si un double vient d'être créé.</summary>
        private bool Consider(MeshRenderer r)
        {
            if (_overlays.Count >= WinterLook.MaxOverlays) return false;
            if (r == null || _overlays.ContainsKey(r) || _refused.Contains(r)) return false;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null)
            {
                _refused.Add(r);
                return false;
            }
            // Revue Codex de la PR #232 : un refus passager (coupé, en fondu) n'est pas retenu : le modèle est réexaminé plus tard.
            WinterLook.Verdict verdict = WinterLook.Judge(r.gameObject.name, r.enabled, Animated(r.transform), Materials(r));
            if (verdict == WinterLook.Verdict.Never) _refused.Add(r);
            if (verdict != WinterLook.Verdict.Accepted) return false;
            var overlay = new GameObject(WinterLook.OverlayName);
            overlay.layer = r.gameObject.layer;
            overlay.transform.SetParent(r.transform, false);   // suit la place et l'échelle de son modèle (obstacle abaissé compris)
            overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = overlay.AddComponent<MeshRenderer>();
            var materials = new Material[System.Math.Max(1, mesh.subMeshCount)];
            Material snow = MaterialFor(r);
            for (int i = 0; i < materials.Length; i++) materials[i] = snow;
            drawn.sharedMaterials = materials;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = true;
            _overlays[r] = drawn;
            return true;
        }

        private List<(string Shader, int Queue)> Materials(MeshRenderer r)
        {
            _materials.Clear();
            Material[] materials = r.sharedMaterials;
            if (materials == null) return _materials;
            foreach (Material m in materials)
                _materials.Add(m == null || m.shader == null ? ((string)null, WinterLook.CutoutQueue) : (m.shader.name, m.renderQueue));
            return _materials;
        }

        /// <summary>Relecture de la PR #232 : un ancêtre animé (bête, objet tenu, partie rigide d'un modèle animé).</summary>
        private static bool Animated(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.GetComponent<Animator>() != null || t.GetComponent<Animation>() != null) return true;
            return false;
        }
    }
}
