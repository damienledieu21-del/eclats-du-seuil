using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Essai du 22 décembre 2026 (l'orage sous un ciel de beau temps assombri) : le plafond de nuages d'une averse ou d'un orage, une demi-boule autour
    /// de la caméra dessinée par-dessus le panorama (<c>CielOrage.shader</c>) et derrière tout le reste ; l'éclair l'illumine du dedans et y
    /// trace son trait. Suivi par <see cref="StyleWeather"/>. Sans son shader, le ciel reste seulement assombri, comme avant.
    /// </summary>
    internal sealed class StormSky
    {
        private static readonly int HorizonId = Shader.PropertyToID("_Horizon"), CoverId = Shader.PropertyToID("_Cover"), DarkId = Shader.PropertyToID("_Dark"),
            FlashId = Shader.PropertyToID("_Flash"), DirectionId = Shader.PropertyToID("_FlashDirection");

        /// <summary>Secondes pour que les nuages prennent ou quittent tout le ciel (l'heure et le temps changent par minutes du monde).</summary>
        private const float BlendSeconds = 6f;

        private readonly GameObject _dome;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private float _cover, _dark;
        private bool _shown;

        /// <summary>Part du ciel couverte à l'écran (0 à 1) : la lune s'y cache (<see cref="MoonView"/>).</summary>
        public static float Cover { get; private set; }

        public StormSky(Transform parent)
        {
            _material = StyleWorld.GameMaterial("EdsCielOrage", "EdS/CielOrage");
            if (_material == null) return;
            _mesh = Dome();
            _dome = new GameObject("Nuages d'orage");
            _dome.transform.SetParent(parent, false);
            _dome.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _dome.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _dome.SetActive(false);
        }

        /// <summary>
        /// À chaque image. <paramref name="outside"/> faux (pièce, dessous, souvenir) : rien, tout de suite ; de retour dehors, ou au chargement en
        /// plein orage, les nuages sont là d'emblée.
        /// </summary>
        public void Update(WeatherLook look, bool outside, Vector3 camera, float flash, Vector3 lightning, float seed, float deltaTime)
        {
            (double cover, double dark) = outside ? WeatherCycle.StormSky(look) : (0, 0);
            bool jump = !outside || !_shown;
            _shown = outside;
            _cover = jump ? (float)cover : Mathf.MoveTowards(_cover, (float)cover, deltaTime / BlendSeconds);
            _dark = jump ? (float)dark : Mathf.MoveTowards(_dark, (float)dark, deltaTime / BlendSeconds);
            bool show = _dome != null && _cover > 0.01f;
            Cover = show ? _cover : 0f;
            if (_dome == null) return;
            if (_dome.activeSelf != show) _dome.SetActive(show);
            if (!show) return;
            _dome.transform.position = camera;
            // La brume du moment (heure, temps, Nuit Rouge) : les nuages s'y fondent à l'horizon.
            Color fog = RenderSettings.fogColor;
            _material.SetColor(HorizonId, fog);
            _material.SetFloat(CoverId, _cover);
            _material.SetFloat(DarkId, _dark);
            _material.SetFloat(FlashId, flash);
            _material.SetVector(DirectionId, new Vector4(lightning.x, lightning.y, lightning.z, seed));
        }

        public void Destroy()
        {
            Cover = 0f;
            if (_material != null) Object.Destroy(_material);
            if (_mesh != null) Object.Destroy(_mesh);
        }

        /// <summary>Une demi-boule de 100 m et sa jupe sous l'horizon (le shader la porte au plus loin et la voit du dedans).</summary>
        private static Mesh Dome()
        {
            const int Around = 32, Up = 10;
            var vertices = new Vector3[(Around + 1) * (Up + 1)];
            var triangles = new int[Around * Up * 6];
            for (int j = 0; j <= Up; j++)
                for (int i = 0; i <= Around; i++)
                {
                    float a = 2f * Mathf.PI * i / Around, h = Mathf.Lerp(-0.25f, Mathf.PI * 0.5f, j / (float)Up);
                    vertices[j * (Around + 1) + i] = new Vector3(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Sin(a) * Mathf.Cos(h)) * 100f;
                }
            int t = 0;
            for (int j = 0; j < Up; j++)
                for (int i = 0; i < Around; i++)
                {
                    int a = j * (Around + 1) + i, b = a + Around + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            var mesh = new Mesh { name = "Ciel d'orage" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
