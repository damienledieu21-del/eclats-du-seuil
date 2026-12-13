using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.22 (sauvegarde v38) : l'arène du camp du personnage : épreuves réussies au moins une fois (<see cref="Cleared"/>), meilleur temps de
    /// chacune (classement personnel, en ms), victoires comptées, jour du monde de la dernière récompense des victoires suivantes (une par jour),
    /// premières récompenses dues (sac ou bourse pleins à la victoire : on les réclame au maître de l'arène). Une manche en cours ne se garde
    /// pas (une partie rechargée l'a perdue, sans rien gagner ni perdre de plus que le droit d'entrée). Une épreuve que le catalogue n'a plus est
    /// gardée telle quelle, sans effet.
    /// </summary>
    public sealed class SavedArena
    {
        /// <summary>Épreuves au plus ; meilleur temps au plus (ms) ; victoires comptées au plus.</summary>
        public const int MaxChallenges = 64;
        public const long MaxBestMs = 3_600_000, MaxWins = 1_000_000;

        public static readonly SavedArena Empty = new SavedArena(Array.Empty<string>(), Array.Empty<KeyValuePair<string, long>>(),
            Array.Empty<KeyValuePair<string, long>>(), Array.Empty<KeyValuePair<string, long>>(), Array.Empty<string>());

        /// <summary>Épreuves réussies, en ordre ordinal.</summary>
        public IReadOnlyList<string> Cleared { get; }

        /// <summary>Meilleur temps de chaque épreuve réussie (ms, de 1 à <see cref="MaxBestMs"/>), en ordre ordinal.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Best { get; }

        /// <summary>Victoires de chaque épreuve réussie (de 1 à <see cref="MaxWins"/>), en ordre ordinal.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Wins { get; }

        /// <summary>Jour du monde de la dernière récompense d'une victoire suivante, par épreuve, en ordre ordinal.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Paid { get; }

        /// <summary>Épreuves dont la récompense de la première victoire est due, en ordre ordinal.</summary>
        public IReadOnlyList<string> Owed { get; }

        public bool IsEmpty => Cleared.Count == 0;

        public SavedArena(IEnumerable<string> cleared, IEnumerable<KeyValuePair<string, long>> best, IEnumerable<KeyValuePair<string, long>> wins,
            IEnumerable<KeyValuePair<string, long>> paid, IEnumerable<string> owed)
        {
            List<string> Ids(IEnumerable<string> source, string name)
            {
                var list = (source ?? throw new ArgumentNullException(name)).OrderBy(k => k, StringComparer.Ordinal).ToList();
                if (list.Count > MaxChallenges) throw new ArgumentException($"{list.Count} épreuves, au plus {MaxChallenges}.", name);
                for (int i = 0; i < list.Count; i++)
                {
                    if (!SavedRebuild.IsLocalId(list[i]) || list[i].Length > 48) throw new ArgumentException($"Épreuve « {list[i]} » hors du format des sauvegardes.", name);
                    if (i > 0 && list[i - 1] == list[i]) throw new ArgumentException($"Épreuve « {list[i]} » en double.", name);
                }
                return list;
            }
            List<string> done = Ids(cleared, nameof(cleared));
            List<KeyValuePair<string, long>> Map(IEnumerable<KeyValuePair<string, long>> source, string name, long min, long max)
            {
                var list = (source ?? throw new ArgumentNullException(name)).OrderBy(k => k.Key, StringComparer.Ordinal).ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    if (!done.Contains(list[i].Key)) throw new ArgumentException($"« {list[i].Key} » n'est pas une épreuve réussie.", name);
                    if (i > 0 && list[i - 1].Key == list[i].Key) throw new ArgumentException($"« {list[i].Key} » en double.", name);
                    if (list[i].Value < min || list[i].Value > max) throw new ArgumentOutOfRangeException(name, $"Valeur hors de [{min}, {max}].");
                }
                return list;
            }
            Cleared = done.AsReadOnly();
            Best = Map(best, nameof(best), 1, MaxBestMs).AsReadOnly();
            Wins = Map(wins, nameof(wins), 1, MaxWins).AsReadOnly();
            Paid = Map(paid, nameof(paid), 0, SavedEvent.MaxDay).AsReadOnly();
            List<string> due = Ids(owed, nameof(owed));
            foreach (string o in due) if (!done.Contains(o)) throw new ArgumentException($"« {o} » est due sans être réussie.", nameof(owed));
            Owed = due.AsReadOnly();
        }

        public bool HasCleared(string challenge) => challenge != null && Cleared.Contains(challenge);
        public bool IsOwed(string challenge) => challenge != null && Owed.Contains(challenge);
        public long? BestOf(string challenge) => Value(Best, challenge);
        public long WinsOf(string challenge) => Value(Wins, challenge) ?? 0;
        public long? PaidOn(string challenge) => Value(Paid, challenge);

        /// <summary>Victoires de toutes les épreuves.</summary>
        public long TotalWins => Wins.Sum(w => w.Value);

        private static long? Value(IReadOnlyList<KeyValuePair<string, long>> list, string key)
        {
            foreach (KeyValuePair<string, long> e in list) if (e.Key == key) return e.Value;
            return null;
        }

        private static IEnumerable<KeyValuePair<string, long>> With(IReadOnlyList<KeyValuePair<string, long>> list, string key, long value) =>
            list.Where(e => e.Key != key).Concat(new[] { new KeyValuePair<string, long>(key, value) });

        /// <summary>
        /// Une victoire de plus à l'épreuve <paramref name="challenge"/> en <paramref name="ms"/> ms (meilleur temps gardé, compteur arrêté au
        /// plafond) ; <paramref name="owed"/> : la première récompense est due ; <paramref name="paidDay"/> : jour de la récompense d'une victoire
        /// suivante donnée (null : aucune).
        /// </summary>
        public SavedArena WithVictory(string challenge, long ms, bool owed, long? paidDay)
        {
            long time = Math.Max(1, Math.Min(MaxBestMs, ms));
            long best = BestOf(challenge) is long b ? Math.Min(b, time) : time;
            long wins = Math.Min(MaxWins, WinsOf(challenge) + 1);
            var cleared = Cleared.Contains(challenge) ? Cleared : Cleared.Concat(new[] { challenge });
            var due = owed ? Owed.Where(o => o != challenge).Concat(new[] { challenge }) : Owed;
            return new SavedArena(cleared, With(Best, challenge, best), With(Wins, challenge, wins),
                paidDay is long d ? With(Paid, challenge, d) : Paid, due);
        }

        /// <summary>La première récompense de <paramref name="challenge"/> est donnée (elle n'est plus due).</summary>
        public SavedArena WithClaimed(string challenge) => new SavedArena(Cleared, Best, Wins, Paid, Owed.Where(o => o != challenge));

        /// <summary>Peut-on garder une épreuve réussie de plus (déjà réussie : rien à ajouter) ?</summary>
        public bool RoomFor(string challenge) => HasCleared(challenge) || Cleared.Count < MaxChallenges;
    }
}
