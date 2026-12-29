using System;
using System.Globalization;
using EdS.Data.Moon;
using EdS.Domain.Time;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.7 : la lune fendue telle que l'affichage la montre : phase, veille ou Nuit Rouge, teinte de la lune et force du rouge sur la
    /// nuit (de 0 à 1). Affichage seulement : le cœur juge la lune (<see cref="WorldSession.MoonSky"/>).
    /// </summary>
    public readonly struct MoonLook : IEquatable<MoonLook>
    {
        /// <summary>Une date est fournie (sans elle, la lune reste celle de toujours, blanche et pleine).</summary>
        public bool Known { get; }

        public MoonPhase Phase { get; }

        public MoonSky Sky { get; }

        /// <summary>Teinte de la lune (blanc bleuté, rose la veille, rouge sang la Nuit Rouge).</summary>
        public StyleTint Tint { get; }

        /// <summary>Force du rouge sur la lumière et la brume de la nuit (0 : aucune ; 1 : Nuit Rouge).</summary>
        public double Red { get; }

        /// <summary>Éclat de la lune (0 à 1) : la phase (nouvelle lune très pâle), toujours pleine la Nuit Rouge.</summary>
        public double Glow { get; }

        public MoonLook(bool known, MoonPhase phase, MoonSky sky, StyleTint tint, double red, double glow)
        {
            Known = known;
            Phase = phase;
            Sky = sky;
            Tint = tint;
            Red = red;
            Glow = glow;
        }

        public bool Equals(MoonLook other) => Known == other.Known && Phase == other.Phase && Sky == other.Sky && Red.Equals(other.Red) && Glow.Equals(other.Glow);
        public override bool Equals(object? obj) => obj is MoonLook m && Equals(m);
        public override int GetHashCode() => ((int)Phase * 3 + (int)Sky) * 2 + (Known ? 1 : 0);
    }

    /// <summary>
    /// V3.24.7 : réglages d'affichage de la lune fendue (propositions de Claude, à juger dans l'essai de Damien) : teintes de la lune, force
    /// du rouge de la nuit, éclat par phase.
    /// </summary>
    public static class MoonLooks
    {
        public static readonly StyleTint Ordinary = new StyleTint(0.86, 0.9, 1.0), Omen = new StyleTint(1.0, 0.62, 0.58), Red = new StyleTint(0.95, 0.16, 0.12);

        /// <summary>
        /// Teintes d'une nuit de lune fendue, multipliées à celles de l'heure selon <see cref="MoonLook.Red"/>. Correctifs du 21 décembre 2026
        /// (« le ciel reste bleu nuit pendant que le sol est rouge ») : l'ambiance du sol rougit moins qu'avant (1 ; 0,42 ; 0,38) et garde de
        /// l'ombre bleutée ; c'est la lumière de la lune qui est rouge ; le ciel, l'horizon et la brume rougissent avec elle. Aucune n'assombrit :
        /// la clarté du ciel dégagé est de 1,29 fois celle d'une nuit ordinaire (planche <c>docs/cartes/lune_fendue.jpg</c>).
        /// </summary>
        public static readonly StyleTint NightTint = new StyleTint(1.0, 0.66, 0.62), MoonlightTint = new StyleTint(1.45, 0.42, 0.3),
            SkyTint = new StyleTint(2.5, 0.8, 0.62), HorizonTint = new StyleTint(1.6, 0.55, 0.4), FogTint = new StyleTint(1.3, 0.48, 0.36);

        /// <summary>
        /// Essai du 22 décembre 2026 (« la neige au sol vire au rose bonbon ») : la neige de la Nuit Rouge : sa clarté, à la place de sa couleur, prise
        /// dans cette teinte sombre et terne, et la part de cette teinte. Lue par
        /// tout ce qui blanchit l'hiver (<c>NeigeRouge.hlsl</c>, <c>_EdsRedSnow</c>).
        /// Essai du 23 décembre 2026 (« rouge tomate, très saturée ») : la lune de cette nuit est déjà rouge, et les réglages de l'image creusent
        /// l'écart des couleurs : une teinte à 3,4 fois plus de rouge que de vert sortait à 17 fois sur l'écran (pixels de la capture). La teinte
        /// est donc bien plus terne et un peu plus sombre, et rien de la lumière rouge ne reste dessous (part de 1).
        /// Essai du 28 décembre 2026 (« brun sable, comme un désert ») : trop terne. Les deux captures donnent la même loi (l'écran élève la teinte à la
        /// puissance 2,1 environ) : cette teinte, entre les deux, devrait sortir vers (94, 34, 39), un rouge sombre qui tire vers le froid.
        /// </summary>
        public static readonly StyleTint SnowTint = new StyleTint(1.74, 0.68, 0.76);

        public const double SnowShare = 1;

        /// <summary>
        /// V3.26.2 (espace Linéaire) : la clarté gardée par cette neige. La nuit est plus lumineuse qu'avant : sans elle, la neige sortait vers (165, 60, 65),
        /// de nouveau rose vif ; avec elle, (99, 36, 40), le rouge sombre voulu (mesuré dans Unity le 29 décembre 2026).
        /// </summary>
        public const double SnowLevel = 0.42;

        /// <summary>
        /// Part de la teinte rouge dans la neige pour un rouge <paramref name="red"/> de la nuit (0 à 1) : rien jusqu'à celui de la veille
        /// (<see cref="OmenRed"/> : la lune se teinte à peine, la neige reste bleu nuit), tout la Nuit Rouge.
        /// </summary>
        public static double SnowShareOf(double red) => SnowShare * Math.Max(0, Math.Min(1, (red - OmenRed) / (RedNightRed - OmenRed)));

        /// <summary>
        /// La couleur (linéaire, déjà éclairée) d'un point enneigé la Nuit Rouge : même calcul que <c>NeigeRouge.hlsl</c>. <paramref name="snow"/> : part
        /// de neige du point ; <paramref name="red"/> : force du rouge de la nuit (0 à 1).
        /// </summary>
        public static StyleTint RedSnow(StyleTint lit, double snow, double red)
        {
            double light = 0.2126 * lit.R + 0.7152 * lit.G + 0.0722 * lit.B, share = SnowShareOf(red) * Math.Max(0, Math.Min(1, snow));
            return StyleTint.Lerp(lit, new StyleTint(light * SnowTint.R, light * SnowTint.G, light * SnowTint.B), share);
        }

        /// <summary>Force du rouge la veille (la lune se teinte à peine) et la Nuit Rouge.</summary>
        public const double OmenRed = 0.15, RedNightRed = 1.0;

        /// <summary>Éclat de la lune par phase (nouvelle lune pâle, pleine lune entière).</summary>
        public static double GlowOf(MoonPhase phase)
        {
            int k = (int)phase;
            int fromFull = Math.Abs(k - (int)MoonPhase.Full);   // 0 (pleine) à 4 (nouvelle)
            return 1.0 - 0.2 * fromFull;
        }

        public static MoonLook Of(MoonPhase? phase, MoonSky sky)
        {
            if (!(phase is MoonPhase p)) return new MoonLook(false, MoonPhase.Full, MoonSky.Ordinary, Ordinary, 0, 1);
            return sky switch
            {
                MoonSky.Red => new MoonLook(true, MoonPhase.Full, sky, Red, RedNightRed, 1),
                MoonSky.Omen => new MoonLook(true, p, sky, Omen, OmenRed, GlowOf(p)),
                _ => new MoonLook(true, p, sky, Ordinary, 0, GlowOf(p)),
            };
        }
    }

    /// <summary>V3.24.7 : signe de la lune à dire (<see cref="MoonSignWatch"/>).</summary>
    public enum MoonSign
    {
        None = 0,

        /// <summary>La veille : la lune se teinte.</summary>
        Omen = 1,

        /// <summary>La Nuit Rouge commence (la première nuit du monde de lune fendue).</summary>
        Red = 2,

        /// <summary>La Nuit Rouge réelle est finie.</summary>
        End = 3,
    }

    /// <summary>
    /// V3.24.7 (relecture indépendante de la PR #416) : quand dire les signes de la lune. Une Nuit Rouge de 3 h 07 en vrai touche une ou deux
    /// nuits du monde (une journée du monde dure 3 h), séparées par un jour du monde : le signe rouge est dit <b>une fois par Nuit Rouge</b>
    /// (son cycle retenu), le signe de fin <b>seulement quand la Nuit Rouge réelle est finie</b> (et la nuit de lune fendue passée), la veille
    /// une fois par Nuit Rouge annoncée. Au premier regard : la veille ou la Nuit Rouge, jamais la fin. Pur : l'instant et la Nuit Rouge de la
    /// nuit en cours viennent du cœur (<see cref="WorldSession.RedNightTonight"/>).
    /// </summary>
    public sealed class MoonSignWatch
    {
        private long? _omenSaid, _redSaid;
        private RedNight? _ending;

        /// <param name="tonight">La Nuit Rouge de la nuit du monde en cours, si elle est de lune fendue ; sinon null.</param>
        /// <param name="now">Instant UTC projeté maintenant.</param>
        /// <param name="next">La Nuit Rouge en cours, sinon la prochaine (calendrier), ou null.</param>
        public MoonSign See(RedNight? tonight, long now, RedNight? next)
        {
            if (tonight is RedNight red)
            {
                if (_redSaid == red.Cycle) return MoonSign.None;
                _redSaid = red.Cycle;
                _ending = red;
                return MoonSign.Red;
            }
            if (_ending is RedNight ending)
            {
                // Entre deux nuits de lune fendue de la même Nuit Rouge (le jour du monde) : rien. Une date d'essai revenue avant elle : rien.
                if (now < ending.StartUtc) _ending = null;
                if (now < ending.EndUtc) return MoonSign.None;
                _ending = null;
                return MoonSign.End;
            }
            if (next is RedNight coming && LunarCalendar.IsOmen(now) && _omenSaid != coming.Cycle && _redSaid != coming.Cycle)
            {
                _omenSaid = coming.Cycle;
                return MoonSign.Omen;
            }
            return MoonSign.None;
        }
    }

    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue ») : la lune de l'aventure pour l'affichage (ciel, ligne de l'écran, calendrier) et ses signes (la
    /// veille, la Nuit Rouge qui commence et qui finit), dits une fois à chaque changement.
    /// </summary>
    public sealed partial class AdventureSession
    {
        private MoonBook? _moonBook;

        /// <summary>Les signes de la lune déjà dits (relecture indépendante de la PR #416 : une fois par Nuit Rouge).</summary>
        private readonly MoonSignWatch _moonSigns = new MoonSignWatch();

        public MoonBook? MoonBook => _moonBook;

        /// <summary>Met le catalogue de la lune en jeu (aussi dans la session en cours) ; null : aucun.</summary>
        public void UseMoonBook(MoonBook? book)
        {
            _moonBook = book;
            World?.UseMoon(book);
        }

        /// <summary>
        /// Correctifs du 21 décembre 2026 : nuit de lune fendue là où joue le personnage (<see cref="WorldSession.RedNightHere"/>) : les habitants
        /// rentrent, la place se vide, la fête et la foule du marché se taisent.
        /// </summary>
        public bool RedNight => World.RedNightHere;

        /// <summary>La lune telle que le ciel la montre maintenant.</summary>
        public MoonLook MoonShown => MoonLooks.Of(World.MoonPhaseNow, World.MoonSky);

        /// <summary>
        /// La lune a changé : la veille, la Nuit Rouge qui commence (une fois par Nuit Rouge, même si elle touche deux nuits du monde), la Nuit
        /// Rouge réelle finie (<see cref="MoonSignWatch"/>).
        /// </summary>
        private void MoonMessages(WorldSession world)
        {
            if (_moonBook is null || !(world.CivilUtcNow is long now)) return;
            switch (_moonSigns.See(world.RedNightTonight, now, world.NextRedNight))
            {
                case MoonSign.Red: Say(_moonBook.RedSign); break;
                case MoonSign.Omen: Say(_moonBook.OmenSign); break;
                case MoonSign.End: if (_moonBook.EndSign != null) Say(_moonBook.EndSign); break;
            }
        }

        private static readonly string[] DayNames = { "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche" };

        private static readonly string[] MonthNames =
            { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

        private static string Hour(CivilMoment m) => m.Minute % 60 == 0
            ? string.Format(CultureInfo.InvariantCulture, "{0} h", m.Minute / 60)
            : string.Format(CultureInfo.InvariantCulture, "{0} h {1:00}", m.Minute / 60, m.Minute % 60);

        /// <summary>Jours avant la Nuit Rouge où l'écran l'annonce déjà (« Nuit Rouge jeudi 7, 19 h »).</summary>
        public const int MoonLineDays = 7;

        /// <summary>
        /// V3.26.1 : jours du calendrier (heure de Paris) avant la Nuit Rouge où l'annonce empêche la ligne du lieu de s'effacer en promenade : la
        /// veille et le jour même (décision de Damien du 29 décembre 2026, 10 h 20). Plus tôt, l'annonce s'efface et revient avec cette ligne.
        /// </summary>
        public const int MoonAlertDays = 1;

        /// <summary>V3.26.1 : Nuit Rouge en cours, ou annoncée à l'écran pour ce soir ou demain soir (<see cref="MoonAlertDays"/>).</summary>
        public bool MoonAlert => RedNight || MoonLine != null && _moonLineSeen is { } seen && seen.Near;   // lu à chaque image : gardé avec la ligne

        /// <summary>
        /// Ligne de l'écran (à la suite du lieu et de la fête) : « Nuit Rouge » la nuit de lune fendue, « Nuit Rouge ce soir, 19 h » ou « demain
        /// soir », « Nuit Rouge jeudi 7, 19 h » dans la semaine (heure de Paris) ; null sinon, ou sans catalogue ni date.
        /// </summary>
        public string? MoonLine
        {
            get
            {
                if (_moonBook is null || !(World.CivilUtcNow is long now)) return null;
                // Relecture indépendante de la PR #416 : lue à chaque image par l'écran ; refaite seulement quand la demi-minute UTC projetée,
                // le ciel ou le catalogue changent (les bornes de la ligne tombent toutes sur une demi-minute pleine : début de la Nuit Rouge à
                // une heure pleine, fin 3 h 07 min 30 s plus tard, minuit à Paris).
                MoonSky sky = World.MoonSky;
                long step = FloorStep(now);
                if (_moonLineSeen is { } seen && seen.Step == step && seen.Sky == sky && ReferenceEquals(seen.Book, _moonBook)) return seen.Line;
                string? line = MoonLineAt(now, sky);
                bool near = World.NextRedNight is RedNight next   // en cours : déjà commencée
                    && ParisTime.ToLocal(next.StartUtc).Date.DayNumber - ParisTime.ToLocal(now).Date.DayNumber <= MoonAlertDays;
                _moonLineSeen = (step, sky, _moonBook, line, near);
                return line;
            }
        }

        private (long Step, MoonSky Sky, MoonBook Book, string? Line, bool Near)? _moonLineSeen;

        private (MoonPhase Phase, RedNight Next, MoonBook Book, string Text)? _moonCalendarSeen;

        /// <summary>Pas de la ligne de l'écran : 30 s (toutes les bornes du calendrier en sont des multiples).</summary>
        public const long MoonLineStepSeconds = 30;

        private static long FloorStep(long utc) => utc >= 0 ? utc / MoonLineStepSeconds : -((-utc + MoonLineStepSeconds - 1) / MoonLineStepSeconds);

        private string? MoonLineAt(long now, MoonSky sky)
        {
            if (!(World.NextRedNight is RedNight next)) return null;
            if (sky == MoonSky.Red) return Text("text.ui.v3247.lune.hud.rouge");
            if (next.Contains(now)) return Text("text.ui.v3247.lune.hud.rouge_nuit");
            if (next.StartUtc - now > MoonLineDays * 86400L) return null;
            CivilMoment today = ParisTime.ToLocal(now), start = ParisTime.ToLocal(next.StartUtc);
            long days = start.Date.DayNumber - today.Date.DayNumber;
            if (days == 0) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.ce_soir"), Hour(start));
            if (days == 1) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.demain"), Hour(start));
            return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.bientot"),
                DayNames[start.Date.DayOfWeek] + " " + start.Date.Day.ToString(CultureInfo.InvariantCulture), Hour(start));
        }

        /// <summary>
        /// Le calendrier : « Prochaine Nuit Rouge : jeudi 7 janvier 2027, de 19 h à 22 h 07 (heure de Paris). » (la Nuit Rouge en cours, sinon
        /// la prochaine), avec la phase de la lune ; null sans catalogue ni date.
        /// </summary>
        public string? MoonCalendarText
        {
            get
            {
                if (_moonBook is null || !(World.NextRedNight is RedNight next) || !(World.MoonPhaseNow is MoonPhase phase)) return null;
                // Relecture indépendante de la PR #416 : refait seulement quand la phase ou la Nuit Rouge annoncée changent (onglet Chronique).
                if (_moonCalendarSeen is { } seen && seen.Phase == phase && seen.Next.Equals(next) && ReferenceEquals(seen.Book, _moonBook)) return seen.Text;
                CivilMoment start = ParisTime.ToLocal(next.StartUtc), end = ParisTime.ToLocal(next.EndUtc);
                string day = string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", DayNames[start.Date.DayOfWeek], start.Date.Day,
                    MonthNames[start.Date.Month - 1], start.Date.Year);
                string text = string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.calendrier"), Text("text.ui.v3247.lune.phase." + (int)phase),
                    day, Hour(start), Hour(end));
                _moonCalendarSeen = (phase, next, _moonBook, text);
                return text;
            }
        }
    }
}
