using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 (« les coups qui font mal ») : le son d'un coup, en trois couches : souffle de l'arme, choc de la matière, grave du poids
    /// (<see cref="ImpactRules.Layers"/>). Les enregistrements du projet servent pour la chair, le bouclier, la parade et l'épée ; le reste est
    /// calculé (<see cref="SoundSynth.Strike"/>). Chaque couche a sa source, parmi quelques-unes qui resservent, pour varier sa hauteur sans
    /// changer celle des autres ; jamais deux fois exactement le même son d'affilée (<see cref="SoundPicker"/>).
    /// </summary>
    public sealed class ImpactAudio
    {
        private const int Variants = SoundSynth.StrikeVariants;
        private static readonly AudioClip[] Clips = new AudioClip[(int)ImpactSound.Count * Variants];

        private readonly AudioSource[] _voices = new AudioSource[Application.isMobilePlatform ? 6 : 9];
        private readonly float[] _ends;

        /// <summary>Les bruitages calculés, puis les quatre enregistrements du catalogue (chair, bouclier, parade, épée).</summary>
        private readonly SoundPicker _picker = new SoundPicker((int)ImpactSound.Count + 4, 20261229);

        public ImpactAudio(Transform ear)
        {
            _ends = new float[_voices.Length];
            var go = new GameObject("Sons des coups");
            go.transform.SetParent(ear, false);
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = go.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }
        }

        /// <summary>Fait d'avance tous les bruitages calculés (sous l'écran de chargement) : aucun accroc au premier coup.</summary>
        public static void Prewarm()
        {
            for (int i = 0; i < Clips.Length; i++) Clip((ImpactSound)(i / Variants), i % Variants);
        }

        private static AudioClip Clip(ImpactSound sound, int variant)
        {
            int i = (int)sound * Variants + variant;
            if (Clips[i] != null) return Clips[i];
            float[] samples = SoundSynth.Strike(sound, SoundMixer.Rate, variant);
            AudioClip clip = AudioClip.Create("Coup " + sound + " " + variant, samples.Length, 1, SoundMixer.Rate, false);
            clip.SetData(samples, 0);
            return Clips[i] = clip;
        }

        /// <summary>L'arme du héros fend l'air ; <paramref name="power"/> : 1 pour une compétence forte (un souffle plus grave s'y ajoute).</summary>
        public void Swing(double power)
        {
            Recorded(StyleSound.Swing, 3, ImpactSound.Air, 0.55, 0, SoundPriority.Normal);
            if (power >= 1) Made(ImpactSound.AirHeavy, HitTrial.Table[ImpactValue.SoundAir], 0, SoundPriority.Low);
        }

        /// <summary>Un adversaire lance son arme : son souffle part <paramref name="delay"/> s plus tard, juste avant le coup.</summary>
        public void SwingLater(double volume, double pan, float delay) =>
            Made(ImpactSound.Air, volume * HitTrial.Table[ImpactValue.SoundAir], pan, SoundPriority.Low, delay);

        /// <summary>Un coup porte, à ce volume (distance comprise) et de ce côté.</summary>
        public void Strike(ImpactMatter matter, ImpactForce force, ImpactGuard guard, double volume, double pan)
        {
            (double hit, double low) = ImpactRules.Layers(HitTrial.Table, force, guard);
            hit *= volume;
            low *= volume;
            if (guard == ImpactGuard.Parried) Recorded(StyleSound.Parry, 2, ImpactSound.Metal, 1.2 * hit, pan, SoundPriority.High);
            else if (guard == ImpactGuard.Blocked) Recorded(StyleSound.Block, 1, ImpactSound.Shield, hit, pan, SoundPriority.Normal);
            else if (matter == ImpactMatter.Flesh) Recorded(StyleSound.Hit, 0, ImpactSound.Flesh, hit, pan, SoundPriority.Normal);
            else Made(ImpactRules.SoundOf(matter, guard), hit, pan, SoundPriority.Normal);
            if (guard == ImpactGuard.Broken) Made(ImpactSound.Shield, 0.8 * hit, pan, SoundPriority.Normal);
            Made(ImpactRules.LowOf(force), low, pan * 0.5, force == ImpactForce.Light ? SoundPriority.Low : SoundPriority.Normal);
        }

        /// <summary>Un corps touche le sol.</summary>
        public void Land(double volume, double pan) => Made(ImpactSound.Landing, 0.7 * volume, pan, SoundPriority.Normal);

        private void Made(ImpactSound sound, double volume, double pan, SoundPriority priority, float delay = 0f)
        {
            if (!(volume > 0.01)) return;
            (int variant, double pitch) = _picker.Pick((int)sound, Variants);
            Play(Clip(sound, variant), pitch, volume, pan, priority, delay);
        }

        /// <summary>L'enregistrement du projet s'il est là, sinon le bruitage calculé <paramref name="fallback"/>.</summary>
        private void Recorded(StyleSound sound, int rank, ImpactSound fallback, double volume, double pan, SoundPriority priority)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            int count = catalog != null ? catalog.SoundCount(sound) : 0;
            if (count == 0)
            {
                Made(fallback, volume, pan, priority);
                return;
            }
            (int variant, double pitch) = _picker.Pick((int)ImpactSound.Count + rank, count);
            Play(catalog.Sound(sound, variant), pitch, volume, pan, priority, 0f);
        }

        private void Play(AudioClip clip, double pitch, double volume, double pan, SoundPriority priority, float delay)
        {
            if (clip == null || !SoundMixer.TryStart(priority, clip.length + delay)) return;
            int voice = 0;
            for (int i = 1; i < _voices.Length; i++)
                if (_ends[i] < _ends[voice]) voice = i;   // une libre, sinon celle qui finit le plus tôt
            AudioSource source = _voices[voice];
            if (source == null) return;
            source.Stop();
            source.clip = clip;
            source.pitch = (float)pitch;
            source.volume = Mathf.Clamp01((float)volume * SoundMixer.Gain(SoundBus.Effects));
            source.panStereo = (float)pan;
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
            _ends[voice] = Time.unscaledTime + delay + clip.length / Mathf.Max(0.5f, (float)pitch);
        }
    }
}
