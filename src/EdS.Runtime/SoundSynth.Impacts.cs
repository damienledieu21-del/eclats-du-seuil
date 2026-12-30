using System;

namespace EdS.Runtime
{
    /// <summary>V3.27.0 : les bruitages d'un coup, joués par couches : souffle de l'arme, choc selon la matière, grave du poids.</summary>
    public enum ImpactSound
    {
        Air = 0,
        AirHeavy = 1,

        // Les sept matières, dans l'ordre d'ImpactMatter.
        Flesh = 2,
        Bone = 3,
        Stone = 4,
        Wood = 5,
        Metal = 6,
        Crystal = 7,
        Echo = 8,

        /// <summary>Le bouclier qui encaisse.</summary>
        Shield = 9,
        LowHeavy = 10,
        LowCritical = 11,
        LowLethal = 12,

        /// <summary>Un corps qui touche le sol.</summary>
        Landing = 13,
        Count = 14,
    }

    public static partial class SoundSynth
    {
        /// <summary>Variantes faites pour chaque bruitage de coup.</summary>
        public const int StrikeVariants = 4;

        /// <summary>
        /// V3.27.0 : le bruitage <paramref name="sound"/> à <paramref name="rate"/> échantillons par seconde, entièrement calculé (rien n'est
        /// téléchargé) ; <paramref name="variant"/> change le grain et la hauteur. Moins d'une demi-seconde.
        /// </summary>
        public static float[] Strike(ImpactSound sound, int rate, int variant)
        {
            CheckRate(rate);
            if (sound < 0 || sound >= ImpactSound.Count) throw new ArgumentOutOfRangeException(nameof(sound));
            var g = new Gen(unchecked(((uint)sound + 97u) * 2654435761u ^ (uint)variant * 40503u));
            double tune = 1 + 0.08 * (EnversLook.Hash01(700 + (int)sound, variant) - 0.5);
            switch (sound)
            {
                case ImpactSound.Air: return Whoosh(rate, 0.17, g, 700 * tune, 2600 * tune);
                case ImpactSound.AirHeavy: return Whoosh(rate, 0.3, g, 230 * tune, 1300 * tune);
                case ImpactSound.Flesh: return Mix(Burst(rate, 0.16, g, 0.3, 0.035, 0.01, 125 * tune, 0.9, tune), Burst(rate, 0.09, g, 0.12, 0.03, 0.02, 0, 0, tune), 0.012, rate);
                case ImpactSound.Bone: return Mix(Ring(rate, 0.14, g, new[] { 780.0, 1420, 2350 }, 0.02, 1.2, tune), Burst(rate, 0.08, g, 0.6, 0.012, 0.004, 210 * tune, 0.5, tune), 0.022, rate);
                case ImpactSound.Stone: return Mix(Burst(rate, 0.16, g, 0.7, 0.024, 0.004, 190 * tune, 0.8, tune), Grainy(rate, 0.24, g, 0.6, 0.014, 0), 0.05, rate);
                case ImpactSound.Wood: return Mix(Ring(rate, 0.2, g, new[] { 212.0, 545, 1130 }, 0.045, 0.8, tune), Burst(rate, 0.08, g, 0.4, 0.016, 0.006, 160 * tune, 0.7, tune), 0, rate);
                case ImpactSound.Metal: return Ring(rate, 0.42, g, new[] { 640.0, 1730, 2890, 4410 }, 0.12, 0.8, tune);
                case ImpactSound.Crystal: return Ring(rate, 0.34, g, new[] { 2100.0, 3350, 4700, 6200 }, 0.06, 1.0, tune);
                case ImpactSound.Echo: return Mix(Shimmer(rate, 0.34, g, 330 * tune, false), Burst(rate, 0.12, g, 0.25, 0.03, 0.01, 95 * tune, 0.6, tune), 0, rate);
                case ImpactSound.Shield: return Mix(Ring(rate, 0.34, g, new[] { 392.0, 930, 1480, 2600 }, 0.08, 0.7, tune), Burst(rate, 0.12, g, 0.3, 0.03, 0.008, 140 * tune, 0.8, tune), 0, rate);
                case ImpactSound.LowHeavy: return Boom(rate, 0.2, g, 96 * tune, 0.07);
                case ImpactSound.LowCritical: return Boom(rate, 0.28, g, 88 * tune, 0.1);
                case ImpactSound.LowLethal: return Boom(rate, 0.42, g, 78 * tune, 0.15);
                default: return Mix(Boom(rate, 0.3, g, 70 * tune, 0.09), Grainy(rate, 0.22, g, 0.25, 0.012, 0), 0.02, rate);
            }
        }

        /// <summary>Le poids d'un coup : une note grave qui tombe d'une octave, sur un choc étouffé.</summary>
        private static float[] Boom(int rate, double seconds, Gen g, double f, double decay)
        {
            var o = new double[(int)(rate * seconds)];
            var lp = new Lp(260, rate);
            double phase = 0;
            for (int i = 0; i < o.Length; i++)
            {
                double t = (double)i / rate;
                phase += 2 * Math.PI * f * (0.5 + 0.5 * Math.Exp(-t / 0.05)) / rate;
                double end = Math.Min(1, (seconds - t) / 0.02);
                o[i] = end * Math.Min(1, t / 0.003) * (Math.Sin(phase) * Math.Exp(-t / decay) + 0.6 * lp.Run(g.Noise()) * Math.Exp(-t / 0.02));
            }
            return Normalize(o, Peak);
        }
    }
}
