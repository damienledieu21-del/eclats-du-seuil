using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 : la traînée de l'arme du héros pendant une frappe : un ruban de lumière entre la garde et la pointe, courbe
    /// (<see cref="TrailRibbon"/>), pleine pour une compétence forte, à peine visible pour les autres. Un seul maillage, réécrit dans les mêmes
    /// tableaux tant qu'une frappe dure ; rien n'est dessiné ni calculé le reste du temps.
    /// </summary>
    public sealed class WeaponTrail : MonoBehaviour
    {
        /// <summary>Durée (s) d'un geste suivi.</summary>
        private const float Follow = 0.5f;

        private readonly TrailRibbon _ribbon = new TrailRibbon();
        private readonly float[] _points = new float[TrailRibbon.MaxVertices * 3], _alpha = new float[TrailRibbon.MaxVertices];
        private readonly Vector3[] _vertices = new Vector3[TrailRibbon.MaxVertices];
        private readonly Color32[] _colors = new Color32[TrailRibbon.MaxVertices];
        private int[] _triangles;
        private ArenaView _arena;
        private Mesh _mesh;
        private Renderer _renderer;
        private Color _color;
        private float _power, _until = -1f;
        private bool _shown;

        /// <summary>La traînée du héros de <paramref name="arena"/>, ou null sans le shader des particules.</summary>
        public static WeaponTrail Create(ArenaView arena)
        {
            Material template = Resources.Load<Material>(Effects.MaterialName);
            if (template == null || arena == null) return null;
            var go = new GameObject("Traînée de l'arme");
            WeaponTrail trail = go.AddComponent<WeaponTrail>();
            trail._arena = arena;
            trail._mesh = new Mesh { name = "Traînée de l'arme" };
            trail._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = trail._mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            var material = new Material(template) { name = "Traînée de l'arme" };
            material.SetTexture("_MainTex", Texture2D.whiteTexture);
            material.SetFloat("_SrcBlend", 5f);   // SrcAlpha
            material.SetFloat("_DstBlend", 1f);   // additif
            material.SetFloat("_Intensity", 1.2f);
            material.renderQueue = 3100;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            trail._renderer = renderer;
            // Une bande de rectangles : l'ordre des points ne change jamais, seul leur nombre.
            int quads = TrailRibbon.MaxVertices / 2 - 1;
            trail._triangles = new int[quads * 6];
            for (int q = 0; q < quads; q++)
            {
                int v = q * 2, t = q * 6;
                trail._triangles[t] = v;
                trail._triangles[t + 1] = v + 1;
                trail._triangles[t + 2] = v + 2;
                trail._triangles[t + 3] = v + 2;
                trail._triangles[t + 4] = v + 1;
                trail._triangles[t + 5] = v + 3;
            }
            return trail;
        }

        /// <summary>Une frappe commence ; <paramref name="power"/> : 0 à 1 (<see cref="ImpactRules.Trail"/>), réglage du joueur compris.</summary>
        public void Begin(double power, Color color)
        {
            _power = Mathf.Clamp01((float)(power * HitTrial.Table[ImpactValue.TrailPower]));
            _color = color;
            _ribbon.Clear();
            _until = _power > 0f ? Time.time + Follow : -1f;
        }

        /// <summary>Le coup a porté fort : la traînée finit pleine.</summary>
        public void Strengthen(double power)
        {
            if (Time.time < _until) _power = Mathf.Max(_power, Mathf.Clamp01((float)(power * HitTrial.Table[ImpactValue.TrailPower])));
        }

        private void LateUpdate()
        {
            float life = (float)HitTrial.Table[ImpactValue.TrailSeconds];
            if (Time.time >= _until + life)
            {
                if (_shown) _renderer.enabled = _shown = false;
                return;
            }
            if (Time.time < _until && _arena.Blade(out Vector3 grip, out Vector3 tip))
            {
                // La moitié haute de l'arme : une garde qui laisse une trace fait un éventail, pas un tranchant.
                Vector3 low = Vector3.Lerp(grip, tip, 0.45f);
                _ribbon.Add(Time.time, low.x, low.y, low.z, tip.x, tip.y, tip.z);
            }
            int count = _ribbon.Build(Time.time, life, _points, _alpha);
            bool shown = count >= 4;
            if (shown != _shown) _renderer.enabled = _shown = shown;
            if (!shown) return;
            var byteColor = new Color32((byte)(255 * _color.r), (byte)(255 * _color.g), (byte)(255 * _color.b), 0);
            for (int i = 0; i < count; i++)
            {
                _vertices[i] = new Vector3(_points[i * 3], _points[i * 3 + 1], _points[i * 3 + 2]);
                byteColor.a = (byte)(255f * _power * _alpha[i] * (i % 2 == 0 ? 0f : 0.85f));   // rien vers la garde, plein à la pointe
                _colors[i] = byteColor;
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices, 0, count);
            _mesh.SetColors(_colors, 0, count);
            _mesh.SetTriangles(_triangles, 0, (count / 2 - 1) * 6, 0);
        }
    }
}
