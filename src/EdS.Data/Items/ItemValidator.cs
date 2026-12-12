using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Equipment;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Domain;
using EdS.Domain.Collections;
using EdS.Domain.Combat;
using EdS.Domain.Stats;

namespace EdS.Data.Items
{
    /// <summary>Rareté d'un objet (cadrage Q30) : six rangs, du commun au mythique. « Secret » est une origine, pas un rang.</summary>
    public enum ItemRarity
    {
        Common = 0,
        Rare = 1,
        VeryRare = 2,
        Epic = 3,
        Legendary = 4,
        Mythic = 5,
    }

    public enum ItemType
    {
        /// <summary>Se porte à une place ; ne s'empile pas.</summary>
        Equipment = 0,

        /// <summary>Matériau de fabrication ou butin ; s'empile.</summary>
        Material = 1,

        /// <summary>Sous-lot 12.6 : objet de soin (potion, remède) ; s'empile, se boit en combat (recharge partagée).</summary>
        Consumable = 2,

        /// <summary>
        /// Sous-lot V1.8c : objet de bonus (plat, élixir, huile ou pierre d'arme) ; s'empile, se consomme hors combat pour occuper sa place de
        /// bonus pendant une durée fixée par sa qualité (de 30 minutes à 1 heure de jeu).
        /// </summary>
        Boon = 3,
    }

    /// <summary>Sous-lot V1.2 : groupe d'une place d'équipement.</summary>
    public enum PlaceGroup
    {
        /// <summary>Les 16 places du combat (arme, bouclier, armure, bijoux, reliques) : leurs bonus comptent en combat.</summary>
        Combat = 0,

        /// <summary>L'Éclat du Seuil du personnage ; il grandit avec l'histoire.</summary>
        Shard = 1,

        /// <summary>L'outil de métier : utile hors combat, sans bonus de combat.</summary>
        Tool = 2,
    }

    /// <summary>
    /// Sous-lot V1.2 : une place d'équipement du personnage. Plusieurs places peuvent recevoir la même sorte d'objet (deux anneaux, deux
    /// reliques). Une place obligatoire (<see cref="Required"/>, ou <see cref="RequiredBy"/> pour certaines classes) reste toujours occupée :
    /// on y échange l'objet, on ne l'ôte pas. La place qui porte la garde (<see cref="Guard"/>) reçoit les boucliers, dont la garde propre
    /// remplace celle des règles en combat.
    /// </summary>
    public sealed class EquipmentPlace
    {
        public string Id { get; }

        /// <summary>Sorte d'objet reçue (le <c>slot</c> des objets) ; son identifiant pour une place unique.</summary>
        public string Accepts { get; }

        public PlaceGroup Group { get; }
        public bool Required { get; }

        /// <summary>Classes pour lesquelles la place est obligatoire (vide : seulement <see cref="Required"/>).</summary>
        public IReadOnlyList<string> RequiredBy { get; }

        public bool Guard { get; }

        /// <summary>Sous-lot V1.3 : ses objets peuvent porter des effets (armes et bijoux ; boucliers depuis la réponse de Damien du 31 octobre 2026).</summary>
        public bool Effects { get; }

        internal EquipmentPlace(string id, string accepts, PlaceGroup group, bool required, IEnumerable<string> requiredBy, bool guard, bool effects = false)
        {
            Id = id;
            Accepts = accepts;
            Group = group;
            Required = required;
            RequiredBy = Frozen.List(requiredBy, nameof(requiredBy));
            Guard = guard;
            Effects = effects;
        }

        /// <summary>La place est-elle toujours occupée pour un personnage de la classe <paramref name="classId"/> ?</summary>
        public bool IsRequiredFor(string? classId) => Required || (classId != null && RequiredBy.Contains(classId));
    }

    /// <summary>Sous-lot V1.2 : objet de départ, porté d'emblée par un nouveau personnage (de la classe donnée, ou de toutes).</summary>
    public sealed class StartingItem
    {
        public string Item { get; }

        /// <summary>Classe qui le reçoit ; null : toutes.</summary>
        public string? Class { get; }

        internal StartingItem(string item, string? @class)
        {
            Item = item;
            Class = @class;
        }
    }

    /// <summary>Objet du catalogue, validé et immuable.</summary>
    public sealed class ItemDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public ItemType Type { get; }
        public ItemRarity Rarity { get; }

        /// <summary>Taille d'une pile : 1 pour un équipement.</summary>
        public int Stack { get; }

        /// <summary>Sorte de place où se porte un équipement (« weapon », « ring »…) ; null pour un matériau ou un objet de soin.</summary>
        public string? Slot { get; }

        /// <summary>Niveau requis pour le porter (1 pour un matériau).</summary>
        public int RequiredLevel { get; }

        /// <summary>Bonus aux statistiques quand il est porté (aucun pour un matériau).</summary>
        public GearBonus Bonus { get; }

        /// <summary>Sous-lot 12.6 : PV rendus par un objet de soin ; 0 sinon.</summary>
        public long Heal { get; }

        /// <summary>Sous-lot 12.6 : recharge partagée qui suit son usage, en ms ; 0 sinon.</summary>
        public long CooldownMs { get; }

        /// <summary>Sous-lot V1.2 : garde propre d'un bouclier (place qui porte la garde) ; null sinon.</summary>
        public ShieldGuard? Guard { get; }

        /// <summary>
        /// Sous-lot V1.2 (H5, adéquation au build) : arbres de talents auxquels l'objet convient, dans l'ordre du fichier ; vide : à tous.
        /// Une indication pour le joueur, sans effet sur le jeu.
        /// </summary>
        public IReadOnlyList<string> Fits { get; }

        /// <summary>Sous-lot V1.2 : icône peinte (nom de fichier sans extension) : celle du fichier, sinon la fin de l'identifiant.</summary>
        public string Icon { get; }

        /// <summary>Sous-lot V1.3 : objet nommé fait à la main (boss, quête, légendaire) : il ne tire jamais de propriété.</summary>
        public bool Named { get; }

        /// <summary>Sous-lot V1.3 : ensemble dont l'objet est une pièce, ou null.</summary>
        public string? Set { get; }

        /// <summary>Sous-lot V1.3 : effets de l'objet (texte, modificateurs, déclencheurs), ou null.</summary>
        public ItemEffect? Effect { get; }

        /// <summary>Sous-lot V1.8c : place de bonus d'un objet de bonus (plat, élixir, huile ou pierre d'arme) ; null pour un autre type.</summary>
        public BoonKind? Boon { get; }

        /// <summary>Sous-lot V1.8c : qualité d'un objet de bonus, qui fixe sa durée (<see cref="ItemCatalog.BoonTicks"/>) ; normale sinon.</summary>
        public ItemQuality BoonQuality { get; }

        /// <summary>
        /// Concours de pâtisserie (catalogue version 8) : objet de soin cuit à une qualité de fabrication et marqué du nom de son pâtissier
        /// (<see cref="ItemStack.SignedBy"/>, à toute qualité) : la pâtisserie que le joueur présente au concours de Firmin.
        /// </summary>
        public bool CraftQuality { get; }

        /// <summary>
        /// V3.17 (catalogue version 9, sacs) : places qu'ajoute ce sac porté à l'inventaire (de 1 à <see cref="ItemValidator.MaxBagPlaces"/>) ;
        /// 0 : l'objet n'est pas un sac. Seul un matériau à pile de 1 peut en être un.
        /// </summary>
        public int Bag { get; }

