using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>V3.21 (sauvegarde v37) : le réveil renforcé d'un donjon pour ce personnage.</summary>
    public sealed class SavedEranceEntry
    {
        /// <summary>Réveils vaincus au plus ; rang du réveil au plus (borne technique, au-dessus des règles).</summary>
        public const int MaxWins = 100_000, MaxRank = 5;

        public string Dungeon { get; }

        /// <summary>Réveils renforcés vaincus (0 : jamais).</summary>
        public int Wins { get; }

        /// <summary>Jour du monde du dernier réveil vaincu, ou null (jamais vaincu).</summary>
        public long? Day { get; }

        /// <summary>Rang du réveil en cours (de 1 à <see cref="MaxRank"/>), ou null : pas de réveil en cours.</summary>
        public int? Active { get; }

        public SavedEranceEntry(string dungeon, int wins, long? day, int? active)
        {
            if (!SavedRebuild.IsLocalId(dungeon)) throw new ArgumentException($"Donjon « {dungeon} » hors du format des sauvegardes.", nameof(dungeon));
            if (wins < 0 || wins > MaxWins) throw new ArgumentOutOfRangeException(nameof(wins), $"Réveils vaincus hors de [0, {MaxWins}].");
            if ((wins > 0) != (day != null)) throw new ArgumentException("Jour du dernier réveil vaincu donné si et seulement si un réveil a été vaincu.", nameof(day));
            if (day is long d && (d < 0 || d > SavedEvent.MaxDay)) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            if (active is int a && (a < 1 || a > MaxRank)) throw new ArgumentOutOfRangeException(nameof(active), $"Rang hors de [1, {MaxRank}].");
            if (wins == 0 && active is null) throw new ArgumentException("Entrée vide : ni réveil vaincu, ni réveil en cours.", nameof(active));
            Dungeon = dungeon;
            Wins = wins;
            Day = day;
            Active = active;
        }
    }

    /// <summary>
    /// V3.21 (sauvegarde v37) : le réveil renforcé (« Érance », nom provisoire, H4 du cadrage) de chaque donjon : réveils vaincus, jour du
    /// dernier, réveil en cours et son rang. La première victoire sur le chef reste celle du registre du monde : rien ici ne la rend ni ne la
    /// retire (une défaite, un rechargement ou un réveil abandonné ne rendent jamais le premier palier). Un donjon que le catalogue n'a plus est
    /// gardé tel quel, sans effet.
    /// </summary>
    public sealed class SavedErance
    {
        /// <summary>Donjons au plus (borne technique, celle du catalogue).</summary>
        public const int MaxEntries = 16;

        public static readonly SavedErance Empty = new SavedErance(Array.Empty<SavedEranceEntry>());

        /// <summary>Les donjons, en ordre ordinal, sans doublon.</summary>
        public IReadOnlyList<SavedEranceEntry> Entries { get; }

        public bool IsEmpty => Entries.Count == 0;

        public SavedErance(IEnumerable<SavedEranceEntry> entries)
        {
            if (entries is null) throw new ArgumentNullException(nameof(entries));
            var list = entries.OrderBy(e => e.Dungeon, StringComparer.Ordinal).ToList();
            if (list.Count > MaxEntries) throw new ArgumentException($"{list.Count} donjons, au plus {MaxEntries}.", nameof(entries));
            for (int i = 1; i < list.Count; i++)
                if (list[i - 1].Dungeon == list[i].Dungeon) throw new ArgumentException($"Donjon « {list[i].Dungeon} » en double.", nameof(entries));
            Entries = list.AsReadOnly();
        }

        public SavedEranceEntry? Of(string dungeon) => Entries.FirstOrDefault(e => e.Dungeon == dungeon);

        /// <summary>Le donjon peut avoir une entrée sans dépasser <see cref="MaxEntries"/>.</summary>
        public bool RoomFor(string dungeon) => Of(dungeon) != null || Entries.Count < MaxEntries;

        private SavedErance With(string dungeon, SavedEranceEntry? entry) =>
            new SavedErance(Entries.Where(e => e.Dungeon != dungeon).Concat(entry is null ? Array.Empty<SavedEranceEntry>() : new[] { entry }));

        /// <summary>Même état, le réveil du rang <paramref name="rank"/> en cours dans <paramref name="dungeon"/>.</summary>
        public SavedErance WithAwakened(string dungeon, int rank)
        {
            SavedEranceEntry? e = Of(dungeon);
            return With(dungeon, new SavedEranceEntry(dungeon, e?.Wins ?? 0, e?.Day, rank));
        }

        /// <summary>Même état, le réveil en cours de <paramref name="dungeon"/> vaincu le jour <paramref name="day"/>.</summary>
        public SavedErance WithWon(string dungeon, long day)
        {
            SavedEranceEntry? e = Of(dungeon);
            return With(dungeon, new SavedEranceEntry(dungeon, Math.Min(SavedEranceEntry.MaxWins, (e?.Wins ?? 0) + 1), day, null));
        }

        /// <summary>Même état, le réveil en cours de <paramref name="dungeon"/> apaisé sans victoire (rien d'autre ne change).</summary>
        public SavedErance WithCalmed(string dungeon)
        {
            SavedEranceEntry? e = Of(dungeon);
            if (e?.Active is null) return this;
            return With(dungeon, e.Wins == 0 ? null : new SavedEranceEntry(dungeon, e.Wins, e.Day, null));
        }
    }
}
