using System;
using System.Collections.Generic;
using EdS.Data.Guild;
using EdS.Data.Json.Text;
using EdS.Data.Rares;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.22 : lecture stricte du catalogue des créatures rares nommées (<c>kind: "rares"</c>, <c>data/v0/world/rares.json</c>). La forme
    /// seulement (champ inconnu ou en double, mauvais type, listes bornées avant lecture) ; le reste va au validateur unique
    /// <see cref="RaresValidator"/>.
    /// </summary>
    public static class RaresJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "rares.json");

        public static RaresLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, GuildBook? guild, bool skipUnlinked = false,
            int maxLevel = 100)
        {
            var report = new ValidationReport();
            return RaresValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), zones, texts, guild, report, skipUnlinked, maxLevel);
        }

        public static RaresLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, GuildBook? guild, bool skipUnlinked = false)
        {
            var report = new ValidationReport();
            return RaresValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), zones, texts, guild, report, skipUnlinked);
        }

        /// <summary>
        /// Faits que le catalogue fait apprendre (la première victoire sur chaque rare), pour l'histoire et les collections qui les nomment ;
        /// fichier absent : aucun. Seuls les faits bien formés comptent (le validateur dit le reste).
        /// </summary>
        public static IReadOnlyList<string> DeclaredFacts(string path)
        {
            if (!System.IO.File.Exists(path)) return Array.Empty<string>();
            var report = new ValidationReport();
            RaresDocument d = ReadDocument(JsonInput.ReadFile(path, report), report);
            var facts = new List<string>();
            foreach (RareData? x in d.Data?.Rares ?? new List<RareData?>())
                if (x?.Fact is string f && StoryValidator.IsFactId(f)) facts.Add(f);
            return facts;
        }

        internal static RaresDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new RaresDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new RaresData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["rares"] = (v, p) => d.Rares = input.ReadLimitedList(v, p, RaresValidator.MaxRares, n => $"{n} rares, au plus {RaresValidator.MaxRares}.",
                        (e, ip) => ReadRare(input, e, ip)),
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

        private static RareData? ReadRare(JsonInput input, JsonElement element, string path)
        {
            var x = new RareData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["creature"] = (v, p) => x.Creature = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["epithet"] = (v, p) => x.Epithet = input.Text(v, p),
                ["lore"] = (v, p) => x.Lore = input.Text(v, p),
                ["clue"] = (v, p) => x.Clue = input.Text(v, p),
                ["when"] = (v, p) => x.When = ReadWhen(input, v, p),
                ["chancePercent"] = (v, p) => x.ChancePercent = input.Int32(v, p),
                ["fact"] = (v, p) => x.Fact = input.Text(v, p),
                ["contract"] = (v, p) => x.Contract = input.Text(v, p),
            }) ? x : null;
        }

        private static RareWhenData? ReadWhen(JsonInput input, JsonElement element, string path)
        {
            var x = new RareWhenData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["phases"] = (v, p) => x.Phases = Names(input, v, p, 8),
                ["weather"] = (v, p) => x.Weather = Names(input, v, p, 8),
                ["seasons"] = (v, p) => x.Seasons = Names(input, v, p, 8),
                ["facts"] = (v, p) => x.Facts = Names(input, v, p, 16),
                ["level"] = (v, p) => x.Level = input.Int32(v, p),
            }) ? x : null;
        }
    }
}