        internal ItemDefinition(string id, string name, ItemType type, ItemRarity rarity, int stack, string? slot, int requiredLevel, GearBonus bonus,
            long heal = 0, long cooldownMs = 0, ShieldGuard? guard = null, IEnumerable<string>? fits = null, string? icon = null, bool named = false,
            string? set = null, ItemEffect? effect = null, BoonKind? boon = null, ItemQuality boonQuality = ItemQuality.Normal, bool craftQuality = false,
            int bag = 0)
        {
            Bag = bag;
            CraftQuality = craftQuality;
            Boon = boon;
            BoonQuality = boonQuality;
            Named = named;
            Set = set;
            Effect = effect;
            Icon = icon ?? id.Substring(id.LastIndexOf('.') + 1);
            Heal = heal;
            CooldownMs = cooldownMs;
            Id = id;
            Name = name;
            Type = type;
            Rarity = rarity;
            Stack = stack;
            Slot = slot;
            RequiredLevel = requiredLevel;
            Bonus = bonus;
            Guard = guard;
            Fits = Frozen.ListOrEmpty(fits, nameof(fits));
        }
    }

    public sealed class LootDrop
    {
        public string Item { get; }
        public int Count { get; }

        /// <summary>Chance de tomber, en pour cent (1 à 100).</summary>
        public int ChancePercent { get; }

        internal LootDrop(string item, int count, int chancePercent)
        {
            Item = item;
            Count = count;
            ChancePercent = chancePercent;
        }
    }

    /// <summary>Table de butin : chaque objet tombe indépendamment, selon sa chance, dans l'ordre du fichier.</summary>
    public sealed class LootTable
    {
        public string Id { get; }
        public IReadOnlyList<LootDrop> Drops { get; }

        internal LootTable(string id, IEnumerable<LootDrop> drops)
        {
            Id = id;
            Drops = Frozen.List(drops, nameof(drops));
        }
    }

    /// <summary>Sous-lot V1.3 : effets d'un objet nommé : texte montré au joueur et effets de combat (source : l'identifiant de l'objet).</summary>
    public sealed class ItemEffect
    {
        public string Text { get; }
        public EquipmentEffect Effect { get; }

        internal ItemEffect(string text, EquipmentEffect effect)
        {
            Text = text;
            Effect = effect;
        }
    }

    /// <summary>
    /// Sous-lot V1.3 : bonus d'un ensemble quand au moins <see cref="Pieces"/> de ses pièces sont portées : texte, bonus aux statistiques et
    /// effets de combat (source « set.….&lt;pièces&gt; »), l'un ou l'autre ou les deux.
    /// </summary>
    public sealed class SetBonus
    {
        public int Pieces { get; }
        public string Text { get; }
        public GearBonus Bonus { get; }
        public EquipmentEffect? Effect { get; }

        internal SetBonus(int pieces, string text, GearBonus bonus, EquipmentEffect? effect)
        {
            Pieces = pieces;
            Text = text;
            Bonus = bonus;
            Effect = effect;
        }
    }

    /// <summary>
    /// Sous-lot V1.3 (feuille de route, « équipement au max » : ensembles de 2, 4 et 6 pièces) : un ensemble, ses pièces (objets nommés qui le
    /// citent, dans l'ordre du catalogue) et ses bonus à 2, 4 et 6 pièces portées, dans l'ordre croissant.
    /// </summary>
    public sealed class ItemSet
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Pieces { get; }
        public IReadOnlyList<SetBonus> Bonuses { get; }

        internal ItemSet(string id, string name, IEnumerable<string> pieces, IEnumerable<SetBonus> bonuses)
        {
            Id = id;
            Name = name;
            Pieces = Frozen.List(pieces, nameof(pieces));
            Bonuses = Frozen.List(bonuses, nameof(bonuses));
        }

        /// <summary>Source des effets du palier à <paramref name="pieces"/> pièces (« set.garde_de_la_tour.4 »).</summary>
        public string SourceOf(int pieces) => Id + "." + pieces.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Sous-lot V1.3 (cadrage Q30 : « identité définie et variations bornées ; la rareté n'est pas le hasard des caractéristiques ») : une
    /// propriété qui peut être tirée sur un objet du butin : la statistique qu'elle augmente et ses bornes, qui montent avec le niveau de
    /// l'objet (<see cref="ItemCatalog.Bounds"/>), dans les sortes de place où elle peut sortir.
    /// </summary>
    public sealed class PropertyDefinition
    {
        public string Id { get; }
        public string Name { get; }

        /// <summary>Rang de la statistique dans <see cref="GearBonus.Fields"/>.</summary>
        public int Stat { get; }

        public int Min { get; }
        public int Max { get; }
        public int MinPerLevel { get; }
        public int MaxPerLevel { get; }

        /// <summary>Sortes de place où elle peut être tirée ; vide : toutes les places du combat.</summary>
        public IReadOnlyList<string> Slots { get; }

        internal PropertyDefinition(string id, string name, int stat, int min, int max, int minPerLevel, int maxPerLevel, IEnumerable<string> slots)
        {
            Id = id;
            Name = name;
            Stat = stat;
            Min = min;
            Max = max;
            MinPerLevel = minPerLevel;
            MaxPerLevel = maxPerLevel;
            Slots = Frozen.List(slots, nameof(slots));
        }

        /// <summary>Peut-elle sortir sur un objet de la sorte de place <paramref name="kind"/> ?</summary>
        public bool FitsKind(string? kind) => Slots.Count == 0 || (kind != null && Slots.Contains(kind));
    }

    /// <summary>Sous-lot V1.3 : nombre de propriétés tirées et échelle des bornes (en pour cent) d'une rareté.</summary>
    public sealed class RarityRoll
    {
        public ItemRarity Rarity { get; }
        public int Count { get; }
        public int ScalePercent { get; }

        internal RarityRoll(ItemRarity rarity, int count, int scalePercent)
        {
            Rarity = rarity;
            Count = count;
            ScalePercent = scalePercent;
        }
    }

    /// <summary>
    /// Sous-lot 12.3 (cadrage Q4, Q5, Q30, H5) : catalogue validé des objets, places d'équipement, taille de l'inventaire et tables de butin.
    /// Sous-lot V1.2 : 18 places (cadrage Q4, choix de Damien du 29 octobre 2026), garde des boucliers, équipement de départ. Valeurs
    /// provisoires, réglables dans les données.
    /// </summary>
    public sealed class ItemCatalog
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }

        /// <summary>Places d'équipement, dans l'ordre du fichier (celui de l'écran).</summary>
        public IReadOnlyList<EquipmentPlace> Places { get; }

        /// <summary>Identifiants des places, dans l'ordre du fichier.</summary>
        public IReadOnlyList<string> Slots { get; }

        public int InventorySize { get; }

        /// <summary>
        /// V3.17 (version 9) : places de sacs portés (sujet 35 : quatre sacs en plus des 24 places) ; 0 : aucun sac ne se porte. Chaque sac porté
        /// ajoute ses places (<see cref="ItemDefinition.Bag"/>) à l'inventaire.
        /// </summary>
        public int BagSlots { get; }

        /// <summary>Sous-lot V1.2 : équipement de départ, dans l'ordre du fichier.</summary>
        public IReadOnlyList<StartingItem> Starting { get; }

        /// <summary>Objets, dans l'ordre du fichier.</summary>
        public IReadOnlyList<ItemDefinition> Items { get; }

        public IReadOnlyList<LootTable> Loot { get; }

        private readonly Dictionary<string, ItemDefinition> _items;
        private readonly Dictionary<string, LootTable> _loot;
        private readonly Dictionary<string, EquipmentPlace> _places;

        /// <summary>Sous-lot V1.3 : ensembles, dans l'ordre du fichier.</summary>
        public IReadOnlyList<ItemSet> Sets { get; }

        /// <summary>Sous-lot V1.3 : propriétés qui peuvent être tirées, dans l'ordre du fichier (celui du tirage).</summary>
        public IReadOnlyList<PropertyDefinition> Properties { get; }

        /// <summary>Sous-lot V1.3 : nombre de propriétés et échelle par rareté, dans l'ordre des raretés.</summary>
        public IReadOnlyList<RarityRoll> RarityRolls { get; }

        private readonly Dictionary<string, ItemSet> _sets;
        private readonly Dictionary<string, PropertyDefinition> _properties;

        /// <summary>Sous-lot V1.4 : part du bonus de base ajoutée par la qualité supérieure, en pour cent (0 à <see cref="ItemValidator.MaxQualityPercent"/>).</summary>
        public int SuperiorPercent { get; }

        /// <summary>Sous-lot V1.4 : part du bonus de base ajoutée par un chef-d'œuvre, en pour cent (au moins celle de la qualité supérieure).</summary>
        public int MasterworkPercent { get; }

        /// <summary>Sous-lot V1.4 : solidité d'une pièce neuve, en points (au moins 1).</summary>
        public int WearMax { get; }

        /// <summary>Sous-lot V1.4 : points perdus par chaque pièce portée pour des dégâts reçus égaux aux PV maximaux (0 : pas d'usure).</summary>
        public int WearPerFullHealth { get; }

        /// <summary>Sous-lot V1.8 : résistance à l'usure par niveau requis au-dessus du premier, en pour cent.</summary>
        public int WearLevelResistPercent { get; }

        /// <summary>Sous-lot V1.8 : résistance à l'usure de chaque rareté (indice : <see cref="ItemRarity"/>), en pour cent.</summary>
        public IReadOnlyList<int> WearRarityResistPercent { get; }

        /// <summary>V3.20 (version 9) : règles de la forge poussée ; <see cref="ForgeRules.None"/> pour un catalogue construit sans elles.</summary>
        public ForgeRules Forge { get; }

        /// <summary>
        /// V3.20 : l'objet se fait améliorer (+1 à +10), sertir et, à une place qui porte des effets, graver : tout équipement des places du
        /// combat (objets nommés et légendaires compris) ; ni l'Éclat du Seuil, ni l'outil de métier, ni un matériau.
        /// </summary>
        public bool Forgeable(ItemDefinition item) => Wears(item);

        /// <summary>
        /// V3.20 : emplacements de pierres d'une instance de <paramref name="item"/> à la qualité <paramref name="quality"/> : ceux de sa rareté,
        /// plus ceux d'un chef-d'œuvre, au plus <see cref="ForgeRules.MaxSockets"/> ; 0 pour un objet qui ne se forge pas.
        /// </summary>
        public int Sockets(ItemDefinition item, ItemQuality quality)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));
            if (!Forgeable(item)) return 0;
            int rarity = (int)item.Rarity < Forge.RaritySockets.Count ? Forge.RaritySockets[(int)item.Rarity] : 0;
            int extra = quality == ItemQuality.Masterwork ? Forge.MasterworkSockets : 0;
            return Math.Min(Forge.MaxSockets, checked(rarity + extra));
        }

        /// <summary>V3.20 : emplacements de pierres de cette instance.</summary>
        public int Sockets(ItemStack stack) =>
            TryGetItem((stack ?? throw new ArgumentNullException(nameof(stack))).Item, out ItemDefinition item) ? Sockets(item, stack.Quality) : 0;

        /// <summary>V3.20 : l'objet prend une rune : il se forge et se porte à une place qui porte des effets (armes, bouclier, bijoux, reliques).</summary>
        public bool TakesRune(ItemDefinition item) => Forgeable(item) && PlacesFor(item.Slot).FirstOrDefault() is { Effects: true };

        /// <summary>
        /// V3.20 : bonus d'une amélioration au niveau <paramref name="level"/> : pour chaque statistique non nulle <c>b</c> du bonus de base,
        /// <c>min(b, max(niveau, ⌊b × gain / 100⌋))</c> : au moins un point par niveau (une amélioration se voit toujours), jamais plus que le
        /// bonus de base. Rien au niveau 0, ni pour un objet qui ne se forge pas.
        /// </summary>
        public GearBonus UpgradeBonus(ItemDefinition item, int level)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));
            if (level <= 0 || !Forgeable(item) || Forge.MaxLevel == 0) return GearBonus.None;
            int gain = Forge.Level(Math.Min(level, Forge.MaxLevel)).GainPercent;
            var values = new int[GearBonus.Fields.Count];
            for (int i = 0; i < values.Length; i++)
            {
                int b = item.Bonus[i];
                if (b > 0) values[i] = (int)Math.Min(b, Math.Max(Math.Min(level, Forge.MaxLevel), checked((long)b * gain) / 100));
            }
            return GearBonus.FromValues(values);
        }

        /// <summary>V3.20 : bonus des pierres serties (une pierre absente du catalogue ne donne rien).</summary>
        public GearBonus GemBonus(IEnumerable<string> gems)
        {
            GearBonus total = GearBonus.None;
            foreach (string gem in gems ?? throw new ArgumentNullException(nameof(gems)))
                if (Forge.TryGetGem(gem, out GemDefinition g)) total += g.Bonus;
            return total;
        }

        /// <summary>
        /// V3.20 : plus grande part de la forge poussée dans le pire cumul de la statistique <paramref name="stat"/> (comptée dans le
        /// <c>Base</c> de <see cref="WornBound"/>) : pour chaque place, l'objet qui y va au pire cas avec l'amélioration la plus haute et tous
        /// ses emplacements remplis de la pierre la plus forte qu'il prend. Indication pour les comptes rendus ; la borne sûre reste
        /// <see cref="WornBound"/>.
        /// </summary>
        public long ForgeBound(int stat)
        {
            if (stat < 0 || stat >= GearBonus.Fields.Count) throw new ArgumentOutOfRangeException(nameof(stat));
            long sum = 0;
            foreach (EquipmentPlace place in Places)
            {
                long best = 0;
                foreach (ItemDefinition item in Items)
                    if (item.Type == ItemType.Equipment && item.Slot == place.Accepts) best = Math.Max(best, ForgePart(item, stat));
                sum = checked(sum + best);
            }
            return sum;
        }

        /// <summary>V3.20 : part de la forge poussée au pire cas sur un objet (amélioration la plus haute, emplacements pleins de la pierre la plus forte).</summary>
        private long ForgePart(ItemDefinition item, int stat)
        {
            if (!Forgeable(item)) return 0;
            long gem = Forge.Gems.Where(g => g.FitsKind(item.Slot)).Select(g => (long)g.Bonus[stat]).DefaultIfEmpty(0).Max();
            int sockets = Sockets(item, TakesQuality(item) ? ItemQuality.Masterwork : ItemQuality.Normal);
            return checked(UpgradeBonus(item, Forge.MaxLevel)[stat] + sockets * gem);
        }

        /// <summary>
        /// Sous-lot V1.8c : durée d'un objet de bonus de chaque qualité (indice : <see cref="ItemQuality"/>, normale, supérieure,
        /// chef-d'œuvre), en minutes de jeu, de <see cref="BoonKinds.MinMinutes"/> à <see cref="BoonKinds.MaxMinutes"/>, croissante.
        /// </summary>
        public IReadOnlyList<int> BoonMinutes { get; }

        /// <summary>
        /// Sous-lot V1.8c (choix de Damien : « la qualité décide de la durée ») : durée de l'objet de bonus <paramref name="item"/>, en ticks
        /// logiques de 50 ms (<see cref="BoonKinds.TicksPerMinute"/> par minute de jeu) ; 0 pour un objet qui n'est pas un objet de bonus.
        /// </summary>
        public int BoonTicks(ItemDefinition item)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));
            return item.Boon is null ? 0 : checked(BoonMinutes[(int)item.BoonQuality] * BoonKinds.TicksPerMinute);
        }

        /// <summary>
        /// Sous-lot V1.8c : bonus des bonus actifs <paramref name="boons"/> (somme des bonus de leurs objets) ; un objet absent du catalogue ou qui
        /// n'est pas un objet de bonus ne donne rien (accordé avant, quand la partie reprend).
        /// </summary>
        public GearBonus BoonBonus(IEnumerable<SavedBoon> boons)
        {
            GearBonus total = GearBonus.None;
            foreach (SavedBoon b in boons ?? throw new ArgumentNullException(nameof(boons)))
                if (TryGetItem(b.Item, out ItemDefinition item) && item.Boon == b.Kind) total += item.Bonus;
            return total;
        }

        /// <summary>
        /// Sous-lot V1.8c : plus grande valeur que les bonus actifs peuvent ajouter à la statistique <paramref name="stat"/> : pour chaque
        /// place de bonus, l'objet de bonus de cette place au plus fort sur elle (une seule par place). Comptée avec <see cref="WornBound"/>
        /// dans le pire cumul admis par le combat.
        /// </summary>
        public long BoonBound(int stat)
        {
            if (stat < 0 || stat >= GearBonus.Fields.Count) throw new ArgumentOutOfRangeException(nameof(stat));
            long sum = 0;
            for (int k = 0; k < BoonKinds.Count; k++)
                sum = checked(sum + Items.Where(i => i.Boon == (BoonKind)k).Select(i => (long)i.Bonus[stat]).DefaultIfEmpty(0).Max());
            return sum;
        }

        /// <summary>
        /// Sous-lot V1.8 (réponse de Damien du 31 octobre 2026 : « l'usure dépend du niveau et de la rareté ») : résistance à l'usure d'une
        /// pièce, en pour cent : <c>levelResistPercent × (niveau requis − 1) + rarityResistPercent[rareté]</c>.
        /// </summary>
        public int WearResistPercent(ItemDefinition item)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));
            int rarity = (int)item.Rarity < WearRarityResistPercent.Count ? WearRarityResistPercent[(int)item.Rarity] : 0;
            return checked(WearLevelResistPercent * Math.Max(0, item.RequiredLevel - 1) + rarity);
        }

        internal ItemCatalog(int schemaVersion, string contentVersion, IEnumerable<EquipmentPlace> places, int inventorySize, IEnumerable<StartingItem> starting,
            IEnumerable<ItemDefinition> items, IEnumerable<LootTable> loot, IEnumerable<ItemSet>? sets = null, IEnumerable<PropertyDefinition>? properties = null,
            IEnumerable<RarityRoll>? rarityRolls = null, int superiorPercent = 0, int masterworkPercent = 0, int wearMax = ItemValidator.DefaultWearMax,
            int wearPerFullHealth = 0, int wearLevelResistPercent = 0, IEnumerable<int>? wearRarityResistPercent = null, IEnumerable<int>? boonMinutes = null,
            int bagSlots = 0, ForgeRules? forge = null)
        {
            if (bagSlots < 0 || bagSlots > ItemValidator.MaxBagSlots) throw new ArgumentOutOfRangeException(nameof(bagSlots), bagSlots, $"Places de sacs hors de [0, {ItemValidator.MaxBagSlots}].");
            BagSlots = bagSlots;
            Forge = forge ?? ForgeRules.None;
            BoonMinutes = Frozen.List(boonMinutes ?? new[] { BoonKinds.MinMinutes, BoonKinds.MinMinutes, BoonKinds.MinMinutes }, nameof(boonMinutes));
            if (BoonMinutes.Count != 3) throw new ArgumentException("Trois durées attendues (normale, supérieure, chef-d'œuvre).", nameof(boonMinutes));
            SuperiorPercent = superiorPercent;
            MasterworkPercent = masterworkPercent;
            WearMax = wearMax;
            WearPerFullHealth = wearPerFullHealth;
            WearLevelResistPercent = wearLevelResistPercent;
            WearRarityResistPercent = Frozen.List(wearRarityResistPercent ?? new int[ItemValidator.RarityCount], nameof(wearRarityResistPercent));
            Sets = Frozen.ListOrEmpty(sets, nameof(sets));
            Properties = Frozen.ListOrEmpty(properties, nameof(properties));
            RarityRolls = Frozen.List((rarityRolls ?? Array.Empty<RarityRoll>()).OrderBy(r => (int)r.Rarity), nameof(rarityRolls));
            _sets = Sets.ToDictionary(x => x.Id, StringComparer.Ordinal);
            _properties = Properties.ToDictionary(x => x.Id, StringComparer.Ordinal);
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Places = Frozen.List(places, nameof(places));
            Slots = Frozen.List(Places.Select(p => p.Id), nameof(places));
            InventorySize = inventorySize;
            Starting = Frozen.List(starting, nameof(starting));
            Items = Frozen.List(items, nameof(items));
            Loot = Frozen.List(loot, nameof(loot));
            _items = Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
            _loot = Loot.ToDictionary(l => l.Id, StringComparer.Ordinal);
            _places = Places.ToDictionary(p => p.Id, StringComparer.Ordinal);
        }

        public bool TryGetItem(string id, out ItemDefinition item) => _items.TryGetValue(id ?? string.Empty, out item!);

        public ItemDefinition Item(string id) =>
            TryGetItem(id, out ItemDefinition item) ? item : throw new ArgumentException($"Objet « {id} » absent du catalogue.", nameof(id));

        public bool TryGetLoot(string id, out LootTable table) => _loot.TryGetValue(id ?? string.Empty, out table!);

        public bool TryGetPlace(string id, out EquipmentPlace place) => _places.TryGetValue(id ?? string.Empty, out place!);

        /// <summary>Places qui reçoivent la sorte d'objet <paramref name="kind"/>, dans l'ordre du fichier (vide si aucune).</summary>
        public IReadOnlyList<EquipmentPlace> PlacesFor(string? kind) => Places.Where(p => p.Accepts == kind).ToList();

        /// <summary>La place qui porte la garde (le bouclier), ou null.</summary>
        public EquipmentPlace? GuardPlace => Places.FirstOrDefault(p => p.Guard);

        /// <summary>Objets de départ d'un personnage de la classe <paramref name="classId"/>, dans l'ordre du fichier.</summary>
        public IEnumerable<string> StartingFor(string classId) => Starting.Where(s => s.Class is null || s.Class == classId).Select(s => s.Item);

        public bool TryGetSet(string id, out ItemSet set) => _sets.TryGetValue(id ?? string.Empty, out set!);

        public bool TryGetProperty(string id, out PropertyDefinition property) => _properties.TryGetValue(id ?? string.Empty, out property!);

        /// <summary>Sous-lot V1.3 : nombre de propriétés tirées sur un objet de cette rareté (0 si la rareté n'en tire pas).</summary>
        public int RollCount(ItemRarity rarity) => RarityRolls.FirstOrDefault(r => r.Rarity == rarity)?.Count ?? 0;

        /// <summary>
        /// Sous-lot V1.3 : l'objet tire-t-il des propriétés quand il tombe du butin ? Un équipement des places du combat, non nommé (ni pièce
        /// d'ensemble, ni objet fait à la main), d'une rareté qui en tire.
        /// </summary>
        public bool IsRollable(ItemDefinition item) =>
            item is { Type: ItemType.Equipment, Named: false, Set: null } && PlacesFor(item.Slot).FirstOrDefault() is { Group: PlaceGroup.Combat }
            && RollCount(item.Rarity) > 0;

        /// <summary>Sous-lot V1.3 : propriétés qui peuvent sortir sur cet objet (sa sorte de place), dans l'ordre du catalogue.</summary>
        public IReadOnlyList<PropertyDefinition> PropertiesFor(ItemDefinition item) =>
            item is null ? throw new ArgumentNullException(nameof(item)) : Properties.Where(p => p.FitsKind(item.Slot)).ToList();

        /// <summary>
        /// Sous-lot V1.4 : l'objet peut avoir une qualité de fabrication (supérieure, chef-d'œuvre) : un équipement des places du combat, non
        /// nommé (un objet nommé est fait à la main, il ne sort pas de la forge).
        /// </summary>
        public bool TakesQuality(ItemDefinition item) =>
            item is { Type: ItemType.Equipment, Named: false } && PlacesFor(item.Slot).FirstOrDefault() is { Group: PlaceGroup.Combat }
            || item is { Type: ItemType.Consumable, CraftQuality: true };   // concours de pâtisserie (version 8)

        /// <summary>
        /// Concours de pâtisserie (version 8) : l'objet porte la marque de son pâtissier à toute qualité (une pâtisserie de concours) ; un autre
        /// objet n'est signé que chef-d'œuvre.
        /// </summary>
        public bool SignsAlways(ItemDefinition item) => item is { Type: ItemType.Consumable, CraftQuality: true };

        /// <summary>
        /// Sous-lot V1.4 : l'objet s'use au combat : tout équipement des places du combat (nommé compris) ; ni l'Éclat du Seuil, ni l'outil de
        /// métier.
        /// </summary>
        public bool Wears(ItemDefinition item) =>
            item is { Type: ItemType.Equipment } && PlacesFor(item.Slot).FirstOrDefault() is { Group: PlaceGroup.Combat };

        /// <summary>Sous-lot V1.4 : part du bonus de base ajoutée par cette qualité, en pour cent (0 pour la qualité normale).</summary>
        public int QualityPercent(ItemQuality quality) =>
            quality == ItemQuality.Superior ? SuperiorPercent : quality == ItemQuality.Masterwork ? MasterworkPercent : 0;

        /// <summary>
        /// Sous-lot V1.4 : bonus ajouté par la qualité <paramref name="quality"/> à <paramref name="item"/> : pour chaque statistique non nulle
        /// du bonus de base, sa part <see cref="QualityPercent"/> arrondie vers le bas, au moins 1 (une qualité supérieure se voit toujours) ;
        /// rien pour une part nulle, la qualité normale ou un objet qui n'en prend pas. Borné : au plus le bonus de base lui-même
        /// (<see cref="ItemValidator.MaxQualityPercent"/>), donc compté dans <see cref="WornBound"/>.
        /// </summary>
        public GearBonus QualityBonus(ItemDefinition item, ItemQuality quality)
        {
            if (item is null) throw new ArgumentNullException(nameof(item));
            int percent = QualityPercent(quality);
            if (percent == 0 || !TakesQuality(item)) return GearBonus.None;
            var values = new int[GearBonus.Fields.Count];
            for (int i = 0; i < values.Length; i++)
                if (item.Bonus[i] > 0) values[i] = (int)Math.Max(1, checked((long)item.Bonus[i] * percent) / 100);
            return GearBonus.FromValues(values);
        }

        /// <summary>Sous-lot V1.4 : la pièce est usée à zéro : elle ne donne plus ses bonus, ses effets, ni sa part d'ensemble (sans se casser).</summary>
        public bool IsWornOut(ItemStack stack) => stack is { Wear: 0 } && TryGetItem(stack.Item, out ItemDefinition item) && Wears(item);

        /// <summary>Sous-lot V1.4 : solidité qui reste à l'instance (<see cref="WearMax"/> pour une usure pleine).</summary>
        public int WearLeft(ItemStack stack) => (stack ?? throw new ArgumentNullException(nameof(stack))).Wear is int w ? Math.Min(w, WearMax) : WearMax;

        /// <summary>
        /// Remarque de Codex sur la PR #78 : plus grande valeur que peut atteindre la statistique <paramref name="stat"/>
        /// (<see cref="GearBonus.Fields"/>) dans le bonus de l'équipement porté (<c>Inventory.Gear</c>), quoi que porte le personnage. Pour
        /// chaque place, l'objet qui y va au pire cas : son bonus de base plus ses propriétés tirées les plus fortes sur cette statistique
        /// (au plus <see cref="RollCount"/> propriétés distinctes, chacune à la borne haute de <see cref="Bounds"/>) ; plus tous les paliers de
        /// tous les ensembles. Sous-lot V1.4 : le bonus de base compte la meilleure qualité de fabrication (<see cref="QualityBonus"/> d'un
        /// chef-d'œuvre) ; l'usure ne fait que retirer des bonus. Une borne sûre (le vrai total ne la dépasse jamais) : <c>Base</c> pour les bonus de base, <c>Rolled</c> pour les
        /// propriétés tirées, <c>Sets</c> pour les ensembles. Arithmétique sur 64 bits, sans débordement pour un catalogue validé.
        /// </summary>
        public (long Base, long Rolled, long Sets) WornBound(int stat)
        {
            if (stat < 0 || stat >= GearBonus.Fields.Count) throw new ArgumentOutOfRangeException(nameof(stat));
            long sum = 0, rolledSum = 0, setSum = 0;
            foreach (EquipmentPlace place in Places)
            {
                long bestBase = 0, bestRolled = 0;
                foreach (ItemDefinition item in Items)
                {
                    if (item.Type != ItemType.Equipment || item.Slot != place.Accepts) continue;
                    // Sous-lot V1.4 : la meilleure qualité de fabrication compte dans le bonus de base (au pire cas, un chef-d'œuvre).
                    long baseValue = checked((long)item.Bonus[stat] + QualityBonus(item, ItemQuality.Masterwork)[stat]);
                    baseValue = checked(baseValue + ForgePart(item, stat));   // V3.20 : amélioration la plus haute et emplacements pleins
                    long rolled = 0;
                    if (IsRollable(item))
                        rolled = PropertiesFor(item).Where(p => p.Stat == stat).Select(p => (long)Bounds(p, item).Max)
                            .OrderByDescending(v => v).Take(RollCount(item.Rarity)).Sum();
                    if (baseValue + rolled > bestBase + bestRolled) { bestBase = baseValue; bestRolled = rolled; }
                }
                sum = checked(sum + bestBase);
                rolledSum = checked(rolledSum + bestRolled);
            }
            foreach (ItemSet set in Sets)
                foreach (SetBonus bonus in set.Bonuses)
                    setSum = checked(setSum + bonus.Bonus[stat]);
            return (sum, rolledSum, setSum);
        }

        /// <summary>
        /// Sous-lot V1.3 : bornes d'une propriété tirée sur <paramref name="item"/> : celles de la propriété au niveau requis de l'objet
        /// (min + minPerLevel × (niveau − 1), de même pour max), multipliées par l'échelle de sa rareté (pour cent, arrondi vers le bas), au
        /// moins 1. La rareté fixe le nombre et l'échelle ; le hasard ne choisit qu'à l'intérieur de ces bornes (Q30). Arithmétique vérifiée.
        /// </summary>
        public (int Min, int Max) Bounds(PropertyDefinition property, ItemDefinition item)
        {
            if (property is null) throw new ArgumentNullException(nameof(property));
            if (item is null) throw new ArgumentNullException(nameof(item));
            long scale = RarityRolls.FirstOrDefault(r => r.Rarity == item.Rarity)?.ScalePercent ?? 100;
            long steps = Math.Max(0, item.RequiredLevel - 1);
            long low = checked((property.Min + property.MinPerLevel * steps) * scale / 100);
            long high = checked((property.Max + property.MaxPerLevel * steps) * scale / 100);
            low = Math.Max(1, low);
            high = Math.Max(low, high);
            return ((int)Math.Min(low, int.MaxValue), (int)Math.Min(high, int.MaxValue));
        }

        /// <summary>
        /// Sous-lot V1.3 : validateur unique d'une instance d'objet contre le catalogue (sauvegarde relue, tirage du butin). Un objet de base
        /// (sans propriété) est toujours admis. Aux propriétés tirées : un objet qui en tire (<see cref="IsRollable"/>), quantité 1, de 1 à
        /// <see cref="RollCount"/> propriétés (le tirage en donne exactement <see cref="RollCount"/> ; relecture de la PR #78 : une instance
        /// relue après un réglage du catalogue peut en avoir perdu, voir <see cref="Settle"/>), connues, distinctes, admises pour sa sorte de
        /// place, chacune dans ses bornes (<see cref="Bounds"/>). Rend le premier motif de refus, ou null.
        /// </summary>
        public string? CheckInstance(ItemStack stack)
        {
            if (stack is null) throw new ArgumentNullException(nameof(stack));
            if (!TryGetItem(stack.Item, out ItemDefinition item)) return $"objet « {stack.Item} » absent du catalogue.";
            if (!stack.IsUnique) return null;
            // Sous-lot V1.4 : qualité de fabrication (signature d'un chef-d'œuvre) et usure, sur les objets qui en prennent.
            if (stack.Count != 1) return $"« {item.Id} » unique (propriétés tirées, qualité ou usure) : quantité 1 (il ne s'empile pas).";
            if (stack.Quality != ItemQuality.Normal && !TakesQuality(item)) return $"« {item.Id} » ne prend pas de qualité de fabrication (objet nommé, ou hors des places du combat).";
            if (stack.SignedBy != null && !SaveValidator.IsCharacterId(stack.SignedBy)) return $"signature « {stack.SignedBy} » mal formée.";
            if (stack.SignedBy != null && stack.Quality != ItemQuality.Masterwork && !SignsAlways(item))
                return $"« {item.Id} » n'est signé que chef-d'œuvre (seule une pâtisserie de concours porte la marque de son pâtissier).";
            if (stack.Wear is int wear)
            {
                if (!Wears(item)) return $"« {item.Id} » ne s'use pas (hors des places du combat).";
                if (wear >= WearMax) return $"« {item.Id} » : usure {wear}, de 0 à {WearMax - 1} (usure pleine : champ absent).";
            }
            if (CheckForged(stack, item) is string forged) return forged;
            if (!stack.IsRolled) return null;
            if (!IsRollable(item)) return $"« {item.Id} » ne tire pas de propriété (objet nommé, pièce d'ensemble, rareté ou place sans tirage).";
            int count = RollCount(item.Rarity);
            if (stack.Properties.Count > count) return $"« {item.Id} » ({RarityId(item.Rarity)}) tire au plus {count} propriété(s), {stack.Properties.Count} données.";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (RolledProperty r in stack.Properties)
            {
                if (!TryGetProperty(r.Id, out PropertyDefinition property)) return $"propriété « {r.Id} » absente du catalogue.";
                if (!seen.Add(r.Id)) return $"propriété « {r.Id} » tirée deux fois.";
                if (!property.FitsKind(item.Slot)) return $"propriété « {r.Id} » impossible sur « {item.Slot} ».";
                (int low, int high) = Bounds(property, item);
                if (r.Value < low || r.Value > high) return $"propriété « {r.Id} » : {r.Value} hors de [{low}, {high}] pour « {item.Id} ».";
            }
            return null;
        }

        /// <summary>
        /// V3.20 : accord d'une instance travaillée à la forge poussée avec le catalogue : un objet qui se forge, une amélioration jusqu'au plus
        /// haut palier, des pierres connues qui vont à sa sorte de place et pas plus que ses emplacements, une rune connue sur un objet qui en
        /// prend. Rend le premier motif de refus, ou null.
        /// </summary>
        private string? CheckForged(ItemStack stack, ItemDefinition item)
        {
            if (!stack.IsForged) return null;
            if (!Forgeable(item)) return $"« {item.Id} » ne se forge pas (hors des places du combat).";
            if (stack.Upgrade > Forge.MaxLevel) return $"« {item.Id} » : amélioration +{stack.Upgrade}, au plus +{Forge.MaxLevel}.";
            int sockets = Sockets(item, stack.Quality);
            if (stack.Gems.Count > sockets) return $"« {item.Id} » : {stack.Gems.Count} pierre(s) serties pour {sockets} emplacement(s).";
            foreach (string gem in stack.Gems)
            {
                if (!Forge.TryGetGem(gem, out GemDefinition g)) return $"pierre « {gem} » inconnue de la forge.";
                if (!g.FitsKind(item.Slot)) return $"pierre « {gem} » impossible sur « {item.Slot} ».";
            }
            if (stack.Rune is string rune)
            {
                if (!TakesRune(item)) return $"« {item.Id} » ne prend pas de rune (place sans effets).";
                if (!Forge.TryGetRune(rune, out _)) return $"rune « {rune} » inconnue de la forge.";
            }
            return null;
        }

        /// <summary>
        /// Relecture de la PR #78 : accorde une instance relue d'une sauvegarde au catalogue <b>actuel</b>, qui a pu être réglé depuis le
        /// tirage (bornes, propriétés, rareté). Règle sûre, sans exception ni partie perdue : une valeur hors des bornes actuelles est
        /// <b>ramenée dans les bornes</b> (à la borne la plus proche) ; une propriété absente du catalogue, qui ne va plus à cette sorte de
        /// place ou tirée deux fois est <b>retirée</b> ; au-delà du nombre de propriétés de la rareté, les dernières sont retirées ; un objet
        /// qui ne tire plus de propriété (devenu nommé, pièce d'ensemble, rareté sans tirage) redevient l'objet de base. Chaque changement
        /// est rendu dans <paramref name="changes"/> (compte rendu en clair, dans l'ordre des propriétés) ; vide si l'instance était déjà
        /// accordée (elle est alors rendue telle quelle). Un objet absent du catalogue ou une quantité incohérente ne se règlent pas ici
        /// (<see cref="CheckInstance"/> les refuse toujours). Une instance accordée passe <see cref="CheckInstance"/> à ces deux motifs près.
        /// </summary>
        public ItemStack Settle(ItemStack stack, out IReadOnlyList<string> changes)
        {
            if (stack is null) throw new ArgumentNullException(nameof(stack));
            changes = Array.Empty<string>();
            if (!stack.IsUnique || !TryGetItem(stack.Item, out ItemDefinition item)) return stack;
            var notes = new List<string>();
            // Sous-lot V1.4 : même règle sûre pour la qualité et l'usure : une qualité sur un objet qui n'en prend plus redevient normale ; une
            // usure sur un objet qui ne s'use plus, ou au-delà de la solidité actuelle, redevient pleine.
            if (stack.Quality != ItemQuality.Normal && !TakesQuality(item))
            {
                notes.Add($"{item.Name} : ne prend plus de qualité de fabrication, redevenu de qualité normale.");
                stack = stack.WithQuality(ItemQuality.Normal, null);
            }
            // Concours de pâtisserie : une marque de pâtissier sur un objet qui n'en porte plus est retirée (règle sûre, sans partie perdue).
            if (stack.SignedBy != null && stack.Quality != ItemQuality.Masterwork && !SignsAlways(item))
            {
                notes.Add($"{item.Name} : ne porte plus la marque de son pâtissier, marque retirée.");
                stack = stack.WithQuality(stack.Quality, null);
            }
            if (stack.Wear is int wear && (!Wears(item) || wear >= WearMax))
            {
                notes.Add(Wears(item) ? $"{item.Name} : usure {wear} ramenée à la solidité pleine ({WearMax})." : $"{item.Name} : ne s'use plus, usure retirée.");
                stack = stack.WithWear(null);
            }
            // V3.20 : même règle sûre pour la forge poussée : une amélioration au-delà du plus haut palier y est ramenée ; une pierre inconnue,
            // qui ne va plus à cette sorte de place ou au-delà des emplacements est retirée ; une rune inconnue ou sur un objet qui n'en prend
            // plus est effacée ; un objet qui ne se forge plus redevient sans travail de forge.
            if (stack.IsForged) stack = SettleForged(stack, item, notes);
            if (!stack.IsRolled)
            {
                changes = notes;
                return stack;
            }
            if (!IsRollable(item))
            {
                notes.Add($"{item.Name} : ne tire plus de propriété, {stack.Properties.Count} retirée(s).");
                changes = notes;
                return stack.WithProperties(null);
            }
            int room = RollCount(item.Rarity);
            var kept = new List<RolledProperty>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (RolledProperty r in stack.Properties)
            {
                if (!TryGetProperty(r.Id, out PropertyDefinition property)) { notes.Add($"{item.Name} : propriété « {r.Id} » retirée (absente du catalogue)."); continue; }
                if (!seen.Add(r.Id)) { notes.Add($"{item.Name} : {property.Name} retirée (tirée deux fois)."); continue; }
                if (!property.FitsKind(item.Slot)) { notes.Add($"{item.Name} : {property.Name} retirée (impossible sur « {item.Slot} »)."); continue; }
                if (kept.Count >= room) { notes.Add($"{item.Name} : {property.Name} retirée (au plus {room} propriété(s) pour sa rareté)."); continue; }
                (int low, int high) = Bounds(property, item);
                int value = Math.Min(Math.Max(r.Value, low), high);
                if (value != r.Value) notes.Add($"{item.Name} : {property.Name} ramenée de {r.Value} à {value} (bornes [{low}, {high}]).");
                kept.Add(value == r.Value ? r : new RolledProperty(r.Id, value));
            }
            if (notes.Count == 0) return stack;
            changes = notes;
            return stack.WithProperties(kept);
        }

        /// <summary>V3.20 : accord de la forge poussée d'une instance au catalogue actuel (voir <see cref="Settle"/>).</summary>
        private ItemStack SettleForged(ItemStack stack, ItemDefinition item, List<string> notes)
        {
            if (!Forgeable(item))
            {
                notes.Add($"{item.Name} : ne se forge plus, amélioration, pierres et rune retirées.");
                return stack.WithUpgrade(0).WithGems(null).WithRune(null);
            }
            if (stack.Upgrade > Forge.MaxLevel)
            {
                notes.Add($"{item.Name} : amélioration +{stack.Upgrade} ramenée à +{Forge.MaxLevel}.");
                stack = stack.WithUpgrade(Forge.MaxLevel);
            }
            int sockets = Sockets(item, stack.Quality);
            var kept = new List<string>();
            foreach (string gem in stack.Gems)
            {
                if (!Forge.TryGetGem(gem, out GemDefinition g)) notes.Add($"{item.Name} : pierre « {gem} » retirée (inconnue de la forge).");
                else if (!g.FitsKind(item.Slot)) notes.Add($"{item.Name} : pierre « {gem} » retirée (impossible sur « {item.Slot} »).");
                else if (kept.Count >= sockets) notes.Add($"{item.Name} : pierre « {gem} » retirée (au plus {sockets} emplacement(s)).");
                else kept.Add(gem);
            }
            if (kept.Count != stack.Gems.Count) stack = stack.WithGems(kept);
            if (stack.Rune is string rune && (!TakesRune(item) || !Forge.TryGetRune(rune, out _)))
            {
                notes.Add($"{item.Name} : rune « {rune} » effacée ({(TakesRune(item) ? "inconnue de la forge" : "place sans effets")}).");
                stack = stack.WithRune(null);
            }
            return stack;
        }

        /// <summary>
        /// Sous-lot V1.3 : bonus d'une instance : celui de l'objet, plus ses propriétés tirées (supposées valides). Sous-lot V1.4 : plus le bonus
        /// de sa qualité (<see cref="QualityBonus"/>) ; rien du tout pour une pièce usée à zéro (<see cref="IsWornOut"/>).
        /// </summary>
        public GearBonus BonusOf(ItemStack stack)
        {
            if (stack is null) throw new ArgumentNullException(nameof(stack));
            ItemDefinition item = Item(stack.Item);
            if (IsWornOut(stack)) return GearBonus.None;
            GearBonus bonus = item.Bonus + QualityBonus(item, stack.Quality);
            // V3.20 : amélioration et pierres serties (une pièce usée à zéro ne donne rien, elles non plus).
            if (stack.IsForged) bonus = bonus + UpgradeBonus(item, stack.Upgrade) + GemBonus(stack.Gems);
            if (!stack.IsRolled) return bonus;
            var values = new int[GearBonus.Fields.Count];
            foreach (RolledProperty r in stack.Properties)
                if (TryGetProperty(r.Id, out PropertyDefinition property)) values[property.Stat] = checked(values[property.Stat] + r.Value);
            return bonus + GearBonus.FromValues(values);
        }

        private static string RarityId(ItemRarity rarity) => ItemValidator.RarityId(rarity);
    }

    public sealed class ItemCatalogLoadResult
    {
        public ValidationReport Report { get; }
        public ItemCatalog? Catalog { get; }
        public bool IsValid => Catalog != null;

        internal ItemCatalogLoadResult(ValidationReport report, ItemCatalog? catalog)
        {
            Report = report;
            Catalog = catalog;
        }
    }

    /// <summary>
    /// Validateur unique du catalogue des objets (<c>kind: "items"</c>, sous-lot 12.3, version 3 au sous-lot V1.2) : places uniques et
    /// cohérentes, objets d'identifiant unique et de type connu (équipement : sorte de place du catalogue, niveau requis dans les niveaux des
    /// règles, bonus connus et bornés, garde d'un bouclier dans les bornes des règles, arbres de talents connus, pas de pile ; matériau et
    /// objet de soin : pile de 1 à 999, ni place ni bonus), rareté parmi les six rangs, équipement de départ qui remplit les places
    /// obligatoires, tables de butin vers des objets connus, en quantité d'au plus une pile.
    /// </summary>
    public static class ItemValidator
    {
        public const string Kind = "items";

        /// <summary>
        /// Version 1 (sous-lot 12.3) : <c>slots</c>, <c>inventorySize</c>, <c>items[]</c>, <c>loot[]</c>. Version 2 (sous-lot 12.6) : type
        /// <c>consumable</c> (objet de soin : <c>stack</c>, <c>heal</c>, <c>cooldownMs</c>). Version 3 (sous-lot V1.2) : les places deviennent des
        /// objets (<c>id</c>, <c>accepts</c>, <c>group</c>, <c>required</c>, <c>requiredBy</c>, <c>guard</c>), <c>starting[]</c> (équipement de
        /// départ), <c>guard</c> (garde d'un bouclier) et <c>fits</c> (arbres de talents) sur un équipement. Version 4 (sous-lot V1.3) :
        /// <c>effects</c> sur une place (ses objets peuvent porter des effets : armes et bijoux, puis boucliers, sans changer de version) ; <c>named</c> (objet nommé fait à la main),
        /// <c>set</c> (pièce d'un ensemble) et <c>effects</c> (texte, modificateurs, déclencheurs) sur un équipement ; <c>sets[]</c> (ensembles :
        /// bonus à 2, 4 et 6 pièces portées) et <c>properties</c> (tables des propriétés tirées : nombre et échelle par rareté, propriétés et
        /// leurs bornes par niveau). Version 5 (sous-lot V1.4) : <c>quality</c> (part du bonus de base ajoutée par la qualité supérieure et
        /// par un chef-d'œuvre, en pour cent) et <c>wear</c> (solidité d'une pièce neuve, points perdus pour des dégâts reçus égaux aux PV
        /// maximaux). Version 6 (sous-lot V1.8) : <c>wear.levelResistPercent</c> et <c>wear.rarityResistPercent</c> (résistance à l'usure par
        /// niveau requis et par rareté : réponse de Damien du 31 octobre 2026). Version 7 (sous-lot V1.8c) : type <c>boon</c> (objet de bonus :
        /// <c>stack</c>, <c>boon</c> « meal », « elixir » ou « weapon », <c>quality</c> « normal », « superior » ou « masterwork », <c>bonus</c>
        /// aux statistiques) et <c>boons</c> (durée d'un objet de bonus de chaque qualité, en minutes de jeu, de 30 à 60). Version 8 (concours de
        /// pâtisserie, décision de Damien du 15 novembre 2026) : <c>craftQuality</c> facultatif sur un objet de soin (pâtisserie de concours :
        /// elle prend une qualité de fabrication, normale, supérieure ou chef-d'œuvre, et la marque de son pâtissier). Version 9 (V3.17,
        /// collections, sacs simples de la vague 4) : <c>bagSlots</c> facultatif à la racine (places de sacs portés, de 0 à
        /// <see cref="MaxBagSlots"/> ; absent : 0) et <c>bag</c> facultatif sur un matériau à pile de 1 (places ajoutées à l'inventaire par ce
        /// sac porté, de 1 à <see cref="MaxBagPlaces"/>). Version 10 (forge poussée, V3.20, après les sacs de la version 9) : <c>forge</c>
        /// obligatoire (améliorations de +1 à +10, emplacements et pierres à sertir, runes et accords, armes légendaires ;
        /// <see cref="ForgeValidator"/>). Une version antérieure est refusée : le fichier se met à jour à la main.
        /// </summary>
        public const int CurrentSchemaVersion = 10;

        /// <summary>V3.17 (version 9) : places de sacs portés au plus, et places d'un sac au plus (sujet 35 : quatre sacs, 8 à 28 places).</summary>
        public const int MaxBagSlots = 8, MaxBagPlaces = 32;

        /// <summary>Sous-lot V1.4 : part du bonus de base ajoutée par une qualité, au plus (le bonus de qualité ne dépasse jamais le bonus de base).</summary>
        public const int MaxQualityPercent = 100;

        /// <summary>Sous-lot V1.4 : solidité d'une pièce neuve, au plus, et par défaut (catalogue construit sans la donner).</summary>
        public const int MaxWear = 1_000_000, DefaultWearMax = 100;

        /// <summary>Sous-lot V1.8 : raretés (commune à mythique) ; résistance à l'usure au plus, en pour cent (par niveau et par rareté).</summary>
        public const int RarityCount = 6, MaxWearResistPercent = 1000;

        /// <summary>Sous-lot V1.3 : ensembles, paliers d'un ensemble, propriétés qui peuvent être tirées, au plus.</summary>
        public const int MaxSets = 64, MaxSetBonuses = 3, MaxProperties = 256;

        /// <summary>Sous-lot V1.3 : pièces d'un ensemble (de 2 à 6) et paliers admis.</summary>
        public const int MinSetPieces = 2, MaxSetPieces = 6;

        private static readonly Regex SetId = new Regex(@"^set(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex PropertyIdPattern = new Regex(@"^property(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Identifiant d'ensemble valide : « set. » puis minuscules, chiffres, « _ » et « . », 190 caractères au plus (la source d'un palier y ajoute « .6 »).</summary>
        public static bool IsSetId(string? id) => id != null && id.Length <= 190 && SetId.IsMatch(id);

        /// <summary>Places au plus : vingt objets au bonus maximal restent sous <see cref="GearBonus.MaxValue"/>.</summary>
        public const int MaxSlots = 20;
        public const int MaxInventorySize = 200;
        public const int MaxItems = 4096;
        public const int MaxLootTables = 1024;
        public const int MaxDrops = 16;
        public const int MaxStack = 999;
        public const int MaxStarting = 32;
        public const int MaxFits = 8;

        /// <summary>Sous-lot 12.6 : plus grand soin d'un objet, plus longue recharge (une heure), durée du tick des données (multiple obligé).</summary>
        public const long MaxHeal = 1_000_000, MaxCooldownMs = 3_600_000, TickMs = 50;

        /// <summary>Plus grand bonus d'un objet : <see cref="MaxSlots"/> objets portés restent sous <see cref="GearBonus.MaxValue"/>.</summary>
        public const int MaxItemBonus = 50_000;

        // Revue Codex de la PR #44 : tables globales réellement non modifiables (une table partagée modifiée changerait toutes les validations
        // suivantes du processus).
        public static IReadOnlyDictionary<string, ItemRarity> Rarities { get; } = new ReadOnlyDictionary<string, ItemRarity>(new Dictionary<string, ItemRarity>(StringComparer.Ordinal)
        {
            ["common"] = ItemRarity.Common,
            ["rare"] = ItemRarity.Rare,
            ["very_rare"] = ItemRarity.VeryRare,
            ["epic"] = ItemRarity.Epic,
            ["legendary"] = ItemRarity.Legendary,
            ["mythic"] = ItemRarity.Mythic,
        });

        public static IReadOnlyDictionary<string, ItemType> Types { get; } = new ReadOnlyDictionary<string, ItemType>(new Dictionary<string, ItemType>(StringComparer.Ordinal)
        {
            ["equipment"] = ItemType.Equipment,
            ["material"] = ItemType.Material,
            ["consumable"] = ItemType.Consumable,
            ["boon"] = ItemType.Boon,   // sous-lot V1.8c (version 7)
        });

        /// <summary>Sous-lot V1.8c : qualités d'un objet de bonus (elles fixent sa durée).</summary>
        public static IReadOnlyDictionary<string, ItemQuality> BoonQualities { get; } = new ReadOnlyDictionary<string, ItemQuality>(new Dictionary<string, ItemQuality>(StringComparer.Ordinal)
        {
            ["normal"] = ItemQuality.Normal,
            ["superior"] = ItemQuality.Superior,
            ["masterwork"] = ItemQuality.Masterwork,
        });

        /// <summary>Sous-lot V1.2 : groupes des places.</summary>
        public static IReadOnlyDictionary<string, PlaceGroup> Groups { get; } = new ReadOnlyDictionary<string, PlaceGroup>(new Dictionary<string, PlaceGroup>(StringComparer.Ordinal)
        {
            ["combat"] = PlaceGroup.Combat,
            ["shard"] = PlaceGroup.Shard,
            ["tool"] = PlaceGroup.Tool,
        });

        public static string RarityId(ItemRarity rarity) => Rarities.First(r => r.Value == rarity).Key;

        private static readonly Regex ItemId = new Regex(@"^item(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex LootId = new Regex(@"^loot(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex SlotId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex IconName = new Regex(@"^[a-z0-9_]+\z", RegexOptions.CultureInvariant);

        public static bool IsItemId(string? id) => id != null && id.Length <= 200 && ItemId.IsMatch(id);

        public static bool IsSlotId(string? id) => id != null && id.Length <= 64 && SlotId.IsMatch(id);

        /// <summary>Le champ est-il renseigné dans l'objet (indépendamment du lecteur JSON) ?</summary>
        private static bool IsSet(ItemData item, string field) => field switch
        {
            "slot" => item.Slot != null,
            "requiredLevel" => item.RequiredLevel != null,
            "bonus" => item.Bonus != null,
            "guard" => item.Guard != null,
            "fits" => item.Fits != null,
            "stack" => item.Stack != null,
            "bag" => item.Bag != null,   // V3.17 (version 9)
            "heal" => item.Heal != null,
            "cooldownMs" => item.CooldownMs != null,
            "named" => item.Named != null,
            "set" => item.Set != null,
            "effects" => item.Effects != null,
            "boon" => item.Boon != null,
            "quality" => item.Quality != null,
            "craftQuality" => item.CraftQuality != null,
            _ => false,
        };

        private static readonly string[] EquipmentFields = { "slot", "requiredLevel", "bonus", "guard", "fits", "named", "set", "effects" };
        private static readonly string[] MaterialFields = { "stack", "bag" };   // bag : version 9 (V3.17, sacs)
        private static readonly string[] ConsumableFields = { "stack", "heal", "cooldownMs", "craftQuality" };   // craftQuality : version 8
        private static readonly string[] BoonFields = { "stack", "boon", "quality", "bonus" };   // sous-lot V1.8c

        public static ItemCatalogLoadResult Validate(ItemCatalogDocument document, GameData data, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (data is null) throw new ArgumentNullException(nameof(data));
            report ??= new ValidationReport();
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, CurrentSchemaVersion, report))
                return new ItemCatalogLoadResult(report, null);
            ItemCatalogData? d = document.Data;
            if (d is null)
            {
                Missing(report, "$.data", "places, taille de l'inventaire, équipement de départ, objets, butin");
                return new ItemCatalogLoadResult(report, null);
            }

            var places = new List<EquipmentPlace>();
            if (d.Slots is null) Missing(report, "$.data.slots", "places d'équipement");
            else
            {
                if (d.Slots.Count < 1 || d.Slots.Count > MaxSlots)
                    report.Add("$.data.slots", ValidationCode.OutOfRange, $"{d.Slots.Count} places, de 1 à {MaxSlots} attendues.");
                for (int i = 0; i < d.Slots.Count; i++)
                {
                    string path = $"$.data.slots[{i}]";
                    if (d.Slots[i] is not SlotData slot) { Missing(report, path, "place d'équipement"); continue; }
                    if (CheckPlace(slot, path, places, data, report) is { } place) places.Add(place);
                }
                if (places.Count(p => p.Guard) > 1)
                    report.Add("$.data.slots", ValidationCode.InvalidValue, "une seule place porte la garde (le bouclier).");
            }
            if (d.InventorySize is null) Missing(report, "$.data.inventorySize", "nombre de places de l'inventaire");
            else if (d.InventorySize < 1 || d.InventorySize > MaxInventorySize)
                report.Add("$.data.inventorySize", ValidationCode.OutOfRange, $"inventaire hors de [1, {MaxInventorySize}] places.");
            // V3.17 (version 9) : places de sacs portés (facultatif : aucune) ; le plein (inventaire et sacs les plus grands) tient sous la borne.
            int bagSlots = d.BagSlots ?? 0;
            if (bagSlots < 0 || bagSlots > MaxBagSlots) report.Add("$.data.bagSlots", ValidationCode.OutOfRange, $"places de sacs hors de [0, {MaxBagSlots}].");

            int maxLevel = data.Rules.Progression.MaxLevel;
            var trees = new HashSet<string>(data.Classes.SelectMany(c => c.Definition.Trees).Select(t => t.Id), StringComparer.Ordinal);
            var items = new List<ItemDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (d.Items is null) Missing(report, "$.data.items", "objets du catalogue");
            else
            {
                if (d.Items.Count > MaxItems) report.Add("$.data.items", ValidationCode.LimitExceeded, $"{d.Items.Count} objets, au plus {MaxItems}.");
                for (int i = 0; i < d.Items.Count; i++)
                {
                    string path = $"$.data.items[{i}]";
                    if (d.Items[i] is not ItemData item) { Missing(report, path, "objet"); continue; }
                    if (CheckItem(item, path, places, maxLevel, trees, data.Rules.Combat, ids, report) is { } definition) items.Add(definition);
                }
            }
            Dictionary<string, ItemDefinition> byId = items.ToDictionary(x => x.Id, StringComparer.Ordinal);

            var starting = new List<StartingItem>();
            if (d.Starting is null) Missing(report, "$.data.starting", "équipement de départ, éventuellement vide");
            else CheckStarting(d.Starting, places, byId, ids, data, starting, report);

            var loot = new List<LootTable>();
            if (d.Loot is null) Missing(report, "$.data.loot", "tables de butin, éventuellement vide");
            else
            {
                if (d.Loot.Count > MaxLootTables) report.Add("$.data.loot", ValidationCode.LimitExceeded, $"{d.Loot.Count} tables, au plus {MaxLootTables}.");
                var tables = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < d.Loot.Count; i++)
                {
                    string path = $"$.data.loot[{i}]";
                    if (d.Loot[i] is not LootTableData table) { Missing(report, path, "table de butin"); continue; }
                    if (CheckLoot(table, path, byId, ids, tables, report) is { } checkedTable) loot.Add(checkedTable);
                }
            }
            // Sous-lot V1.3 : ensembles, puis tables des propriétés tirées.
            var sets = new List<ItemSet>();
            if (d.Sets is null) Missing(report, "$.data.sets", "ensembles, éventuellement vide");
            else CheckSets(d.Sets, d.Items, items, data.Rules.Combat, sets, report);
            var properties = new List<PropertyDefinition>();
            var rolls = new List<RarityRoll>();
            if (d.Properties is null) Missing(report, "$.data.properties", "tables des propriétés tirées : rarities, list");
            else CheckProperties(d.Properties, places, maxLevel, properties, rolls, report);
            // Sous-lot V1.4 : qualité de fabrication et usure.
            int superior = 0, masterwork = 0, wearMax = DefaultWearMax, perFullHealth = 0, levelResist = 0;
            var rarityResist = new int[RarityCount];
            if (d.Quality is null) Missing(report, "$.data.quality", "bonus des qualités : superior, masterwork (pour cent)");
            else
            {
                if (d.Quality.Superior is null) Missing(report, "$.data.quality.superior", "part du bonus de base ajoutée, en pour cent");
                else if (d.Quality.Superior < 0 || d.Quality.Superior > MaxQualityPercent)
                    report.Add("$.data.quality.superior", ValidationCode.OutOfRange, $"part hors de [0, {MaxQualityPercent}] %.");
                else superior = d.Quality.Superior.Value;
                if (d.Quality.Masterwork is null) Missing(report, "$.data.quality.masterwork", "part du bonus de base ajoutée, en pour cent");
                else if (d.Quality.Masterwork < 0 || d.Quality.Masterwork > MaxQualityPercent)
                    report.Add("$.data.quality.masterwork", ValidationCode.OutOfRange, $"part hors de [0, {MaxQualityPercent}] %.");
                else if (d.Quality.Masterwork < superior)
                    report.Add("$.data.quality.masterwork", ValidationCode.InvalidValue, "un chef-d'œuvre donne au moins le bonus de la qualité supérieure.");
                else masterwork = d.Quality.Masterwork.Value;
            }
            if (d.Wear is null) Missing(report, "$.data.wear", "usure : max, perFullHealth");
            else
            {
                if (d.Wear.Max is null) Missing(report, "$.data.wear.max", "solidité d'une pièce neuve");
                else if (d.Wear.Max < 1 || d.Wear.Max > MaxWear) report.Add("$.data.wear.max", ValidationCode.OutOfRange, $"solidité hors de [1, {MaxWear}].");
                else wearMax = d.Wear.Max.Value;
                if (d.Wear.PerFullHealth is null) Missing(report, "$.data.wear.perFullHealth", "points perdus pour des dégâts égaux aux PV maximaux");
                else if (d.Wear.PerFullHealth < 0 || d.Wear.PerFullHealth > wearMax)
                    report.Add("$.data.wear.perFullHealth", ValidationCode.OutOfRange, $"perte hors de [0, {wearMax}] (la solidité).");
                else perFullHealth = d.Wear.PerFullHealth.Value;
                // Sous-lot V1.8 (version 6) : résistance à l'usure par niveau et par rareté.
                if (d.Wear.LevelResistPercent is null) Missing(report, "$.data.wear.levelResistPercent", "résistance par niveau, en pour cent");
                else if (d.Wear.LevelResistPercent < 0 || d.Wear.LevelResistPercent > 100)
                    report.Add("$.data.wear.levelResistPercent", ValidationCode.OutOfRange, "résistance par niveau hors de [0, 100] %.");
                else levelResist = d.Wear.LevelResistPercent.Value;
                if (d.Wear.RarityResistPercent is null) Missing(report, "$.data.wear.rarityResistPercent", "résistance de chaque rareté, six valeurs");
                // Relecture de la PR #83 (M5) : le nombre de valeurs est contrôlé ici aussi (un document construit hors du lecteur JSON).
                else if (d.Wear.RarityResistPercent.Count != RarityCount)
                    report.Add("$.data.wear.rarityResistPercent", ValidationCode.InvalidValue,
                        $"{d.Wear.RarityResistPercent.Count} valeurs, {RarityCount} attendues (commune à mythique).");
                else
                    for (int i = 0; i < d.Wear.RarityResistPercent.Count && i < RarityCount; i++)
                    {
                        string path = $"$.data.wear.rarityResistPercent[{i}]";
                        if (d.Wear.RarityResistPercent[i] is not int v) Missing(report, path, "pour cent");
                        else if (v < 0 || v > MaxWearResistPercent) report.Add(path, ValidationCode.OutOfRange, $"résistance hors de [0, {MaxWearResistPercent}] %.");
                        else if (i > 0 && d.Wear.RarityResistPercent[i - 1] is int before && v < before)
                            report.Add(path, ValidationCode.InvalidValue, "une rareté plus haute ne s'use pas plus vite.");
                        else rarityResist[i] = v;
                    }
            }
            // Sous-lot V1.8c (version 7) : durée des objets de bonus selon leur qualité.
            int[] boonMinutes = { BoonKinds.MinMinutes, BoonKinds.MinMinutes, BoonKinds.MinMinutes };
            if (d.Boons is null) Missing(report, "$.data.boons", "durée des objets de bonus : normalMinutes, superiorMinutes, masterworkMinutes");
            else
            {
                (int? value, string field)[] durations = { (d.Boons.NormalMinutes, "normalMinutes"), (d.Boons.SuperiorMinutes, "superiorMinutes"), (d.Boons.MasterworkMinutes, "masterworkMinutes") };
                for (int q = 0; q < durations.Length; q++)
                {
                    string path = "$.data.boons." + durations[q].field;
                    if (durations[q].value is not int minutes) Missing(report, path, "minutes de jeu");
                    else if (minutes < BoonKinds.MinMinutes || minutes > BoonKinds.MaxMinutes)
                        report.Add(path, ValidationCode.OutOfRange, $"durée hors de [{BoonKinds.MinMinutes}, {BoonKinds.MaxMinutes}] minutes de jeu.");
                    else if (q > 0 && durations[q - 1].value is int shorter && minutes < shorter)
                        report.Add(path, ValidationCode.InvalidValue, "une qualité plus haute ne dure pas moins longtemps.");
                    else boonMinutes[q] = minutes;
                }
            }
            // V3.20 (version 9) : forge poussée (améliorations, pierres, runes, armes légendaires).
            ForgeRules? forge = ForgeValidator.Validate(d.Forge, byId, places, sets.Select(x => x.Id).ToList(), data, report);
            if (!report.IsValid || document.ContentVersion is null) return new ItemCatalogLoadResult(report, null);
            int biggest = items.Count == 0 ? 0 : items.Max(x => x.Bag);
            if (d.InventorySize!.Value + (long)bagSlots * biggest > MaxInventorySize)
            {
                report.Add("$.data.bagSlots", ValidationCode.OutOfRange, $"inventaire et sacs pleins au-delà de {MaxInventorySize} places.");
                return new ItemCatalogLoadResult(report, null);
            }
            var catalog = new ItemCatalog(document.SchemaVersion!.Value, document.ContentVersion, places, d.InventorySize!.Value, starting, items, loot, sets,
                properties, rolls, superior, masterwork, wearMax, perFullHealth, levelResist, rarityResist, boonMinutes, bagSlots, forge);
            // Chaque objet qui tire des propriétés en a assez de possibles pour sa sorte de place.
            for (int i = 0; i < d.Items!.Count; i++)
                if (d.Items[i] is { Id: string id } && catalog.TryGetItem(id, out ItemDefinition item) && catalog.IsRollable(item)
                    && catalog.PropertiesFor(item).Count < catalog.RollCount(item.Rarity))
                    report.Add($"$.data.items[{i}].rarity", ValidationCode.InvalidValue,
                        $"« {id} » tire {catalog.RollCount(item.Rarity)} propriété(s), {catalog.PropertiesFor(item).Count} possible(s) pour « {item.Slot} ».");
            // Remarque de Codex sur la PR #78 : le pire cumul de l'équipement porté (bonus de base, propriétés tirées, ensembles) reste dans la
            // limite du combat (CombatSetup.Validate : chaque bonus d'équipement de 0 à GearBonus.MaxValue), sinon le personnage qui le porte
            // ne pourrait plus entrer dans un combat.
            // Sous-lot V1.8c : les trois places de bonus s'y ajoutent (l'objet de bonus le plus fort de chaque place).
            for (int stat = 0; stat < GearBonus.Fields.Count; stat++)
            {
                (long baseBound, long rolledBound, long setBound) = catalog.WornBound(stat);
                long boonBound = catalog.BoonBound(stat);
                long total = checked(baseBound + rolledBound + setBound + boonBound);
                if (total <= GearBonus.MaxValue) continue;
                long forgeBound = catalog.ForgeBound(stat);
                string where = forgeBound > 0 && forgeBound * 2 >= baseBound && forgeBound >= rolledBound && forgeBound >= setBound && forgeBound >= boonBound
                    ? ForgeBoundPath(d, catalog, stat)
                    : boonBound >= baseBound && boonBound >= rolledBound && boonBound >= setBound ? BoonBoundPath(d, catalog, stat)
                    : WornBoundPath(d, catalog, stat, rolledBound, setBound);
                report.Add(where, ValidationCode.LimitExceeded,
                    $"pire cumul de « {GearBonus.Fields[stat]} » sur l'équipement porté : {total} (objets {baseBound}, dont forge poussée {forgeBound}, propriétés tirées {rolledBound}, " +
                    $"ensembles {setBound}, bonus actifs {boonBound}), au plus {GearBonus.MaxValue} (limite du combat).");
            }
            return report.IsValid ? new ItemCatalogLoadResult(report, catalog) : new ItemCatalogLoadResult(report, null);
        }

        /// <summary>
        /// V3.20 : chemin d'un pire cumul dominé par la forge poussée : la pierre au plus fort bonus sur cette statistique
        /// (<c>forge.gems[k].bonus.&lt;stat&gt;</c>), sinon le dernier palier d'amélioration (<c>forge.upgrade.levels[n].gainPercent</c>).
        /// </summary>
        private static string ForgeBoundPath(ItemCatalogData d, ItemCatalog catalog, int stat)
        {
            int strongest = -1, value = 0;
            for (int k = 0; d.Forge?.Gems != null && k < d.Forge.Gems.Count; k++)
                if (d.Forge.Gems[k]?.Item is string id && catalog.Forge.TryGetGem(id, out GemDefinition gem) && gem.Bonus[stat] > value) { value = gem.Bonus[stat]; strongest = k; }
            if (strongest >= 0) return $"$.data.forge.gems[{strongest}].bonus.{GearBonus.Fields[stat]}";
            return catalog.Forge.MaxLevel > 0 ? $"$.data.forge.upgrade.levels[{catalog.Forge.MaxLevel - 1}].gainPercent" : "$.data.forge";
        }

        /// <summary>Sous-lot V1.8c : chemin d'un pire cumul dominé par les bonus actifs : l'objet de bonus au plus fort bonus sur cette statistique.</summary>
        private static string BoonBoundPath(ItemCatalogData d, ItemCatalog catalog, int stat)
        {
            int strongest = -1, value = -1;
            for (int i = 0; d.Items != null && i < d.Items.Count; i++)
                if (d.Items[i]?.Id is string id && catalog.TryGetItem(id, out ItemDefinition item) && item.Boon != null && item.Bonus[stat] > value)
                { value = item.Bonus[stat]; strongest = i; }
            return strongest >= 0 ? $"$.data.items[{strongest}].bonus.{GearBonus.Fields[stat]}" : "$.data.items";
        }

        /// <summary>
        /// Remarque de Codex sur la PR #78 : chemin d'un pire cumul trop fort, vers sa plus grande cause : la propriété tirée la plus forte sur
        /// cette statistique (<c>properties.list[k].max</c>) si les propriétés tirées dominent, sinon le palier d'ensemble le plus fort si les
        /// ensembles dominent, sinon l'objet au plus fort bonus de base (<c>items[i].bonus.&lt;stat&gt;</c>).
        /// </summary>
        private static string WornBoundPath(ItemCatalogData d, ItemCatalog catalog, int stat, long rolled, long sets)
        {
            string field = GearBonus.Fields[stat];
            (long baseBound, _, _) = catalog.WornBound(stat);
            if (rolled >= baseBound && rolled >= sets && rolled > 0)
            {
                int best = -1;
                long top = -1;
                for (int k = 0; k < catalog.Properties.Count; k++)
                {
                    PropertyDefinition p = catalog.Properties[k];
                    if (p.Stat != stat) continue;
                    foreach (ItemDefinition item in catalog.Items)
                        if (catalog.IsRollable(item) && p.FitsKind(item.Slot) && catalog.Bounds(p, item).Max > top) { top = catalog.Bounds(p, item).Max; best = k; }
                }
                if (best >= 0)
                    for (int k = 0; d.Properties?.List != null && k < d.Properties.List.Count; k++)
                        if (d.Properties.List[k]?.Id == catalog.Properties[best].Id) return $"$.data.properties.list[{k}].max";
            }
            if (sets >= baseBound && sets > 0)
                for (int s = 0; d.Sets != null && s < d.Sets.Count; s++)
                    if (d.Sets[s]?.Id is string id && catalog.TryGetSet(id, out ItemSet set))
                        for (int b = 0; b < set.Bonuses.Count; b++)
                            if (set.Bonuses[b].Bonus[stat] > 0 && set.Bonuses[b].Bonus[stat] == catalog.Sets.SelectMany(x => x.Bonuses).Max(x => x.Bonus[stat]))
                                return $"$.data.sets[{s}].bonuses[{b}].bonus.{field}";
            int strongest = -1, value = -1;
            for (int i = 0; d.Items != null && i < d.Items.Count; i++)
                if (d.Items[i]?.Id is string id && catalog.TryGetItem(id, out ItemDefinition item) && item.Bonus[stat] > value)
                { value = item.Bonus[stat]; strongest = i; }
            return strongest >= 0 ? $"$.data.items[{strongest}].bonus.{field}" : "$.data.items";
        }

        /// <summary>
        /// Sous-lot V1.3 : ensembles. Identifiant « set.… » unique, nom, de 2 à 6 pièces (les objets qui le citent, tous nommés), 1 à 3 paliers
        /// à 2, 4 ou 6 pièces, croissants et au plus le nombre de pièces, chacun avec son texte et un bonus aux statistiques ou des effets
        /// (bornés par <c>combat.equipment</c>, <see cref="EquipmentEffect.Check"/>). Un objet qui cite un ensemble inconnu est refusé.
        /// </summary>
        private static void CheckSets(List<SetData?> list, List<ItemData?>? rawItems, List<ItemDefinition> items, CombatRules rules, List<ItemSet> sets,
            ValidationReport report)
        {
            if (list.Count > MaxSets) report.Add("$.data.sets", ValidationCode.LimitExceeded, $"{list.Count} ensembles, au plus {MaxSets}.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                string path = $"$.data.sets[{i}]";
                if (list[i] is not SetData set) { Missing(report, path, "ensemble"); continue; }
                bool ok = true;
                if (set.Id is null) { Missing(report, path + ".id", "identifiant « set.… »"); ok = false; }
                else if (!IsSetId(set.Id)) { report.Add(path + ".id", ValidationCode.InvalidValue, "identifiant invalide : « set. » puis minuscules, chiffres, « _ » et « . »."); ok = false; }
                else if (!ids.Add(set.Id)) { report.Add(path + ".id", ValidationCode.DuplicateId, $"ensemble « {set.Id} » déjà décrit plus haut."); ok = false; }
                if (string.IsNullOrWhiteSpace(set.Name)) { Missing(report, path + ".name", "nom affiché"); ok = false; }
                var pieces = set.Id is null ? new List<string>() : items.Where(x => x.Set == set.Id).Select(x => x.Id).ToList();
                if (set.Id != null && (pieces.Count < MinSetPieces || pieces.Count > MaxSetPieces))
                {
                    report.Add(path + ".id", ValidationCode.InvalidValue, $"« {set.Id} » a {pieces.Count} pièce(s) : de {MinSetPieces} à {MaxSetPieces}.");
                    ok = false;
                }
                var bonuses = new List<SetBonus>();
                if (set.Bonuses is null) { Missing(report, path + ".bonuses", "paliers à 2, 4 ou 6 pièces"); ok = false; }
                else
                {
                    if (set.Bonuses.Count < 1 || set.Bonuses.Count > MaxSetBonuses)
                    { report.Add(path + ".bonuses", ValidationCode.OutOfRange, $"{set.Bonuses.Count} paliers, de 1 à {MaxSetBonuses}."); ok = false; }
                    int last = 0;
                    for (int k = 0; k < set.Bonuses.Count; k++)
                    {
                        string bp = $"{path}.bonuses[{k}]";
                        if (set.Bonuses[k] is not SetBonusData b) { Missing(report, bp, "palier"); ok = false; continue; }
                        if (b.Pieces is null) { Missing(report, bp + ".pieces", "nombre de pièces : 2, 4 ou 6"); ok = false; continue; }
                        int n = b.Pieces.Value;
                        if (n != 2 && n != 4 && n != 6) { report.Add(bp + ".pieces", ValidationCode.InvalidValue, "palier à 2, 4 ou 6 pièces."); ok = false; }
                        else if (n <= last) { report.Add(bp + ".pieces", ValidationCode.InvalidValue, "paliers dans l'ordre croissant, chacun une fois."); ok = false; }
                        else if (set.Id != null && n > pieces.Count) { report.Add(bp + ".pieces", ValidationCode.OutOfRange, $"palier à {n} pièces pour {pieces.Count} pièce(s)."); ok = false; }
                        last = Math.Max(last, n);
                        if (string.IsNullOrWhiteSpace(b.Text)) { Missing(report, bp + ".text", "texte montré au joueur"); ok = false; }
                        int[] values = CheckBonusMap(b.Bonus ?? new List<KeyValuePair<string, int?>>(), bp + ".bonus", report, ref ok);
                        EquipmentEffect? effect = null;
                        if (b.Effects is { } e)
                        {
                            int before = report.Errors.Count;
                            EquipmentEffectShape.Check(e, bp + ".effects", withId: false, report);
                            if (report.Errors.Count == before && set.Id != null)
                            {
                                effect = EquipmentEffectShape.Build(e, set.Id + "." + n.ToString(System.Globalization.CultureInfo.InvariantCulture));
                                if (!EquipmentEffectShape.Report(effect.Check(rules, bp + ".effects"), report)) ok = false;
                            }
                            else ok = false;
                        }
                        if (b.Bonus is null && b.Effects is null) { Missing(report, bp + ".bonus", "bonus aux statistiques ou effets"); ok = false; }
                        if (ok) bonuses.Add(new SetBonus(n, b.Text!, GearBonus.FromValues(values), effect));
                    }
                }
                if (ok) sets.Add(new ItemSet(set.Id!, set.Name!, pieces, bonuses));
            }
            // Un objet qui cite un ensemble inconnu.
            if (rawItems != null)
                for (int i = 0; i < rawItems.Count; i++)
                    if (rawItems[i] is { Set: string setId } && IsSetId(setId) && !ids.Contains(setId))
                        report.Add($"$.data.items[{i}].set", ValidationCode.UnknownReference, $"ensemble inconnu « {setId} ».");
        }

        /// <summary>
        /// Sous-lot V1.3 : tables des propriétés tirées. Chaque rareté une fois (nombre de 0 à <see cref="SaveValidator.MaxProperties"/>, échelle de
        /// 1 à 1 000 %) ; chaque propriété : identifiant « property.… » unique, nom, statistique du bonus d'équipement, bornes au niveau 1
        /// (1 ≤ min ≤ max) et par niveau (0 ≤ minPerLevel ≤ maxPerLevel), sortes de place du combat ; au niveau maximal et à la plus grande
        /// échelle, la borne haute reste sous <see cref="SaveValidator.MaxPropertyValue"/>.
        /// </summary>
        private static void CheckProperties(PropertyTablesData t, List<EquipmentPlace> places, int maxLevel, List<PropertyDefinition> properties,
            List<RarityRoll> rolls, ValidationReport report)
        {
            const string path = "$.data.properties";
            int maxScale = 100;
            if (t.Rarities is null) Missing(report, path + ".rarities", "nombre de propriétés par rareté");
            else
            {
                for (int i = 0; i < t.Rarities.Count; i++)
                {
                    string rp = $"{path}.rarities[{i}]";
                    if (t.Rarities[i] is not RarityRollData r) { Missing(report, rp, "rareté"); continue; }
                    bool ok = true;
                    ItemRarity rarity = default;
                    if (r.Rarity is null) { Missing(report, rp + ".rarity", string.Join(", ", Rarities.Keys)); ok = false; }
                    else if (!Rarities.TryGetValue(r.Rarity, out rarity)) { report.Add(rp + ".rarity", ValidationCode.UnknownReference, $"rareté inconnue « {r.Rarity} »."); ok = false; }
                    else if (rolls.Any(x => x.Rarity == rarity)) { report.Add(rp + ".rarity", ValidationCode.DuplicateId, $"rareté « {r.Rarity} » déjà donnée."); ok = false; }
                    if (r.Count is null) { Missing(report, rp + ".count", "nombre de propriétés tirées"); ok = false; }
                    else if (r.Count < 0 || r.Count > SaveValidator.MaxProperties) { report.Add(rp + ".count", ValidationCode.OutOfRange, $"nombre hors de [0, {SaveValidator.MaxProperties}]."); ok = false; }
                    if (r.ScalePercent is null) { Missing(report, rp + ".scalePercent", "échelle des bornes, en pour cent"); ok = false; }
                    else if (r.ScalePercent < 1 || r.ScalePercent > 1000) { report.Add(rp + ".scalePercent", ValidationCode.OutOfRange, "échelle hors de [1, 1000] %."); ok = false; }
                    if (ok)
                    {
                        rolls.Add(new RarityRoll(rarity, r.Count!.Value, r.ScalePercent!.Value));
                        maxScale = Math.Max(maxScale, r.ScalePercent.Value);
                    }
                }
                foreach (KeyValuePair<string, ItemRarity> rarity in Rarities)
                    if (report.IsValid && !rolls.Any(x => x.Rarity == rarity.Value))
                        report.Add(path + ".rarities", ValidationCode.MissingField, $"rareté « {rarity.Key} » absente (chaque rareté une fois).");
            }
            if (t.List is null) { Missing(report, path + ".list", "propriétés qui peuvent être tirées"); return; }
            if (t.List.Count > MaxProperties) report.Add(path + ".list", ValidationCode.LimitExceeded, $"{t.List.Count} propriétés, au plus {MaxProperties}.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var kinds = new HashSet<string>(places.Where(p => p.Group == PlaceGroup.Combat).Select(p => p.Accepts), StringComparer.Ordinal);
            for (int i = 0; i < t.List.Count; i++)
            {
                string pp = $"{path}.list[{i}]";
                if (t.List[i] is not PropertyData d) { Missing(report, pp, "propriété"); continue; }
                bool ok = true;
                if (d.Id is null) { Missing(report, pp + ".id", "identifiant « property.… »"); ok = false; }
                else if (d.Id.Length > 200 || !PropertyIdPattern.IsMatch(d.Id)) { report.Add(pp + ".id", ValidationCode.InvalidValue, "identifiant invalide : « property. » puis minuscules, chiffres, « _ » et « . »."); ok = false; }
                else if (!ids.Add(d.Id)) { report.Add(pp + ".id", ValidationCode.DuplicateId, $"propriété « {d.Id} » déjà décrite plus haut."); ok = false; }
                if (string.IsNullOrWhiteSpace(d.Name)) { Missing(report, pp + ".name", "nom affiché"); ok = false; }
                int stat = -1;
                if (d.Stat is null) { Missing(report, pp + ".stat", string.Join(", ", GearBonus.Fields)); ok = false; }
                else if ((stat = GearBonus.FieldIndex(d.Stat)) < 0) { report.Add(pp + ".stat", ValidationCode.UnknownReference, $"statistique inconnue « {d.Stat} » ; possibles : {string.Join(", ", GearBonus.Fields)}."); ok = false; }
                if (d.Min is null) { Missing(report, pp + ".min", "borne basse au niveau 1"); ok = false; }
                if (d.Max is null) { Missing(report, pp + ".max", "borne haute au niveau 1"); ok = false; }
                if (d.MinPerLevel is null) { Missing(report, pp + ".minPerLevel", "hausse de la borne basse par niveau"); ok = false; }
                if (d.MaxPerLevel is null) { Missing(report, pp + ".maxPerLevel", "hausse de la borne haute par niveau"); ok = false; }
                if (ok)
                {
                    if (d.Min < 1 || d.Max < d.Min) { report.Add(pp + ".max", ValidationCode.OutOfRange, "bornes au niveau 1 : 1 ≤ min ≤ max."); ok = false; }
                    if (d.MinPerLevel < 0 || d.MaxPerLevel < d.MinPerLevel) { report.Add(pp + ".maxPerLevel", ValidationCode.OutOfRange, "hausses par niveau : 0 ≤ minPerLevel ≤ maxPerLevel."); ok = false; }
                    long top = ((long)d.Max!.Value + (long)d.MaxPerLevel!.Value * Math.Max(0, maxLevel - 1)) * maxScale / 100;
                    if (ok && top > SaveValidator.MaxPropertyValue)
                    { report.Add(pp + ".max", ValidationCode.OutOfRange, $"borne haute {top} au niveau {maxLevel} (échelle {maxScale} %), au plus {SaveValidator.MaxPropertyValue}."); ok = false; }
                }
                var slots = new List<string>();
                if (d.Slots != null)
                    for (int k = 0; k < d.Slots.Count; k++)
                    {
                        string sp = $"{pp}.slots[{k}]";
                        if (d.Slots[k] is not string kind) { Missing(report, sp, "sorte de place"); ok = false; }
                        else if (!kinds.Contains(kind)) { report.Add(sp, ValidationCode.UnknownReference, $"sorte de place du combat inconnue « {kind} »."); ok = false; }
                        else if (slots.Contains(kind)) { report.Add(sp, ValidationCode.DuplicateId, $"sorte « {kind} » déjà donnée."); ok = false; }
                        else slots.Add(kind);
                    }
                if (ok) properties.Add(new PropertyDefinition(d.Id!, d.Name!, stat, d.Min!.Value, d.Max!.Value, d.MinPerLevel!.Value, d.MaxPerLevel!.Value, slots));
            }
        }

        /// <summary>Bonus aux statistiques par identifiant (objet, palier d'ensemble) : champs connus, une fois chacun, de 0 à <see cref="MaxItemBonus"/>.</summary>
        internal static int[] CheckBonusMap(List<KeyValuePair<string, int?>> bonus, string path, ValidationReport report, ref bool ok)
        {
            var values = new int[GearBonus.Fields.Count];
            var seenBonus = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int?> entry in bonus)
            {
                string bonusPath = $"{path}.{entry.Key}";
                int field = GearBonus.FieldIndex(entry.Key);
                if (field < 0)
                {
                    report.Add(bonusPath, ValidationCode.UnknownReference, $"bonus inconnu « {entry.Key} » ; bonus possibles : {string.Join(", ", GearBonus.Fields)}.");
                    ok = false;
                }
                else if (!seenBonus.Add(entry.Key)) { report.Add(bonusPath, ValidationCode.DuplicateId, $"bonus « {entry.Key} » donné deux fois."); ok = false; }
                else if (entry.Value is not int value) { Missing(report, bonusPath, "entier"); ok = false; }
                else if (value < 0 || value > MaxItemBonus) { report.Add(bonusPath, ValidationCode.OutOfRange, $"bonus hors de [0, {MaxItemBonus}]."); ok = false; }
                else values[field] = value;
            }
            return values;
        }

        private static EquipmentPlace? CheckPlace(SlotData slot, string path, List<EquipmentPlace> before, GameData data, ValidationReport report)
        {
            bool ok = true;
            if (slot.Id is null) { Missing(report, path + ".id", "identifiant de place"); ok = false; }
            else if (!IsSlotId(slot.Id)) { report.Add(path + ".id", ValidationCode.InvalidValue, "place invalide : minuscules, chiffres et « _ », commençant par une lettre."); ok = false; }
            else if (before.Any(p => p.Id == slot.Id)) { report.Add(path + ".id", ValidationCode.DuplicateId, $"place « {slot.Id} » déjà donnée."); ok = false; }
            string accepts = slot.Accepts ?? slot.Id ?? "";
            if (slot.Accepts != null && !IsSlotId(slot.Accepts))
            {
                report.Add(path + ".accepts", ValidationCode.InvalidValue, "sorte d'objet invalide : minuscules, chiffres et « _ », commençant par une lettre.");
                ok = false;
            }
            PlaceGroup group = PlaceGroup.Combat;
            if (slot.Group != null && !Groups.TryGetValue(slot.Group, out group))
            {
                report.Add(path + ".group", ValidationCode.UnknownReference, $"groupe inconnu « {slot.Group} » ; groupes : {string.Join(", ", Groups.Keys)}.");
                ok = false;
            }
            bool required = slot.Required ?? false, guard = slot.Guard ?? false, effects = slot.Effects ?? false;
            var requiredBy = new List<string>();
            if (slot.RequiredBy != null)
                for (int k = 0; k < slot.RequiredBy.Count; k++)
                {
                    string rp = $"{path}.requiredBy[{k}]";
                    if (slot.RequiredBy[k] is not string c) { Missing(report, rp, "identifiant de classe"); ok = false; }
                    else if (!data.TryGetClass(c, out _)) { report.Add(rp, ValidationCode.UnknownReference, $"classe inconnue « {c} »."); ok = false; }
                    else if (requiredBy.Contains(c)) { report.Add(rp, ValidationCode.DuplicateId, $"classe « {c} » déjà donnée."); ok = false; }
                    else requiredBy.Add(c);
                }
            if (required && requiredBy.Count > 0)
            {
                report.Add(path + ".requiredBy", ValidationCode.InvalidValue, "place déjà obligatoire pour toutes les classes (required).");
                ok = false;
            }
            if (guard && group != PlaceGroup.Combat)
            {
                report.Add(path + ".guard", ValidationCode.InvalidValue, "la garde se porte à une place du combat.");
                ok = false;
            }
            // Sous-lot V1.3 : des effets seulement à une place du combat.
            if (effects && group != PlaceGroup.Combat)
            {
                report.Add(path + ".effects", ValidationCode.InvalidValue, "des effets seulement à une place du combat.");
                ok = false;
            }
            // Les places d'une même sorte sont interchangeables : même groupe, même garde, mêmes effets.
            if (before.FirstOrDefault(p => p.Accepts == accepts) is { } same && (same.Group != group || same.Guard != guard || same.Effects != effects))
            {
                report.Add(path + ".accepts", ValidationCode.InvalidValue, $"la place « {same.Id} » reçoit déjà « {accepts} » avec un autre groupe, une autre garde ou d'autres effets.");
                ok = false;
            }
            return ok ? new EquipmentPlace(slot.Id!, accepts, group, required, requiredBy, guard, effects) : null;
        }

        /// <summary>
        /// Sous-lot V1.8c : un objet de bonus : place de bonus connue (<c>boon</c>), qualité connue (<c>quality</c>, qui fixe sa durée), bonus aux
        /// statistiques connus, bornés et non tous nuls (un objet de bonus sans effet n'aurait aucun sens) ; sa pile est déjà contrôlée.
        /// </summary>
        private static ItemDefinition? CheckBoon(ItemData item, string path, ItemRarity rarity, bool ok, ValidationReport report)
        {
            BoonKind kind = default;
            if (item.Boon is null) { Missing(report, path + ".boon", string.Join(", ", BoonKinds.Ids)); ok = false; }
            else if (!BoonKinds.TryParse(item.Boon, out kind))
            {
                report.Add(path + ".boon", ValidationCode.UnknownReference, $"place de bonus inconnue « {item.Boon} » ; valeurs possibles : {string.Join(", ", BoonKinds.Ids)}.");
                ok = false;
            }
            ItemQuality quality = ItemQuality.Normal;
            if (item.Quality is null) { Missing(report, path + ".quality", string.Join(", ", BoonQualities.Keys)); ok = false; }
            else if (!BoonQualities.TryGetValue(item.Quality, out quality))
            {
                report.Add(path + ".quality", ValidationCode.UnknownReference, $"qualité inconnue « {item.Quality} » ; valeurs possibles : {string.Join(", ", BoonQualities.Keys)}.");
                ok = false;
            }
            var values = new int[GearBonus.Fields.Count];
            if (item.Bonus is null) { Missing(report, path + ".bonus", "bonus aux statistiques"); ok = false; }
            else
            {
                bool before = ok;
                values = CheckBonusMap(item.Bonus, path + ".bonus", report, ref ok);
                if (before && ok && values.All(v => v == 0))
                {
                    report.Add(path + ".bonus", ValidationCode.InvalidValue, "un objet de bonus donne au moins un bonus non nul.");
                    ok = false;
                }
            }
            return ok ? new ItemDefinition(item.Id!, item.Name!, ItemType.Boon, rarity, item.Stack!.Value, null, 1, GearBonus.FromValues(values), icon: item.Icon,
                boon: kind, boonQuality: quality) : null;
        }

        private static ItemDefinition? CheckItem(ItemData item, string path, List<EquipmentPlace> places, int maxLevel, HashSet<string> trees, CombatRules rules,
            HashSet<string> ids, ValidationReport report)
        {
            bool ok = true;
            if (item.Id is null) { Missing(report, path + ".id", "identifiant « item.… »"); ok = false; }
            else if (!IsItemId(item.Id)) { report.Add(path + ".id", ValidationCode.InvalidValue, "identifiant invalide : « item. » puis minuscules, chiffres, « _ » et « . »."); ok = false; }
            else if (!ids.Add(item.Id)) { report.Add(path + ".id", ValidationCode.DuplicateId, $"objet « {item.Id} » déjà décrit plus haut."); ok = false; }
            if (string.IsNullOrWhiteSpace(item.Name)) { Missing(report, path + ".name", "nom affiché"); ok = false; }
            ItemRarity rarity = default;
            if (item.Rarity is null) { Missing(report, path + ".rarity", string.Join(", ", Rarities.Keys)); ok = false; }
            else if (!Rarities.TryGetValue(item.Rarity, out rarity))
            {
                report.Add(path + ".rarity", ValidationCode.UnknownReference, $"rareté inconnue « {item.Rarity} » ; valeurs possibles : {string.Join(", ", Rarities.Keys)}.");
                ok = false;
            }
            // Sous-lot V1.2 : icône facultative, un nom de fichier simple (minuscules, chiffres, « _ »).
            if (item.Icon != null && (item.Icon.Length > 64 || !IconName.IsMatch(item.Icon)))
            {
                report.Add(path + ".icon", ValidationCode.InvalidValue, "icône invalide : minuscules, chiffres et « _ », 64 caractères au plus.");
                ok = false;
            }
            if (item.Type is null) { Missing(report, path + ".type", "equipment, material, consumable ou boon"); return null; }
            if (!Types.TryGetValue(item.Type, out ItemType type))
            {
                report.Add(path + ".type", ValidationCode.UnknownReference, $"type d'objet inconnu « {item.Type} » ; valeurs possibles : {string.Join(", ", Types.Keys)}.");
                return null;
            }
            string[] own = type == ItemType.Equipment ? EquipmentFields : type == ItemType.Material ? MaterialFields : type == ItemType.Boon ? BoonFields : ConsumableFields;
            // Revue Codex de la PR #44 : un champ d'un autre type est refusé qu'il vienne du lecteur JSON (Present) ou d'un objet public renseigné.
            foreach (string field in EquipmentFields.Concat(ConsumableFields).Concat(BoonFields).Concat(MaterialFields).Distinct().Where(f => !own.Contains(f) && (item.Present.Contains(f) || IsSet(item, f))))
            {
                report.Add($"{path}.{field}", ValidationCode.InvalidValue, $"champ « {field} » sans objet pour le type {item.Type}.");
                ok = false;
            }
            if (type != ItemType.Equipment)
            {
                if (item.Stack is null) { Missing(report, path + ".stack", "taille d'une pile"); ok = false; }
                else if (item.Stack < 1 || item.Stack > MaxStack) { report.Add(path + ".stack", ValidationCode.OutOfRange, $"pile hors de [1, {MaxStack}]."); ok = false; }
                long heal = 0, cooldown = 0;
                if (type == ItemType.Boon) return CheckBoon(item, path, rarity, ok, report);
                if (type == ItemType.Consumable)
                {
                    // Sous-lot 12.6 : un objet de soin rend des PV (au plus jusqu'au maximum) et lance la recharge partagée.
                    if (item.Heal is null) { Missing(report, path + ".heal", "PV rendus"); ok = false; }
                    else if (item.Heal < 1 || item.Heal > MaxHeal) { report.Add(path + ".heal", ValidationCode.OutOfRange, $"soin hors de [1, {MaxHeal}]."); ok = false; }
                    else heal = item.Heal.Value;
                    if (item.CooldownMs is null) { Missing(report, path + ".cooldownMs", "recharge partagée en ms"); ok = false; }
                    else if (item.CooldownMs < 0 || item.CooldownMs > MaxCooldownMs || item.CooldownMs % TickMs != 0)
                    { report.Add(path + ".cooldownMs", ValidationCode.OutOfRange, $"recharge hors de [0, {MaxCooldownMs}] ms ou pas un multiple de {TickMs} ms."); ok = false; }
                    else cooldown = item.CooldownMs.Value;
                }
                // V3.17 (version 9) : un sac est un matériau à pile de 1 qui ajoute ses places à l'inventaire quand il est porté.
                int bag = 0;
                if (item.Bag is int bagPlaces)
                {
                    if (bagPlaces < 1 || bagPlaces > MaxBagPlaces) { report.Add(path + ".bag", ValidationCode.OutOfRange, $"places du sac hors de [1, {MaxBagPlaces}]."); ok = false; }
                    else if (item.Stack is int st && st != 1) { report.Add(path + ".bag", ValidationCode.InvalidValue, "un sac ne s'empile pas : pile de 1."); ok = false; }
                    else bag = bagPlaces;
                }
                return ok ? new ItemDefinition(item.Id!, item.Name!, type, rarity, item.Stack!.Value, null, 1, GearBonus.None, heal, cooldown, icon: item.Icon,
                    craftQuality: item.CraftQuality ?? false, bag: bag) : null;
            }
            EquipmentPlace? place = null;
            string kinds = string.Join(", ", places.Select(p => p.Accepts).Distinct());
            if (item.Slot is null) { Missing(report, path + ".slot", "sorte de place : " + kinds); ok = false; }
            else if ((place = places.FirstOrDefault(p => p.Accepts == item.Slot)) is null)
            {
                report.Add(path + ".slot", ValidationCode.UnknownReference, $"sorte de place inconnue « {item.Slot} » ; sortes : {kinds}.");
                ok = false;
            }
            if (item.RequiredLevel is null) { Missing(report, path + ".requiredLevel", "niveau requis"); ok = false; }
            else if (item.RequiredLevel < 1 || item.RequiredLevel > maxLevel)
            {
                report.Add(path + ".requiredLevel", ValidationCode.OutOfRange, $"niveau requis hors de [1, {maxLevel}] (progression.maxLevel des règles).");
                ok = false;
            }
            var values = new int[GearBonus.Fields.Count];
            if (item.Bonus is null) { Missing(report, path + ".bonus", "bonus aux statistiques, éventuellement vide"); ok = false; }
            else
            {
                // Revue Codex de la PR #44 : un bonus une seule fois (catalogue construit en objets publics), jamais écrasé par un second.
                values = CheckBonusMap(item.Bonus, path + ".bonus", report, ref ok);
                // Sous-lot V1.2 : l'outil de métier sert hors combat ; il n'a aucun bonus de combat.
                if (place?.Group == PlaceGroup.Tool && values.Any(v => v != 0))
                {
                    report.Add(path + ".bonus", ValidationCode.InvalidValue, "un outil de métier n'a pas de bonus de combat.");
                    ok = false;
                }
            }
            // Sous-lot V1.2 : garde d'un bouclier, obligatoire à la place qui porte la garde, interdite ailleurs ; bornes : combat.shield des règles.
            ShieldGuard? guard = null;
            if (place != null && place.Guard && item.Guard is null) { Missing(report, path + ".guard", "garde du bouclier : damageReduction, costPerBlock, parryWindowMs"); ok = false; }
            else if (place != null && !place.Guard && item.Guard != null)
            {
                report.Add(path + ".guard", ValidationCode.InvalidValue, $"seul un objet de la place qui porte la garde (bouclier) a une garde.");
                ok = false;
            }
            else if (item.Guard is { } g)
            {
                bool complete = true;
                if (g.DamageReduction is null) { Missing(report, path + ".guard." + ShieldGuard.DamageReductionId, "part des dégâts bloquée"); complete = false; }
                if (g.CostPerBlock is null) { Missing(report, path + ".guard." + ShieldGuard.CostPerBlockId, "endurance d'un blocage"); complete = false; }
                if (g.ParryWindowMs is null) { Missing(report, path + ".guard." + ShieldGuard.ParryWindowMsId, "fenêtre de parade en ms"); complete = false; }
                if (complete)
                {
                    guard = new ShieldGuard(g.DamageReduction!.Value, g.CostPerBlock!.Value, g.ParryWindowMs!.Value);
                    // La même fonction que la validation du combat : un bouclier du catalogue est toujours accepté par le moteur.
                    foreach (RuleViolation v in guard.Check(rules, path + ".guard"))
                        foreach (string f in v.Fields) report.Add(f, ValidationCode.InvalidValue, v.Message);
                    if (guard.Check(rules, path + ".guard").Count > 0) ok = false;
                }
                else ok = false;
            }
            var fits = new List<string>();
            if (item.Fits != null)
            {
                if (item.Fits.Count > MaxFits) { report.Add(path + ".fits", ValidationCode.LimitExceeded, $"{item.Fits.Count} arbres, au plus {MaxFits}."); ok = false; }
                for (int k = 0; k < item.Fits.Count; k++)
                {
                    string fp = $"{path}.fits[{k}]";
                    if (item.Fits[k] is not string tree) { Missing(report, fp, "identifiant d'arbre de talents"); ok = false; }
                    else if (!trees.Contains(tree)) { report.Add(fp, ValidationCode.UnknownReference, $"arbre de talents inconnu « {tree} »."); ok = false; }
                    else if (fits.Contains(tree)) { report.Add(fp, ValidationCode.DuplicateId, $"arbre « {tree} » déjà donné."); ok = false; }
                    else fits.Add(tree);
                }
            }
            // Sous-lot V1.3 : objet nommé, pièce d'ensemble, effets. Une pièce d'ensemble et un objet à effets sont nommés (faits à la main) ; des
            // effets seulement à une place qui les admet (armes, boucliers et bijoux : réponse de Damien du 31 octobre 2026), avec leur texte,
            // bornés par combat.equipment des règles.
            bool named = item.Named ?? false;
            if (item.Set != null && !IsSetId(item.Set)) { report.Add(path + ".set", ValidationCode.InvalidValue, "ensemble invalide : « set. » puis minuscules, chiffres, « _ » et « . »."); ok = false; }
            else if (item.Set != null && !named) { report.Add(path + ".named", ValidationCode.InvalidValue, "une pièce d'ensemble est un objet nommé (named: true)."); ok = false; }
            ItemEffect? effect = null;
            if (item.Effects is { } e)
            {
                if (place != null && !place.Effects) { report.Add(path + ".effects", ValidationCode.InvalidValue, $"pas d'effet à la place « {place.Accepts} » (armes, boucliers et bijoux seulement)."); ok = false; }
                else if (!named) { report.Add(path + ".named", ValidationCode.InvalidValue, "un objet à effets est un objet nommé (named: true)."); ok = false; }
                else if (string.IsNullOrWhiteSpace(e.Text)) { Missing(report, path + ".effects.text", "texte montré au joueur"); ok = false; }
                else
                {
                    int before = report.Errors.Count;
                    EquipmentEffectShape.Check(e, path + ".effects", withId: false, report);
                    if (report.Errors.Count == before && item.Id != null)
                    {
                        EquipmentEffect built = EquipmentEffectShape.Build(e, item.Id);
                        if (EquipmentEffectShape.Report(built.Check(rules, path + ".effects"), report)) effect = new ItemEffect(e.Text!, built);
                        else ok = false;
                    }
                    else ok = false;
                }
            }
            return ok ? new ItemDefinition(item.Id!, item.Name!, type, rarity, 1, item.Slot, item.RequiredLevel!.Value, GearBonus.FromValues(values), guard: guard,
                fits: fits, icon: item.Icon, named: named, set: item.Set, effect: effect) : null;
        }

        /// <summary>
        /// Sous-lot V1.2 : équipement de départ. Chaque objet est un équipement de niveau 1 ; pour chaque classe chargée, ses objets de départ
        /// tiennent dans les places (pas plus d'objets d'une sorte que de places qui la reçoivent) et remplissent toutes ses places
        /// obligatoires : un nouveau personnage, et une sauvegarde mise à jour, ont toujours de quoi les occuper.
        /// </summary>
        private static void CheckStarting(List<StartingItemData?> list, List<EquipmentPlace> places, Dictionary<string, ItemDefinition> items, HashSet<string> ids,
            GameData data, List<StartingItem> starting, ValidationReport report)
        {
            if (list.Count > MaxStarting) report.Add("$.data.starting", ValidationCode.LimitExceeded, $"{list.Count} objets de départ, au plus {MaxStarting}.");
            bool ok = true;
            for (int i = 0; i < list.Count; i++)
            {
                string path = $"$.data.starting[{i}]";
                if (list[i] is not StartingItemData s) { Missing(report, path, "objet de départ"); ok = false; continue; }
                ItemDefinition? item = null;
                if (s.Item is null) { Missing(report, path + ".item", "identifiant d'objet"); ok = false; }
                else if (!items.TryGetValue(s.Item, out item))
                {
                    if (!ids.Contains(s.Item)) report.Add(path + ".item", ValidationCode.UnknownReference, $"objet inconnu « {s.Item} ».");
                    ok = false;
                }
                else if (item.Type != ItemType.Equipment) { report.Add(path + ".item", ValidationCode.InvalidValue, $"« {s.Item} » ne se porte pas."); ok = false; }
                else if (item.RequiredLevel != 1) { report.Add(path + ".item", ValidationCode.InvalidValue, $"« {s.Item} » demande le niveau {item.RequiredLevel} : un objet de départ se porte au niveau 1."); ok = false; }
                if (s.Class != null && !data.TryGetClass(s.Class, out _)) { report.Add(path + ".class", ValidationCode.UnknownReference, $"classe inconnue « {s.Class} »."); ok = false; }
                if (ok) starting.Add(new StartingItem(s.Item!, s.Class));
            }
            if (!ok || !report.IsValid) return;
            foreach (string classId in data.Classes.Select(c => c.Definition.Id))
            {
                var mine = starting.Where(s => s.Class is null || s.Class == classId).Select(s => items[s.Item]).ToList();
                foreach (IGrouping<string, ItemDefinition> kind in mine.GroupBy(x => x.Slot!))
                {
                    int room = places.Count(p => p.Accepts == kind.Key), wanted = kind.Count();
                    if (wanted > room)
                        report.Add("$.data.starting", ValidationCode.InvalidValue, $"{classId} : {wanted} objets de départ « {kind.Key} » pour {room} place(s).");
                }
                foreach (EquipmentPlace place in places.Where(p => p.IsRequiredFor(classId)))
                {
                    int required = places.Count(p => p.Accepts == place.Accepts && p.IsRequiredFor(classId));
                    if (mine.Count(x => x.Slot == place.Accepts) < required)
                        report.Add("$.data.starting", ValidationCode.MissingField,
                            $"{classId} : la place obligatoire « {place.Id} » n'a pas d'objet de départ (« {place.Accepts} »).");
                }
            }
        }

        private static LootTable? CheckLoot(LootTableData table, string path, Dictionary<string, ItemDefinition> items, HashSet<string> itemIds,
            HashSet<string> tables, ValidationReport report)
        {
            bool ok = true;
            if (table.Id is null) { Missing(report, path + ".id", "identifiant « loot.… »"); ok = false; }
            else if (table.Id.Length > 200 || !LootId.IsMatch(table.Id))
            {
                report.Add(path + ".id", ValidationCode.InvalidValue, "identifiant invalide : « loot. » puis minuscules, chiffres, « _ » et « . ».");
                ok = false;
            }
            else if (!tables.Add(table.Id)) { report.Add(path + ".id", ValidationCode.DuplicateId, $"table « {table.Id} » déjà décrite plus haut."); ok = false; }
            var drops = new List<LootDrop>();
            if (table.Drops is null) { Missing(report, path + ".drops", "objets qui peuvent tomber"); return null; }
            if (table.Drops.Count < 1 || table.Drops.Count > MaxDrops)
            {
                report.Add(path + ".drops", ValidationCode.OutOfRange, $"{table.Drops.Count} objets, de 1 à {MaxDrops} attendus.");
                ok = false;
            }
            for (int i = 0; i < table.Drops.Count; i++)
            {
                string dropPath = $"{path}.drops[{i}]";
                if (table.Drops[i] is not LootDropData drop) { Missing(report, dropPath, "objet qui peut tomber"); ok = false; continue; }
                ItemDefinition? item = null;
                if (drop.Item is null) { Missing(report, dropPath + ".item", "identifiant d'objet"); ok = false; }
                else if (!items.TryGetValue(drop.Item, out item))
                {
                    // Un objet refusé plus haut est déjà signalé : pas de seconde erreur pour la même cause.
                    if (!itemIds.Contains(drop.Item)) report.Add(dropPath + ".item", ValidationCode.UnknownReference, $"objet inconnu « {drop.Item} ».");
                    ok = false;
                }
                if (drop.Count is null) { Missing(report, dropPath + ".count", "quantité"); ok = false; }
                else if (drop.Count < 1 || (item != null && drop.Count > item.Stack))
                {
                    report.Add(dropPath + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {item?.Stack ?? MaxStack}] (au plus une pile).");
                    ok = false;
                }
                if (drop.ChancePercent is null) { Missing(report, dropPath + ".chancePercent", "chance en pour cent"); ok = false; }
                else if (drop.ChancePercent < 1 || drop.ChancePercent > 100)
                {
                    report.Add(dropPath + ".chancePercent", ValidationCode.OutOfRange, "chance hors de [1, 100] %.");
                    ok = false;
                }
                if (ok) drops.Add(new LootDrop(drop.Item!, drop.Count!.Value, drop.ChancePercent!.Value));
            }
            return ok ? new LootTable(table.Id!, drops) : null;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
