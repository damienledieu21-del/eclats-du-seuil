using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.17 : quantités de la neige qui tombe pour une classe de machine (voir <see cref="SnowfallLooks.Profile"/>) : flocons vivants au
    /// plus, flocons émis par seconde sous une averse pleine (colonne de référence), côté de la boîte d'émission autour de la caméra (m),
    /// taille des flocons (m), vitesse de chute (m/s), force et fréquence de la dérive (bruit des particules).
    /// </summary>
    public readonly struct SnowfallProfile
    {
        public SnowfallProfile(int maxFlakes, double rate, double area, double minSize, double maxSize, double minSpeed, double maxSpeed, double drift,
            double driftFrequency)
        {
            MaxFlakes = maxFlakes;
            Rate = rate;
            Area = area;
            MinSize = minSize;
            MaxSize = maxSize;
            MinSpeed = minSpeed;
            MaxSpeed = maxSpeed;
            Drift = drift;
            DriftFrequency = driftFrequency;
        }

        public int MaxFlakes { get; }
        public double Rate { get; }
        public double Area { get; }
        public double MinSize { get; }
        public double MaxSize { get; }
        public double MinSpeed { get; }
        public double MaxSpeed { get; }
        public double Drift { get; }
        public double DriftFrequency { get; }
    }

    /// <summary>
    /// V3.23.17 (décision de Damien du 18 décembre 2026, 0 h 22 : « oui à la neige qui tombe » à la place de la pluie en hiver) : la règle
    /// « neige ou pluie » de la météo montrée, sans Unity. Quand la météo fait tomber de la pluie (<see cref="WeatherLook.Rain"/>), une part
    /// (<see cref="SnowShare"/>) tombe en neige : toute en hiver installé, en neige de plaine ou par lac gelé, au col au-dessus de la limite de
    /// la neige ; mêlée de pluie pendant les sept jours où l'hiver vient. Les flocons sont lents, blancs et dérivent ; leur nombre suit la
    /// machine (<see cref="Profile"/>). Rien dans une pièce ni dans un dessous (pas de pluie non plus), rien dans l'Envers (sa saison figée,
    /// <see cref="EnversLook.Season"/>, n'a ni neige ni glace, et rien n'y tombe). Affichage seulement : aucune règle, aucune donnée, aucune
    /// sauvegarde, aucun journal ne change.
    /// </summary>
    public static class SnowfallLooks
    {
        /// <summary>Colonne de neige la plus basse (m), marge au-dessus de la caméra (m) et colonne de référence du débit (m).</summary>
        public const double MinColumn = 9, ColumnAboveCamera = 4, ReferenceColumn = 14;

        /// <summary>
        /// Part de la chute qui tombe en neige (0 : pluie, 1 : neige) pour la saison montrée <paramref name="season"/>, au-dessus d'un sol à
        /// <paramref name="groundHeight"/> m (hauteur du relief affiché sous la caméra : la neige du col). La plus forte de : l'hiver
        /// (sa transition, puis 1), la neige de plaine (rapportée à son plein, <see cref="SeasonLook.WinterSnow"/>), la glace du lac, et la
        /// neige du col au-dessus de sa limite (fondu de <see cref="SeasonLook.SnowBand"/> m). Bornée de 0 à 1 ; une valeur invalide (NaN)
        /// ne compte pas.
        /// </summary>
        public static double SnowShare(SeasonLook season, double groundHeight)
        {
            double share = season.Season == 3 ? Unit(season.Blend) : 0;
            share = Math.Max(share, Unit(season.Snow / SeasonLook.WinterSnow));
            share = Math.Max(share, Unit(season.Ice));
            if (season.PassSnow > 0 && !double.IsNaN(groundHeight) && !double.IsInfinity(groundHeight))
            {
                double above = Unit((groundHeight - (season.SnowLine - SeasonLook.SnowBand)) / SeasonLook.SnowBand);
                share = Math.Max(share, Unit(season.PassSnow / SeasonLook.WinterSnow) * above);
            }
            return share;
        }

        /// <summary>La chute montrée : (pluie, neige), chacune de 0 à 1, pour une chute <paramref name="rain"/> et une part de neige <paramref name="share"/>.</summary>
        public static (double Rain, double Snow) Split(double rain, double share)
        {
            double r = Unit(rain), s = Unit(share);
            return (r * (1 - s), r * s);
        }

        /// <summary>
        /// Revue Codex de la PR #389 : la pluie qu'on entend (0 à 1) pour une chute <paramref name="rain"/> et une part de neige
        /// <paramref name="share"/> : dehors, la part de pluie (<see cref="Split"/>) ; à l'abri (<paramref name="sheltered"/> : pièce,
        /// dessous, où rien ne tombe à l'écran), la chute entière, non partagée : la pluie sur le toit s'entend comme avant, même en hiver
        /// (la saison d'une pièce, <see cref="SeasonLook.Indoors"/>, garde son hiver).
        /// </summary>
        public static double HeardRain(double rain, double share, bool sheltered) => sheltered ? Unit(rain) : Split(rain, share).Rain;

        /// <summary>
        /// Quantités de la neige selon la machine : PC complet 2 400 flocons au plus sur 30 m de côté ; PC modeste 1 200 sur 24 m ; téléphone
        /// 500 sur 18 m, plus gros et sans seconde octave de dérive. Le débit fait que la colonne de référence remplie ne dépasse jamais le plafond.
        /// </summary>
        public static SnowfallProfile Profile(DeviceTier tier) => tier switch
        {
            DeviceTier.Phone => new SnowfallProfile(500, 29, 18, 0.06, 0.12, 0.9, 1.5, 0.45, 0.25),
            DeviceTier.Modest => new SnowfallProfile(1200, 70, 24, 0.05, 0.1, 0.9, 1.5, 0.55, 0.3),
            _ => new SnowfallProfile(2400, 140, 30, 0.04, 0.09, 0.9, 1.5, 0.6, 0.3),
        };

        /// <summary>
        /// Colonne de neige pour une caméra à <paramref name="cameraHeight"/> m au-dessus du sol (comme la pluie, <see cref="WeatherCycle.RainColumn"/>) :
        /// les flocons naissent au-dessus de la caméra et vivent assez pour que le plus lent (<paramref name="minSpeed"/>) touche le sol ;
        /// le débit baisse d'autant quand la colonne grandit au-delà de <see cref="ReferenceColumn"/> m.
        /// </summary>
        public static (double Height, double Lifetime, double RateFactor) Column(double cameraHeight, double minSpeed)
        {
            if (!(minSpeed > 0)) throw new ArgumentOutOfRangeException(nameof(minSpeed));
            double h = double.IsNaN(cameraHeight) || double.IsInfinity(cameraHeight) ? 0 : Math.Max(0, cameraHeight);
            double height = Math.Max(MinColumn, h + ColumnAboveCamera);
            double life = height / minSpeed * 1.05;
            double reference = ReferenceColumn / minSpeed * 1.05;
            return (height, life, Math.Min(1, reference / life));
        }

        private static double Unit(double v) => double.IsNaN(v) ? 0 : v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
