using System;
using System.Collections.Generic;
using EdS.Data.Json.Text;
using EdS.Data.Exploration;
using EdS.Data.Items;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.19 : lecture stricte du catalogue de l'exploration récompensée (<c>kind: "exploration"</c>, <c>data/v0/world/exploration.json</c>) :
    /// trésors, pierres gravées, cartes au trésor, énigmes, chasses, rangs d'explorateur. La forme seulement (champ inconnu ou en double,
    /// mauvais type, listes bornées avant lecture) ; le reste va au validateur unique <see cref="ExplorationValidator"/>.
    /// </summary>
    public static class ExplorationJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "exploration.json");

        /// <param name="skipUnlinked">Données d'essai réduites : les découvertes des zones non reliées sont laissées de côté (voir <see cref="ExplorationValidator.Validate"/>).</param>
        public static ExplorationLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts, bool skipUnlinked = false)
        {
            var report = new ValidationReport();
            return ExplorationValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), zones, items, texts, report, skipUnlinked);
        }

        public static ExplorationLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts)
        {
            var report = new ValidationReport();
            return ExplorationValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), zones, items, texts, report);
        }

        internal static ExplorationDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new ExplorationDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new ExplorationData();
                List<T?>? Limited<T>(JsonElement v, string p, int max, string what, Func<JsonElement, string, T?> read) where T : class =>
                    input.ReadLimitedList(v, p, max, n => $"{n} {what}, au plus {max}.", read);
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["ranks"] = (v, p) => d.Ranks = Limited(v, p, ExplorationValidator.MaxRanks, "rangs", (e, ip) => ReadRank(input, e, ip)),
                    ["treasures"] = (v, p) => d.Treasures = Limited(v, p, ExplorationValidator.MaxTreasures, "trésors", (e, ip) => ReadTreasure(input, e, ip)),
                    ["stones"] = (v, p) => d.Stones = Limited(v, p, ExplorationValidator.MaxStones, "pierres gravées", (e, ip) => ReadStone(input, e, ip)),
                    ["maps"] = (v, p) => d.Maps = Limited(v, p, ExplorationValidator.MaxMaps, "cartes au trésor", (e, ip) => ReadMap(input, e, ip)),
                    ["puzzles"] = (v, p) => d.Puzzles = Limited(v, p, ExplorationValidator.MaxPuzzles, "énigmes", (e, ip) => ReadPuzzle(input, e, ip)),
                    ["hunts"] = (v, p) => d.Hunts = Limited(v, p, ExplorationValidator.MaxHunts, "chasses", (e, ip) => ReadHunt(input, e, ip)),
                    ["bells"] = (v, p) => d.Bells = Limited(v, p, ExplorationValidator.MaxBells, "cloches", (e, ip) => ReadBell(input, e, ip)),   // V3.24.1 (version 2)
                    ["crowns"] = (v, p) => d.Crowns = ReadCrowns(input, v, p),
                    ["echoes"] = (v, p) => d.Echoes = Limited(v, p, ExplorationValidator.MaxEchoes, "Échos-souvenirs", (e, ip) => ReadEcho(input, e, ip)),   // V3.24.8
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static List<string?>? Names(JsonInput input, JsonElement v, string p, int max) =>
            input.ReadLimitedList(v, p, max, n => $"{n} entrées, au plus {max}.", (e, ip) => input.Text(e, ip));

        private static ExplorationRankData? ReadRank(JsonInput input, JsonElement element, string path)
        {
            var x = new ExplorationRankData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["at"] = (v, p) => x.At = input.Int32(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
            }) ? x : null;
        }

        private static ConditionsData? ReadConditions(JsonInput input, JsonElement element, string path)
        {
            var x = new ConditionsData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["search"] = (v, p) => x.Search = input.Boolean(v, p),
                ["phases"] = (v, p) => x.Phases = Names(input, v, p, ExplorationValidator.Phases.Count),
                ["weather"] = (v, p) => x.Weather = Names(input, v, p, ExplorationValidator.WeatherIds.Count),
                ["seasons"] = (v, p) => x.Seasons = Names(input, v, p, ExplorationValidator.SeasonIds.Count),
                ["requires"] = (v, p) => x.Requires = Names(input, v, p, ExplorationValidator.MaxRequires),
            }) ? x : null;
        }

        internal static ExplorationRewardsData? ReadRewards(JsonInput input, JsonElement element, string path)
        {
            var x = new ExplorationRewardsData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["items"] = (v, p) => x.Items = input.ReadLimitedList(v, p, ExplorationValidator.MaxRewardItems,
                    n => $"{n} objets, au plus {ExplorationValidator.MaxRewardItems}.", (e, ip) =>
                    {
                        var r = new RewardData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (rv, rp) => r.Item = input.Text(rv, rp),
                            ["count"] = (rv, rp) => r.Count = input.Int32(rv, rp),
                        }) ? r : null;
                    }),
                ["money"] = (v, p) => x.Money = input.Int64(v, p),
                ["xp"] = (v, p) => x.Xp = input.Int64(v, p),
            }) ? x : null;
        }

        private static TreasureData? ReadTreasure(JsonInput input, JsonElement element, string path)
        {
            var x = new TreasureData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["look"] = (v, p) => x.Look = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["clue"] = (v, p) => x.Clue = input.Text(v, p),
                ["hidden"] = (v, p) => x.Hidden = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        private static StoneData? ReadStone(JsonInput input, JsonElement element, string path)
        {
            var x = new StoneData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["era"] = (v, p) => x.Era = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["legible"] = (v, p) => x.Legible = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        private static TreasureMapData? ReadMap(JsonInput input, JsonElement element, string path)
        {
            var x = new TreasureMapData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["item"] = (v, p) => x.Item = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["radius"] = (v, p) => x.Radius = input.Decimal(v, p),
                ["riddle"] = (v, p) => x.Riddle = input.Text(v, p),
                ["drawing"] = (v, p) => x.Drawing = input.Boolean(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["when"] = (v, p) => x.When = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        private static PuzzleData? ReadPuzzle(JsonInput input, JsonElement element, string path)
        {
            var x = new PuzzleData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["kind"] = (v, p) => x.Kind = input.Text(v, p),
                ["look"] = (v, p) => x.Look = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["solved"] = (v, p) => x.Solved = input.Text(v, p),
                ["elements"] = (v, p) => x.Elements = input.ReadLimitedList(v, p, PuzzleRules.MaxElements,
                    n => $"{n} éléments, au plus {PuzzleRules.MaxElements}.", (e, ip) => ReadElement(input, e, ip)),
                ["solution"] = (v, p) => x.Solution = Names(input, v, p, PuzzleRules.MaxSolution),
                ["when"] = (v, p) => x.When = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        private static PuzzleElementData? ReadElement(JsonInput input, JsonElement element, string path)
        {
            var x = new PuzzleElementData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["faces"] = (v, p) => x.Faces = input.Int32(v, p),
                ["initial"] = (v, p) => x.Initial = input.Int32(v, p),
                ["target"] = (v, p) => x.Target = input.Int32(v, p),
                ["links"] = (v, p) => x.Links = Names(input, v, p, PuzzleRules.MaxLinks),
                ["pair"] = (v, p) => x.Pair = input.Text(v, p),
            }) ? x : null;
        }

        private static HuntData? ReadHunt(JsonInput input, JsonElement element, string path)
        {
            var x = new HuntData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["beast"] = (v, p) => x.Beast = input.Text(v, p),
                ["steps"] = (v, p) => x.Steps = input.ReadLimitedList(v, p, ExplorationValidator.MaxSteps,
                    n => $"{n} traces, au plus {ExplorationValidator.MaxSteps}.", (e, ip) => ReadStep(input, e, ip)),
                ["den"] = (v, p) => x.Den = ReadStep(input, v, p),
                ["when"] = (v, p) => x.When = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        /// <summary>V3.24.1 (version 2) : une cloche des Sept Couronnes.</summary>
        private static BellData? ReadBell(JsonInput input, JsonElement element, string path)
        {
            var x = new BellData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["crown"] = (v, p) => x.Crown = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["tone"] = (v, p) => x.Tone = input.Int32(v, p),
                ["perch"] = (v, p) => x.Perch = input.Decimal(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["clue"] = (v, p) => x.Clue = input.Text(v, p),
                ["guardian"] = (v, p) => x.Guardian = input.Text(v, p),
                ["when"] = (v, p) => x.When = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        /// <summary>V3.24.8 (version 2) : un Écho-souvenir.</summary>
        private static EchoData? ReadEcho(JsonInput input, JsonElement element, string path)
        {
            var x = new EchoData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["witness"] = (v, p) => x.Witness = input.Text(v, p),
                ["order"] = (v, p) => x.Order = input.Int32(v, p),
                ["look"] = (v, p) => x.Look = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["lines"] = (v, p) => x.Lines = Names(input, v, p, ExplorationValidator.MaxEchoLines),
                ["clue"] = (v, p) => x.Clue = input.Text(v, p),
                ["moon"] = (v, p) => x.Moon = input.Boolean(v, p),
                ["secret"] = (v, p) => x.Secret = input.Boolean(v, p),
                ["when"] = (v, p) => x.When = ReadConditions(input, v, p),
                ["rewards"] = (v, p) => x.Rewards = ReadRewards(input, v, p),
            }) ? x : null;
        }

        /// <summary>V3.24.1 (version 2) : la salle cachée des Sept Couronnes et la place du Cerf d'Aube.</summary>
        private static CrownsData? ReadCrowns(JsonInput input, JsonElement element, string path)
        {
            var x = new CrownsData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["hall"] = (v, p) => x.Hall = input.Text(v, p),
                ["stag"] = (v, p) => x.Stag = ScenarioJsonReader.ReadPoint(input, v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
            }) ? x : null;
        }

        private static HuntStepData? ReadStep(JsonInput input, JsonElement element, string path)
        {
            var x = new HuntStepData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["kind"] = (v, p) => x.Kind = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
            }) ? x : null;
        }
    }
}
