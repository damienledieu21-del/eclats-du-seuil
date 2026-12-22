using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue ») : la lune fendue dans le ciel de la nuit. Correctifs du 21 décembre 2026 (essai de Damien : deux lunes,
    /// et une lune en papillon) : une seule lune, posée devant l'astre que montre le panorama du ciel (<see cref="StyleWorld.MoonDirection"/>, d'où
    /// vient aussi la lumière de la nuit) et assez grande pour le couvrir (<see cref="SkyMoon.AngularRadius"/>). Trois images dessinées par le
    /// code (<c>scripts/atelier/lune/lune_fendue.py</c>) : le halo, la pleine lune fendue (opaque : elle cache l'astre), la lumière de la
    /// fêlure. Teinte de <see cref="MoonLook"/> : blanc bleuté, rose la veille, rouge sang la Nuit Rouge ; éclat selon la phase. La Nuit Rouge,
    /// le ciel, l'horizon, la brume et la lumière rougissent (<see cref="StyleWorld.SetRedMoon"/>, passage adouci en quelques secondes).
    /// Matériau sans brume ni lumière (« Sprites/Default », comme les panoramas de l'horizon). Ni dans une pièce, ni dans l'Envers (son propre
    /// ciel). Affichage seulement : le cœur juge la lune.
    /// </summary>
    public sealed class MoonView
    {
        /// <summary>Secondes pour passer d'une lune à l'autre (rouge qui monte ou qui s'efface).</summary>
        public const float BlendSeconds = 4f;

        private readonly GameObject _root;
        private readonly Material _halo, _moon, _crack;
        private readonly bool _ready;
        private float _red;

        public MoonView()
        {
            _root = new GameObject("Lune fendue (V3.24.7)");
            float side = (float)(2.0 / SkyMoon.DiscShare);   // en rayons de lune : la texture dépasse un peu la lune
            _halo = Layer("lune_halo", (float)(2.0 * SkyMoon.HaloSize), 2997);
            _moon = Layer("lune_fendue", side, 2998);
            _crack = Layer("lune_felure", side, 2999);
            _ready = _halo != null && _moon != null && _crack != null;
            if (!_ready) Debug.LogWarning("Lune fendue : textures absentes (Resources/" + SkyMoon.Folder + ") ; le ciel garde sa lune d'image.");
            _root.SetActive(false);
        }

        /// <summary>Une image de la lune : un carré de <paramref name="side"/> rayons de lune, tourné vers la caméra ; null sans sa texture.</summary>
        private Material Layer(string texture, float side, int queue)
        {
            Texture2D image = Resources.Load<Texture2D>(SkyMoon.Folder + texture);
            if (image == null) return null;
            image.wrapMode = TextureWrapMode.Clamp;
            var material = new Material(Shader.Find("Sprites/Default")) { name = texture, renderQueue = queue };
            material.SetTexture("_MainTex", image);
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Quad);
            piece.name = texture;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            piece.transform.SetParent(_root.transform, false);
            piece.transform.localScale = new Vector3(side, side, 1f);
            return material;
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            if (_halo != null) Object.Destroy(_halo);
            if (_moon != null) Object.Destroy(_moon);
            if (_crack != null) Object.Destroy(_crack);
            StyleWorld.SetRedMoon(0f);
        }

        /// <summary>À chaque image de l'aventure : place, teinte et éclat de la lune ; rouge de la nuit adouci.</summary>
        public void Sync(MoonLook look, Camera camera, bool hidden, float deltaTime)
        {
            float target = hidden ? 0f : (float)look.Red;
            _red = Mathf.MoveTowards(_red, target, deltaTime / BlendSeconds);
            StyleWorld.SetRedMoon(_red);
            float night = StyleWorld.NightShare;
            bool show = _ready && !hidden && camera != null && night > 0.15f;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;
            float distance = Mathf.Min(700f, camera.farClipPlane * 0.85f);
            Vector3 toMoon = StyleWorld.MoonDirection;
            _root.transform.position = camera.transform.position + toMoon * distance;
            _root.transform.rotation = Quaternion.LookRotation(toMoon, Vector3.up);   // un carré d'Unity se voit du côté −z : vers la caméra
            float radius = distance * Mathf.Tan((float)SkyMoon.AngularRadius * Mathf.Deg2Rad);
            _root.transform.localScale = new Vector3(radius, radius, radius);
            // Le soir, elle se lève en fondu devant l'astre du ciel ; de nuit, opaque : il ne reste qu'elle. Une phase pâle l'assombrit sans la
            // rendre transparente (le halo et la fêlure, eux, s'éteignent presque).
            // Essai du 22 décembre 2026 : les nuages d'orage passent devant elle (elle est dessinée après eux) ; il en reste une lueur.
            float rise = Mathf.Clamp01((night - 0.15f) / 0.35f) * (1f - 0.9f * StormSky.Cover), glow = (float)look.Glow, body = 0.35f + 0.65f * glow;
            Color tint = new Color((float)look.Tint.R, (float)look.Tint.G, (float)look.Tint.B);
            _halo.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 0.8f * glow * rise));
            _moon.SetColor("_Color", new Color(tint.r * body, tint.g * body, tint.b * body, rise));
            float warm = Mathf.Max(_red, look.Sky == MoonSky.Omen ? 0.4f : 0f);
            Color crack = Color.Lerp(new Color(0.75f, 0.9f, 1f), new Color(1f, 0.55f, 0.35f), warm) * 1.3f;   // un peu au-dessus de 1 : elle rayonne
            _crack.SetColor("_Color", new Color(crack.r, crack.g, crack.b, (0.4f + 0.6f * glow) * rise));
        }
    }
}
