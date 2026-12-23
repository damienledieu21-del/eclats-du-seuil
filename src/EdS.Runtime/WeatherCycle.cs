using System;
using System.Collections.Generic;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.2 (météo) : ce que le temps change à l'affichage, en <b>facteurs</b> appliqués par-dessus la lumière de l'heure
    /// (<see cref="DayLight"/>, elle-même appliquée aux réglages du catalogue) : soleil voilé, ambiance plus basse et plus grise, ciel couvert,
    /// brume rapprochée, couleurs lavées, pluie, sol mouillé. Par temps clair, tout vaut 1 (ou 0) : le catalogue et la nuit de V2.1 ne changent
    /// pas. Affichage seulement : le moteur ne la connaît pas.
    /// </summary>
    public readonly struct WeatherLook
    {
        public WeatherLook(WeatherKind kind, double sun, double ambient, StyleTint ambientTint, double sky, StyleTint fogTint, double fogStart, double fogEnd,
            double exposure, double saturation, double rain, double storm, double mist, double wetness, double lamps)
        {
            Kind = kind;
            Sun = sun;
            Ambient = ambient;
            AmbientTint = ambientTint;
            Sky = sky;
            FogTint = fogTint;
            FogStart = fogStart;
            FogEnd = fogEnd;
            Exposure = exposure;
            Saturation = saturation;
            Rain = rain;
            Storm = storm;
            Mist = mist;
            Wetness = wetness;
            Lamps = lamps;
        }

        public WeatherKind Kind { get; }

        /// <summary>Force de la lumière directionnelle (soleil ou lune), en part de celle de l'heure (les nuages la voilent).</summary>
        public double Sun { get; }

        /// <summary>Force de l'ambiance, en part de celle de l'heure.</summary>
        public double Ambient { get; }

        /// <summary>Teinte de l'ambiance (grise et froide sous la pluie).</summary>
        public StyleTint AmbientTint { get; }

        /// <summary>Clarté du ciel, en part de celle de l'heure.</summary>
        public double Sky { get; }

        /// <summary>Teinte de la brume (grise sous la pluie, blanche le matin).</summary>
        public StyleTint FogTint { get; }

        /// <summary>Début et fin de la brume, en part de ceux du catalogue (la brume du matin les rapproche beaucoup).</summary>
        public double FogStart { get; }

        public double FogEnd { get; }

        /// <summary>Exposition et saturation ajoutées à celles de l'heure.</summary>
        public double Exposure { get; }

        public double Saturation { get; }

        /// <summary>Pluie (0 à 1) : nombre de gouttes, éclaboussures, nappe de pluie.</summary>
        public double Rain { get; }

        /// <summary>Orage (0 à 1).</summary>
        public double Storm { get; }

        /// <summary>Brume du matin (0 à 1).</summary>
        public double Mist { get; }

        /// <summary>Sol mouillé (0 à 1) : flaques.</summary>
        public double Wetness { get; }

        /// <summary>Lanternes allumées au moins à ce point (0 à 1) : sous un orage, le village allume plus tôt.</summary>
        public double Lamps { get; }

        /// <summary>Temps clair : aucun changement.</summary>
        public static WeatherLook Clear { get; } = new WeatherLook(WeatherKind.Clear, 1, 1, StyleTint.White, 1, StyleTint.White, 1, 1, 0, 0, 0, 0, 0, 0, 0);
    }

    /// <summary>Sous-lot V2.2 : une flaque d'eau posée par l'affichage au bord d'un chemin (toujours à la même place).</summary>
    public readonly struct Puddle
    {
        public Puddle(string id, double x, double z, double radius, double stretch, double yaw, double y = WeatherCycle.PuddleLift)
        {
            Y = y;
            Id = id;
            X = x;
            Z = z;
            Radius = radius;
            Stretch = stretch;
            Yaw = yaw;
        }

        public string Id { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>
        /// Revue Codex de la PR #101 : hauteur du centre de la flaque (m) : celle du sol à sa place (les pavés d'une rue pavée sont plus hauts
        /// que le terrain, <see cref="TownShapes.PavementHeight"/>), plus <see cref="WeatherCycle.PuddleLift"/>.
        /// </summary>
        public double Y { get; }

        /// <summary>Rayon (m) quand le sol est trempé.</summary>
        public double Radius { get; }

        /// <summary>Allongement (1 : ronde).</summary>
        public double Stretch { get; }

        public double Yaw { get; }
    }

    /// <summary>
    /// Sous-lot V2.2 (météo) : le temps à l'affichage (<see cref="WeatherLook"/>), les flaques, les villageois du décor qui s'abritent, et les
    /// sons de synthèse (pluie, tonnerre) quand aucun fichier d'ambiance n'est déposé. Aucune horloge réelle, aucun hasard : tout est tiré de
    /// l'état du temps (<see cref="WorldWeather"/>) et de l'empreinte des identifiants.
    /// </summary>
    public static class WeatherCycle
    {
        private static readonly StyleTint RainAmbient = new StyleTint(0.86, 0.9, 1.0);
        private static readonly StyleTint RainFog = new StyleTint(0.74, 0.78, 0.84);
        private static readonly StyleTint MistFog = new StyleTint(1.08, 1.08, 1.1);

        /// <summary>
        /// Ambiance la plus basse que le temps laisse à la nuit, en part de son ambiance (la nuit reste lisible sous l'orage : on voit les
        /// chemins et les loups).
        /// </summary>
        public const double NightFloor = 0.8;

        /// <summary>Ce que le temps <paramref name="state"/> change à l'affichage, à l'heure <paramref name="day"/>.</summary>
        public static WeatherLook Look(WeatherState state, DayLight day)
        {
            double overcast = Clamp((state.Clouds - 150) / 850.0);
            double rain = Clamp(state.Rain / (double)WorldWeather.Scale);
            double storm = Clamp(state.Storm / (double)WorldWeather.Scale);
            double mist = Clamp(state.Mist / (double)WorldWeather.Scale);
            double wet = Clamp(state.Wetness / (double)WorldWeather.Scale);
            double night = Clamp(day.Night);
            // Les nuages voilent le soleil (et la lune) ; l'ambiance baisse moins, et moins encore la nuit (déjà sombre) : la nuit reste lisible.
            // Essai du 23 décembre 2026 (« le sol trop sombre en pleine journée », orage à 10 h) : le jour, sous la pluie, la lumière vient de tout le
            // ciel : l'ambiance et l'exposition baissent moins ; l'orage reste le plus sombre des temps. La nuit ne change pas.
            double day0 = 1 - night;
            double sun = 1 - 0.72 * overcast - storm * (0.18 - 0.12 * day0);
            double ambient = 1 - (0.26 * overcast + 0.12 * storm - (0.085 * rain + 0.06 * storm) * day0) * (1 - 0.5 * night);
            ambient = Math.Max(ambient, 1 - (1 - NightFloor) * night - (1 - night) * 0.45);
            double sky = 1 - 0.5 * overcast - 0.2 * storm;
            StyleTint ambientTint = StyleTint.Lerp(StyleTint.White, RainAmbient, overcast * (1 - 0.5 * night));
            // Brume : grise sous la pluie, blanche le matin ; elle se rapproche (beaucoup le matin, un peu sous la pluie).
            StyleTint fog = StyleTint.Lerp(StyleTint.Lerp(StyleTint.White, RainFog, overcast * 0.7), MistFog, mist * (1 - night));
            double fogEnd = Math.Min(1 - 0.82 * mist, 1 - 0.45 * rain - 0.2 * storm);
            double fogStart = Math.Min(1 - mist, 1 - 0.6 * rain - 0.15 * storm);
            double exposure = -0.22 * overcast - 0.1 * storm + (0.05 * mist + 0.16 * rain + 0.12 * storm) * day0;
            double saturation = -16 * overcast - 8 * rain + -6 * mist;
            double lamps = Clamp(storm * 0.9 + Math.Max(0, overcast - 0.6) * 0.5);
            return new WeatherLook(state.Kind, sun, ambient, ambientTint, sky, fog, fogStart, fogEnd, exposure, saturation, rain, storm, mist, wet, lamps);
        }

        /// <summary>
        /// Un temps type, en plein (pour le menu d'essai qui force un temps à l'affichage) : sans éclair (l'affichage les tire lui-même pendant
        /// un orage forcé).
        /// </summary>
        public static WeatherState Typical(WeatherKind kind) => kind switch
        {
            WeatherKind.Cloudy => new WeatherState(kind, 700, 0, 0, 0, 0, false, 0),
            WeatherKind.Mist => new WeatherState(kind, 450, 0, 0, 900, 0, false, 0),
            WeatherKind.Drizzle => new WeatherState(kind, 800, 300, 0, 0, 900, false, 0),
            WeatherKind.Shower => new WeatherState(kind, 900, 750, 0, 0, 1000, false, 0),
            WeatherKind.Storm => new WeatherState(kind, 1000, 1000, 1000, 0, 1000, false, 0),
            _ => new WeatherState(WeatherKind.Clear, 150, 0, 0, 0, 0, false, 0),
        };

        /// <summary>
        /// Essai du 22 décembre 2026 (« le ciel d'orage est celui d'un jour nuageux ») : les nuages d'orage montrés par-dessus le panorama :
        /// <c>Cover</c>, part du ciel qu'ils prennent (rien sous un ciel couvert sans pluie ; tout le ciel dès l'averse), et <c>Dark</c>, leur
        /// noirceur (celle de l'orage seul ; une averse reste grise).
        /// </summary>
        public static (double Cover, double Dark) StormSky(WeatherLook look)
        {
            double fall = Clamp(look.Rain), storm = Clamp(look.Storm);
            return (Smooth(Math.Max((fall - 0.1) / 0.55, storm / 0.6)), Clamp(0.12 * fall + storm));
        }

        /// <summary>Durée (s) d'un éclair montré dans le ciel.</summary>
        public const double FlashSeconds = 0.9;

        /// <summary>
        /// Éclat du ciel (0 à 1) <paramref name="seconds"/> s après un éclair : il monte vite, retombe un peu, reprend moins fort et s'éteint en
        /// douceur. Deux battements par éclair, jamais plus (personnes sensibles à la lumière : pas plus de trois par seconde), sans passage brusque
        /// au noir ; le jeu n'a pas de réglage pour l'adoucir encore.
        /// </summary>
        public static double SkyFlash(double seconds)
        {
            if (!(seconds >= 0) || seconds >= FlashSeconds) return 0;
            if (seconds < 0.06) return Smooth(seconds / 0.06);
            if (seconds < 0.17) return 1 - 0.55 * Smooth((seconds - 0.06) / 0.11);
            if (seconds < 0.25) return 0.45 + 0.25 * Smooth((seconds - 0.17) / 0.08);
            return 0.7 * (1 - Smooth((seconds - 0.25) / (FlashSeconds - 0.25)));
        }

        /// <summary>Vent d'orage : les flocons tombent <c>Speed</c> fois plus vite, penchés de <c>Tilt</c> degrés, pour un orage <paramref name="storm"/> (0 à 1).</summary>
        public static (double Speed, double Tilt) Gale(double storm)
        {
            double s = Clamp(storm);
            return (1 + 1.6 * s, 38 * s);
        }

        /// <summary>
        /// Un villageois du décor s'abrite sous la pluie : la plupart rentrent (comme la nuit) ; un sur trois reste dehors (toujours le même,
        /// sous un auvent ou parce qu'il s'en moque). Les marcheurs rentrent tous.
        /// </summary>
        public static bool StaysOutInRain(StyleVillager villager) =>
            villager.Activity != VillagerActivity.Walk && StyleRules.Variant((villager.Id ?? string.Empty) + "/pluie", 3) == 0;

        /// <summary>Pluie assez forte pour que les villageois du décor rentrent (une pluie fine ne chasse personne).</summary>
        public const double ShelterRain = 0.5;

        /// <summary>Écart entre deux flaques possibles le long d'un chemin (m).</summary>
        public const double PuddleSpacing = 7;

        /// <summary>
        /// Flaques le long des chemins : une place tous les <see cref="PuddleSpacing"/> m, une sur deux gardée (empreinte de l'identifiant),
        /// sur la chaussée ou juste au bord, là où <paramref name="free"/> le permet ; au plus <paramref name="max"/> en tout.
        /// </summary>
        public static IReadOnlyList<Puddle> Puddles(IReadOnlyList<StyleRoad> roads, Func<double, double, bool> free, int max)
        {
            if (roads is null) throw new ArgumentNullException(nameof(roads));
            if (free is null) throw new ArgumentNullException(nameof(free));
            var puddles = new List<Puddle>();
            foreach (StyleRoad road in roads)
            {
                IReadOnlyList<(double X, double Z)> points = road.Points;
                int n = 0;
                for (int i = 0; i + 1 < points.Count && puddles.Count < max; i++)
                {
                    (double ax, double az) = points[i];
                    (double bx, double bz) = points[i + 1];
                    double length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                    if (length < 1e-6) continue;
                    double ux = (bx - ax) / length, uz = (bz - az) / length;
                    for (double d = PuddleSpacing / 2; d < length && puddles.Count < max; d += PuddleSpacing, n++)
                    {
                        string id = $"{road.Id}/flaque{n}";
                        if (StyleRules.Variant(id, 2) != 0) continue;
                        double side = (StyleRules.Variant(id + "/cote", 100) / 99.0 - 0.5) * road.Width * 0.8;
                        double x = ax + ux * d - uz * side, z = az + uz * d + ux * side;
                        if (!free(x, z)) continue;
                        double radius = 0.45 + StyleRules.Variant(id + "/taille", 100) / 99.0 * 0.6;
                        double stretch = 1 + StyleRules.Variant(id + "/long", 100) / 99.0 * 0.8;
                        puddles.Add(new Puddle(id, x, z, radius, stretch, StyleRules.Variant(id + "/angle", 360), GroundHeight(roads, x, z) + PuddleLift));
                    }
                }
            }
            return puddles;
        }

        /// <summary>Gouttes de pluie : vitesse de chute (m/s, de la plus lente à la plus rapide) et inclinaison (degrés, le vent).</summary>
        public const double DropMinSpeed = 15, DropMaxSpeed = 19, DropTilt = 6;

        /// <summary>Gouttes au plus en même temps (ordinateur, téléphone) et gouttes émises par seconde sous une pluie pleine, pour une colonne de référence.</summary>
        public const int MaxDrops = 3000, PhoneMaxDrops = 1000;

        public const double DropRate = 2300, PhoneDropRate = 750;

        /// <summary>Colonne de pluie la plus basse (m) et marge au-dessus de la caméra (m) ; colonne de référence du débit (m).</summary>
        public const double MinColumn = 10, ColumnAboveCamera = 4, ReferenceColumn = 18;

        /// <summary>
        /// Essai du 22 décembre 2026 : hauteur (m) de la caméra au-dessus du sol affiché sous elle : c'est elle qui règle la colonne de pluie et de neige
        /// (<see cref="RainColumn"/>, <see cref="SnowfallLooks.Column"/>), la même au village et sur une crête.
        /// </summary>
        public static double AboveGround(double camera, double ground)
        {
            double above = camera - ground;
            return double.IsNaN(above) || double.IsInfinity(above) ? 0 : Math.Max(0, above);
        }

        /// <summary>
        /// Revue Codex de la PR #101 : colonne de pluie pour une caméra à <paramref name="cameraHeight"/> m au-dessus du sol : les gouttes
        /// naissent au-dessus de la caméra (<see cref="ColumnAboveCamera"/>, au moins <see cref="MinColumn"/> m du sol) et vivent assez
        /// longtemps pour que la plus lente touche le sol ; le débit baisse d'autant quand la colonne grandit (au-delà de
        /// <see cref="ReferenceColumn"/> m), pour que le nombre de gouttes vivantes ne dépasse jamais le plafond.
        /// </summary>
        public static (double Height, double Lifetime, double RateFactor) RainColumn(double cameraHeight)
        {
            double h = double.IsNaN(cameraHeight) || double.IsInfinity(cameraHeight) ? 0 : Math.Max(0, cameraHeight);
            double height = Math.Max(MinColumn, h + ColumnAboveCamera);
            double fall = DropMinSpeed * Math.Cos(DropTilt * Math.PI / 180);
            double life = height / fall * 1.05;
            double reference = ReferenceColumn / fall * 1.05;
            return (height, life, Math.Min(1, reference / life));
        }

        /// <summary>Hauteur d'une flaque au-dessus du sol (m) : son centre ; le disque fait 8 mm d'épaisseur, son dessus est donc à 16 mm.</summary>
        public const double PuddleLift = 0.012;

        /// <summary>
        /// Revue Codex de la PR #101 : hauteur du sol montré en (<paramref name="x"/>, <paramref name="z"/>) : <see cref="TownShapes.PavementHeight"/>
        /// sur une rue pavée (à moins d'une demi-largeur de son tracé, comme les pavés de <see cref="TownShapes.Pavement"/>), 0 ailleurs.
        /// </summary>
        public static double GroundHeight(IReadOnlyList<StyleRoad> roads, double x, double z)
        {
            if (roads is null) throw new ArgumentNullException(nameof(roads));
            foreach (StyleRoad road in roads)
            {
                if (!road.Paved) continue;
                double half = road.Width / 2, limit = half * half;
                IReadOnlyList<(double X, double Z)> p = road.Points;
                for (int i = 0; i < p.Count; i++)
                {
                    (double ax, double az) = p[i];
                    (double bx, double bz) = i + 1 < p.Count ? p[i + 1] : p[i];
                    double dx = bx - ax, dz = bz - az, length = dx * dx + dz * dz;
                    double t = length < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / length));
                    double ex = ax + dx * t - x, ez = az + dz * t - z;
                    if (ex * ex + ez * ez <= limit) return TownShapes.PavementHeight;
                }
            }
            return 0;
        }

        /// <summary>Taille d'une flaque (part de son rayon) selon le sol mouillé : rien sous 0,15, pleine à 0,85.</summary>
        public static double PuddleSize(double wetness) => Smooth((wetness - 0.15) / 0.7);

        /// <summary>
        /// Coup de tonnerre de synthèse (quand aucun fichier « orage », « thunder » ou « tonnerre » n'est déposé) : un craquement bref puis un
        /// grondement grave qui roule et s'éteint, de <paramref name="seconds"/> secondes, à <paramref name="rate"/> échantillons par seconde ;
        /// valeurs dans [-1, 1]. Toujours le même son pour la même graine (<paramref name="seed"/>) : bruit d'un générateur à congruence.
        /// </summary>
        public static float[] Thunder(int rate, double seconds, uint seed)
        {
            if (rate < 8000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            if (!(seconds >= 0.5 && seconds <= 10)) throw new ArgumentOutOfRangeException(nameof(seconds));
            int count = (int)(rate * seconds);
            var samples = new float[count];
            uint state = seed | 1;
            double low = 0, lower = 0, crack = 0;
            double peak = 1e-9;
            var raw = new double[count];
            for (int i = 0; i < count; i++)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                double noise = (state >> 8) / 8388608.0 - 1;
                double t = i / (double)rate;
                // Deux filtres passe-bas en chaîne : le grondement ; un bruit plus clair au début : le craquement.
                low += (noise - low) * 0.035;
                lower += (low - lower) * 0.02;
                crack += (noise - crack) * 0.45;
                double rumble = lower * 9 * Math.Exp(-t / (seconds * 0.38)) * (0.65 + 0.35 * Math.Sin(t * 5.3) * Math.Sin(t * 2.1));
                double snap = crack * Math.Exp(-t / 0.09) * 0.8;
                double attack = Math.Min(1, t / 0.012);
                double tail = Math.Min(1, (seconds - t) / 0.3);
                raw[i] = (rumble + snap) * attack * tail;
                peak = Math.Max(peak, Math.Abs(raw[i]));
            }
            for (int i = 0; i < count; i++) samples[i] = (float)(raw[i] / peak * 0.9);
            return samples;
        }

        /// <summary>
        /// Nappe de pluie de synthèse, qui tourne en boucle sans à-coup (quand aucun fichier « pluie », « rain » ou « averse » n'est déposé) :
        /// un bruit doux (filtré) et de petites gouttes ; <paramref name="seconds"/> secondes à <paramref name="rate"/> échantillons par seconde.
        /// Le début et la fin se fondent l'un dans l'autre.
        /// </summary>
        public static float[] Rain(int rate, double seconds, uint seed)
        {
            if (rate < 8000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            if (!(seconds >= 1 && seconds <= 20)) throw new ArgumentOutOfRangeException(nameof(seconds));
            int count = (int)(rate * seconds);
            int fade = rate / 2;
            var raw = new double[count + fade];
            uint state = seed | 1;
            double soft = 0, drop = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                double noise = (state >> 8) / 8388608.0 - 1;
                soft += (noise - soft) * 0.25;
                // Une goutte de temps en temps : un petit clic qui s'éteint vite.
                if ((state & 0x3FF) < 3) drop = 0.9 * (((state >> 12) & 0xFF) / 255.0 - 0.5);
                drop *= 0.93;
                raw[i] = soft * 0.5 + (noise - soft) * 0.12 + drop;
            }
            var samples = new float[count];
            double peak = 1e-9;
            for (int i = 0; i < count; i++)
            {
                // La fin (au-delà de la boucle) revient en fondu sur le début : la boucle ne claque pas.
                double v = raw[i];
                if (i < fade) v = raw[i] * (i / (double)fade) + raw[count + i] * (1 - i / (double)fade);
                raw[i] = v;
                peak = Math.Max(peak, Math.Abs(v));
            }
            for (int i = 0; i < count; i++) samples[i] = (float)(raw[i] / peak * 0.8);
            return samples;
        }

        private static double Clamp(double v) => double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, v));

        private static double Smooth(double t)
        {
            t = Clamp(t);
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>
    /// Sous-lot V2.2 : outil d'essai (menu de l'éditeur « Éclats du Seuil/Essai de la météo… ») : avance la sauvegarde jusqu'au prochain moment
    /// où il fait le temps voulu, pour que Damien le voie sans l'attendre. Seul le temps du monde avance (comme une longue attente) ; jamais en
    /// arrière. En mode Jeu, le menu force plutôt le temps à l'affichage (<see cref="WeatherLook"/>), sans rien changer à la partie.
    /// </summary>
    public static class WeatherTrial
    {
        /// <summary>Jours du monde fouillés au plus (au-delà, le temps voulu est jugé introuvable).</summary>
        public const int MaxDays = 400;

        /// <summary>
        /// Premier tick, à partir de <paramref name="fromTick"/> (compris), où il fait <paramref name="kind"/> dans la zone
        /// <paramref name="zone"/>, en plein (au milieu de l'épisode quand c'est possible : cinq minutes du monde après son début) ; null si
        /// aucun dans les <see cref="MaxDays"/> jours qui viennent.
        /// </summary>
        public static long? NextTickWith(WorldClock clock, string zone, long fromTick, WeatherKind kind)
        {
            if (clock is null) throw new ArgumentNullException(nameof(clock));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (fromTick < 0) throw new ArgumentOutOfRangeException(nameof(fromTick));
            WorldTime start = clock.At(fromTick);
            long first = start.Day * WorldClock.MinutesPerDay + start.Minute;
            int run = 0;
            for (long m = first; m < first + (long)MaxDays * WorldClock.MinutesPerDay; m++)
            {
                long day = m / WorldClock.MinutesPerDay;
                int minute = (int)(m % WorldClock.MinutesPerDay);
                // Les journées sans le temps voulu sont sautées d'un coup (la brume ne vient que le matin d'un jour qui en a).
                if (minute == 0 && run == 0 && !Possible(WorldWeather.Day(zone, day), kind))
                {
                    m += WorldClock.MinutesPerDay - 1;
                    continue;
                }
                if (WorldWeather.At(zone, day, minute).Kind != kind)
                {
                    run = 0;
                    continue;
                }
                run++;
                if (run >= 5 || m == first) return TickOf(clock, fromTick, day, minute);
            }
            return null;
        }

        private static bool Possible(WeatherDay day, WeatherKind kind)
        {
            if (kind == WeatherKind.Mist) return day.Mist > 0;
            if (kind != WeatherKind.Shower && kind != WeatherKind.Storm) return true;   // clair, nuages, pluie fine : aussi pendant les changements
            for (int i = 0; i < WorldWeather.SlotsPerDay; i++)
            {
                WeatherKind slot = day.Slot(i);
                // Une averse passe aussi au début et à la fin d'un orage.
                if (slot == kind || kind == WeatherKind.Shower && slot == WeatherKind.Storm) return true;
            }
            return false;
        }

        /// <summary>Premier tick du jour <paramref name="day"/> à la minute <paramref name="minute"/>, après <paramref name="fromTick"/>.</summary>
        private static long TickOf(WorldClock clock, long fromTick, long day, int minute)
        {
            long tick = fromTick;
            long target = day * WorldClock.MinutesPerDay + minute;
            WorldTime now = clock.At(tick);
            long ahead = target - (now.Day * WorldClock.MinutesPerDay + now.Minute);
            tick = checked(tick + Math.Max(0, ahead - 1) * clock.TicksPerDay / WorldClock.MinutesPerDay);
            while (true)
            {
                WorldTime t = clock.At(tick);
                long at = t.Day * WorldClock.MinutesPerDay + t.Minute;
                if (at >= target) return tick;
                tick = checked(tick + 1);
            }
        }

        /// <summary>Le temps d'identifiant <paramref name="id"/> (« clear », « cloudy », « mist », « drizzle », « shower », « storm »), ou null.</summary>
        public static WeatherKind? KindOf(string id)
        {
            foreach (WeatherKind kind in (WeatherKind[])Enum.GetValues(typeof(WeatherKind)))
                if (WorldWeather.Id(kind) == id) return kind;
            return null;
        }

        /// <summary>Comme <see cref="MoveSave(string, WeatherKind, string, long)"/>, le temps donné par son identifiant (menu de l'éditeur).</summary>
        public static string MoveSave(string path, string weather, string? stamp = null) =>
            KindOf(weather) is WeatherKind kind ? MoveSave(path, kind, stamp: stamp) : $"Temps inconnu « {weather} ».";

        /// <summary>
        /// Avance la sauvegarde <paramref name="path"/> jusqu'au prochain moment où il fait <paramref name="kind"/> ; rend le message à
        /// montrer. Rien n'est écrit si la sauvegarde manque, ne se lit pas, ou si ce temps ne vient pas.
        /// </summary>
        /// <param name="zone">Zone dont on suit le temps (celle de l'histoire : les Vallons, même si la partie est dans un intérieur).</param>
        /// <param name="stamp">Marque de la copie gardée avant l'essai (<see cref="DayTrial.KeepCopy"/>).</param>
        public static string MoveSave(string path, WeatherKind kind, string zone = "zone.vallons", long tickMilliseconds = 50, string? stamp = null)
        {
            if (!System.IO.File.Exists(path)) return "Aucune sauvegarde : lance d'abord l'aventure une fois.";
            var read = SaveStore.Read(path);
            if (!(read.Save is EdS.Data.Saves.WorldSave save)) return "Sauvegarde illisible : " + (read.Problem ?? "?");
            var clock = new WorldClock(tickMilliseconds);
            if (!(NextTickWith(clock, zone, save.WorldTick, kind) is long tick))
                return $"Pas de « {WorldWeather.Id(kind)} » dans les {MaxDays} jours qui viennent : rien n'a changé.";
            string copy = DayTrial.KeepCopy(path, stamp);
            SaveStore.Write(path, DayTrial.Advanced(save, tick));
            return $"Partie avancée au {clock.At(tick)} (tick {tick}) : {WorldWeather.Id(kind)}. Copie d'avant l'essai : {System.IO.Path.GetFileName(copy)}.";
        }
    }
}
