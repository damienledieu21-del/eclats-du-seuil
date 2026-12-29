using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : un petit bruit d'un dessous, entendu de temps en temps, au loin.</summary>
    public enum DungeonSound
    {
        Drip = 0,
        Creak,
        Rats,
        Pebbles,
        Chain,
        Chime,
        Draft,

        /// <summary>Le feu d'une torche ou d'un brasero : une boucle, tout près seulement.</summary>
        Fire,
    }

    /// <summary>
    /// V3.28.1 : bruits d'ambiance des dessous, par-dessus la nappe de chaque milieu (V2.54 : <see cref="SoundRules.BedVolume"/>) : gouttes, bois qui craque, rats
    /// au loin, cailloux, chaînes, cristaux, courant d'air, feu des torches. Calculés, toujours les mêmes ; aucun fichier son. Valeurs dans [−1, 1].
    /// </summary>
    public static class DungeonSounds
    {
        /// <summary>Volume (0 à 1) de ces bruits avant le mixage : ils doivent rester derrière la nappe et le combat.</summary>
        public const double Volume = 0.32, FireVolume = 0.20;

        /// <summary>Distance (m) où naît un bruit autour du héros, et portée du feu d'une torche.</summary>
        public const double Near = 6, Far = 15, FireReach = 7;

        /// <summary>Les bruits d'un thème, les plus fréquents répétés.</summary>
        public static IReadOnlyList<DungeonSound> Of(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Mine => new[] { DungeonSound.Creak, DungeonSound.Creak, DungeonSound.Pebbles, DungeonSound.Drip, DungeonSound.Draft, DungeonSound.Rats },
            DungeonTheme.Crypt => new[] { DungeonSound.Draft, DungeonSound.Pebbles, DungeonSound.Rats, DungeonSound.Chain, DungeonSound.Drip },
            DungeonTheme.Sewer => new[] { DungeonSound.Drip, DungeonSound.Drip, DungeonSound.Rats, DungeonSound.Rats, DungeonSound.Chain },
            DungeonTheme.Gallery => new[] { DungeonSound.Chime, DungeonSound.Chime, DungeonSound.Draft, DungeonSound.Pebbles },
            DungeonTheme.Drowned => new[] { DungeonSound.Drip, DungeonSound.Drip, DungeonSound.Creak, DungeonSound.Draft },
            DungeonTheme.Cave => new[] { DungeonSound.Drip, DungeonSound.Drip, DungeonSound.Pebbles, DungeonSound.Draft },
            _ => Array.Empty<DungeonSound>(),
        };

        /// <summary>
        /// Le bruit numéro <paramref name="count"/> d'un dessous : lequel, dans quelle direction (degrés), à quelle distance (m), et l'attente (s) avant le
        /// suivant : 4 à 12 s.
        /// </summary>
        public static (DungeonSound Sound, double Angle, double Distance, double Wait) Next(DungeonTheme theme, int count, int salt)
        {
            IReadOnlyList<DungeonSound> of = Of(theme);
            double H(int k) => StallMesh.Hash(count * 1.37 + salt * 0.71 + k * 5.13);
            return (of.Count == 0 ? DungeonSound.Drip : of[(int)(H(1) * of.Count) % of.Count], H(2) * 360, Near + (Far - Near) * H(3), 4 + 8 * H(4));
        }

        /// <summary>Durée (s) d'un bruit.</summary>
        public static double Seconds(DungeonSound sound) => sound switch
        {
            DungeonSound.Drip => 1.1,
            DungeonSound.Creak => 1.6,
            DungeonSound.Rats => 1.4,
            DungeonSound.Pebbles => 1.5,
            DungeonSound.Chain => 1.6,
            DungeonSound.Chime => 2.6,
            DungeonSound.Draft => 4.0,
            _ => 4.0,
        };

        /// <summary>Le bruit <paramref name="sound"/>, variante <paramref name="variant"/>, à <paramref name="rate"/> échantillons par seconde (mono).</summary>
        public static float[] Samples(DungeonSound sound, int rate, int variant)
        {
            if (rate < 4000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            int n = (int)(Seconds(sound) * rate);
            var s = new double[n];
            uint state = unchecked((uint)(variant * 7919 + (int)sound * 104729 + 17)) | 1u;
            double Noise()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state / 2147483648.0 - 1;
            }
            double H(int k) => StallMesh.Hash(variant * 3.7 + k * 1.93 + (int)sound);
            // Un son bref : fréquence qui glisse, extinction.
            void Tone(double at, double length, double from, double to, double level, double decay, double buzz = 0)
            {
                double phase = 0;
                int first = (int)(at * rate), count = Math.Min(n - first, (int)(length * rate));
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)rate, u = i / (double)Math.Max(1, count);
                    phase += 2 * Math.PI * (from + (to - from) * u) / rate;
                    double wave = Math.Sin(phase) + buzz * Math.Sin(phase * 2.01) + buzz * 0.5 * Math.Sin(phase * 3.02);
                    s[first + i] += level * wave * Math.Exp(-t * decay) * Math.Min(1, i / (0.0015 * rate)) * Math.Min(1, (count - i) / (0.004 * rate));
                }
            }
            // Un souffle filtré : bande étroite autour d'une fréquence.
            void Breath(double at, double length, double frequency, double width, double level, double attack, double decay)
            {
                int first = (int)(at * rate), count = Math.Min(n - first, (int)(length * rate));
                double low = 0, band = 0, f = 2 * Math.Sin(Math.PI * Math.Min(0.24, frequency / rate)), q = Math.Max(0.05, width);
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)rate;
                    low += f * band;
                    double high = Noise() - low - q * band;
                    band += f * high;
                    s[first + i] += level * band * Math.Min(1, t / attack) * Math.Exp(-t * decay) * Math.Min(1, (count - i) / (0.01 * rate));
                }
            }
            switch (sound)
            {
                case DungeonSound.Drip:
                    for (int k = 0; k < 1 + (int)(H(1) * 1.9); k++)
                    {
                        double at = k * (0.24 + 0.2 * H(2)), pitch = 900 + 900 * H(k + 3);
                        Tone(at, 0.09, pitch, pitch * 1.9, 0.8, 38);
                        Tone(at + 0.115, 0.07, pitch * 1.3, pitch * 2.2, 0.24, 46);   // l'écho sur la roche
                        Tone(at + 0.26, 0.06, pitch * 1.3, pitch * 2.1, 0.09, 46);
                    }
                    break;
                case DungeonSound.Creak:
                {
                    // Le bois qui travaille : de petits à-coups qui se resserrent puis se relâchent.
                    double t = 0.02;
                    for (int k = 0; t < 1.2; k++)
                    {
                        double u = t / 1.2, pitch = 170 + 130 * Math.Sin(Math.PI * u) + 40 * H(k);
                        Tone(t, 0.035, pitch, pitch * 0.92, 0.5 * Math.Sin(Math.PI * u), 60, 0.6);
                        Breath(t, 0.02, 900 + 500 * H(k + 5), 0.6, 0.25 * Math.Sin(Math.PI * u), 0.001, 90);
                        t += 0.055 - 0.034 * Math.Sin(Math.PI * u) + 0.012 * H(k + 9);
                    }
                    break;
                }
                case DungeonSound.Rats:
                    for (int k = 0; k < 4 + (int)(H(1) * 4); k++)
                    {
                        double at = 0.05 + k * 0.13 + 0.07 * H(k + 2), pitch = 2600 + 1500 * H(k + 12);
                        Tone(at, 0.05 + 0.04 * H(k + 20), pitch, pitch * (0.8 + 0.5 * H(k + 30)), 0.34, 22, 0.25);
                    }
                    for (int k = 0; k < 12; k++) Breath(0.7 + k * 0.045, 0.02, 2400, 0.8, 0.13, 0.001, 140);   // les pattes qui filent
                    break;
                case DungeonSound.Pebbles:
                {
                    double t = 0.01, gap = 0.17 + 0.08 * H(1);
                    for (int k = 0; t < 1.3 && k < 14; k++)
                    {
                        double level = 0.7 * Math.Exp(-k * 0.22), pitch = 1100 + 1400 * H(k + 2);
                        Tone(t, 0.03, pitch, pitch * 0.7, level * 0.5, 120, 0.3);
                        Breath(t, 0.03, pitch * 1.4, 0.7, level, 0.0006, 110);
                        t += gap;
                        gap *= 0.80 + 0.1 * H(k + 30);
                    }
                    break;
                }
                case DungeonSound.Chain:
                    for (int k = 0; k < 9; k++)
                    {
                        double at = 0.03 + k * 0.12 + 0.05 * H(k), pitch = 1500 + 1700 * H(k + 10), level = 0.34 * Math.Sin(Math.PI * (k + 0.7) / 9.5);
                        Tone(at, 0.22, pitch, pitch, level, 26);
                        Tone(at, 0.18, pitch * 2.76, pitch * 2.76, level * 0.5, 34);
                    }
                    break;
                case DungeonSound.Chime:
                {
                    double root = 660 * (H(1) > 0.5 ? 1 : 1.125);
                    foreach (double ratio in new[] { 1, 2.756, 5.404 }) Tone(0.01, 2.5, root * ratio, root * ratio, 0.4 / ratio, 1.6 + ratio * 0.5);
                    Tone(0.32 + 0.2 * H(2), 2.0, root * 1.5, root * 1.5, 0.2, 2.2);
                    break;
                }
                case DungeonSound.Draft:
                {
                    double low = 0, band = 0;
                    for (int i = 0; i < n; i++)
                    {
                        double u = i / (double)n, f = 2 * Math.Sin(Math.PI * (260 + 190 * Math.Sin(u * 5 + variant) + 60 * Math.Sin(u * 17)) / rate);
                        low += f * band;
                        band += f * (Noise() - low - 0.22 * band);
                        s[i] = band * Math.Sin(Math.PI * u) * Math.Sin(Math.PI * u) * 0.5;
                    }
                    break;
                }
                default:   // le feu : un souffle grave et des craquements ; la fin revient sur le début
                {
                    double low = 0;
                    for (int i = 0; i < n; i++)
                    {
                        low += 0.035 * (Noise() - low);
                        s[i] = low * 1.5;
                    }
                    for (int k = 0; k < 42; k++) Breath(H(k) * (Seconds(sound) - 0.06), 0.03, 1400 + 2600 * H(k + 60), 0.5, 0.18 + 0.5 * Math.Pow(H(k + 120), 4), 0.0008, 130);
                    int fade = rate / 4;
                    for (int i = 0; i < fade; i++)
                    {
                        double k = i / (double)fade;
                        s[n - fade + i] = s[n - fade + i] * (1 - k) + s[i] * k;
                    }
                    var looped = new double[n - fade];
                    Array.Copy(s, fade, looped, 0, looped.Length);
                    s = looped;
                    break;
                }
            }
            double peak = 1e-9;
            foreach (double v in s) peak = Math.Max(peak, Math.Abs(v));
            var result = new float[s.Length];
            for (int i = 0; i < s.Length; i++) result[i] = (float)(s[i] / peak * 0.85);
            return result;
        }
    }
}
