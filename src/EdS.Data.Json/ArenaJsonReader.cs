using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Arena;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.22 : lecture stricte de l'arène du camp (<c>kind: "arena"</c>, <c>data/v0/world/arena.json</c>) et de son scénario des combattants
    /// (<c>scenario</c>, dans le dossier des scénarios, validé par le validateur des scénarios ; introuvable ou refusé : signalé au chemin
    /// <c>$.data.scenario</c>). La forme seulement ; le reste va au validateur unique <see cref="ArenaValidator"/>.
    /// </summary>
    public static class ArenaJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "arena.json");

        public static ArenaLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, StoryBook? story, TextCatalog? texts,
            string scenariosDirectory, GameData data, int maxLevel = 100)
        {
            var report = new ValidationReport();
            ArenaDocument document = ReadDocument(JsonInput.ReadFile(path, report), report);
            return ArenaValidator.Validate(document, zones, Fighters(document, scenariosDirectory, data, report), items, story, texts, report, maxLevel);
        }

        public static ArenaLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, StoryBook? story, TextCatalog? texts,
            string scenariosDirectory, GameData data)
        {
            var report = new ValidationReport();
            ArenaDocument document = ReadDocument(JsonInput.Utf8(json, report), report);
            return ArenaValidator.Validate(document, zones, Fighters(document, scenariosDirectory, data, report), items, story, texts, report);
        }

        /// <summary>Faits que l'arène fait apprendre (première victoire de chaque épreuve), pour l'histoire et les collections ; fichier absent : aucun.</summary>
        public static IReadOnlyList<string> DeclaredFacts(string path)
        {
            if (!System.IO.File.Exists(path)) return Array.Empty<string>();
            var report = new ValidationReport();
            ArenaDocument d = ReadDocument(JsonInput.ReadFile(path, report), report);
            var facts = new List<string>();
            foreach (ChallengeData? c in d.Data?.Challenges ?? new List<ChallengeData?>())
                if (c?.Id is string id && id.Length <= 48 && StoryValidator.IsFactId(ArenaBook.FactOf(id))) facts.Add(ArenaBook.FactOf(id));
            return facts;
        }

        /// <summary>Zone de l'arène d'après son fichier, sans le valider (null : illisible ou absente).</summary>
        public static string? ZoneOf(string path)
        {
            if (!System.IO.File.Exists(path)) return null;
            var report = new ValidationReport();
            return ReadDocument(JsonInput.ReadFile(path, report), report).Data?.Zone;
        }

        private static CombatSetup? Fighters(ArenaDocument document, string scenariosDirectory, GameData data, ValidationReport report)
        {
            if (scenariosDirectory is null) throw new ArgumentNullException(nameof(scenariosDirectory));
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (!(document.Data?.Scenario is string name) || !ZoneValidator.IsScenarioPath(name)) return null;
            ScenarioLoadResult loaded = ScenarioJsonReader.ReadFile(System.IO.Path.Combine(scenariosDirectory, name + ".json"), data);
            if (loaded.Setup is null)
                report.Add("$.data.scenario", ValidationCode.InvalidValue,
                    $"scénario des combattants « {name} » refusé : {loaded.Report.Errors.FirstOrDefault()?.ToString() ?? "illisible"}");
            return loaded.Setup;
        }

        internal static ArenaDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new ArenaDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new ArenaData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["zone"] = (v, p) => d.Zone = input.Text(v, p),
                    ["master"] = (v, p) => d.Master = input.Text(v, p),
                    ["name"] = (v, p) => d.Name = input.Text(v, p),
                    ["unlock"] = (v, p) => d.Unlock = input.ReadLimitedList(v, p, ArenaValidator.MaxUnlock, n => $"{n} faits, au plus {ArenaValidator.MaxUnlock}.",
                        (e, ip) => input.Text(e, ip)),
                    ["scenario"] = (v, p) => d.Scenario = input.Text(v, p),
                    ["spots"] = (v, p) => d.Spots = input.ReadLimitedList(v, p, ArenaValidator.MaxSpots, n => $"{n} places, au plus {ArenaValidator.MaxSpots}.",
                        (e, ip) => ScenarioJsonReader.ReadPoint(input, e, ip)),
                    ["pauseMs"] = (v, p) => d.PauseMs = input.Int64(v, p),
                    ["challenges"] = (v, p) => d.Challenges = input.ReadLimitedList(v, p, ArenaValidator.MaxChallenges,
                        n => $"{n} épreuves, au plus {ArenaValidator.MaxChallenges}.", (e, ip) => ReadChallenge(input, e, ip)),
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static ChallengeData? ReadChallenge(JsonInput input, JsonElement element, string path)
        {
            var x = new ChallengeData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["kind"] = (v, p) => x.Kind = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["level"] = (v, p) => x.Level = input.Int32(v, p),
                ["fee"] = (v, p) => x.Fee = input.Int64(v, p),
                ["limitMs"] = (v, p) => x.LimitMs = input.Int64(v, p),
                ["requires"] = (v, p) => x.Requires = input.Text(v, p),
                ["waves"] = (v, p) => x.Waves = input.ReadLimitedList(v, p, ArenaValidator.MaxWaves, n => $"{n} vagues, au plus {ArenaValidator.MaxWaves}.",
                    (e, ip) => input.ReadLimitedList(e, ip, ArenaValidator.MaxSpots, n => $"{n} combattants, au plus {ArenaValidator.MaxSpots}.",
                        (ee, eip) => input.Text(ee, eip))),
                ["first"] = (v, p) => x.First = ReadReward(input, v, p),
                ["again"] = (v, p) => x.Again = ReadReward(input, v, p),
            }) ? x : null;
        }

        private static ArenaRewardData? ReadReward(JsonInput input, JsonElement element, string path)
        {
            var x = new ArenaRewardData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["money"] = (v, p) => x.Money = input.Int64(v, p),
                ["xp"] = (v, p) => x.Xp = input.Int64(v, p),
                ["items"] = (v, p) => x.Items = input.ReadLimitedList(v, p, ArenaValidator.MaxItems, n => $"{n} objets, au plus {ArenaValidator.MaxItems}.",
                    (e, ip) => ReadItem(input, e, ip)),
            }) ? x : null;
        }

        private static ArenaItemData? ReadItem(JsonInput input, JsonElement element, string path)
        {
            var x = new ArenaItemData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["item"] = (v, p) => x.Item = input.Text(v, p),
                ["count"] = (v, p) => x.Count = input.Int32(v, p),
            }) ? x : null;
        }
    }
}
