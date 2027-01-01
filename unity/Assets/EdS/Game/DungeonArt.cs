using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 : matières et maillages des objets des dessous. Une seule matière pour tout ce que le code dessine (« EdS/Objet » et l'image commune des étals),
    /// une par couleur de lueur d'état, et une par matière du kit. Sans le shader (construction ancienne, carte qui le refuse), la matière ordinaire des étals :
    /// jamais de rose d'erreur.
    /// </summary>
    internal static class DungeonArt
    {
        /// <summary>Matériaux modèles emportés par la construction (<c>EdsBuildShaders</c>).</summary>
        internal const string PropName = "EdsObjet", WaterName = "EdsEauDessous", GlintName = "EdsLueurs";

        private static readonly Dictionary<int, Material> States = new Dictionary<int, Material>();
        private static readonly Dictionary<string, List<(DungeonPiece Piece, Mesh Mesh)>> Shapes = new Dictionary<string, List<(DungeonPiece, Mesh)>>();
        private static Material _stuff, _outside;
        private static Texture2D _detail;

        /// <summary>Le détail répété des façades (V3.26.3), déjà au projet : bois, enduit, pierre, tuile.</summary>
        internal static Texture2D Detail => _detail != null ? _detail : _detail = Resources.Load<Texture2D>(FacadeLooks.DetailPath);

        /// <summary>Le shader <paramref name="shader"/>, par le matériau <paramref name="template"/> dans le jeu construit ; null s'il manque ou ne marche pas ici.</summary>
        internal static Shader Find(string template, string shader)
        {
            Material carried = Resources.Load<Material>(template);
            Shader found = carried != null ? carried.shader : Shader.Find(shader);
            return found != null && found.isSupported ? found : null;
        }

        /// <summary>La matière d'un modèle du kit, faite à partir de <paramref name="source"/> (« Lit ») ; null : la garder.</summary>
        internal static Material Kit(Material source, string model)
        {
            if (source == null || !source.HasProperty("_BaseMap") || source.GetTexture("_BaseMap") == null) return null;
            if (source.HasProperty("_Surface") && source.GetFloat("_Surface") > 0.5f || source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f) return null;
            Shader shader = Find(PropName, "EdS/Objet");
            if (shader == null || Detail == null) return null;
            KitMatter matter = PropMatter.Of(model);
            var kit = new Material(shader) { name = source.name + " (dessous)", enableInstancing = source.enableInstancing };
            kit.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null) kit.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            kit.SetTexture("_Detail", Detail);
            Color tint = StyleLook.BaseColor(source).linear;
            kit.SetColor("_BaseColor", new Color(tint.r * (float)matter.Tint.R, tint.g * (float)matter.Tint.G, tint.b * (float)matter.Tint.B).gamma);
            kit.SetFloat("_Nuance", (float)matter.Nuance);
            kit.SetFloat("_Cristal", (float)matter.Crystal);
            kit.SetFloat("_Smoothness", (float)matter.Smooth);
            kit.SetFloat("_Humide", (float)matter.Wet);
            kit.SetVector("_Lueur", Linear(matter.Glow, 1f));
            kit.SetFloat("_Filon", (float)matter.Ore);
            return kit;
        }

        /// <summary>
        /// Habille les matières de <paramref name="look"/>, copie du modèle <paramref name="model"/>, pour un dessous. <paramref name="known"/> : celles déjà faites
        /// (ancienne vers nouvelle, null : la garder) ; <paramref name="own"/> : reçoit chaque matière faite, à détruire avec le reste.
        /// </summary>
        internal static void Dress(GameObject look, string model, Dictionary<Material, Material> known, System.Action<Material> own)
        {
            foreach (Renderer renderer in look.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null) continue;
                    if (!known.TryGetValue(source, out Material kit))
                    {
                        kit = Kit(source, model);
                        known[source] = kit;
                        if (kit != null) own(kit);
                    }
                    if (kit == null) continue;
                    shared[i] = kit;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        private static Vector4 Linear((double R, double G, double B) c, float k) => new Vector4((float)c.R * k, (float)c.G * k, (float)c.B * k, 1f);

        /// <summary>
        /// La matière commune de tout ce que le code dessine. Dehors et dans une maison (trésors, énigmes), la matière ordinaire des étals : « EdS/Objet » n'est
        /// réglé que pour la pénombre des dessous.
        /// </summary>
        internal static Material Stuff() => StyleWorld.Cave ? Under() : _outside != null ? _outside : _outside = StallView.NewStuff();

        private static Material Under()
        {
            if (_stuff != null) return _stuff;
            Texture2D image = Resources.Load<Texture2D>(StallAtlas.Resource);
            Shader shader = Find(PropName, "EdS/Objet");
            if (shader == null || image == null || Detail == null) return _stuff = StallView.NewStuff();
            _stuff = new Material(shader) { name = "Objets des dessous" };
            _stuff.SetTexture("_BaseMap", image);
            _stuff.SetTexture("_Detail", Detail);
            (double r, double g, double b) = PropMatter.CodeTint;
            _stuff.SetColor("_BaseColor", new Color((float)r, (float)g, (float)b).gamma);
            _stuff.SetFloat("_Vif", (float)PropMatter.CodeVivid);
            _stuff.SetFloat("_Code", 1f);
            _stuff.SetFloat("_Nuance", 0.45f);
            _stuff.SetFloat("_Smoothness", 0.2f);
            return _stuff;
        }

        /// <summary>La matière d'une rune ou d'un éclat à la couleur d'écran <paramref name="color"/> ; éteinte (<paramref name="force"/> petit) : une pierre teintée.</summary>
        internal static Material State(Color color, float force)
        {
            int key = ((int)(color.r * 63f) << 20) | ((int)(color.g * 63f) << 14) | ((int)(color.b * 63f) << 8) | (int)Mathf.Clamp(force * 32f, 0f, 127f) | (StyleWorld.Cave ? 128 : 0);
            if (States.TryGetValue(key, out Material known) && known != null) return known;
            var state = new Material(Stuff()) { name = "Lueur d'état" };
            Color light = color.linear;
            if (state.HasProperty("_Etat"))
            {
                state.SetVector("_Etat", new Vector4(light.r, light.g, light.b, 0f) * force);
                state.SetFloat("_Vif", 0f);
                state.SetColor("_BaseColor", new Color(Mathf.Max(light.r * 0.35f, 0.02f), Mathf.Max(light.g * 0.35f, 0.02f), Mathf.Max(light.b * 0.35f, 0.02f)).gamma);
            }
            else
            {
                if (state.HasProperty("_BaseColor")) state.SetColor("_BaseColor", color);
                state.EnableKeyword("_EMISSION");
                if (state.HasProperty("_EmissionColor")) state.SetColor("_EmissionColor", light * force);
            }
            States[key] = state;
            return state;
        }

        /// <summary>Le maillage de Unity d'une forme du code : la matière du point (bois, métal, lueur, relief) va dans la couleur des sommets.</summary>
        internal static Mesh MeshOf(StallMesh built, string name)
        {
            int n = built.Points.Count;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                StallMesh.P p = built.Points[i], q = built.Normals[i];
                vertices[i] = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
                normals[i] = new Vector3((float)q.X, (float)q.Y, (float)q.Z);
                (double u, double v) = built.Uvs[i];
                uv[i] = new Vector2((float)u, (float)v);
                (double wood, double metal, double relief) = PropMatter.At(u, v);
                colors[i] = new Color((float)wood, (float)metal, (float)built.Shines[i], (float)relief);
            }
            var triangles = new int[built.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = built.Triangles[i];
            var mesh = new Mesh { name = name };
            if (n > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Pose les pièces d'un objet sous <paramref name="parent"/> : maillages faits une fois par <paramref name="key"/> et partagés ;
        /// <paramref name="glow"/> : couleur et force des pièces qui luisent. Rend les pièces qui bougent.
        /// </summary>
        internal static List<(Transform At, DungeonMotion Motion)> Pose(string key, System.Func<IReadOnlyList<DungeonPiece>> make, Transform parent, Color glow, float force)
        {
            if (!Shapes.TryGetValue(key, out List<(DungeonPiece Piece, Mesh Mesh)> known) || known.Exists(k => k.Mesh == null))
            {
                known = new List<(DungeonPiece, Mesh)>();
                foreach (DungeonPiece piece in make())
                    if (!piece.Mesh.Empty) known.Add((piece, MeshOf(piece.Mesh, "Dessous : " + key + " (" + piece.Name + ")")));
                Shapes[key] = known;
            }
            List<(Transform, DungeonMotion)> moving = null;
            foreach ((DungeonPiece piece, Mesh mesh) in known)
            {
                Transform t = Show(mesh, piece.Name, parent, piece.Glow ? State(glow, force) : Stuff(), !piece.Glow && !DeviceQuality.Light);
                t.localPosition = new Vector3((float)piece.X, (float)piece.Y, (float)piece.Z);
                if (piece.Motion != DungeonMotion.None) (moving ??= new List<(Transform, DungeonMotion)>()).Add((t, piece.Motion));
            }
            return moving;
        }

        internal static Transform Show(Mesh mesh, string name, Transform parent, Material material, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = go.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            drawn.receiveShadows = true;
            return go.transform;
        }
    }
}
