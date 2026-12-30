using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.29.0 (campagne des Vallons : « deux œufs gris foncé flottent au-dessus des charrettes ») : les fumées et les brumes faites jusque-là de sphères
    /// pleines de Unity (fumée d'un lieu pillé, brume froide des cicatrices, vapeur du piège à gaz) en vraies particules douces, dans la matière de la fumée
    /// des forges (<see cref="Effects.SmokeMaterial"/>). Un système par foyer, peu de bouffées, rien d'alloué par image. La nuit, ces fumées non éclairées
    /// s'assombrissent avec le monde, et le brouillard les prend au loin (<see cref="Fogged"/>). Null sans la matière (projet non préparé) : l'appelant garde ce qu'il montrait. Affichage seulement.
    /// </summary>
    internal sealed class SoftSmoke : MonoBehaviour
    {
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        private ParticleSystem[] _systems = new ParticleSystem[0];
        private Color _low, _high;
        private float _next, _shown = -1f;

        /// <summary>Le panache d'un foyer : des bouffées sombres qui montent, grossissent, pâlissent et penchent sous le vent.</summary>
        internal static ParticleSystem Plume(Transform parent, Vector3 at)
        {
            float share = DeviceQuality.Scene.Particles;
            ParticleSystem system = Make(parent, "Fumée du pillage", at, Mathf.Max(8, Mathf.RoundToInt((Application.isMobilePlatform ? 14f : 40f * share))), out ParticleSystem.MainModule main);
            if (system == null) return null;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.15f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = main.maxParticles / 7.5f;
            Shape(system, ParticleSystemShapeType.Cone, 0.45f, 9f);
            Life(system, 0.8f, 3.6f, 0.10f);
            ParticleSystem.VelocityOverLifetimeModule wind = system.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            wind.y = new ParticleSystem.MinMaxCurve(0f, 0.12f);
            wind.z = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            return system;
        }

        private static Material _fogged;

        /// <summary>
        /// La matière des fumées du jeu, qui s'efface en plus dans le brouillard (« _Brume » de EdS/Particule) : une copie, faite une fois. Les autres usages de la
        /// matière partagée (nappes de brume à la couleur du brouillard, embruns, pluie, forges) gardent leur aspect. Null sans la matière.
        /// </summary>
        private static Material Fogged()
        {
            if (_fogged != null) return _fogged;
            Material smoke = Effects.SmokeMaterial();
            if (smoke == null) return null;
            _fogged = new Material(smoke) { name = "Fumée dans le brouillard (V3.29.0)" };
            _fogged.SetFloat("_Brume", 1f);
            return _fogged;
        }

        /// <summary>
        /// Une brume basse sur un disque de <paramref name="radius"/> m : des nappes lentes, presque transparentes. <paramref name="outside"/> : dehors, elle
        /// s'assombrit la nuit (non éclairée, elle resterait claire en pleine nuit) ; dans un dessous, elle garde sa couleur.
        /// </summary>
        internal static ParticleSystem Mist(Transform parent, Vector3 at, float radius, int count, Color color, float size, float rise, bool outside)
        {
            ParticleSystem system = Make(parent, "Brume", at, Mathf.Max(3, Mathf.RoundToInt(count * (Application.isMobilePlatform ? 0.6f : 1f))), out ParticleSystem.MainModule main);
            if (system == null) return null;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rise * 0.5f, rise);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
            var thin = new Color(color.r, color.g, color.b, color.a * 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, thin);
            if (outside) system.gameObject.AddComponent<SoftSmoke>().Follow(new[] { system }, color, thin);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = main.maxParticles / 5.5f;
            Shape(system, ParticleSystemShapeType.Cone, radius, 2f);
            Life(system, 0.7f, 1.6f, 0.3f);
            system.Play();
            return system;
        }

        private static ParticleSystem Make(Transform parent, string name, Vector3 at, int max, out ParticleSystem.MainModule main)
        {
            main = default(ParticleSystem.MainModule);
            Material material = Fogged();
            if (material == null) return null;
            ParticleSystem system = WorldMarkers.FireSystem(parent, name, at, material, max, out main);
            main.playOnAwake = true;   // un décor caché puis montré : la fumée repart
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            return system;
        }

        private static void Shape(ParticleSystem system, ParticleSystemShapeType kind, float radius, float angle)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = kind;
            shape.radius = radius;
            shape.angle = angle;
        }

        private static void Life(ParticleSystem system, float size0, float size1, float full)
        {
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, size0, 1f, size1));
        }

        /// <summary>
        /// Un lieu pillé (<see cref="PillageLooks"/>) : ses foyers calcinés (un maillage), ses caisses éventrées (un maillage) et un panache par foyer. Tout est
        /// rendu à la destruction de l'objet.
        /// </summary>
        internal static GameObject Pillage(Transform parent, string name, IReadOnlyList<(string Kind, double X, double Z)> spots)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            SoftSmoke keeper = root.AddComponent<SoftSmoke>();
            var burnt = new List<(StyleMesh Mesh, Vector3 At)>();
            var broken = new List<(StyleMesh Mesh, Vector3 At)>();
            var systems = new List<ParticleSystem>();
            Material wood = StyleWorld.Surface(StyleSurface.Wood, out float tile);
            if (wood == null)
            {
                wood = ArenaView.MakeMaterial(new Color(0.36f, 0.25f, 0.16f));   // sans le catalogue : une matière à soi, rendue avec le reste
                keeper._materials.Add(wood);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                Vector3 at = StyleWorld.OnGround(new Vector3((float)spots[i].X, 0f, (float)spots[i].Z));
                if (spots[i].Kind != "fumee")
                {
                    broken.Add((PillageLooks.Crate(name + i, tile), at));
                    continue;
                }
                burnt.Add((PillageLooks.Hearth(name + i, tile), at));
                ParticleSystem plume = Plume(root.transform, at + Vector3.up * 0.25f);
                if (plume != null) systems.Add(plume);
            }
            var char_ = new Material(wood) { name = "Bois calciné (V3.29.0)" };
            ArenaView.ApplyColor(char_, new Color(0.13f, 0.115f, 0.105f));
            keeper._materials.Add(char_);
            keeper.Join("Foyers", burnt, char_);
            keeper.Join("Caisses éventrées", broken, wood);
            float dark = (float)PillageLooks.SmokeDark, pale = (float)PillageLooks.SmokePale, alpha = (float)PillageLooks.SmokeAlpha;
            keeper.Follow(systems.ToArray(), new Color(dark, dark * 0.97f, dark * 0.94f, alpha), new Color(pale, pale * 0.98f, pale * 0.95f, alpha * 0.7f));
            foreach (ParticleSystem s in keeper._systems) s.Play();
            return root;
        }

        /// <summary>Réunit des formes posées chacune à sa place en un seul objet.</summary>
        private void Join(string name, List<(StyleMesh Mesh, Vector3 At)> shapes, Material material)
        {
            if (shapes.Count == 0) return;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach ((StyleMesh shape, Vector3 at) in shapes) SpaceView.Append(shape, at, vertices, uvs, triangles);
            Mesh mesh = SpaceView.StoneMesh(name, vertices, uvs, triangles);
            _meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Les fumées <paramref name="systems"/>, de la couleur <paramref name="low"/> à <paramref name="high"/> en plein jour, suivent la lumière du monde.</summary>
        private void Follow(ParticleSystem[] systems, Color low, Color high)
        {
            _systems = systems;
            _low = low;
            _high = high;
            Tint();
        }

        private void Update()
        {
            _next -= Time.unscaledDeltaTime;
            if (_next > 0f) return;
            _next = 1f;
            Tint();
        }

        /// <summary>La couleur des prochaines bouffées suit la lumière du monde (relue une fois par seconde).</summary>
        private void Tint()
        {
            float light = Mathf.Lerp(1f, 0.3f, StyleWorld.NightShare);
            if (Mathf.Abs(light - _shown) < 0.01f) return;
            _shown = light;
            var low = new Color(_low.r * light, _low.g * light, _low.b * light, _low.a);
            var high = new Color(_high.r * light, _high.g * light, _high.b * light, _high.a);
            foreach (ParticleSystem s in _systems)
            {
                if (s == null) continue;
                ParticleSystem.MainModule main = s.main;
                main.startColor = new ParticleSystem.MinMaxGradient(low, high);
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh m in _meshes) if (m != null) Destroy(m);
            foreach (Material m in _materials) if (m != null) Destroy(m);
        }
    }
}
