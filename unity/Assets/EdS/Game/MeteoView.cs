using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026) : l'incendie du champ, la crue des gués et la foudre à l'écran.
    /// Rendu refait le 21 décembre 2026 (essai dans Unity : dalles jaunes, cubes orange, boules noires), avec ce que le jeu a déjà :
    /// <list type="bullet">
    /// <item>le champ (<c>MeteoView.Field.cs</c>) : le blé des champs voisins (<see cref="FieldWheat"/>), flammes, braises et panache
    /// (<see cref="MeteoParticles"/>), sol noirci, chaumes, terre mouillée, puits ;</item>
    /// <item>le seau (<c>MeteoView.Bucket.cs</c>) : tenu par l'anse, puis jeté en gerbe ;</item>
    /// <item>la crue et ses épaves (<c>MeteoView.Flood.cs</c>) : l'eau du jeu, brune et rapide, écume, débris, barque échouée ;</item>
    /// <item>la foudre (<c>MeteoView.Bolt.cs</c>) : trait brisé et ses branches, deux éclats, étincelles.</item>
    /// </list>
    /// Affichage seulement : les règles sont dans le monde (<c>WorldSession.Fire</c>, <c>WorldSession.Floods</c>), les formes, tailles et
    /// budgets dans <see cref="MeteoLooks"/>. Rien n'est créé à chaque image.
    /// </summary>
    public sealed partial class MeteoView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        private readonly GameObject _root;
        private MeteoParticles _particles;
        private float _time;

        private const float QueryInterval = 0.25f;
        private float _sinceQuery = float.MaxValue;
        private bool _wasOutside;

        public MeteoView()
        {
            _root = new GameObject("Météo qui compte (V3.24.5)");
        }

        public void Destroy()
        {
            ForgetField();
            ForgetBucket();
            ForgetFlood();
            ForgetBolt();
            ForgetPatches();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure : champ qui brûle, seau, gués en crue, épaves, foudre sur les pierres levées.</summary>
        public void Sync(AdventureSession a, Transform player, Vector3 camera, float deltaTime)
        {
            if (a == null) return;
            _time += deltaTime;
            WorldSession w = a.World;
            bool outside = w.InStoryZone && w.Definition != null && !w.Definition.Indoor && !a.InScene;
            // Les questions au monde qui coûtent (saison, crue, épaves, conséquences de l'incendie) : quatre fois par seconde ; l'animation, à chaque image.
            _sinceQuery += deltaTime;
            bool query = _sinceQuery >= QueryInterval || outside != _wasOutside;
            if (query)
            {
                _sinceQuery = 0f;
                _wasOutside = outside;
            }
            SyncField(a, w, outside, query, camera, deltaTime);
            SyncBucket(outside ? w.FieldFireNow : null, player, deltaTime);
            SyncFords(a, outside, query, deltaTime);
            SyncWrecks(w, outside, query);
            SyncBolt(a, outside, deltaTime);
        }

        /// <summary>Les particules, faites au premier besoin (un champ qui brûle, un éclair).</summary>
        private MeteoParticles Particles => _particles ?? (_particles = new MeteoParticles(_root.transform));

        // --- Formes et modèles --------------------------------------------------------------------------------------------------

        private static float Raw(EdS.Domain.Numerics.Fixed f) => f.Raw / 10000f;

        private static Material MaterialFor(Color color)
        {
            if (Materials.TryGetValue(color, out Material m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }

        /// <summary>La matière du catalogue (bois, pierre…), ou une couleur simple.</summary>
        private static Material Surface(StyleSurface kind, Color plain) => StyleWorld.Surface(kind, out float _) ?? MaterialFor(plain);

        private static Transform Piece(PrimitiveType shape, string name, Material material, Transform parent)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = material;
            piece.transform.SetParent(parent, false);
            return piece.transform;
        }

        /// <summary>
        /// Un modèle des kits du jeu (<c>Resources/&lt;path&gt;</c>) sous <paramref name="parent"/>, son grand côté au sol remis à
        /// <paramref name="length"/> m, centré, le pied à l'origine ; null sans lui ou sans ses matières (une forme du code le remplace).
        /// </summary>
        internal static GameObject KitModel(string path, float length, Transform parent)
        {
            GameObject prefab = SpaceView.Dressed(Resources.Load<GameObject>(path));   // rien gardé ici : Unity rend le modèle avec la zone
            if (prefab == null) return null;
            GameObject look = Object.Instantiate(prefab);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (!StyleLook.VisibleBounds(look, out Bounds b) || Mathf.Max(b.size.x, b.size.z) < 0.01f)
            {
                Object.Destroy(look);
                return null;
            }
            look.transform.localScale = look.transform.localScale * (length / Mathf.Max(b.size.x, b.size.z));
            if (StyleLook.VisibleBounds(look, out b)) look.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            var holder = new GameObject(path);
            look.transform.SetParent(holder.transform, true);
            holder.transform.SetParent(parent, false);
            return holder;
        }

        private static GameObject Shape(string name, StyleMesh shape, Material material, Transform parent, List<Mesh> owned)
        {
            var vertices = new Vector3[shape.Vertices.Count];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                StyleVector v = shape.Vertices[i];
                vertices[i] = new Vector3((float)v.X, (float)v.Y, (float)v.Z);
                uv[i] = new Vector2((float)shape.Uvs[i].U, (float)shape.Uvs[i].V);
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = shape.Triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // --- Sol noirci, mouillé ou vaseux ---------------------------------------------------------------------------------------

        private const int PatchSteps = 12;
        private Material _patch;

        /// <summary>La matière des taches du sol : la couleur et l'opacité de chaque sommet, sans éclairage (des taches presque noires).</summary>
        private Material PatchMaterial()
        {
            if (_patch != null) return _patch;
            Material soft = Effects.SmokeMaterial();
            if (soft == null) return null;
            _patch = new Material(soft) { name = "Sol noirci (météo)" };
            _patch.SetTexture("_MainTex", Texture2D.whiteTexture);
            _patch.renderQueue = 2950;   // sous l'eau et les particules
            return _patch;
        }

        private void ForgetPatches()
        {
            if (_patch != null) Object.Destroy(_patch);
            _patch = null;
        }

        /// <summary>Une tache qui épouse le relief, centrée en <paramref name="center"/>, invisible tant que <see cref="PaintPatch"/> ne l'a pas peinte.</summary>
        private Mesh Patch(string name, Vector3 center, float half, Transform parent, out Renderer renderer, IReadOnlyList<StyleField> plots = null)
        {
            renderer = null;
            Material material = PatchMaterial();
            if (material == null) return null;
            const int Side = PatchSteps + 1;
            var vertices = new Vector3[Side * Side];
            for (int r = 0; r < Side; r++)
                for (int c = 0; c < Side; c++)
                {
                    float x = center.x + half * (2f * c / PatchSteps - 1f), z = center.z + half * (2f * r / PatchSteps - 1f);
                    vertices[r * Side + c] = new Vector3(x, StyleWorld.StandHeight(x, z) + 0.06f + (float)MeteoLooks.FurrowLift(plots, x, z), z);   // au-dessus des billons d'un labour
                }
            var triangles = new int[PatchSteps * PatchSteps * 6];
            int t = 0;
            for (int r = 0; r < PatchSteps; r++)
                for (int c = 0; c < PatchSteps; c++)
                {
                    int i = r * Side + c;
                    triangles[t++] = i; triangles[t++] = i + Side; triangles[t++] = i + 1;
                    triangles[t++] = i + 1; triangles[t++] = i + Side; triangles[t++] = i + Side + 1;
                }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.uv = new Vector2[vertices.Length];
            mesh.colors = new Color[vertices.Length];
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return mesh;
        }

        private readonly Color[] _patchColors = new Color[(PatchSteps + 1) * (PatchSteps + 1)];

        private void PaintPatch(Mesh mesh, Renderer renderer, (double R, double G, double B, double Alpha) paint, int seed)
        {
            if (mesh == null || renderer == null) return;
            renderer.enabled = paint.Alpha > 0;
            if (!renderer.enabled) return;
            const int Side = PatchSteps + 1;
            for (int i = 0; i < _patchColors.Length; i++)
            {
                double u = 2.0 * (i % Side) / PatchSteps - 1, v = 2.0 * (i / Side) / PatchSteps - 1;
                float grain = 0.75f + 0.005f * StyleRules.Variant("sol/" + seed + "/" + i, 100);
                _patchColors[i] = new Color((float)paint.R * grain, (float)paint.G * grain, (float)paint.B * grain, (float)(paint.Alpha * MeteoLooks.PatchAlpha(u, v, seed)));
            }
            mesh.colors = _patchColors;
        }
    }
}
