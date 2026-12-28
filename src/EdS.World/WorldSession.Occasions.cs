using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// V3.25.2 (« un grand mariage au village », décisions de Damien du 28 décembre 2026) : le jour d'une fête d'occasion, règle pure. Les jours
    /// possibles vont par blocs de <see cref="Window"/> jours depuis le lendemain du jour où elle est demandée. Dans un bloc, un jour convient
    /// s'il n'a ni Nuit Rouge, ni veille, ni marché, ni fête d'un seul jour (<see cref="Never"/>, jamais oublié), ni attaque ni incendie au calendrier
    /// (<see cref="Trouble"/>), ni averse ni orage à ses heures (<see cref="Rain"/>). Si aucun jour du bloc ne convient, le temps est oublié, puis
    /// les événements. Un bloc est jugé en entier, quel que soit le jour d'où l'on regarde : le jour annoncé ne change pas parce qu'on s'en approche.
    /// </summary>
    public static class OccasionRules
    {
        /// <summary>Jours d'un bloc : la recherche d'un jour sans rien oublier s'arrête là.</summary>
        public const int Window = 28;

        /// <summary>Blocs examinés au plus (tous les jours d'un bloc touchés par une Nuit Rouge : impossible au rythme livré).</summary>
        public const int MaxWindows = 4;

        /// <summary>Ce qui gêne un jour, du plus léger au plus grave ; <see cref="Fair"/> : rien.</summary>
        public const int Fair = 0, Rain = 1, Trouble = 2, Never = 3;

        /// <summary>
        /// Premier jour qui convient à partir de <paramref name="today"/> (compris) pour une fête demandée le jour <paramref name="appointed"/>, ou
        /// null. <paramref name="judge"/> : ce qui gêne un jour ; <paramref name="taken"/> : jour déjà pris par une autre fête d'occasion.
        /// </summary>
        public static long? Next(long appointed, long today, Func<long, int> judge, Func<long, bool>? taken = null)
        {
            if (judge is null) throw new ArgumentNullException(nameof(judge));
            if (appointed < 0) throw new ArgumentOutOfRangeException(nameof(appointed));
            long first = checked(appointed + 1);
            long block = today <= first ? 0 : (today - first) / Window;
            for (int guard = 0; guard < MaxWindows; guard++, block++)
            {
                long from = checked(first + block * Window);
                var marks = new int[Window];
                int allowed = Never;
                for (int i = 0; i < Window; i++) allowed = Math.Min(allowed, marks[i] = judge(from + i));
                if (allowed >= Never) continue;
                for (int i = 0; i < Window; i++)
                    if (from + i >= today && marks[i] <= allowed && !(taken != null && taken(from + i))) return from + i;
            }
            return null;
        }
    }

    /// <summary>
    /// V3.25.2 : les fêtes d'occasion en jeu. Seul le jour où la fête est demandée est sauvegardé (<c>story.festivals</c>, format inchangé), puis
    /// celui où elle est célébrée ; tout le reste se recalcule. La fête attend le personnage : pas célébrée, elle revient au prochain jour calme,
    /// sans fin et sans pénalité. Son jour, elle passe avant toute autre fête, un seul jour du monde.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Jour retenu de chaque fête d'occasion, et ce dont il dépend (voir <see cref="OccasionDay(string)"/>).</summary>
        private OccasionDays? _occasionDays;

        /// <summary>Jours des fêtes d'occasion, jugés un jour du monde ; passés d'une session à l'autre (<see cref="CarryOccasionDays"/>).</summary>
        public sealed class OccasionDays
        {
            internal readonly long Today;
            internal readonly int Known;
            internal readonly long[] Kept;
            internal readonly long?[] Days;

            internal OccasionDays(long today, int known, long[] kept, long?[] days)
            {
                Today = today;
                Known = known;
                Kept = kept;
                Days = days;
            }
        }

        /// <summary>Jours des fêtes d'occasion jugés aujourd'hui, pour la session suivante ; null : aucune fête d'occasion.</summary>
        public OccasionDays? OccasionDaysKept => _occasionDays;

        /// <summary>
        /// Les jours jugés par la session précédente (porte, voyage) passent à celle-ci, comme le verdict de la nuit (<see cref="CarryMoonNight"/>) :
        /// l'heure réelle, resynchronisée par l'hôte, ne fait ni commencer ni cesser une fête en pleine journée. Hors sauvegarde.
        /// </summary>
        public void CarryOccasionDays(OccasionDays? kept) => _occasionDays = kept;

        /// <summary>
        /// Jour du monde de la fête d'occasion <paramref name="festival"/> : celui où elle a été célébrée, sinon le prochain qui convient (aujourd'hui
        /// compris) ; null si elle n'est pas demandée. Jugé une fois par jour du monde, puis de nouveau seulement si un jour retenu change ou quand la
        /// date réelle devient connue : ni un fait appris, ni un niveau gagné dans la journée ne le déplacent, même après un rechargement.
        /// </summary>
        /// <exception cref="ArgumentException">Pas une fête d'occasion.</exception>
        public long? OccasionDay(string festival)
        {
            if (Narrative is Narrative n)
                for (int i = 0; i < n.Book.Occasions.Count; i++)
                    if (n.Book.Occasions[i].Id == festival) return JudgedDays(n).Days[i];
            throw new ArgumentException($"« {festival} » n'est pas une fête d'occasion.", nameof(festival));
        }

        /// <summary>La fête d'occasion d'aujourd'hui (à n'importe quelle heure), ou null.</summary>
        public Festival? OccasionToday => OccasionOn(Zone.Time.Day);

        private Festival? OccasionOn(long day)
        {
            if (!(Narrative is Narrative n) || n.Book.Occasions.Count == 0) return null;
            long?[] days = JudgedDays(n).Days;
            for (int i = 0; i < days.Length; i++) if (days[i] == day) return n.Book.Occasions[i];
            return null;
        }

        private OccasionDays JudgedDays(Narrative n)
        {
            IReadOnlyList<Festival> all = n.Book.Occasions;
            long today = Zone.Time.Day;
            int known = (CivilUtcSeconds is null ? 0 : 1) | (MoonHere ? 2 : 0);   // la date réelle et la lune connues ou non
            if (_occasionDays is OccasionDays c && c.Today == today && c.Known == known && c.Kept.Length == all.Count)
            {
                bool same = true;
                for (int i = 0; i < all.Count && same; i++) same = c.Kept[i] == KeptDay(n, all[i]);
                if (same) return c;
            }
            var kept = new long[all.Count];
            var days = new long?[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                kept[i] = KeptDay(n, all[i]);
                long held = n.ContestDay(all[i].Id);
                if (held < 0) continue;
                FestivalOccasion o = all[i].Occasion!;
                days[i] = n.Knows(o.Done) ? held : OccasionRules.Next(held, today, day => JudgeDay(n, o, day), day => Array.IndexOf(days, day, 0, i) >= 0);
            }
            return _occasionDays = new OccasionDays(today, known, kept, days);
        }

        /// <summary>Jour gardé d'une fête d'occasion (-1 : pas demandée), à part quand elle est célébrée.</summary>
        private static long KeptDay(Narrative n, Festival f)
        {
            long held = n.ContestDay(f.Id);
            return n.Knows(f.Occasion!.Done) ? -2 - held : held;
        }

        /// <summary>Ce qui gêne la fête d'occasion <paramref name="festival"/> le jour du monde <paramref name="day"/>, vu d'aujourd'hui (<see cref="OccasionRules"/>).</summary>
        /// <exception cref="ArgumentException">Pas une fête d'occasion.</exception>
        public int OccasionMark(string festival, long day) =>
            Narrative is Narrative n && n.Book.Occasions.FirstOrDefault(f => f.Id == festival) is Festival o ? JudgeDay(n, o.Occasion!, day)
                : throw new ArgumentException($"« {festival} » n'est pas une fête d'occasion.", nameof(festival));

        /// <summary>Ce qui gêne la fête d'occasion <paramref name="o"/> le jour du monde <paramref name="day"/> (<see cref="OccasionRules"/>).</summary>
        private int JudgeDay(Narrative n, FestivalOccasion o, long day)
        {
            string zone = _storyZone ?? Zone.Id;
            long from = checked(day * WorldClock.MinutesPerDay), to = checked(from + WorldClock.MinutesPerDay);
            // La Nuit Rouge et sa veille, de minuit à l'aube du lendemain (même projection de l'heure réelle que la nuit elle-même).
            if (MoonHere && CivilUtcSeconds is long utc)
            {
                long Real(long minute) => MoonRules.UtcAtTick(utc, _civilTick, Zone.Clock.TickMilliseconds, WorldEventSchedule.TickAt(Zone.Clock, minute));
                long a = Real(from), b = Real(to + MoonRules.NightEnd);
                if (LunarCalendar.Touches(a, b) || LunarCalendar.EveTouched(a, b) != null) return OccasionRules.Never;
            }
            // Un marché (fête de la semaine), ou une fête qui ne dure que ce jour du monde (sans date réelle) : elle serait perdue.
            CivilDate? civil = CivilDateOfDay(day);
            foreach (Festival f in n.Book.Festivals)
                if ((f.Weekday != null || !f.HasDate || civil is null) && f.OnDay(day)) return OccasionRules.Never;
            // Relecture indépendante de la PR #433 : le calendrier seul compte, pas le personnage : une attaque que ses faits ou son niveau lui
            // épargnent gêne aussi le jour. Sinon, un fait appris le matin même ferait disparaître ou surgir la noce. Un incendie n'a lieu qu'à ses
            // saisons, à une date réelle connue (FireSeasonOn).
            foreach (WorldEventDefinition e in n.Book.Troubles)
                if (WorldEventSchedule.Touches(zone, zone, e, from, to, x => e.Kind != WorldEventKind.Fire || FireSeasonOn(e, x.Day))) return OccasionRules.Trouble;
            if (o.ClearFrom is int dry && o.ClearTo is int end)
                for (int m = dry; ; m = Math.Min(end, m + WorldWeather.DryStep))
                {
                    if (Shelters(WorldWeather.At(zone, day, m).Kind)) return OccasionRules.Rain;
                    if (m == end) break;
                }
            return OccasionRules.Fair;
        }

        /// <summary>
        /// La cérémonie de la fête d'occasion <paramref name="festival"/> peut commencer (condition <c>ceremony</c>) : la fête bat son plein et n'est
        /// pas célébrée, à ses heures de cérémonie, dehors, hors combat, hors Nuit Rouge, sans boss du monde annoncé ou présent, sans attaque ni
        /// incendie en cours. Une cérémonie commencée va au bout : son dialogue ouvert ne redemande rien.
        /// </summary>
        public bool CeremonyOpen(string festival)
        {
            if (!(Narrative is Narrative n) || !(OccasionToday is Festival f) || f.Id != festival || n.Knows(f.Occasion!.Done)) return false;
            int minute = Zone.Time.Minute;
            if (minute < f.Occasion.CeremonyFrom || minute >= f.Occasion.CeremonyTo || !InStoryZone || RedNightHere || InCombat) return false;
            if (_fire != null || _events?.RaidUnderway == true) return false;   // relecture indépendante de la PR #433
            return _worldBosses is null || _worldBosses.Bosses.All(b => WorldBossNow(b.Id) is null);
        }

        bool INarrativeWorld.CeremonyOpen(string festival) => CeremonyOpen(festival);

        private Func<string, bool>? _knowsFact;

        /// <summary>Les faits du personnage, pour les places et les journées selon des faits (une seule fonction : ces questions viennent à chaque image).</summary>
        private Func<string, bool> Knowing => _knowsFact ??= KnowsFact;
    }
}
