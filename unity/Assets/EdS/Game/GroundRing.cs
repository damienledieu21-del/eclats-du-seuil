using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 (photos du 29 décembre 2026 : disques unis bleus et jaunes au sol) : un anneau fin et doux à la place des disques, dehors comme dans les dessous.
    /// Un filet clair, une lueur légère vers le dedans et un liseré sombre au dehors : il se lit sur un sol clair comme sur un sol noir, et le sol se voit au
    /// milieu. Formes et couleurs par <see cref="RingLooks"/> (testées) ; une seule matière pour tous (« EdS/Particule », couleur des sommets).
    /// </summary>
    internal static class GroundRing
    {
        private static readonly Dictionary<RingKind, Mesh> Meshes = new Dictionary<RingKind, Mesh>();
        private static Material _material;

        /// <summary>Change le disque <paramref name="disc"/> (cylindre de Unity, rayon 0,5 à son échelle) en anneau ; faux sans le shader (le disque reste).</summary>
        public static bool Dress(Renderer disc, RingKind kind)
        {
            if (disc == null) return false;
            Material material = Shared();
            MeshFilter filter = disc.GetComponent<MeshFilter>();
            if (material == null || filter == null) return false;
            filter.sharedMesh = Of(kind);
            disc.sharedMaterial = material;
            disc.shadowCastingMode = ShadowCastingMode.Off;
            disc.receiveShadows = false;
            return true;
        }

        /// <summary>Un anneau neuf de rayon <paramref name="radius"/> (m), ou null sans le shader.</summary>
        public static GameObject Make(string name, Transform parent, float radius, RingKind kind)
        {
            Material material = Shared();
            if (material == null) return null;
            Transform ring = DungeonArt.Show(Of(kind), name, parent, material, false);
            ring.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            return ring.gameObject;
        }

        /// <summary>Le disque uni d'avant, de rayon <paramref name="radius"/> (m), quand le shader des anneaux manque.</summary>
        public static GameObject Plain(string name, Transform parent, float radius, Color color)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            Object.Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(parent, false);
            disc.transform.localScale = new Vector3(radius * 2f, 0.005f, radius * 2f);
            if (_plain == null) _plain = ArenaView.MakeMaterial(color);
            disc.GetComponent<Renderer>().sharedMaterial = _plain;
            return disc;
        }

        private static Material _plain;

        private static Material Shared()
        {
            if (_material != null) return _material;
            Shader shader = DungeonArt.Find(Effects.MaterialName, "EdS/Particule");
            if (shader == null) return null;
            _material = new Material(shader) { name = "Anneaux au sol" };
            _material.SetFloat("_White", 1f);
            _material.SetFloat("_SrcBlend", 5f);    // SrcAlpha
            _material.SetFloat("_DstBlend", 10f);   // OneMinusSrcAlpha
            _material.renderQueue = 2995;           // sous les annonces d'attaque et les effets
            return _material;
        }

        private static Mesh Of(RingKind kind)
        {
            if (Meshes.TryGetValue(kind, out Mesh known) && known != null) return known;
            RingShape shape = RingLooks.Shape(kind);
            int n = shape.Points.Count;
            var vertices = new Vector3[n];
            var colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3((float)shape.Points[i].X, 0f, (float)shape.Points[i].Z);
                (double r, double g, double b, double a) = shape.Colors[i];
                colors[i] = new Color((float)r, (float)g, (float)b, (float)a);
            }
            var triangles = new int[shape.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = shape.Triangles[i];
            var mesh = new Mesh { name = "Anneau " + kind };
            mesh.vertices = vertices;
            mesh.uv = new Vector2[n];
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            Meshes[kind] = mesh;
            return mesh;
        }
    }
}
