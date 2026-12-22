using System;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>V3.24.7 (« Nuits de lune fendue ») : la lune vue du monde à un moment.</summary>
    public enum MoonSky
    {
        /// <summary>Une nuit comme les autres (ou aucune date fournie par l'hôte).</summary>
        Ordinary = 0,

        /// <summary>
        /// La veille de la Nuit Rouge (les 24 h réelles avant son début), ou le temps de la Nuit Rouge hors d'une nuit du monde (le jour ou le
        /// soir du monde) : la lune se teinte, les chiens hurlent, les villageois s'inquiètent.
        /// </summary>
        Omen = 1,

        /// <summary>Nuit de lune fendue : une nuit du monde qui touche la Nuit Rouge du mois. L'Envers déborde.</summary>
        Red = 2,
    }

    /// <summary>
    /// V3.24.7 (relecture indépendante de la PR #416) : le verdict de lune d'une nuit du monde, gardé jusqu'à son aube : la nuit de
    /// <see cref="From"/> à <see cref="To"/> (minutes absolues du monde, <see cref="MoonRules.NightOf"/>) touche la Nuit Rouge
    /// <see cref="Red"/>, ou aucune (null). Jugé une fois, à la première demande pendant cette nuit, avec la date fournie alors ; une date
    /// fournie plus tard (resynchronisation de l'hôte après une pause, une mise en arrière-plan, une date d'essai) ne le change plus.
    /// </summary>
    public readonly struct MoonNight : IEquatable<MoonNight>
    {
        public long From { get; }
        public long To { get; }
        public RedNight? Red { get; }

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 : la Nuit Rouge dont cette nuit du monde touche la veille (les Échos de lune fendue s'y
        /// montrent aussi), ou null ; toujours null pour une nuit de lune fendue (<see cref="Red"/> l'emporte).
        /// </summary>
        public RedNight? Eve { get; }

        public MoonNight(long from, long to, RedNight? red, RedNight? eve = null)
        {
            if (to <= from) throw new ArgumentOutOfRangeException(nameof(to), to, "une nuit du monde finit après son début.");
            From = from;
            To = to;
            Red = red;
            Eve = red is null ? eve : null;
        }

        public bool Equals(MoonNight other) => From == other.From && To == other.To && Nullable.Equals(Red, other.Red) && Nullable.Equals(Eve, other.Eve);
        public override bool Equals(object? obj) => obj is MoonNight n && Equals(n);
        public override int GetHashCode() =>
            unchecked(((From.GetHashCode() * 397 ^ To.GetHashCode()) * 397 ^ (Red?.GetHashCode() ?? 0)) * 397 ^ (Eve?.GetHashCode() ?? 0));
    }

    /// <summary>
    /// V3.24.7 : règles pures de la lune fendue vue du monde. Le temps réel d'un tick du monde est projeté depuis le dernier instant fourni par
    /// l'hôte (ou le serveur) et le tick du monde où il l'a été, comme les fêtes aux vraies dates (<see cref="WorldSession.CivilDateOfDay"/>) :
    /// jamais d'horloge lue. Une nuit du monde (22 h à 5 h) est <b>de lune fendue</b> si une part de son temps réel projeté tombe dans une
    /// Nuit Rouge (<see cref="LunarCalendar.Touches"/>) : une nuit commencée pendant la Nuit Rouge le reste jusqu'à l'aube (jamais coupée en
    /// plein combat), et une Nuit Rouge de 3 h 07 en vrai touche toujours au moins une nuit du monde (une journée du monde dure 3 h).
    /// </summary>
    public static class MoonRules
    {
        /// <summary>Début et fin de la nuit du monde (minutes du jour) : 22 h, 5 h le lendemain.</summary>
        public const int NightStart = 22 * 60, NightEnd = 5 * 60;

        /// <summary>
        /// Instant UTC (secondes, arrondi vers le passé) du tick du monde <paramref name="worldTick"/>, l'instant <paramref name="utc"/> ayant
        /// été fourni au tick <paramref name="civilTick"/> ; ramené aux bornes du calendrier.
        /// </summary>
        public static long UtcAtTick(long utc, long civilTick, long tickMilliseconds, long worldTick)
        {
            if (tickMilliseconds <= 0) throw new ArgumentOutOfRangeException(nameof(tickMilliseconds));
            long ms = checked((worldTick - civilTick) * tickMilliseconds);
            long seconds = checked(utc + (ms >= 0 ? ms / 1000 : -((-ms + 999) / 1000)));
            return Math.Max(LunarCalendar.MinUtc, Math.Min(LunarCalendar.MaxUtc, seconds));
        }

        /// <summary>Minutes absolues (depuis minuit du jour 0) du début et de la fin de la nuit du monde de <paramref name="time"/> ; null hors de la nuit.</summary>
        public static (long From, long To)? NightOf(WorldTime time)
        {
            if (time.Phase != DayPhase.Night) return null;
            long day = time.Minute >= NightStart ? time.Day : time.Day - 1;
            long from = checked(day * WorldClock.MinutesPerDay + NightStart);
            long to = checked((day + 1) * WorldClock.MinutesPerDay + NightEnd);
            return (Math.Max(0, from), to);
        }

        /// <summary>
        /// La nuit du monde de <paramref name="time"/> est de lune fendue, l'instant <paramref name="utc"/> ayant été fourni au tick du monde
        /// <paramref name="civilTick"/>. Hors de la nuit du monde : faux.
        /// </summary>
        public static bool RedNightAt(WorldClock clock, long utc, long civilTick, WorldTime time) => RedNightTouched(clock, utc, civilTick, time) != null;

        /// <summary>
        /// Relecture indépendante de la PR #416 : la Nuit Rouge que touche la nuit du monde de <paramref name="time"/> (<see cref="RedNightAt"/>),
        /// ou null : hors de la nuit du monde, ou nuit ordinaire.
        /// </summary>
        public static RedNight? RedNightTouched(WorldClock clock, long utc, long civilTick, WorldTime time)
        {
            if (clock is null) throw new ArgumentNullException(nameof(clock));
            if (!(NightOf(time) is (long from, long to))) return null;
            long a = UtcAtTick(utc, civilTick, clock.TickMilliseconds, WorldEventSchedule.TickAt(clock, from));
            long b = UtcAtTick(utc, civilTick, clock.TickMilliseconds, WorldEventSchedule.TickAt(clock, to));
            return LunarCalendar.Touched(a, b);
        }

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 : la Nuit Rouge dont la nuit du monde de <paramref name="time"/> touche la veille
        /// (<see cref="LunarCalendar.EveTouched"/>, même projection que <see cref="RedNightTouched"/>), ou null : hors de la nuit du monde, ou
        /// nuit sans veille.
        /// </summary>
        public static RedNight? EveTouched(WorldClock clock, long utc, long civilTick, WorldTime time)
        {
            if (clock is null) throw new ArgumentNullException(nameof(clock));
            if (!(NightOf(time) is (long from, long to))) return null;
            long a = UtcAtTick(utc, civilTick, clock.TickMilliseconds, WorldEventSchedule.TickAt(clock, from));
            long b = UtcAtTick(utc, civilTick, clock.TickMilliseconds, WorldEventSchedule.TickAt(clock, to));
            return LunarCalendar.EveTouched(a, b);
        }

        /// <summary>
        /// La lune à l'instant réel <paramref name="now"/> quand la nuit du monde en cours est (ou n'est pas, <paramref name="redNight"/>) de lune
        /// fendue : la Nuit Rouge ; sinon la veille annoncée ou le temps de la Nuit Rouge hors d'une nuit du monde ; sinon une lune ordinaire.
        /// </summary>
        public static MoonSky SkyAt(long now, bool redNight)
        {
            if (redNight) return MoonSky.Red;
            return LunarCalendar.IsOmen(now) || LunarCalendar.IsRedNight(now) ? MoonSky.Omen : MoonSky.Ordinary;
        }
    }

    /// <summary>
    /// Décision de Damien du 22 décembre 2026 : la phrase d'un PNJ derrière sa porte, la Nuit Rouge (<see cref="WorldSession.DoorWords"/>) : sa clé,
    /// et si elle remplace le simple accueil ou se dit au-dessus d'un texte qui compte (quête, premier dialogue, remarque unique).
    /// </summary>
    public sealed class DoorWords
    {
        public string Text { get; }
        public bool InsteadOfGreeting { get; }

        internal DoorWords(string text, bool insteadOfGreeting)
        {
            Text = text;
            InsteadOfGreeting = insteadOfGreeting;
        }
    }
}
