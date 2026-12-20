using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EdS.Data.Saves
{
    /// <summary>V3.24.4 (sauvegarde v45) : le record héroïque d'un donjon : meilleur temps (ticks du monde) et courses finies.</summary>
    public sealed class SavedHeroicRecord
    {
        public string Dungeon { get; }

        /// <summary>Meilleur temps, en ticks du monde (au moins 1).</summary>
        public long Best { get; }

        /// <summary>Courses héroïques finies (au moins 1).</summary>
        public int Wins { get; }

        public SavedHeroicRecord(string dungeon, long best, int wins)
        {
            if (!SavedRebuild.IsLocalId(dungeon)) throw new ArgumentException($"Donjon « {dungeon} » hors du format des sauvegardes.", nameof(dungeon));
            if (best < 1 || best > SavedHeroic.MaxTicks) throw new ArgumentOutOfRangeException(nameof(best), $"Meilleur temps hors de [1, {SavedHeroic.MaxTicks}] ticks.");
            if (wins < 1 || wins > SavedHeroic.MaxWins) throw new ArgumentOutOfRangeException(nameof(wins), $"Courses finies hors de [1, {SavedHeroic.MaxWins}].");
            Dungeon = dungeon;
            Best = best;
            Wins = wins;
        }
    }

    /// <summary>
    /// V3.24.4 (sauvegarde v45) : la course héroïque en cours : son donjon, la règle de la semaine tirée au départ (elle ne change pas en
    /// route, même si la semaine du monde passe) et le temps déjà couru, en ticks du monde (le chrono ne compte que des ticks joués : une
    /// halte, un chargement ou le jeu fermé ne comptent pas).
    /// </summary>
    public sealed class SavedHeroicRun
    {
        public string Dungeon { get; }
        public string Rule { get; }
        public long Ticks { get; }

        public SavedHeroicRun(string dungeon, string rule, long ticks)
        {
            if (!SavedRebuild.IsLocalId(dungeon)) throw new ArgumentException($"Donjon « {dungeon} » hors du format des sauvegardes.", nameof(dungeon));
            if (!SavedRebuild.IsLocalId(rule)) throw new ArgumentException($"Règle « {rule} » hors du format des sauvegardes.", nameof(rule));
            if (ticks < 0 || ticks > SavedHeroic.MaxTicks) throw new ArgumentOutOfRangeException(nameof(ticks), $"Temps hors de [0, {SavedHeroic.MaxTicks}] ticks.");
            Dungeon = dungeon;
            Rule = rule;
            Ticks = ticks;
        }

        public SavedHeroicRun WithTicks(long ticks) => new SavedHeroicRun(Dungeon, Rule, Math.Min(SavedHeroic.MaxTicks, ticks));
    }

    /// <summary>
    /// V3.24.4 (sauvegarde v45, décision de Damien du 19 décembre 2026 : « Héroïque et Érance, deux modes séparés, non cumulables ») : l'Héroïque
    /// du personnage : records par donjon, course en cours (au plus une), apparences héroïques portées (au plus une par pièce : arme, bouclier,
    /// cape). Les apparences gagnées sont celles des collections (hauts faits appris par les faits <c>fact.heroique.…</c>) : rien ici ne donne de
    /// puissance. Un donjon que le catalogue n'a plus est gardé tel quel, sans effet.
    /// </summary>
    public sealed class SavedHeroic
    {
        /// <summary>Donjons au plus (celle du catalogue) ; apparences portées au plus ; ticks au plus (environ 578 jours de jeu) ; courses au plus.</summary>
        public const int MaxRecords = 16, MaxWorn = 3, MaxWins = 100_000;

        public const long MaxTicks = 1_000_000_000;

        private static readonly Regex LookId = new Regex(@"^look(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static readonly SavedHeroic Empty = new SavedHeroic(Array.Empty<SavedHeroicRecord>(), null, Array.Empty<string>());

        /// <summary>Records, en ordre ordinal des donjons, sans doublon.</summary>
        public IReadOnlyList<SavedHeroicRecord> Records { get; }

        /// <summary>Course en cours, ou null.</summary>
        public SavedHeroicRun? Run { get; }

        /// <summary>Apparences portées (« look.… »), en ordre ordinal, sans doublon.</summary>
        public IReadOnlyList<string> Worn { get; }

        public bool IsEmpty => Records.Count == 0 && Run is null && Worn.Count == 0;

        public static bool IsLook(string? id) => id != null && id.Length <= 200 && LookId.IsMatch(id);

        public SavedHeroic(IEnumerable<SavedHeroicRecord> records, SavedHeroicRun? run, IEnumerable<string> worn)
        {
            if (records is null) throw new ArgumentNullException(nameof(records));
            if (worn is null) throw new ArgumentNullException(nameof(worn));
            var list = records.OrderBy(r => r.Dungeon, StringComparer.Ordinal).ToList();
            if (list.Count > MaxRecords) throw new ArgumentException($"{list.Count} records, au plus {MaxRecords}.", nameof(records));
            for (int i = 1; i < list.Count; i++)
                if (list[i - 1].Dungeon == list[i].Dungeon) throw new ArgumentException($"Record du donjon « {list[i].Dungeon} » en double.", nameof(records));
            var looks = worn.OrderBy(l => l, StringComparer.Ordinal).ToList();
            if (looks.Count > MaxWorn) throw new ArgumentException($"{looks.Count} apparences portées, au plus {MaxWorn}.", nameof(worn));
            for (int i = 0; i < looks.Count; i++)
            {
                if (!IsLook(looks[i])) throw new ArgumentException($"Apparence « {looks[i]} » hors du format des sauvegardes.", nameof(worn));
                if (i > 0 && looks[i - 1] == looks[i]) throw new ArgumentException($"Apparence « {looks[i]} » en double.", nameof(worn));
            }
            Records = list.AsReadOnly();
            Run = run;
            Worn = looks.AsReadOnly();
        }

        public SavedHeroicRecord? RecordOf(string dungeon) => Records.FirstOrDefault(r => r.Dungeon == dungeon);

        /// <summary>Le donjon peut avoir un record sans dépasser <see cref="MaxRecords"/>.</summary>
        public bool RoomFor(string dungeon) => RecordOf(dungeon) != null || Records.Count < MaxRecords;

        /// <summary>Même état, la course <paramref name="run"/> en cours (null : plus aucune).</summary>
        public SavedHeroic WithRun(SavedHeroicRun? run) => new SavedHeroic(Records, run, Worn);

        /// <summary>
        /// Même état, une course de <paramref name="ticks"/> ticks finie dans <paramref name="dungeon"/> : courses + 1, meilleur temps gardé ;
        /// la course en cours retombe.
        /// </summary>
        public SavedHeroic WithFinished(string dungeon, long ticks)
        {
            SavedHeroicRecord? old = RecordOf(dungeon);
            long t = Math.Max(1, Math.Min(MaxTicks, ticks));
            var record = new SavedHeroicRecord(dungeon, old is null ? t : Math.Min(old.Best, t), old is null ? 1 : Math.Min(MaxWins, old.Wins + 1));
            return new SavedHeroic(Records.Where(r => r.Dungeon != dungeon).Concat(new[] { record }), null, Worn);
        }

        /// <summary>Même état, les apparences portées <paramref name="worn"/>.</summary>
        public SavedHeroic WithWorn(IEnumerable<string> worn) => new SavedHeroic(Records, Run, worn);
    }
}
