using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Collections;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.17 : un haut fait tel que le livre des exploits le montre (textes déjà traduits).</summary>
    public sealed class ExploitEntry
    {
        public string Id { get; }
        public string Category { get; }
        public string Name { get; }

        /// <summary>Ce qu'il faut faire ; pour un haut fait caché pas encore obtenu, son indice flou.</summary>
        public string Text { get; }
        public int Points { get; }
        public bool Done { get; }
        public bool Hidden { get; }

        /// <summary>Avancement « 37 / 100 » d'un haut fait mesuré pas encore obtenu, sinon null.</summary>
        public string? Progress { get; }
        public double Fraction { get; }

        /// <summary>Récompense (titre, apparence), ou null.</summary>
        public string? Reward { get; }

        internal ExploitEntry(string id, string category, string name, string text, int points, bool done, bool hidden, string? progress, double fraction, string? reward)
        {
            Id = id;
            Category = category;
            Name = name;
            Text = text;
            Points = points;
            Done = done;
            Hidden = hidden;
            Progress = progress;
            Fraction = fraction;
            Reward = reward;
        }
    }

    /// <summary>V3.17 : une fiche du bestiaire telle que l'écran la montre (espèce jamais vaincue : « ??? »).</summary>
    public sealed class SpeciesEntry
    {
        public string Id { get; }
        public bool Known { get; }
        public string Name { get; }
        public string Group { get; }
        public long Wins { get; }

        /// <summary>Palier atteint (0 à 3).</summary>
        public int Tier { get; }
        public string Habitat { get; }
        public string Lore { get; }
        public string Weakness { get; }
        public string Loot { get; }
        public string Bonus { get; }

        internal SpeciesEntry(string id, bool known, string name, string group, long wins, int tier, string habitat, string lore, string weakness, string loot, string bonus)
        {
            Id = id;
            Known = known;
            Name = name;
            Group = group;
            Wins = wins;
            Tier = tier;
            Habitat = habitat;
            Lore = lore;
            Weakness = weakness;
            Loot = loot;
            Bonus = bonus;
        }
    }

    /// <summary>V3.17 : un livre de la bibliothèque (pas encore lu : son titre seulement, s'il est connu).</summary>
    public sealed class BookEntry
    {
        public string Id { get; }
        public string Item { get; }
        public bool Read { get; }
        public string Title { get; }
        public string Author { get; }
        public string Category { get; }
        public IReadOnlyList<string> Pages { get; }

        internal BookEntry(string id, string item, bool read, string title, string author, string category, IReadOnlyList<string> pages)
        {
            Id = id;
            Item = item;
            Read = read;
            Title = title;
            Author = author;
            Category = category;
            Pages = pages;
        }
    }

    /// <summary>V3.17 : un trophée de boss (remis ou non).</summary>
    public sealed class TrophyEntry
    {
        public string Id { get; }
        public string Name { get; }
        public bool Won { get; }

        internal TrophyEntry(string id, string name, bool won)
        {
            Id = id;
            Name = name;
            Won = won;
        }
    }

    /// <summary>
    /// V3.17 (chantier « Collections » des Vallons) : le catalogue des collections dans l'aventure, les écrans (livre des exploits, bestiaire,
    /// titres, bibliothèque, trophées), les actions (lire un livre, porter ou ôter un sac) et les annonces (notifications). Tout passe par
    /// <see cref="WorldSession"/> : un refus ne change rien et sa raison s'affiche dans les messages du jeu.
    /// </summary>
    public sealed partial class AdventureSession
    {
        private CollectionsBook? _collectionsBook;

        /// <summary>Hauts faits annoncés depuis l'ouverture de l'aventure (la fanfare de l'interface suit ce compteur). Affichage seulement.</summary>
        public int ExploitsAnnounced { get; private set; }

        /// <summary>Le dernier haut fait annoncé, pour le bandeau de l'interface (vide avant le premier).</summary>
        public string LastExploit { get; private set; } = "";

        /// <summary>Le catalogue des collections en jeu, ou null (données d'essai réduites).</summary>
        public CollectionsBook? Collections => _collectionsBook;

        /// <summary>Met le catalogue des collections dans l'aventure (et dans la session en cours).</summary>
        internal void UseCollectionsBook(CollectionsBook? book)
        {
            _collectionsBook = book;
            World?.UseCollections(book);
        }

        /// <summary>Annonces des collections de la session en cours, traduites dans les messages du jeu.</summary>
        private void CollectionMessages(WorldSession world)
        {
            IReadOnlyList<CollectionEvent> events = world.DrainCollectionEvents();
            if (events.Count == 0 || !(world.CollectionsBook is CollectionsBook book)) return;
            _dirty = true;
            foreach (CollectionEvent e in events)
                switch (e.Kind)
                {
                    case CollectionEventKind.SpeciesDiscovered:
                        Say("text.ui.collections.species_new", SpeciesName(book, e.Id));
                        break;
                    case CollectionEventKind.SpeciesTier:
                        int permille = book.BonusPermille[(int)e.Value - 1];
                        if (e.Value == 1) Say("text.ui.collections.tier1", SpeciesName(book, e.Id), book.ThresholdsOf(e.Id)[0]);
                        else Say(e.Value >= book.ThresholdsOf(e.Id).Count ? "text.ui.collections.tier3" : "text.ui.collections.tier2", SpeciesName(book, e.Id), Percent(permille));
                        break;
                    case CollectionEventKind.ExploitUnlocked:
                        ExploitsAnnounced++;
                        LastExploit = book.ExploitById(e.Id) is Exploit x ? Text(x.Name) : e.Id;
                        Say("text.ui.collections.exploit", LastExploit, e.Value);
                        if (e.Extra != null) Say("text.ui.v3249.collections.piece", ItemName(e.Extra));   // V3.24.9 : le meuble du haut fait est dans le sac
                        break;
                    case CollectionEventKind.PointTier:
                        Say("text.ui.collections.tier_points", e.Value);
                        break;
                    case CollectionEventKind.TitleEarned:
                        Say("text.ui.collections.title", CollectionName(book.Title(e.Id), e.Id));
                        break;
                    case CollectionEventKind.LookEarned:
                        Say("text.ui.collections.look", CollectionName(book.Look(e.Id), e.Id));
                        break;
                    case CollectionEventKind.TrophyGiven:
                        string trophy = book.TrophyById(e.Id) is Trophy t ? Text(t.Name) : e.Id;
                        Say(e.Extra != null ? "text.ui.collections.trophy" : "text.ui.collections.trophy_owned", trophy);
                        break;
                    case CollectionEventKind.TrophyWaiting:
                        Say("text.ui.collections.trophy_waiting");
                        break;
                    case CollectionEventKind.ExploitPieceWaiting:
                        Say("text.ui.v3249.collections.piece_waiting");   // V3.24.9
                        break;
                    case CollectionEventKind.BookRead:
                        Say("text.ui.collections.book_read", book.BookById(e.Id) is ReadableBook b ? Text(b.Title) : e.Id);
                        break;
                }
        }

        private string SpeciesName(CollectionsBook book, string id) => book.SpeciesById(id) is Species s ? Text(s.Name) : id;

        private string CollectionName(CollectionName? name, string id) => name != null ? Text(name.Name) : id;

        private static string Percent(int permille) => (permille / 10.0).ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Nom traduit d'un titre des collections, ou null si ce n'en est pas un.</summary>
        private string? CollectionTitleName(string id) => _collectionsBook?.Title(id) is CollectionName c ? Text(c.Name) : null;

        // --- Livre des exploits ---------------------------------------------------------------------------------------------------

        /// <summary>Score, hauts faits obtenus et total, prochain palier (null : tous atteints).</summary>
        public (int Points, int Done, int Total, int? NextTier) ExploitScore()
        {
            if (!(_collectionsBook is CollectionsBook book)) return (0, 0, 0, null);
            int points = World.ExploitPoints;
            PointTier? next = book.Tiers.FirstOrDefault(t => t.Points > points);
            return (points, book.Exploits.Count(e => World.CollectionsState.Exploits.Contains(e.Id)), book.Exploits.Count, next?.Points);
        }

        /// <summary>Hauts faits, dans l'ordre du catalogue (thème donné, ou tous) ; un caché pas encore obtenu garde son nom secret.</summary>
        public IReadOnlyList<ExploitEntry> Exploits(string? category = null)
        {
            if (!(_collectionsBook is CollectionsBook book)) return Array.Empty<ExploitEntry>();
            SavedCollections state = World.CollectionsState;
            var list = new List<ExploitEntry>();
            foreach (Exploit e in book.Exploits)
            {
                if (category != null && e.Category != category) continue;
                bool done = state.Exploits.Contains(e.Id);
                bool secret = e.Hidden && !done;
                string? progress = null;
                double fraction = done ? 1 : 0;
                long target = e.When.AtLeast;
                if (!done && !secret && target > 0)
                {
                    long now = e.When.Metric is CollectionMetric m ? World.Metric(m)
                        : e.When.Species != null ? state.WinsOf(e.When.Species)
                        : e.When.Profession != null && World.Workshop != null ? World.Workshop.Level(e.When.Profession) : 0;
                    now = Math.Max(0, Math.Min(now, target));
                    progress = now.ToString(CultureInfo.InvariantCulture) + " / " + target.ToString(CultureInfo.InvariantCulture);
                    fraction = (double)now / target;
                }
                string? reward = e.Reward is CollectionReward r
                    ? string.Join(" · ", new[] { r.Title != null ? CollectionName(book.Title(r.Title), r.Title) : null, r.Look != null ? CollectionName(book.Look(r.Look), r.Look) : null }
                        .Where(x => x != null)!)
                    : null;
                list.Add(new ExploitEntry(e.Id, Text("text.ui.collections.category." + e.Category), secret ? Text("text.ui.collections.hidden") : Text(e.Name),
                    secret ? Text(e.Hint!) : Text(e.Text), e.Points, done, e.Hidden, progress, fraction, secret ? null : reward));
            }
            return list;
        }

        /// <summary>Apparences débloquées (noms traduits) et places de personnage offertes.</summary>
        public (IReadOnlyList<string> Looks, int Slots) CollectionRewards() =>
            _collectionsBook is CollectionsBook book
                ? (World.CollectionLooks.Select(id => CollectionName(book.Look(id), id)).ToList(), World.CharacterSlotsEarned)
                : ((IReadOnlyList<string>)Array.Empty<string>(), 0);

        // --- Bestiaire --------------------------------------------------------------------------------------------------------------

        /// <summary>Fiches du bestiaire, dans l'ordre du catalogue ; ce qui n'est pas encore révélé reste caché.</summary>
        public IReadOnlyList<SpeciesEntry> Bestiary()
        {
            if (!(_collectionsBook is CollectionsBook book)) return Array.Empty<SpeciesEntry>();
            SavedCollections state = World.CollectionsState;
            var list = new List<SpeciesEntry>();
            foreach (Species s in book.Species)
            {
                long wins = state.WinsOf(s.Id);
                string group = Text("text.v317.groupe." + s.Group);
                if (wins == 0)
                {
                    list.Add(new SpeciesEntry(s.Id, false, Text("text.ui.collections.unknown_species"), group, 0, 0, "", "", "", "", ""));
                    continue;
                }
                IReadOnlyList<int> steps = book.ThresholdsOf(s);   // V3.22 : paliers propres d'une rare nommée
                int tier = book.TierOf(s, wins);
                string weakness = tier >= 1 ? Text(s.Weakness) : Format("text.ui.collections.weakness_hidden", steps[0]);
                string loot = tier >= 2 || steps.Count < 2
                    ? (s.Loot.Count == 0 ? Text("text.ui.collections.loot_none") : Format("text.ui.collections.loot", string.Join(", ", s.Loot.Select(ItemName))))
                    : Format("text.ui.collections.loot_hidden", steps[1]);
                int permille = book.BonusFor(s.Id, wins);
                string bonus = (permille > 0 ? Format("text.ui.collections.bonus", Percent(permille)) + " " : "")
                    + (tier < steps.Count ? Format("text.ui.collections.bonus_next", steps[tier]) : "");
                list.Add(new SpeciesEntry(s.Id, true, Text(s.Name), group, wins, tier, Text(s.Habitat), Text(s.Lore), weakness, loot, bonus.Trim()));
            }
            return list;
        }

        // --- Titres -----------------------------------------------------------------------------------------------------------------

        /// <summary>Tous les titres gagnés (guilde, « As des Trois Feux », fêtes, collections), le titre affiché marqué.</summary>
        public IReadOnlyList<TitleEntry> AllTitles()
        {
            var list = new List<TitleEntry>(GuildCard().Titles);
            string? active = World.ActiveTitle;
            foreach (string id in World.CollectionTitles)
                if (list.All(t => t.Id != id)) list.Add(new TitleEntry(id, CollectionTitleName(id) ?? id, active == id));
            return list;
        }

        // --- Bibliothèque -----------------------------------------------------------------------------------------------------------

        /// <summary>Livres des Vallons, dans l'ordre du catalogue ; un livre pas encore lu montre seulement « Pas encore trouvé ».</summary>
        public IReadOnlyList<BookEntry> Library()
        {
            if (!(_collectionsBook is CollectionsBook book)) return Array.Empty<BookEntry>();
            SavedCollections state = World.CollectionsState;
            // Un livre pas encore lu que le personnage a sur lui (sac ou porté) montre son titre ; les autres restent « Pas encore trouvé ».
            bool Owned(string item) => World.Inventory.Count(item) > 0 || World.Inventory.Equipped.Values.Contains(item);
            return book.Books.Select(b => state.Books.Contains(b.Id)
                ? new BookEntry(b.Id, b.Item, true, Text(b.Title), Text(b.Author), Text("text.ui.collections.book_category." + b.Category), b.Pages.Select(Text).ToList())
                : new BookEntry(b.Id, b.Item, false, Owned(b.Item) ? Text(b.Title) : Text("text.ui.collections.not_found"), Owned(b.Item) ? Text(b.Author) : "",
                    Text("text.ui.collections.book_category." + b.Category), Array.Empty<string>()))
                .ToList();
        }

        /// <summary>L'objet <paramref name="item"/> est-il un livre à lire ?</summary>
        public bool IsBook(string item) => _collectionsBook?.BookOfItem(item) != null;

        /// <summary>Lit le livre <paramref name="item"/> de l'inventaire et le range dans la bibliothèque ; un message le dit (ou dit le refus).</summary>
        public CollectionRefusal ReadBook(string item)
        {
            CollectionRefusal refusal = World.ReadBook(item);
            if (refusal != CollectionRefusal.None) Say("text.ui.collections.refus." + refusal.ToString().ToLowerInvariant());
            else
            {
                _dirty = true;
                CollectionMessages(World);
            }
            return refusal;
        }

        // --- Trophées ---------------------------------------------------------------------------------------------------------------

        /// <summary>Trophées des Vallons, dans l'ordre du catalogue.</summary>
        public IReadOnlyList<TrophyEntry> Trophies()
        {
            if (!(_collectionsBook is CollectionsBook book)) return Array.Empty<TrophyEntry>();
            SavedCollections state = World.CollectionsState;
            return book.Trophies.Select(t => new TrophyEntry(t.Id, Text(t.Name), state.Trophies.Contains(t.Id))).ToList();
        }

        // --- Sacs -------------------------------------------------------------------------------------------------------------------

        /// <summary>Le sac de la place <paramref name="place"/> de l'inventaire est porté ; un message le dit (ou dit le refus).</summary>
        public InventoryRefusal EquipBag(int place, int? slot = null)
        {
            string? item = place >= 0 && place < World.Inventory.Stacks.Count ? World.Inventory.Stacks[place].Item : null;
            InventoryRefusal refusal = World.EquipBag(place, slot);
            if (refusal == InventoryRefusal.None && item != null)
            {
                _dirty = true;
                Say("text.ui.bag.equipped", ItemName(item), _items.Item(item).Bag);
            }
            else BagRefused(refusal);
            return refusal;
        }

        /// <summary>Le sac de la place de sacs <paramref name="slot"/> revient dans l'inventaire ; un message le dit (ou dit le refus).</summary>
        public InventoryRefusal UnequipBag(int slot)
        {
            string? item = slot >= 0 && slot < World.Inventory.Bags.Count ? World.Inventory.Bags[slot] : null;
            InventoryRefusal refusal = World.UnequipBag(slot);
            if (refusal == InventoryRefusal.None && item != null)
            {
                _dirty = true;
                Say("text.ui.bag.removed", ItemName(item));
            }
            else BagRefused(refusal);
            return refusal;
        }

        private void BagRefused(InventoryRefusal refusal)
        {
            string key = "text.ui.bag.refus." + refusal.ToString().ToLowerInvariant();
            Say(Texts.Has(key) ? key : "text.ui.bag.refus.other");
        }

        /// <summary>L'objet <paramref name="item"/> est-il un sac ?</summary>
        public bool IsBag(string item) => _items.TryGetItem(item, out ItemDefinition d) && d.Bag > 0;
    }
}
