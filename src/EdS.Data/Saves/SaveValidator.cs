using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Guild;
using EdS.Data.Items;
using EdS.Data.Validation;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Saves
{
    /// <summary>
    /// Sous-lot V1.3 : une propriété tirée au hasard sur un objet du butin (identifiant « property.… » du catalogue, valeur entière ajoutée à sa
    /// statistique). Immuable.
    /// </summary>
    public sealed class RolledProperty : IEquatable<RolledProperty>
    {
        public string Id { get; }
        public int Value { get; }

        public RolledProperty(string id, int value)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Value = value;
        }

        public bool Equals(RolledProperty? other) => other != null && other.Id == Id && other.Value == Value;
        public override bool Equals(object? obj) => Equals(obj as RolledProperty);
        public override int GetHashCode() => unchecked(StringComparer.Ordinal.GetHashCode(Id) * 31 + Value);
        public override string ToString() => $"{Id} {Value}";
    }

    /// <summary>Sous-lot V1.4 : qualité de fabrication d'une instance d'objet (forge de Maëlle).</summary>
    public enum ItemQuality
    {
        /// <summary>Qualité normale : celle de tout objet du butin, des marchands et des récompenses.</summary>
        Normal = 0,

        /// <summary>Qualité supérieure : un bonus de plus, borné (<c>ItemCatalog.QualityPercent</c>).</summary>
        Superior = 1,

        /// <summary>Chef-d'œuvre, signé du nom du personnage qui l'a forgé (<see cref="ItemStack.SignedBy"/>).</summary>
        Masterwork = 2,
    }

    /// <summary>
    /// Sous-lot 12.3 : pile d'objets d'une place de l'inventaire (identifiant d'objet, quantité). Sous-lot V1.3 : une <b>instance d'objet</b>
    /// porte aussi ses propriétés tirées (<see cref="Properties"/>, vides pour un objet de base : marchand, récompense, objet nommé) ; une
    /// instance aux propriétés tirées ne s'empile pas (quantité 1). Sous-lot V1.4 : elle porte aussi sa <b>qualité de fabrication</b>
    /// (<see cref="Quality"/>, normale par défaut ; un chef-d'œuvre est signé, <see cref="SignedBy"/>) et son <b>usure</b> (<see cref="Wear"/> :
    /// points de solidité qui restent ; null : usure pleine, l'objet neuf). V3.20 (forge poussée, sauvegarde version 36) : son
    /// <b>amélioration</b> (<see cref="Upgrade"/>, de +1 à +10 ; 0 : aucune), ses <b>pierres serties</b> (<see cref="Gems"/>, dans l'ordre
    /// des emplacements) et sa <b>rune gravée</b> (<see cref="Rune"/>). Une instance qui diffère de l'objet de base par l'un de ces champs est
    /// unique (<see cref="IsUnique"/>) : elle ne s'empile pas.
    /// </summary>
    public sealed class ItemStack : IEquatable<ItemStack>
    {
        public string Item { get; }
        public int Count { get; }

        /// <summary>Sous-lot V1.3 : propriétés tirées, dans l'ordre du tirage ; vide pour un objet de base.</summary>
        public IReadOnlyList<RolledProperty> Properties { get; }

        /// <summary>Instance aux propriétés tirées.</summary>
        public bool IsRolled => Properties.Count > 0;

        /// <summary>Sous-lot V1.4 : qualité de fabrication (normale pour tout objet qui ne sort pas de la forge).</summary>
        public ItemQuality Quality { get; }

        /// <summary>Sous-lot V1.4 : identifiant du personnage qui a signé ce chef-d'œuvre ; null pour une autre qualité.</summary>
        public string? SignedBy { get; }

        /// <summary>
        /// Sous-lot V1.4 : points de solidité qui restent (de 0 à la solidité du catalogue moins 1) ; null : usure pleine (objet neuf, ou
        /// réparé). À 0, l'objet ne donne plus ses bonus, sans se casser.
        /// </summary>
        public int? Wear { get; }

        /// <summary>V3.20 (forge poussée) : niveau d'amélioration, de 0 (aucune) à <see cref="SaveValidator.MaxUpgrade"/>.</summary>
        public int Upgrade { get; }

        /// <summary>
        /// V3.20 (forge poussée) : pierres serties (identifiants d'objets « item.… » du catalogue), dans l'ordre des emplacements, les
        /// emplacements pleins d'abord ; vide sans pierre. Leur accord avec le catalogue (pierre connue, emplacements de l'objet) est vérifié
        /// par <c>ItemCatalog.CheckInstance</c>.
        /// </summary>
        public IReadOnlyList<string> Gems { get; }

        /// <summary>V3.20 (forge poussée) : rune gravée (identifiant d'objet « item.… » de la rune), ou null.</summary>
        public string? Rune { get; }

        /// <summary>
        /// Sous-lot V1.4 : l'instance diffère de l'objet de base (propriétés tirées, qualité, usure entamée ; V3.20 : amélioration, pierres,
        /// rune) : elle ne s'empile pas et ne part jamais à la place d'une copie de base (vente ou retrait par identifiant).
        /// </summary>
        public bool IsUnique => IsRolled || Quality != ItemQuality.Normal || SignedBy != null || Wear != null || IsForged;

        /// <summary>V3.20 : l'instance porte un travail de la forge poussée (amélioration, pierre sertie ou rune gravée).</summary>
        public bool IsForged => Upgrade > 0 || Gems.Count > 0 || Rune != null;

        public ItemStack(string item, int count, IEnumerable<RolledProperty>? properties = null, ItemQuality quality = ItemQuality.Normal, string? signedBy = null,
            int? wear = null, int upgrade = 0, IEnumerable<string>? gems = null, string? rune = null)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            Count = count;
            Properties = Frozen.ListOrEmpty(properties, nameof(properties));
            if (!Enum.IsDefined(typeof(ItemQuality), quality)) throw new ArgumentOutOfRangeException(nameof(quality));
            // Concours de pâtisserie (sauvegarde version 24) : un chef-d'œuvre est toujours signé ; une pâtisserie de concours (catalogue :
            // craftQuality) porte la marque de son pâtissier à toute qualité. L'accord avec le catalogue est vérifié par ItemCatalog.CheckInstance.
            if (quality == ItemQuality.Masterwork && signedBy is null)
                throw new ArgumentException("Un chef-d'œuvre est signé.", nameof(signedBy));
            if (wear < 0) throw new ArgumentOutOfRangeException(nameof(wear), wear, "Usure négative.");
            if (upgrade < 0 || upgrade > SaveValidator.MaxUpgrade)
                throw new ArgumentOutOfRangeException(nameof(upgrade), upgrade, $"Amélioration hors de [0, {SaveValidator.MaxUpgrade}].");
            Gems = Frozen.ListOrEmpty(gems, nameof(gems));
            if (Gems.Count > SaveValidator.MaxGems) throw new ArgumentException($"Au plus {SaveValidator.MaxGems} pierres serties.", nameof(gems));
            if (Gems.Any(g => g is null)) throw new ArgumentException("Pierre sertie nulle.", nameof(gems));
            Quality = quality;
            SignedBy = signedBy;
            Wear = wear;
            Upgrade = upgrade;
            Rune = rune;
        }

        /// <summary>Même instance avec une autre quantité.</summary>
        public ItemStack WithCount(int count) => new ItemStack(Item, count, Properties, Quality, SignedBy, Wear, Upgrade, Gems, Rune);

        /// <summary>Sous-lot V1.4 : même instance avec une autre usure (null : pleine).</summary>
        public ItemStack WithWear(int? wear) => new ItemStack(Item, Count, Properties, Quality, SignedBy, wear, Upgrade, Gems, Rune);

        /// <summary>Sous-lot V1.4 : même instance avec d'autres propriétés tirées (le reste gardé).</summary>
        public ItemStack WithProperties(IEnumerable<RolledProperty>? properties) => new ItemStack(Item, Count, properties, Quality, SignedBy, Wear, Upgrade, Gems, Rune);

        /// <summary>Sous-lot V1.4 : même instance avec une autre qualité (et sa signature : obligatoire pour un chef-d'œuvre, nulle sinon).</summary>
        public ItemStack WithQuality(ItemQuality quality, string? signedBy) => new ItemStack(Item, Count, Properties, quality, signedBy, Wear, Upgrade, Gems, Rune);

        /// <summary>V3.20 : même instance avec un autre niveau d'amélioration (le reste gardé).</summary>
        public ItemStack WithUpgrade(int upgrade) => new ItemStack(Item, Count, Properties, Quality, SignedBy, Wear, upgrade, Gems, Rune);

        /// <summary>V3.20 : même instance avec d'autres pierres serties (le reste gardé).</summary>
        public ItemStack WithGems(IEnumerable<string>? gems) => new ItemStack(Item, Count, Properties, Quality, SignedBy, Wear, Upgrade, gems, Rune);

        /// <summary>V3.20 : même instance avec une autre rune (null : aucune ; le reste gardé).</summary>
        public ItemStack WithRune(string? rune) => new ItemStack(Item, Count, Properties, Quality, SignedBy, Wear, Upgrade, Gems, rune);

        public bool Equals(ItemStack? other) => other != null && other.Item == Item && other.Count == Count && other.Properties.SequenceEqual(Properties)
            && other.Quality == Quality && other.SignedBy == SignedBy && other.Wear == Wear && other.Upgrade == Upgrade
            && other.Gems.SequenceEqual(Gems, StringComparer.Ordinal) && other.Rune == Rune;
        public override bool Equals(object? obj) => Equals(obj as ItemStack);
        public override int GetHashCode() => unchecked(StringComparer.Ordinal.GetHashCode(Item) * 31 + Count + Properties.Count * 7919 + (int)Quality * 131 + (Wear ?? -1) * 17
            + Upgrade * 1009 + Gems.Count * 499 + (Rune is null ? 0 : StringComparer.Ordinal.GetHashCode(Rune)));

        public override string ToString()
        {
            var parts = new List<string>();
            if (Properties.Count > 0) parts.Add(string.Join(", ", Properties));
            if (Quality != ItemQuality.Normal) parts.Add(Quality == ItemQuality.Superior ? "supérieure" : $"chef-d'œuvre de {SignedBy}");
            if (SignedBy != null && Quality != ItemQuality.Masterwork) parts.Add($"de la main de {SignedBy}");
            if (Wear is int w) parts.Add($"usure {w.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            if (Upgrade > 0) parts.Add("+" + Upgrade.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (Gems.Count > 0) parts.Add("serti " + string.Join(", ", Gems));
            if (Rune != null) parts.Add("gravé " + Rune);
            return parts.Count == 0 ? $"{Item} ×{Count}" : $"{Item} ×{Count} [{string.Join("; ", parts)}]";
        }
    }

    /// <summary>Sous-lot 12.5 : avancement d'une quête (étape en cours, ou <see cref="Done"/> ; compteur de l'objectif).</summary>
    public sealed class QuestProgress : IEquatable<QuestProgress>
    {
        /// <summary>Étape réservée d'une quête terminée.</summary>
        public const string Done = "done";

        /// <summary>
        /// Sous-lot V1.6 (sauvegarde en version 8) : étape réservée d'une quête dont toutes les étapes sont franchies et qui attend le choix
        /// de sa récompense (un objet parmi deux ou trois).
        /// </summary>
        public const string Reward = "reward";

        public bool IsChoosingReward => Step == Reward;

        public string Step { get; }

        /// <summary>Compteur de l'objectif de l'étape (créatures vaincues pendant l'étape) ; 0 sinon.</summary>
        public long Progress { get; }

        public bool IsDone => Step == Done;

        public QuestProgress(string step, long progress = 0)
        {
            Step = step ?? throw new ArgumentNullException(nameof(step));
            Progress = progress;
        }

        public bool Equals(QuestProgress? other) => other != null && other.Step == Step && other.Progress == Progress;
        public override bool Equals(object? obj) => Equals(obj as QuestProgress);
        public override int GetHashCode() => unchecked(StringComparer.Ordinal.GetHashCode(Step) * 31 + Progress.GetHashCode());
    }

    /// <summary>
    /// Sous-lot 12.5 (cadrage H1, H2, H3) : état narratif personnel du personnage : faits appris (acquis durables), avancement des quêtes,
    /// confiance des PNJ, journal des découvertes. Tout est trié (forme canonique).
    /// </summary>
    public sealed class SavedStory
    {
        public static readonly SavedStory Empty = new SavedStory();

        public IReadOnlyList<string> Facts { get; }
        public IReadOnlyDictionary<string, QuestProgress> Quests { get; }
        public IReadOnlyDictionary<string, int> Trust { get; }
        public IReadOnlyList<string> Discoveries { get; }

        /// <summary>Sous-lot V1.6 (version 8) : quête suivie (son objectif sur la carte), ou null.</summary>
        public string? Tracked { get; }

        /// <summary>Sous-lot V1.7 (version 10) : carte d'aventurier de la Guilde ; null tant que le personnage n'est pas inscrit.</summary>
        public SavedGuildCard? Guild { get; }

        /// <summary>
        /// Sous-lot V1.7 (version 10, relecture de la PR #79) : créatures rares de la guilde déjà vaincues (populations), inscrit ou non ; leur
        /// première victoire ne donne des points qu'une fois, et jamais plus tard si elle a eu lieu avant l'inscription. Ordre ordinal.
        /// </summary>
        public IReadOnlyList<string> Hunted { get; }

        /// <summary>Créatures rares gardées au plus.</summary>
        public const int MaxHunted = 256;

        /// <summary>
        /// Sous-lot V2.7 (version 15) : réputation auprès de chaque faction (« villagers », « guard », « rangers », « bandits »), non nulle,
        /// de <see cref="EdS.Data.Story.Reputations.Min"/> à <see cref="EdS.Data.Story.Reputations.Max"/> ; ordre ordinal. Vide : neutre partout.
        /// </summary>
        public IReadOnlyDictionary<string, int> Reputation { get; }

        /// <summary>
        /// Sous-lot V2.10 (version 16) : pour chaque fête (« festival.… »), le dernier jour du monde où le personnage a concouru (son concours
        /// est fermé ce jour-là) ; ordre ordinal. Vide : jamais concouru.
        /// </summary>
        public IReadOnlyDictionary<string, long> Festivals { get; }

        /// <summary>Sous-lot V2.10 : fêtes gardées au plus.</summary>
        public const int MaxFestivals = 16;

        /// <summary>Caractères au plus d'une clé de <c>story.festivals</c> (fête, ou « fête.piste » en histoire de schéma 16).</summary>
        public const int MaxFestivalKeyLength = 200;

        internal static readonly Regex FestivalKey = new Regex(@"^festival(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Sous-lot V2.10 : même histoire avec d'autres concours (le reste inchangé).</summary>
        public SavedStory WithFestivals(IReadOnlyDictionary<string, long> festivals) =>
            new SavedStory(Facts, Quests, Trust, Discoveries, Tracked, Guild, Hunted, Reputation, festivals);

        public SavedStory(IEnumerable<string>? facts = null, IReadOnlyDictionary<string, QuestProgress>? quests = null,
            IReadOnlyDictionary<string, int>? trust = null, IEnumerable<string>? discoveries = null, string? tracked = null, SavedGuildCard? guild = null,
            IEnumerable<string>? hunted = null, IReadOnlyDictionary<string, int>? reputation = null, IReadOnlyDictionary<string, long>? festivals = null)
        {
            var contests = (festivals ?? new Dictionary<string, long>()).OrderBy(t => t.Key, StringComparer.Ordinal).ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
            if (contests.Count > MaxFestivals || contests.Any(t => !FestivalKey.IsMatch(t.Key ?? string.Empty) || t.Value < 0 || t.Value > SavedEvent.MaxDay))
                throw new ArgumentException("Concours des fêtes hors du format des sauvegardes.", nameof(festivals));
            Festivals = Frozen.Dictionary(contests, nameof(festivals));
            Reputation = Frozen.Dictionary((reputation ?? new Dictionary<string, int>()).Where(t => t.Value != 0).OrderBy(t => t.Key, StringComparer.Ordinal)
                .ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal), nameof(reputation));
            Tracked = tracked;
            Guild = guild;
            Hunted = Frozen.List((hunted ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(h => h, StringComparer.Ordinal), nameof(hunted));
            Facts = Frozen.List((facts ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal), nameof(facts));
            Quests = Frozen.Dictionary((quests ?? new Dictionary<string, QuestProgress>()).OrderBy(q => q.Key, StringComparer.Ordinal)
                .ToDictionary(q => q.Key, q => q.Value, StringComparer.Ordinal), nameof(quests));
            Trust = Frozen.Dictionary((trust ?? new Dictionary<string, int>()).Where(t => t.Value != 0).OrderBy(t => t.Key, StringComparer.Ordinal)
                .ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal), nameof(trust));
            Discoveries = Frozen.List((discoveries ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal), nameof(discoveries));
        }
    }

    /// <summary>
    /// Sous-lot 12.2 : personnage persistant sauvegardé. Le niveau se déduit de l'expérience (progression du monde), les attributs de la
    /// classe et du niveau (cadrage Q20) : ils ne sont pas écrits. Le build (talents, compétences) est validé contre la classe et le niveau
    /// quand le personnage entre dans une zone.
    /// </summary>
    public sealed class SavedCharacter
    {
        public string Id { get; }
        public string ClassId { get; }
        public long Xp { get; }

        /// <summary>Rangs des talents, par identifiant (ordre ordinal).</summary>
        public IReadOnlyDictionary<string, int> Talents { get; }

        public IReadOnlyList<string> ActiveSkills { get; }
        public string? Ultimate { get; }
        public IReadOnlyList<string> PassiveSkills { get; }

        /// <summary>Sous-lot 12.3 : places occupées de l'inventaire, dans l'ordre (les places libres suivent).</summary>
        public IReadOnlyList<ItemStack> Inventory { get; }

        /// <summary>Sous-lot 12.3 : objet porté par emplacement (ordre ordinal des emplacements).</summary>
        public IReadOnlyDictionary<string, string> Equipment { get; }

        /// <summary>Sous-lot 12.5 : état narratif personnel (faits, quêtes, confiance, découvertes).</summary>
        public SavedStory Story { get; }

        /// <summary>Sous-lot 12.6 : expérience de chaque métier (séparée de celle du combat), non nulle, par identifiant (ordre ordinal).</summary>
        public IReadOnlyDictionary<string, long> Professions { get; }

        /// <summary>
        /// Sous-lot V1.1 : bourse du personnage, en pièces de cuivre (<see cref="Coins"/> : 100 cuivre font 1 argent, 100 argent font 1 or), de 0
        /// à <see cref="Coins.Max"/>.
        /// </summary>
        public long Money { get; }

        /// <summary>
        /// Sous-lot V1.3 : propriétés tirées des objets portés, par emplacement (seulement les emplacements dont l'objet en a ; ordre ordinal).
        /// Chaque emplacement cité porte un objet (<see cref="Equipment"/>).
        /// </summary>
        public IReadOnlyDictionary<string, IReadOnlyList<RolledProperty>> EquipmentProperties { get; }

        /// <summary>
        /// Sous-lot V1.4 : instance de chaque objet porté qui diffère de l'objet de base (propriétés tirées, qualité, usure), par emplacement
        /// (ordre ordinal) ; un emplacement absent porte l'objet de base. Chaque instance est celle de l'objet de <see cref="Equipment"/>.
        /// </summary>
        public IReadOnlyDictionary<string, ItemStack> EquipmentInstances { get; }

        /// <summary>
        /// Sous-lot V1.4 : fabrications tentées par le personnage (réussies ou ratées) : le compteur de la clé du tirage d'une fabrication
        /// (recette, jour, compteur), pour qu'une fabrication suivante ne refasse jamais le même tirage.
        /// </summary>
        public long Crafts { get; }

        /// <summary>
        /// Sous-lot V1.8c : bonus actifs (plat, élixir, huile ou pierre d'arme), au plus un par place, dans l'ordre des places, avec le temps
        /// qui leur reste en ticks logiques (arrêté hors ligne, gardé quand le personnage tombe).
        /// </summary>
        public IReadOnlyList<SavedBoon> Boons { get; }

        /// <summary>Sous-lot V2.5 (version 13) : registre des événements du monde du personnage, rangé par identifiant.</summary>
        public IReadOnlyList<SavedEvent> Events { get; }

        /// <summary>Sous-lot V2.5 : même personnage avec un autre registre des événements.</summary>
        public SavedCharacter WithEvents(IEnumerable<SavedEvent> events) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, events ?? throw new ArgumentNullException(nameof(events)), Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V2.6 (version 14) : cicatrices des failles restées ouvertes, rangées par identifiant.</summary>
        public IReadOnlyList<SavedScar> Scars { get; }

        /// <summary>Sous-lot V2.6 : même personnage avec d'autres cicatrices.</summary>
        public SavedCharacter WithScars(IEnumerable<SavedScar> scars) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, scars ?? throw new ArgumentNullException(nameof(scars)), Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V2.10 (version 16) : stock des marchands (lignes non vides, rangées par identifiant).</summary>
        public IReadOnlyList<SavedStock> Stock { get; }

        /// <summary>Sous-lot V2.10 : même personnage avec un autre stock des marchands.</summary>
        public SavedCharacter WithStock(IEnumerable<SavedStock> stock) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, stock ?? throw new ArgumentNullException(nameof(stock)), Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V2.16 (version 17) : aspect choisi pour le héros dans le créateur de personnage ; null tant que rien n'est choisi.</summary>
        public SavedLook? Look { get; }

        /// <summary>Compagnons (version 20) : la troupe du personnage (places, recrutés, actifs) ; vide par défaut.</summary>
        public SavedCompanions Companions { get; }

        public SavedCharacter WithCompanions(SavedCompanions companions) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, companions ?? throw new ArgumentNullException(nameof(companions)), Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Sous-lot V2.28d (2b) (version 22) : monture du personnage (<see cref="SaveValidator.Mounts"/> : « mount.cheval », le cheval des
        /// Vallons, donné à la fin du chapitre 1) ; null sans monture. Être en selle n'est pas gardé : une partie reprend à pied.
        /// </summary>
        public string? Mount { get; }

        /// <summary>Sous-lot V2.28d (2b) : même personnage avec une autre monture (null : aucune).</summary>
        public SavedCharacter WithMount(string? mount) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Pêche et carnet (version 21) : lancers et carnet des prises ; jamais null (vide tant que le personnage n'a pas pêché).</summary>
        public SavedFishing Fishing { get; }

        /// <summary>Pêche et carnet : même personnage avec une autre pêche.</summary>
        public SavedCharacter WithFishing(SavedFishing fishing) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, fishing ?? throw new ArgumentNullException(nameof(fishing)), Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Sous-lot V2.29 (2) (version 23) : cases explorées de la carte (brouillard dissipé), par zone à région : une chaîne hexadécimale
        /// (minuscules) dont le bit <c>colonne + rangée × colonnes</c> (octet par octet, bit de poids faible d'abord) dit qu'une case a été
        /// vue. Rangées par zone (ordre ordinal) ; vide par défaut.
        /// </summary>
        public IReadOnlyDictionary<string, string> Explored { get; }

        /// <summary>Sous-lot V2.29 (2) : même personnage avec d'autres cases explorées.</summary>
        public SavedCharacter WithExplored(IReadOnlyDictionary<string, string> explored) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, explored ?? throw new ArgumentNullException(nameof(explored)), Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Cartes à la taverne (version 25, décisions de Damien du 16 novembre 2026) : graine secrète des donnes, victoires, jeu rare remis,
        /// parties et gains du jour, partie en cours ; null tant que le personnage ne s'est jamais assis à une table.
        /// </summary>
        public SavedCards? Cards { get; }

        /// <summary>Cartes à la taverne : même personnage avec un autre état des cartes.</summary>
        public SavedCharacter WithCards(SavedCards? cards) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Les 12 fêtes d'Orsédia (version 27, décisions de Damien du 17 novembre 2026) : portefeuille de chaque fête, activités de l'édition en
        /// cours, récompenses, achats, titre de fête affiché ; vide tant que le personnage n'a rien gagné ni acheté.
        /// </summary>
        public SavedFeasts Feasts { get; }

        /// <summary>Les 12 fêtes d'Orsédia : même personnage avec d'autres fêtes.</summary>
        public SavedCharacter WithFeasts(SavedFeasts feasts) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, feasts ?? throw new ArgumentNullException(nameof(feasts)), Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Lieux reconstruits (version 28, décisions de Damien du 19 novembre 2026) : chantiers du personnage, par lieu ; vide tant qu'il n'a
        /// rien apporté à aucun chantier. Un lieu reconstruit le reste (jamais perdu).
        /// </summary>
        public SavedRebuilds Rebuilds { get; }

        /// <summary>Lieux reconstruits : même personnage avec d'autres chantiers.</summary>
        public SavedCharacter WithRebuilds(SavedRebuilds rebuilds) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, rebuilds ?? throw new ArgumentNullException(nameof(rebuilds)), Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Maison du joueur (version 29) : la maison achetée, ou null (pas encore de maison).</summary>
        public SavedHome? Home { get; }

        /// <summary>Maison du joueur : même personnage avec une autre maison (null : aucune).</summary>
        public SavedCharacter WithHome(SavedHome? home) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V2.42.1 (version 32) : autels purifiés du personnage (jour de la dernière purification par terre) ; vide : aucun.</summary>
        public SavedCorruption Corruption { get; }

        /// <summary>Sous-lot V2.42.1 : même personnage avec d'autres autels purifiés.</summary>
        public SavedCharacter WithCorruption(SavedCorruption corruption) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, corruption ?? throw new ArgumentNullException(nameof(corruption)), Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.17 (version 34) : bestiaire, hauts faits, bibliothèque, trophées remis et titre des collections affiché ; vide : rien.</summary>
        public SavedCollections Collections { get; }

        /// <summary>V3.17 : même personnage avec d'autres collections.</summary>
        public SavedCharacter WithCollections(SavedCollections collections) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption,
                collections ?? throw new ArgumentNullException(nameof(collections)), Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.17 (version 34) : sacs portés (objets du catalogue qui sont des sacs), dans l'ordre de leurs places ; vide : aucun.</summary>
        public IReadOnlyList<string> Bags { get; }

        /// <summary>V3.17 : même personnage avec d'autres sacs portés (l'inventaire est rangé à part : <c>Inventory.SaveInto</c>).</summary>
        public SavedCharacter WithBags(IEnumerable<string> bags) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections,
                bags ?? throw new ArgumentNullException(nameof(bags)), Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.19 (version 35) : exploration récompensée du personnage (découvertes faites, chasses en cours) ; vide : rien.</summary>
        public SavedExploration Exploration { get; }

        /// <summary>V3.19 : même personnage avec une autre exploration.</summary>
        public SavedCharacter WithExploration(SavedExploration exploration) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags,
                exploration ?? throw new ArgumentNullException(nameof(exploration)), Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.21 (version 37) : réveil renforcé de chaque donjon (réveils vaincus, réveil en cours) ; vide : rien.</summary>
        public SavedErance Erance { get; }

        /// <summary>V3.21 : même personnage avec un autre réveil renforcé.</summary>
        public SavedCharacter WithErance(SavedErance erance) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration,
                erance ?? throw new ArgumentNullException(nameof(erance)), Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.22 (version 38) : arène du camp du personnage (épreuves réussies, records, victoires, récompenses dues) ; vide : rien.</summary>
        public SavedArena Arena { get; }

        /// <summary>V3.22 : même personnage avec une autre arène.</summary>
        public SavedCharacter WithArena(SavedArena arena) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                arena ?? throw new ArgumentNullException(nameof(arena)), WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.23 (version 39) : boss du monde du personnage (occurrences en cours, dégâts laissés au village) ; vide : rien.</summary>
        public SavedWorldBosses WorldBosses { get; }

        /// <summary>V3.23 : même personnage avec d'autres boss du monde.</summary>
        public SavedCharacter WithWorldBosses(SavedWorldBosses worldBosses) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                Arena, worldBosses ?? throw new ArgumentNullException(nameof(worldBosses)), Chronicle, Heroic, Stalls, Rumors);

        /// <summary>V3.24.2 (version 43) : chronique du Bourg du personnage (exploits écrits et leur jour) ; vide : jamais tenue.</summary>
        public SavedChronicle Chronicle { get; }

        /// <summary>V3.24.4 (version 45) : Héroïque des donjons (records, course en cours, apparences portées) ; vide : rien.</summary>
        public SavedHeroic Heroic { get; }

        /// <summary>V3.24.4 : même personnage avec un autre état de l'Héroïque.</summary>
        public SavedCharacter WithHeroic(SavedHeroic heroic) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                Arena, WorldBosses, Chronicle, heroic ?? throw new ArgumentNullException(nameof(heroic)), Stalls, Rumors);

        /// <summary>V3.24.6 (version 46) : échoppes du personnage (pièces de sa main, échoppes louées) ; vide : aucune.</summary>
        public SavedStalls Stalls { get; }

        /// <summary>V3.24.6 : même personnage avec d'autres échoppes.</summary>
        public SavedCharacter WithStalls(SavedStalls stalls) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                Arena, WorldBosses, Chronicle, Heroic, stalls ?? throw new ArgumentNullException(nameof(stalls)), Rumors);

        /// <summary>V3.30.1 (version 50) : ce que les rumeurs retiennent du personnage (petits faits, ses mots, pistes entendues) ; vide : rien.</summary>
        public SavedRumors Rumors { get; }

        /// <summary>V3.30.1 : même personnage avec une autre mémoire des rumeurs.</summary>
        public SavedCharacter WithRumors(SavedRumors rumors) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                Arena, WorldBosses, Chronicle, Heroic, Stalls, rumors ?? throw new ArgumentNullException(nameof(rumors)));

        /// <summary>V3.24.2 : même personnage avec une autre chronique.</summary>
        public SavedCharacter WithChronicle(SavedChronicle chronicle) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance,
                Arena, WorldBosses, chronicle ?? throw new ArgumentNullException(nameof(chronicle)), Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V2.16 : même personnage avec un autre aspect (null : l'aspect par défaut du jeu).</summary>
        public SavedCharacter WithLook(SavedLook? look) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                Boons, Events, Scars, Stock, look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V1.8c : même personnage avec d'autres bonus actifs.</summary>
        public SavedCharacter WithBoons(IEnumerable<SavedBoon> boons) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts,
                boons ?? throw new ArgumentNullException(nameof(boons)), Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V1.4 : fabrications gardées au plus (plafond technique du compteur).</summary>
        public const long MaxCrafts = 1_000_000_000;

        /// <summary>Instance portée à l'emplacement <paramref name="slot"/> (l'objet de base s'il n'en a pas), ou null s'il est vide.</summary>
        public ItemStack? WornInstance(string slot) =>
            EquipmentInstances.TryGetValue(slot, out ItemStack instance) ? instance : Equipment.TryGetValue(slot, out string item) ? new ItemStack(item, 1) : null;

        public SavedCharacter(string id, string classId, long xp, IReadOnlyDictionary<string, int>? talents = null, IEnumerable<string>? activeSkills = null,
            string? ultimate = null, IEnumerable<string>? passiveSkills = null, IEnumerable<ItemStack>? inventory = null,
            IReadOnlyDictionary<string, string>? equipment = null, SavedStory? story = null, IReadOnlyDictionary<string, long>? professions = null,
            long money = 0, IReadOnlyDictionary<string, IReadOnlyList<RolledProperty>>? equipmentProperties = null,
            IReadOnlyDictionary<string, ItemStack>? equipmentInstances = null, long crafts = 0, IEnumerable<SavedBoon>? boons = null,
            IEnumerable<SavedEvent>? events = null, IEnumerable<SavedScar>? scars = null, IEnumerable<SavedStock>? stock = null, SavedLook? look = null,
            SavedCompanions? companions = null, SavedFishing? fishing = null, string? mount = null, IReadOnlyDictionary<string, string>? explored = null,
            SavedCards? cards = null, SavedFeasts? feasts = null, SavedRebuilds? rebuilds = null, SavedHome? home = null, SavedCorruption? corruption = null,
            SavedCollections? collections = null, IEnumerable<string>? bags = null,
            SavedExploration? exploration = null, SavedErance? erance = null, SavedArena? arena = null, SavedWorldBosses? worldBosses = null,
            SavedChronicle? chronicle = null, SavedHeroic? heroic = null, SavedStalls? stalls = null, SavedRumors? rumors = null)
        {
            Chronicle = chronicle ?? SavedChronicle.Empty;   // V3.24.2 (version 43)
            Heroic = heroic ?? SavedHeroic.Empty;   // V3.24.4 (version 45)
            Stalls = stalls ?? SavedStalls.Empty;   // V3.24.6 (version 46)
            Rumors = rumors ?? SavedRumors.Empty;   // V3.30.1 (version 50)
            Erance = erance ?? SavedErance.Empty;   // V3.21 (version 37)
            Arena = arena ?? SavedArena.Empty;   // V3.22 (version 38)
            WorldBosses = worldBosses ?? SavedWorldBosses.Empty;   // V3.23 (version 39)
            Collections = collections ?? SavedCollections.Empty;
            // V3.17 (version 34) : sacs portés, dans l'ordre de leurs places ; l'accord avec le catalogue (objets qui sont des sacs, places de
            // sacs) est vérifié quand la partie reprend (Inventory.From).
            Bags = Frozen.List(bags ?? Array.Empty<string>(), nameof(bags));
            if (Bags.Count > ItemValidator.MaxBagSlots || Bags.Any(b => !SaveValidator.IsItemId(b)))
                throw new ArgumentException("Sacs portés hors du format des sauvegardes.", nameof(bags));
            Corruption = corruption ?? SavedCorruption.Empty;
            Exploration = exploration ?? SavedExploration.Empty;   // V3.19 (version 35)
            Cards = cards;
            Feasts = feasts ?? SavedFeasts.Empty;
            Rebuilds = rebuilds ?? SavedRebuilds.Empty;
            Home = home;
            Companions = companions ?? SavedCompanions.Empty;
            Fishing = fishing ?? SavedFishing.Empty;
            // Relecture indépendante de la PR #184 : seule une monture connue (l'écrivain de la sauvegarde la recopie telle quelle).
            if (mount != null && !SaveValidator.Mounts.Contains(mount)) throw new ArgumentException($"Monture « {mount} » inconnue.", nameof(mount));
            Mount = mount;
            Explored = new SortedDictionary<string, string>(explored?.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal)
                ?? new Dictionary<string, string>(StringComparer.Ordinal), StringComparer.Ordinal);
            // Relecture indépendante de la PR #185 : seulement des cases explorées au format (l'écrivain les recopie telles quelles).
            if (Explored.Count > SaveValidator.MaxExploredZones || Explored.Any(e => !SaveValidator.IsExploredEntry(e.Key, e.Value)))
                throw new ArgumentException("Cases explorées hors du format des sauvegardes.", nameof(explored));
            Look = look;
            Stock = SavedStock.Canonical(stock);
            Events = SavedEvent.Canonical(events);
            Scars = SavedScar.Canonical(scars);
            Boons = SavedBoon.Canonical(boons);
            if (crafts < 0 || crafts > MaxCrafts) throw new ArgumentOutOfRangeException(nameof(crafts), crafts, $"Fabrications hors de [0, {MaxCrafts}].");
            Crafts = crafts;
            // Relecture de la PR #72 : une bourse hors bornes est refusée dès la construction (comme à la lecture d'une sauvegarde) ; une
            // partie ne peut donc jamais en porter une, et son affichage (Coins.Format) ne peut pas échouer.
            if (!Coins.IsValid(money)) throw new ArgumentOutOfRangeException(nameof(money), money, $"Bourse hors de [0, {Coins.Max}] cuivre.");
            Money = money;
            Story = story ?? SavedStory.Empty;
            Professions = Frozen.Dictionary((professions ?? new Dictionary<string, long>()).Where(p => p.Value != 0).OrderBy(p => p.Key, StringComparer.Ordinal)
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), nameof(professions));
            Inventory = Frozen.List(inventory ?? Array.Empty<ItemStack>(), nameof(inventory));
            Equipment = Frozen.Dictionary((equipment ?? new Dictionary<string, string>()).OrderBy(e => e.Key, StringComparer.Ordinal)
                .ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal), nameof(equipment));
            // Sous-lot V1.4 : les instances portées (propriétés, qualité, usure) ; les propriétés seules (forme du sous-lot V1.3) en font une
            // instance quand l'emplacement n'en a pas déjà une.
            var instances = new SortedDictionary<string, ItemStack>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ItemStack> e in equipmentInstances ?? new Dictionary<string, ItemStack>())
            {
                if (e.Value is null || !e.Value.IsUnique) continue;
                if (!Equipment.TryGetValue(e.Key, out string worn) || worn != e.Value.Item || e.Value.Count != 1)
                    throw new ArgumentException($"Instance « {e.Value.Item} » sans son objet à l'emplacement « {e.Key} ».", nameof(equipmentInstances));
                instances[e.Key] = e.Value;
            }
            foreach (KeyValuePair<string, IReadOnlyList<RolledProperty>> e in (equipmentProperties ?? new Dictionary<string, IReadOnlyList<RolledProperty>>())
                .Where(e => e.Value != null && e.Value.Count > 0))
            {
                if (!Equipment.TryGetValue(e.Key, out string worn))
                    throw new ArgumentException($"Propriétés tirées à l'emplacement vide « {e.Key} ».", nameof(equipmentProperties));
                if (!instances.ContainsKey(e.Key)) instances[e.Key] = new ItemStack(worn, 1, e.Value);
            }
            EquipmentInstances = Frozen.Dictionary(instances.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal), nameof(equipmentInstances));
            EquipmentProperties = Frozen.Dictionary(instances.Where(e => e.Value.IsRolled)
                .ToDictionary(e => e.Key, e => e.Value.Properties, StringComparer.Ordinal), nameof(equipmentProperties));
            Id = id ?? throw new ArgumentNullException(nameof(id));
            ClassId = classId ?? throw new ArgumentNullException(nameof(classId));
            Xp = xp;
            Talents = Frozen.Dictionary((talents ?? new Dictionary<string, int>()).OrderBy(t => t.Key, StringComparer.Ordinal)
                .ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal), nameof(talents));
            ActiveSkills = Frozen.List(activeSkills ?? Array.Empty<string>(), nameof(activeSkills));
            Ultimate = ultimate;
            PassiveSkills = Frozen.List(passiveSkills ?? Array.Empty<string>(), nameof(passiveSkills));
        }

        /// <summary>Même personnage avec une autre expérience.</summary>
        public SavedCharacter WithXp(long xp) => new SavedCharacter(Id, ClassId, xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Sous-lot 12.3 : même personnage avec un autre inventaire et un autre équipement. Sous-lot V1.3 : avec les propriétés tirées des objets
        /// portés (<paramref name="equipmentProperties"/>, aucune par défaut).
        /// </summary>
        public SavedCharacter WithItems(IEnumerable<ItemStack> inventory, IReadOnlyDictionary<string, string> equipment,
            IReadOnlyDictionary<string, IReadOnlyList<RolledProperty>>? equipmentProperties = null) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, inventory, equipment, Story, Professions, Money, equipmentProperties,
                null, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Sous-lot V1.4 : même personnage avec un autre inventaire et un autre équipement, chaque objet porté avec son instance
        /// (<paramref name="worn"/> : emplacement → instance ; une instance de base est écrite sous la forme simple).
        /// </summary>
        public SavedCharacter WithItems(IEnumerable<ItemStack> inventory, IReadOnlyDictionary<string, ItemStack> worn) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, inventory,
                (worn ?? throw new ArgumentNullException(nameof(worn))).ToDictionary(e => e.Key, e => e.Value.Item, StringComparer.Ordinal), Story, Professions, Money,
                null, worn, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot V1.4 : même personnage avec un autre compteur de fabrications.</summary>
        public SavedCharacter WithCrafts(long crafts) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot 12.5 : même personnage avec un autre état narratif.</summary>
        public SavedCharacter WithStory(SavedStory story) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, story, Professions, Money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Essai réaliste 6 : même personnage avec d'autres rangs de talent (le build est jugé contre la classe et le niveau par le
        /// validateur des builds, pas ici).
        /// </summary>
        public SavedCharacter WithTalents(IReadOnlyDictionary<string, int> talents) =>
            new SavedCharacter(Id, ClassId, Xp, talents ?? throw new ArgumentNullException(nameof(talents)), ActiveSkills, Ultimate, PassiveSkills, Inventory,
                Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot 12.6 : même personnage avec d'autres expériences de métier.</summary>
        public SavedCharacter WithProfessions(IReadOnlyDictionary<string, long> professions) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, professions, Money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>Sous-lot 12.9b : même personnage avec d'autres compétences équipées.</summary>
        public SavedCharacter WithSkills(IEnumerable<string> activeSkills, string? ultimate, IEnumerable<string> passiveSkills) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, activeSkills, ultimate, passiveSkills, Inventory, Equipment, Story, Professions, Money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);

        /// <summary>
        /// Sous-lot V1.1 : même personnage avec une autre bourse (en cuivre). Hors de [0, <see cref="Coins.Max"/>] : refusée
        /// (<see cref="ArgumentOutOfRangeException"/>, relecture de la PR #72) ; les opérations du jeu passent par <see cref="Coins.TryAdd"/>,
        /// qui refuse un dépassement.
        /// </summary>
        public SavedCharacter WithMoney(long money) =>
            new SavedCharacter(Id, ClassId, Xp, Talents, ActiveSkills, Ultimate, PassiveSkills, Inventory, Equipment, Story, Professions, money, null, EquipmentInstances, Crafts, Boons, Events, Scars, Stock, Look, Companions, Fishing, Mount, Explored, Cards, Feasts, Rebuilds, Home, Corruption, Collections, Bags, Exploration, Erance, Arena, WorldBosses, Chronicle, Heroic, Stalls, Rumors);
    }

    /// <summary>
    /// Sous-lot 12.1 (ARCHITECTURE_MONDE.md, section 6 ; cadrage Q10, tranche : fichier local) : sauvegarde du monde validée. Le personnage
    /// (12.2), son inventaire et son équipement (12.3), puis les quêtes s'y ajoutent, la version de format incrémentée à chaque ajout.
    /// </summary>
    public sealed class WorldSave
    {
        /// <summary>Zone où se trouve le joueur.</summary>
        public string Zone { get; }

        /// <summary>Temps du monde en ticks (le jour et la nuit s'en déduisent, jamais de l'horloge réelle).</summary>
        public long WorldTick { get; }

        /// <summary>Sessions de zone déjà jouées.</summary>
        public long Sessions { get; }

        /// <summary>Clés des événements consommables déjà attribués, triées (ordre ordinal), sans doublon.</summary>
        public IReadOnlyList<string> Consumed { get; }

        /// <summary>Sous-lot 12.2 : personnage du joueur ; null tant qu'aucun n'a été créé (nouvelle partie, ou sauvegarde de version 1).</summary>
        public SavedCharacter? Character { get; }

        /// <summary>La sauvegarde vient d'une version antérieure, mise à jour à la lecture (elle sera réécrite à la version courante).</summary>
        public bool Migrated { get; }

        /// <summary>Sous-lot V2.26 (version 18) : dernière session de chaque secteur de simulation autre que celui du cœur, ordre ordinal.</summary>
        public IReadOnlyDictionary<string, long> Sectors { get; }

        /// <summary>
        /// Sous-lot V2.28 (version 19) : où la partie reprend dans <see cref="Zone"/> (dernier point sûr approché et son secteur) ; null :
        /// à l'entrée de la zone (nouvelle partie, sauvegarde de version 18 ou antérieure).
        /// </summary>
        public SavedResume? Resume { get; }

        /// <summary>Sous-lot V2.28 : la même sauvegarde, reprise à <paramref name="resume"/> (null : à l'entrée de la zone).</summary>
        public WorldSave WithResume(SavedResume? resume) => new WorldSave(Zone, WorldTick, Sessions, Consumed, Character, Migrated, Sectors, resume);

        /// <remarks>Sous-lot V2.26 (version 18) : les clés de mort (<see cref="SaveValidator.IsDeathKey"/>) ne sont pas gardées : une sauvegarde
        /// ferme sa session, et la partie reprendra dans une session nouvelle.</remarks>
        public WorldSave(string zone, long worldTick, long sessions, IEnumerable<string> consumed, SavedCharacter? character = null, bool migrated = false,
            IEnumerable<KeyValuePair<string, long>>? sectors = null, SavedResume? resume = null)
        {
            Resume = resume;
            var map = new SortedDictionary<string, long>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, long> s in sectors ?? Array.Empty<KeyValuePair<string, long>>())
            {
                if (!SaveValidator.IsSectorName(s.Key) || s.Value < 1 || s.Value > SaveValidator.MaxWorldTick || map.ContainsKey(s.Key))
                    throw new ArgumentException($"Session de secteur « {s.Key} » invalide.", nameof(sectors));
                map[s.Key] = s.Value;
            }
            if (map.Count > SaveValidator.MaxSectors) throw new ArgumentException($"{map.Count} secteurs, au plus {SaveValidator.MaxSectors}.", nameof(sectors));
            Sectors = map;
            Character = character;
            Migrated = migrated;
            Zone = zone ?? throw new ArgumentNullException(nameof(zone));
            WorldTick = worldTick;
            Sessions = sessions;
            Consumed = Frozen.List((consumed ?? throw new ArgumentNullException(nameof(consumed))).Where(k => !SaveValidator.IsDeathKey(k))
                .Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal), nameof(consumed));
        }
    }

    /// <summary>Résultat d'une lecture de sauvegarde : la sauvegarde validée, ou le rapport qui explique pourquoi pas.</summary>
    public sealed class SaveLoadResult
    {
        public ValidationReport Report { get; }
        public WorldSave? Save { get; }
        public bool IsValid => Save != null;

        internal SaveLoadResult(ValidationReport report, WorldSave? save)
        {
            Report = report;
            Save = save;
        }
    }

    /// <summary>
    /// Validateur unique des sauvegardes (<c>kind: "save"</c>, sous-lot 12.1). Une version antérieure ou postérieure est refusée avec son
    /// chemin (pré-alpha : la tranche n'a pas encore de joueurs à migrer ; les migrations arriveront avec les premiers testeurs, Q10).
    /// </summary>
    public static class SaveValidator
    {
        public const string Kind = "save";

        /// <summary>
        /// Version 1 (sous-lot 12.1) : <c>data.zone</c>, <c>data.worldTick</c>, <c>data.sessions</c>, <c>data.consumed</c>. Version 2 (sous-lot
        /// 12.2) : <c>data.character</c> obligatoire (null ou le personnage : <c>id</c>, <c>class</c>, <c>xp</c>, <c>talents</c>,
        /// <c>activeSkills</c>, <c>ultimate</c>, <c>passiveSkills</c>). Une sauvegarde de version 1 est mise à jour à la lecture (personnage
        /// nul) ; une version postérieure est refusée. Version 3 (sous-lot 12.3) : <c>inventory</c> (places occupées : <c>item</c>,
        /// <c>count</c>) et <c>equipment</c> (objet par emplacement) obligatoires dans le personnage ; une sauvegarde de version 2 est mise à
        /// jour (inventaire et équipement vides). Version 4 (sous-lot 12.5) : <c>story</c> obligatoire dans le personnage (<c>facts</c>,
        /// <c>quests</c>, <c>trust</c>, <c>discoveries</c>) ; une sauvegarde de version 3 est mise à jour (histoire vierge).
        /// Version 5 (sous-lot 12.6) : <c>professions</c> obligatoire dans le personnage (expérience non nulle de chaque métier) ; une
        /// sauvegarde de version 4 est mise à jour (aucun métier). Version 6 (sous-lot V1.1) : <c>money</c> obligatoire dans le personnage
        /// (bourse en pièces de cuivre, de 0 à <see cref="Coins.Max"/>) ; une sauvegarde de version 5 est mise à jour (bourse vide). Les points
        /// sûrs découverts (voyage rapide) sont des clés du registre des événements consommés (<c>zone.vallons/safe/place_du_bourg</c>), déjà
        /// gardé depuis la version 1. Version 7 (sous-lot V1.2) : l'équipement suit les 18 places du catalogue (deux anneaux <c>ring_1</c> et
        /// <c>ring_2</c>, deux reliques, l'Éclat du Seuil <c>shard</c>, l'outil <c>tool</c>…), forme inchangée ; une sauvegarde de version 6
        /// est lue telle quelle (ses emplacements <c>weapon</c>, <c>shield</c>, <c>chest</c>, <c>neck</c> gardent leur nom) et mise à jour : à la
        /// reprise, ses places obligatoires vides reçoivent leur objet (<c>Inventory.FillRequired</c>). Le numéro change pour qu'un programme
        /// antérieur refuse d'emblée une sauvegarde aux nouvelles places au lieu de la croire incohérente. Version 8 (sous-lot V1.6) :
        /// <c>tracked</c> obligatoire dans l'histoire (quête suivie, en cours, ou null) et étape réservée <c>reward</c> (récompense au choix en
        /// attente, <see cref="QuestProgress.Reward"/>) ; une sauvegarde de version 7 ou antérieure est mise à jour (aucune quête suivie) et
        /// n'a pas d'étape <c>reward</c> (refusée à <c>quests.&lt;id&gt;.step</c>, comme <c>tracked</c>). Version 9 (sous-lot V1.3) : <b>instance d'objet</b> : une place de l'inventaire peut porter <c>properties</c>
        /// (propriétés tirées : <c>id</c> « property.… », <c>value</c> entière ; quantité 1), et un emplacement d'équipement peut s'écrire
        /// <c>{ "item": …, "properties": […] }</c> au lieu du seul identifiant ; les noms <c>quality</c> et <c>wear</c> d'une instance sont
        /// réservés au sous-lot V1.4 (refusés). Une sauvegarde de version 8 ou antérieure est lue telle quelle (objets de base, sans propriétés) et mise à jour.
        /// Version 10 (sous-lot V1.7, <see cref="GuildCardSince"/>) : <c>guild</c> facultatif dans l'histoire (la carte d'aventurier ; absent
        /// tant que le personnage n'est pas inscrit) et <c>hunted</c> facultatif (créatures rares déjà vaincues) ; une sauvegarde de version 9
        /// ou antérieure est mise à jour (pas de carte) et n'a ni <c>guild</c> ni <c>hunted</c> (refusés, champs inconnus).
        /// Version 11 (sous-lot V1.4, <see cref="ItemStateSince"/>) : une instance d'objet (place de l'inventaire ou objet porté) peut porter
        /// <c>quality</c> (« superior », « masterwork » ; normale : absente), <c>signedBy</c> (le personnage qui a signé un chef-d'œuvre,
        /// obligatoire pour lui seul) et <c>wear</c> (solidité qui reste ; pleine : absente) ; un objet porté peut s'écrire sous sa forme
        /// d'instance pour une qualité ou une usure seules ; <c>crafts</c> obligatoire dans le personnage (fabrications tentées). Une sauvegarde
        /// de version 10 ou antérieure est lue telle quelle (carte de guilde comprise ; usure pleine, qualité normale, aucune fabrication) et
        /// mise à jour ; elle n'a aucun de ces champs (refusés, champ inconnu).
        /// Version 12 (sous-lot V1.8c, <see cref="BoonsSince"/>) : <c>boons</c> obligatoire dans le personnage : bonus actifs (plat, élixir,
        /// huile ou pierre d'arme), une liste éventuellement vide, au plus un par place, dans l'ordre des places (« meal », « elixir »,
        /// « weapon ») ; chacun <c>{ "kind", "item", "ticks" }</c>, le temps qui reste en ticks logiques, de 1 à <see cref="BoonKinds.MaxTicks"/>.
        /// Une sauvegarde de version 11 ou antérieure est lue telle quelle (aucun bonus) et mise à jour ; elle n'a pas de <c>boons</c> (refusé,
        /// champ inconnu). L'accord de chaque bonus avec le catalogue (objet de bonus de cette place) est vérifié quand la partie reprend.
        /// </summary>
        /// <remarks>Version 13 (sous-lot V2.5, <see cref="EventsSince"/>) : <c>events</c> obligatoire dans le personnage : le registre des
        /// événements du monde (une liste éventuellement vide, rangée par identifiant ; chaque ligne <c>{ "id", "won", "lost", "last", "outcome" }</c>,
        /// <c>owed</c> facultatif ; voir <see cref="SavedEvent"/>). Une sauvegarde de version 12 ou antérieure est lue telle quelle (registre vide)
        /// et mise à jour ; elle n'a pas d'<c>events</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 14 (sous-lot V2.6, <see cref="ScarsSince"/>) : <c>scars</c> obligatoire dans le personnage : les cicatrices des failles
        /// restées ouvertes (une liste éventuellement vide, rangée par identifiant ; chaque ligne <c>{ "id", "stage", "since", "born" }</c> ; voir
        /// <see cref="SavedScar"/>). Une sauvegarde de version 13 ou antérieure est lue telle quelle (aucune cicatrice) et mise à jour ; elle n'a
        /// pas de <c>scars</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 15 (sous-lot V2.7, <see cref="ReputationSince"/>) : <c>reputation</c> obligatoire dans l'histoire : la réputation
        /// auprès de chaque faction (objet « faction : valeur », éventuellement vide ; factions de <see cref="EdS.Data.Story.Reputations.Factions"/>,
        /// valeurs non nulles de −1000 à 1000, ordre ordinal). Une sauvegarde de version 14 ou antérieure est lue telle quelle (neutre partout)
        /// et mise à jour ; elle n'a pas de <c>reputation</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 16 (sous-lot V2.10, <see cref="StockSince"/>, marchands vivants et fêtes) : <c>stock</c> facultatif dans le
        /// personnage (absent quand tous les marchands sont pleins ; lignes <c>{ "id", "bought", "resold", "day" }</c> rangées par identifiant,
        /// voir <see cref="SavedStock"/>) et <c>festivals</c> facultatif dans l'histoire (objet « fête : jour du dernier concours », ordre
        /// ordinal). Une sauvegarde de version 15 ou antérieure est lue telle quelle (stocks pleins, aucun concours) et mise à jour ; elle n'a
        /// ni <c>stock</c> ni <c>festivals</c> (refusés, champs inconnus).</remarks>
        /// <remarks>Version 17 (sous-lot V2.16, <see cref="LookSince"/>, créateur de personnage) : <c>look</c> facultatif dans le personnage (absent
        /// tant que le joueur n'a rien choisi ; objet <c>{ "body", "hair", "beard", "dark", "hairTone", "palette" }</c>, voir <see cref="SavedLook"/>).
        /// Une sauvegarde de version 16 ou antérieure est lue telle quelle (aspect par défaut) et mise à jour ; elle n'a pas de <c>look</c> (refusé,
        /// champ inconnu).</remarks>
        /// <remarks>Version 18 (sous-lot V2.26, <see cref="SectorsSince"/>, secteurs de simulation ; PLAN_GRANDE_CARTE.md § 2.4) : le registre
        /// (<c>consumed</c>) ne garde plus aucune clé de mort (« zone.vallons/3/death/loup1 », « zone.vallons/s08_05/1/death/loup1 ») : elles ne
        /// protègent que contre un rejeu dans leur session, et une partie reprend toujours dans une session nouvelle ; elles sont purgées à la
        /// fermeture d'une session (refusées dans un fichier de version 18). <c>sectors</c> facultatif : dernière session de chaque secteur de
        /// simulation (le cœur seulement s'il a été rouvert) (objet « s08_05 : session », de 1 à <see cref="MaxWorldTick"/>, ordre ordinal, au plus
        /// <see cref="MaxSectors"/>). Une sauvegarde de version 17 ou antérieure est lue, ses clés de mort purgées, et mise à jour ; elle n'a pas
        /// de <c>sectors</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 19 (sous-lot V2.28, <see cref="ResumeSince"/>, reprise au dernier point sûr ; PLAN_GRANDE_CARTE.md § 3) :
        /// <c>resume</c> facultatif : <c>{ "safePoint", "sector" }</c>, le dernier point sûr approché dans la zone de la sauvegarde (identifiant
        /// local, <see cref="IsSafePointId"/>) et, pour une zone à région, son secteur de simulation (« s07_06 », facultatif). La partie y
        /// reprend ; sans lui, à l'entrée de la zone. Une sauvegarde de version 18 ou antérieure est lue telle quelle (reprise à l'entrée) et
        /// mise à jour ; elle n'a pas de <c>resume</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 20 (compagnons, <see cref="CompanionsSince"/>, décisions de Damien du 14 novembre 2026) : <c>companions</c> facultatif
        /// dans le personnage (absent quand il n'a recruté personne) : <c>{ "slots", "recruited", "active" }</c> ; places ouvertes (1 ou 2),
        /// compagnons recrutés <c>{ "id", "bond", "approval", "trait", "down" }</c> rangés par identifiant (au plus
        /// <see cref="SavedCompanions.MaxRecruited"/>), actifs dans l'ordre des places (au plus les places, recrutés, distincts). Voir
        /// <see cref="SavedCompanions"/> ; <c>former</c> facultatif (anciens mercenaires : <c>id</c>, <c>approval</c>, <c>trait</c> ; décision de
        /// Damien du 15 novembre 2026). Migration : une sauvegarde de version 19 ou antérieure est lue telle quelle (aucun compagnon, une
        /// place) et mise à jour ; elle n'a pas de <c>companions</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 21 (pêche et carnet, <see cref="FishingSince"/>, vague 4) : <c>fishing</c> facultatif dans le personnage :
        /// <c>{ "casts", "log": [ { "fish", "count", "best" } ] }</c> (lancers réglés, de 0 à <see cref="SavedFishing.MaxCasts"/> ; carnet des
        /// prises, au plus <see cref="SavedFishing.MaxLog"/> espèces distinctes, rangées par objet ; <c>best</c> : plus grande prise en cm, de 1 à
        /// <see cref="SavedFishing.MaxCm"/>) ; absent tant que le personnage n'a pas pêché. Une sauvegarde de version 20 ou antérieure est lue
        /// telle quelle (aucune pêche) et mise à jour ; elle n'a pas de <c>fishing</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 22 (sous-lot V2.28d (2b), <see cref="MountSince"/>, monture) : <c>mount</c> facultatif dans le personnage (absent
        /// sans monture) : l'identifiant d'une monture connue (<see cref="Mounts"/>). Être en selle n'est pas gardé (la partie reprend à pied).
        /// Migration : une sauvegarde de version 21 ou antérieure est lue telle quelle (sans monture ; elle est donnée au chargement si le
        /// chapitre 1 est fini) et mise à jour ; elle n'a pas de <c>mount</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 23 (sous-lot V2.29 (2), <see cref="ExploredSince"/>, brouillard de carte) : <c>explored</c> facultatif dans le
        /// personnage : <c>{ "zone.…": "hex" }</c>, au plus <see cref="MaxExploredZones"/> zones, chaîne hexadécimale en minuscules, de longueur
        /// paire, de 2 à <see cref="MaxExploredHex"/> caractères (bits des cases vues, voir <see cref="SavedCharacter.Explored"/>). Une sauvegarde
        /// de version 22 ou antérieure est lue telle quelle (rien d'exploré) et mise à jour ; elle n'a pas d'<c>explored</c> (champ inconnu).</remarks>

        /// <summary>Sous-lot V2.29 (2) : version où les cases explorées (<c>explored</c>) entrent dans la sauvegarde.</summary>
        public const int ExploredSince = 23;

        /// <summary>Sous-lot V2.29 (2) : zones au plus dans <c>explored</c>.</summary>
        public const int MaxExploredZones = 16;

        /// <summary>Sous-lot V2.29 (2) : caractères au plus d'une chaîne d'<c>explored</c> (64 × 64 cases, 512 octets).</summary>
        public const int MaxExploredHex = 1024;

        /// <summary>Sous-lot V2.28d (2b) : version où la monture du personnage (<c>mount</c>) entre dans la sauvegarde.</summary>
        public const int MountSince = 22;

        /// <summary>Sous-lot V2.28d (2b) : montures connues (une seule pour l'instant : le cheval des Vallons, 13 m/s).</summary>
        public static readonly IReadOnlyList<string> Mounts = Array.AsReadOnly(new[] { "mount.cheval", StagMount });   // V3.24.1 : le Cerf d'Aube (version 42)
        /// <remarks>Version 24 (concours de pâtisserie ; la version 23 est celle du brouillard de carte, PR #185, <see cref="BakerMarkSince"/>, décision de Damien du 15 novembre 2026) : la signature
        /// <c>signedBy</c> d'une instance n'est plus réservée au chef-d'œuvre : une pâtisserie de concours (objet du catalogue marqué
        /// <c>craftQuality</c>) porte la marque du personnage qui l'a cuite à toute qualité (normale : <c>{ "item", "signedBy" }</c> ;
        /// supérieure : <c>{ "item", "quality": "superior", "signedBy" }</c>). Un chef-d'œuvre reste toujours signé ; l'accord avec le
        /// catalogue (seule une pâtisserie de concours est signée hors chef-d'œuvre) est vérifié quand la partie reprend. Une sauvegarde de
        /// version 23 ou antérieure est lue telle quelle et mise à jour ; une signature hors chef-d'œuvre y est refusée.</remarks>
        /// <remarks>Version 25 (cartes à la taverne, <see cref="CardsSince"/>, décisions de Damien du 16 novembre 2026) : <c>cards</c>
        /// facultatif dans le personnage (absent tant qu'il ne s'est jamais assis à une table) : <c>{ "secret", "wins", "deck", "day", "played",
        /// "gained", "game" }</c> plus <c>seats</c> ; graine secrète des donnes (16 chiffres hexadécimaux en minuscules), assises
        /// comptées depuis toujours (de 0 à <see cref="SavedCards.MaxSeats"/> ; elles changent la donne à chaque assise), victoires (de 0 à
        /// <see cref="SavedCards.MaxWins"/>), jeu rare remis (seulement après <see cref="SavedCards.VictoriesForReward"/> victoires), jour des
        /// compteurs, parties du jour par PNJ (« npc.… » : 1 à <see cref="SavedCards.MaxGamesPerDay"/>, au plus
        /// <see cref="SavedCards.MaxOpponents"/>), gains du jour (0 à <see cref="SavedCards.DailyCap"/>), partie en cours facultative
        /// <c>{ "npc", "style", "day", "game", "stake", "moves" }</c> (voir <see cref="SavedCardGame"/>). Une sauvegarde de version 24 ou
        /// antérieure est lue telle quelle (jamais joué aux cartes) et mise à jour ; elle n'a pas de <c>cards</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 26 (titre actif, <see cref="CardTitleSince"/>, décision de Damien du 16 novembre 2026, vers 14 h) : <c>shown</c>
        /// facultatif dans <c>cards</c> (vrai : le titre « As des Trois Feux » est affiché sous le nom ; seulement après
        /// <see cref="SavedCards.VictoriesForReward"/> victoires, et jamais avec un titre de guilde affiché). Une sauvegarde de version 25 ou
        /// antérieure est lue telle quelle (aucun titre des cartes affiché) et mise à jour ; elle n'a pas de <c>shown</c> (refusé, champ inconnu).</remarks>
        /// <remarks>Version 27 (les 12 fêtes d'Orsédia, <see cref="FeastsSince"/>, décisions de Damien du 17 novembre 2026) : <c>feasts</c>
        /// facultatif dans le personnage (<c>shown</c> : fête dont le titre est affiché ; <c>wallets</c> : par fête, <c>coins</c>, <c>edition</c>
        /// et <c>done</c> ensemble, <c>wins</c>, <c>bought</c>, <c>editions</c>, <c>owned</c>, <c>dishes</c> ; voir <see cref="SavedFeasts"/>).
        /// Une sauvegarde de version 26 ou antérieure est lue telle quelle (aucune fête) et mise à jour ; elle n'a pas de <c>feasts</c>.</remarks>
        /// <remarks>Version 28 (lieux reconstruits, <see cref="RebuildsSince"/>, sous-lot V2.43.1, décisions de Damien du 19 novembre 2026) :
        /// <c>rebuilds</c> facultatif dans le personnage (absent tant qu'il n'a rien apporté à aucun chantier) : par lieu,
        /// <c>{ "stage", "given" }</c> : paliers finis et ce qui a été apporté aux besoins du palier en cours (voir <see cref="SavedRebuild"/>).
        /// L'accord avec le catalogue des chantiers est vérifié quand la partie reprend. Une sauvegarde de version 27 ou antérieure est lue
        /// telle quelle (tous les lieux en ruine) et mise à jour ; elle n'a pas de <c>rebuilds</c>.</remarks>
        /// <remarks>Version 29 (maison du joueur, <see cref="HomeSince"/>, sous-lot V2.53.1, décisions de Damien du 20 novembre 2026) :
        /// <c>home</c> facultatif dans le personnage (absent tant que la maison n'est pas achetée) : <c>{ "stage", "given", "placed",
        /// "chest" }</c> : paliers d'agrandissement finis, apports au palier en cours, meubles posés (<c>{ "piece", "x", "z", "turn" }</c>, en
        /// cases de 0,25 m, rangés par case) et places du coffre (comme l'inventaire). Voir <see cref="SavedHome"/>. L'accord avec le catalogue
        /// est vérifié quand la partie reprend. Une sauvegarde de version 28 ou antérieure est lue telle quelle (pas de maison) et mise à
        /// jour ; elle n'a pas de <c>home</c>.</remarks>
        /// <remarks>Version 30 (jour du dernier échec d'un événement, <see cref="EventLostDaySince"/>, revue Codex de la PR #240, V2.41.1) :
        /// <c>lostDay</c> facultatif sur une ligne du registre des événements (<c>events[]</c>) : jour du monde de la dernière occurrence manquée,
        /// entre 0 et <c>last</c>, avec au moins un échec ; écrit seulement s'il est connu. Le contrecoup d'un pillage dure ainsi ses jours
        /// même si une occurrence plus récente est réussie. Une sauvegarde de version 29 ou antérieure est lue telle quelle (jour inconnu : le
        /// contrecoup suit la dernière issue, comme avant) et mise à jour ; elle n'a pas de <c>lostDay</c>.</remarks>
        /// <remarks>Version 31 (quête de reprise au fort, <see cref="EventRecoveredSince"/>, sous-lot V2.41.3, décision de Damien du 21 novembre
        /// 2026) : <c>recovered</c> facultatif sur une ligne du registre des événements : coffres repris au fort après le dernier pillage
        /// (masque de 1 à 255, bit k pour le coffre k), seulement avec <c>lostDay</c> ; écrit seulement s'il n'est pas nul. Une sauvegarde de
        /// version 30 ou antérieure est lue telle quelle (aucun coffre repris) et mise à jour ; elle n'a pas de <c>recovered</c>. Aussi
        /// <c>recoveredOnce</c> facultatif (écrit seulement vrai, avec au moins un pillage) : une reprise complète a déjà été faite (les suivantes
        /// ne donnent que la prime, décision de Damien du 21 novembre 2026).</remarks>
                /// <summary>Coffres repris : version où <c>recovered</c> entre dans le registre des événements.</summary>
        public const int EventRecoveredSince = 31;

        /// <remarks>Version 32 (corruption qui s'étend et recule, <see cref="CorruptionSince"/>, sous-lot V2.42.1) : <c>corruption</c>
        /// facultatif dans le personnage (absent tant qu'aucun autel n'est purifié) : par terre (<c>corruption.json</c>, ordre ordinal), le jour
        /// du monde de la dernière purification de son autel. Une sauvegarde de version 31 ou antérieure est lue telle quelle (aucun autel
        /// purifié) et mise à jour ; elle n'a pas de <c>corruption</c>.
        /// Version 33 (défi de la source, sous-lot V2.42.3, décision de Damien du 21 novembre 2026) : même
        /// forme ; <c>corruption</c> peut aussi garder la source (son identifiant dans <c>corruption.json</c>) : le jour de la dernière défaite
        /// de son gardien, d'où part le répit de toute la région. Une version 32 n'a jamais écrit la source (elle ne se purifiait pas) : elle
        /// est lue telle quelle et mise à jour.</remarks>
        /// <remarks>Version 34 (V3.17, collections des Vallons, <see cref="CollectionsSince"/>) : <c>collections</c> facultatif dans le personnage
        /// (absent tant qu'il est vide) : <c>{ "bestiary": { "species.…": victoires }, "exploits": [ … ], "books": [ … ], "trophies": [ … ],
        /// "shown": "title.…" }</c>, chaque champ facultatif (absent : vide), listes triées sans doublon (voir <see cref="SavedCollections"/>) ;
        /// un seul titre affiché en tout (pas avec celui de la guilde, des cartes ou d'une fête). <c>bags</c> facultatif (absent sans sac) : les
        /// sacs portés, objets « item.… » dans l'ordre de leurs places, au plus <see cref="ItemValidator.MaxBagSlots"/>. L'accord avec les
        /// catalogues (objets qui sont des sacs, places, entrées des collections) est vérifié quand la partie reprend. Une sauvegarde de version 33
        /// ou antérieure est lue telle quelle (rien rassemblé, aucun sac) et mise à jour ; elle n'a ni <c>collections</c> ni <c>bags</c>.</remarks>
        /// <remarks>Version 35 (exploration récompensée, <see cref="ExplorationSince"/>, V3.19) : <c>exploration</c> facultatif dans le
        /// personnage (absent tant que rien n'est découvert) : <c>done</c> (clés des découvertes faites, « treasure.… », « stone.… »,
        /// « map.… », « puzzle.… », « hunt.… », en ordre ordinal) et <c>hunts</c> (étape de chaque chasse en cours). Une sauvegarde de
        /// version 33 ou antérieure est lue telle quelle (rien de découvert) et mise à jour. Une sauvegarde de version 34 (collections, V3.17) est
        /// lue telle quelle et mise à jour de même. La version 35 suit la 34 de la PR #363 ; la PR #367 (forge poussée) prenait aussi 35 : la
        /// dernière fusionnée renumérote (règle des numéros du plan des Vallons au max), d'où la version 36 de la forge.</remarks>
        /// <remarks>Version 36 (forge poussée, V3.20, <see cref="ForgeSince"/>, chaînée après la 35 de l'exploration) : une instance d'objet
        /// (place du sac, objet porté, coffre de la maison) peut porter <c>upgrade</c> (niveau d'amélioration, de 1 à <see cref="MaxUpgrade"/> ;
        /// absent : aucune), <c>gems</c> (pierres serties, identifiants d'objets, de 1 à <see cref="MaxGems"/>) et <c>rune</c> (rune gravée,
        /// identifiant d'objet). Leur accord avec le catalogue (forge du catalogue des objets : emplacements, pierres, runes) est vérifié quand la
        /// partie reprend. Une sauvegarde de version 35 ou antérieure est lue telle quelle (aucune instance travaillée ; collections, sacs et
        /// exploration gardés) et mise à jour ; avant la version 36, ces trois champs sont inconnus.</remarks>
        /// <remarks>Version 38 (V3.22, arène du camp, <see cref="ArenaSince"/>, chaînée après la 37 des donjons) : <c>arena</c> facultatif dans
        /// le personnage (absent tant qu'aucune épreuve n'est réussie) : <c>{ "cleared": [ … ], "best": { épreuve : ms }, "wins": { épreuve :
        /// victoires }, "paid": { épreuve : jour }, "owed": [ … ] }</c> (voir <see cref="SavedArena"/>). Une sauvegarde de version 37 ou
        /// antérieure est lue telle quelle (aucune épreuve réussie) et mise à jour ; avant la version 38, <c>arena</c> est inconnu.
        /// Version 37 (donjons au max, <see cref="EranceSince"/>, V3.21, chaînée après la 36 de la forge) : <c>erance</c> facultatif
        /// dans le personnage (absent tant qu'aucun donjon ne s'est éveillé) : <c>{ "donjon": { "wins": n, "day": jour, "active": rang } }</c>
        /// (réveils renforcés vaincus, jour du monde du dernier, rang du réveil en cours), donjons en ordre ordinal. Une sauvegarde de version 36
        /// ou antérieure est lue telle quelle (aucun réveil ; pièces forgées, exploration, collections et sacs gardés) et mise à jour ; avant la
        /// version 37, <c>erance</c> est inconnu.</remarks>
        /// <remarks>Version 39 (V3.23, boss du monde, <see cref="WorldBossesSince"/>) : <c>worldBosses</c> facultatif dans le personnage (absent
        /// tant qu'il est vide) : <c>occurrences</c> (état capturé de chaque occurrence en cours d'un boss du monde : temps serveur, étape, vie,
        /// participation, place et chemin en unités brutes, trois flux tirés « état:incrément ») et <c>damages</c> (objectifs brisés à réparer,
        /// « boss.cible.objectif »). Chaînée après la 38 de l'arène (PR #372, V3.22).
        /// Une sauvegarde de version 38 ou antérieure est lue telle quelle (aucune occurrence gardée : rejouée depuis ses signes ; aucun dégât ;
        /// arène, réveils renforcés, pièces forgées et exploration gardés) et mise à jour.</remarks>
        /// <remarks>Version 40 (V3.23.11, <see cref="ResumePositionSince"/>, décision de Damien du 15 décembre 2026 : « Oui ajoute la ») :
        /// <c>position</c> facultatif dans <c>resume</c> : <c>{ "at": [x, z], "facing": [x, z] }</c>, la place exacte où le personnage reprend
        /// dans la zone de la sauvegarde (<c>data.zone</c>, une zone du dehors ou un intérieur), en mètres à virgule fixe (4 décimales au plus,
        /// chaque coordonnée dans ±<see cref="SpaceLimits.MaxCoordinateMeters"/> m), et le sens du regard (composantes dans [−1, 1], pas toutes
        /// deux nulles ; le moteur le normalise). Le point sûr reste obligatoire : il sert quand la place ne va pas. La forme est vérifiée ici
        /// (refus atomique, chemin précis) ; l'accord avec la zone (bornes, obstacles, place libre au début de la session) à la reprise
        /// (<c>WorldSession.ResumeArrivalAt</c>), qui ramène alors au point sûr, sans erreur. Le jeu l'écrit à chaque sauvegarde quand reprendre là est
        /// sûr (décision de Damien du 15 décembre 2026, « Oui, place exacte », qui remplace la reprise au seul dernier point sûr ;
        /// <c>WorldSession.ResumePlace</c>) ; l'outil des sauvegardes d'essai pose la sienne. Une sauvegarde de version 39 ou
        /// antérieure est lue telle quelle (reprise au point sûr) et mise à jour ; avant la version 40, <c>position</c> est inconnu.</remarks>
        /// <remarks>Version 41 (V3.23.12, <see cref="WorldBossOwnSince"/>, décision de Damien du 15 décembre 2026 : « le héros doit
        /// s'impliquer ») : <c>own</c> facultatif dans une occurrence de <c>worldBosses.occurrences</c> : <c>{ "joueur": dégâts }</c>, les dégâts
        /// portés au boss par chaque joueur <b>lui-même</b> (sans ses compagnons), au plus sa participation ; écrit seulement s'il y en a. Le
        /// butin demande qu'ils fassent au moins 10 % de la vie perdue par le boss, et les compagnons n'attaquent qu'après le premier coup du
        /// héros. Une sauvegarde de version 40 ou antérieure est lue telle quelle et mise à jour : une occurrence en cours y a des dégâts du
        /// héros inconnus, comptés nuls (le plus sûr : un héros absent ne gagne jamais) ; avant la version 41, <c>own</c> est inconnu.</remarks>
        /// <remarks>Version 42 (V3.24.1, <see cref="BellsSince"/>, décision de Damien du 19 décembre 2026 : les sept cloches et le Cerf
        /// d'Aube) : une cloche sonnée est une découverte faite de clé « bell.… » dans <c>exploration.done</c>, et la monture peut être
        /// « mount.cerf_aube » (<see cref="StagMount"/>, le Cerf d'Aube, même vitesse que le cheval). Une sauvegarde de version 41 ou antérieure
        /// est lue telle quelle et mise à jour ; avant la version 42, ni l'une ni l'autre ne sont connues.</remarks>
        /// <summary>V3.24.1 : version où les cloches sonnées (« bell.… ») et le Cerf d'Aube (<see cref="StagMount"/>) entrent dans la sauvegarde.</summary>
        public const int BellsSince = 42;

        /// <summary>V3.24.1 : le Cerf d'Aube, monture légendaire des sept cloches (décision de Damien du 19 décembre 2026).</summary>
        public const string StagMount = "mount.cerf_aube";
        /// <remarks>Version 43 (V3.24.2, <see cref="ChronicleSince"/>, décision de Damien du 19 décembre 2026 : « les Vallons se souviennent de
        /// toi ») : <c>chronicle</c> facultatif dans le personnage (absent tant que la chronique n'est pas tenue) : <c>{ "since": jour, "entries":
        /// [ { "id": "…", "day": jour }, … ] }</c>, le jour du monde où la chronique du Bourg a commencé d'être tenue et ses entrées dans l'ordre
        /// où elles ont été écrites (sans <c>day</c> : exploit déjà fait quand la chronique a commencé, « avant que l'on tienne la chronique » ;
        /// les entrées sans jour viennent d'abord, les jours ne reculent pas, aucun n'est avant <c>since</c>, au plus
        /// <see cref="SavedChronicle.MaxEntries"/>) ; et <c>since</c> facultatif dans un chantier de <c>rebuilds</c> : le jour d'où compte le
        /// palier en cours d'un chantier qui avance seul (la tour du hameau, ouverte par l'exil de Mâchefer), qui peut alors être ouvert sans
        /// apport. Chaînée après la 42 des cloches (V3.24.1, PR #401). Une sauvegarde de version 42 ou antérieure est lue telle quelle (chronique jamais tenue : elle est rebâtie, sans jours, au
        /// premier tick) et mise à jour ; avant la version 43, <c>chronicle</c> et <c>rebuilds.*.since</c> sont inconnus.</remarks>
        /// <remarks>Version 44 (V3.24.3, <see cref="PostcardsSince"/>, décision de Damien du 19 décembre 2026 : mode photo et cartes postales ;
        /// chaînée après la 43 de la chronique) : <c>postcards</c> facultatif dans <c>exploration</c> : les points de vue dont la carte postale est
        /// à l'album (identifiants locaux, au plus <see cref="SavedExploration.MaxPostcards"/>, en ordre ordinal, sans doublon), écrit seulement
        /// s'il y en a. Une sauvegarde de version 43 ou antérieure est lue telle quelle (album vide) et mise à jour ; avant la version 44,
        /// <c>postcards</c> est inconnu.</remarks>
        /// <remarks>Version 45 (V3.24.4, <see cref="HeroicSince"/>, décision de Damien du 19 décembre 2026 : donjons héroïques, « Héroïque et
        /// Érance, deux modes séparés, non cumulables » ; chaînée après la 44 du mode photo) : <c>heroic</c> facultatif dans le personnage (absent
        /// quand il n'y a rien) : <c>{ "records": { "&lt;donjon&gt;": { "best": ticks, "wins": n } }, "run": { "dungeon": "…", "rule": "…",
        /// "ticks": t }, "worn": [ "look.…" ] }</c> : records par donjon (meilleur temps en ticks du monde, au moins 1, et courses finies ; au plus
        /// <see cref="SavedHeroic.MaxRecords"/>, en ordre ordinal), course en cours (donjon, règle de la semaine tirée au départ, ticks déjà
        /// courus dans [0, <see cref="SavedHeroic.MaxTicks"/>]), apparences portées (au plus <see cref="SavedHeroic.MaxWorn"/>, en ordre ordinal,
        /// sans doublon). Une sauvegarde de version 44 ou antérieure est lue telle quelle (aucun record) et mise à jour ; avant la version 45,
        /// <c>heroic</c> est inconnu.</remarks>
        /// <remarks>Version 46 (V3.24.6, <see cref="StallsSince"/>, décisions de Damien du 19 décembre 2026, 20 h 30 : une échoppe pour chaque
        /// métier ; chaînée après la 45 de l'Héroïque) : <c>stalls</c> facultatif dans le personnage (absent quand il n'y a rien) :
        /// <c>{ "made": [ { "item", "quality"?, "count" } ], "rented": { "&lt;échoppe&gt;": { "reputation", "day", "served", "sold", "clerk",
        /// "earned", "held"?, "slots": [ { "item", "quality"?, "signed"?, "count" } ], "order"?: { "id", "due" }, "taken"?, "orders"?,
        /// "feasts"?: { "festival.…": édition } } } }</c> : les pièces de sa main pas encore posées (par objet et qualité, sans marque) et les
        /// échoppes louées (réputation de métier, cases, journée en cours, commande acceptée). Une sauvegarde de version 45 ou antérieure est
        /// lue telle quelle (aucune échoppe) et mise à jour ; avant la version 46, <c>stalls</c> est inconnu.</remarks>
        /// <remarks>Version 47 (V3.24.8, <see cref="EchoesSince"/>, plan des Vallons encore plus loin, idée 5 ; décision 6 de Damien du
        /// 19 décembre 2026 : la quête des Échos ajoute sans changer la fin ; chaînée après la 46 des échoppes) : un Écho-souvenir regardé est
        /// une découverte faite de clé « echo.… » dans <c>exploration.done</c>. Une sauvegarde de version 46 ou antérieure est lue telle quelle
        /// et mise à jour ; avant la version 47, une clé « echo.… » est inconnue.</remarks>
        /// <remarks>Version 48 (V3.24.6d, <see cref="CrossOrdersSince"/>, poissonnerie, comptoir de minerai et commandes croisées, décisions de Damien
        /// du 19 décembre 2026, 20 h 30 ; chaînée après la 47 des Échos) : dans <c>stalls</c>, la fraîcheur des poissons (<c>fresh</c> et <c>day</c>
        /// sur une pièce de ta main : combien, et le jour de leur prise ; <c>day</c> sur une case de l'étal) et <c>cross</c>
        /// (<c>{ "order"?: { "id", "due" }, "taken", "done"? }</c> : la commande croisée en cours, le jour où la dernière a été prise, celles
        /// livrées). Une sauvegarde de version 47 ou antérieure est lue telle quelle et mise à jour ; avant la version 48, ces champs sont
        /// inconnus.</remarks>
        /// <remarks>Version 49 (V3.30.0, <see cref="RegularsSince"/>, clients de l'étal qui négocient, décision de Damien du 1er janvier 2027 ;
        /// chaînée après la 48) : <c>regulars</c> dans une échoppe louée (<c>{ "&lt;habitué&gt;": { "day", "item", "deal"? } }</c>) : le dernier
        /// passage de chaque habitué servi en personne. Une sauvegarde de version 48 ou antérieure est lue telle quelle (aucun souvenir) et mise
        /// à jour ; avant la version 49, <c>regulars</c> est inconnu.</remarks>
        /// <remarks>Version 50 (V3.30.1, <see cref="RumorsSince"/>, « les villageois se souviennent », accord de Damien du 1er janvier 2027, 23 h 40 ;
        /// chaînée après la 49) : <c>rumors</c> facultatif dans le personnage (absent quand il n'y a rien) : <c>{ "moments": [ { "id", "day", "minute",
        /// "x", "z", "count"?, "rare"? } ], "words": [ { "deed", "relay", "day", "minute", "boast"? } ], "leads": { "&lt;piste&gt;": { "relay", "npc"?,
        /// "thanked"? } }, "minutes": { "&lt;fait&gt;@&lt;jour&gt;": minute }, "stallDays": [ jour ] }</c>, chaque champ facultatif mais jamais vide,
        /// bornes de <see cref="SavedRumors"/>. Une sauvegarde de version 49 ou antérieure est lue telle quelle (aucun souvenir) et mise à jour ;
        /// avant la version 50, <c>rumors</c> est inconnu.</remarks>
        public const int CurrentSchemaVersion = 50;

        /// <summary>V3.30.1 : version où la mémoire des rumeurs (<c>rumors</c>) entre dans la sauvegarde.</summary>
        public const int RumorsSince = 50;

        /// <summary>V3.30.0 : version où les habitués des échoppes se souviennent (<c>stalls.rented.*.regulars</c>).</summary>
        public const int RegularsSince = 49;

        /// <summary>V3.24.6d : version de la fraîcheur des pièces et des commandes croisées (dans <c>stalls</c>).</summary>
        public const int CrossOrdersSince = 48;

        /// <summary>V3.24.8 : version où les Échos-souvenirs regardés (« echo.… » dans <c>exploration.done</c>) entrent dans la sauvegarde.</summary>
        public const int EchoesSince = 47;

        /// <summary>V3.24.6 : version où les échoppes du personnage (<c>stalls</c>) entrent dans la sauvegarde.</summary>
        public const int StallsSince = 46;

        /// <summary>V3.24.4 : version où l'Héroïque des donjons (<c>heroic</c> : records, course en cours, apparences portées) entre dans la sauvegarde.</summary>
        public const int HeroicSince = 45;

        /// <summary>V3.24.3 : version où les cartes postales de l'album (<c>exploration.postcards</c>) entrent dans la sauvegarde.</summary>
        public const int PostcardsSince = 44;

        /// <summary>V3.24.2 : version où la chronique du Bourg (<c>chronicle</c>) et le jour d'un chantier qui avance seul
        /// (<c>rebuilds.*.since</c>) entrent dans la sauvegarde.</summary>
        public const int ChronicleSince = 43;

        /// <summary>V3.23.12 : version où les dégâts du joueur lui-même (<c>worldBosses.occurrences[].own</c>) entrent dans la sauvegarde.</summary>
        public const int WorldBossOwnSince = 41;

        /// <summary>V3.23.11 : version où la place exacte de reprise (<c>resume.position</c>) entre dans la sauvegarde.</summary>
        public const int ResumePositionSince = 40;

        /// <summary>V3.22 : version où l'arène du camp (<c>arena</c>) entre dans la sauvegarde.</summary>
        public const int ArenaSince = 38;

        /// <summary>V3.23 : version où les boss du monde du personnage (<c>worldBosses</c>) entrent dans la sauvegarde.</summary>
        public const int WorldBossesSince = 39;

        /// <summary>V3.17 : version où les collections (<c>collections</c>) et les sacs portés (<c>bags</c>) entrent dans la sauvegarde.</summary>
        public const int CollectionsSince = 34;

        /// <summary>V3.21 : version où le réveil renforcé des donjons (<c>erance</c>) entre dans la sauvegarde.</summary>
        public const int EranceSince = 37;

        /// <summary>V3.19 : version où l'exploration récompensée (<c>exploration</c>) entre dans la sauvegarde.</summary>
        public const int ExplorationSince = 35;

        /// <summary>V3.20 (forge poussée) : version où l'amélioration, les pierres serties et la rune d'une instance entrent dans la sauvegarde.</summary>
        public const int ForgeSince = 36;

        /// <summary>V3.20 : niveau d'amélioration au plus (+10, décision de Damien du 29 octobre 2026).</summary>
        public const int MaxUpgrade = 10;

        /// <summary>V3.20 : pierres serties écrites au plus (le catalogue borne les emplacements de chaque objet quand la partie reprend).</summary>
        public const int MaxGems = 8;

        /// <summary>Corruption : version où les autels purifiés (<c>corruption</c>) entrent dans la sauvegarde.</summary>
        public const int CorruptionSince = 32;

        /// <summary>Jour du dernier échec : version où <c>lostDay</c> entre dans le registre des événements.</summary>
        public const int EventLostDaySince = 30;

        /// <summary>Maison du joueur : version où la maison (<c>home</c>) entre dans la sauvegarde.</summary>
        public const int HomeSince = 29;

        /// <summary>Lieux reconstruits : version où les chantiers du personnage (<c>rebuilds</c>) entrent dans la sauvegarde.</summary>
        public const int RebuildsSince = 28;

        /// <summary>Les 12 fêtes d'Orsédia : version où les fêtes du personnage (<c>feasts</c>) entrent dans la sauvegarde.</summary>
        public const int FeastsSince = 27;

        /// <summary>Cartes à la taverne : version où l'état des cartes (<c>cards</c>) entre dans la sauvegarde.</summary>
        public const int CardsSince = 25;

        /// <summary>Titre actif : version où le titre « As des Trois Feux » peut être affiché sous le nom (<c>cards.shown</c>).</summary>
        public const int CardTitleSince = 26;

        /// <summary>Concours de pâtisserie : version où une instance de qualité normale ou supérieure peut porter une signature (marque du pâtissier).</summary>
        public const int BakerMarkSince = 24;

        /// <summary>Pêche et carnet : version où la pêche du personnage (<c>fishing</c>) entre dans la sauvegarde.</summary>
        public const int FishingSince = 21;

        /// <summary>Compagnons : version où la troupe du personnage (<c>companions</c>) entre dans la sauvegarde.</summary>
        public const int CompanionsSince = 20;

        /// <summary>Sous-lot V2.28 : version où le point de reprise (<c>resume</c>) entre dans la sauvegarde.</summary>
        public const int ResumeSince = 19;

        /// <summary>Sous-lot V2.26 : version où le registre est purgé des clés de mort et où les sessions des secteurs entrent dans la sauvegarde.</summary>
        public const int SectorsSince = 18;

        /// <summary>Sous-lot V2.26 : secteurs au plus dans <c>sectors</c> (64 × 64 cases de 128 m, secteurs de 2 × 2 cases).</summary>
        public const int MaxSectors = 1024;

        private static readonly Regex DeathKey = new Regex(@"^zone\.[a-z][a-z0-9_]*/(s[0-9]{2}_[0-9]{2}/)?[0-9]+/death/[a-z0-9_.]+\z", RegexOptions.CultureInvariant);
        private static readonly Regex SectorName = new Regex(@"^s[0-9]{2}_[0-9]{2}\z", RegexOptions.CultureInvariant);

        /// <summary>Sous-lot V2.26 : clé de mort d'une session (« zone.vallons/3/death/loup1 », « zone.vallons/s08_05/1/death/loup1 ») ?</summary>
        public static bool IsDeathKey(string? key) => key != null && DeathKey.IsMatch(key);

        /// <summary>Sous-lot V2.26 : nom de secteur de simulation (« s08_05 ») ?</summary>
        public static bool IsSectorName(string? name) => name != null && SectorName.IsMatch(name);

        /// <summary>Sous-lot V2.16 : version où l'aspect du héros (<c>look</c>, créateur de personnage) entre dans la sauvegarde.</summary>
        public const int LookSince = 17;

        /// <summary>Sous-lot V2.10 : version où le stock des marchands et les concours des fêtes entrent dans la sauvegarde.</summary>
        public const int StockSince = 16;

        /// <summary>Sous-lot V2.7 : version où la réputation (<c>story.reputation</c>) entre dans la sauvegarde.</summary>
        public const int ReputationSince = 15;

        /// <summary>Sous-lot V2.6 : version où les cicatrices (<c>scars</c>) entrent dans la sauvegarde.</summary>
        public const int ScarsSince = 14;

        /// <summary>Sous-lot V1.8c : version où les bonus actifs (<c>boons</c>) entrent dans la sauvegarde.</summary>
        public const int BoonsSince = 12;

        /// <summary>Sous-lot V2.5 : version où le registre des événements du monde (<c>events</c>) entre dans la sauvegarde.</summary>
        public const int EventsSince = 13;

        /// <summary>Sous-lot V1.7 : version où la carte d'aventurier (<c>story.guild</c>) entre dans la sauvegarde.</summary>
        public const int GuildCardSince = 10;

        /// <summary>Sous-lot V1.3 : propriétés tirées d'une instance d'objet, au plus.</summary>
        public const int MaxProperties = 8;

        /// <summary>Sous-lot V1.3 : valeur d'une propriété tirée, au plus (comme un bonus d'objet du catalogue).</summary>
        public const int MaxPropertyValue = 50_000;

        private static readonly Regex PropertyId = new Regex(@"^property(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Identifiant de propriété tirée valide : « property.… », 200 caractères au plus.</summary>
        public static bool IsPropertyId(string? id) => id != null && id.Length <= 200 && PropertyId.IsMatch(id);

        /// <summary>
        /// Sous-lot V1.3 : forme des propriétés d'une instance : 1 à <see cref="MaxProperties"/>, identifiants bien formés et distincts, valeurs
        /// dans [1, <see cref="MaxPropertyValue"/>]. Leur accord avec le catalogue (propriété connue, admise pour cet objet, valeur dans ses
        /// bornes) est vérifié quand la partie reprend (<c>ItemCatalog.CheckInstance</c>). Rend les propriétés, ou null en cas d'erreur.
        /// </summary>
        private static List<RolledProperty>? CheckProperties(List<PropertyRollData?> list, string path, ValidationReport report)
        {
            if (list.Count < 1 || list.Count > MaxProperties)
            {
                report.Add(path, ValidationCode.OutOfRange, $"{list.Count} propriétés, de 1 à {MaxProperties} (absentes pour un objet de base).");
                return null;
            }
            var result = new List<RolledProperty>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool ok = true;
            for (int k = 0; k < list.Count; k++)
            {
                string p = $"{path}[{k}]";
                if (list[k] is not PropertyRollData r) { Missing(report, p, "propriété tirée"); ok = false; continue; }
                if (r.Id is null) { Missing(report, p + ".id", "identifiant « property.… »"); ok = false; }
                else if (!IsPropertyId(r.Id)) { report.Add(p + ".id", ValidationCode.InvalidValue, $"propriété « {r.Id} » mal formée."); ok = false; }
                else if (!seen.Add(r.Id)) { report.Add(p + ".id", ValidationCode.DuplicateId, $"propriété « {r.Id} » déjà tirée."); ok = false; }
                if (r.Value is null) { Missing(report, p + ".value", "valeur entière"); ok = false; }
                else if (r.Value < 1 || r.Value > MaxPropertyValue) { report.Add(p + ".value", ValidationCode.OutOfRange, $"valeur hors de [1, {MaxPropertyValue}]."); ok = false; }
                if (ok) result.Add(new RolledProperty(r.Id!, r.Value!.Value));
            }
            return ok ? result : null;
        }

        /// <summary>Sous-lot V1.4 : version où la qualité de fabrication, la signature et l'usure d'une instance, et le compteur des fabrications, entrent dans la sauvegarde.</summary>
        public const int ItemStateSince = 11;

        /// <summary>Sous-lot V1.4 : usure écrite au plus (la solidité du catalogue la borne quand la partie reprend).</summary>
        public const int MaxWear = 1_000_000;

        private static readonly IReadOnlyDictionary<string, ItemQuality> Qualities = new System.Collections.ObjectModel.ReadOnlyDictionary<string, ItemQuality>(
            new Dictionary<string, ItemQuality>(StringComparer.Ordinal) { ["superior"] = ItemQuality.Superior, ["masterwork"] = ItemQuality.Masterwork });

        /// <summary>Sous-lot V1.4 : nom écrit d'une qualité (« superior », « masterwork ») ; la qualité normale ne s'écrit pas.</summary>
        public static string QualityId(ItemQuality quality) =>
            Qualities.FirstOrDefault(q => q.Value == quality).Key ?? throw new ArgumentOutOfRangeException(nameof(quality), quality, "La qualité normale ne s'écrit pas.");

        /// <summary>
        /// Sous-lot V1.4 (version 11) : forme des champs <c>quality</c>, <c>signedBy</c> et <c>wear</c> d'une instance : qualité « superior » ou
        /// « masterwork » (la normale ne s'écrit pas), signature (identifiant de personnage) obligatoire pour un chef-d'œuvre et seulement pour
        /// lui, usure de 0 à <see cref="MaxWear"/> (pleine : absente). Avant la version 11, ces champs sont inconnus. Leur accord avec le
        /// catalogue (objet qui prend une qualité, qui s'use, usure sous sa solidité) est vérifié quand la partie reprend
        /// (<c>ItemCatalog.CheckInstance</c>). Rend vrai si l'instance a l'un de ces champs.
        /// </summary>
        private static bool CheckState(ItemStackData stack, string path, int version, ValidationReport report)
        {
            bool forged = CheckForged(stack, path, version, report);
            bool any = forged || stack.Present.Contains("quality") || stack.Present.Contains("signedBy") || stack.Present.Contains("wear")
                || stack.Quality != null || stack.SignedBy != null || stack.Wear != null;
            if (!any) return false;
            if (version < ItemStateSince)
            {
                foreach (string field in new[] { "quality", "signedBy", "wear" }.Where(f => stack.Present.Contains(f)
                    || (f == "quality" ? stack.Quality != null : f == "signedBy" ? stack.SignedBy != null : stack.Wear != null)))
                    report.Add($"{path}.{field}", ValidationCode.UnknownField, $"champ inconnu en version {version} (qualité et usure : version {ItemStateSince}).");
                return true;
            }
            ItemQuality quality = ItemQuality.Normal;
            if (stack.Quality != null && !Qualities.TryGetValue(stack.Quality, out quality))
                report.Add(path + ".quality", ValidationCode.InvalidValue, $"qualité « {stack.Quality} » inconnue : « superior » ou « masterwork » (normale : champ absent).");
            if (quality == ItemQuality.Masterwork && stack.SignedBy is null) Missing(report, path + ".signedBy", "personnage qui a signé le chef-d'œuvre");
            else if (stack.SignedBy != null && quality != ItemQuality.Masterwork && version < BakerMarkSince)
                report.Add(path + ".signedBy", ValidationCode.InvalidValue, $"seul un chef-d'œuvre est signé en version {version} (marque du pâtissier : version {BakerMarkSince}).");
            else if (stack.SignedBy != null && !IsCharacterId(stack.SignedBy))
                report.Add(path + ".signedBy", ValidationCode.InvalidValue, $"signature « {stack.SignedBy} » invalide : identifiant de personnage.");
            if (stack.Wear is int wear && (wear < 0 || wear > MaxWear)) report.Add(path + ".wear", ValidationCode.OutOfRange, $"usure hors de [0, {MaxWear}].");
            else if (stack.Present.Contains("wear") && stack.Wear is null) Missing(report, path + ".wear", "points de solidité qui restent");
            return true;
        }

        /// <summary>
        /// V3.20 (version 36, forge poussée) : forme des champs <c>upgrade</c> (de 1 à <see cref="MaxUpgrade"/> ; aucune amélioration : champ
        /// absent), <c>gems</c> (de 1 à <see cref="MaxGems"/> identifiants d'objets bien formés ; aucune pierre : champ absent) et <c>rune</c>
        /// (identifiant d'objet bien formé) d'une instance. Avant la version 36, ces champs sont inconnus. Leur accord avec le catalogue est
        /// vérifié quand la partie reprend (<c>ItemCatalog.CheckInstance</c>). Rend vrai si l'instance a l'un de ces champs.
        /// </summary>
        private static bool CheckForged(ItemStackData stack, string path, int version, ValidationReport report)
        {
            bool upgrade = stack.Present.Contains("upgrade") || stack.Upgrade != null;
            bool gems = stack.Present.Contains("gems") || stack.Gems != null;
            bool rune = stack.Present.Contains("rune") || stack.Rune != null;
            if (!upgrade && !gems && !rune) return false;
            if (version < ForgeSince)
            {
                foreach ((bool here, string field) in new[] { (upgrade, "upgrade"), (gems, "gems"), (rune, "rune") })
                    if (here) report.Add($"{path}.{field}", ValidationCode.UnknownField, $"champ inconnu en version {version} (forge poussée : version {ForgeSince}).");
                return true;
            }
            if (upgrade)
            {
                if (stack.Upgrade is not int u) Missing(report, path + ".upgrade", "niveau d'amélioration");
                else if (u < 1 || u > MaxUpgrade) report.Add(path + ".upgrade", ValidationCode.OutOfRange, $"amélioration hors de [1, {MaxUpgrade}] (aucune : champ absent).");
            }
            if (gems)
            {
                if (stack.Gems is not { } list) Missing(report, path + ".gems", "pierres serties");
                else if (list.Count < 1 || list.Count > MaxGems)
                    report.Add(path + ".gems", ValidationCode.OutOfRange, $"{list.Count} pierres, de 1 à {MaxGems} (aucune : champ absent).");
                else
                    for (int k = 0; k < list.Count; k++)
                    {
                        if (list[k] is null) Missing(report, $"{path}.gems[{k}]", "identifiant de pierre");
                        else if (!IsItemId(list[k])) report.Add($"{path}.gems[{k}]", ValidationCode.InvalidValue, $"identifiant de pierre « {list[k]} » invalide.");
                    }
            }
            if (rune)
            {
                if (stack.Rune is null) Missing(report, path + ".rune", "identifiant de la rune gravée");
                else if (!IsItemId(stack.Rune)) report.Add(path + ".rune", ValidationCode.InvalidValue, $"identifiant de rune « {stack.Rune} » invalide.");
            }
            return true;
        }

        /// <summary>
        /// Une pile d'objets lue (place de l'inventaire ou, version 29, du coffre de la maison) : identifiant, quantité, propriétés tirées,
        /// qualité, usure. Son accord avec le catalogue est vérifié quand la partie reprend.
        /// </summary>
        private static void CheckStack(ItemStackData? data, string stackPath, int version, ValidationReport report)
        {
            if (data is not ItemStackData stack) { Missing(report, stackPath, "pile d'objets"); return; }
            if (stack.Item is null) Missing(report, stackPath + ".item", "identifiant d'objet");
            else if (!IsItemId(stack.Item)) report.Add(stackPath + ".item", ValidationCode.InvalidValue, $"identifiant d'objet « {stack.Item} » invalide.");
            if (stack.Count is null) Missing(report, stackPath + ".count", "quantité");
            else if (stack.Count < 1 || stack.Count > MaxStack) report.Add(stackPath + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {MaxStack}].");
            // Sous-lot V1.3 (version 9) : propriétés tirées d'une instance (quantité 1). Sous-lot V1.4 (version 11) : qualité, usure.
            bool unique = CheckState(stack, stackPath, version, report);
            if (stack.Properties is { } properties)
            {
                if (version < 9) report.Add(stackPath + ".properties", ValidationCode.UnknownField, $"champ inconnu en version {version} (propriétés tirées : version 9).");
                else
                {
                    CheckProperties(properties, stackPath + ".properties", report);
                    unique = true;
                }
            }
            if (unique && version >= 9 && stack.Count is int n && n != 1)
                report.Add(stackPath + ".count", ValidationCode.InvalidValue, "une instance unique (propriétés tirées, qualité ou usure) ne s'empile pas : quantité 1.");
        }

        /// <summary>Qualité lue (normale si absente ou inconnue : refusée plus haut).</summary>
        private static ItemQuality QualityOf(ItemStackData stack) => stack.Quality != null && Qualities.TryGetValue(stack.Quality, out ItemQuality q) ? q : ItemQuality.Normal;

        /// <summary>Instance validée d'une place lue (version 11 : qualité et usure ; avant : propriétés seulement).</summary>
        private static ItemStack Instance(string item, int count, ItemStackData stack, int version) => version < ItemStateSince
            ? new ItemStack(item, count, stack.Properties?.Select(r => new RolledProperty(r!.Id!, r.Value!.Value)))
            : new ItemStack(item, count, stack.Properties?.Select(r => new RolledProperty(r!.Id!, r.Value!.Value)), QualityOf(stack),
                QualityOf(stack) == ItemQuality.Masterwork || version >= BakerMarkSince ? stack.SignedBy : null, stack.Wear,
                version >= ForgeSince ? stack.Upgrade ?? 0 : 0, version >= ForgeSince ? stack.Gems?.Select(g => g!) : null,   // V3.20 (version 36)
                version >= ForgeSince ? stack.Rune : null);

        /// <summary>Plus ancienne version lue (et mise à jour).</summary>
        public const int OldestSchemaVersion = 1;

        private static readonly Regex CharacterId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        /// <summary>Plafond des événements consommés gardés dans une sauvegarde (enveloppe de la tranche).</summary>
        public const int MaxConsumed = 100_000;

        /// <summary>Plafond technique du temps du monde : un an de jeu en ticks de 50 ms.</summary>
        public const long MaxWorldTick = 365L * 24 * 3600 * 20;

        // Identifiants de zone (« zone.vallons ») et clés d'événements (« zone.vallons/1/death/loup1 ») : ASCII, sans espace.
        private static readonly Regex ZoneId = new Regex(@"^zone\.[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex EventKey = new Regex(@"^[a-z0-9_.]+(/[a-z0-9_.]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Identifiant de zone « zone.&lt;nom&gt; », 64 caractères au plus (revue Codex de la PR #42 : les clés d'événement restent bornées).</summary>
        /// <summary>
        /// Revue Codex de la PR #43 : longueur maximale de l'identifiant d'un personnage, pour que la clé de sa mort
        /// (<c>&lt;zone&gt;/&lt;session&gt;/death/&lt;id&gt;</c>, zone de 64 caractères au plus, session de 9 chiffres au plus) tienne toujours
        /// dans une clé d'événement.
        /// </summary>
        public const int MaxCharacterIdLength = 64;

        private static readonly Regex DataId = new Regex(@"^[a-z0-9_.]+\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// Revue Codex de la PR #43 : identifiant de données (classe, talent, compétence) tel que l'écriture le sérialise sans échappement :
        /// minuscules ASCII, chiffres, « _ » et « . », 200 caractères au plus. La lecture exige le même format.
        /// </summary>
        public static bool IsDataId(string? id) => id != null && id.Length <= 200 && DataId.IsMatch(id);

        /// <summary>Sous-lot V2.28 : identifiant local d'un point sûr, au format des zones (minuscules, chiffres et « _ », une lettre d'abord, 64 au plus).</summary>
        public static bool IsSafePointId(string? id) => id != null && id.Length <= 64 && CharacterId.IsMatch(id);

        public static bool IsCharacterId(string? id) => id != null && id.Length <= MaxCharacterIdLength && CharacterId.IsMatch(id);

        public static bool IsZoneId(string? id) => id != null && id.Length <= 64 && ZoneId.IsMatch(id);

        public static bool IsEventKey(string? key) => key != null && key.Length <= 200 && EventKey.IsMatch(key);

        public static SaveLoadResult Validate(SaveDocument document, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            report ??= new ValidationReport();
            // Sous-lot 12.2 : une sauvegarde de version 1 est lue comme telle, puis mise à jour (migration : personnage nul) ; sous-lot 12.3 :
            // une sauvegarde de version 2, avec un inventaire et un équipement vides.
            int version = document.SchemaVersion ?? CurrentSchemaVersion;
            bool migrating = document.SchemaVersion != null && version >= OldestSchemaVersion && version < CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, migrating ? version : CurrentSchemaVersion, report))
                return new SaveLoadResult(report, null);
            SaveData? data = document.Data;
            if (data is null)
            {
                if (!report.HasErrorAtOrAbove("$.data")) report.Add("$.data", ValidationCode.MissingField, "champ obligatoire absent (zone, temps du monde, sessions, événements consommés).");
                return new SaveLoadResult(report, null);
            }
            if (data.Zone is null) Missing(report, "$.data.zone", "identifiant de zone, par exemple « zone.vallons »");
            else if (!IsZoneId(data.Zone)) report.Add("$.data.zone", ValidationCode.InvalidValue, $"identifiant de zone « {data.Zone} » invalide : « zone.<nom> » attendu.");
            if (data.WorldTick is null) Missing(report, "$.data.worldTick", "temps du monde en ticks");
            else if (data.WorldTick < 0 || data.WorldTick > MaxWorldTick)
                report.Add("$.data.worldTick", ValidationCode.OutOfRange, $"temps du monde hors de [0, {MaxWorldTick}] ticks.");
            if (data.Sessions is null) Missing(report, "$.data.sessions", "nombre de sessions jouées");
            else if (data.Sessions < 0 || data.Sessions > MaxWorldTick)
                report.Add("$.data.sessions", ValidationCode.OutOfRange, $"nombre de sessions hors de [0, {MaxWorldTick}].");
            if (data.Consumed is null) Missing(report, "$.data.consumed", "liste des événements consommés (vide au départ)");
            else
            {
                if (data.Consumed.Count > MaxConsumed)
                    report.Add("$.data.consumed", ValidationCode.LimitExceeded, $"{data.Consumed.Count} événements consommés, au plus {MaxConsumed}.");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < data.Consumed.Count; i++)
                {
                    string? key = data.Consumed[i];
                    string path = $"$.data.consumed[{i}]";
                    if (key is null) { if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.InvalidValue, "clé d'événement attendue."); }
                    else if (!IsEventKey(key)) report.Add(path, ValidationCode.InvalidValue, $"clé d'événement « {key} » invalide : segments [a-z0-9_.] séparés par « / ».");
                    else if (!seen.Add(key)) report.Add(path, ValidationCode.DuplicateId, $"événement « {key} » déjà consommé plus haut : une seule attribution.");
                    else if (version >= SectorsSince && IsDeathKey(key))
                        report.Add(path, ValidationCode.InvalidValue, $"clé de mort « {key} » : purgée à la fermeture de sa session depuis la version {SectorsSince}.");
                    else if (i > 0 && data.Consumed[i - 1] is string previous && string.CompareOrdinal(previous, key) > 0)
                        report.Add(path, ValidationCode.InvalidValue, "événements consommés hors de l'ordre ordinal (forme canonique).");
                }
            }
            SavedCharacter? character = null;
            if (version < 2)
            {
                if (data.HasCharacter || data.Character != null) report.Add("$.data.character", ValidationCode.UnknownField, $"champ inconnu en version {document.SchemaVersion} (personnage : version 2).");
            }
            else if (!data.HasCharacter && data.Character == null) Missing(report, "$.data.character", "personnage du joueur, ou null");
            else if (data.Character is CharacterData c) character = CheckCharacter(c, version, report);
            // Sous-lot V2.26 (version 18) : dernière session de chaque secteur de simulation, ordre ordinal.
            if (data.Sectors != null)
            {
                if (version < SectorsSince) report.Add("$.data.sectors", ValidationCode.UnknownField, $"champ inconnu en version {version} (secteurs : version {SectorsSince}).");
                else if (data.Sectors.Count > MaxSectors) report.Add("$.data.sectors", ValidationCode.LimitExceeded, $"{data.Sectors.Count} secteurs, au plus {MaxSectors}.");
                else
                    for (int i = 0; i < data.Sectors.Count; i++)
                    {
                        string path = "$.data.sectors." + data.Sectors[i].Key;
                        if (!IsSectorName(data.Sectors[i].Key)) report.Add(path, ValidationCode.InvalidValue, $"secteur « {data.Sectors[i].Key} » mal nommé : « s<col>_<rang> ».");
                        else if (data.Sectors[i].Value is not long session || session < 1 || session > MaxWorldTick)
                            report.Add(path, ValidationCode.OutOfRange, $"session hors de [1, {MaxWorldTick}].");
                        else if (i > 0 && string.CompareOrdinal(data.Sectors[i - 1].Key, data.Sectors[i].Key) >= 0)
                            report.Add(path, ValidationCode.InvalidValue, "secteurs hors de l'ordre ordinal (forme canonique).");
                    }
            }
            // Sous-lot V2.28 (version 19) : point de reprise (dernier point sûr approché, et son secteur pour une zone à région).
            if (data.Resume is ResumeData resume)
            {
                if (version < ResumeSince) report.Add("$.data.resume", ValidationCode.UnknownField, $"champ inconnu en version {version} (point de reprise : version {ResumeSince}).");
                else
                {
                    if (resume.SafePoint is null) Missing(report, "$.data.resume.safePoint", "identifiant du point sûr de reprise");
                    else if (!IsSafePointId(resume.SafePoint))
                        report.Add("$.data.resume.safePoint", ValidationCode.InvalidValue, $"point sûr « {resume.SafePoint} » invalide : minuscules, chiffres et « _ », commençant par une lettre, 64 caractères au plus.");
                    if (resume.Sector != null && !IsSectorName(resume.Sector))
                        report.Add("$.data.resume.sector", ValidationCode.InvalidValue, $"secteur « {resume.Sector} » mal nommé : « s<col>_<rang> ».");
                    // V3.23.11 (version 40) : place exacte et regard de la reprise, facultatifs.
                    if (resume.Position is ResumePositionData position)
                    {
                        if (version < ResumePositionSince)
                            report.Add("$.data.resume.position", ValidationCode.UnknownField, $"champ inconnu en version {version} (place exacte de reprise : version {ResumePositionSince}).");
                        else
                        {
                            CheckPair(position.At, "$.data.resume.position.at", "place [x, z] en mètres", SavedResumePosition.InSpace,
                                $"coordonnée hors de l'espace (±{SpaceLimits.MaxCoordinateMeters} m).", report);
                            if (CheckPair(position.Facing, "$.data.resume.position.facing", "regard [x, z]", SavedResumePosition.IsFacingComponent,
                                    "composante du regard hors de [−1, 1].", report)
                                && position.Facing![0]!.Value.Raw == 0 && position.Facing[1]!.Value.Raw == 0)
                                report.Add("$.data.resume.position.facing", ValidationCode.InvalidValue, "regard nul : une direction est attendue.");
                        }
                    }
                }
            }
            if (!report.IsValid || document.ContentVersion is null) return new SaveLoadResult(report, null);
            return new SaveLoadResult(report, new WorldSave(data.Zone!, data.WorldTick!.Value, data.Sessions!.Value, data.Consumed!.Select(k => k!), character, migrating,
                data.Sectors?.Select(s => new KeyValuePair<string, long>(s.Key, s.Value!.Value)),
                data.Resume is ResumeData r ? new SavedResume(r.SafePoint!, r.Sector, r.Position is ResumePositionData p
                    ? new SavedResumePosition(new GroundVector(p.At![0]!.Value, p.At[1]!.Value), new GroundVector(p.Facing![0]!.Value, p.Facing[1]!.Value))
                    : null) : null));
        }

        /// <summary>
        /// V3.23.11 : une paire <c>[x, z]</c> de nombres à virgule fixe : présente, deux éléments lisibles, chacun admis par
        /// <paramref name="admit"/> (erreur au chemin de l'élément sinon). Rend vrai si la paire est entière et admise.
        /// </summary>
        private static bool CheckPair(IReadOnlyList<Fixed?>? pair, string path, string what, Func<Fixed, bool> admit, string refusal, ValidationReport report)
        {
            if (pair is null)
            {
                Missing(report, path, what);
                return false;
            }
            if (pair.Count != 2)
            {
                report.Add(path, ValidationCode.OutOfRange, $"{pair.Count} nombres, deux attendus ({what}).");
                return false;
            }
            bool ok = true;
            for (int i = 0; i < 2; i++)
            {
                string at = $"{path}[{i}]";
                if (!(pair[i] is Fixed v))
                {
                    // Revue Codex de la PR #383 (9c3d092) : un élément manquant est signalé ici même (un appel direct au validateur, sans le
                    // lecteur JSON, n'a aucune autre erreur) ; sauf si le lecteur a déjà refusé cet élément ou la paire (une erreur, pas deux).
                    if (!report.Errors.Any(e => e.Path == at || e.Path == path)) Missing(report, at, what + ", élément " + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    ok = false;
                    continue;
                }
                if (!admit(v))
                {
                    report.Add(at, ValidationCode.OutOfRange, refusal);
                    ok = false;
                }
            }
            return ok;
        }

        private static SavedCharacter? CheckCharacter(CharacterData c, int version, ValidationReport report)
        {
            const string path = "$.data.character";
            if (c.Id is null) Missing(report, path + ".id", "identifiant du personnage");
            else if (!IsCharacterId(c.Id)) report.Add(path + ".id", ValidationCode.InvalidValue, $"identifiant « {c.Id} » invalide : minuscules, chiffres et « _ », {MaxCharacterIdLength} caractères au plus.");
            const string format = "minuscules, chiffres, « _ » et « . », 200 caractères au plus (format de l'écriture)";
            if (c.Class is null) Missing(report, path + ".class", "identifiant de classe");
            else if (!IsDataId(c.Class)) report.Add(path + ".class", ValidationCode.InvalidValue, $"identifiant de classe « {c.Class} » invalide : {format}.");
            if (c.Xp is null) Missing(report, path + ".xp", "expérience cumulée");
            else if (c.Xp < 0 || c.Xp > MaxXp) report.Add(path + ".xp", ValidationCode.OutOfRange, $"expérience hors de [0, {MaxXp}].");
            if (c.Talents is null) Missing(report, path + ".talents", "rangs des talents, éventuellement vide");
            else
            {
                // Revue Codex de la PR #44 : une sauvegarde construite en objets publics est contrôlée de même (un seul rang par talent).
                var seenTalents = new HashSet<string>(StringComparer.Ordinal);
                foreach (var t in c.Talents)
                    if (!IsDataId(t.Key)) report.Add(path + ".talents." + t.Key, ValidationCode.InvalidValue, $"identifiant de talent invalide : {format}.");
                    else if (t.Value is not int rank) Missing(report, path + ".talents." + t.Key, "rang");
                    else if (rank < 0) report.Add(path + ".talents." + t.Key, ValidationCode.InvalidValue, "un rang ne peut pas être négatif.");
                    else if (!seenTalents.Add(t.Key)) report.Add(path + ".talents." + t.Key, ValidationCode.DuplicateId, "talent donné deux fois.");
            }
            void Names(List<string?>? list, string field)
            {
                if (list is null) { Missing(report, $"{path}.{field}", "liste, éventuellement vide"); return; }
                if (list.Count > MaxSkills) { report.Add($"{path}.{field}", ValidationCode.LimitExceeded, $"{list.Count} compétences, au plus {MaxSkills}."); return; }
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is null) Missing(report, $"{path}.{field}[{i}]", "identifiant de compétence");
                    else if (!IsDataId(list[i])) report.Add($"{path}.{field}[{i}]", ValidationCode.InvalidValue, $"identifiant de compétence « {list[i]} » invalide : {format}.");
            }
            Names(c.ActiveSkills, "activeSkills");
            // Revue Codex de la PR #43 : l'ultime est obligatoire (null s'il n'y en a pas), comme le dit le schéma.
            if (!c.HasUltimate) Missing(report, path + ".ultimate", "ultime, ou null");
            else if (c.Ultimate != null && !IsDataId(c.Ultimate)) report.Add(path + ".ultimate", ValidationCode.InvalidValue, $"identifiant de compétence « {c.Ultimate} » invalide : {format}.");
            Names(c.PassiveSkills, "passiveSkills");
            // Sous-lot 12.3 (version 3) : inventaire et équipement. Leur cohérence avec le catalogue des objets (objets connus, piles, emplacements,
            // niveau requis) est vérifiée quand la partie reprend : la sauvegarde ne dépend pas des données du jeu.
            if (version < 3)
            {
                // Revue Codex de la PR #44 : refusés aussi quand ils sont seulement renseignés dans l'objet public (pas de perte silencieuse).
                foreach (string field in new[] { "inventory", "equipment" }.Where(f => c.Present.Contains(f) || (f == "inventory" ? c.Inventory != null : c.Equipment != null)))
                    report.Add($"{path}.{field}", ValidationCode.UnknownField, $"champ inconnu en version {version} (inventaire et équipement : version 3).");
            }
            else
            {
                if (c.Inventory is null) Missing(report, path + ".inventory", "places occupées de l'inventaire, éventuellement vide");
                else if (c.Inventory.Count > MaxInventory)   // revue Codex de la PR #44 : même borne que le lecteur JSON
                    report.Add(path + ".inventory", ValidationCode.LimitExceeded, $"{c.Inventory.Count} places, au plus {MaxInventory}.");
                else
                    for (int i = 0; i < c.Inventory.Count; i++) CheckStack(c.Inventory[i], $"{path}.inventory[{i}]", version, report);
                if (c.Equipment is null) Missing(report, path + ".equipment", "objet porté par emplacement, éventuellement vide");
                else if (c.Equipment.Count > MaxEquipment)
                    report.Add(path + ".equipment", ValidationCode.LimitExceeded, $"{c.Equipment.Count} emplacements, au plus {MaxEquipment}.");
                else
                {
                    // Revue Codex de la PR #44 : un emplacement une seule fois (sauvegarde construite en objets publics).
                    var seenSlots = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < c.Equipment.Count; i++)
                    {
                        KeyValuePair<string, string?> e = c.Equipment[i];
                        string slotPath = $"{path}.equipment.{e.Key}";
                        if (e.Key is null || !SlotId.IsMatch(e.Key) || e.Key.Length > 64) report.Add(slotPath, ValidationCode.InvalidValue, $"emplacement « {e.Key} » invalide.");
                        else if (!seenSlots.Add(e.Key)) report.Add(slotPath, ValidationCode.DuplicateId, $"emplacement « {e.Key} » donné deux fois.");
                        else if (e.Value is null) Missing(report, slotPath, "identifiant d'objet");
                        else if (!IsItemId(e.Value)) report.Add(slotPath, ValidationCode.InvalidValue, $"identifiant d'objet « {e.Value} » invalide.");
                        else if (i > 0 && string.CompareOrdinal(c.Equipment[i - 1].Key, e.Key) > 0)
                            report.Add(slotPath, ValidationCode.InvalidValue, "emplacements hors de l'ordre ordinal (forme canonique).");
                    }
                    // Sous-lot V1.3 (version 9) : objets portés sous leur forme d'instance (propriétés tirées obligatoires : sans elles, la forme
                    // simple, l'identifiant seul, est la forme canonique).
                    foreach (KeyValuePair<string, ItemStackData> e in c.EquipmentInstances ?? new List<KeyValuePair<string, ItemStackData>>())
                    {
                        string slotPath = $"{path}.equipment.{e.Key}";
                        if (version < 9) { report.Add(slotPath, ValidationCode.UnknownField, $"instance d'objet inconnue en version {version} (version 9)."); continue; }
                        if (!c.Equipment.Any(x => x.Key == e.Key)) { report.Add(slotPath, ValidationCode.InvalidValue, "propriétés d'un emplacement vide."); continue; }
                        // Sous-lot V1.4 (version 11) : une instance portée peut n'avoir qu'une qualité ou une usure.
                        bool state = CheckState(e.Value, slotPath, version, report);
                        if (e.Value.Properties is null)
                        {
                            if (!state) Missing(report, slotPath + ".properties", "propriétés tirées, qualité ou usure (sinon, l'identifiant seul)");
                        }
                        else CheckProperties(e.Value.Properties, slotPath + ".properties", report);
                    }
                }
            }
            // Sous-lot 12.5 (version 4) : état narratif personnel.
            SavedStory? story = null;
            if (version < 4)
            {
                // Comme l'inventaire et l'équipement (revue Codex de la PR #44) : refusé aussi quand il est renseigné hors du lecteur JSON.
                if (c.Present.Contains("story") || c.Story != null)
                    report.Add(path + ".story", ValidationCode.UnknownField, $"champ inconnu en version {version} (histoire : version 4).");
            }
            else if (c.Story is StoryStateData st) story = CheckStory(st, path + ".story", version, report);
            else Missing(report, path + ".story", "faits, quêtes, confiance, découvertes");
            // Sous-lot 12.6 (version 5) : expérience des métiers.
            if (version < 5)
            {
                // Comme l'histoire : refusé aussi quand il est renseigné hors du lecteur JSON.
                if (c.Present.Contains("professions") || c.Professions != null)
                    report.Add(path + ".professions", ValidationCode.UnknownField, $"champ inconnu en version {version} (métiers : version 5).");
            }
            else if (c.Professions is null) Missing(report, path + ".professions", "expérience de chaque métier, éventuellement vide");
            else if (c.Professions.Count > MaxProfessions) report.Add(path + ".professions", ValidationCode.LimitExceeded, $"{c.Professions.Count} métiers, au plus {MaxProfessions}.");
            else
                for (int i = 0; i < c.Professions.Count; i++)
                {
                    var p = c.Professions[i];
                    string pp = $"{path}.professions.{p.Key}";
                    if (p.Key is null || p.Key.Length > 64 || !SlotId.IsMatch(p.Key)) report.Add(pp, ValidationCode.InvalidValue, "métier mal formé.");
                    else if (p.Value is not long xp) Missing(report, pp, "expérience");
                    else if (xp < 1 || xp > MaxXp) report.Add(pp, ValidationCode.OutOfRange, $"expérience de métier hors de [1, {MaxXp}] (une expérience nulle n'est pas écrite).");
                    // Même règle que la revue Codex de la PR #44 : un métier une seule fois (sauvegarde construite en objets publics).
                    else if (i > 0 && string.CompareOrdinal(c.Professions[i - 1].Key, p.Key) >= 0) report.Add(pp, ValidationCode.InvalidValue, "métiers hors de l'ordre ordinal ou en double.");
                }
            // Sous-lot V1.1 (version 6) : bourse en pièces de cuivre.
            if (version < 6)
            {
                // Comme les métiers : refusée aussi quand elle est renseignée hors du lecteur JSON (pas de perte silencieuse).
                if (c.Present.Contains("money") || c.Money != null)
                    report.Add(path + ".money", ValidationCode.UnknownField, $"champ inconnu en version {version} (bourse : version 6).");
            }
            else if (c.Money is null) Missing(report, path + ".money", "bourse en pièces de cuivre, 0 pour une bourse vide");
            else if (!Coins.IsValid(c.Money.Value)) report.Add(path + ".money", ValidationCode.OutOfRange, $"bourse hors de [0, {Coins.Max}] cuivre.");
            // Sous-lot V1.4 (version 11) : fabrications tentées ; une sauvegarde antérieure n'en a fait aucune (compteur à 0).
            if (version < ItemStateSince)
            {
                if (c.Present.Contains("crafts") || c.Crafts != null)
                    report.Add(path + ".crafts", ValidationCode.UnknownField, $"champ inconnu en version {version} (fabrications : version {ItemStateSince}).");
            }
            else if (c.Crafts is null) Missing(report, path + ".crafts", "fabrications tentées, 0 au départ");
            else if (c.Crafts < 0 || c.Crafts > SavedCharacter.MaxCrafts) report.Add(path + ".crafts", ValidationCode.OutOfRange, $"fabrications hors de [0, {SavedCharacter.MaxCrafts}].");
            // Sous-lot V1.8c (version 12) : bonus actifs ; une sauvegarde antérieure n'en a aucun.
            if (version < BoonsSince)
            {
                if (c.Present.Contains("boons") || c.Boons != null)
                    report.Add(path + ".boons", ValidationCode.UnknownField, $"champ inconnu en version {version} (bonus actifs : version {BoonsSince}).");
            }
            else if (c.Boons is null) Missing(report, path + ".boons", "bonus actifs, éventuellement aucun");
            else CheckBoons(c.Boons, path + ".boons", report);
            // Sous-lot V2.5 (version 13) : registre des événements du monde ; une sauvegarde antérieure n'en a aucun (le personnage les découvre).
            if (version < EventsSince)
            {
                if (c.Present.Contains("events") || c.Events != null)
                    report.Add(path + ".events", ValidationCode.UnknownField, $"champ inconnu en version {version} (registre des événements : version {EventsSince}).");
            }
            else if (c.Events is null) Missing(report, path + ".events", "registre des événements du monde, éventuellement vide");
            else CheckEvents(c.Events, path + ".events", report, version);
            // Sous-lot V2.6 (version 14) : cicatrices des failles restées ouvertes ; une sauvegarde antérieure n'en a aucune.
            if (version < ScarsSince)
            {
                if (c.Present.Contains("scars") || c.Scars != null)
                    report.Add(path + ".scars", ValidationCode.UnknownField, $"champ inconnu en version {version} (cicatrices : version {ScarsSince}).");
            }
            else if (c.Scars is null) Missing(report, path + ".scars", "cicatrices des failles restées ouvertes, éventuellement aucune");
            else CheckScars(c.Scars, path + ".scars", report);
            // Sous-lot V2.10 (version 16) : stock des marchands, facultatif ; une sauvegarde antérieure n'en a aucun (tout est plein).
            if (version < StockSince)
            {
                if (c.Present.Contains("stock") || c.Stock != null)
                    report.Add(path + ".stock", ValidationCode.UnknownField, $"champ inconnu en version {version} (stock des marchands : version {StockSince}).");
            }
            else if (c.Stock != null) CheckStock(c.Stock, path + ".stock", report);
            // Sous-lot V2.16 (version 17) : aspect du héros, facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < LookSince)
            {
                if (c.Present.Contains("look") || c.Look != null)
                    report.Add(path + ".look", ValidationCode.UnknownField, $"champ inconnu en version {version} (aspect du héros : version {LookSince}).");
            }
            else if (c.Look != null) CheckLook(c.Look, path + ".look", report);
            // Compagnons (version 20) : la troupe, facultative ; une sauvegarde antérieure n'en a pas.
            if (version < CompanionsSince)
            {
                if (c.Present.Contains("companions") || c.Companions != null)
                    report.Add(path + ".companions", ValidationCode.UnknownField, $"champ inconnu en version {version} (compagnons : version {CompanionsSince}).");
            }
            else if (c.Companions != null) CheckCompanions(c.Companions, path + ".companions", report);
            // Pêche et carnet (version 21) : facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < FishingSince)
            {
                if (c.Present.Contains("fishing") || c.Fishing != null)
                    report.Add(path + ".fishing", ValidationCode.UnknownField, $"champ inconnu en version {version} (pêche et carnet : version {FishingSince}).");
            }
            else if (c.Fishing != null) CheckFishing(c.Fishing, path + ".fishing", report);
            // Sous-lot V2.28d (2b) (version 22) : la monture, facultative ; une sauvegarde antérieure n'en a pas.
            if (version < MountSince)
            {
                if (c.Present.Contains("mount") || c.Mount != null)
                    report.Add(path + ".mount", ValidationCode.UnknownField, $"champ inconnu en version {version} (monture : version {MountSince}).");
            }
            else if (c.Mount != null && !Mounts.Contains(c.Mount))
                report.Add(path + ".mount", ValidationCode.UnknownReference, $"monture inconnue (connues : {string.Join(", ", Mounts)}).");
            // V3.24.1 (version 42) : le Cerf d'Aube, inconnu avant.
            else if (c.Mount == StagMount && version < BellsSince)
                report.Add(path + ".mount", ValidationCode.UnknownReference, $"monture « {StagMount} » inconnue en version {version} (Cerf d'Aube : version {BellsSince}).");
            // Relecture de la PR #184 : « mount » présent mais pas une chaîne (null, nombre) : une seule erreur à ce chemin.
            else if (c.Present.Contains("mount") && c.Mount is null && !report.Errors.Any(e => e.Path == path + ".mount"))
                report.Add(path + ".mount", ValidationCode.WrongType, "monture : une chaîne attendue (absente sans monture).");
            // Sous-lot V2.29 (2) (version 23) : cases explorées, facultatives ; une sauvegarde antérieure n'en a pas.
            if (version < ExploredSince)
            {
                if (c.Present.Contains("explored") || c.Explored != null)
                    report.Add(path + ".explored", ValidationCode.UnknownField, $"champ inconnu en version {version} (cases explorées : version {ExploredSince}).");
            }
            else if (c.Explored != null)
            {
                if (c.Explored.Count > MaxExploredZones)
                    report.Add(path + ".explored", ValidationCode.OutOfRange, $"{c.Explored.Count} zones, au plus {MaxExploredZones}.");
                foreach (KeyValuePair<string, string?> e in c.Explored)
                {
                    if (!IsZoneId(e.Key)) report.Add(path + ".explored." + e.Key, ValidationCode.InvalidValue, "identifiant de zone mal formé (« zone.<nom> », 64 caractères au plus).");
                    else if (e.Value is null || e.Value.Length < 2 || e.Value.Length > MaxExploredHex || e.Value.Length % 2 != 0 || !ExploredHex.IsMatch(e.Value))
                        report.Add(path + ".explored." + e.Key, ValidationCode.InvalidValue,
                            $"cases explorées : chaîne hexadécimale en minuscules, de longueur paire, de 2 à {MaxExploredHex} caractères.");
                }
            }
            // Cartes à la taverne (version 25) : facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < CardsSince)
            {
                if (c.Present.Contains("cards") || c.Cards != null)
                    report.Add(path + ".cards", ValidationCode.UnknownField, $"champ inconnu en version {version} (cartes à la taverne : version {CardsSince}).");
            }
            else if (c.Cards != null)
            {
                CheckCards(c.Cards, path + ".cards", report);
                // Titre actif (version 26) : « shown » n'existe pas avant ; un As seulement ; un seul titre affiché (pas celui de la guilde avec).
                if (c.Cards.Present.Contains("shown") && version < CardTitleSince)
                    report.Add(path + ".cards.shown", ValidationCode.UnknownField, $"champ inconnu en version {version} (titre actif : version {CardTitleSince}).");
                else if (c.Cards.Shown == true && c.Cards.Wins is long aw && aw < SavedCards.VictoriesForReward)
                    report.Add(path + ".cards.shown", ValidationCode.InvalidValue, $"titre « As des Trois Feux » affiché avant {SavedCards.VictoriesForReward} victoires.");
                else if (c.Cards.Shown == true && story?.Guild?.Title != null)
                    report.Add(path + ".cards.shown", ValidationCode.InvalidValue, "un seul titre affiché : la carte de guilde en affiche déjà un.");
            }
            // Les 12 fêtes d'Orsédia (version 27) : facultatif ; une sauvegarde antérieure n'en a pas. Un seul titre affiché en tout.
            if (version < FeastsSince)
            {
                if (c.Present.Contains("feasts") || c.Feasts != null)
                    report.Add(path + ".feasts", ValidationCode.UnknownField, $"champ inconnu en version {version} (fêtes d'Orsédia : version {FeastsSince}).");
            }
            else if (c.Feasts != null)
            {
                CheckFeasts(c.Feasts, path + ".feasts", report);
                if (c.Feasts.Shown != null && (c.Cards?.Shown == true || story?.Guild?.Title != null))
                    report.Add(path + ".feasts.shown", ValidationCode.InvalidValue, "un seul titre affiché : la carte de guilde ou les cartes en affichent déjà un.");
            }
            // Lieux reconstruits (version 28) : facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < RebuildsSince)
            {
                if (c.Present.Contains("rebuilds") || c.Rebuilds != null)
                    report.Add(path + ".rebuilds", ValidationCode.UnknownField, $"champ inconnu en version {version} (lieux reconstruits : version {RebuildsSince}).");
            }
            else if (c.Rebuilds != null) CheckRebuilds(c.Rebuilds, path + ".rebuilds", report, version);
            // Maison du joueur (version 29) : facultative ; une sauvegarde antérieure n'en a pas.
            if (version < HomeSince)
            {
                if (c.Present.Contains("home") || c.Home != null)
                    report.Add(path + ".home", ValidationCode.UnknownField, $"champ inconnu en version {version} (maison du joueur : version {HomeSince}).");
            }
            else if (c.Home != null) CheckHome(c.Home, path + ".home", version, report);
            else if (c.Present.Contains("home")) Missing(report, path + ".home", "maison");
            // Sous-lot V2.42.1 (version 32) : autels purifiés, facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < CorruptionSince)
            {
                if (c.Present.Contains("corruption") || c.Corruption != null)
                    report.Add(path + ".corruption", ValidationCode.UnknownField, $"champ inconnu en version {version} (corruption : version {CorruptionSince}).");
            }
            else if (c.Corruption != null) CheckCorruption(c.Corruption, path + ".corruption", report);
            else if (c.Present.Contains("corruption")) Missing(report, path + ".corruption", "autels purifiés");
            // V3.17 (version 34) : collections et sacs portés, facultatifs ; une sauvegarde antérieure n'en a pas.
            if (version < CollectionsSince)
            {
                if (c.Present.Contains("collections") || c.Collections != null)
                    report.Add(path + ".collections", ValidationCode.UnknownField, $"champ inconnu en version {version} (collections : version {CollectionsSince}).");
                if (c.Present.Contains("bags") || c.Bags != null)
                    report.Add(path + ".bags", ValidationCode.UnknownField, $"champ inconnu en version {version} (sacs portés : version {CollectionsSince}).");
            }
            else
            {
                if (c.Collections != null)
                {
                    CheckCollections(c.Collections, path + ".collections", report);
                    if (c.Collections.Shown != null && (c.Cards?.Shown == true || story?.Guild?.Title != null || c.Feasts?.Shown != null))
                        report.Add(path + ".collections.shown", ValidationCode.InvalidValue, "un seul titre affiché : la carte de guilde, les cartes ou une fête en affichent déjà un.");
                }
                else if (c.Present.Contains("collections")) Missing(report, path + ".collections", "collections");
                if (c.Bags != null) CheckBags(c.Bags, path + ".bags", report);
                else if (c.Present.Contains("bags")) Missing(report, path + ".bags", "sacs portés");
            }
            // V3.19 (version 35) : exploration récompensée, facultative ; une sauvegarde antérieure n'en a pas.
            if (version < ExplorationSince)
            {
                if (c.Present.Contains("exploration") || c.Exploration != null)
                    report.Add(path + ".exploration", ValidationCode.UnknownField, $"champ inconnu en version {version} (exploration : version {ExplorationSince}).");
            }
            else if (c.Exploration != null)
            {
                // V3.24.3 (version 44) : cartes postales de l'album, inconnues avant.
                if (version < PostcardsSince && c.Exploration.Postcards != null)
                    report.Add(path + ".exploration.postcards", ValidationCode.UnknownField, $"champ inconnu en version {version} (cartes postales : version {PostcardsSince}).");
                else CheckExploration(c.Exploration, path + ".exploration", report, version);
            }
            else if (c.Present.Contains("exploration")) Missing(report, path + ".exploration", "exploration");
            // V3.21 (version 37) : réveil renforcé des donjons, facultatif ; une sauvegarde antérieure n'en a pas.
            if (version < EranceSince)
            {
                if (c.Present.Contains("erance") || c.Erance != null)
                    report.Add(path + ".erance", ValidationCode.UnknownField, $"champ inconnu en version {version} (réveil renforcé : version {EranceSince}).");
            }
            else if (c.Erance != null) CheckErance(c.Erance, path + ".erance", report);
            else if (c.Present.Contains("erance")) Missing(report, path + ".erance", "réveil renforcé");
            // V3.22 (version 38) : arène du camp, facultative ; une sauvegarde antérieure n'en a pas.
            if (version < ArenaSince)
            {
                if (c.Present.Contains("arena") || c.Arena != null)
                    report.Add(path + ".arena", ValidationCode.UnknownField, $"champ inconnu en version {version} (arène du camp : version {ArenaSince}).");
            }
            else if (c.Arena != null) CheckArena(c.Arena, path + ".arena", report);
            else if (c.Present.Contains("arena")) Missing(report, path + ".arena", "arène du camp");
            // V3.23.12 (version 41) : dégâts du joueur lui-même dans une occurrence, inconnus avant.
            if (version < WorldBossOwnSince && c.WorldBosses != null)
                for (int i = 0; i < c.WorldBosses.Occurrences.Count; i++)
                    if (c.WorldBosses.Occurrences[i].Own.Count > 0)
                        report.Add($"{path}.worldBosses.occurrences[{i}].own", ValidationCode.UnknownField,
                            $"champ inconnu en version {version} (dégâts du joueur lui-même : version {WorldBossOwnSince}).");
            // V3.23 (version 39) : boss du monde, facultatifs ; déjà construits (et leur forme vérifiée) par le lecteur.
            if (version < WorldBossesSince && (c.Present.Contains("worldBosses") || c.WorldBosses != null))
                report.Add(path + ".worldBosses", ValidationCode.UnknownField, $"champ inconnu en version {version} (boss du monde : version {WorldBossesSince}).");
            else if (c.Present.Contains("worldBosses") && c.WorldBosses != null && c.WorldBosses.IsEmpty)
                report.Add(path + ".worldBosses", ValidationCode.InvalidValue, "boss du monde vides : le champ est absent quand il n'y a rien.");
            // V3.24.2 (version 43) : chronique du Bourg, facultative ; déjà construite (et sa forme vérifiée) par le lecteur.
            if (version < ChronicleSince && (c.Present.Contains("chronicle") || c.Chronicle != null))
                report.Add(path + ".chronicle", ValidationCode.UnknownField, $"champ inconnu en version {version} (chronique du Bourg : version {ChronicleSince}).");
            else if (c.Present.Contains("chronicle") && c.Chronicle != null && c.Chronicle.IsEmpty)
                report.Add(path + ".chronicle", ValidationCode.InvalidValue, "chronique vide : le champ est absent quand elle n'est pas tenue.");
            // V3.24.4 (version 45) : Héroïque des donjons, facultatif ; déjà construit (et sa forme vérifiée) par le lecteur.
            if (version < HeroicSince && (c.Present.Contains("heroic") || c.Heroic != null))
                report.Add(path + ".heroic", ValidationCode.UnknownField, $"champ inconnu en version {version} (Héroïque : version {HeroicSince}).");
            else if (c.Present.Contains("heroic") && c.Heroic != null && c.Heroic.IsEmpty)
                report.Add(path + ".heroic", ValidationCode.InvalidValue, "Héroïque vide : le champ est absent quand il n'y a rien.");
            // V3.24.6 (version 46) : échoppes, facultatives ; déjà construites (et leur forme vérifiée) par le lecteur.
            if (version < StallsSince && (c.Present.Contains("stalls") || c.Stalls != null))
                report.Add(path + ".stalls", ValidationCode.UnknownField, $"champ inconnu en version {version} (échoppes : version {StallsSince}).");
            else if (c.Present.Contains("stalls") && c.Stalls != null && c.Stalls.IsEmpty)
                report.Add(path + ".stalls", ValidationCode.InvalidValue, "échoppes vides : le champ est absent quand il n'y a rien.");
            // V3.24.6d (version 48) : fraîcheur et commandes croisées, inconnues avant.
            if (version >= StallsSince && version < CrossOrdersSince)
                foreach (string at in c.StallFreshPaths)
                    report.Add(at, ValidationCode.UnknownField, $"champ inconnu en version {version} (fraîcheur et commandes croisées : version {CrossOrdersSince}).");
            // V3.30.0 (version 49) : souvenirs des habitués, inconnus avant.
            if (version >= StallsSince && version < RegularsSince)
                foreach (string at in c.StallRegularPaths)
                    report.Add(at, ValidationCode.UnknownField, $"champ inconnu en version {version} (habitués des échoppes : version {RegularsSince}).");
            // V3.30.1 (version 50) : mémoire des rumeurs, facultative ; déjà construite (et sa forme vérifiée) par le lecteur.
            if (version < RumorsSince && (c.Present.Contains("rumors") || c.Rumors != null))
                report.Add(path + ".rumors", ValidationCode.UnknownField, $"champ inconnu en version {version} (rumeurs : version {RumorsSince}).");
            else if (c.Present.Contains("rumors") && c.Rumors != null && c.Rumors.IsEmpty)
                report.Add(path + ".rumors", ValidationCode.InvalidValue, "mémoire des rumeurs vide : le champ est absent quand il n'y a rien.");
            if (!report.IsValid) return null;
            return new SavedCharacter(c.Id!, c.Class!, c.Xp!.Value, c.Talents!.ToDictionary(t => t.Key, t => t.Value!.Value, StringComparer.Ordinal),
                c.ActiveSkills!.Select(s => s!), c.Ultimate, c.PassiveSkills!.Select(s => s!),
                version < 3 ? null : c.Inventory!.Select(st => Instance(st!.Item!, st.Count!.Value, st, version)),
                version < 3 ? null : c.Equipment!.ToDictionary(e => e.Key, e => e.Value!, StringComparer.Ordinal), story,
                version < 5 ? null : c.Professions!.ToDictionary(p => p.Key, p => p.Value!.Value, StringComparer.Ordinal),
                version < 6 ? 0 : c.Money!.Value, null,
                version < 9 || c.EquipmentInstances is null ? null : c.EquipmentInstances.ToDictionary(e => e.Key,
                    e => Instance(c.Equipment!.First(x => x.Key == e.Key).Value!, 1, e.Value, version), StringComparer.Ordinal),
                version < ItemStateSince ? 0 : c.Crafts!.Value,
                version < BoonsSince ? null : c.Boons!.Select(b => new SavedBoon(BoonKindOf(b!.Kind!), b.Item!, b.Ticks!.Value)),
                version < EventsSince ? null : c.Events!.Select(e => new SavedEvent(e!.Id!, e.Won!.Value, e.Lost!.Value, e.Last!.Value,
                    (EventOutcome)SavedEvent.OutcomeNames.ToList().IndexOf(e.Outcome!), e.Owed ?? false, e.LostDay ?? -1, (int)(e.Recovered ?? 0), e.RecoveredOnce ?? false)),
                version < ScarsSince ? null : c.Scars!.Select(x => new SavedScar(x!.Id!, x.Stage!.Value, x.Since!.Value, x.Born!.Value)),
                c.Stock?.Select(x => new SavedStock(x!.Id!, x.Bought!.Value, x.Resold!.Value, x.Day!.Value)),
                c.Look is null ? null : new SavedLook(c.Look.Body!, c.Look.Hair!.Value, c.Look.Beard!.Value, c.Look.Dark!.Value, c.Look.HairTone!.Value, c.Look.Palette!.Value),
                c.Companions is null ? null : new SavedCompanions(c.Companions.Slots!.Value,
                    c.Companions.Recruited!.Select(x => new SavedCompanion(x!.Id!, x.Bond!.Value, x.Approval!.Value, x.Trait, x.Down!.Value)),
                    c.Companions.Active!.Select(a => a!),
                    c.Companions.Former?.Select(x => new SavedCompanion(x!.Id!, 0, x.Approval!.Value, x.Trait, false))),
                c.Fishing is null ? null : new SavedFishing(c.Fishing.Casts!.Value, c.Fishing.Log!.Select(x => new SavedCatch(x!.Fish!, x.Count!.Value, x.Best!.Value))),
                c.Mount, c.Explored?.ToDictionary(e => e.Key, e => e.Value!, StringComparer.Ordinal), Cards(c.Cards), Feasts(c.Feasts), Rebuilds(c.Rebuilds),
                c.Home is null ? null : new SavedHome(c.Home.Stage!.Value, c.Home.Given!.Select(g => new KeyValuePair<string, long>(g.Key, g.Value!.Value)),
                    c.Home.Placed!.Select(x => new SavedPiece(x!.Piece!, x.X!.Value, x.Z!.Value, x.Turn!.Value)),
                    c.Home.Chest!.Select(st => Instance(st!.Item!, st.Count!.Value, st, version))),
                c.Corruption is null ? null : new SavedCorruption(c.Corruption.Select(e => new KeyValuePair<string, long>(e.Key, e.Value!.Value))),
                c.Collections is null ? null : new SavedCollections(
                    c.Collections.Bestiary?.Select(e => new KeyValuePair<string, long>(e.Key, e.Value!.Value)),
                    c.Collections.Exploits?.Select(x => x!), c.Collections.Books?.Select(x => x!), c.Collections.Trophies?.Select(x => x!), c.Collections.Shown),
                c.Bags?.Select(b => b!),
                c.Exploration is null ? null : new SavedExploration(c.Exploration.Done?.Select(k => k!) ?? Array.Empty<string>(),
                    c.Exploration.Hunts?.Select(h => new KeyValuePair<string, int>(h.Key, h.Value!.Value)) ?? Array.Empty<KeyValuePair<string, int>>(),
                    c.Exploration.Postcards?.Select(k => k!)),
                c.Erance is null ? null : new SavedErance(c.Erance.Select(e => new SavedEranceEntry(e.Key, e.Value!.Wins ?? 0, e.Value.Day, e.Value.Active))),
                c.Arena is null ? null : new SavedArena(c.Arena.Cleared!.Select(k => k!), Pairs(c.Arena.Best), Pairs(c.Arena.Wins), Pairs(c.Arena.Paid),
                    c.Arena.Owed?.Select(k => k!) ?? Array.Empty<string>()),
                version < WorldBossesSince ? null : c.WorldBosses,
                version < ChronicleSince ? null : c.Chronicle,
                version < HeroicSince ? null : c.Heroic,
                version < StallsSince ? null : c.Stalls,
                version < RumorsSince ? null : c.Rumors);
        }

        private static IEnumerable<KeyValuePair<string, long>> Pairs(List<KeyValuePair<string, long?>>? list) =>
            list?.Select(e => new KeyValuePair<string, long>(e.Key, e.Value!.Value)) ?? Array.Empty<KeyValuePair<string, long>>();

        /// <summary>
        /// V3.22 (version 38) : arène du camp : <c>cleared</c> obligatoire, de 1 à <see cref="SavedArena.MaxChallenges"/> épreuves bien formées
        /// en ordre ordinal sans doublon (absente quand il n'y a rien) ; <c>best</c> (ms, de 1 à <see cref="SavedArena.MaxBestMs"/>), <c>wins</c>
        /// (de 1 à <see cref="SavedArena.MaxWins"/>), <c>paid</c> (jour du monde) : facultatifs, en ordre ordinal, sur des épreuves réussies ;
        /// <c>owed</c> : facultatif, épreuves réussies en ordre ordinal sans doublon.
        /// </summary>
        private static void CheckArena(SavedArenaData x, string path, ValidationReport report)
        {
            if (x.Cleared is null) { Missing(report, path + ".cleared", "épreuves réussies"); return; }
            if (x.Cleared.Count < 1 || x.Cleared.Count > SavedArena.MaxChallenges)
            { report.Add(path + ".cleared", ValidationCode.OutOfRange, $"de 1 à {SavedArena.MaxChallenges} épreuves (« arena » est absent quand il n'y a rien)."); return; }
            var done = new HashSet<string>(StringComparer.Ordinal);
            bool Ids(List<string?> list, string p)
            {
                bool good = true;
                for (int i = 0; i < list.Count; i++)
                {
                    string ip = $"{p}[{i}]";
                    if (list[i] is not string id || !SavedRebuild.IsLocalId(id) || id.Length > 48) { report.Add(ip, ValidationCode.InvalidValue, "épreuve mal formée."); good = false; }
                    else if (i > 0 && list[i - 1] != null && string.CompareOrdinal(list[i - 1], id) >= 0) { report.Add(ip, ValidationCode.InvalidValue, "épreuves en ordre ordinal, sans doublon."); good = false; }
                }
                return good;
            }
            if (!Ids(x.Cleared, path + ".cleared")) return;
            foreach (string? id in x.Cleared) done.Add(id!);
            void Map(List<KeyValuePair<string, long?>>? list, string field, long min, long max, string what)
            {
                if (list is null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    string p = path + "." + field + "." + list[i].Key;
                    if (!done.Contains(list[i].Key)) { report.Add(p, ValidationCode.InvalidValue, "épreuve qui n'est pas réussie (« cleared »)."); continue; }
                    if (i > 0 && string.CompareOrdinal(list[i - 1].Key, list[i].Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "épreuves en ordre ordinal, sans doublon.");
                    if (list[i].Value is null) report.Add(p, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
                    else if (list[i].Value < min || list[i].Value > max) report.Add(p, ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}].");
                }
            }
            Map(x.Best, "best", 1, SavedArena.MaxBestMs, "meilleur temps en ms");
            Map(x.Wins, "wins", 1, SavedArena.MaxWins, "victoires");
            Map(x.Paid, "paid", 0, SavedEvent.MaxDay, "jour de la dernière récompense");
            if (x.Owed != null && Ids(x.Owed, path + ".owed"))
                for (int i = 0; i < x.Owed.Count; i++)
                    if (!done.Contains(x.Owed[i]!)) report.Add($"{path}.owed[{i}]", ValidationCode.InvalidValue, "récompense due d'une épreuve qui n'est pas réussie.");
        }

        /// <summary>
        /// V3.17 (version 34) : forme des collections : espèces « species.… » avec de 1 à <see cref="SavedCollections.MaxWins"/> victoires, en
        /// ordre ordinal ; hauts faits, livres et trophées bien nommés, triés et sans doublon, sous leurs bornes ; titre « title.… ». Un champ
        /// présent n'est jamais vide (absent : vide).
        /// </summary>
        private static void CheckCollections(SavedCollectionsData d, string path, ValidationReport report)
        {
            if (d.Bestiary != null)
            {
                if (d.Bestiary.Count == 0) report.Add(path + ".bestiary", ValidationCode.OutOfRange, "bestiaire vide : champ absent.");
                else if (d.Bestiary.Count > SavedCollections.MaxSpecies)
                    report.Add(path + ".bestiary", ValidationCode.LimitExceeded, $"{d.Bestiary.Count} espèces, au plus {SavedCollections.MaxSpecies}.");
                for (int i = 0; i < d.Bestiary.Count; i++)
                {
                    string p = path + ".bestiary." + d.Bestiary[i].Key;
                    if (!SavedCollections.IsId(d.Bestiary[i].Key, "species")) report.Add(p, ValidationCode.InvalidValue, $"espèce « {d.Bestiary[i].Key} » mal formée : « species.… ».");
                    else if (d.Bestiary[i].Value is not long wins) Missing(report, p, "victoires");
                    else if (wins < 1 || wins > SavedCollections.MaxWins) report.Add(p, ValidationCode.OutOfRange, $"victoires hors de [1, {SavedCollections.MaxWins}].");
                    else if (i > 0 && string.CompareOrdinal(d.Bestiary[i - 1].Key, d.Bestiary[i].Key) >= 0)
                        report.Add(p, ValidationCode.InvalidValue, "espèces hors de l'ordre ordinal (forme canonique).");
                }
            }
            CheckIds(d.Exploits, "exploit", SavedCollections.MaxExploits, path + ".exploits", report);
            CheckIds(d.Books, "book", SavedCollections.MaxBooks, path + ".books", report);
            CheckIds(d.Trophies, "trophy", SavedCollections.MaxTrophies, path + ".trophies", report);
            if (d.Present.Contains("shown") && d.Shown is null) Missing(report, path + ".shown", "titre affiché (absent : aucun)");
            else if (d.Shown != null && !SavedCollections.IsId(d.Shown, "title"))
                report.Add(path + ".shown", ValidationCode.InvalidValue, $"titre « {d.Shown} » mal formé : « title.… ».");
        }

        private static void CheckIds(List<string?>? list, string prefix, int max, string path, ValidationReport report)
        {
            if (list is null) return;
            if (list.Count == 0) { report.Add(path, ValidationCode.OutOfRange, "liste vide : champ absent."); return; }
            if (list.Count > max) { report.Add(path, ValidationCode.LimitExceeded, $"{list.Count} entrées, au plus {max}."); return; }
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (list[i] is null) Missing(report, p, $"identifiant « {prefix}.… »");
                else if (!SavedCollections.IsId(list[i], prefix)) report.Add(p, ValidationCode.InvalidValue, $"identifiant « {list[i]} » mal formé : « {prefix}.… ».");
                else if (i > 0 && list[i - 1] != null && string.CompareOrdinal(list[i - 1], list[i]) >= 0)
                    report.Add(p, ValidationCode.InvalidValue, "entrées hors de l'ordre ordinal ou en double (forme canonique).");
            }
        }

        /// <summary>V3.17 (version 34) : sacs portés : de 1 à <see cref="ItemValidator.MaxBagSlots"/> objets « item.… ».</summary>
        private static void CheckBags(List<string?> bags, string path, ValidationReport report)
        {
            if (bags.Count == 0) { report.Add(path, ValidationCode.OutOfRange, "aucun sac : champ absent."); return; }
            if (bags.Count > ItemValidator.MaxBagSlots) { report.Add(path, ValidationCode.LimitExceeded, $"{bags.Count} sacs, au plus {ItemValidator.MaxBagSlots}."); return; }
            for (int i = 0; i < bags.Count; i++)
                if (bags[i] is null) Missing(report, $"{path}[{i}]", "sac « item.… »");
                else if (!IsItemId(bags[i])) report.Add($"{path}[{i}]", ValidationCode.InvalidValue, $"identifiant d'objet « {bags[i]} » invalide.");
        }

        /// <summary>
        /// Maison du joueur (version 29) : paliers finis dans [0, <see cref="SavedHome.MaxStages"/>] ; apports comme ceux d'un chantier ;
        /// meubles posés bien formés (cases dans [0, <see cref="SavedHome.MaxCells"/>[, quart de tour dans [0, 3]), au plus
        /// <see cref="SavedHome.MaxPieces"/>, rangés par case (z, puis x) sans doublon ; coffre de <see cref="SavedHome.MaxChest"/> places au
        /// plus, chacune comme une place de l'inventaire.
        /// </summary>
        private static void CheckHome(SavedHomeData h, string p, int version, ValidationReport report)
        {
            if (h.Stage is null) Missing(report, p + ".stage", "paliers d'agrandissement finis");
            else if (h.Stage < 0 || h.Stage > SavedHome.MaxStages) report.Add(p + ".stage", ValidationCode.OutOfRange, $"paliers finis hors de [0, {SavedHome.MaxStages}].");
            if (h.Given is null) Missing(report, p + ".given", "apports du palier en cours, éventuellement vides");
            else if (h.Given.Count > SavedRebuild.MaxNeeds) report.Add(p + ".given", ValidationCode.LimitExceeded, $"au plus {SavedRebuild.MaxNeeds} besoins.");
            else
                for (int k = 0; k < h.Given.Count; k++)
                {
                    string gp = p + ".given." + h.Given[k].Key;
                    if (!SavedRebuild.IsLocalId(h.Given[k].Key)) report.Add(gp, ValidationCode.InvalidValue, "besoin mal formé.");
                    else if (k > 0 && string.CompareOrdinal(h.Given[k - 1].Key, h.Given[k].Key) >= 0) report.Add(gp, ValidationCode.InvalidValue, "besoins en ordre ordinal, sans doublon.");
                    if (h.Given[k].Value is null) Missing(report, gp, "quantité");
                    else if (h.Given[k].Value < 1 || h.Given[k].Value > SavedRebuild.MaxAmount)
                        report.Add(gp, ValidationCode.OutOfRange, $"quantité hors de [1, {SavedRebuild.MaxAmount}] (un besoin sans apport est absent).");
                }
            if (h.Placed is null) Missing(report, p + ".placed", "meubles posés, éventuellement aucun");
            else if (h.Placed.Count > SavedHome.MaxPieces) report.Add(p + ".placed", ValidationCode.LimitExceeded, $"au plus {SavedHome.MaxPieces} meubles.");
            else
                for (int i = 0; i < h.Placed.Count; i++)
                {
                    string pp = $"{p}.placed[{i}]";
                    if (!(h.Placed[i] is SavedPieceData x)) { Missing(report, pp, "meuble posé"); continue; }
                    if (x.Piece is null) Missing(report, pp + ".piece", "meuble");
                    else if (!SavedRebuild.IsLocalId(x.Piece)) report.Add(pp + ".piece", ValidationCode.InvalidValue, "meuble mal formé.");
                    if (x.X is null) Missing(report, pp + ".x", "case en x");
                    else if (x.X < 0 || x.X >= SavedHome.MaxCells) report.Add(pp + ".x", ValidationCode.OutOfRange, $"case hors de [0, {SavedHome.MaxCells - 1}].");
                    if (x.Z is null) Missing(report, pp + ".z", "case en z");
                    else if (x.Z < 0 || x.Z >= SavedHome.MaxCells) report.Add(pp + ".z", ValidationCode.OutOfRange, $"case hors de [0, {SavedHome.MaxCells - 1}].");
                    if (x.Turn is null) Missing(report, pp + ".turn", "quarts de tour");
                    else if (x.Turn < 0 || x.Turn > 3) report.Add(pp + ".turn", ValidationCode.OutOfRange, "quarts de tour hors de [0, 3].");
                    if (i > 0 && h.Placed[i - 1] is SavedPieceData prev && prev.X is int px && prev.Z is int pz && x.X is int cx && x.Z is int cz
                        && (pz > cz || (pz == cz && px >= cx)))
                        report.Add(pp, ValidationCode.InvalidValue, "meubles rangés par case (z, puis x), deux meubles jamais sur la même case.");
                }
            if (h.Chest is null) Missing(report, p + ".chest", "places du coffre, éventuellement vide");
            else if (h.Chest.Count > SavedHome.MaxChest) report.Add(p + ".chest", ValidationCode.LimitExceeded, $"au plus {SavedHome.MaxChest} places.");
            else for (int i = 0; i < h.Chest.Count; i++) CheckStack(h.Chest[i], $"{p}.chest[{i}]", version, report);
        }

        /// <summary>
        /// Sous-lot V2.42.1 (version 32) : autels purifiés : au moins un, au plus <see cref="SavedCorruption.MaxEntries"/>, terres bien formées en
        /// ordre ordinal sans doublon, jour de la dernière purification dans [0, <see cref="SavedEvent.MaxDay"/>].
        /// </summary>
        private static void CheckCorruption(List<KeyValuePair<string, long?>> x, string path, ValidationReport report)
        {
            if (x.Count == 0) { report.Add(path, ValidationCode.InvalidValue, "autels vides : « corruption » est absent quand il n'y a rien."); return; }
            if (x.Count > SavedCorruption.MaxEntries) { report.Add(path, ValidationCode.LimitExceeded, $"{x.Count} autels, au plus {SavedCorruption.MaxEntries}."); return; }
            for (int i = 0; i < x.Count; i++)
            {
                string p = path + "." + x[i].Key;
                if (!SavedRebuild.IsLocalId(x[i].Key)) { report.Add(p, ValidationCode.InvalidValue, "terre mal formée."); continue; }
                if (i > 0 && string.CompareOrdinal(x[i - 1].Key, x[i].Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "terres en ordre ordinal, sans doublon.");
                if (x[i].Value is null) report.Add(p, ValidationCode.MissingField, "champ obligatoire absent (jour de la purification).");
                else if (x[i].Value < 0 || x[i].Value > SavedEvent.MaxDay) report.Add(p, ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
            }
        }

        /// <summary>
        /// V3.19 (version 35) : exploration : pas vide (absente quand il n'y a rien) ; <c>done</c> : au plus <see cref="SavedExploration.MaxDone"/>
        /// clés bien formées (<see cref="EdS.Data.Exploration.ExplorationValidator.IsKey"/>), en ordre ordinal sans doublon ; <c>hunts</c> : au
        /// plus <see cref="SavedExploration.MaxHunts"/> chasses bien formées, en ordre ordinal, étape dans [1, <see cref="SavedExploration.MaxStage"/>],
        /// jamais une chasse déjà finie.
        /// </summary>
        private static void CheckExploration(SavedExplorationData x, string path, ValidationReport report, int version)
        {
            if ((x.Done is null || x.Done.Count == 0) && (x.Hunts is null || x.Hunts.Count == 0) && x.Postcards is null)
            { report.Add(path, ValidationCode.InvalidValue, "exploration vide : « exploration » est absent quand il n'y a rien."); return; }
            // V3.24.3 (version 44) : cartes postales : présentes, de 1 à MaxPostcards points de vue bien formés, en ordre ordinal, sans doublon.
            if (x.Postcards != null)
            {
                if (x.Postcards.Count == 0) report.Add(path + ".postcards", ValidationCode.InvalidValue, "aucune carte postale : « postcards » est absent quand l'album est vide.");
                else if (x.Postcards.Count > SavedExploration.MaxPostcards)
                    report.Add(path + ".postcards", ValidationCode.LimitExceeded, $"{x.Postcards.Count} cartes postales, au plus {SavedExploration.MaxPostcards}.");
                else
                    for (int i = 0; i < x.Postcards.Count; i++)
                    {
                        string p = $"{path}.postcards[{i}]";
                        if (!SavedExploration.IsPostcardId(x.Postcards[i])) report.Add(p, ValidationCode.InvalidValue, "point de vue mal formé (« col_au_lever »…).");
                        else if (i > 0 && x.Postcards[i - 1] != null && string.CompareOrdinal(x.Postcards[i - 1], x.Postcards[i]) >= 0)
                            report.Add(p, ValidationCode.InvalidValue, "cartes postales en ordre ordinal, sans doublon.");
                    }
            }
            if (x.Done != null)
            {
                if (x.Done.Count > SavedExploration.MaxDone) report.Add(path + ".done", ValidationCode.LimitExceeded, $"{x.Done.Count} découvertes, au plus {SavedExploration.MaxDone}.");
                else
                    for (int i = 0; i < x.Done.Count; i++)
                    {
                        string p = $"{path}.done[{i}]";
                        if (!EdS.Data.Exploration.ExplorationValidator.IsKey(x.Done[i])) report.Add(p, ValidationCode.InvalidValue, "découverte mal formée (« stone.… », « treasure.… »…).");
                        // V3.24.1 (version 42) : une cloche sonnée, inconnue avant.
                        else if (version < BellsSince && x.Done[i]!.StartsWith("bell.", StringComparison.Ordinal))
                            report.Add(p, ValidationCode.InvalidValue, $"découverte « {x.Done[i]} » inconnue en version {version} (cloches : version {BellsSince}).");
                        // V3.24.8 (version 47) : un Écho-souvenir regardé, inconnu avant.
                        else if (version < EchoesSince && x.Done[i]!.StartsWith("echo.", StringComparison.Ordinal))
                            report.Add(p, ValidationCode.InvalidValue, $"découverte « {x.Done[i]} » inconnue en version {version} (Échos-souvenirs : version {EchoesSince}).");
                        else if (i > 0 && x.Done[i - 1] != null && string.CompareOrdinal(x.Done[i - 1], x.Done[i]) >= 0)
                            report.Add(p, ValidationCode.InvalidValue, "découvertes en ordre ordinal, sans doublon.");
                    }
            }
            if (x.Hunts is null) return;
            if (x.Hunts.Count > SavedExploration.MaxHunts) { report.Add(path + ".hunts", ValidationCode.LimitExceeded, $"{x.Hunts.Count} chasses, au plus {SavedExploration.MaxHunts}."); return; }
            for (int i = 0; i < x.Hunts.Count; i++)
            {
                string p = path + ".hunts." + x.Hunts[i].Key;
                if (!SavedRebuild.IsLocalId(x.Hunts[i].Key)) { report.Add(p, ValidationCode.InvalidValue, "chasse mal formée."); continue; }
                if (i > 0 && string.CompareOrdinal(x.Hunts[i - 1].Key, x.Hunts[i].Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "chasses en ordre ordinal, sans doublon.");
                if (x.Hunts[i].Value is null) report.Add(p, ValidationCode.MissingField, "champ obligatoire absent (étape de la chasse).");
                else if (x.Hunts[i].Value < 1 || x.Hunts[i].Value > SavedExploration.MaxStage) report.Add(p, ValidationCode.OutOfRange, $"étape hors de [1, {SavedExploration.MaxStage}].");
                if (x.Done?.Contains("hunt." + x.Hunts[i].Key) == true) report.Add(p, ValidationCode.InvalidValue, "chasse déjà finie (dans « done »).");
            }
        }

        /// <summary>
        /// V3.21 (version 37) : réveil renforcé : pas vide (absent quand il n'y a rien), au plus <see cref="SavedErance.MaxEntries"/> donjons bien
        /// nommés en ordre ordinal ; <c>wins</c> dans [0, <see cref="SavedEranceEntry.MaxWins"/>] (absent : 0), <c>day</c> (jour du dernier
        /// réveil vaincu, dans [0, <see cref="SavedEvent.MaxDay"/>]) présent si et seulement si <c>wins</c> est au moins 1, <c>active</c> (rang du
        /// réveil en cours) dans [1, <see cref="SavedEranceEntry.MaxRank"/>] ; une entrée a un réveil vaincu ou en cours.
        /// </summary>
        private static void CheckErance(List<KeyValuePair<string, SavedEranceData?>> x, string path, ValidationReport report)
        {
            if (x.Count == 0) { report.Add(path, ValidationCode.InvalidValue, "réveil renforcé vide : « erance » est absent quand il n'y a rien."); return; }
            if (x.Count > SavedErance.MaxEntries) { report.Add(path, ValidationCode.LimitExceeded, $"{x.Count} donjons, au plus {SavedErance.MaxEntries}."); return; }
            for (int i = 0; i < x.Count; i++)
            {
                string p = path + "." + x[i].Key;
                if (!SavedRebuild.IsLocalId(x[i].Key)) { report.Add(p, ValidationCode.InvalidValue, "donjon mal formé."); continue; }
                if (i > 0 && string.CompareOrdinal(x[i - 1].Key, x[i].Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "donjons en ordre ordinal, sans doublon.");
                if (!(x[i].Value is SavedEranceData e)) { report.Add(p, ValidationCode.MissingField, "champ obligatoire absent (réveil du donjon)."); continue; }
                int wins = e.Wins ?? 0;
                if (e.Wins is int w && (w < 1 || w > SavedEranceEntry.MaxWins)) report.Add(p + ".wins", ValidationCode.OutOfRange, $"réveils vaincus hors de [1, {SavedEranceEntry.MaxWins}] (absent : 0).");
                if (e.Day is long d && (d < 0 || d > SavedEvent.MaxDay)) report.Add(p + ".day", ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
                if ((wins > 0) != (e.Day != null)) report.Add(p + ".day", ValidationCode.InvalidValue, "jour du dernier réveil vaincu donné si et seulement si un réveil a été vaincu.");
                if (e.Active is int a && (a < 1 || a > SavedEranceEntry.MaxRank)) report.Add(p + ".active", ValidationCode.OutOfRange, $"rang hors de [1, {SavedEranceEntry.MaxRank}].");
                if (wins == 0 && e.Active is null) report.Add(p, ValidationCode.InvalidValue, "entrée vide : ni réveil vaincu, ni réveil en cours.");
            }
        }

        private static SavedRebuilds? Rebuilds(List<KeyValuePair<string, SavedRebuildData?>>? x) => x is null ? null
            : new SavedRebuilds(x.Select(e => new SavedRebuild(e.Key, e.Value!.Stage!.Value, e.Value.Given!.Select(g => new KeyValuePair<string, long>(g.Key, g.Value!.Value)), e.Value.Done == true,
                e.Value.Since)));

        /// <summary>
        /// Lieux reconstruits (version 28) : au moins un chantier, au plus <see cref="SavedRebuilds.MaxEntries"/>, lieux en ordre ordinal ;
        /// paliers finis dans [0, <see cref="SavedRebuild.MaxStages"/>] ; besoins bien formés, en ordre ordinal, au plus
        /// <see cref="SavedRebuild.MaxNeeds"/>, chacun dans [1, <see cref="SavedRebuild.MaxAmount"/>] ; un chantier sans palier fini a au moins un apport.
        /// </summary>
        private static void CheckRebuilds(List<KeyValuePair<string, SavedRebuildData?>> x, string path, ValidationReport report, int version)
        {
            if (x.Count == 0) { report.Add(path, ValidationCode.InvalidValue, "chantiers vides : « rebuilds » est absent quand il n'y a rien."); return; }
            if (x.Count > SavedRebuilds.MaxEntries) { report.Add(path, ValidationCode.LimitExceeded, $"{x.Count} chantiers, au plus {SavedRebuilds.MaxEntries}."); return; }
            for (int i = 0; i < x.Count; i++)
            {
                string p = path + "." + x[i].Key;
                if (!SavedRebuild.IsLocalId(x[i].Key)) { report.Add(p, ValidationCode.InvalidValue, "lieu mal formé."); continue; }
                if (i > 0 && string.CompareOrdinal(x[i - 1].Key, x[i].Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "lieux en ordre ordinal, sans doublon.");
                if (!(x[i].Value is SavedRebuildData r)) { report.Add(p, ValidationCode.MissingField, "champ obligatoire absent (chantier)."); continue; }
                if (r.Stage is null) report.Add(p + ".stage", ValidationCode.MissingField, "champ obligatoire absent (paliers finis).");
                else if (r.Stage < 0 || r.Stage > SavedRebuild.MaxStages) report.Add(p + ".stage", ValidationCode.OutOfRange, $"paliers finis hors de [0, {SavedRebuild.MaxStages}].");
                if (r.Given is null) { report.Add(p + ".given", ValidationCode.MissingField, "champ obligatoire absent (apports du palier en cours)."); continue; }
                if (r.Given.Count > SavedRebuild.MaxNeeds) { report.Add(p + ".given", ValidationCode.LimitExceeded, $"au plus {SavedRebuild.MaxNeeds} besoins."); continue; }
                for (int k = 0; k < r.Given.Count; k++)
                {
                    string gp = p + ".given." + r.Given[k].Key;
                    if (!SavedRebuild.IsLocalId(r.Given[k].Key)) report.Add(gp, ValidationCode.InvalidValue, "besoin mal formé.");
                    else if (k > 0 && string.CompareOrdinal(r.Given[k - 1].Key, r.Given[k].Key) >= 0) report.Add(gp, ValidationCode.InvalidValue, "besoins en ordre ordinal, sans doublon.");
                    if (r.Given[k].Value is null) report.Add(gp, ValidationCode.MissingField, "champ obligatoire absent (quantité).");
                    else if (r.Given[k].Value < 1 || r.Given[k].Value > SavedRebuild.MaxAmount)
                        report.Add(gp, ValidationCode.OutOfRange, $"quantité hors de [1, {SavedRebuild.MaxAmount}] (un besoin sans apport est absent).");
                }
                if (r.Done == false) report.Add(p + ".done", ValidationCode.InvalidValue, "« done » s'écrit seulement quand il vaut true.");
                if (r.Done == true && r.Given.Count > 0) report.Add(p + ".given", ValidationCode.InvalidValue, "lieu reconstruit : aucun apport en cours.");
                // V3.24.2 (version 43) : jour d'où compte le palier en cours d'un chantier qui avance seul ; un tel chantier peut être vide.
                if (r.Since is long since)
                {
                    if (version < ChronicleSince) report.Add(p + ".since", ValidationCode.UnknownField, $"champ inconnu en version {version} (chantier qui avance seul : version {ChronicleSince}).");
                    else if (since < 0 || since > SavedEvent.MaxDay) report.Add(p + ".since", ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
                    else if (r.Done == true) report.Add(p + ".since", ValidationCode.InvalidValue, "lieu reconstruit : plus de jour de palier en cours.");
                }
                if (r.Stage == 0 && r.Given.Count == 0 && r.Done != true && r.Since is null) report.Add(p, ValidationCode.InvalidValue, "chantier vide : un lieu en ruine est absent.");
            }
        }

        private static SavedFeasts? Feasts(SavedFeastsData? x) => x is null ? null : new SavedFeasts(x.Wallets!.Select(w => new SavedFeast(w.Key, w.Value!.Coins!.Value,
            w.Value.Edition, w.Value.Done?.ToDictionary(e => e.Key, e => e.Value!.Value, StringComparer.Ordinal), w.Value.Wins!.Value, w.Value.Bought!.Value,
            w.Value.Editions!.Select(e => e!.Value), w.Value.Owned!.Select(o => o!), w.Value.Dishes!.Value)), x.Shown);

        /// <summary>
        /// Les 12 fêtes d'Orsédia (version 27) : au moins une fête ou un titre affiché ; fêtes « festival.… » en ordre ordinal, au plus
        /// <see cref="SavedFeasts.MaxEntries"/>, jamais vides ; monnaie, compteurs, édition et jours dans leurs bornes ; <c>edition</c> et
        /// <c>done</c> ensemble ; éditions gardées croissantes, au plus deux et pas plus que de récompenses ; décorations et costume d'une même
        /// fête, en ordre ; titre affiché d'une fête gagnée.
        /// </summary>
        private static void CheckFeasts(SavedFeastsData x, string path, ValidationReport report)
        {
            int errors = report.Errors.Count;
            if (x.Wallets is null) { Missing(report, path + ".wallets", "portefeuilles des fêtes"); return; }
            if (x.Wallets.Count == 0 && x.Shown is null) report.Add(path, ValidationCode.InvalidValue, "fêtes vides : « feasts » est absent quand il n'y a rien.");
            if (x.Wallets.Count > SavedFeasts.MaxEntries) { report.Add(path + ".wallets", ValidationCode.LimitExceeded, $"{x.Wallets.Count} fêtes, au plus {SavedFeasts.MaxEntries}."); return; }
            for (int i = 0; i < x.Wallets.Count; i++)
            {
                var (key, w) = (x.Wallets[i].Key, x.Wallets[i].Value);
                string p = $"{path}.wallets.{key}";
                if (!SavedFeast.IsFestival(key)) { report.Add(p, ValidationCode.InvalidValue, "fête mal formée : « festival.… »."); continue; }
                if (i > 0 && string.CompareOrdinal(x.Wallets[i - 1].Key, key) >= 0) report.Add(p, ValidationCode.InvalidValue, "fêtes hors de l'ordre ordinal ou en double (forme canonique).");
                if (w is null) { Missing(report, p, "portefeuille"); continue; }
                void Count(long? v, string field, long max, string what)
                {
                    if (v is null) Missing(report, $"{p}.{field}", what);
                    else if (v < 0 || v > max) report.Add($"{p}.{field}", ValidationCode.OutOfRange, $"{what} hors de [0, {max}].");
                }
                Count(w.Coins, "coins", SavedFeast.MaxCoins, "monnaie de la fête");
                Count(w.Wins, "wins", SavedFeast.MaxCount, "éditions gagnées");
                Count(w.Bought, "bought", SavedFeast.MaxCount, "récompenses rattrapées");
                Count(w.Dishes, "dishes", SavedFeast.MaxDishes, "plats");
                if ((w.Edition is null) != (w.Done is null)) report.Add(p + (w.Edition is null ? ".edition" : ".done"), ValidationCode.InvalidValue, "« edition » et « done » vont ensemble.");
                else if (w.Edition != null)
                {
                    Count(w.Edition, "edition", SavedFeast.MaxEdition, "édition");
                    if (w.Done!.Count < 1 || w.Done.Count > SavedFeast.MaxDone)
                        report.Add(p + ".done", ValidationCode.OutOfRange, $"de 1 à {SavedFeast.MaxDone} activités (absent quand il n'y en a aucune).");
                    for (int k = 0; k < w.Done.Count; k++)
                    {
                        string dp = $"{p}.done.{w.Done[k].Key}";
                        if (!EdS.Data.Feasts.FeastValidator.IsActivityId(w.Done[k].Key)) report.Add(dp, ValidationCode.InvalidValue, "activité mal formée.");
                        else if (k > 0 && string.CompareOrdinal(w.Done[k - 1].Key, w.Done[k].Key) >= 0) report.Add(dp, ValidationCode.InvalidValue, "activités hors de l'ordre ordinal (forme canonique).");
                        if (w.Done[k].Value is null) Missing(report, dp, "jour");
                        else if (w.Done[k].Value < 0 || w.Done[k].Value > SavedFeast.MaxDayKey) report.Add(dp, ValidationCode.OutOfRange, $"jour hors de [0, {SavedFeast.MaxDayKey}].");
                    }
                }
                if (w.Editions is null) Missing(report, p + ".editions", "éditions gardées, éventuellement aucune");
                else if (w.Editions.Any(e => e is null)) report.Add(p + ".editions", ValidationCode.InvalidValue, "éditions : des nombres.");
                else if (w.Wins is long wn && w.Bought is long bt && wn >= 0 && bt >= 0 && wn <= SavedFeast.MaxCount && bt <= SavedFeast.MaxCount
                    && !SavedFeast.AreEditions(w.Editions.Select(e => e!.Value).ToList(), wn + bt))
                    report.Add(p + ".editions", ValidationCode.InvalidValue, "éditions gardées : au plus 2, croissantes, sans doublon, pas plus que de récompenses.");
                if (w.Owned is null) Missing(report, p + ".owned", "décorations et costume achetés, éventuellement aucun");
                else if (w.Owned.Count > SavedFeast.MaxOwned) report.Add(p + ".owned", ValidationCode.LimitExceeded, $"{w.Owned.Count} achats, au plus {SavedFeast.MaxOwned}.");
                else
                    for (int k = 0; k < w.Owned.Count; k++)
                    {
                        string op = $"{p}.owned[{k}]";
                        if (!SavedFeast.IsOwnedCode(w.Owned[k])) report.Add(op, ValidationCode.InvalidValue, "décoration ou costume mal formé : « F04_D01 », « F04_C01 ».");
                        // Revue Codex de la PR #215 : le code précédent n'est comparé que s'il est lui-même bien formé (pas de préfixe tiré d'un « F »).
                        else if (k > 0 && SavedFeast.IsOwnedCode(w.Owned[k - 1])
                            && (string.CompareOrdinal(w.Owned[k - 1], w.Owned[k]) >= 0 || !string.Equals(w.Owned[k - 1]!.Substring(0, 3), w.Owned[k]!.Substring(0, 3), StringComparison.Ordinal)))
                            report.Add(op, ValidationCode.InvalidValue, "achats d'une même fête, en ordre ordinal, sans doublon.");
                    }
                if (report.Errors.Count == errors && w.Coins == 0 && w.Edition is null && w.Wins == 0 && w.Bought == 0 && w.Owned!.Count == 0 && w.Dishes == 0)
                    report.Add(p, ValidationCode.InvalidValue, "portefeuille vide : absent (forme canonique).");
            }
            if (x.Shown != null && report.Errors.Count == errors)
            {
                SavedFeastData? s = x.Wallets.FirstOrDefault(w => w.Key == x.Shown).Value;
                if (s is null || !(s.Wins > 0)) report.Add(path + ".shown", ValidationCode.InvalidValue, $"titre de « {x.Shown} » affiché sans être gagné.");
            }
            else if (x.Present.Contains("shown") && x.Shown is null) report.Add(path + ".shown", ValidationCode.InvalidValue, "titre de fête : absent quand aucun n'est affiché.");
        }

        private static SavedCards? Cards(SavedCardsData? x) => x is null ? null : new SavedCards(SavedCards.ParseSecret(x.Secret!), x.Seats!.Value, x.Wins!.Value, x.Deck!.Value,
            x.Day!.Value, x.Played!.ToDictionary(e => e.Key, e => e.Value!.Value, StringComparer.Ordinal), x.Gained!.Value,
            x.Game is null ? null : new SavedCardGame(x.Game.Npc!, x.Game.Style!.Value, x.Game.Day!.Value, x.Game.Game!.Value, x.Game.Stake!.Value,
                x.Game.Moves!.Select(m => m!.Value)), x.Shown ?? false);

        /// <summary>
        /// Cartes à la taverne (version 25) : graine au format, victoires, jeu rare remis seulement après dix victoires, jour, parties du jour
        /// par PNJ, gains du jour sous le plafond, partie en cours bien formée et comptée parmi les parties de son jour.
        /// </summary>
        private static void CheckCards(SavedCardsData x, string path, ValidationReport report)
        {
            if (!SavedCards.IsSecret(x.Secret)) report.Add(path + ".secret", x.Secret is null ? ValidationCode.MissingField : ValidationCode.InvalidValue,
                "graine : 16 chiffres hexadécimaux en minuscules.");
            if (x.Seats is null) report.Add(path + ".seats", ValidationCode.MissingField, "assises manquantes.");
            else if (x.Seats < 0 || x.Seats > SavedCards.MaxSeats) report.Add(path + ".seats", ValidationCode.OutOfRange, $"hors de [0, {SavedCards.MaxSeats}].");
            else if (x.Seats == 0 && x.Game != null) report.Add(path + ".seats", ValidationCode.InvalidValue, "partie en cours sans assise comptée.");
            if (x.Wins is null) report.Add(path + ".wins", ValidationCode.MissingField, "victoires manquantes.");
            else if (x.Wins < 0 || x.Wins > SavedCards.MaxWins) report.Add(path + ".wins", ValidationCode.OutOfRange, $"hors de [0, {SavedCards.MaxWins}].");
            if (x.Deck is null) report.Add(path + ".deck", ValidationCode.MissingField, "jeu rare remis (vrai ou faux) manquant.");
            else if (x.Deck == true && x.Wins is long w && w < SavedCards.VictoriesForReward)
                report.Add(path + ".deck", ValidationCode.InvalidValue, $"jeu rare remis avant {SavedCards.VictoriesForReward} victoires.");
            if (x.Day is null) report.Add(path + ".day", ValidationCode.MissingField, "jour manquant.");
            else if (x.Day < 0 || x.Day > SavedEvent.MaxDay) report.Add(path + ".day", ValidationCode.OutOfRange, $"hors de [0, {SavedEvent.MaxDay}].");
            if (x.Played is null) report.Add(path + ".played", ValidationCode.MissingField, "parties du jour manquantes.");
            else
                foreach (KeyValuePair<string, int?> e in x.Played)
                {
                    if (!SavedCards.IsNpc(e.Key)) report.Add(path + ".played." + e.Key, ValidationCode.InvalidValue, "PNJ mal formé (« npc.<nom> », 64 caractères au plus).");
                    else if (e.Value is null || e.Value < 1 || e.Value > SavedCards.MaxGamesPerDay)
                        report.Add(path + ".played." + e.Key, ValidationCode.OutOfRange, $"parties hors de [1, {SavedCards.MaxGamesPerDay}].");
                }
            if (x.Gained is null) report.Add(path + ".gained", ValidationCode.MissingField, "gains du jour manquants.");
            else if (x.Gained < 0 || x.Gained > SavedCards.DailyCap) report.Add(path + ".gained", ValidationCode.OutOfRange, $"hors de [0, {SavedCards.DailyCap}] cuivre.");
            if (x.Game is null)
            {
                if (x.Present.Contains("game") && !report.Errors.Any(e => e.Path.StartsWith(path + ".game", StringComparison.Ordinal)))
                    report.Add(path + ".game", ValidationCode.WrongType, "partie en cours : un objet attendu (absente sans partie).");
                return;
            }
            string g = path + ".game";
            SavedCardGameData m = x.Game;
            if (!SavedCards.IsNpc(m.Npc)) report.Add(g + ".npc", m.Npc is null ? ValidationCode.MissingField : ValidationCode.InvalidValue, "PNJ mal formé (« npc.<nom> »).");
            if (m.Style is null) report.Add(g + ".style", ValidationCode.MissingField, "manière manquante.");
            else if (m.Style < 0 || m.Style > SavedCards.MaxStyle) report.Add(g + ".style", ValidationCode.OutOfRange, $"hors de [0, {SavedCards.MaxStyle}].");
            else if (SavedCards.IsNpc(m.Npc) && m.Style != SavedCards.StyleOf(m.Npc!))   // relecture indépendante de la PR #189
                report.Add(g + ".style", ValidationCode.InvalidValue, $"manière {m.Style} : « {m.Npc} » joue toujours en {SavedCards.StyleOf(m.Npc!)}.");
            if (m.Day is null) report.Add(g + ".day", ValidationCode.MissingField, "jour manquant.");
            else if (m.Day < 0 || m.Day > SavedEvent.MaxDay) report.Add(g + ".day", ValidationCode.OutOfRange, $"hors de [0, {SavedEvent.MaxDay}].");
            if (m.Game is null) report.Add(g + ".game", ValidationCode.MissingField, "numéro de partie manquant.");
            else if (m.Game < 0 || m.Game >= SavedCards.MaxGamesPerDay) report.Add(g + ".game", ValidationCode.OutOfRange, $"hors de [0, {SavedCards.MaxGamesPerDay - 1}].");
            if (m.Stake is null) report.Add(g + ".stake", ValidationCode.MissingField, "mise manquante.");
            else if (!SavedCards.Stakes.Contains(m.Stake.Value)) report.Add(g + ".stake", ValidationCode.InvalidValue, $"mise : {string.Join(", ", SavedCards.Stakes)} cuivre.");
            if (m.Moves is null) report.Add(g + ".moves", ValidationCode.MissingField, "places jouées manquantes.");
            else if (m.Moves.Any(v => v is null) || !SavedCards.AreMoves(m.Moves.Select(v => v ?? -1).ToList()))
                report.Add(g + ".moves", ValidationCode.OutOfRange, $"places jouées : au plus {SavedCards.HandSize - 1}, la i-ème de 0 à {SavedCards.HandSize - 1} − i.");
            if (report.IsValid && checked(x.Gained!.Value + m.Stake!.Value) > SavedCards.DailyCap)   // revue Codex de la PR #189 : marge réservée
                report.Add(g + ".stake", ValidationCode.OutOfRange, $"gains du jour et mise en cours au-delà de {SavedCards.DailyCap} cuivre (la mise est réservée sous le plafond).");
            if (report.IsValid && (m.Day != x.Day || !x.Played!.TryGetValue(m.Npc!, out int? n) || n <= m.Game))
                report.Add(g, ValidationCode.InvalidValue, "partie en cours hors des parties de son jour (même « day », comptée dans « played »).");
        }

        private static readonly Regex ExploredHex = new Regex(@"^[0-9a-f]+\z", RegexOptions.CultureInvariant);

        /// <summary>Sous-lot V2.29 (2) : une entrée de <c>explored</c> au format (zone, chaîne hexadécimale minuscule paire de 2 à <see cref="MaxExploredHex"/>).</summary>
        public static bool IsExploredEntry(string? zone, string? hex) => IsZoneId(zone) && hex != null && hex.Length >= 2 && hex.Length <= MaxExploredHex
            && hex.Length % 2 == 0 && ExploredHex.IsMatch(hex);


        /// <summary>
        /// Pêche et carnet (version 21) : lancers de 0 à <see cref="SavedFishing.MaxCasts"/> ; carnet d'au plus <see cref="SavedFishing.MaxLog"/>
        /// espèces distinctes, chacune un objet (« item.… »), de 1 à <see cref="SavedFishing.MaxCount"/> prises, plus grande de 1 à
        /// <see cref="SavedFishing.MaxCm"/> cm. Relecture indépendante de la PR #181 : l'accord des espèces avec le catalogue n'est pas exigé
        /// (une espèce retirée des données reste au carnet, affichée par son identifiant ; elle ne se pêche plus).
        /// </summary>
        private static void CheckFishing(SavedFishingData x, string path, ValidationReport report)
        {
            if (x.Casts is null) Missing(report, path + ".casts", "lancers faits");
            else if (x.Casts < 0 || x.Casts > SavedFishing.MaxCasts) report.Add(path + ".casts", ValidationCode.OutOfRange, $"hors de [0, {SavedFishing.MaxCasts}].");
            if (x.Log is null) { Missing(report, path + ".log", "carnet des prises"); return; }
            if (x.Log.Count > SavedFishing.MaxLog) { report.Add(path + ".log", ValidationCode.LimitExceeded, $"au plus {SavedFishing.MaxLog} espèces."); return; }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < x.Log.Count; i++)
            {
                string p = $"{path}.log[{i}]";
                if (x.Log[i] is not SavedCatchData c) { Missing(report, p, "ligne du carnet"); continue; }
                if (!SavedFishing.IsFish(c.Fish)) report.Add(p + ".fish", ValidationCode.InvalidValue, $"poisson « {c.Fish} » mal formé : « item.… ».");
                else if (!seen.Add(c.Fish!)) report.Add(p + ".fish", ValidationCode.DuplicateId, $"« {c.Fish} » déjà au carnet.");
                if (c.Count is null) Missing(report, p + ".count", "nombre de prises");
                else if (c.Count < 1 || c.Count > SavedFishing.MaxCount) report.Add(p + ".count", ValidationCode.OutOfRange, $"hors de [1, {SavedFishing.MaxCount}].");
                if (c.Best is null) Missing(report, p + ".best", "plus grande prise (cm)");
                else if (c.Best < 1 || c.Best > SavedFishing.MaxCm) report.Add(p + ".best", ValidationCode.OutOfRange, $"hors de [1, {SavedFishing.MaxCm}] cm.");
            }
        }

        /// <summary>
        /// Compagnons (version 20) : forme de la troupe : places 1 ou 2 ; recrutés uniques, rangés par identifiant, identifiant « companion.… »,
        /// jauge de 0 à 100, estime de −100 à 100, trait facultatif bien nommé, hors combat vrai ou faux ; actifs au plus les places, distincts,
        /// recrutés. L'accord avec le catalogue et la partie (compagnons et traits connus, trait seulement chez un mercenaire, deuxième place
        /// seulement avec la quête de lien finie et le niveau minimum doux) est vu au chargement de la partie (CompanionRules.Check), qui connaît
        /// le catalogue et la progression.
        /// </summary>
        private static void CheckCompanions(SavedCompanionsData x, string path, ValidationReport report)
        {
            if (x.Slots is null) Missing(report, path + ".slots", "places ouvertes, 1 ou 2");
            else if (x.Slots < 1 || x.Slots > SavedCompanions.MaxSlots) report.Add(path + ".slots", ValidationCode.OutOfRange, $"hors de [1, {SavedCompanions.MaxSlots}].");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (x.Recruited is null) Missing(report, path + ".recruited", "compagnons recrutés, éventuellement aucun");
            else
            {
                if (x.Recruited.Count > SavedCompanions.MaxRecruited)
                    report.Add(path + ".recruited", ValidationCode.LimitExceeded, $"{x.Recruited.Count} compagnons, au plus {SavedCompanions.MaxRecruited}.");
                string? previous = null;
                for (int i = 0; i < x.Recruited.Count; i++)
                {
                    string p = $"{path}.recruited[{i}]";
                    if (x.Recruited[i] is not { } r) { Missing(report, p, "compagnon recruté"); continue; }
                    if (r.Id is null) Missing(report, p + ".id", "identifiant « companion.… »");
                    else if (!SavedCompanion.IsId(r.Id)) report.Add(p + ".id", ValidationCode.InvalidValue, $"compagnon « {r.Id} » hors du format « companion.… ».");
                    else if (!ids.Add(r.Id)) report.Add(p + ".id", ValidationCode.DuplicateId, $"compagnon « {r.Id} » recruté deux fois.");
                    else if (previous != null && string.CompareOrdinal(previous, r.Id) > 0) report.Add(p + ".id", ValidationCode.InvalidValue, "compagnons rangés par identifiant.");
                    if (r.Id != null) previous = r.Id;
                    if (r.Bond is null) Missing(report, p + ".bond", "jauge de lien, de 0 à 100");
                    else if (r.Bond < 0 || r.Bond > SavedCompanion.MaxBond) report.Add(p + ".bond", ValidationCode.OutOfRange, $"hors de [0, {SavedCompanion.MaxBond}].");
                    if (r.Approval is null) Missing(report, p + ".approval", "estime, de −100 à 100");
                    else if (r.Approval < -SavedCompanion.MaxApproval || r.Approval > SavedCompanion.MaxApproval)
                        report.Add(p + ".approval", ValidationCode.OutOfRange, $"hors de [−{SavedCompanion.MaxApproval}, {SavedCompanion.MaxApproval}].");
                    if (r.Trait != null && !SavedCompanion.IsTrait(r.Trait)) report.Add(p + ".trait", ValidationCode.InvalidValue, $"trait « {r.Trait} » mal nommé.");
                    if (r.Down is null) Missing(report, p + ".down", "hors combat : vrai ou faux");
                }
            }
            if (x.Active is null) Missing(report, path + ".active", "compagnons actifs, dans l'ordre des places, éventuellement aucun");
            else
            {
                if (x.Slots is int slots && x.Active.Count > slots)
                    report.Add(path + ".active", ValidationCode.LimitExceeded, $"{x.Active.Count} compagnons actifs pour {slots} place(s).");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < x.Active.Count; i++)
                {
                    string p = $"{path}.active[{i}]";
                    if (x.Active[i] is not { } id) Missing(report, p, "identifiant d'un compagnon recruté");
                    else if (!seen.Add(id)) report.Add(p, ValidationCode.DuplicateId, $"compagnon « {id} » actif deux fois.");
                    else if (x.Recruited != null && !ids.Contains(id)) report.Add(p, ValidationCode.UnknownReference, $"compagnon actif « {id} » qui n'est pas recruté.");
                }
            }
            // Anciens mercenaires (décision de Damien du 15 novembre 2026, facultatif) : estime et trait gardés, rangés par identifiant,
            // uniques, jamais recrutés en même temps.
            if (x.Former != null)
            {
                if (x.Former.Count > SavedCompanions.MaxRecruited)
                    report.Add(path + ".former", ValidationCode.LimitExceeded, $"{x.Former.Count} anciens mercenaires, au plus {SavedCompanions.MaxRecruited}.");
                var formers = new HashSet<string>(StringComparer.Ordinal);
                string? previous = null;
                for (int i = 0; i < x.Former.Count; i++)
                {
                    string p = $"{path}.former[{i}]";
                    if (x.Former[i] is not { } f) { Missing(report, p, "ancien mercenaire"); continue; }
                    if (f.Id is null) Missing(report, p + ".id", "identifiant « companion.… »");
                    else if (!SavedCompanion.IsId(f.Id)) report.Add(p + ".id", ValidationCode.InvalidValue, $"compagnon « {f.Id} » hors du format « companion.… ».");
                    else if (!formers.Add(f.Id)) report.Add(p + ".id", ValidationCode.DuplicateId, $"ancien mercenaire « {f.Id} » deux fois.");
                    else if (ids.Contains(f.Id)) report.Add(p + ".id", ValidationCode.InvalidValue, $"compagnon « {f.Id} » à la fois recruté et renvoyé.");
                    else if (previous != null && string.CompareOrdinal(previous, f.Id) > 0) report.Add(p + ".id", ValidationCode.InvalidValue, "anciens mercenaires rangés par identifiant.");
                    if (f.Id != null) previous = f.Id;
                    if (f.Approval is null) Missing(report, p + ".approval", "estime, de −100 à 100");
                    else if (f.Approval < -SavedCompanion.MaxApproval || f.Approval > SavedCompanion.MaxApproval)
                        report.Add(p + ".approval", ValidationCode.OutOfRange, $"hors de [−{SavedCompanion.MaxApproval}, {SavedCompanion.MaxApproval}].");
                    if (f.Trait != null && !SavedCompanion.IsTrait(f.Trait)) report.Add(p + ".trait", ValidationCode.InvalidValue, $"trait « {f.Trait} » mal nommé.");
                }
            }
        }

        /// <summary>
        /// Sous-lot V2.16 (version 17) : forme de l'aspect du héros : corps « male », « female » ou « made.&lt;nom&gt; » (personnage de MakeHuman : nom
        /// réduit, lettres minuscules et chiffres) ; coiffure de 0 à <see cref="SavedLook.MaxHair"/>, couleur de cheveux de 0 à
        /// <see cref="SavedLook.MaxHairTone"/>, tenue de 0 à <see cref="SavedLook.MaxPalette"/>. L'accord avec les corps réellement présents est vu à
        /// l'affichage : un corps absent donne le corps par défaut, la sauvegarde reste valable.
        /// </summary>
        private static void CheckLook(SavedLookData x, string path, ValidationReport report)
        {
            if (x.Body is null) Missing(report, path + ".body", "« male », « female » ou « made.<nom> »");
            else if (!SavedLook.IsBody(x.Body)) report.Add(path + ".body", ValidationCode.InvalidValue, $"corps « {x.Body} » mal formé : « male », « female » ou « made.<nom> » attendu.");
            if (x.Hair is null) Missing(report, path + ".hair", "coiffure, 0 pour aucune");
            else if (x.Hair < 0 || x.Hair > SavedLook.MaxHair) report.Add(path + ".hair", ValidationCode.OutOfRange, $"hors de [0, {SavedLook.MaxHair}].");
            if (x.Beard is null) Missing(report, path + ".beard", "barbe : vrai ou faux");
            if (x.Dark is null) Missing(report, path + ".dark", "peau sombre : vrai ou faux");
            if (x.HairTone is null) Missing(report, path + ".hairTone", "couleur des cheveux");
            else if (x.HairTone < 0 || x.HairTone > SavedLook.MaxHairTone) report.Add(path + ".hairTone", ValidationCode.OutOfRange, $"hors de [0, {SavedLook.MaxHairTone}].");
            if (x.Palette is null) Missing(report, path + ".palette", "tenue");
            else if (x.Palette < 0 || x.Palette > SavedLook.MaxPalette) report.Add(path + ".palette", ValidationCode.OutOfRange, $"hors de [0, {SavedLook.MaxPalette}].");
        }

        /// <summary>
        /// Sous-lot V2.10 (version 16) : forme du stock des marchands : de 1 à <see cref="SavedStock.MaxEntries"/> lignes (absent quand il n'y
        /// en a aucune) rangées par identifiant « merchant.…/item.… », sans doublon ; unités achetées et revendues de 0 à
        /// <see cref="SavedStock.MaxUnits"/>, pas toutes deux nulles ; jour de 0 à <see cref="SavedEvent.MaxDay"/>. L'accord avec les marchands
        /// (marchand et objet connus) est vu quand la partie reprend : une ligne d'un marchand ou d'un objet disparu est oubliée.
        /// </summary>
        private static void CheckStock(List<SavedStockData?> lines, string path, ValidationReport report)
        {
            if (lines.Count < 1 || lines.Count > SavedStock.MaxEntries)
            {
                report.Add(path, lines.Count < 1 ? ValidationCode.OutOfRange : ValidationCode.LimitExceeded,
                    $"de 1 à {SavedStock.MaxEntries} lignes (absent quand tous les marchands sont pleins).");
                return;
            }
            string? previous = null;
            for (int i = 0; i < lines.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (lines[i] is not SavedStockData x) { Missing(report, p, "ligne de stock"); continue; }
                if (x.Id is null) Missing(report, p + ".id", "« merchant.…/item.… »");
                else if (!SavedStock.IsKey(x.Id)) report.Add(p + ".id", ValidationCode.InvalidValue, $"ligne « {x.Id} » mal formée : « merchant.<nom>/item.<nom> » attendu.");
                else if (previous != null && string.CompareOrdinal(previous, x.Id) >= 0)
                    report.Add(p + ".id", ValidationCode.InvalidValue, "lignes rangées par identifiant, une seule par objet d'un marchand (forme canonique).");
                else previous = x.Id;
                if (x.Bought is null) Missing(report, p + ".bought", "unités manquantes au stock plein");
                else if (x.Bought < 0 || x.Bought > SavedStock.MaxUnits) report.Add(p + ".bought", ValidationCode.OutOfRange, $"hors de [0, {SavedStock.MaxUnits}].");
                if (x.Resold is null) Missing(report, p + ".resold", "unités revendues gardées par le marchand");
                else if (x.Resold < 0 || x.Resold > SavedStock.MaxUnits) report.Add(p + ".resold", ValidationCode.OutOfRange, $"hors de [0, {SavedStock.MaxUnits}].");
                else if (x.Bought == 0 && x.Resold == 0) report.Add(p, ValidationCode.InvalidValue, "ligne vide : elle n'est pas écrite (forme canonique).");
                if (x.Day is null) Missing(report, p + ".day", "jour du monde de l'état");
                else if (x.Day < 0 || x.Day > SavedEvent.MaxDay) report.Add(p + ".day", ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
            }
        }

        /// <summary>
        /// Sous-lot V2.6 (version 14) : forme des cicatrices : au plus <see cref="SavedScar.MaxEntries"/> lignes rangées par identifiant (clé
        /// « zone.…/faille/variante »), sans doublon ; palier de 1 à <see cref="SavedScar.MaxStage"/> ; jour de référence <c>since</c> de 0 à
        /// <see cref="SavedEvent.MaxDay"/> ; jour de naissance <c>born</c> de 0 à <c>since</c>. L'accord avec les failles de la zone (variante
        /// connue, palier sous le maximum de la zone) est vérifié quand la partie reprend.
        /// </summary>
        private static void CheckScars(List<SavedScarData?> scars, string path, ValidationReport report)
        {
            if (scars.Count > SavedScar.MaxEntries)
            {
                report.Add(path, ValidationCode.LimitExceeded, $"{scars.Count} cicatrices, au plus {SavedScar.MaxEntries}.");
                return;
            }
            string? previous = null;
            for (int i = 0; i < scars.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (scars[i] is not SavedScarData x) { Missing(report, p, "cicatrice"); continue; }
                if (x.Id is null) Missing(report, p + ".id", "cicatrice « zone.…/<faille>/<variante> »");
                else if (!IsEventKey(x.Id) || x.Id.Length > SavedEvent.MaxKeyLength || x.Id.Count(ch => ch == '/') != 2)
                    report.Add(p + ".id", ValidationCode.InvalidValue, $"cicatrice « {x.Id} » mal formée : « zone.<nom>/<faille>/<variante> » attendu.");
                else if (previous != null && string.CompareOrdinal(previous, x.Id) >= 0)
                    report.Add(p + ".id", ValidationCode.InvalidValue, "lignes rangées par identifiant, une seule par cicatrice (forme canonique).");
                else previous = x.Id;
                if (x.Stage is null) Missing(report, p + ".stage", "palier au jour « since »");
                else if (x.Stage < 1 || x.Stage > SavedScar.MaxStage) report.Add(p + ".stage", ValidationCode.OutOfRange, $"palier hors de [1, {SavedScar.MaxStage}].");
                if (x.Since is null) Missing(report, p + ".since", "jour du monde de référence du palier");
                else if (x.Since < 0 || x.Since > SavedEvent.MaxDay) report.Add(p + ".since", ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
                if (x.Born is null) Missing(report, p + ".born", "jour du monde de sa naissance");
                else if (x.Born < 0 || (x.Since is long since && since >= 0 && since <= SavedEvent.MaxDay ? x.Born > since : x.Born > SavedEvent.MaxDay))
                    report.Add(p + ".born", ValidationCode.OutOfRange, "jour de naissance hors de [0, since].");
            }
        }

        /// <summary>
        /// Sous-lot V2.5 (version 13) : forme du registre des événements : au plus <see cref="SavedEvent.MaxEntries"/> lignes rangées par
        /// identifiant (clé « zone.…/événement »), sans doublon ; compteurs de 0 à <see cref="SavedEvent.MaxCount"/> ; dernier jour réglé de
        /// -1 (aucun) à <see cref="SavedEvent.MaxDay"/> ; issue « none », « won » ou « lost » (« none » seule possible sans jour) ; <c>owed</c>
        /// facultatif, écrit seulement vrai, et seulement après une réussite.
        /// </summary>
        private static void CheckEvents(List<SavedEventData?> events, string path, ValidationReport report, int version)
        {
            if (events.Count > SavedEvent.MaxEntries)
            {
                report.Add(path, ValidationCode.LimitExceeded, $"{events.Count} lignes, au plus {SavedEvent.MaxEntries}.");
                return;
            }
            string? previous = null;
            for (int i = 0; i < events.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (events[i] is not SavedEventData e) { Missing(report, p, "ligne du registre des événements"); continue; }
                if (e.Id is null) Missing(report, p + ".id", "événement « zone.…/<événement> »");
                else if (!IsEventKey(e.Id) || e.Id.Length > SavedEvent.MaxKeyLength) report.Add(p + ".id", ValidationCode.InvalidValue, $"événement « {e.Id} » mal formé : « zone.<nom>/<événement> » attendu.");
                else if (previous != null && string.CompareOrdinal(previous, e.Id) >= 0)
                    report.Add(p + ".id", ValidationCode.InvalidValue, "lignes rangées par identifiant, une seule par événement (forme canonique).");
                else previous = e.Id;
                if (e.Won is null) Missing(report, p + ".won", "occurrences réussies");
                else if (e.Won < 0 || e.Won > SavedEvent.MaxCount) report.Add(p + ".won", ValidationCode.OutOfRange, $"hors de [0, {SavedEvent.MaxCount}].");
                if (e.Lost is null) Missing(report, p + ".lost", "occurrences manquées");
                else if (e.Lost < 0 || e.Lost > SavedEvent.MaxCount) report.Add(p + ".lost", ValidationCode.OutOfRange, $"hors de [0, {SavedEvent.MaxCount}].");
                if (e.Last is null) Missing(report, p + ".last", "jour du monde de la dernière occurrence réglée, -1 si aucune");
                else if (e.Last < -1 || e.Last > SavedEvent.MaxDay) report.Add(p + ".last", ValidationCode.OutOfRange, $"jour hors de [-1, {SavedEvent.MaxDay}].");
                if (e.Outcome is null) Missing(report, p + ".outcome", "« none », « won » ou « lost »");
                else if (!SavedEvent.OutcomeNames.Contains(e.Outcome)) report.Add(p + ".outcome", ValidationCode.InvalidValue, $"issue « {e.Outcome} » inconnue : « none », « won » ou « lost ».");
                else if (e.Outcome != "none" && e.Last < 0) report.Add(p + ".outcome", ValidationCode.InvalidValue, "une issue demande le jour de son occurrence (last).");
                if (e.Owed == false) report.Add(p + ".owed", ValidationCode.InvalidValue, "écrit seulement vrai (absent : rien n'est dû).");
                else if (e.Owed == true && e.Won is long won && won < 1) report.Add(p + ".owed", ValidationCode.InvalidValue, "une récompense due demande une réussite.");
                // Version 30 (revue Codex de la PR #240) : jour de la dernière occurrence manquée, facultatif.
                if (e.LostDay is long lostDay)
                {
                    if (version < EventLostDaySince)
                        report.Add(p + ".lostDay", ValidationCode.UnknownField, $"champ inconnu en version {version} (jour du dernier échec : version {EventLostDaySince}).");
                    else if (lostDay < 0 || lostDay > SavedEvent.MaxDay || (e.Last is long l && lostDay > l))
                        report.Add(p + ".lostDay", ValidationCode.OutOfRange, "jour hors de [0, last] (écrit seulement s'il est connu).");
                    else if (e.Lost is long lost && lost < 1) report.Add(p + ".lostDay", ValidationCode.InvalidValue, "un jour d'échec demande un échec.");
                }
                // Version 31 (sous-lot V2.41.3) : coffres repris au fort après le dernier pillage, facultatif.
                if (e.Recovered is long recovered)
                {
                    if (version < EventRecoveredSince)
                        report.Add(p + ".recovered", ValidationCode.UnknownField, $"champ inconnu en version {version} (coffres repris : version {EventRecoveredSince}).");
                    else if (recovered < 1 || recovered > SavedEvent.MaxRecovered)
                        report.Add(p + ".recovered", ValidationCode.OutOfRange, $"masque hors de [1, {SavedEvent.MaxRecovered}] (écrit seulement s'il n'est pas nul).");
                    else if (e.LostDay is null) report.Add(p + ".recovered", ValidationCode.InvalidValue, "des coffres repris demandent le jour du pillage (lostDay).");
                }
                if (e.RecoveredOnce is bool once)
                {
                    if (version < EventRecoveredSince)
                        report.Add(p + ".recoveredOnce", ValidationCode.UnknownField, $"champ inconnu en version {version} (reprise déjà faite : version {EventRecoveredSince}).");
                    else if (!once) report.Add(p + ".recoveredOnce", ValidationCode.InvalidValue, "écrit seulement vrai (absent : aucune reprise complète).");
                    else if (e.Lost is long lost && lost < 1) report.Add(p + ".recoveredOnce", ValidationCode.InvalidValue, "une reprise demande un pillage.");
                }
            }
        }

        private static BoonKind BoonKindOf(string id) => BoonKinds.TryParse(id, out BoonKind kind) ? kind : throw new ArgumentException(id);

        /// <summary>
        /// Sous-lot V1.8c (version 12) : forme des bonus actifs : au plus <see cref="BoonKinds.Count"/>, chacun d'une place connue, une seule fois,
        /// dans l'ordre des places ; objet « item.… » bien formé ; temps qui reste de 1 à <see cref="BoonKinds.MaxTicks"/> ticks (un bonus fini
        /// n'est plus écrit). L'accord avec le catalogue est vérifié quand la partie reprend.
        /// </summary>
        private static void CheckBoons(List<BoonData?> boons, string path, ValidationReport report)
        {
            if (boons.Count > BoonKinds.Count)
            {
                report.Add(path, ValidationCode.LimitExceeded, $"{boons.Count} bonus, au plus {BoonKinds.Count} (un par place).");
                return;
            }
            int last = -1;
            for (int i = 0; i < boons.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (boons[i] is not BoonData b) { Missing(report, p, "bonus actif"); continue; }
                if (b.Kind is null) Missing(report, p + ".kind", string.Join(", ", BoonKinds.Ids));
                else if (!BoonKinds.TryParse(b.Kind, out BoonKind kind))
                    report.Add(p + ".kind", ValidationCode.InvalidValue, $"place de bonus « {b.Kind} » inconnue ; possibles : {string.Join(", ", BoonKinds.Ids)}.");
                else if ((int)kind <= last)
                    report.Add(p + ".kind", ValidationCode.InvalidValue, "un bonus par place, dans l'ordre des places (forme canonique).");
                else last = (int)kind;
                if (b.Item is null) Missing(report, p + ".item", "objet consommé « item.… »");
                else if (!IsItemId(b.Item)) report.Add(p + ".item", ValidationCode.InvalidValue, $"identifiant d'objet « {b.Item} » invalide.");
                if (b.Ticks is null) Missing(report, p + ".ticks", "ticks qui restent");
                else if (b.Ticks < 1 || b.Ticks > BoonKinds.MaxTicks)
                    report.Add(p + ".ticks", ValidationCode.OutOfRange, $"temps hors de [1, {BoonKinds.MaxTicks}] ticks (une heure de jeu au plus ; un bonus fini n'est pas écrit).");
            }
        }

        public const int MaxStoryEntries = 10_000;
        public const int MaxTrust = 100;
        public const long MaxProgress = 1_000_000;

        private static readonly Regex FactId = new Regex(@"^fact(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex QuestId = new Regex(@"^quest(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex NpcId = new Regex(@"^npc(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex DiscoveryId = new Regex(@"^discovery(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static bool IsStoryId(string? id) => id != null && id.Length <= 200
            && (FactId.IsMatch(id) || QuestId.IsMatch(id) || NpcId.IsMatch(id) || DiscoveryId.IsMatch(id) || SlotId.IsMatch(id));

        private static SavedStory? CheckStory(StoryStateData st, string path, int version, ValidationReport report)
        {
            void Sorted(List<string?>? list, string field, Regex pattern, string what)
            {
                if (list is null) { Missing(report, $"{path}.{field}", what + ", éventuellement vide"); return; }
                if (list.Count > MaxStoryEntries) report.Add($"{path}.{field}", ValidationCode.LimitExceeded, $"au plus {MaxStoryEntries}.");
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}.{field}[{i}]";
                    if (list[i] is not string id || id.Length > 200 || !pattern.IsMatch(id)) report.Add(p, ValidationCode.InvalidValue, $"{what} mal formé(e).");
                    else if (i > 0 && list[i - 1] is string prev && string.CompareOrdinal(prev, id) >= 0)
                        report.Add(p, ValidationCode.InvalidValue, "liste hors de l'ordre ordinal ou avec doublon (forme canonique).");
                }
            }
            Sorted(st.Facts, "facts", FactId, "fait");
            Sorted(st.Discoveries, "discoveries", DiscoveryId, "découverte");
            if (st.Quests is null) Missing(report, path + ".quests", "quêtes, éventuellement vide");
            else
            {
                if (st.Quests.Count > MaxStoryEntries) report.Add(path + ".quests", ValidationCode.LimitExceeded, $"au plus {MaxStoryEntries}.");
                for (int i = 0; i < st.Quests.Count; i++)
                {
                    var (id, q) = st.Quests[i];
                    string p = $"{path}.quests.{id}";
                    if (id is null || id.Length > 200 || !QuestId.IsMatch(id)) { report.Add(p, ValidationCode.InvalidValue, "quête mal formée."); continue; }
                    // Même règle que la revue Codex de la PR #44 : une quête une seule fois (sauvegarde construite en objets publics).
                    if (i > 0 && string.CompareOrdinal(st.Quests[i - 1].Id, id) >= 0) report.Add(p, ValidationCode.InvalidValue, "quêtes hors de l'ordre ordinal ou en double (forme canonique).");
                    if (q is null) { Missing(report, p, "avancement"); continue; }
                    if (q.Step is null) Missing(report, p + ".step", "étape en cours, ou « done »");
                    else if (q.Step.Length > 64 || !SlotId.IsMatch(q.Step)) report.Add(p + ".step", ValidationCode.InvalidValue, $"étape « {q.Step} » mal formée.");
                    // Sous-lot V1.6 : l'étape réservée « reward » (récompense au choix en attente) n'existe qu'à partir de la version 8.
                    else if (version < 8 && q.Step == QuestProgress.Reward)
                        report.Add(p + ".step", ValidationCode.InvalidValue, $"étape « {QuestProgress.Reward} » inconnue en version {version} (récompense au choix : version 8).");
                    if (q.Progress is null) Missing(report, p + ".progress", "compteur");
                    else if (q.Progress < 0 || q.Progress > MaxProgress) report.Add(p + ".progress", ValidationCode.OutOfRange, $"compteur hors de [0, {MaxProgress}].");
                }
            }
            if (st.Trust is null) Missing(report, path + ".trust", "confiance des PNJ, éventuellement vide");
            else if (st.Trust.Count > MaxStoryEntries) report.Add(path + ".trust", ValidationCode.LimitExceeded, $"au plus {MaxStoryEntries}.");
            else
                for (int i = 0; i < st.Trust.Count; i++)
                {
                    var t = st.Trust[i];
                    string p = $"{path}.trust.{t.Key}";
                    if (t.Key is null || t.Key.Length > 200 || !NpcId.IsMatch(t.Key)) report.Add(p, ValidationCode.InvalidValue, "PNJ mal formé.");
                    else if (t.Value is not int v) Missing(report, p, "entier");
                    else if (v == 0 || v < -MaxTrust || v > MaxTrust) report.Add(p, ValidationCode.OutOfRange, $"confiance hors de [−{MaxTrust}, {MaxTrust}] ou nulle (une confiance nulle n'est pas écrite).");
                    else if (i > 0 && string.CompareOrdinal(st.Trust[i - 1].Key, t.Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "confiance hors de l'ordre ordinal ou en double.");
                }
            // Sous-lot V2.7 (version 15) : réputation auprès des factions.
            if (version < ReputationSince)
            {
                if (st.Reputation != null) report.Add(path + ".reputation", ValidationCode.UnknownField, $"champ inconnu en version {version} (réputation : version {ReputationSince}).");
            }
            else if (st.Reputation is null) Missing(report, path + ".reputation", "réputation auprès des factions, éventuellement vide");
            else
                for (int i = 0; i < st.Reputation.Count; i++)
                {
                    var t = st.Reputation[i];
                    string p = $"{path}.reputation.{t.Key}";
                    if (!EdS.Data.Story.Reputations.IsFaction(t.Key))
                        report.Add(p, ValidationCode.UnknownReference, $"faction inconnue ; possibles : {string.Join(", ", EdS.Data.Story.Reputations.Factions)}.");
                    else if (t.Value is not int v) Missing(report, p, "entier");
                    else if (v == 0 || v < EdS.Data.Story.Reputations.Min || v > EdS.Data.Story.Reputations.Max)
                        report.Add(p, ValidationCode.OutOfRange, $"réputation hors de [{EdS.Data.Story.Reputations.Min}, {EdS.Data.Story.Reputations.Max}] ou nulle (une réputation nulle n'est pas écrite).");
                    else if (i > 0 && string.CompareOrdinal(st.Reputation[i - 1].Key, t.Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "réputation hors de l'ordre ordinal ou en double.");
                }
            // Sous-lot V1.6 (version 8, après la version 7 du sous-lot V1.2) : quête suivie, en cours (ni finie ni absente), ou null.
            if (version < 8)
            {
                // Comme la bourse : refusée aussi quand elle est renseignée hors du lecteur JSON (pas de perte silencieuse).
                if (st.HasTracked || st.Tracked != null)
                    report.Add(path + ".tracked", ValidationCode.UnknownField, $"champ inconnu en version {version} (quête suivie : version 8).");
            }
            else if (!st.HasTracked && st.Tracked is null) Missing(report, path + ".tracked", "quête suivie, ou null");
            else if (st.Tracked != null)
            {
                if (st.Tracked.Length > 200 || !QuestId.IsMatch(st.Tracked)) report.Add(path + ".tracked", ValidationCode.InvalidValue, "quête mal formée.");
                else if (st.Quests is null || !st.Quests.Any(q => q.Id == st.Tracked && q.Value?.Step != null && q.Value.Step != QuestProgress.Done))
                    report.Add(path + ".tracked", ValidationCode.UnknownReference, $"quête suivie « {st.Tracked} » absente des quêtes en cours.");
            }
            // Sous-lot V1.7 (version 10) : carte d'aventurier, facultative (absente : pas encore inscrit).
            SavedGuildCard? guild = null;
            if (version < GuildCardSince)
            {
                // Comme la quête suivie : refusée aussi quand elle est renseignée hors du lecteur JSON (pas de perte silencieuse).
                if (st.HasGuild || st.Guild != null)
                    report.Add(path + ".guild", ValidationCode.UnknownField, $"champ inconnu en version {version} (carte d'aventurier : version {GuildCardSince}).");
            }
            else if (st.Guild != null) guild = CheckGuild(st.Guild, path + ".guild", report);
            else if (st.HasGuild) report.Add(path + ".guild", ValidationCode.WrongType, "carte d'aventurier attendue (champ absent tant que le personnage n'est pas inscrit).");
            // Relecture de la PR #79 (version 10) : créatures rares déjà vaincues, facultatif (absent : aucune ; jamais une liste vide).
            if (version < GuildCardSince)
            {
                if (st.Hunted != null) report.Add(path + ".hunted", ValidationCode.UnknownField, $"champ inconnu en version {version} (créatures rares : version {GuildCardSince}).");
            }
            else if (st.Hunted != null)
            {
                if (st.Hunted.Count < 1 || st.Hunted.Count > SavedStory.MaxHunted)
                    report.Add(path + ".hunted", st.Hunted.Count < 1 ? ValidationCode.OutOfRange : ValidationCode.LimitExceeded,
                        $"de 1 à {SavedStory.MaxHunted} créatures (absent quand il n'y en a aucune).");
                else
                    for (int i = 0; i < st.Hunted.Count; i++)
                    {
                        string p = $"{path}.hunted[{i}]";
                        if (st.Hunted[i] is not string id || id.Length > 64 || !SlotId.IsMatch(id)) report.Add(p, ValidationCode.InvalidValue, "créature mal formée.");
                        else if (i > 0 && st.Hunted[i - 1] is string prev && string.CompareOrdinal(prev, id) >= 0)
                            report.Add(p, ValidationCode.InvalidValue, "liste hors de l'ordre ordinal ou avec doublon (forme canonique).");
                    }
            }
            // Sous-lot V2.10 (version 16) : concours des fêtes, facultatif (absent : jamais concouru).
            if (version < StockSince)
            {
                if (st.Festivals != null) report.Add(path + ".festivals", ValidationCode.UnknownField, $"champ inconnu en version {version} (concours des fêtes : version {StockSince}).");
            }
            else if (st.Festivals != null)
            {
                if (st.Festivals.Count < 1 || st.Festivals.Count > SavedStory.MaxFestivals)
                    report.Add(path + ".festivals", ValidationCode.OutOfRange, $"de 1 à {SavedStory.MaxFestivals} fêtes (absent quand il n'y en a aucune).");
                else
                    for (int i = 0; i < st.Festivals.Count; i++)
                    {
                        var t = st.Festivals[i];
                        string p = $"{path}.festivals.{t.Key}";
                        if (t.Key is null || t.Key.Length > SavedStory.MaxFestivalKeyLength || !SavedStory.FestivalKey.IsMatch(t.Key)) report.Add(p, ValidationCode.InvalidValue, "fête mal formée : « festival.… ».");
                        else if (t.Value is not int v) Missing(report, p, "jour du monde");
                        else if (v < 0 || v > SavedEvent.MaxDay) report.Add(p, ValidationCode.OutOfRange, $"jour hors de [0, {SavedEvent.MaxDay}].");
                        else if (i > 0 && string.CompareOrdinal(st.Festivals[i - 1].Key, t.Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "fêtes hors de l'ordre ordinal ou en double.");
                    }
            }
            if (!report.IsValid) return null;
            return new SavedStory(st.Facts!.Select(f => f!), st.Quests!.ToDictionary(q => q.Id, q => new QuestProgress(q.Value!.Step!, q.Value.Progress!.Value), StringComparer.Ordinal),
                st.Trust!.ToDictionary(t => t.Key, t => t.Value!.Value, StringComparer.Ordinal), st.Discoveries!.Select(d => d!), version < 8 ? null : st.Tracked, guild,
                st.Hunted?.Select(h => h!), st.Reputation?.ToDictionary(t => t.Key, t => t.Value!.Value, StringComparer.Ordinal),
                st.Festivals?.ToDictionary(t => t.Key, t => (long)t.Value!.Value, StringComparer.Ordinal));
        }

        private static readonly Regex TitleId = new Regex(@"^title(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex ContractId = new Regex(@"^contract(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// Sous-lot V1.7 : forme de la carte d'aventurier (rang connu, points et contrats bornés, listes triées sans doublon, titre affiché parmi
        /// les titres, contrats en cours bornés). Son accord avec les données de la guilde (rang ouvert, titres et contrats connus) est vérifié
        /// quand la partie reprend, comme les quêtes.
        /// </summary>
        private static SavedGuildCard? CheckGuild(GuildCardData g, string path, ValidationReport report)
        {
            int errors = report.Errors.Count;
            if (g.Rank is null) Missing(report, path + ".rank", "rang (g, f, e…)");
            else if (!GuildRanks.IsRank(g.Rank)) report.Add(path + ".rank", ValidationCode.InvalidValue, $"rang « {g.Rank} » inconnu ; possibles : {GuildRanks.Known}.");
            if (g.Points is null) Missing(report, path + ".points", "points de guilde");
            else if (g.Points < 0 || g.Points > SavedGuildCard.MaxPoints) report.Add(path + ".points", ValidationCode.OutOfRange, $"points hors de [0, {SavedGuildCard.MaxPoints}].");
            if (g.Contracts is null) Missing(report, path + ".contracts", "contrats réussis");
            else if (g.Contracts < 0 || g.Contracts > SavedGuildCard.MaxContracts) report.Add(path + ".contracts", ValidationCode.OutOfRange, $"contrats hors de [0, {SavedGuildCard.MaxContracts}].");
            void Sorted(List<string?>? list, string field, Func<string, bool> valid, int max, string what)
            {
                if (list is null) { Missing(report, $"{path}.{field}", what + ", éventuellement aucun"); return; }
                if (list.Count > max) { report.Add($"{path}.{field}", ValidationCode.LimitExceeded, $"{list.Count} entrées, au plus {max}."); return; }
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}.{field}[{i}]";
                    if (list[i] is not string id || !valid(id)) report.Add(p, ValidationCode.InvalidValue, $"{what} mal formé(e).");
                    else if (i > 0 && list[i - 1] is string prev && string.CompareOrdinal(prev, id) >= 0)
                        report.Add(p, ValidationCode.InvalidValue, "liste hors de l'ordre ordinal ou avec doublon (forme canonique).");
                }
            }
            Sorted(g.Titles, "titles", id => id.Length <= 200 && TitleId.IsMatch(id), SavedGuildCard.MaxTitles, "titre « title.… »");
            if (!g.HasTitle) Missing(report, path + ".title", "titre affiché, ou null");
            else if (g.Title != null && (g.Titles is null || !g.Titles.Contains(g.Title)))
                report.Add(path + ".title", ValidationCode.UnknownReference, $"titre affiché « {g.Title} » absent des titres gagnés.");
            if (g.Active is null) Missing(report, path + ".active", "contrats en cours, éventuellement aucun");
            else if (g.Active.Count > SavedGuildCard.MaxActive) report.Add(path + ".active", ValidationCode.LimitExceeded, $"{g.Active.Count} contrats en cours, au plus {SavedGuildCard.MaxActive}.");
            else
                for (int i = 0; i < g.Active.Count; i++)
                {
                    var a = g.Active[i];
                    string p = $"{path}.active.{a.Key}";
                    if (a.Key is null || a.Key.Length > 200 || !ContractId.IsMatch(a.Key)) report.Add(p, ValidationCode.InvalidValue, "contrat mal formé : « contract.… ».");
                    else if (a.Value is not long progress) Missing(report, p, "avancement");
                    else if (progress < 0 || progress > MaxProgress) report.Add(p, ValidationCode.OutOfRange, $"avancement hors de [0, {MaxProgress}].");
                    else if (i > 0 && string.CompareOrdinal(g.Active[i - 1].Key, a.Key) >= 0) report.Add(p, ValidationCode.InvalidValue, "contrats hors de l'ordre ordinal ou en double.");
                }
            if (g.Day is null) Missing(report, path + ".day", "jour du tableau des contrats pris");
            else if (g.Day < 0 || g.Day > MaxWorldTick) report.Add(path + ".day", ValidationCode.OutOfRange, $"jour hors de [0, {MaxWorldTick}].");
            Sorted(g.Taken, "taken", id => id.Length <= 200 && ContractId.IsMatch(id), SavedGuildCard.MaxTaken, "contrat « contract.… »");
            if (report.Errors.Count > errors) return null;
            return new SavedGuildCard(g.Rank!, g.Points!.Value, g.Contracts!.Value, g.Titles!.Select(t => t!), g.Title,
                g.Active!.ToDictionary(a => a.Key, a => a.Value!.Value, StringComparer.Ordinal), g.Day!.Value, g.Taken!.Select(t => t!));
        }

        /// <summary>Sous-lot 12.3 : plus grand nombre de places d'un inventaire sauvegardé, et plus grande pile.</summary>
        public const int MaxInventory = 200;

        /// <summary>Emplacements d'équipement et compétences d'une liste, au plus (mêmes bornes que le lecteur JSON).</summary>
        public const int MaxEquipment = 64, MaxSkills = 64;

        /// <summary>Sous-lot 12.6 : métiers d'une sauvegarde, au plus (même borne que le lecteur JSON).</summary>
        public const int MaxProfessions = 64;

        public const int MaxStack = 999;

        private static readonly Regex ItemId = new Regex(@"^item(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex SlotId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        public static bool IsItemId(string? id) => id != null && id.Length <= 200 && ItemId.IsMatch(id);

        /// <summary>Plafond technique de l'expérience d'un personnage.</summary>
        public const long MaxXp = 1_000_000_000;

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
