using System.Collections.Generic;
using EdS.Data.Exploration;
using EdS.Data.Scenarios;

namespace EdS.Data.Dungeons
{
    // V3.21 (donjons au max) : documents tels que lus (<c>kind: "dungeons"</c>, <c>data/v0/world/dungeons.json</c>), avant le validateur
    // unique (DungeonValidator). Rien n'y est vérifié : la forme seulement, par le lecteur JSON strict.

    public sealed class DungeonDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public DungeonCatalogData? Data { get; set; }
    }

    public sealed class DungeonCatalogData
    {
        public EranceRulesData? Erance { get; set; }

        /// <summary>V3.24.4 (version 2) : règles communes de l'Héroïque, facultatives.</summary>
        public HeroicRulesData? Heroic { get; set; }

        public List<DungeonData?>? Dungeons { get; set; }
        public List<TrapData?>? Traps { get; set; }
        public List<DoorLockData?>? Locks { get; set; }
    }

    /// <summary>Règles du réveil renforcé : force de chaque rang (pour cent), jours du monde entre deux réveils vaincus.</summary>
    public sealed class EranceRulesData
    {
        public List<int?>? Percents { get; set; }
        public int? CooldownDays { get; set; }
    }

    public sealed class DungeonData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public List<string?>? Zones { get; set; }
        public DungeonChiefData? Chief { get; set; }
        public DungeonSealData? Seal { get; set; }
        public ExplorationRewardsData? First { get; set; }
        public ExplorationRewardsData? Again { get; set; }

        /// <summary>V3.24.4 (version 2) : l'Héroïque du donjon, facultatif.</summary>
        public DungeonHeroicData? Heroic { get; set; }
    }

    /// <summary>V3.24.4 : règles communes de l'Héroïque : force (pour cent), règles possibles, règles que la semaine peut tirer.</summary>
    public sealed class HeroicRulesData
    {
        public int? Percent { get; set; }
        public List<HeroicRuleData?>? Rules { get; set; }
        public List<string?>? Week { get; set; }
    }

    /// <summary>V3.24.4 : une règle de l'Héroïque (son genre décide du réglage attendu).</summary>
    public sealed class HeroicRuleData
    {
        public string? Id { get; set; }
        public string? Kind { get; set; }
        public string? Name { get; set; }
        public string? Text { get; set; }
        public int? DamagePercent { get; set; }
        public int? RearmSeconds { get; set; }
        public int? NoticePercent { get; set; }
    }

    /// <summary>V3.24.4 : l'Héroïque d'un donjon : règle propre, pierre de l'Héroïque, temps des paliers (secondes).</summary>
    public sealed class DungeonHeroicData
    {
        public string? Rule { get; set; }
        public PointData? Stone { get; set; }
        public HeroicTiersData? Tiers { get; set; }
    }

    public sealed class HeroicTiersData
    {
        public int? Bronze { get; set; }
        public int? Silver { get; set; }
        public int? Gold { get; set; }
    }

    /// <summary>Le dernier chef du donjon : sa zone et son identifiant (un chef de la zone).</summary>
    public sealed class DungeonChiefData
    {
        public string? Zone { get; set; }
        public string? Id { get; set; }
    }

    /// <summary>Le sceau de l'Érance : où le réveil s'éveille, signe lisible.</summary>
    public sealed class DungeonSealData
    {
        public string? Zone { get; set; }
        public PointData? Position { get; set; }
    }

    public sealed class TrapData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Kind { get; set; }
        public string? Name { get; set; }
        public string? Clue { get; set; }
        public Domain.Numerics.Fixed? Notice { get; set; }
        public string? Scenario { get; set; }
        public TrapDisarmData? Disarm { get; set; }
        public bool? Tide { get; set; }
    }

    public sealed class TrapDisarmData
    {
        public string? Kind { get; set; }
        public PointData? Position { get; set; }
        public string? Name { get; set; }
    }

    public sealed class DoorLockData
    {
        public string? Zone { get; set; }
        public string? Door { get; set; }
        public string? Requires { get; set; }
        public string? Text { get; set; }
    }
}
