using System.Collections.Generic;
using EdS.Data.Equipment;
using EdS.Domain.Numerics;

namespace EdS.Data.Items
{
    /// <summary>Sous-lot 12.3 : catalogue des objets tel que lu dans le fichier, avant validation.</summary>
    public sealed class ItemCatalogDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public ItemCatalogData? Data { get; set; }
    }

    public sealed class ItemCatalogData
    {
        /// <summary>Sous-lot V1.2 (version 3) : places d'équipement du personnage (18 dans les Vallons), dans l'ordre de l'écran.</summary>
        public List<SlotData?>? Slots { get; set; }

        /// <summary>Places de l'inventaire (tranche : 24).</summary>
        public int? InventorySize { get; set; }

        /// <summary>V3.17 (version 9) : places de sacs portés, facultatif (absent : aucune).</summary>
        public int? BagSlots { get; set; }

        /// <summary>Sous-lot V1.2 (version 3) : équipement de départ d'un nouveau personnage, porté d'emblée.</summary>
        public List<StartingItemData?>? Starting { get; set; }

        public List<ItemData?>? Items { get; set; }

        public List<LootTableData?>? Loot { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : ensembles (bonus à 2, 4 et 6 pièces portées).</summary>
        public List<SetData?>? Sets { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : tables des propriétés tirées (nombre par rareté, propriétés et leurs bornes par niveau).</summary>
        public PropertyTablesData? Properties { get; set; }

        /// <summary>Sous-lot V1.4 (version 5) : bonus de la qualité de fabrication (supérieure, chef-d'œuvre), en pour cent du bonus de base.</summary>
        public QualityData? Quality { get; set; }

        /// <summary>Sous-lot V1.4 (version 5) : usure de l'équipement (solidité d'une pièce, perte par combat selon les dégâts reçus).</summary>
        public WearData? Wear { get; set; }

        /// <summary>Sous-lot V1.8c (version 7) : durée des objets de bonus de chaque qualité, en minutes de jeu.</summary>
        public BoonsData? Boons { get; set; }

        /// <summary>
        /// V3.20 (version 9, forge poussée) : améliorations de +1 à +10, pierres à sertir, runes gravées et armes légendaires de chaque classe.
        /// </summary>
        public ItemForgeData? Forge { get; set; }
    }

    /// <summary>V3.20 : règles de la forge poussée telles que lues.</summary>
    public sealed class ItemForgeData
    {
        /// <summary>Lieux où l'on fait améliorer et sertir (la forge de Maëlle).</summary>
        public List<string?>? Places { get; set; }

        public UpgradeData? Upgrade { get; set; }
        public SocketsData? Sockets { get; set; }
        public List<GemData?>? Gems { get; set; }
        public RunesData? Runes { get; set; }
        public List<LegendaryData?>? Legendaries { get; set; }
    }

    /// <summary>V3.20 : améliorations de +1 à +10 telles que lues.</summary>
    public sealed class UpgradeData
    {
        /// <summary>Hausse du prix en or par niveau requis de l'objet au-dessus du premier, en pour cent.</summary>
        public int? MoneyPerLevelPercent { get; set; }

        /// <summary>Part des matériaux rendue après un échec, en pour cent (arrondie vers le bas).</summary>
        public int? FailRefundPercent { get; set; }

        /// <summary>Paliers +1, +2… dans l'ordre.</summary>
        public List<UpgradeLevelData?>? Levels { get; set; }

        /// <summary>Objets qui font monter la chance de réussite.</summary>
        public List<UpgradeAidData?>? Aids { get; set; }
    }

    /// <summary>V3.20 : un palier d'amélioration tel que lu.</summary>
    public sealed class UpgradeLevelData
    {
        public int? ChancePercent { get; set; }
        public int? GainPercent { get; set; }
        public int? Money { get; set; }
        public int? FailLoses { get; set; }
        public List<ItemCountData?>? Materials { get; set; }
    }

    /// <summary>V3.20 : un objet et une quantité.</summary>
    public sealed class ItemCountData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }
    }

    /// <summary>V3.20 : un objet qui aide une amélioration (chance en plus par exemplaire, exemplaires au plus).</summary>
    public sealed class UpgradeAidData
    {
        public string? Item { get; set; }
        public int? ChancePercent { get; set; }
        public int? Max { get; set; }
    }

    /// <summary>V3.20 : emplacements de pierres tels que lus.</summary>
    public sealed class SocketsData
    {
        /// <summary>Emplacements par rareté (commune à mythique, six valeurs).</summary>
        public List<int?>? Rarity { get; set; }

        /// <summary>Emplacements en plus pour un chef-d'œuvre.</summary>
        public int? Masterwork { get; set; }

        public int? Max { get; set; }

        /// <summary>Prix de la pose d'une pierre, en cuivre.</summary>
        public int? Money { get; set; }
    }

    /// <summary>V3.20 : une pierre à sertir telle que lue.</summary>
    public sealed class GemData
    {
        public string? Item { get; set; }
        public List<KeyValuePair<string, int?>>? Bonus { get; set; }
        public List<string?>? Slots { get; set; }

        /// <summary>Prix pour la retirer intacte, en cuivre (la briser ne coûte rien).</summary>
        public int? RemoveMoney { get; set; }
    }

    /// <summary>V3.20 : runes telles que lues.</summary>
    public sealed class RunesData
    {
        /// <summary>Lieux où l'on grave (chez le graveur, au Seuil).</summary>
        public List<string?>? Places { get; set; }

        /// <summary>Prix d'une gravure, en cuivre.</summary>
        public int? Money { get; set; }

        /// <summary>Runes actives au plus sur tout l'équipement porté.</summary>
        public int? MaxActive { get; set; }

        public List<RuneData?>? List { get; set; }
        public List<AccordData?>? Accords { get; set; }
    }

    /// <summary>V3.20 : une rune telle que lue (l'objet de la rune et son effet, texte compris).</summary>
    public sealed class RuneData
    {
        public string? Item { get; set; }
        public EquipmentEffectData? Effects { get; set; }
    }

    /// <summary>V3.20 : un accord de runes tel que lu (runes actives ensemble, effet en plus).</summary>
    public sealed class AccordData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<string?>? Runes { get; set; }
        public EquipmentEffectData? Effects { get; set; }
    }

    /// <summary>V3.20 : l'arme légendaire d'une classe telle que lue.</summary>
    public sealed class LegendaryData
    {
        public string? Class { get; set; }
        public string? Item { get; set; }
    }

    /// <summary>Sous-lot V1.8c : durée des objets de bonus telle que lue.</summary>
    public sealed class BoonsData
    {
        public int? NormalMinutes { get; set; }
        public int? SuperiorMinutes { get; set; }
        public int? MasterworkMinutes { get; set; }
    }

    /// <summary>Sous-lot V1.4 : bonus de la qualité de fabrication tel que lu.</summary>
    public sealed class QualityData
    {
        /// <summary>Qualité supérieure : part du bonus de base ajoutée, en pour cent.</summary>
        public int? Superior { get; set; }

        /// <summary>Chef-d'œuvre : part du bonus de base ajoutée, en pour cent.</summary>
        public int? Masterwork { get; set; }
    }

    /// <summary>Sous-lot V1.4 : usure de l'équipement telle que lue.</summary>
    public sealed class WearData
    {
        /// <summary>Solidité d'une pièce neuve, en points.</summary>
        public int? Max { get; set; }

        /// <summary>Points perdus par chaque pièce portée pour des dégâts reçus égaux aux PV maximaux du personnage.</summary>
        public int? PerFullHealth { get; set; }

        /// <summary>Sous-lot V1.8 (version 6) : résistance à l'usure par niveau requis au-dessus du premier, en pour cent.</summary>
        public int? LevelResistPercent { get; set; }

        /// <summary>Sous-lot V1.8 (version 6) : résistance à l'usure de chaque rareté (commune à mythique, six valeurs), en pour cent.</summary>
        public List<int?>? RarityResistPercent { get; set; }
    }

    /// <summary>Sous-lot V1.3 : un ensemble tel que lu.</summary>
    public sealed class SetData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<SetBonusData?>? Bonuses { get; set; }
    }

    /// <summary>Sous-lot V1.3 : bonus d'un ensemble à un nombre de pièces portées.</summary>
    public sealed class SetBonusData
    {
        public int? Pieces { get; set; }

        /// <summary>Texte montré au joueur, relu par Damien.</summary>
        public string? Text { get; set; }

        /// <summary>Bonus aux statistiques par identifiant ; facultatif.</summary>
        public List<KeyValuePair<string, int?>>? Bonus { get; set; }

        /// <summary>Effets (modificateurs, déclencheurs) ; facultatifs.</summary>
        public EquipmentEffectData? Effects { get; set; }
    }

    /// <summary>Sous-lot V1.3 : tables des propriétés tirées telles que lues.</summary>
    public sealed class PropertyTablesData
    {
        public List<RarityRollData?>? Rarities { get; set; }
        public List<PropertyData?>? List { get; set; }
    }

    /// <summary>Sous-lot V1.3 : nombre de propriétés tirées et échelle des bornes pour une rareté.</summary>
    public sealed class RarityRollData
    {
        public string? Rarity { get; set; }
        public int? Count { get; set; }
        public int? ScalePercent { get; set; }
    }

    /// <summary>Sous-lot V1.3 : une propriété qui peut être tirée, telle que lue.</summary>
    public sealed class PropertyData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }

        /// <summary>Statistique augmentée (un champ du bonus d'équipement, « maxHealth »…).</summary>
        public string? Stat { get; set; }

        public int? Min { get; set; }
        public int? Max { get; set; }
        public int? MinPerLevel { get; set; }
        public int? MaxPerLevel { get; set; }

        /// <summary>Sortes de place où elle peut être tirée ; absente : toutes les places du combat.</summary>
        public List<string?>? Slots { get; set; }
    }

    /// <summary>Sous-lot V1.2 : une place d'équipement telle que lue.</summary>
    public sealed class SlotData
    {
        /// <summary>Identifiant de la place (« weapon », « ring_1 »…).</summary>
        public string? Id { get; set; }

        /// <summary>Sorte d'objet qu'elle reçoit (« ring » pour les deux places d'anneau) ; absente : son identifiant.</summary>
        public string? Accepts { get; set; }

        /// <summary>« combat » (par défaut), « shard » (l'Éclat du Seuil) ou « tool » (outil de métier, sans effet en combat).</summary>
        public string? Group { get; set; }

        /// <summary>Place toujours occupée, pour tous les personnages : on échange l'objet, on ne l'ôte pas.</summary>
        public bool? Required { get; set; }

        /// <summary>Classes pour lesquelles la place est toujours occupée (le bouclier du Bastion).</summary>
        public List<string?>? RequiredBy { get; set; }

        /// <summary>La place porte la garde du personnage : ses objets ont une garde propre (le bouclier).</summary>
        public bool? Guard { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : ses objets peuvent porter des effets (armes, boucliers et bijoux).</summary>
        public bool? Effects { get; set; }

        /// <summary>Champs effectivement présents.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Sous-lot V1.2 : objet de départ, pour toutes les classes ou pour une seule.</summary>
    public sealed class StartingItemData
    {
        public string? Item { get; set; }

        /// <summary>Classe qui le reçoit ; absente : toutes.</summary>
        public string? Class { get; set; }
    }

    /// <summary>Sous-lot V1.2 : garde propre d'un bouclier telle que lue.</summary>
    public sealed class ItemGuardData
    {
        public Fixed? DamageReduction { get; set; }
        public int? CostPerBlock { get; set; }
        public long? ParryWindowMs { get; set; }
    }

    public sealed class ItemData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }

        /// <summary>« equipment », « material », « consumable » (sous-lot 12.6) ou « boon » (sous-lot V1.8c).</summary>
        public string? Type { get; set; }

        /// <summary>Rareté (« common »… « mythic »).</summary>
        public string? Rarity { get; set; }

        /// <summary>Taille d'une pile (matériau) ; un équipement ne s'empile pas.</summary>
        public int? Stack { get; set; }

        // Équipement
        /// <summary>Sorte de place où il se porte (« weapon », « ring »…).</summary>
        public string? Slot { get; set; }

        public int? RequiredLevel { get; set; }

        /// <summary>Sous-lot 12.6 : objet de soin, PV rendus et recharge partagée (ms).</summary>
        public long? Heal { get; set; }
        public long? CooldownMs { get; set; }

        /// <summary>Bonus aux statistiques par identifiant (« armor »…), dans l'ordre du fichier.</summary>
        public List<KeyValuePair<string, int?>>? Bonus { get; set; }

        /// <summary>Sous-lot V1.2 : garde propre d'un bouclier (obligatoire pour un objet d'une place qui porte la garde, interdite ailleurs).</summary>
        public ItemGuardData? Guard { get; set; }

        /// <summary>Sous-lot V1.2 : arbres de talents auxquels l'objet convient (adéquation au build, H5), éventuellement aucun.</summary>
        public List<string?>? Fits { get; set; }

        /// <summary>Sous-lot V1.2 : icône peinte de l'objet (nom de fichier sans extension) ; absente : la fin de son identifiant.</summary>
        public string? Icon { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : objet nommé fait à la main (boss, quête, légendaire) : il ne tire aucune propriété.</summary>
        public bool? Named { get; set; }

        /// <summary>
        /// Concours de pâtisserie (version 8) : objet de soin qui prend une qualité de fabrication (normale, supérieure, chef-d'œuvre) et la
        /// marque du personnage qui l'a cuit (pâtisserie de concours) ; facultatif, consommables seulement.
        /// </summary>
        public bool? CraftQuality { get; set; }

        /// <summary>V3.17 (version 9) : places ajoutées à l'inventaire par ce sac quand il est porté ; facultatif, matériau à pile de 1 seulement.</summary>
        public int? Bag { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : ensemble dont l'objet est une pièce (« set.… ») ; facultatif.</summary>
        public string? Set { get; set; }

        /// <summary>Sous-lot V1.3 (version 4) : effets d'un objet nommé (texte, modificateurs, déclencheurs) ; facultatifs.</summary>
        public EquipmentEffectData? Effects { get; set; }

        /// <summary>Sous-lot V1.8c (version 7) : place d'un objet de bonus (« meal », « elixir », « weapon »).</summary>
        public string? Boon { get; set; }

        /// <summary>Sous-lot V1.8c (version 7) : qualité d'un objet de bonus (« normal », « superior », « masterwork »), qui fixe sa durée.</summary>
        public string? Quality { get; set; }

        /// <summary>Champs effectivement présents, pour refuser ceux d'un autre type.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    public sealed class LootTableData
    {
        public string? Id { get; set; }
        public List<LootDropData?>? Drops { get; set; }
    }

    public sealed class LootDropData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }

        /// <summary>Chance de tomber, en pour cent (1 à 100).</summary>
        public int? ChancePercent { get; set; }
    }
}
