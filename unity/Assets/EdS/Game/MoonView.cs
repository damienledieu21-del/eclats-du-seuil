using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue ») : la lune fendue dans le ciel de la nuit, en formes simples : deux moitiés de disque à peine écartées
    /// et la fêlure lumineuse entre elles, là d'où vient la lumière de la lune (<see cref="StyleWorld"/>, à l'opposé du soleil du catalogue,
    /// <see cref="DayCycle.MoonHeight"/> degrés au-dessus de l'horizon). Teinte de <see cref="MoonLook"/> : blanc bleuté, rose la veille, rouge
    /// sang la Nuit Rouge ; éclat selon la phase. La Nuit Rouge, la lumière et la brume de la nuit rougissent (<see cref="StyleWorld.SetRedMoon"/>,
    /// passage adouci en quelques secondes). Matériau sans brume ni lumière (« Sprites/Default », comme les panoramas de l'horizon). Ni dans
    /// une pièce, ni dans l'Envers (son propre ciel). Affichage seulement : le cœur juge la lune.
    /// </summary>
    public sealed class MoonView
    {
        /// <summary>Secondes pour passer d'une lune à l'autre (rouge qui monte ou qui s'efface).</summary>
        public const float BlendSeconds = 4f;

        private readonly GameObject _root;
        private readonly Transform _left, _right, _crack;
        private readonly Material _half, _glow;
        private float _red;

        public MoonView()
        {
            _root = new GameObject("Lune fendue (V3.24.7)");
            _half = new Material(Shader.Find("Sprites/Default")) { name = "LuneFendue", renderQueue = 2999 };
            _glow = new Material(Shader.Find("Sprites/Default")) { name = "LuneFendueFelure", renderQueue = 2999 };
            _left = Piece("Lune (moitié gauche)", _half);
            _right = Piece("Lune (moitié droite)", _half);
            _crack = Piece("Lune (fêlure)", _glow, PrimitiveType.Cube);
            _root.SetActive(false);
        }

        private Transform Piece(string name, Material material, PrimitiveType shape = PrimitiveType.Sphere)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            piece.transform.SetParent(_root.transform, false);
            return piece.transform;
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            if (_half != null) Object.Destroy(_half);
            if (_glow != null) Object.Destroy(_glow);
            StyleWorld.SetRedMoon(0f);
        }

        /// <summary>À chaque image de l'aventure : place, teinte et éclat de la lune ; rouge de la nuit adouci.</summary>
        public void Sync(MoonLook look, Camera camera, bool hidden, float deltaTime)
        {
            float target = hidden ? 0f : (float)look.Red;
            _red = Mathf.MoveTowards(_red, target, deltaTime / BlendSeconds);
            StyleWorld.SetRedMoon(_red);
            float night = StyleWorld.NightShare;
            bool show = !hidden && camera != null && night > 0.15f;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;
            StyleCatalog catalog = StyleCatalog.Loaded;
            float turn = (catalog != null ? catalog.SunTurn : -35f) + 180f;
            Quaternion light = Quaternion.Euler((float)DayCycle.MoonHeight, turn, 0f);
            float distance = Mathf.Min(700f, camera.farClipPlane * 0.85f);
            Vector3 toMoon = -(light * Vector3.forward);
            _root.transform.position = camera.transform.position + toMoon * distance;
            _root.transform.rotation = Quaternion.LookRotation(-toMoon, Vector3.up);
            float radius = distance * 0.035f;
            // Les deux moitiés, la fêlure entre elles (plus large la Nuit Rouge : la lune s'ouvre).
            float gap = radius * (0.04f + 0.08f * _red);
            _left.localScale = new Vector3(radius, radius * 2f, radius * 0.2f);
            _right.localScale = _left.localScale;
            _left.localPosition = new Vector3(-radius * 0.5f - gap, 0f, 0f);
            _right.localPosition = new Vector3(radius * 0.5f + gap, radius * 0.06f, 0f);
            _crack.localScale = new Vector3(gap * 1.6f + radius * 0.02f, radius * 2.1f, radius * 0.05f);
            _crack.localPosition = new Vector3(0f, 0f, -radius * 0.05f);
            float shine = (float)look.Glow * Mathf.Clamp01((night - 0.15f) / 0.35f);
            Color tint = new Color((float)look.Tint.R, (float)look.Tint.G, (float)look.Tint.B);
            _half.SetColor("_Color", new Color(tint.r * shine, tint.g * shine, tint.b * shine, 1f));
            Color crack = Color.Lerp(new Color(0.75f, 0.9f, 1f), new Color(1f, 0.35f, 0.25f), Mathf.Max(_red, look.Sky == MoonSky.Omen ? 0.4f : 0f));
            _glow.SetColor("_Color", new Color(crack.r * shine, crack.g * shine, crack.b * shine, 1f));
        }
    }
}
