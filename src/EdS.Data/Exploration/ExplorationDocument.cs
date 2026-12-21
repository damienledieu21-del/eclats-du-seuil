using System.Collections.Generic;
using EdS.Data.Scenarios;
using EdS.Data.Zones;

namespace EdS.Data.Exploration
{
    // V3.19 (exploration récompensée) : documents tels que lus (<c>kind: "exploration"</c>, <c>data/v0/world/exploration.json</c>), avant le
    // validateur unique (ExplorationValidator). Rien n'y est vérifié : la forme seulement, par le lecteur JSON strict.

    public sealed class ExplorationDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public ExplorationData? Data { get; set; }
    }

    public sealed class ExplorationData
    {
        public List<ExplorationRankData?>? Ranks { get; set; }
        public List<TreasureData?>? Treasures { get; set; }
        public List<StoneData?>? Stones { get; set; }
        public List<TreasureMapData?>? Maps { get; set; }
        public List<PuzzleData?>? Puzzles { get; set; }
        public List<HuntData?>? Hunts { get; set; }

        /// <summary>V3.24.1 (version 2) : les cloches des Sept Couronnes.</summary>
        public List<BellData?>? Bells { get; set; }

        /// <summary>V3.24.1 (version 2) : la salle cachée et le Cerf d'Aube, réveillés par toutes les cloches.</summary>
        public CrownsData? Crowns { get; set; }

        /// <summary>V3.24.8 (version 2) : les Échos-souvenirs et le treizième, caché.</summary>
        public List<EchoData?>? Echoes { get; set; }
    }

    /// <summary>V3.24.8 : un Écho-souvenir (une scène de l'histoire cachée des Vallons, rejouée sur place).</summary>
    public sealed class EchoData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Witness { get; set; }
        public int? Order { get; set; }
        public string? Look { get; set; }
        public PointData? Position { get; set; }
        public List<string?>? Lines { get; set; }
        public string? Clue { get; set; }
        public bool? Moon { get; set; }
        public bool? Secret { get; set; }
        public ConditionsData? When { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    /// <summary>V3.24.1 : une cloche perdue des Sept Couronnes.</summary>
    public sealed class BellData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Crown { get; set; }
        public PointData? Position { get; set; }
        public int? Tone { get; set; }
        public Domain.Numerics.Fixed? Perch { get; set; }
        public string? Text { get; set; }
        public string? Clue { get; set; }
        public string? Guardian { get; set; }
        public ConditionsData? When { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    /// <summary>V3.24.1 : la salle cachée des Sept Couronnes (un trésor du catalogue) et la place du Cerf d'Aube.</summary>
    public sealed class CrownsData
    {
        public string? Hall { get; set; }
        public PointData? Stag { get; set; }
        public string? Text { get; set; }
    }

    /// <summary>Rang d'explorateur : atteint à <see cref="At"/> découvertes faites.</summary>
    public sealed class ExplorationRankData
    {
        public int? At { get; set; }
        public string? Name { get; set; }
    }

    /// <summary>Conditions d'une découverte (toutes facultatives) : fouille, moment de la journée, temps, saison, découvertes déjà faites.</summary>
    public sealed class ConditionsData
    {
        public bool? Search { get; set; }
        public List<string?>? Phases { get; set; }
        public List<string?>? Weather { get; set; }
        public List<string?>? Seasons { get; set; }
        public List<string?>? Requires { get; set; }
    }

    /// <summary>Récompenses d'une découverte : objets, or (en sous), expérience.</summary>
    public sealed class ExplorationRewardsData
    {
        public List<RewardData?>? Items { get; set; }
        public long? Money { get; set; }
        public long? Xp { get; set; }
    }

    public sealed class TreasureData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Look { get; set; }
        public PointData? Position { get; set; }
        public string? Text { get; set; }
        public string? Clue { get; set; }
        public ConditionsData? Hidden { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    public sealed class StoneData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Era { get; set; }
        public PointData? Position { get; set; }
        public string? Text { get; set; }
        public ConditionsData? Legible { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    public sealed class TreasureMapData
    {
        public string? Id { get; set; }
        public string? Item { get; set; }
        public string? Zone { get; set; }
        public PointData? Position { get; set; }
        public Domain.Numerics.Fixed? Radius { get; set; }
        public string? Riddle { get; set; }
        public bool? Drawing { get; set; }
        public string? Text { get; set; }
        public ConditionsData? When { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    public sealed class PuzzleData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public string? Look { get; set; }
        public PointData? Position { get; set; }
        public string? Text { get; set; }
        public string? Solved { get; set; }
        public List<PuzzleElementData?>? Elements { get; set; }
        public List<string?>? Solution { get; set; }
        public ConditionsData? When { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    public sealed class PuzzleElementData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public PointData? Position { get; set; }
        public int? Faces { get; set; }
        public int? Initial { get; set; }
        public int? Target { get; set; }
        public List<string?>? Links { get; set; }
        public string? Pair { get; set; }
    }

    public sealed class HuntData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Name { get; set; }
        public string? Beast { get; set; }
        public List<HuntStepData?>? Steps { get; set; }
        public HuntStepData? Den { get; set; }
        public ConditionsData? When { get; set; }
        public ExplorationRewardsData? Rewards { get; set; }
    }

    public sealed class HuntStepData
    {
        public string? Kind { get; set; }
        public PointData? Position { get; set; }
        public string? Text { get; set; }
    }
}
