using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Crafting;
using EdS.Data.Homes;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Domain.Collections;

namespace EdS.Data.Collections
{
    // --- Document tel que lu (kind: "collections", data/v0/world/collections.json) -----------------------------------------------------

    /// <summary>V3.17 : catalogue des collections tel que lu, avant validation (<see cref="CollectionsValidator"/>).</summary>
    public sealed class CollectionsDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public CollectionsData? Data { get; set; }
    }

    public sealed class CollectionsData
    {
        public BestiaryData? Bestiary { get; set; }
        public List<ExploitData?>? Exploits { get; set; }
        public List<PointTierData?>? Tiers { get; set; }
        public List<NamedData?>? Titles { get; set; }
        public List<NamedData?>? Looks { get; set; }
        public List<BookData?>? Books { get; set; }
        public List<TrophyData?>? Trophies { get; set; }
    }

    public sealed class BestiaryData
    {
        public List<int?>? Thresholds { get; set; }
        public List<int?>? BonusPermille { get; set; }
        public List<SpeciesData?>? Species { get; set; }
    }

    public sealed class SpeciesData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Group { get; set; }
        public List<string?>? Creatures { get; set; }
        public string? Habitat { get; set; }
        public string? Lore { get; set; }
        public string? Weakness { get; set; }
        public List<string?>? Loot { get; set; }
        public string? Title { get; set; }

        /// <summary>V3.22 (version 3) : paliers propres à l'espèce (une rare nommée : 1, 3, 10), autant que ceux du bestiaire ; facultatif.</summary>
        public List<int?>? Thresholds { get; set; }
    }

    public sealed class ExploitData
    {
        public string? Id { get; set; }
        public string? Category { get; set; }
        public int? Points { get; set; }
        public bool? Hidden { get; set; }
        public string? Name { get; set; }
        public string? Text { get; set; }
        public string? Hint { get; set; }
        public ConditionData? When { get; set; }
        public RewardData? Reward { get; set; }
    }

    public sealed class ConditionData
    {
        public string? Fact { get; set; }
        public List<string?>? Facts { get; set; }
        public string? Quest { get; set; }
        public List<string?>? Quests { get; set; }
        public string? Metric { get; set; }
        public string? Species { get; set; }
        public string? Profession { get; set; }
        public string? Trophy { get; set; }
        public string? Book { get; set; }
        public long? AtLeast { get; set; }
    }

    public sealed class RewardData
    {
        public string? Title { get; set; }
        public string? Look { get; set; }
        public int? Slots { get; set; }

        /// <summary>V3.24.9 (version 4) : meuble remis une fois avec le haut fait (<c>item.…</c>), d'un haut fait seulement.</summary>
        public string? Piece { get; set; }
    }

    public sealed class PointTierData
    {
        public int? Points { get; set; }
        public RewardData? Reward { get; set; }
    }

    public sealed class NamedData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
    }

    public sealed class BookData
    {
        public string? Id { get; set; }
        public string? Item { get; set; }
        public string? Title { get; set; }
        public string? Author { get; set; }
        public string? Category { get; set; }
        public List<string?>? Pages { get; set; }
    }

    public sealed class TrophyData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Fact { get; set; }
        public string? Item { get; set; }
        public string? Piece { get; set; }
        public string? Title { get; set; }
    }

    // --- Catalogue validé ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// V3.17 : grandeur mesurée sur le personnage pour un haut fait (<see cref="ExploitCondition.Metric"/>). Chacune se lit de l'état gardé
    /// (sauvegarde, registre du monde) : un haut fait s'obtient aussi pour ce qui a été fait avant la V3.17, sauf les victoires par espèce,
    /// comptées depuis la V3.17 seulement.
    /// </summary>
    public enum CollectionMetric
    {
        /// <summary>Niveau du personnage.</summary>
        Level = 0,
        /// <summary>Bourse, en cuivre.</summary>
        Money,
        /// <summary>Victoires sur toutes les espèces du bestiaire.</summary>
        Kills,
        /// <summary>Fiches ouvertes au bestiaire (espèces vaincues au moins une fois).</summary>
        Species,
        /// <summary>Espèces dont les points faibles sont révélés (premier palier).</summary>
        SpeciesRevealed,
        /// <summary>Espèces au dernier palier.</summary>
        SpeciesMastered,
        /// <summary>Part des espèces du catalogue ouvertes au bestiaire, en pour cent.</summary>
        SpeciesPercent,
        /// <summary>Quêtes finies.</summary>
        Quests,
        /// <summary>Quêtes secondaires finies.</summary>
        SideQuests,
        /// <summary>Points sûrs découverts (toutes zones).</summary>
        SafePoints,
        /// <summary>Cases de la région vues (brouillard de la carte levé).</summary>
        Explored,
        /// <summary>Secrets fouillés (coffres et stèles, toutes zones).</summary>
        Secrets,
        /// <summary>Prises de pêche.</summary>
        Fish,
        /// <summary>Espèces de poissons au carnet.</summary>
        FishSpecies,
        /// <summary>Plus grande prise, en cm.</summary>
        FishBest,
        /// <summary>Victoires aux cartes de la taverne.</summary>
        CardWins,
        /// <summary>Titres de fête gagnés.</summary>
        FeastTitles,
        /// <summary>Fabrications tentées.</summary>
        Crafts,
        /// <summary>Lieux reconstruits en entier.</summary>
        Rebuilds,
        /// <summary>Autels purifiés.</summary>
        Altars,
        /// <summary>Maison : 0 sans maison, 1 achetée, puis un de plus par palier d'agrandissement fini.</summary>
        HomeStage,
        /// <summary>Meubles posés dans la maison.</summary>
        HomePieces,
        /// <summary>Compagnons recrutés.</summary>
        Companions,
        /// <summary>Rang de la guilde (1 : G, 2 : F, 3 : E…).</summary>
        GuildRank,
        /// <summary>Contrats de la guilde réussis.</summary>
        GuildContracts,
        /// <summary>Livres lus.</summary>
        Books,
        /// <summary>Part des livres du catalogue lus, en pour cent.</summary>
        BooksPercent,
        /// <summary>Trophées remis.</summary>
        Trophies,
        /// <summary>Part des trophées du catalogue remis, en pour cent.</summary>
        TrophiesPercent,
        /// <summary>Créatures rares déjà vaincues.</summary>
        Hunted,
        /// <summary>Découvertes du journal.</summary>
        Discoveries,
        /// <summary>Sacs portés.</summary>
        Bags,
        /// <summary>Hauts faits obtenus.</summary>
        Exploits,

        /// <summary>V3.19 (version 2) : trésors de l'exploration ouverts (<c>exploration.json</c>).</summary>
        Treasures,
        /// <summary>V3.19 (version 2) : pierres gravées lues.</summary>
        Stones,
        /// <summary>V3.19 (version 2) : cartes au trésor déterrées.</summary>
        TreasureMaps,
        /// <summary>V3.19 (version 2) : énigmes du Seuil résolues.</summary>
        Puzzles,
        /// <summary>V3.19 (version 2) : chasses avec pistage finies.</summary>
        HuntsDone,
        /// <summary>V3.19 (version 2) : découvertes de l'exploration faites, tous genres (le rang d'explorateur).</summary>
        Exploration,

        /// <summary>V3.22 (version 3) : créatures rares nommées vaincues (<c>rares.json</c>, leur fait appris).</summary>
        Rares,
        /// <summary>V3.22 (version 3) : épreuves de l'arène du camp réussies (<c>arena.json</c>).</summary>
        ArenaChallenges,
        /// <summary>V3.22 (version 3) : duels de l'arène du camp réussis (champions vaincus).</summary>
        ArenaDuels,
        /// <summary>V3.22 (version 3) : victoires à l'arène du camp, toutes épreuves.</summary>
        ArenaWins,

        /// <summary>V3.24.9 (version 4) : cartes postales de l'album du mode photo (<c>character.exploration.postcards</c>, V3.24.3).</summary>
        Postcards,

        /// <summary>V3.24.6d (version 5) : échoppes d'artisan au palier maximal de leur métier (<c>stalls.json</c>).</summary>
        MasterStalls,
    }

    /// <summary>V3.17 : condition d'un haut fait (un seul sujet).</summary>
    public sealed class ExploitCondition
    {
        /// <summary>Faits à connaître tous (« fact.… »), vide sinon.</summary>
        public IReadOnlyList<string> Facts { get; }

        /// <summary>Quêtes à finir toutes (« quest.… »), vide sinon.</summary>
        public IReadOnlyList<string> Quests { get; }

        /// <summary>Grandeur mesurée, ou null.</summary>
        public CollectionMetric? Metric { get; }

        /// <summary>Espèce dont il faut <see cref="AtLeast"/> victoires, ou null.</summary>
        public string? Species { get; }

        /// <summary>Métier dont il faut le niveau <see cref="AtLeast"/>, ou null.</summary>
        public string? Profession { get; }

        /// <summary>Trophée à avoir reçu, ou null.</summary>
        public string? Trophy { get; }

        /// <summary>Livre à avoir lu, ou null.</summary>
        public string? Book { get; }

        /// <summary>Seuil d'une grandeur, d'une espèce ou d'un métier (0 sinon).</summary>
        public long AtLeast { get; }

        internal ExploitCondition(IEnumerable<string>? facts, IEnumerable<string>? quests, CollectionMetric? metric, string? species, string? profession,
            string? trophy, string? book, long atLeast)
        {
            Facts = Frozen.ListOrEmpty(facts, nameof(facts));
            Quests = Frozen.ListOrEmpty(quests, nameof(quests));
            Metric = metric;
            Species = species;
            Profession = profession;
            Trophy = trophy;
            Book = book;
            AtLeast = atLeast;
        }
    }

    /// <summary>V3.17 : récompense d'un haut fait ou d'un palier de points : un titre, une apparence, des places de personnage (jamais de puissance).</summary>
    public sealed class CollectionReward
    {
        public string? Title { get; }
        public string? Look { get; }

        /// <summary>Places de personnage offertes (sujet 53) ; gardées pour le choix des personnages, qui viendra.</summary>
        public int Slots { get; }

        /// <summary>
        /// V3.24.9 (version 4) : un meuble de la maison (objet du catalogue) remis une fois avec le haut fait, ou null. Remis en même temps
        /// que le haut fait est inscrit, en entier ou pas du tout : sac plein, le haut fait attend (jamais perdu, jamais en double).
        /// </summary>
        public string? Piece { get; }

        internal CollectionReward(string? title, string? look, int slots, string? piece = null)
        {
            Title = title;
            Look = look;
            Slots = slots;
            Piece = piece;
        }
    }

    /// <summary>V3.17 : une espèce du bestiaire (fiche) et les créatures qui en sont (identifiants des scénarios sans leur numéro).</summary>
    public sealed class Species
    {
        public string Id { get; }
        public string Name { get; }
        public string Group { get; }
        public IReadOnlyList<string> Creatures { get; }
        public string Habitat { get; }
        public string Lore { get; }
        public string Weakness { get; }
        public IReadOnlyList<string> Loot { get; }

        /// <summary>Titre gagné au dernier palier (« Fléau des loups »), ou null.</summary>
        public string? Title { get; }

        /// <summary>V3.22 (version 3) : paliers propres à l'espèce, ou null (ceux du bestiaire).</summary>
        public IReadOnlyList<int>? Thresholds { get; }

        internal Species(string id, string name, string group, IEnumerable<string> creatures, string habitat, string lore, string weakness,
            IEnumerable<string> loot, string? title, IEnumerable<int>? thresholds = null)
        {
            Thresholds = thresholds is null ? null : Frozen.List(thresholds, nameof(thresholds));
            Id = id;
            Name = name;
            Group = group;
            Creatures = Frozen.List(creatures, nameof(creatures));
            Habitat = habitat;
            Lore = lore;
            Weakness = weakness;
            Loot = Frozen.List(loot, nameof(loot));
            Title = title;
        }
    }

    /// <summary>V3.17 : un haut fait (sujet 53) : thème, points (5, 10, 25 ou 50), caché ou non, textes, condition, récompense facultative.</summary>
    public sealed class Exploit
    {
        public string Id { get; }
        public string Category { get; }
        public int Points { get; }
        public bool Hidden { get; }
        public string Name { get; }
        public string Text { get; }

        /// <summary>Indice flou d'un haut fait caché (montré à la place de son texte tant qu'il n'est pas obtenu), ou null.</summary>
        public string? Hint { get; }

        public ExploitCondition When { get; }
        public CollectionReward? Reward { get; }

        internal Exploit(string id, string category, int points, bool hidden, string name, string text, string? hint, ExploitCondition when, CollectionReward? reward)
        {
            Id = id;
            Category = category;
            Points = points;
            Hidden = hidden;
            Name = name;
            Text = text;
            Hint = hint;
            When = when;
            Reward = reward;
        }
    }

    /// <summary>V3.17 : palier de points des hauts faits (sujet 53 : un palier tous les 500 points) et sa récompense.</summary>
    public sealed class PointTier
    {
        public int Points { get; }
        public CollectionReward Reward { get; }

        internal PointTier(int points, CollectionReward reward)
        {
            Points = points;
            Reward = reward;
        }
    }

    /// <summary>V3.17 : un titre ou une apparence des collections : identifiant et clé de son nom.</summary>
    public sealed class CollectionName
    {
        public string Id { get; }
        public string Name { get; }

        internal CollectionName(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    /// <summary>V3.17 : un livre à lire : l'objet qu'on trouve, son titre, son auteur, sa sorte et ses pages (clés de texte).</summary>
    public sealed class ReadableBook
    {
        public string Id { get; }
        public string Item { get; }
        public string Title { get; }
        public string Author { get; }
        public string Category { get; }
        public IReadOnlyList<string> Pages { get; }

        internal ReadableBook(string id, string item, string title, string author, string category, IEnumerable<string> pages)
        {
            Id = id;
            Item = item;
            Title = title;
            Author = author;
            Category = category;
            Pages = Frozen.List(pages, nameof(pages));
        }
    }

    /// <summary>
    /// V3.17 : un trophée de boss : gagné quand le fait de sa victoire est connu (<see cref="Fact"/>) ou quand son objet est possédé
    /// (<see cref="Item"/>, le Grand Solitaire) ; la pièce à exposer (<see cref="Piece"/>, un meuble de la maison) est alors remise une fois.
    /// </summary>
    public sealed class Trophy
    {
        public string Id { get; }
        public string Name { get; }
        public string? Fact { get; }
        public string? Item { get; }
        public string Piece { get; }
        public string? Title { get; }

        internal Trophy(string id, string name, string? fact, string? item, string piece, string? title)
        {
            Id = id;
            Name = name;
            Fact = fact;
            Item = item;
            Piece = piece;
            Title = title;
        }
    }

    /// <summary>
    /// V3.17 (chantier « Collections » des Vallons) : le catalogue validé : bestiaire (paliers de victoires 10, 100, 1 000 ; petit bonus
    /// borné), hauts faits à points (dont des cachés) et paliers de points, titres, apparences, livres à lire, trophées de boss. Immuable.
    /// </summary>
    public sealed class CollectionsBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }

        /// <summary>Victoires des paliers du bestiaire, croissantes (10, 100, 1 000 : points faibles, butin, maîtrise).</summary>
        public IReadOnlyList<int> Thresholds { get; }

        /// <summary>Bonus contre l'espèce atteint à chaque palier, en pour mille, croissant, au plus <see cref="CollectionsValidator.MaxBonusPermille"/>.</summary>
        public IReadOnlyList<int> BonusPermille { get; }

        public IReadOnlyList<Species> Species { get; }
        public IReadOnlyList<Exploit> Exploits { get; }
        public IReadOnlyList<PointTier> Tiers { get; }
        public IReadOnlyList<CollectionName> Titles { get; }
        public IReadOnlyList<CollectionName> Looks { get; }
        public IReadOnlyList<ReadableBook> Books { get; }
        public IReadOnlyList<Trophy> Trophies { get; }

        private readonly Dictionary<string, Species> _byCreature;
        private readonly HashSet<string> _ids;

        internal CollectionsBook(int schemaVersion, string contentVersion, IEnumerable<int> thresholds, IEnumerable<int> bonus, IEnumerable<Species> species,
            IEnumerable<Exploit> exploits, IEnumerable<PointTier> tiers, IEnumerable<CollectionName> titles, IEnumerable<CollectionName> looks,
            IEnumerable<ReadableBook> books, IEnumerable<Trophy> trophies)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Thresholds = Frozen.List(thresholds, nameof(thresholds));
            BonusPermille = Frozen.List(bonus, nameof(bonus));
            Species = Frozen.List(species, nameof(species));
            Exploits = Frozen.List(exploits, nameof(exploits));
            Tiers = Frozen.List(tiers, nameof(tiers));
            Titles = Frozen.List(titles, nameof(titles));
            Looks = Frozen.List(looks, nameof(looks));
            Books = Frozen.List(books, nameof(books));
            Trophies = Frozen.List(trophies, nameof(trophies));
            _byCreature = new Dictionary<string, Species>(StringComparer.Ordinal);
            foreach (Species s in Species) foreach (string c in s.Creatures) _byCreature[c] = s;
            _ids = new HashSet<string>(Species.Select(s => s.Id).Concat(Exploits.Select(e => e.Id)).Concat(Books.Select(b => b.Id))
                .Concat(Trophies.Select(t => t.Id)).Concat(Titles.Select(t => t.Id)), StringComparer.Ordinal);
        }

        /// <summary>
        /// Espèce de la créature <paramref name="creature"/> (identifiant d'un combattant, d'une population ou d'un modèle d'événement : sa vie
        /// suivante « _v2 » et son numéro final sont ôtés), ou null (pas au bestiaire : chef, boss, allié).
        /// </summary>
        public Species? SpeciesOf(string? creature)
        {
            if (string.IsNullOrEmpty(creature)) return null;
            string id = creature!;
            int life = id.LastIndexOf("_v", StringComparison.Ordinal);
            if (life > 0 && life + 2 < id.Length && id.Substring(life + 2).All(char.IsDigit)) id = id.Substring(0, life);
            id = id.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            return _byCreature.TryGetValue(id, out Species s) ? s : null;
        }

        /// <summary>L'identifiant (espèce, haut fait, livre, trophée, titre) est-il au catalogue ?</summary>
        public bool Knows(string id) => id != null && _ids.Contains(id);

        public Species? SpeciesById(string id) => Species.FirstOrDefault(s => s.Id == id);
        public Exploit? ExploitById(string id) => Exploits.FirstOrDefault(e => e.Id == id);
        public ReadableBook? BookById(string id) => Books.FirstOrDefault(b => b.Id == id);
        public ReadableBook? BookOfItem(string item) => Books.FirstOrDefault(b => b.Item == item);
        public Trophy? TrophyById(string id) => Trophies.FirstOrDefault(t => t.Id == id);
        public CollectionName? Title(string id) => Titles.FirstOrDefault(t => t.Id == id);
        public CollectionName? Look(string id) => Looks.FirstOrDefault(t => t.Id == id);

        /// <summary>Palier atteint avec <paramref name="wins"/> victoires (0 : aucun ; 1 : points faibles ; 2 : butin ; 3 : maîtrise).</summary>
        public int TierOf(long wins)
        {
            int tier = 0;
            while (tier < Thresholds.Count && wins >= Thresholds[tier]) tier++;
            return tier;
        }

        /// <summary>Bonus contre l'espèce, en pour mille, avec <paramref name="wins"/> victoires (0 sous le premier palier).</summary>
        public int BonusFor(long wins)
        {
            int tier = TierOf(wins);
            return tier == 0 ? 0 : BonusPermille[tier - 1];
        }

        /// <summary>V3.22 : paliers de l'espèce <paramref name="species"/> (les siens, ou ceux du bestiaire).</summary>
        public IReadOnlyList<int> ThresholdsOf(Species? species) => species?.Thresholds ?? Thresholds;

        /// <summary>V3.22 : paliers de l'espèce d'identifiant <paramref name="species"/> (inconnue : ceux du bestiaire).</summary>
        public IReadOnlyList<int> ThresholdsOf(string species) => ThresholdsOf(SpeciesById(species));

        /// <summary>V3.22 : palier atteint avec <paramref name="wins"/> victoires sur l'espèce <paramref name="species"/> (ses paliers propres).</summary>
        public int TierOf(Species? species, long wins)
        {
            IReadOnlyList<int> t = ThresholdsOf(species);
            int tier = 0;
            while (tier < t.Count && wins >= t[tier]) tier++;
            return tier;
        }

        public int TierOf(string species, long wins) => TierOf(SpeciesById(species), wins);

        /// <summary>V3.22 : bonus contre l'espèce <paramref name="species"/>, en pour mille, avec ses paliers propres.</summary>
        public int BonusFor(string species, long wins)
        {
            int tier = TierOf(species, wins);
            return tier == 0 ? 0 : BonusPermille[tier - 1];
        }
    }

    public sealed class CollectionsLoadResult
    {
        public ValidationReport Report { get; }
        public CollectionsBook? Book { get; }

        internal CollectionsLoadResult(ValidationReport report, CollectionsBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// V3.17 : validateur unique du catalogue des collections (<c>kind: "collections"</c>), contre les textes, le catalogue d'objets,
    /// l'histoire (quêtes) et les métiers (facultatifs). Erreurs avec leur chemin précis.
    /// </summary>
    public static class CollectionsValidator
    {
        public const string Kind = "collections";

        /// <summary>
        /// Version 1 (V3.17) : <c>bestiary</c> (<c>thresholds</c>, <c>bonusPermille</c>, <c>species[]</c>), <c>exploits[]</c>, <c>tiers[]</c>,
        /// <c>titles[]</c>, <c>looks[]</c>, <c>books[]</c>, <c>trophies[]</c>. Version 2 (V3.19) : même forme, et les grandeurs de
        /// l'exploration récompensée (<c>treasures</c>, <c>stones</c>, <c>treasureMaps</c>, <c>puzzles</c>, <c>huntsDone</c>, <c>exploration</c>)
        /// pour les hauts faits ; la version 1 est encore lue, sans elles.
        /// </summary>
        /// <remarks>Version 3 (V3.22) : <c>thresholds</c> facultatif sur une espèce (ses paliers propres, autant que ceux du bestiaire,
        /// strictement croissants) et les grandeurs des rares nommées et de l'arène (<c>rares</c>, <c>arenaChallenges</c>, <c>arenaDuels</c>,
        /// <c>arenaWins</c>) ; les versions 1 et 2 sont encore lues, sans eux.</remarks>
        /// <remarks>Version 4 (V3.24.9) : la grandeur <c>postcards</c> (cartes postales de l'album) et <c>piece</c> dans la récompense d'un haut
        /// fait (un meuble remis une fois) ; les versions 1 à 3 sont encore lues, sans eux.</remarks>
        /// <remarks>Version 5 (V3.24.6d) : la grandeur <c>masterStalls</c> (échoppes d'artisan au palier maximal de leur métier, titre « Maître
        /// artisan des Vallons ») ; les versions 1 à 4 sont encore lues, sans elle.</remarks>
        public const int CurrentSchemaVersion = 5;

        /// <summary>V3.24.6d : version de la grandeur <c>masterStalls</c>.</summary>
        public const int MasterStallsSince = 5;

        /// <summary>V3.24.9 : version de la grandeur <c>postcards</c> et du meuble d'une récompense.</summary>
        public const int PostcardsSince = 4;

        /// <summary>V3.19 : version où les grandeurs de l'exploration entrent dans les conditions des hauts faits.</summary>
        public const int ExplorationMetricsSince = 2;

        /// <summary>V3.22 : version des paliers propres d'une espèce et des grandeurs des rares et de l'arène.</summary>
        public const int ArenaMetricsSince = 3;

        /// <summary>Bonus contre une espèce au plus : 10 % (un « petit bonus », sujet 4 ; les valeurs livrées sont plus basses).</summary>
        public const int MaxBonusPermille = 100;

        /// <summary>Points admis pour un haut fait (sujet 53 : 5, 10, 25 ou 50 selon la difficulté).</summary>
        public static readonly IReadOnlyList<int> Points = Array.AsReadOnly(new[] { 5, 10, 25, 50 });

        public const int MaxSpecies = SavedCollections.MaxSpecies, MaxExploits = SavedCollections.MaxExploits, MaxBooks = SavedCollections.MaxBooks,
            MaxTrophies = SavedCollections.MaxTrophies, MaxTitles = 1024, MaxLooks = 1024, MaxTiers = 64, MaxCreatures = 64, MaxLoot = 32,
            MaxPages = 64, MaxConditionIds = 16, MaxSlots = 4;

        /// <summary>Thèmes des hauts faits (sujet 53).</summary>
        public static readonly IReadOnlyList<string> Categories = Array.AsReadOnly(new[]
        {
            "exploration", "combat", "bestiaire", "quetes", "donjons", "envers", "secrets", "metiers", "peche", "cuisine", "cartes", "fetes",
            "maison", "guilde", "collections",
        });

        /// <summary>Sortes de livres.</summary>
        public static readonly IReadOnlyList<string> BookCategories = Array.AsReadOnly(new[] { "orsedia", "rupture", "vallons", "conte" });

        private static readonly Dictionary<string, CollectionMetric> Metrics = Enum.GetValues(typeof(CollectionMetric)).Cast<CollectionMetric>()
            .ToDictionary(m => char.ToLowerInvariant(m.ToString()[0]) + m.ToString().Substring(1), m => m, StringComparer.Ordinal);

        /// <summary>Nom d'une grandeur dans les données (« speciesPercent »).</summary>
        public static string MetricName(CollectionMetric metric) => Metrics.First(m => m.Value == metric).Key;

        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex Local = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex FactId = new Regex(@"^fact(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex QuestId = new Regex(@"^quest(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static CollectionsLoadResult Validate(CollectionsDocument document, TextCatalog texts, ItemCatalog items, StoryBook? story = null,
            CraftingBook? crafting = null, ValidationReport? report = null, HomeBook? home = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (texts is null) throw new ArgumentNullException(nameof(texts));
            if (items is null) throw new ArgumentNullException(nameof(items));
            var r = report ?? new ValidationReport();
            int version = document.SchemaVersion >= 1 && document.SchemaVersion < CurrentSchemaVersion ? document.SchemaVersion.Value : CurrentSchemaVersion;   // V3.19, V3.22, V3.24.9 : les versions 1 à 3 sont encore lues
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new CollectionsLoadResult(r, null);
            if (!(document.Data is CollectionsData d)) { Missing(r, "$.data", "bestiaire, hauts faits, paliers, titres, apparences, livres, trophées"); return new CollectionsLoadResult(r, null); }
            var v = new Pass(r, texts, items, story, crafting) { Version = version, Home = home };

            // Titres et apparences d'abord : tout le reste y renvoie.
            List<CollectionName> titles = v.Names(d.Titles, "$.data.titles", "title", MaxTitles);
            List<CollectionName> looks = v.Names(d.Looks, "$.data.looks", "look", MaxLooks);
            v.TitleIds = new HashSet<string>(titles.Select(t => t.Id), StringComparer.Ordinal);
            v.LookIds = new HashSet<string>(looks.Select(t => t.Id), StringComparer.Ordinal);

            var thresholds = new List<int>();
            var bonus = new List<int>();
            var species = new List<Species>();
            if (d.Bestiary is null) Missing(r, "$.data.bestiary", "paliers, bonus et espèces");
            else v.Bestiary(d.Bestiary, thresholds, bonus, species);

            List<ReadableBook> books = v.Books(d.Books);
            List<Trophy> trophies = v.Trophies(d.Trophies);
            v.SpeciesIds = new HashSet<string>(species.Select(s => s.Id), StringComparer.Ordinal);
            v.BookIds = new HashSet<string>(books.Select(b => b.Id), StringComparer.Ordinal);
            v.TrophyIds = new HashSet<string>(trophies.Select(t => t.Id), StringComparer.Ordinal);
            List<Exploit> exploits = v.Exploits(d.Exploits);
            List<PointTier> tiers = v.Tiers(d.Tiers);

            // Un titre ou une apparence au catalogue est gagnable par au moins une voie (sinon il n'aurait aucun sens).
            var earnable = new HashSet<string>(species.Where(s => s.Title != null).Select(s => s.Title!)
                .Concat(trophies.Where(t => t.Title != null).Select(t => t.Title!))
                .Concat(exploits.Where(e => e.Reward?.Title != null).Select(e => e.Reward!.Title!))
                .Concat(tiers.Where(t => t.Reward.Title != null).Select(t => t.Reward.Title!))
                .Concat(exploits.Where(e => e.Reward?.Look != null).Select(e => e.Reward!.Look!))
                .Concat(tiers.Where(t => t.Reward.Look != null).Select(t => t.Reward.Look!)), StringComparer.Ordinal);
            for (int i = 0; i < titles.Count; i++)
                if (!earnable.Contains(titles[i].Id)) r.Add($"$.data.titles[{i}]", ValidationCode.InvalidValue, $"titre « {titles[i].Id} » que rien ne donne.");
            for (int i = 0; i < looks.Count; i++)
                if (!earnable.Contains(looks[i].Id)) r.Add($"$.data.looks[{i}]", ValidationCode.InvalidValue, $"apparence « {looks[i].Id} » que rien ne donne.");

            if (!r.IsValid || document.ContentVersion is null) return new CollectionsLoadResult(r, null);
            return new CollectionsLoadResult(r, new CollectionsBook(document.SchemaVersion!.Value, document.ContentVersion, thresholds, bonus, species,
                exploits, tiers, titles, looks, books, trophies));
        }

        private static void Missing(ValidationReport r, string path, string what) => r.Add(path, ValidationCode.MissingField, $"champ obligatoire absent : {what}.");

        /// <summary>Une passe de validation (catalogues de référence et identifiants déjà validés).</summary>
        private sealed class Pass
        {
            private readonly ValidationReport _r;
            private readonly TextCatalog _texts;
            private readonly ItemCatalog _items;
            private readonly StoryBook? _story;
            private readonly CraftingBook? _crafting;
            public HashSet<string> TitleIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> LookIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> SpeciesIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> BookIds = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> TrophyIds = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>Version du document lu (les grandeurs de l'exploration demandent la version 2).</summary>
            public int Version { get; set; } = CurrentSchemaVersion;

            /// <summary>V3.24.9 : catalogue de la maison, quand on le donne : le meuble remis par un haut fait doit y être (<c>furniture[].item</c>).</summary>
            public HomeBook? Home { get; set; }

            private readonly HashSet<string> _rewardPieces = new HashSet<string>(StringComparer.Ordinal);

            public Pass(ValidationReport r, TextCatalog texts, ItemCatalog items, StoryBook? story, CraftingBook? crafting)
            {
                _r = r;
                _texts = texts;
                _items = items;
                _story = story;
                _crafting = crafting;
            }

            private bool Text(string? key, string path, string what)
            {
                if (key is null) { Missing(_r, path, what); return false; }
                if (key.Length > 200 || !TextKey.IsMatch(key)) { _r.Add(path, ValidationCode.InvalidValue, $"clé de texte « {key} » mal formée : « text.… »."); return false; }
                if (!_texts.Has(key)) { _r.Add(path, ValidationCode.UnknownReference, $"texte « {key} » absent du catalogue des textes."); return false; }
                return true;
            }

            private bool Id(string? id, string prefix, string path, HashSet<string> seen)
            {
                if (id is null) { Missing(_r, path, $"identifiant « {prefix}.… »"); return false; }
                if (!SavedCollections.IsId(id, prefix) && !(prefix == "look" && IsLook(id)))
                { _r.Add(path, ValidationCode.InvalidValue, $"identifiant « {id} » mal formé : « {prefix}.… »."); return false; }
                if (!seen.Add(id)) { _r.Add(path, ValidationCode.DuplicateId, $"« {id} » déjà décrit plus haut."); return false; }
                return true;
            }

            private static readonly Regex LookId = new Regex(@"^look(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
            private static bool IsLook(string id) => id.Length <= 200 && LookId.IsMatch(id);

            private bool Item(string? item, string path, string what)
            {
                if (item is null) { Missing(_r, path, what); return false; }
                if (!_items.TryGetItem(item, out _)) { _r.Add(path, ValidationCode.UnknownReference, $"objet « {item} » inconnu du catalogue des objets."); return false; }
                return true;
            }

            public List<CollectionName> Names(List<NamedData?>? list, string path, string prefix, int max)
            {
                var result = new List<CollectionName>();
                if (list is null) { Missing(_r, path, prefix == "title" ? "titres" : "apparences"); return result; }
                if (list.Count > max) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {max}."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (!(list[i] is NamedData x)) { Missing(_r, p, prefix); continue; }
                    bool ok = Id(x.Id, prefix, p + ".id", seen) & Text(x.Name, p + ".name", "clé du nom");
                    if (ok) result.Add(new CollectionName(x.Id!, x.Name!));
                }
                return result;
            }

            public void Bestiary(BestiaryData b, List<int> thresholds, List<int> bonus, List<Species> species)
            {
                const string bp = "$.data.bestiary";
                if (b.Thresholds is null || b.Thresholds.Count == 0) Missing(_r, bp + ".thresholds", "victoires des paliers (10, 100, 1 000)");
                else if (b.Thresholds.Count > 8) _r.Add(bp + ".thresholds", ValidationCode.LimitExceeded, "au plus 8 paliers.");
                else
                    for (int i = 0; i < b.Thresholds.Count; i++)
                    {
                        string p = $"{bp}.thresholds[{i}]";
                        if (b.Thresholds[i] is not int t) Missing(_r, p, "victoires");
                        else if (t < 1 || t > SavedCollections.MaxWins) _r.Add(p, ValidationCode.OutOfRange, $"victoires hors de [1, {SavedCollections.MaxWins}].");
                        else if (thresholds.Count > 0 && t <= thresholds[thresholds.Count - 1]) _r.Add(p, ValidationCode.InvalidValue, "paliers strictement croissants.");
                        else thresholds.Add(t);
                    }
                if (b.BonusPermille is null) Missing(_r, bp + ".bonusPermille", "bonus de chaque palier, en pour mille");
                else if (b.BonusPermille.Count != (b.Thresholds?.Count ?? 0)) _r.Add(bp + ".bonusPermille", ValidationCode.InvalidValue, "un bonus par palier.");
                else
                    for (int i = 0; i < b.BonusPermille.Count; i++)
                    {
                        string p = $"{bp}.bonusPermille[{i}]";
                        if (b.BonusPermille[i] is not int x) Missing(_r, p, "pour mille");
                        else if (x < 0 || x > MaxBonusPermille) _r.Add(p, ValidationCode.OutOfRange, $"bonus hors de [0, {MaxBonusPermille}] ‰ (un petit bonus).");
                        else if (bonus.Count > 0 && x < bonus[bonus.Count - 1]) _r.Add(p, ValidationCode.InvalidValue, "un palier plus haut ne donne pas moins.");
                        else bonus.Add(x);
                    }
                if (b.Species is null) { Missing(_r, bp + ".species", "espèces"); return; }
                if (b.Species.Count > MaxSpecies) { _r.Add(bp + ".species", ValidationCode.LimitExceeded, $"au plus {MaxSpecies} espèces."); return; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var creatures = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < b.Species.Count; i++)
                {
                    string p = $"{bp}.species[{i}]";
                    if (!(b.Species[i] is SpeciesData s)) { Missing(_r, p, "espèce"); continue; }
                    bool ok = Id(s.Id, "species", p + ".id", seen) & Text(s.Name, p + ".name", "clé du nom")
                        & Text(s.Habitat, p + ".habitat", "clé du lieu de vie") & Text(s.Lore, p + ".lore", "clé de l'histoire")
                        & Text(s.Weakness, p + ".weakness", "clé des points faibles");
                    if (s.Group is null || !Local.IsMatch(s.Group) || s.Group.Length > 64) { _r.Add(p + ".group", ValidationCode.InvalidValue, "famille : minuscules, chiffres et « _ »."); ok = false; }
                    else if (!_texts.Has("text.v317.groupe." + s.Group)) { _r.Add(p + ".group", ValidationCode.UnknownReference, $"texte « text.v317.groupe.{s.Group} » absent."); ok = false; }
                    if (s.Creatures is null || s.Creatures.Count == 0) { Missing(_r, p + ".creatures", "créatures de l'espèce (identifiants sans numéro)"); ok = false; }
                    else if (s.Creatures.Count > MaxCreatures) { _r.Add(p + ".creatures", ValidationCode.LimitExceeded, $"au plus {MaxCreatures} créatures."); ok = false; }
                    else
                        for (int c = 0; c < s.Creatures.Count; c++)
                        {
                            string cp = $"{p}.creatures[{c}]";
                            string? creature = s.Creatures[c];
                            if (creature is null || creature.Length > 64 || !Local.IsMatch(creature) || char.IsDigit(creature[creature.Length - 1]))
                            { _r.Add(cp, ValidationCode.InvalidValue, "créature : minuscules, chiffres et « _ », sans numéro final."); ok = false; }
                            else if (creatures.TryGetValue(creature, out string? other))
                            { _r.Add(cp, ValidationCode.DuplicateId, $"créature « {creature} » déjà de l'espèce « {other} »."); ok = false; }
                            else creatures[creature] = s.Id ?? "?";
                        }
                    var loot = new List<string>();
                    if (s.Loot is null) { Missing(_r, p + ".loot", "butin révélé, éventuellement vide"); ok = false; }
                    else if (s.Loot.Count > MaxLoot) { _r.Add(p + ".loot", ValidationCode.LimitExceeded, $"au plus {MaxLoot} objets."); ok = false; }
                    else
                        for (int l = 0; l < s.Loot.Count; l++)
                            if (!Item(s.Loot[l], $"{p}.loot[{l}]", "objet du butin")) ok = false;
                            else if (loot.Contains(s.Loot[l]!)) { _r.Add($"{p}.loot[{l}]", ValidationCode.DuplicateId, "objet déjà cité."); ok = false; }
                            else loot.Add(s.Loot[l]!);
                    if (s.Title != null && !TitleIds.Contains(s.Title)) { _r.Add(p + ".title", ValidationCode.UnknownReference, $"titre « {s.Title} » absent des titres."); ok = false; }
                    // V3.22 (version 3) : paliers propres à l'espèce (autant que ceux du bestiaire, strictement croissants).
                    List<int>? own = null;
                    if (s.Thresholds != null)
                    {
                        if (Version < ArenaMetricsSince) { _r.Add(p + ".thresholds", ValidationCode.UnknownField, $"champ inconnu en version {Version} (paliers propres : version {ArenaMetricsSince})."); ok = false; }
                        else if (s.Thresholds.Count != thresholds.Count) { _r.Add(p + ".thresholds", ValidationCode.InvalidValue, $"autant de paliers que le bestiaire ({thresholds.Count})."); ok = false; }
                        else
                        {
                            own = new List<int>();
                            for (int t = 0; t < s.Thresholds.Count; t++)
                            {
                                string tp = $"{p}.thresholds[{t}]";
                                if (s.Thresholds[t] is not int v) { Missing(_r, tp, "victoires"); ok = false; }
                                else if (v < 1 || v > SavedCollections.MaxWins) { _r.Add(tp, ValidationCode.OutOfRange, $"victoires hors de [1, {SavedCollections.MaxWins}]."); ok = false; }
                                else if (own.Count > 0 && v <= own[own.Count - 1]) { _r.Add(tp, ValidationCode.InvalidValue, "paliers strictement croissants."); ok = false; }
                                else own.Add(v);
                            }
                        }
                    }
                    if (ok) species.Add(new Species(s.Id!, s.Name!, s.Group!, s.Creatures!.Select(x => x!), s.Habitat!, s.Lore!, s.Weakness!, loot, s.Title, own));
                }
            }

            public List<ReadableBook> Books(List<BookData?>? list)
            {
                var result = new List<ReadableBook>();
                const string path = "$.data.books";
                if (list is null) { Missing(_r, path, "livres à lire"); return result; }
                if (list.Count > MaxBooks) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxBooks} livres."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var itemsSeen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (!(list[i] is BookData b)) { Missing(_r, p, "livre"); continue; }
                    bool ok = Id(b.Id, "book", p + ".id", seen) & Item(b.Item, p + ".item", "objet du livre") & Text(b.Title, p + ".title", "clé du titre")
                        & Text(b.Author, p + ".author", "clé de l'auteur");
                    if (b.Item != null && !itemsSeen.Add(b.Item)) { _r.Add(p + ".item", ValidationCode.DuplicateId, $"objet « {b.Item} » déjà un livre."); ok = false; }
                    else if (b.Item != null && _items.TryGetItem(b.Item, out ItemDefinition def) && def.Type != ItemType.Material && def.Type != ItemType.Equipment)
                    { _r.Add(p + ".item", ValidationCode.InvalidValue, "un livre est un matériau (rangé dans la bibliothèque une fois lu) ou un équipement (gardé)."); ok = false; }
                    if (b.Category is null || !BookCategories.Contains(b.Category))
                    { _r.Add(p + ".category", ValidationCode.InvalidValue, $"sorte de livre : {string.Join(", ", BookCategories)}."); ok = false; }
                    if (b.Pages is null || b.Pages.Count == 0) { Missing(_r, p + ".pages", "pages (clés de texte)"); ok = false; }
                    else if (b.Pages.Count > MaxPages) { _r.Add(p + ".pages", ValidationCode.LimitExceeded, $"au plus {MaxPages} pages."); ok = false; }
                    else
                        for (int k = 0; k < b.Pages.Count; k++)
                            if (!Text(b.Pages[k], $"{p}.pages[{k}]", "clé de page")) ok = false;
                    if (ok) result.Add(new ReadableBook(b.Id!, b.Item!, b.Title!, b.Author!, b.Category!, b.Pages!.Select(x => x!)));
                }
                return result;
            }

            public List<Trophy> Trophies(List<TrophyData?>? list)
            {
                var result = new List<Trophy>();
                const string path = "$.data.trophies";
                if (list is null) { Missing(_r, path, "trophées"); return result; }
                if (list.Count > MaxTrophies) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxTrophies} trophées."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var pieces = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (!(list[i] is TrophyData t)) { Missing(_r, p, "trophée"); continue; }
                    bool ok = Id(t.Id, "trophy", p + ".id", seen) & Text(t.Name, p + ".name", "clé du nom") & Item(t.Piece, p + ".piece", "pièce à exposer");
                    if ((t.Fact is null) == (t.Item is null)) { _r.Add(p, ValidationCode.InvalidValue, "un trophée se gagne par un fait (fact) ou un objet (item), un seul."); ok = false; }
                    else if (t.Fact != null && (t.Fact.Length > 200 || !FactId.IsMatch(t.Fact))) { _r.Add(p + ".fact", ValidationCode.InvalidValue, $"fait « {t.Fact} » mal formé."); ok = false; }
                    else if (t.Item != null && !Item(t.Item, p + ".item", "objet du trophée")) ok = false;
                    if (t.Piece != null && !pieces.Add(t.Piece)) { _r.Add(p + ".piece", ValidationCode.DuplicateId, $"pièce « {t.Piece} » déjà d'un trophée."); ok = false; }
                    if (t.Title != null && !TitleIds.Contains(t.Title)) { _r.Add(p + ".title", ValidationCode.UnknownReference, $"titre « {t.Title} » absent des titres."); ok = false; }
                    if (ok) result.Add(new Trophy(t.Id!, t.Name!, t.Fact, t.Item, t.Piece!, t.Title));
                }
                return result;
            }

            public List<Exploit> Exploits(List<ExploitData?>? list)
            {
                var result = new List<Exploit>();
                const string path = "$.data.exploits";
                if (list is null) { Missing(_r, path, "hauts faits"); return result; }
                if (list.Count > MaxExploits) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxExploits} hauts faits."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (!(list[i] is ExploitData e)) { Missing(_r, p, "haut fait"); continue; }
                    bool ok = Id(e.Id, "exploit", p + ".id", seen) & Text(e.Name, p + ".name", "clé du nom") & Text(e.Text, p + ".text", "clé du texte");
                    if (e.Category is null || !Categories.Contains(e.Category)) { _r.Add(p + ".category", ValidationCode.InvalidValue, $"thème : {string.Join(", ", Categories)}."); ok = false; }
                    if (e.Points is null) { Missing(_r, p + ".points", "points (5, 10, 25 ou 50)"); ok = false; }
                    else if (!Points.Contains(e.Points.Value)) { _r.Add(p + ".points", ValidationCode.InvalidValue, "points : 5, 10, 25 ou 50 selon la difficulté."); ok = false; }
                    bool hidden = e.Hidden ?? false;
                    if (hidden && !Text(e.Hint, p + ".hint", "indice flou d'un haut fait caché")) ok = false;
                    else if (!hidden && e.Hint != null) { _r.Add(p + ".hint", ValidationCode.InvalidValue, "seul un haut fait caché a un indice."); ok = false; }
                    ExploitCondition? when = e.When is null ? null : Condition(e.When, p + ".when");
                    if (e.When is null) { Missing(_r, p + ".when", "condition"); ok = false; }
                    else if (when is null) ok = false;
                    CollectionReward? reward = null;
                    if (e.Reward != null && (reward = Reward(e.Reward, p + ".reward", allowPiece: true)) is null) ok = false;
                    if (ok) result.Add(new Exploit(e.Id!, e.Category!, e.Points!.Value, hidden, e.Name!, e.Text!, e.Hint, when!, reward));
                }
                return result;
            }

            public List<PointTier> Tiers(List<PointTierData?>? list)
            {
                var result = new List<PointTier>();
                const string path = "$.data.tiers";
                if (list is null) { Missing(_r, path, "paliers de points, éventuellement aucun"); return result; }
                if (list.Count > MaxTiers) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxTiers} paliers."); return result; }
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (!(list[i] is PointTierData t)) { Missing(_r, p, "palier"); continue; }
                    bool ok = true;
                    if (t.Points is null) { Missing(_r, p + ".points", "points du palier"); ok = false; }
                    else if (t.Points < 1 || t.Points > 1_000_000) { _r.Add(p + ".points", ValidationCode.OutOfRange, "points hors de [1, 1 000 000]."); ok = false; }
                    else if (result.Count > 0 && t.Points <= result[result.Count - 1].Points) { _r.Add(p + ".points", ValidationCode.InvalidValue, "paliers strictement croissants."); ok = false; }
                    CollectionReward? reward = null;
                    if (t.Reward is null) { Missing(_r, p + ".reward", "récompense"); ok = false; }
                    else if ((reward = Reward(t.Reward, p + ".reward")) is null) ok = false;
                    if (ok) result.Add(new PointTier(t.Points!.Value, reward!));
                }
                return result;
            }

            private CollectionReward? Reward(RewardData x, string p, bool allowPiece = false)
            {
                bool ok = true;
                if (x.Title is null && x.Look is null && x.Slots is null && x.Piece is null) { _r.Add(p, ValidationCode.InvalidValue, "une récompense donne un titre, une apparence, des places de personnage ou (haut fait) un meuble."); return null; }
                if (x.Piece != null)
                {
                    if (!allowPiece) { _r.Add(p + ".piece", ValidationCode.InvalidValue, "un meuble ne se donne qu'avec un haut fait, pas avec un palier de points."); ok = false; }
                    else if (Version < PostcardsSince) { _r.Add(p + ".piece", ValidationCode.UnknownField, $"« piece » inconnu en version {Version} (meuble d'un haut fait : version {PostcardsSince})."); ok = false; }
                    else if (!Item(x.Piece, p + ".piece", "meuble remis")) ok = false;
                    else if (Home != null && !Home.Furniture.Any(f => f.Item == x.Piece)) { _r.Add(p + ".piece", ValidationCode.UnknownReference, $"meuble « {x.Piece} » absent du catalogue de la maison (furniture[].item)."); ok = false; }
                    else if (!_rewardPieces.Add(x.Piece)) { _r.Add(p + ".piece", ValidationCode.DuplicateId, $"meuble « {x.Piece} » déjà remis par un autre haut fait."); ok = false; }
                }
                if (x.Title != null && !TitleIds.Contains(x.Title)) { _r.Add(p + ".title", ValidationCode.UnknownReference, $"titre « {x.Title} » absent des titres."); ok = false; }
                if (x.Look != null && !LookIds.Contains(x.Look)) { _r.Add(p + ".look", ValidationCode.UnknownReference, $"apparence « {x.Look} » absente des apparences."); ok = false; }
                if (x.Slots is int s && (s < 1 || s > MaxSlots)) { _r.Add(p + ".slots", ValidationCode.OutOfRange, $"places de personnage hors de [1, {MaxSlots}]."); ok = false; }
                return ok ? new CollectionReward(x.Title, x.Look, x.Slots ?? 0, x.Piece) : null;
            }

            private ExploitCondition? Condition(ConditionData c, string p)
            {
                int subjects = (c.Fact != null ? 1 : 0) + (c.Facts != null ? 1 : 0) + (c.Quest != null ? 1 : 0) + (c.Quests != null ? 1 : 0)
                    + (c.Metric != null ? 1 : 0) + (c.Species != null ? 1 : 0) + (c.Profession != null ? 1 : 0) + (c.Trophy != null ? 1 : 0) + (c.Book != null ? 1 : 0);
                if (subjects != 1)
                {
                    _r.Add(p, ValidationCode.InvalidValue, "une condition a un seul sujet : fact, facts, quest, quests, metric, species, profession, trophy ou book.");
                    return null;
                }
                bool counted = c.Metric != null || c.Species != null || c.Profession != null;
                if (counted && c.AtLeast is null) { Missing(_r, p + ".atLeast", "seuil"); return null; }
                if (!counted && c.AtLeast != null) { _r.Add(p + ".atLeast", ValidationCode.InvalidValue, "un seuil va avec metric, species ou profession."); return null; }
                if (c.AtLeast is long at && (at < 1 || at > Coins.Max)) { _r.Add(p + ".atLeast", ValidationCode.OutOfRange, $"seuil hors de [1, {Coins.Max}]."); return null; }
                var facts = new List<string>();
                if (c.Fact != null) facts.Add(c.Fact);
                if (c.Facts != null)
                {
                    if (c.Facts.Count < 2 || c.Facts.Count > MaxConditionIds) { _r.Add(p + ".facts", ValidationCode.OutOfRange, $"de 2 à {MaxConditionIds} faits (un seul : fact)."); return null; }
                    facts.AddRange(c.Facts.Select(f => f ?? ""));
                }
                for (int i = 0; i < facts.Count; i++)
                    if (facts[i].Length > 200 || !FactId.IsMatch(facts[i]) || facts.IndexOf(facts[i]) != i)
                    { _r.Add(c.Fact != null ? p + ".fact" : $"{p}.facts[{i}]", ValidationCode.InvalidValue, $"fait « {facts[i]} » mal formé ou en double."); return null; }
                var quests = new List<string>();
                if (c.Quest != null) quests.Add(c.Quest);
                if (c.Quests != null)
                {
                    if (c.Quests.Count < 2 || c.Quests.Count > MaxConditionIds) { _r.Add(p + ".quests", ValidationCode.OutOfRange, $"de 2 à {MaxConditionIds} quêtes (une seule : quest)."); return null; }
                    quests.AddRange(c.Quests.Select(q => q ?? ""));
                }
                for (int i = 0; i < quests.Count; i++)
                {
                    string qp = c.Quest != null ? p + ".quest" : $"{p}.quests[{i}]";
                    if (quests[i].Length > 200 || !QuestId.IsMatch(quests[i]) || quests.IndexOf(quests[i]) != i)
                    { _r.Add(qp, ValidationCode.InvalidValue, $"quête « {quests[i]} » mal formée ou en double."); return null; }
                    if (_story != null && !_story.HasQuest(quests[i])) { _r.Add(qp, ValidationCode.UnknownReference, $"quête « {quests[i]} » inconnue de l'histoire."); return null; }
                }
                CollectionMetric? metric = null;
                if (c.Metric != null)
                {
                    if (!Metrics.TryGetValue(c.Metric, out CollectionMetric m)) { _r.Add(p + ".metric", ValidationCode.UnknownReference, $"grandeur « {c.Metric} » inconnue : {string.Join(", ", Metrics.Keys)}."); return null; }
                    if (m >= CollectionMetric.Treasures && Version < ExplorationMetricsSince)
                    { _r.Add(p + ".metric", ValidationCode.UnknownReference, $"grandeur « {c.Metric} » inconnue en version {Version} (exploration : version {ExplorationMetricsSince})."); return null; }
                    if (m >= CollectionMetric.MasterStalls && Version < MasterStallsSince)
                    { _r.Add(p + ".metric", ValidationCode.UnknownReference, $"grandeur « {c.Metric} » inconnue en version {Version} (échoppes d'artisan : version {MasterStallsSince})."); return null; }
                    if (m >= CollectionMetric.Postcards && Version < PostcardsSince)
                    { _r.Add(p + ".metric", ValidationCode.UnknownReference, $"grandeur « {c.Metric} » inconnue en version {Version} (album de cartes postales : version {PostcardsSince})."); return null; }
                    if (m >= CollectionMetric.Rares && Version < ArenaMetricsSince)
                    { _r.Add(p + ".metric", ValidationCode.UnknownReference, $"grandeur « {c.Metric} » inconnue en version {Version} (rares et arène : version {ArenaMetricsSince})."); return null; }
                    if ((m == CollectionMetric.SpeciesPercent || m == CollectionMetric.BooksPercent || m == CollectionMetric.TrophiesPercent) && c.AtLeast > 100)
                    { _r.Add(p + ".atLeast", ValidationCode.OutOfRange, "un pourcentage va de 1 à 100."); return null; }
                    metric = m;
                }
                if (c.Species != null && !SpeciesIds.Contains(c.Species)) { _r.Add(p + ".species", ValidationCode.UnknownReference, $"espèce « {c.Species} » absente du bestiaire."); return null; }
                if (c.Profession != null && (!Local.IsMatch(c.Profession) || (_crafting != null && !_crafting.HasProfession(c.Profession))))
                { _r.Add(p + ".profession", ValidationCode.UnknownReference, $"métier « {c.Profession} » inconnu."); return null; }
                if (c.Trophy != null && !TrophyIds.Contains(c.Trophy)) { _r.Add(p + ".trophy", ValidationCode.UnknownReference, $"trophée « {c.Trophy} » inconnu."); return null; }
                if (c.Book != null && !BookIds.Contains(c.Book)) { _r.Add(p + ".book", ValidationCode.UnknownReference, $"livre « {c.Book} » inconnu."); return null; }
                return new ExploitCondition(facts, quests, metric, c.Species, c.Profession, c.Trophy, c.Book, c.AtLeast ?? 0);
            }
        }
    }
}
