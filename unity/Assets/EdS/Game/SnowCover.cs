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

        /// <summary>
        /// Revue Codex de la PR #232 : le sol du catalogue est un Terrain d'Unity (pas de MeshRenderer) : il reçoit une couche de neige, un
        /// maillage de son relief affiché (au plus 201 × 201 sommets) dessiné avec « EdS/Neige », juste au-dessus de lui, une fois par terrain.
        /// </summary>
        private void Layer(Terrain terrain)
        {
            if (terrain == null || terrain.terrainData == null || _terrains.ContainsKey(terrain)) return;
            Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
            float step = WinterLook.TerrainSnowStep(Mathf.Max(size.x, size.z));
            int cols = Mathf.Max(1, Mathf.CeilToInt(size.x / step)), rows = Mathf.Max(1, Mathf.CeilToInt(size.z / step));
            var vertices = new Vector3[(cols + 1) * (rows + 1)];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    float x = origin.x + Mathf.Min(size.x, c * step), z = origin.z + Mathf.Min(size.z, r * step);
                    // Revue Codex de la PR #232 : hauteur réelle du Terrain (lits des rivières creusés compris), pas celle où l'on se tient.
                    vertices[r * (cols + 1) + c] = new Vector3(x, origin.y + terrain.SampleHeight(new Vector3(x, 0f, z)) + 0.03f, z);
                }
            var triangles = new int[cols * rows * 6];
            int t = 0;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                    triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = d; triangles[t++] = e;
                }
            var mesh = new Mesh { name = "Neige du sol" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var layer = new GameObject(WinterLook.OverlayName + " (sol)");
            layer.transform.SetParent(terrain.transform.parent, false);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = layer.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = _material;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = true;
            _terrains[terrain] = drawn;
            _terrainMeshes[terrain] = mesh;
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
            for (int i = 0; i < materials.Length; i++) materials[i] = _material;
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
