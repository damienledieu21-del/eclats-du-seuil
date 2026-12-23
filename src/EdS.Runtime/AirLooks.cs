using System;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 23 décembre 2026 : l'air entre la caméra et l'horizon, sans Unity. Deux défauts : sous l'orage, les collines lointaines gardaient
    /// une brume bleu clair sous un plafond noir (une bande lumineuse à bord net) ; et la brume du matin, déclarée par le monde (celle des Échos de
    /// la brume), ne se voyait plus depuis que la vue porte à 900 m (V2.27) : sa distance était une part de la vue, donc 530 m au lieu de 150.
    /// Affichage seulement.
    /// </summary>
    public static class AirLooks
    {
        /// <summary>Fin (m) de la brume du matin la plus forte, quelle que soit la distance de vue de la machine.</summary>
        public const double MistThick = 80;

        /// <summary>
        /// Début et fin (m) de la brume, une fois celle du matin comptée, à partir de <paramref name="range"/> (pluie, cicatrice, fête :
        /// <see cref="FogRules.Range"/>), qu'elle ne recule jamais. Relecture indépendante de la PR #429 : début et fin partent de ceux du moment et se
        /// rapprochent avec <paramref name="mist"/> (0 à 1), sans seuil : la brume se lève et se dissipe sans saut. Toujours 0 ≤ début &lt; fin.
        /// </summary>
        public static (double Start, double End) WithMist((double Start, double End) range, double mist)
        {
            double m = Clamp(mist);
            if (m == 0 || range.End <= MistThick) return range;
            double end = range.End * Math.Pow(MistThick / range.End, m), near = end * 0.25 * (1 - m), share = Math.Min(1, m * 2.5);
            return (Math.Min(range.Start, range.Start + (near - range.Start) * share), end);
        }

        /// <summary>
        /// Relecture indépendante de la PR #429 (une nappe couchée, coupée par la pente, montrait un bord droit) : la hauteur où poser une nappe dont le sol,
        /// au milieu et aux quatre bords, est à <paramref name="grounds"/> : au-dessus du plus haut, ou null si le terrain n'est pas presque plat.
        /// </summary>
        public static double? BankGround(params double[] grounds)
        {
            if (grounds is null) throw new ArgumentNullException(nameof(grounds));
            double low = double.MaxValue, high = double.MinValue;
            foreach (double g in grounds)
            {
                low = Math.Min(low, g);
                high = Math.Max(high, g);
            }
            return high - low <= BankSlack ? high : (double?)null;
        }

        /// <summary>Écart (m) de hauteur du sol permis sous une nappe, et places essayées au plus à chaque pose.</summary>
        public const double BankSlack = 0.3;

        public const int BankTries = 6;

        /// <summary>
        /// La couleur de la brume <paramref name="fog"/> (déjà teintée par l'heure) sous le temps <paramref name="look"/> : grise dès l'averse, d'un gris
        /// d'ardoise sous l'orage, jamais plus claire que lui ; les nuages (<c>CielOrage.hlsl</c>) partent d'elle, donc les collines s'y fondent. La
        /// nuit (<paramref name="night"/>, 0 à 1), la brume du matin est un peu plus pâle : elle se lit sur le noir.
        /// </summary>
        public static StyleTint Fog(StyleTint fog, WeatherLook look, double night)
        {
            (double cover, double dark) = WeatherCycle.StormSky(look);
            double grey = 0.3 * fog.R + 0.59 * fog.G + 0.11 * fog.B, level = grey * (StormFog + (ShowerFog - StormFog) * (1 - dark));
            StyleTint storm = new StyleTint(level * 0.94, level * 0.99, level * 1.08);
            StyleTint shown = StyleTint.Lerp(fog, storm, 0.9 * cover);
            return StyleTint.Lerp(shown, new StyleTint(0.4, 0.46, 0.57), 0.45 * Clamp(look.Mist) * Clamp(night) * (1 - cover));
        }

        /// <summary>Clarté de la brume, en part de celle de l'heure, sous une averse et sous un orage plein.</summary>
        public const double ShowerFog = 0.86, StormFog = 0.56;

        /// <summary>
        /// Part de la couleur de la brume dans l'horizon peint : un peu toujours (0,18), presque tout sous un ciel d'orage ou dans la brume du matin :
        /// les montagnes du fond ne restent pas claires et nettes derrière un rideau de pluie.
        /// </summary>
        public static double HorizonVeil(WeatherLook look) =>
            Math.Max(0.18, Math.Max(0.85 * WeatherCycle.StormSky(look).Cover, 0.75 * Clamp(look.Mist * 1.4)));

        /// <summary>
        /// Les nappes basses de la brume du matin autour de la caméra : combien au plus (téléphone, PC modeste, PC), rayon (m) où elles naissent, taille
        /// (m), hauteur (m) au-dessus du sol, durée (s) et dérive (m/s). Grandes, lentes, très transparentes : elles rasent l'herbe.
        /// </summary>
        public const double BankNear = 7, BankFar = 46, BankMinSize = 7, BankMaxSize = 15, BankMinHeight = 0.25, BankMaxHeight = 0.9, BankSeconds = 16, BankDrift = 0.3;

        public static int Banks(DeviceTier tier) => tier == DeviceTier.Phone ? 12 : tier == DeviceTier.Modest ? 26 : 44;

        /// <summary>Opacité (0 à 1) d'une nappe au milieu de sa vie, pour une brume de force <paramref name="mist"/>.</summary>
        public static double BankAlpha(double mist) => 0.2 * Math.Min(1, Clamp(mist) * 1.5);

        /// <summary>Place de la nappe <paramref name="index"/> autour de la caméra : angle et distance (m) répartis sans trou ni amas, toujours les mêmes.</summary>
        public static (double X, double Z) BankPlace(int index)
        {
            double angle = index * 2.399963229728653, share = Math.Sqrt((index * 7 % 44 + 0.5) / 44);   // angle d'or ; les anneaux se remplissent ensemble
            double distance = BankNear + (BankFar - BankNear) * share;
            return (Math.Cos(angle) * distance, Math.Sin(angle) * distance);
        }

        private static double Clamp(double v) => !(v > 0) ? 0 : v > 1 ? 1 : v;
    }
}
