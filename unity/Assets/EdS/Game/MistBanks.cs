using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Essai du 23 décembre 2026 (« l'Écho vient un matin de brume, mais aucune brume ne se voit ») : les nappes basses de la brume du matin, quelques
    /// grandes fumées couchées qui dérivent au ras du sol autour de la caméra, en plus de la brume de fond (<see cref="AirLooks"/>). De la couleur de la
    /// brume du moment ; nombre selon la machine ; rien à l'abri. Suivies par <see cref="StyleWeather"/>.
    /// </summary>
    internal sealed class MistBanks
    {
        private readonly ParticleSystem _system;
        private readonly int _max;
        private float _wait;
        private int _next;

        public MistBanks(Transform parent)
        {
            _max = AirLooks.Banks(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
            Material smoke = Effects.SmokeMaterial();
            if (smoke == null || _max <= 0) return;
            _system = WorldMarkers.FireSystem(parent, "Nappes de brume", Vector3.zero, smoke, _max, out ParticleSystem.MainModule main);
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = _system.emission;
            emission.enabled = false;   // posées une à une, chacune sur son sol
            _system.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ParticleSystem.ColorOverLifetimeModule fade = _system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            _system.Play();
        }

        /// <summary>À chaque image : pose une nappe quand il en est temps ; <paramref name="mist"/> à 0 : les dernières s'effacent d'elles-mêmes.</summary>
        public void Update(float mist, Vector3 camera, float deltaTime)
        {
            if (_system == null || mist <= 0.05f || deltaTime <= 0f) return;
            _wait -= deltaTime;
            if (_wait > 0f) return;
            // En arrivant dans la brume, elles sont vite là ; ensuite, une nappe remplace celle qui s'efface.
            float turn = (float)AirLooks.BankSeconds / _max;
            _wait = _system.particleCount < _max / 2 ? turn * 0.15f : turn;
            (double dx, double dz) = AirLooks.BankPlace(_next++);
            float x = camera.x + (float)dx, z = camera.z + (float)dz, pick = Mathf.Repeat(_next * 0.618f, 1f);
            float height = Mathf.Lerp((float)AirLooks.BankMinHeight, (float)AirLooks.BankMaxHeight, pick);
            Color color = RenderSettings.fogColor;
            color.a = (float)AirLooks.BankAlpha(mist);
            var bank = new ParticleSystem.EmitParams
            {
                position = new Vector3(x, StyleWorld.StandHeight(x, z) + height, z),
                velocity = new Vector3(0.8f, 0f, 0.6f) * (float)AirLooks.BankDrift,
                startSize = Mathf.Lerp((float)AirLooks.BankMinSize, (float)AirLooks.BankMaxSize, 1f - pick),
                startLifetime = (float)AirLooks.BankSeconds * (0.8f + 0.4f * pick),
                startColor = color,
                rotation = pick * 360f,
            };
            if (!_system.isPlaying) _system.Play();   // arrêté à l'abri
            _system.Emit(bank, 1);
        }

        /// <summary>À l'abri ou dans un souvenir : plus aucune nappe, tout de suite.</summary>
        public void Hide()
        {
            if (_system != null && _system.particleCount > 0) _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _wait = 0f;
        }
    }
}
