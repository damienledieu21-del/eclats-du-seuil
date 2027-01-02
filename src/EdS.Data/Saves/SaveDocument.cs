using System.Collections.Generic;

namespace EdS.Data.Saves
{
    /// <summary>Sous-lot 12.1 : sauvegarde du monde telle que lue dans le fichier, avant validation (<see cref="SaveValidator"/>).</summary>
    public sealed class SaveDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public SaveData? Data { get; set; }
    }

    public sealed class SaveData
    {
        /// <summary>Zone où se trouve le joueur (identifiant de zone, par exemple « zone.vallons »).</summary>
        public string? Zone { get; set; }

        /// <summary>Temps du monde, en ticks de simulation depuis le début de la partie.</summary>
        public long? WorldTick { get; set; }

        /// <summary>Nombre de sessions de zone déjà jouées (chaque session a sa propre simulation).</summary>
        public long? Sessions { get; set; }

        /// <summary>Événements consommables déjà attribués (morts, étapes, récompenses), par clé unique.</summary>
        public List<string?>? Consumed { get; set; }

        /// <summary>Sous-lot V2.26 (version 18) : dernière session de chaque secteur de simulation ; facultatif.</summary>
        public List<KeyValuePair<string, long?>>? Sectors { get; set; }

        /// <summary>Sous-lot V2.28 (version 19) : point de reprise (dernier point sûr approché) ; facultatif.</summary>
        public ResumeData? Resume { get; set; }

        /// <summary>Sous-lot 12.2 (version 2) : personnage du joueur ; null tant qu'aucun n'a été créé.</summary>
        public CharacterData? Character { get; set; }

        /// <summary>Le champ <c>character</c> est présent (null compris).</summary>
        public bool HasCharacter { get; set; }
    }

    /// <summary>Sous-lot V2.28 (version 19) : point de reprise tel que lu (<see cref="SavedResume"/> une fois validé).</summary>
    public sealed class ResumeData
    {
        public string? SafePoint { get; set; }
        public string? Sector { get; set; }

        /// <summary>V3.23.11 (version 40) : place exacte et regard, tels que lus ; null : absente.</summary>
        public ResumePositionData? Position { get; set; }
    }

    /// <summary>V3.23.11 (version 40) : place exacte de la reprise telle que lue (<see cref="SavedResumePosition"/> une fois validée).</summary>
    public sealed class ResumePositionData
    {
        /// <summary>Place <c>[x, z]</c> en mètres ; un élément illisible reste null.</summary>
        public List<EdS.Domain.Numerics.Fixed?>? At { get; set; }

        /// <summary>Regard <c>[x, z]</c> ; un élément illisible reste null.</summary>
        public List<EdS.Domain.Numerics.Fixed?>? Facing { get; set; }
    }

    /// <summary>Sous-lot 12.2 : personnage persistant (le niveau se déduit de l'expérience, les attributs de la classe et du niveau).</summary>
    public sealed class CharacterData
    {
        public string? Id { get; set; }
        public string? Class { get; set; }
        public long? Xp { get; set; }
        public List<KeyValuePair<string, int?>>? Talents { get; set; }
        public List<string?>? ActiveSkills { get; set; }
        public string? Ultimate { get; set; }

        /// <summary>Revue Codex de la PR #43 : le champ <c>ultimate</c> est présent (null explicite compris).</summary>
        public bool HasUltimate { get; set; }

        public List<string?>? PassiveSkills { get; set; }

        /// <summary>Sous-lot 12.3 (version 3) : places occupées de l'inventaire, dans l'ordre.</summary>
        public List<ItemStackData?>? Inventory { get; set; }

        /// <summary>Sous-lot 12.3 (version 3) : objet porté par emplacement.</summary>
        public List<KeyValuePair<string, string?>>? Equipment { get; set; }

        /// <summary>
        /// Sous-lot V1.3 (version 9) : propriétés tirées des objets portés, par emplacement (un objet porté écrit sous sa forme d'instance,
        /// <c>{ "item": …, "properties": […] }</c>) ; les emplacements écrits sous la forme simple n'y figurent pas.
        /// </summary>
        public List<KeyValuePair<string, ItemStackData>>? EquipmentInstances { get; set; }

        /// <summary>Sous-lot 12.6 (version 5) : expérience de chaque métier.</summary>
        public List<KeyValuePair<string, long?>>? Professions { get; set; }

        /// <summary>Sous-lot 12.5 (version 4) : état narratif personnel.</summary>
        public StoryStateData? Story { get; set; }

        /// <summary>Sous-lot V1.1 (version 6) : bourse du personnage, en pièces de cuivre.</summary>
        public long? Money { get; set; }

        /// <summary>Sous-lot V1.4 (version 11) : fabrications tentées (compteur de la clé du tirage).</summary>
        public long? Crafts { get; set; }

        /// <summary>Sous-lot V1.8c (version 12) : bonus actifs (plat, élixir, huile ou pierre d'arme), dans l'ordre des places.</summary>
        public List<BoonData?>? Boons { get; set; }

        /// <summary>Sous-lot V2.5 (version 13) : registre des événements du monde.</summary>
        public List<SavedEventData?>? Events { get; set; }

        /// <summary>Sous-lot V2.6 (version 14) : cicatrices des failles restées ouvertes.</summary>
        public List<SavedScarData?>? Scars { get; set; }

        /// <summary>Sous-lot V2.10 (version 16) : stock des marchands (facultatif : absent quand tout est plein).</summary>
        public List<SavedStockData?>? Stock { get; set; }

        /// <summary>Sous-lot V2.16 (version 17) : aspect du héros choisi dans le créateur (facultatif).</summary>
        public SavedLookData? Look { get; set; }

        /// <summary>Compagnons (version 20) : la troupe du personnage (facultative : absente quand il n'a recruté personne).</summary>
        public SavedCompanionsData? Companions { get; set; }
        /// <summary>Pêche et carnet (version 21) : lancers et carnet des prises, facultatif.</summary>
        public SavedFishingData? Fishing { get; set; }

        /// <summary>Sous-lot V2.28d (2b) (version 22) : identifiant de la monture du personnage (facultatif : absent sans monture).</summary>
        public string? Mount { get; set; }

        /// <summary>Sous-lot V2.29 (2) (version 23) : cases explorées par zone (facultatives).</summary>
        public Dictionary<string, string?>? Explored { get; set; }

        /// <summary>Cartes à la taverne (version 25) : graine, victoires, compteurs du jour, partie en cours (facultatif).</summary>
        public SavedCardsData? Cards { get; set; }

        /// <summary>Les 12 fêtes d'Orsédia (version 27) : portefeuilles des fêtes et titre de fête affiché (facultatif).</summary>
        public SavedFeastsData? Feasts { get; set; }

        /// <summary>Lieux reconstruits (version 28) : chantiers par lieu, dans l'ordre lu (facultatif).</summary>
        public List<KeyValuePair<string, SavedRebuildData?>>? Rebuilds { get; set; }

        /// <summary>Sous-lot V2.42.1 (version 32) : autels purifiés, terre → jour de la dernière purification.</summary>
        public List<KeyValuePair<string, long?>>? Corruption { get; set; }

        /// <summary>Maison du joueur (version 29) : paliers, apports, meubles posés, coffre (facultatif : absente tant qu'elle n'est pas achetée).</summary>
        public SavedHomeData? Home { get; set; }

        /// <summary>V3.17 (version 34) : bestiaire, hauts faits, livres lus, trophées remis, titre des collections affiché (facultatif).</summary>
        public SavedCollectionsData? Collections { get; set; }

        /// <summary>V3.17 (version 34) : sacs portés, dans l'ordre de leurs places (facultatif : absent sans sac).</summary>
        public List<string?>? Bags { get; set; }

        /// <summary>V3.19 (version 35) : exploration récompensée (découvertes faites, chasses en cours), facultative.</summary>
        public SavedExplorationData? Exploration { get; set; }

        /// <summary>V3.21 (version 37) : réveil renforcé de chaque donjon (facultatif : absent tant qu'aucun ne s'est éveillé).</summary>
        public List<KeyValuePair<string, SavedEranceData?>>? Erance { get; set; }
        /// <summary>V3.22 (version 38) : arène du camp, facultative.</summary>
        public SavedArenaData? Arena { get; set; }

        /// <summary>V3.23 (version 39) : boss du monde (occurrences en cours, dégâts au village), facultatif ; déjà construit par le lecteur.</summary>
        public SavedWorldBosses? WorldBosses { get; set; }

        /// <summary>V3.24.2 (version 43) : chronique du Bourg, construite par le lecteur (forme vérifiée), facultative.</summary>
        public SavedChronicle? Chronicle { get; set; }

        /// <summary>V3.24.4 (version 45) : Héroïque des donjons, construit par le lecteur (forme vérifiée), facultatif.</summary>
        public SavedHeroic? Heroic { get; set; }

        /// <summary>V3.24.6 (version 46) : échoppes, construites par le lecteur (forme vérifiée), facultatives.</summary>
        public SavedStalls? Stalls { get; set; }

        /// <summary>V3.30.1 (version 50) : mémoire des rumeurs, déjà construite (ou null : absente, ou refusée au chemin).</summary>
        public SavedRumors? Rumors { get; set; }

        /// <summary>V3.24.6d (version 48) : chemins des champs de la version 48 lus dans <c>stalls</c> (inconnus avant elle).</summary>
        public List<string> StallFreshPaths { get; } = new List<string>();

        /// <summary>V3.30.0 (version 49) : chemins des habitués d'une échoppe (<c>regulars</c>), refusés avant cette version.</summary>
        public List<string> StallRegularPaths { get; } = new List<string>();

        /// <summary>Champs effectivement présents (selon la version).</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>V3.17 (version 34) : collections du personnage telles que lues (<see cref="SavedCollections"/> une fois validées).</summary>
    public sealed class SavedCollectionsData
    {
        public List<KeyValuePair<string, long?>>? Bestiary { get; set; }
        public List<string?>? Exploits { get; set; }
        public List<string?>? Books { get; set; }
        public List<string?>? Trophies { get; set; }
        public string? Shown { get; set; }

        /// <summary>Champs effectivement présents.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>V3.22 (version 38) : arène du camp telle que lue (<see cref="SavedArena"/> une fois validée).</summary>
    public sealed class SavedArenaData
    {
        public List<string?>? Cleared { get; set; }
        public List<KeyValuePair<string, long?>>? Best { get; set; }
        public List<KeyValuePair<string, long?>>? Wins { get; set; }
        public List<KeyValuePair<string, long?>>? Paid { get; set; }
        public List<string?>? Owed { get; set; }
    }

    /// <summary>V3.19 (version 35) : exploration telle que lue (<see cref="SavedExploration"/> une fois validée).</summary>
    public sealed class SavedExplorationData
    {
        public List<string?>? Done { get; set; }
        public List<KeyValuePair<string, int?>>? Hunts { get; set; }

        /// <summary>V3.24.3 (version 44) : points de vue dont la carte postale est à l'album, facultatif.</summary>
        public List<string?>? Postcards { get; set; }
    }

    /// <summary>V3.21 (version 37) : réveil renforcé d'un donjon tel que lu (<see cref="SavedEranceEntry"/> une fois validé).</summary>
    public sealed class SavedEranceData
    {
        public int? Wins { get; set; }
        public long? Day { get; set; }
        public int? Active { get; set; }
    }

    /// <summary>Sous-lot 12.3 : pile d'objets d'une place de l'inventaire. Sous-lot V1.3 (version 9) : instance d'objet, propriétés tirées.</summary>
    public sealed class ItemStackData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }

        /// <summary>Sous-lot V1.3 (version 9) : propriétés tirées ; absentes pour un objet de base.</summary>
        public List<PropertyRollData?>? Properties { get; set; }

        /// <summary>Sous-lot V1.4 (version 11) : qualité de fabrication (« superior », « masterwork ») ; absente : normale.</summary>
        public string? Quality { get; set; }

        /// <summary>Sous-lot V1.4 (version 11) : personnage qui a signé un chef-d'œuvre ; absent pour une autre qualité.</summary>
        public string? SignedBy { get; set; }

        /// <summary>Sous-lot V1.4 (version 11) : points de solidité qui restent ; absent : usure pleine.</summary>
        public int? Wear { get; set; }

        /// <summary>V3.20 (version 36, forge poussée) : niveau d'amélioration, de 1 à 10 ; absent : aucune.</summary>
        public int? Upgrade { get; set; }

        /// <summary>V3.20 (version 36) : pierres serties (identifiants d'objets), dans l'ordre des emplacements ; absentes : aucune.</summary>
        public List<string?>? Gems { get; set; }

        /// <summary>V3.20 (version 36) : rune gravée (identifiant d'objet) ; absente : aucune.</summary>
        public string? Rune { get; set; }

        /// <summary>
        /// Champs de l'instance effectivement présents (<c>quality</c>, <c>signedBy</c>, <c>wear</c> ; V3.20 : <c>upgrade</c>, <c>gems</c>,
        /// <c>rune</c>), pour refuser ceux d'une version qui ne les a pas.
        /// </summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Sous-lot V1.8c : bonus actif lu, avant validation.</summary>
    public sealed class BoonData
    {
        /// <summary>Place : « meal », « elixir » ou « weapon ».</summary>
        public string? Kind { get; set; }

        /// <summary>Objet consommé (« item.… »).</summary>
        public string? Item { get; set; }

        /// <summary>Ticks logiques qui restent.</summary>
        public int? Ticks { get; set; }
    }

    /// <summary>Sous-lot V1.3 : propriété tirée d'une instance d'objet, telle que lue.</summary>
    public sealed class PropertyRollData
    {
        public string? Id { get; set; }
        public int? Value { get; set; }
    }

    /// <summary>Sous-lot 12.5 : état narratif lu, avant validation.</summary>
    public sealed class StoryStateData
    {
        public List<string?>? Facts { get; set; }
        public List<(string Id, QuestProgressData? Value)>? Quests { get; set; }
        public List<KeyValuePair<string, int?>>? Trust { get; set; }
        public List<string?>? Discoveries { get; set; }

        /// <summary>Sous-lot V1.6 (version 8) : quête suivie, ou null.</summary>
        public string? Tracked { get; set; }

        /// <summary>Le champ <c>tracked</c> est présent (null compris).</summary>
        public bool HasTracked { get; set; }

        /// <summary>Sous-lot V1.7 (version 10) : carte d'aventurier, ou null (absente : pas encore inscrit).</summary>
        public GuildCardData? Guild { get; set; }

        /// <summary>Le champ <c>guild</c> est présent (null compris : refusé, la carte est absente tant qu'on n'est pas inscrit).</summary>
        public bool HasGuild { get; set; }

        /// <summary>Sous-lot V1.7 (version 10, relecture de la PR #79) : créatures rares déjà vaincues, ou null (absent).</summary>
        public List<string?>? Hunted { get; set; }

        /// <summary>Sous-lot V2.7 (version 15) : réputation auprès des factions, ou null (absente).</summary>
        public List<KeyValuePair<string, int?>>? Reputation { get; set; }

        /// <summary>Sous-lot V2.10 (version 16) : dernier jour du monde où le personnage a concouru à chaque fête (facultatif).</summary>
        public List<KeyValuePair<string, int?>>? Festivals { get; set; }
    }

    /// <summary>Sous-lot V1.7 : carte d'aventurier lue, avant validation.</summary>
    public sealed class GuildCardData
    {
        public string? Rank { get; set; }
        public long? Points { get; set; }
        public long? Contracts { get; set; }
        public List<string?>? Titles { get; set; }
        public string? Title { get; set; }

        /// <summary>Le champ <c>title</c> est présent (null compris).</summary>
        public bool HasTitle { get; set; }

        /// <summary>Contrats en cours : avancement par identifiant, dans l'ordre du fichier.</summary>
        public List<KeyValuePair<string, long?>>? Active { get; set; }

        public long? Day { get; set; }
        public List<string?>? Taken { get; set; }
    }

    public sealed class QuestProgressData
    {
        public string? Step { get; set; }
        public long? Progress { get; set; }
    }

    /// <summary>Cartes à la taverne (version 25) : <c>character.cards</c> tel que lu.</summary>
    public sealed class SavedCardsData
    {
        public string? Secret { get; set; }
        public long? Seats { get; set; }
        public long? Wins { get; set; }
        public bool? Deck { get; set; }
        public long? Day { get; set; }
        public Dictionary<string, int?>? Played { get; set; }
        public int? Gained { get; set; }
        public SavedCardGameData? Game { get; set; }

        /// <summary>Titre actif (version 26) : « As des Trois Feux » affiché sous le nom.</summary>
        public bool? Shown { get; set; }

        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Cartes à la taverne (version 25) : la partie en cours telle que lue.</summary>
    public sealed class SavedCardGameData
    {
        public string? Npc { get; set; }
        public int? Style { get; set; }
        public long? Day { get; set; }
        public int? Game { get; set; }
        public int? Stake { get; set; }
        public List<int?>? Moves { get; set; }
    }

    /// <summary>Les 12 fêtes d'Orsédia (version 27) : <c>character.feasts</c> tel que lu.</summary>
    public sealed class SavedFeastsData
    {
        public string? Shown { get; set; }
        public List<KeyValuePair<string, SavedFeastData?>>? Wallets { get; set; }
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Les 12 fêtes d'Orsédia (version 27) : le portefeuille d'une fête tel que lu.</summary>
    public sealed class SavedFeastData
    {
        public long? Coins { get; set; }
        public long? Edition { get; set; }
        public List<KeyValuePair<string, long?>>? Done { get; set; }
        public long? Wins { get; set; }
        public long? Bought { get; set; }
        public List<long?>? Editions { get; set; }
        public List<string?>? Owned { get; set; }
        public int? Dishes { get; set; }
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Lieux reconstruits (version 28) : le chantier d'un lieu tel que lu.</summary>
    public sealed class SavedRebuildData
    {
        public int? Stage { get; set; }
        public bool? Done { get; set; }
        public List<KeyValuePair<string, long?>>? Given { get; set; }

        /// <summary>V3.24.2 (version 43) : jour d'où compte le palier en cours d'un chantier qui avance seul, facultatif.</summary>
        public long? Since { get; set; }
    }

    /// <summary>Maison du joueur (version 29) : la maison telle que lue.</summary>
    public sealed class SavedHomeData
    {
        public int? Stage { get; set; }
        public List<KeyValuePair<string, long?>>? Given { get; set; }
        public List<SavedPieceData?>? Placed { get; set; }
        public List<ItemStackData?>? Chest { get; set; }
    }

    /// <summary>Maison du joueur (version 29) : un meuble posé tel que lu.</summary>
    public sealed class SavedPieceData
    {
        public string? Piece { get; set; }
        public int? X { get; set; }
        public int? Z { get; set; }
        public int? Turn { get; set; }
    }
}
