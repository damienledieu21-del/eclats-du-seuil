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
        public void Sync(float deltaTime, bool indoors, Transform decor, Transform region, Transform stalls = null)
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

        private readonly Dictionary<Terrain, MeshRenderer> _terrains = new Dictionary<Terrain, MeshRenderer>();
        private readonly List<Terrain> _deadTerrains = new List<Terrain>();

        /// <summary>Revue Codex de la PR #232 : maillages de neige du sol, détruits même quand leur décor l'a déjà été.</summary>
        private readonly Dictionary<Terrain, Mesh> _terrainMeshes = new Dictionary<Terrain, Mesh>();

        /// <summary>Matériaux des nappes de sol, et celui des rues pavées du même décor (mêmes chemins tassés, sans hauteur de plus).</summary>
        private readonly Dictionary<Terrain, (Material Ground, Material Paving)> _terrainMaterials = new Dictionary<Terrain, (Material, Material)>();

        /// <summary>Nappes en calcul sur un fil (les hauteurs du sol, copiées au départ).</summary>
        private readonly Dictionary<Terrain, System.Threading.Tasks.Task<SnowSheet>> _sheets = new Dictionary<Terrain, System.Threading.Tasks.Task<SnowSheet>>();
        private readonly List<Terrain> _done = new List<Terrain>();

        private static readonly int GroundId = Shader.PropertyToID("_Sol"), PlaceId = Shader.PropertyToID("_CheminsPlace");

        /// <summary>
        /// Revue Codex de la PR #232 : le sol du catalogue est un Terrain d'Unity (pas de MeshRenderer) : il reçoit une nappe de neige, une fois par
        /// terrain. Essai du 23 décembre 2026 (« la neige trouée ») : elle prend les points mêmes du sol (<see cref="SnowSheet"/>) au lieu d'une
        /// hauteur tous les 2,4 m ; calculée sur un fil de calcul ; un sol encore plat, en calcul lui-même, est revu à la recherche suivante.
        /// </summary>
        private void Layer(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null || _terrains.ContainsKey(terrain) || _sheets.ContainsKey(terrain)) return;
            TerrainData data = terrain.terrainData;
            if (!StyleWorld.GroundReady(data)) return;
            Vector3 size = data.size;
            int side = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, side, side);
            _sheets[terrain] = System.Threading.Tasks.Task.Run(() => SnowSheet.Build(heights, size.x, size.z, size.y));
        }

        /// <summary>Pose les nappes prêtes, une par image au plus.</summary>
        private void Lay()
        {
            if (_sheets.Count == 0) return;
            _done.Clear();
            foreach (KeyValuePair<Terrain, System.Threading.Tasks.Task<SnowSheet>> e in _sheets)
                if (e.Key == null || e.Value.IsCompleted) _done.Add(e.Key);
            foreach (Terrain terrain in _done)
            {
                System.Threading.Tasks.Task<SnowSheet> work = _sheets[terrain];
                _sheets.Remove(terrain);
                if (terrain == null || terrain.terrainData == null) continue;   // décor quitté entre-temps
                if (work.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Debug.LogWarning("Neige du sol non calculée (" + work.Exception?.GetBaseException().Message + ")");
                    continue;
                }
                Lay(terrain, work.Result);
                return;
            }
        }

        private void Lay(Terrain terrain, SnowSheet sheet)
        {
            int n = sheet.VertexCount;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(sheet.Positions[3 * i], sheet.Positions[3 * i + 1], sheet.Positions[3 * i + 2]);
                normals[i] = new Vector3(sheet.Normals[3 * i], sheet.Normals[3 * i + 1], sheet.Normals[3 * i + 2]);
            }
            var mesh = new Mesh { name = "Neige du sol" };
            if (n > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = sheet.Triangles;
            mesh.RecalculateBounds();
            var layer = new GameObject(WinterLook.OverlayName + " (sol)");
            layer.transform.SetParent(terrain.transform.parent, false);
            layer.transform.position = terrain.transform.position;
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = layer.AddComponent<MeshRenderer>();
            (Material ground, Material paving) = GroundMaterials(terrain);
            drawn.sharedMaterial = ground;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = true;
            drawn.enabled = false;   // Follow la montre s'il neige
            _terrains[terrain] = drawn;
            _terrainMeshes[terrain] = mesh;
            _terrainMaterials[terrain] = (ground, paving);
            foreach (KeyValuePair<MeshRenderer, MeshRenderer> e in _overlays)   // les rues pavées de ce décor, enneigées avant lui
                if (e.Key != null && e.Value != null && Paving(e.Key) && e.Key.transform.parent == terrain.transform.parent) Dress(e.Value, paving);
        }

        private (Material Ground, Material Paving) GroundMaterials(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            var ground = new Material(_material);
            var paving = new Material(_material);
            Texture2D[] paint = data.alphamapLayers >= WinterLook.PathLayers ? data.alphamapTextures : null;
            bool paths = paint != null && paint.Length > 0 && paint[0] != null;
            Vector3 at = terrain.transform.position, size = data.size;
            foreach (Material m in new[] { ground, paving })
            {
                if (paths) m.SetTexture("_Chemins", paint[0]);
                m.SetVector(PlaceId, new Vector4(at.x, at.z, 1f / size.x, 1f / size.z));
            }
            ground.SetVector(GroundId, new Vector4((float)SnowSheet.Lift, terrain.heightmapPixelError * (float)SnowSheet.FarLiftShare, (float)SnowSheet.FarLiftMost, paths ? 1f : 0f));
            paving.SetVector(GroundId, new Vector4(0f, 0f, 0f, paths ? 1f : 0f));
            return (ground, paving);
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
                foreach (KeyValuePair<Terrain, (Material Ground, Material Paving)> e in _terrainMaterials)
                    if (e.Key != null && e.Key.transform.parent == r.transform.parent) return e.Value.Paving;
            return _material;
        }

        private void DropMaterials(Terrain terrain)
        {
            if (!_terrainMaterials.TryGetValue(terrain, out (Material Ground, Material Paving) m)) return;
            if (m.Ground != null) Object.Destroy(m.Ground);
            if (m.Paving != null) Object.Destroy(m.Paving);
            _terrainMaterials.Remove(terrain);
        }

        /// <summary>Détruit les doubles et le matériau (décor quitté).</summary>
        public void Clear()
        {
            foreach (MeshRenderer o in _overlays.Values)
                if (o != null) Object.Destroy(o.gameObject);
            _overlays.Clear();
            _refused.Clear();
            foreach (MeshRenderer o in _terrains.Values)
                if (o != null) Object.Destroy(o.gameObject);
            _terrains.Clear();
            foreach (Mesh m in _terrainMeshes.Values)
                if (m != null) Object.Destroy(m);
            _terrainMeshes.Clear();
            _sheets.Clear();
            foreach ((Material ground, Material paving) in _terrainMaterials.Values)
            {
                if (ground != null) Object.Destroy(ground);
                if (paving != null) Object.Destroy(paving);
            }
            _terrainMaterials.Clear();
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
            foreach (KeyValuePair<Terrain, MeshRenderer> e in _terrains)
                if (e.Key != null && e.Value != null && e.Value.enabled != snowing) e.Value.enabled = snowing;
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
            foreach (KeyValuePair<Terrain, MeshRenderer> e in _terrains)
                if (e.Key == null || e.Value == null) _deadTerrains.Add(e.Key);
            foreach (Terrain t in _deadTerrains)
            {
                if (_terrains.TryGetValue(t, out MeshRenderer layer) && layer != null) Object.Destroy(layer.gameObject);
                _terrains.Remove(t);
                if (_terrainMeshes.TryGetValue(t, out Mesh mesh) && mesh != null) Object.Destroy(mesh);
                _terrainMeshes.Remove(t);
                DropMaterials(t);
            }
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
