using System;
using System.Collections.Generic;
using EdS.Data.Dungeons;
using EdS.Domain.Time;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.24.4 (donjons héroïques, décision de Damien du 19 décembre 2026 : « une règle propre au donjon plus une règle de la semaine, un chrono
    /// et des apparences ») : règles pures de l'Héroïque, sans état. La règle de la semaine est tirée par un <see cref="Pcg32"/> initialisé par la
    /// clé stable de la semaine (empreinte FNV-1a de <see cref="WeekKey"/>) : la même pour tous les donjons et tous les joueurs ; si elle tombe
    /// sur la règle propre du donjon, c'est la suivante de la liste qui vaut (une course a toujours deux règles). Décision de Damien du
    /// 20 décembre 2026 : la <b>semaine réelle</b> (elle change chaque lundi, heure de Paris, d'après la date fournie par l'hôte ou le serveur,
    /// comme les saisons ; jamais d'horloge dans le cœur) ; sans date fournie, la semaine du monde (sept jours du monde) sert de repli.
    /// </summary>
    public static class Heroic
    {
        /// <summary>Jours du monde d'une semaine du monde.</summary>
        public const int DaysPerWeek = 7;

        /// <summary>Semaine du monde du jour <paramref name="day"/> (le jour 0 ouvre la semaine 0) : repli sans date réelle fournie.</summary>
        public static long WeekOf(long day) => day < 0 ? throw new ArgumentOutOfRangeException(nameof(day)) : day / DaysPerWeek;

        /// <summary>Le lundi de la semaine réelle du jour <paramref name="date"/> (la semaine va du lundi au dimanche).</summary>
        public static CivilDate MondayOf(CivilDate date) => date.AddDays(-date.DayOfWeek);

        /// <summary>
        /// Repère de la semaine : le numéro du jour (<see cref="CivilDate.DayNumber"/>) de son lundi quand la date réelle est connue ; sinon,
        /// −1 − la semaine du monde (toujours négatif : jamais confondu avec une semaine réelle).
        /// </summary>
        public static long WeekStamp(CivilDate? date, long worldDay) => date is CivilDate d ? MondayOf(d).DayNumber : -1 - WeekOf(worldDay);

        /// <summary>
        /// Clé stable du tirage de la semaine : « heroic/week/2026-12-14 » (le lundi de la semaine réelle de <paramref name="date"/>), ou sans
        /// date fournie « heroic/world-week/&lt;semaine du monde de <paramref name="worldDay"/>&gt; ».
        /// </summary>
        public static string WeekKey(CivilDate? date, long worldDay) => date is CivilDate d
            ? "heroic/week/" + MondayOf(d).ToString()
            : "heroic/world-week/" + WeekOf(worldDay).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// La règle de la semaine de clé <paramref name="weekKey"/> pour un donjon dont la règle propre est <paramref name="own"/> : tirée parmi
        /// <see cref="HeroicRules.Week"/> ; la suivante (dans l'ordre des données, en boucle) si le tirage donne <paramref name="own"/>.
        /// </summary>
        public static string WeekRule(HeroicRules rules, string weekKey, string own)
        {
            if (rules is null) throw new ArgumentNullException(nameof(rules));
            if (weekKey is null) throw new ArgumentNullException(nameof(weekKey));
            if (own is null) throw new ArgumentNullException(nameof(own));
            var random = new Pcg32(Loot.Fnv1a(weekKey), Loot.Fnv1a("heroic:week"));
            int i = (int)random.NextBounded((uint)rules.Week.Count);
            return rules.Week[i] != own ? rules.Week[i] : rules.Week[(i + 1) % rules.Week.Count];
        }

        /// <summary>Les règles d'une course : la règle propre du donjon, puis celle de la semaine (les règles inconnues du catalogue sont omises).</summary>
        public static IReadOnlyList<HeroicRule> RulesOf(HeroicRules rules, string own, string week)
        {
            if (rules is null) throw new ArgumentNullException(nameof(rules));
            var list = new List<HeroicRule>(2);
            if (rules.RuleOf(own) is HeroicRule a) list.Add(a);
            if (week != own && rules.RuleOf(week) is HeroicRule b) list.Add(b);
            return list;
        }

        /// <summary>
        /// Force d'une course (pour cent des PV, pour cent des dégâts bruts) : celle de l'Héroïque ; « Ennemis enragés » multiplie les dégâts
        /// par son réglage (arrondi vers le bas, au plus 10 000 %).
        /// </summary>
        public static (long Health, long Damage) Percents(HeroicRules rules, IReadOnlyList<HeroicRule> run)
        {
            if (rules is null) throw new ArgumentNullException(nameof(rules));
            long damage = rules.Percent;
            foreach (HeroicRule r in run ?? throw new ArgumentNullException(nameof(run)))
                if (r.Kind == HeroicRuleKind.Enraged) damage = checked(damage * r.DamagePercent) / 100;
            return (rules.Percent, Math.Min(10_000, damage));
        }

        /// <summary>Durée en millisecondes de <paramref name="ticks"/> ticks de <paramref name="tickMs"/> ms.</summary>
        public static long Milliseconds(long ticks, long tickMs) => checked(ticks * tickMs);

        /// <summary>
        /// Pièces qu'habille une apparence héroïque, dans l'ordre où les chefs puis les paliers les donnent : l'arme, le bouclier, la cape (les
        /// pièces d'armure ne se voient pas encore : <c>GearLooks</c>).
        /// </summary>
        public static readonly IReadOnlyList<string> Pieces = new[] { "arme", "bouclier", "cape" };

        /// <summary>Début de l'identifiant d'une apparence héroïque (« look.heroique.&lt;donjon&gt;.&lt;pièce&gt; »).</summary>
        public const string LookPrefix = "look.heroique.";

        /// <summary>L'apparence héroïque de la pièce <paramref name="piece"/> du donjon <paramref name="dungeon"/>.</summary>
        public static string LookOf(string dungeon, string piece) => LookPrefix + (dungeon ?? throw new ArgumentNullException(nameof(dungeon))) + "."
            + (piece ?? throw new ArgumentNullException(nameof(piece)));

        /// <summary>La pièce (« arme », « bouclier », « cape ») d'une apparence héroïque, ou null pour toute autre apparence.</summary>
        public static string? PieceOf(string? look)
        {
            if (look is null || !look.StartsWith(LookPrefix, StringComparison.Ordinal)) return null;
            string rest = look.Substring(LookPrefix.Length);
            int dot = rest.IndexOf('.');
            if (dot <= 0 || rest.IndexOf('.', dot + 1) >= 0) return null;
            string piece = rest.Substring(dot + 1);
            foreach (string p in Pieces)
                if (p == piece) return p;
            return null;
        }

        /// <summary>Le donjon d'une apparence héroïque, ou null.</summary>
        public static string? DungeonOfLook(string? look) =>
            PieceOf(look) is null ? null : look!.Substring(LookPrefix.Length, look.IndexOf('.', LookPrefix.Length) - LookPrefix.Length);
    }
}
