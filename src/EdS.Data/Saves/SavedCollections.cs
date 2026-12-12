using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.17 (sauvegarde v34, chantier « Collections » des Vallons d'Aube) : ce que le personnage a rassemblé : son <b>bestiaire</b> (victoires
    /// par espèce), ses <b>hauts faits</b> obtenus, sa <b>bibliothèque</b> (livres lus), ses <b>trophées</b> de boss remis et le titre des
    /// collections affiché sous son nom. Tout est trié (forme canonique) ; un champ vide ne s'écrit pas. Les titres gagnés, les points et les
    /// paliers se déduisent de cet état et du catalogue (<c>collections.json</c>) : rien d'autre n'est gardé. L'accord avec le catalogue (espèce,
    /// haut fait, livre, trophée, titre connus) est vérifié quand la partie reprend ; une entrée que le catalogue n'a plus est retirée, avec une
    /// note (un réglage du catalogue ne rend jamais une partie illisible).
    /// </summary>
    public sealed class SavedCollections
    {
        /// <summary>Bornes techniques (bien au-delà du contenu prévu : environ 2 000 hauts faits à terme, sujet 53).</summary>
        public const int MaxSpecies = 512, MaxExploits = 4096, MaxBooks = 1024, MaxTrophies = 512;

        /// <summary>Victoires gardées au plus pour une espèce (le compteur s'arrête au plafond).</summary>
        public const long MaxWins = 1_000_000_000;

        public static readonly SavedCollections Empty = new SavedCollections();

        private static readonly Regex Id = new Regex(@"^(species|exploit|book|trophy|title)(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Identifiant d'entrée des collections bien formé, du préfixe donné (« species », « exploit », « book », « trophy », « title »).</summary>
        public static bool IsId(string? id, string prefix) =>
            id != null && id.Length <= 200 && Id.IsMatch(id) && id.StartsWith(prefix + ".", StringComparison.Ordinal);

        /// <summary>Victoires par espèce (« species.… » : de 1 à <see cref="MaxWins"/>), en ordre ordinal.</summary>
        public IReadOnlyDictionary<string, long> Bestiary { get; }

        /// <summary>Hauts faits obtenus (« exploit.… »), en ordre ordinal.</summary>
        public IReadOnlyList<string> Exploits { get; }

        /// <summary>Livres lus (« book.… »), en ordre ordinal.</summary>
        public IReadOnlyList<string> Books { get; }

        /// <summary>Trophées de boss remis au personnage (« trophy.… »), en ordre ordinal.</summary>
        public IReadOnlyList<string> Trophies { get; }

        /// <summary>Titre des collections affiché sous le nom (« title.… »), ou null.</summary>
        public string? Shown { get; }

        public bool IsEmpty => Bestiary.Count == 0 && Exploits.Count == 0 && Books.Count == 0 && Trophies.Count == 0 && Shown is null;

        public SavedCollections(IEnumerable<KeyValuePair<string, long>>? bestiary = null, IEnumerable<string>? exploits = null,
            IEnumerable<string>? books = null, IEnumerable<string>? trophies = null, string? shown = null)
        {
            var beasts = new SortedDictionary<string, long>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, long> e in bestiary ?? Array.Empty<KeyValuePair<string, long>>())
            {
                if (!IsId(e.Key, "species")) throw new ArgumentException($"Espèce « {e.Key} » hors du format des sauvegardes.", nameof(bestiary));
                if (e.Value < 1 || e.Value > MaxWins) throw new ArgumentOutOfRangeException(nameof(bestiary), e.Value, $"Victoires hors de [1, {MaxWins}].");
                if (beasts.ContainsKey(e.Key)) throw new ArgumentException($"Espèce « {e.Key} » en double.", nameof(bestiary));
                beasts[e.Key] = e.Value;
            }
            if (beasts.Count > MaxSpecies) throw new ArgumentException($"{beasts.Count} espèces, au plus {MaxSpecies}.", nameof(bestiary));
            Bestiary = new System.Collections.ObjectModel.ReadOnlyDictionary<string, long>(new Dictionary<string, long>(beasts, StringComparer.Ordinal));
            Exploits = Canonical(exploits, "exploit", MaxExploits, nameof(exploits));
            Books = Canonical(books, "book", MaxBooks, nameof(books));
            Trophies = Canonical(trophies, "trophy", MaxTrophies, nameof(trophies));
            if (shown != null && !IsId(shown, "title")) throw new ArgumentException($"Titre « {shown} » hors du format des sauvegardes.", nameof(shown));
            Shown = shown;
        }

        private static IReadOnlyList<string> Canonical(IEnumerable<string>? ids, string prefix, int max, string name)
        {
            var list = (ids ?? Array.Empty<string>()).ToList();
            foreach (string id in list)
                if (!IsId(id, prefix)) throw new ArgumentException($"Identifiant « {id} » hors du format des sauvegardes (« {prefix}.… »).", name);
            var sorted = list.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (sorted.Count != list.Count) throw new ArgumentException("Identifiant en double.", name);
            if (sorted.Count > max) throw new ArgumentException($"{sorted.Count} entrées, au plus {max}.", name);
            return sorted.AsReadOnly();
        }

        /// <summary>Victoires sur l'espèce <paramref name="species"/> (0 : jamais vaincue).</summary>
        public long WinsOf(string species) => species != null && Bestiary.TryGetValue(species, out long n) ? n : 0;

        /// <summary>Même état, une victoire de plus sur <paramref name="species"/> (arrêtée au plafond).</summary>
        public SavedCollections WithWin(string species) =>
            new SavedCollections(Bestiary.Where(e => e.Key != species)
                .Append(new KeyValuePair<string, long>(species, Math.Min(MaxWins, WinsOf(species) + 1))), Exploits, Books, Trophies, Shown);

        /// <summary>Même état, le haut fait <paramref name="exploit"/> obtenu (sans effet s'il l'était déjà).</summary>
        public SavedCollections WithExploit(string exploit) =>
            Exploits.Contains(exploit) ? this : new SavedCollections(Bestiary, Exploits.Append(exploit), Books, Trophies, Shown);

        /// <summary>Même état, le livre <paramref name="book"/> rangé dans la bibliothèque (sans effet s'il l'était déjà).</summary>
        public SavedCollections WithBook(string book) =>
            Books.Contains(book) ? this : new SavedCollections(Bestiary, Exploits, Books.Append(book), Trophies, Shown);

        /// <summary>Même état, le trophée <paramref name="trophy"/> remis (sans effet s'il l'était déjà).</summary>
        public SavedCollections WithTrophy(string trophy) =>
            Trophies.Contains(trophy) ? this : new SavedCollections(Bestiary, Exploits, Books, Trophies.Append(trophy), Shown);

        /// <summary>Même état avec un autre titre affiché (null : aucun).</summary>
        public SavedCollections WithShown(string? title) => new SavedCollections(Bestiary, Exploits, Books, Trophies, title);

        /// <summary>
        /// Même état sans les entrées que <paramref name="keep"/> refuse (entrée inconnue du catalogue actuel) ; un titre affiché refusé est
        /// effacé. Rend <c>this</c> si rien ne change.
        /// </summary>
        public SavedCollections Filtered(Func<string, bool> keep)
        {
            if (keep is null) throw new ArgumentNullException(nameof(keep));
            var bestiary = Bestiary.Where(e => keep(e.Key)).ToList();
            var exploits = Exploits.Where(keep).ToList();
            var books = Books.Where(keep).ToList();
            var trophies = Trophies.Where(keep).ToList();
            string? shown = Shown != null && keep(Shown) ? Shown : null;
            if (bestiary.Count == Bestiary.Count && exploits.Count == Exploits.Count && books.Count == Books.Count && trophies.Count == Trophies.Count
                && shown == Shown) return this;
            return new SavedCollections(bestiary, exploits, books, trophies, shown);
        }
    }
}
