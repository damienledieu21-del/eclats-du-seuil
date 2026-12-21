using System;

namespace EdS.Domain.Time
{
    /// <summary>V3.24.7 : phase de la lune fendue (huit phases d'un cycle de 25 h en vrai).</summary>
    public enum MoonPhase
    {
        New = 0,
        WaxingCrescent = 1,
        FirstQuarter = 2,
        WaxingGibbous = 3,
        Full = 4,
        WaningGibbous = 5,
        LastQuarter = 6,
        WaningCrescent = 7,
    }

    /// <summary>
    /// V3.24.7 : une Nuit Rouge, la pleine lune d'un cycle de la lune fendue choisie pour le mois : de <see cref="StartUtc"/> (inclus) à
    /// <see cref="EndUtc"/> (exclu), en secondes UTC depuis le 1er janvier 1970.
    /// </summary>
    public readonly struct RedNight : IEquatable<RedNight>
    {
        /// <summary>Cycle de la lune fendue (0 : celui de l'époque, <see cref="LunarCalendar.EpochUtc"/>).</summary>
        public long Cycle { get; }

        public long StartUtc { get; }

        public long EndUtc { get; }

        public RedNight(long cycle, long startUtc, long endUtc)
        {
            if (endUtc <= startUtc) throw new ArgumentOutOfRangeException(nameof(endUtc), endUtc, "une Nuit Rouge finit après son début.");
            Cycle = cycle;
            StartUtc = startUtc;
            EndUtc = endUtc;
        }

        /// <summary>L'instant <paramref name="utc"/> est dans la Nuit Rouge.</summary>
        public bool Contains(long utc) => utc >= StartUtc && utc < EndUtc;

        public bool Equals(RedNight other) => Cycle == other.Cycle && StartUtc == other.StartUtc && EndUtc == other.EndUtc;
        public override bool Equals(object? obj) => obj is RedNight r && Equals(r);
        /// <summary>
        /// Relecture indépendante de la PR #416 : les trois champs entiers mêlés, chacun replié sur 32 bits (bits hauts et bas), sans
        /// troncature brutale ni graine du processus (le même code à chaque partie).
        /// </summary>
        public override int GetHashCode() => unchecked((Fold(Cycle) * 397 ^ Fold(StartUtc)) * 397 ^ Fold(EndUtc));

        private static int Fold(long value) => unchecked((int)value ^ (int)(value >> 32));
        public override string ToString() => $"cycle {Cycle} [{StartUtc}, {EndUtc})";
    }

    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue », décisions de Damien du 31 octobre 2026 et du 19 décembre 2026) : calendrier pur de la lune fendue,
    /// en entiers, sur l'instant UTC fourni par l'hôte ou le serveur (jamais lu d'une horloge par le cœur). Le cycle dure <b>25 h en vrai</b>
    /// (<see cref="CycleSeconds"/>) : la pleine lune avance d'une heure chaque jour. Il a huit phases égales (<see cref="PhaseSeconds"/>,
    /// 3 h 07 min 30 s) ; la pleine lune du cycle <c>k</c> commence à <see cref="EpochUtc"/> + <c>k</c> × 25 h, donc chaque jour à une heure
    /// pleine (UTC), une heure plus tard que la veille.
    /// <para>
    /// <b>Nuit Rouge</b> (la nuit de lune fendue, une fois par mois réel, décision 1 de Damien du 19 décembre 2026) : la pleine lune du
    /// premier cycle du mois (UTC) dont la pleine lune commence à <see cref="RedNightHourUtc"/> h UTC (19 h à Paris l'hiver, 20 h l'été ;
    /// proposition de Claude, pour qu'elle tombe en soirée) ; elle dure le temps de cette pleine lune. Comme 24 cycles font exactement
    /// 25 jours, chaque mois (28 jours au moins) en a une, entre le 1er et le 25 ; la règle se calcule en UTC (aucun changement d'heure).
    /// Elle s'annonce la veille (<see cref="OmenSeconds"/> avant son début).
    /// </para>
    /// </summary>
    public static class LunarCalendar
    {
        /// <summary>Durée d'un cycle de la lune fendue : 25 h en vrai (décision de Damien du 31 octobre 2026).</summary>
        public const long CycleSeconds = 25L * 3600;

        public const int PhaseCount = 8;

        /// <summary>Durée d'une phase (et donc de la Nuit Rouge) : 3 h 07 min 30 s.</summary>
        public const long PhaseSeconds = CycleSeconds / PhaseCount;

        /// <summary>
        /// Début de la pleine lune du cycle 0 : le 31 octobre 2026 à 0 h UTC (le jour où Damien a choisi le cycle de 25 h). Toutes les
        /// pleines lunes commencent à une heure pleine UTC.
        /// </summary>
        public const long EpochUtc = 1_793_404_800;

        /// <summary>Heure UTC du début de la Nuit Rouge du mois (18 h UTC : 19 h à Paris l'hiver, 20 h l'été).</summary>
        public const int RedNightHourUtc = 18;

        /// <summary>L'annonce de la Nuit Rouge (« la veille ») : 24 h avant son début.</summary>
        public const long OmenSeconds = 24L * 3600;

        private const long DaySeconds = 86_400;

        /// <summary>Cycles par jour d'heures : 24 cycles font 25 jours, une pleine lune par heure pleine du jour.</summary>
        private const int CyclesPerHourRound = 24;

        /// <summary>Premier et dernier instant acceptés (ceux des saisons : de 1970 à la fin de l'an 9999).</summary>
        public static long MinUtc => ParisTime.MinUnixSeconds;

        public static long MaxUtc => ParisTime.MaxUnixSeconds;

        private static void Check(long utc)
        {
            if (utc < MinUtc || utc > MaxUtc) throw new ArgumentOutOfRangeException(nameof(utc), utc, $"instant UTC hors de [{MinUtc}, {MaxUtc}] s.");
        }

        /// <summary>Début de la pleine lune du cycle <paramref name="cycle"/>.</summary>
        public static long FullMoonStart(long cycle) => checked(EpochUtc + cycle * CycleSeconds);

        /// <summary>Cycle en cours à l'instant <paramref name="utc"/> (un cycle va de sa nouvelle lune à la suivante).</summary>
        public static long CycleAt(long utc)
        {
            Check(utc);
            return FloorDiv(checked(utc - EpochUtc + 4 * PhaseSeconds), CycleSeconds);
        }

        /// <summary>Phase de la lune fendue à l'instant <paramref name="utc"/>.</summary>
        public static MoonPhase PhaseAt(long utc)
        {
            long cycle = CycleAt(utc);
            long into = checked(utc - (FullMoonStart(cycle) - 4 * PhaseSeconds));
            return (MoonPhase)(int)(into / PhaseSeconds);
        }

        /// <summary>Première seconde du mois <paramref name="month"/> de <paramref name="year"/> (UTC).</summary>
        private static long MonthStart(int year, int month) => checked(new CivilDate(year, month, 1).DayNumber * DaySeconds);

        /// <summary>
        /// Nuit Rouge du mois <paramref name="month"/> de <paramref name="year"/> (UTC) : la pleine lune du premier cycle du mois qui commence à
        /// <see cref="RedNightHourUtc"/> h UTC. Toujours dans le mois (au plus 25 jours après son début).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Mois hors du calendrier (1970 à 9999).</exception>
        public static RedNight RedNightOf(int year, int month)
        {
            if (year < 1970 || year > CivilDate.MaxYear) throw new ArgumentOutOfRangeException(nameof(year), year, $"année hors de [1970, {CivilDate.MaxYear}].");
            if (month < 1 || month > 12) throw new ArgumentOutOfRangeException(nameof(month), month, "mois hors de [1, 12].");
            long start = MonthStart(year, month);
            // Premier cycle dont la pleine lune commence au début du mois ou après, puis le premier de ceux-là qui commence à 18 h UTC
            // (la pleine lune du cycle k commence à (k mod 24) h UTC : l'époque est à minuit et 25 h = 24 h + 1 h).
            long first = CeilDiv(checked(start - EpochUtc), CycleSeconds);
            long cycle = checked(first + Mod(RedNightHourUtc - Mod(first, CyclesPerHourRound), CyclesPerHourRound));
            long begin = FullMoonStart(cycle);
            return new RedNight(cycle, begin, checked(begin + PhaseSeconds));
        }

        /// <summary>
        /// La Nuit Rouge en cours à l'instant <paramref name="utc"/>, sinon la prochaine ; null au-delà du calendrier (après la dernière de
        /// l'an 9999).
        /// </summary>
        public static RedNight? NextRedNight(long utc)
        {
            Check(utc);
            CivilDate day = CivilDate.FromDayNumber(FloorDiv(utc, DaySeconds));
            RedNight here = RedNightOf(day.Year, day.Month);
            if (utc < here.EndUtc) return here;
            if (day.Year == CivilDate.MaxYear && day.Month == 12) return null;
            return day.Month == 12 ? RedNightOf(day.Year + 1, 1) : RedNightOf(day.Year, day.Month + 1);
        }

        /// <summary>L'instant <paramref name="utc"/> est dans une Nuit Rouge.</summary>
        public static bool IsRedNight(long utc) => NextRedNight(utc) is RedNight r && r.Contains(utc);

        /// <summary>L'instant <paramref name="utc"/> est la veille d'une Nuit Rouge (les 24 h avant son début) : la lune se teinte.</summary>
        public static bool IsOmen(long utc) => NextRedNight(utc) is RedNight r && utc < r.StartUtc && utc >= r.StartUtc - OmenSeconds;

        /// <summary>
        /// L'intervalle [<paramref name="fromUtc"/>, <paramref name="toUtc"/>) touche une Nuit Rouge (une nuit du monde projetée sur le temps
        /// réel : elle est de lune fendue si une part en tombe dans une Nuit Rouge). Vide (<paramref name="toUtc"/> ≤ <paramref name="fromUtc"/>) : faux.
        /// </summary>
        public static bool Touches(long fromUtc, long toUtc) => Touched(fromUtc, toUtc) != null;

        /// <summary>
        /// Relecture indépendante de la PR #416 : la Nuit Rouge que touche l'intervalle [<paramref name="fromUtc"/>, <paramref name="toUtc"/>)
        /// (la première), ou null (<see cref="Touches"/>).
        /// </summary>
        public static RedNight? Touched(long fromUtc, long toUtc)
        {
            Check(fromUtc);
            if (toUtc <= fromUtc) return null;
            return NextRedNight(fromUtc) is RedNight r && r.StartUtc < toUtc ? r : (RedNight?)null;
        }

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 (les Échos de lune fendue, la Nuit Rouge et sa veille) : la Nuit Rouge dont la veille
        /// (<see cref="OmenSeconds"/> avant son début, début exclu) touche l'intervalle [<paramref name="fromUtc"/>, <paramref name="toUtc"/>),
        /// ou null. Un intervalle commencé dans la Nuit Rouge n'est plus sa veille. Vide : null.
        /// </summary>
        public static RedNight? EveTouched(long fromUtc, long toUtc)
        {
            Check(fromUtc);
            if (toUtc <= fromUtc) return null;
            return NextRedNight(fromUtc) is RedNight r && fromUtc < r.StartUtc && r.StartUtc - OmenSeconds < toUtc ? r : (RedNight?)null;
        }

        private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);

        private static long CeilDiv(long a, long b) => -FloorDiv(-a, b);

        private static long Mod(long a, long b) => a - FloorDiv(a, b) * b;
    }
}
