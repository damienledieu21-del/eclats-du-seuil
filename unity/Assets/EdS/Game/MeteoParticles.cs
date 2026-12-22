using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : les particules de l'incendie, du seau et de la foudre. Cinq systèmes en tout, faits une fois,
    /// partagés par tout le champ (jamais un par case), au plafond de la machine (<see cref="MeteoLooks.Budget"/>) ; chaque image y lance
    /// quelques particules (<see cref="ParticleSystem.Emit(ParticleSystem.EmitParams, int)"/>), sans rien créer. Matières du feu de camp de
    /// Gaspard et de la fumée des forges ; sans elles (projet non préparé), aucune particule.
    /// </summary>
    internal sealed class MeteoParticles
    {
        private readonly System.Random _random = new System.Random(20261221);
        private readonly ParticleSystem _flames, _cores, _smoke, _embers, _water;
        private static Material _coreMaterial, _emberMaterial;

        internal MeteoBudget Budget { get; }

        internal MeteoParticles(Transform root)
        {
            Budget = MeteoLooks.Budget(Application.isMobilePlatform, DeviceQuality.Scene.Particles);
            Material soft = Effects.SmokeMaterial();
            Material core = WorldMarkers.FireMaterial(ref _coreMaterial, "fumee", "Cœur des flammes de l'incendie");
            Material ember = WorldMarkers.FireMaterial(ref _emberMaterial, "etincelle", "Braises de l'incendie");
            // Le corps des flammes est en fondu ordinaire (orange, lisible en plein soleil sur le blé clair) ; leur cœur, additif, l'éclaire.
            _flames = Make(root, "Flammes de l'incendie", soft, Budget.Flames, 1f, 0.25f, new Color(0.95f, 0.3f, 0.12f), 0.1f, 0f);
            _cores = Make(root, "Cœur des flammes", core, Budget.Cores, 1f, 0.2f, new Color(1f, 0.4f, 0.12f), 0.1f, 0f);
            _smoke = Make(root, "Fumée de l'incendie", soft, Budget.Smoke, 1f, 4f, Color.white, 0.14f, -0.01f);
            _embers = Make(root, "Braises de l'incendie", ember, Budget.Embers, 1f, 0.4f, new Color(1f, 0.35f, 0.1f), 0.05f, 0.05f);
            _water = Make(root, "Eau du seau", soft, Budget.Water, 1f, 0.7f, Color.white, 0.04f, 1f);
            if (_water != null)
            {
                var renderer = _water.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.06f;
                renderer.lengthScale = 1.4f;
            }
        }

        private static ParticleSystem Make(Transform root, string name, Material material, int max, float size0, float size1, Color end, float full, float gravity)
        {
            if (material == null || max <= 0) return null;
            ParticleSystem system = WorldMarkers.FireSystem(root, name, Vector3.zero, material, max, out ParticleSystem.MainModule main);
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;   // émises loin de leur pivot : toujours simulées (comme Effects)
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, size0, 1f, size1));
            system.Play();
            return system;
        }

        internal float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private void Emit(ParticleSystem system, Vector3 at, Vector3 velocity, float size, float life, Color color)
        {
            if (system == null) return;
            var p = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = color,
                rotation = Range(0f, 360f),
                applyShapeToPosition = false,
            };
            system.Emit(p, 1);
        }

        /// <summary>La nuit, la fumée et la vapeur, non éclairées, s'assombrissent avec le monde.</summary>
        private static float Daylight => Mathf.Lerp(1f, 0.3f, StyleWorld.NightShare);

        /// <summary>Vent (m/s), dans le sens où il couche l'herbe (<c>Herbe.shader</c>).</summary>
        private static readonly Vector3 Wind = new Vector3(0.9f, 0f, 0.68f);

        /// <summary>Une langue de feu sur la case centrée en <paramref name="cell"/>, de demi-côté <paramref name="half"/>.</summary>
        internal void Flame(Vector3 cell, float half)
        {
            float x = cell.x + Range(-half, half), z = cell.z + Range(-half, half);
            var at = new Vector3(x, StyleWorld.StandHeight(x, z) + Range(0.2f, 0.5f), z);
            Emit(_flames, at, new Vector3(0f, Range(1.6f, 3f), 0f) + Wind * 0.35f, Range(0.9f, 1.7f), Range(0.6f, FlameLife), new Color(1f, Range(0.42f, 0.62f), 0.1f, 0.95f));
        }

        internal const float FlameLife = 1f, CoreLife = 0.75f, SmokeLife = 9f, EmberLife = 2.4f;

        internal void Core(Vector3 cell, float half)
        {
            float x = cell.x + Range(-half, half), z = cell.z + Range(-half, half);
            var at = new Vector3(x, StyleWorld.StandHeight(x, z) + Range(0.15f, 0.35f), z);
            Emit(_cores, at, new Vector3(0f, Range(1.1f, 2f), 0f) + Wind * 0.3f, Range(0.5f, 1f), Range(0.45f, CoreLife), new Color(1f, Range(0.6f, 0.78f), 0.28f, 0.7f));
        }

        /// <summary>Une bouffée du panache : sombre, elle monte, grossit et penche avec le vent ; visible de loin.</summary>
        internal void Plume(Vector3 cell, float half)
        {
            var at = cell + new Vector3(Range(-half, half) * 0.6f, Range(1.6f, 2.4f), Range(-half, half) * 0.6f);
            float grey = Range(0.16f, 0.3f) * Daylight;
            Emit(_smoke, at, new Vector3(0f, Range(1.7f, 2.6f), 0f) + Wind * Range(0.7f, 1.1f), Range(1.2f, 1.9f), Range(6f, SmokeLife), new Color(grey, grey * 0.97f, grey * 0.93f, 0.75f));
        }

        /// <summary>Une braise qui s'envole d'un point du sol.</summary>
        internal void Ember(Vector3 at, float up = 1.6f)
        {
            Emit(_embers, at, new Vector3(Range(-0.5f, 0.5f), Range(0.4f, 1f) * up, Range(-0.5f, 0.5f)) + Wind * 0.6f, Range(0.08f, 0.17f), Range(1.1f, EmberLife),
                new Color(1f, Range(0.5f, 0.8f), 0.25f, 1f));
        }

        /// <summary>Une bouffée de vapeur blanche (case éteinte) ou de poussière de paille (case fauchée).</summary>
        internal void Puff(Vector3 at, Color color, float size, float up, float life)
        {
            float light = Daylight;
            Emit(_smoke, at, new Vector3(Range(-0.4f, 0.4f), Range(0.6f, 1f) * up, Range(-0.4f, 0.4f)) + Wind * 0.25f, size * Range(0.7f, 1.2f), life * Range(0.7f, 1f),
                new Color(color.r * light, color.g * light, color.b * light, color.a));
        }

        /// <summary>Une goutte de la gerbe d'eau.</summary>
        internal void Drop(Vector3 at, Vector3 velocity, float size)
        {
            float light = Daylight;
            Emit(_water, at, velocity, size, Range(0.7f, 1.1f), new Color(0.78f * light, 0.89f * light, 0.96f * light, 1f));
        }
    }
}
