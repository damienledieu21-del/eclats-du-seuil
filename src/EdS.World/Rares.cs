using System;
using System.Globalization;
using EdS.Data.Rares;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.22 : règles pures et déterministes des créatures rares nommées. Chaque <b>occasion</b> est un jour du monde compté de 5 h à 5 h (la
    /// nuit appartient au jour qui la précède, comme pour le loup blanc) ; une rare a sa chance une fois par occasion, tirée par un
    /// <see cref="Pcg32"/> initialisé par l'empreinte FNV-1a de la clé de l'occasion (<c>zone.vallons/rare/12/loup_rare_croc_d_argent</c>),
    /// comme le stock des marchands : la même occasion donne toujours le même tirage. Vaincue, la clé entre au registre du monde : elle ne
    /// revient pas avant l'occasion suivante. Aucune horloge réelle : le temps est celui du monde.
    /// </summary>
    public static class RareRules
    {
        /// <summary>Début d'une occasion, en minutes après minuit (5 h, la fin de la nuit du monde).</summary>
        public const int OccasionStartMinute = 5 * 60;

        /// <summary>Numéro de l'occasion du moment <paramref name="time"/> (0 au plus tôt).</summary>
        public static long Occasion(WorldTime time)
        {
            long minutes = checked(time.Day * 1440 + time.Minute - OccasionStartMinute);
            return minutes < 0 ? 0 : minutes / 1440;
        }

        /// <summary>Clé de l'occasion <paramref name="occasion"/> de la créature <paramref name="creature"/> dans la zone <paramref name="zone"/>.</summary>
        public static string Key(string zone, long occasion, string creature)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (creature is null) throw new ArgumentNullException(nameof(creature));
            if (occasion < 0) throw new ArgumentOutOfRangeException(nameof(occasion));
            return zone + "/rare/" + occasion.ToString(CultureInfo.InvariantCulture) + "/" + creature;
        }

        /// <summary>La rare a sa chance cette occasion-là (tirage déterministe sur la clé de l'occasion, en pour cent).</summary>
        public static bool Rolls(string zone, long occasion, NamedRare rare)
        {
            if (rare is null) throw new ArgumentNullException(nameof(rare));
            var random = new Pcg32(Loot.Fnv1a(Key(zone, occasion, rare.Creature)), Loot.Fnv1a("rare:" + rare.Creature));
            return random.NextBounded(100) < (uint)rare.ChancePercent;
        }

        /// <summary>
        /// Les conditions de moment, de temps (jamais dans un lieu abrité : <paramref name="sheltered"/>) et de saison tiennent ; les faits et le
        /// niveau sont vérifiés à part (<see cref="Unlocked"/>).
        /// </summary>
        public static bool Moment(RareConditions c, DayPhase phase, WeatherKind weather, int season, bool sheltered)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (c.Phases.Count > 0 && !Contains(c.Phases, Discoveries.PhaseId(phase))) return false;
            if (c.Weather.Count > 0 && !sheltered)
            {
                bool any = false;
                foreach (string w in c.Weather) any |= WorldWeather.Matches(weather, w);
                if (!any) return false;
            }
            return InSeason(c, season);
        }

        /// <summary>La saison <paramref name="season"/> (indice de <c>EdS.Domain.Time.Season</c>) est l'une de celles de la rare (ou elle n'en a pas).</summary>
        public static bool InSeason(RareConditions c, int season)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            return c.Seasons.Count == 0 || Contains(c.Seasons, EdS.Domain.Time.SeasonCalendar.Id((EdS.Domain.Time.Season)season));
        }

        /// <summary>Le personnage remplit la condition de la rare : il connaît chacun de ses faits et a son niveau.</summary>
        public static bool Unlocked(RareConditions c, Func<string, bool> knows, int level)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (knows is null) throw new ArgumentNullException(nameof(knows));
            if (level < c.Level) return false;
            foreach (string f in c.Facts) if (!knows(f)) return false;
            return true;
        }

        private static bool Contains(System.Collections.Generic.IReadOnlyList<string> list, string value)
        {
            foreach (string s in list) if (s == value) return true;
            return false;
        }
    }

    /// <summary>V3.22 : sorte d'une annonce des créatures rares nommées.</summary>
    public enum RareNoticeKind
    {
        /// <summary>Première victoire du personnage sur la rare : son fait est appris (trophée, hauts faits).</summary>
        FirstVictory = 0,

        /// <summary>Victoire de plus (butin, bestiaire ; rien d'unique).</summary>
        Victory = 1,
    }

    /// <summary>V3.22 : une annonce des créatures rares nommées (publiée au tick suivant).</summary>
    public sealed class RareNotice
    {
        public RareNoticeKind Kind { get; }

        /// <summary>Identifiant de la rare au catalogue.</summary>
        public string Rare { get; }

        internal RareNotice(RareNoticeKind kind, string rare)
        {
            Kind = kind;
            Rare = rare;
        }
    }
}
