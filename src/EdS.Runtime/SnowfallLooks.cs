using System;
using System.Collections.Generic;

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
            double share = LowlandShare(season);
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

        // --- V3.23.26 (décision de Damien du 19 décembre 2026, « Vallons au max ») : la neige se pose, s'abrite sous les toits, et a son son.

        /// <summary>
        /// V3.23.26 : neige fraîche posée au plus (même échelle que <see cref="SeasonLook.Snow"/>) : une fine couche, moitié de la neige de
        /// plaine à son plein (<see cref="SeasonLook.WinterSnow"/>).
        /// </summary>
        public const double FreshCap = SeasonLook.WinterSnow * 0.5;

        /// <summary>V3.23.26 : secondes de chute pleine pour poser toute la fine couche, et secondes pour qu'elle fonde une fois la chute finie.</summary>
        public const double FillSeconds = 240, MeltSeconds = 900;

        /// <summary>
        /// V3.23.26 : la neige fraîche (de 0 à <see cref="FreshCap"/>) après <paramref name="seconds"/> s, partant de <paramref name="fresh"/>,
        /// sous une chute de neige montrée <paramref name="falling"/> (0 à 1, <see cref="Split"/>) : elle monte doucement pendant la chute (en
        /// <see cref="FillSeconds"/> s sous une chute pleine), fond plus lentement sans chute (en <see cref="MeltSeconds"/> s). Bornée ; une
        /// valeur invalide (NaN, durée négative) ne change rien.
        /// </summary>
        public static double Settle(double fresh, double falling, double seconds)
        {
            double f = double.IsNaN(fresh) ? 0 : Math.Max(0, Math.Min(FreshCap, fresh));
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0) return f;
            double fall = Unit(falling);
            double next = fall > 0 ? f + FreshCap * fall * seconds / FillSeconds : f - FreshCap * seconds / MeltSeconds;
            return Math.Max(0, Math.Min(FreshCap, next));
        }

        /// <summary>
        /// V3.23.26 : neige montrée au sol : la plus forte de la neige de la saison (<paramref name="seasonSnow"/>, la neige de plaine déjà
        /// dessinée) et de la neige fraîche posée (<paramref name="fresh"/>), qui ne compte que dehors (<paramref name="outside"/>) et quand il
        /// peut neiger là (<paramref name="share"/> &gt; 0 : ni l'Envers, ni l'été). Jamais moins que la neige de la saison : cohérente avec elle.
        /// </summary>
        public static double GroundSnow(double seasonSnow, double fresh, double share, bool outside)
        {
            double season = double.IsNaN(seasonSnow) ? 0 : Math.Max(0, Math.Min(SeasonLook.WinterSnow, seasonSnow));
            if (!outside || !(Unit(share) > 0)) return season;
            double f = double.IsNaN(fresh) ? 0 : Math.Max(0, Math.Min(FreshCap, fresh));
            return Math.Max(season, f * Unit(share));
        }

        /// <summary>
        /// V3.23.26 (revue Codex de la PR #399) : part de neige de la <b>plaine</b>, sans la neige du col : l'hiver (sa transition, puis 1), la
        /// neige de plaine rapportée à son plein, la glace du lac. Elle seule laisse la neige fraîche se poser sur la plaine (<c>_EdsSnow</c>,
        /// sans limite d'altitude).
        /// </summary>
        public static double LowlandShare(SeasonLook season)
        {
            double share = season.Season == 3 ? Unit(season.Blend) : 0;
            share = Math.Max(share, Unit(season.Snow / SeasonLook.WinterSnow));
            return Math.Max(share, Unit(season.Ice));
        }

        /// <summary>
        /// V3.23.26 (revue Codex de la PR #399) : part de neige du <b>col</b> (sa neige rapportée à son plein), sans l'altitude de la caméra : la
        /// neige fraîche du col va dans sa globale (<c>_EdsSnowPass</c>), que les shaders ne posent qu'au-dessus de sa limite.
        /// </summary>
        public static double PassShare(SeasonLook season) => Unit(season.PassSnow / SeasonLook.WinterSnow);

        /// <summary>
        /// V3.23.26 (revue Codex de la PR #399) : neige montrée au sol, plaine et col séparés : la plaine prend la neige fraîche selon
        /// <see cref="LowlandShare"/> (jamais là où seul le col est enneigé), le col selon <see cref="PassShare"/> (sa globale garde le masque
        /// d'altitude) ; aucune ne dépend de la hauteur de la caméra : la couche fond, elle ne disparaît jamais d'un coup. Jamais moins que la
        /// neige de la saison ; rien de frais à l'abri.
        /// </summary>
        public static (double Lowland, double Pass) Ground(SeasonLook season, double fresh, bool outside)
        {
            double lowland = GroundSnow(season.Snow, fresh, LowlandShare(season), outside);
            double pass = GroundSnow(season.PassSnow, fresh, PassShare(season), outside);
            return (lowland, pass);
        }

        /// <summary>
        /// V3.23.26 : l'obstacle <paramref name="id"/> a un toit sous lequel la neige ne tombe pas : maisons, auberge, chapelles, granges,
        /// puits (petit toit), étals (auvent), tours, tentes, et les bâtiments des lieux (moulins, cabanes, bergerie, château, chai, pressoir,
        /// refuge, poste de péage, forge). Les ruines (murs de l'abbaye), haies, palissades et rochers n'en ont pas.
        /// </summary>
        public static bool Roofed(string? id)
        {
            StyleBuilding kind = TownRules.BuildingFor(id ?? string.Empty);
            if (kind != StyleBuilding.None) return kind != StyleBuilding.Woods;
            string key = StyleRules.Key(id ?? string.Empty);
            foreach (string prefix in RoofedPrefixes)
                if (key.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>V3.24.6e : début de l'identifiant de la bâche d'un étal d'artisan (<see cref="StallBuild.Cover"/>), qui n'est pas un obstacle.</summary>
        public const string StallRoof = "auvent_artisan_";

        private static readonly string[] RoofedPrefixes =
        {
            "moulin", "cabane", "bergerie", "chateau", "chai", "pressoir", "refuge", "poste", "forge", "halle", "lavoir", "auvent", "abri", "hutte", "cage",
        };

        /// <summary>
        /// V3.23.26 : hauteur (m) du faîte d'un toit au-dessus du sol : murs du bâtiment (<see cref="TownRules.WallHeight"/>) et sa pente, ou
        /// 4,5 m pour ce qui n'a pas de murs connus (puits, étal, tente, bâtiments des lieux) ; la tour, haute et pleine, à 12 m.
        /// </summary>
        public static double RoofTop(string? id)
        {
            if (id != null && id.StartsWith(StallRoof, StringComparison.Ordinal)) return StallBuild.RoofHeight;
            StyleBuilding kind = TownRules.BuildingFor(id ?? string.Empty);
            double walls = TownRules.WallHeight(kind);
            if (kind == StyleBuilding.Tower) return 12;
            return walls > 0 ? walls + 3 : 4.5;
        }

        /// <summary>V3.23.26 : débord d'un toit au-delà des murs (m) : on ne voit pas de flocon juste contre le mur, sous l'avant-toit.</summary>
        public const double Overhang = 0.6;

        /// <summary>
        /// V3.23.26 : volume de la nappe de neige (0 à 1) : un souffle doux, étouffé, qui suit la chute montrée <paramref name="snow"/> (0 à 1,
        /// déjà nulle à l'abri), moins fort qu'une pluie (au plus 0,55 de la nappe), et rien dans une pièce ni sous l'eau (<paramref name="sheltered"/>).
        /// </summary>
        public static double HushVolume(double snow, bool sheltered) => sheltered ? 0 : 0.55 * Math.Sqrt(Unit(snow));

        /// <summary>
        /// V3.23.26 : le son de la neige qui tombe, fait par le code (aucun fichier) : un souffle doux et étouffé (bruit filtré deux fois vers les
        /// graves, qui ondule lentement), sans clic, en boucle sans claquement (la fin revient en fondu sur le début), crête à 0,6. Déterministe
        /// (graine <paramref name="seed"/>).
        /// </summary>
        public static float[] Hush(int rate, double seconds, uint seed)
        {
            if (rate < 8000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            if (!(seconds >= 1 && seconds <= 20)) throw new ArgumentOutOfRangeException(nameof(seconds));
            int count = (int)(rate * seconds);
            int fade = rate / 2;
            var raw = new double[count + fade];
            uint state = seed | 1;
            double a = 0, b = 0;
            double k = 2 * Math.PI * 380.0 / rate;   // étouffé : un premier filtre vers les graves
            double c = k / (1 + k);
            for (int i = 0; i < raw.Length; i++)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                double noise = (state >> 8) / 8388608.0 - 1;
                a += (noise - a) * c;
                b += (a - b) * c;   // second filtre : un souffle, pas un grésillement
                double swell = 0.75 + 0.25 * Math.Sin(2 * Math.PI * i / (rate * 3.7));   // ondule doucement (3,7 s)
                raw[i] = b * swell;
            }
            var samples = new float[count];
            double peak = 1e-9;
            for (int i = 0; i < count; i++)
            {
                double v = raw[i];
                if (i < fade) v = raw[i] * (i / (double)fade) + raw[count + i] * (1 - i / (double)fade);
                raw[i] = v;
                peak = Math.Max(peak, Math.Abs(v));
            }
            for (int i = 0; i < count; i++) samples[i] = (float)(raw[i] / peak * 0.6);
            return samples;
        }

        private static double Unit(double v) => double.IsNaN(v) ? 0 : v < 0 ? 0 : v > 1 ? 1 : v;
    }

    /// <summary>
    /// V3.23.26 (décision de Damien du 19 décembre 2026 : « la neige ne doit plus traverser les toits ») : les toits autour de la caméra, en
    /// grille de cases d'un mètre, pour savoir en un coup d'œil si un flocon est sous un toit (dans une maison du décor) : il y disparaît.
    /// Construite d'après les obstacles à toit (<see cref="SnowfallLooks.Roofed"/>, débord compris) quand la caméra s'éloigne de son centre ;
    /// chaque case garde la hauteur du plus haut toit qui la couvre (sol du bâtiment compris, fourni par l'appelant). Sans Unity, sans hasard.
    /// Affichage seulement.
    /// </summary>
    public sealed class SnowShelter
    {
        private readonly float[] _tops;
        private readonly int _side;
        private double _minX, _minZ;

        /// <summary>Côté de la grille (m) et taille d'une case (m).</summary>
        public double Side { get; }
        public const double Cell = 1;

        /// <summary>
        /// La caméra doit s'éloigner de plus de ce huitième du côté du centre pour que la grille se refasse (relecture de la PR #399 : au
        /// quart, les flocons les plus loin dans le sens de la marche sortaient de la grille).
        /// </summary>
        public double RebuildDistance => Side / 8;

        public double CenterX => _minX + Side / 2;
        public double CenterZ => _minZ + Side / 2;

        /// <summary>Toits pris en compte à la dernière construction.</summary>
        public int Roofs { get; private set; }

        public bool Built { get; private set; }

        public SnowShelter(double side)
        {
            if (!(side >= 4 && side <= 256)) throw new ArgumentOutOfRangeException(nameof(side));
            _side = (int)Math.Ceiling(side / Cell);
            Side = _side * Cell;
            _tops = new float[_side * _side];
        }

        /// <summary>La grille est à refaire pour une caméra en (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public bool Stale(double x, double z) => !Built || Math.Abs(x - CenterX) > RebuildDistance || Math.Abs(z - CenterZ) > RebuildDistance;

        /// <summary>
        /// Refait la grille centrée en (<paramref name="x"/>, <paramref name="z"/>) d'après <paramref name="obstacles"/> (identifiant et
        /// polygone en mètres) : chaque obstacle à toit couvre les cases dont le centre est dans son polygone élargi du débord, jusqu'à la
        /// hauteur absolue <paramref name="groundAt"/>(centre du bâtiment) + <see cref="SnowfallLooks.RoofTop"/>.
        /// </summary>
        public void Build(double x, double z, IEnumerable<(string Id, IReadOnlyList<(double X, double Z)> Points)> obstacles, Func<double, double, double> groundAt)
        {
            if (obstacles is null) throw new ArgumentNullException(nameof(obstacles));
            if (groundAt is null) throw new ArgumentNullException(nameof(groundAt));
            for (int i = 0; i < _tops.Length; i++) _tops[i] = float.NegativeInfinity;
            _minX = Math.Floor(x - Side / 2);
            _minZ = Math.Floor(z - Side / 2);
            Built = true;
            int roofs = 0;
            foreach (var (id, points) in obstacles)
            {
                if (points is null || points.Count < 3 || !SnowfallLooks.Roofed(id)) continue;
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue, cx = 0, cz = 0;
                foreach (var p in points)
                {
                    x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z);
                    cx += p.X; cz += p.Z;
                }
                x0 -= SnowfallLooks.Overhang; z0 -= SnowfallLooks.Overhang; x1 += SnowfallLooks.Overhang; z1 += SnowfallLooks.Overhang;
                if (x1 < _minX || z1 < _minZ || x0 > _minX + Side || z0 > _minZ + Side) continue;
                cx /= points.Count; cz /= points.Count;
                double ground = groundAt(cx, cz);
                float top = (float)((double.IsNaN(ground) ? 0 : ground) + SnowfallLooks.RoofTop(id));
                roofs++;
                int i0 = Math.Max(0, (int)Math.Floor((x0 - _minX) / Cell)), i1 = Math.Min(_side - 1, (int)Math.Floor((x1 - _minX) / Cell));
                int j0 = Math.Max(0, (int)Math.Floor((z0 - _minZ) / Cell)), j1 = Math.Min(_side - 1, (int)Math.Floor((z1 - _minZ) / Cell));
                for (int i = i0; i <= i1; i++)
                    for (int j = j0; j <= j1; j++)
                    {
                        double px = _minX + (i + 0.5) * Cell, pz = _minZ + (j + 0.5) * Cell;
                        if (!Inside(points, px, pz) && DistanceToEdges(points, px, pz) > SnowfallLooks.Overhang) continue;
                        int k = j * _side + i;
                        if (top > _tops[k]) _tops[k] = top;
                    }
            }
            Roofs = roofs;
        }

        /// <summary>Hauteur du toit au-dessus de la case de (<paramref name="x"/>, <paramref name="z"/>), ou null (ciel ouvert, ou hors de la grille).</summary>
        public double? RoofAt(double x, double z)
        {
            if (!Built) return null;
            int i = (int)Math.Floor((x - _minX) / Cell), j = (int)Math.Floor((z - _minZ) / Cell);
            if (i < 0 || j < 0 || i >= _side || j >= _side) return null;
            float top = _tops[j * _side + i];
            return float.IsNegativeInfinity(top) ? (double?)null : top;
        }

        /// <summary>Un flocon en (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) est sous un toit (il doit disparaître).</summary>
        public bool Covered(double x, double y, double z) => RoofAt(x, z) is double top && y < top;

        private static bool Inside(IReadOnlyList<(double X, double Z)> poly, double x, double z)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Z > z) != (poly[j].Z > z) && x < (poly[j].X - poly[i].X) * (z - poly[i].Z) / (poly[j].Z - poly[i].Z) + poly[i].X) c = !c;
            return c;
        }

        private static double DistanceToEdges(IReadOnlyList<(double X, double Z)> poly, double x, double z)
        {
            double best = double.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                double ax = poly[j].X, az = poly[j].Z, dx = poly[i].X - ax, dz = poly[i].Z - az, len = dx * dx + dz * dz;
                double t = len == 0 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / len));
                double ex = ax + t * dx - x, ez = az + t * dz - z;
                best = Math.Min(best, Math.Sqrt(ex * ex + ez * ez));
            }
            return best;
        }
    }
}
