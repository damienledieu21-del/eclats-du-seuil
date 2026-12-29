using System;
using System.Collections.Generic;
using EdS.Data.Chronicle;
using EdS.Data.Collections;
using EdS.Data.Json.Text;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.24.2 : lecture stricte du catalogue de la chronique du Bourg (<c>kind: "chronicle"</c>, <c>data/v0/world/chronicle.json</c>). La
    /// forme seulement (champ inconnu ou en double, mauvais type, listes bornées avant lecture) ; le reste va au validateur unique
    /// <see cref="ChronicleValidator"/>.
    /// </summary>
    public static class ChronicleJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "chronicle.json");

        public static ChronicleLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, StoryBook? story,
            CollectionsBook? collections = null)
        {
            var report = new ValidationReport();
            return ChronicleValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), zones, texts, story, report, collections);
        }

        public static ChronicleLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, StoryBook? story,
            CollectionsBook? collections = null)
        {
            var report = new ValidationReport();
            return ChronicleValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), zones, texts, story, report, collections);
        }

        internal static ChronicleDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new ChronicleDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new ChronicleData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["board"] = (v, p) => d.Board = ReadBoard(input, v, p),
                    ["entries"] = (v, p) => d.Entries = input.ReadLimitedList(v, p, ChronicleValidator.MaxEntries,
                        n => $"{n} entrées, au plus {ChronicleValidator.MaxEntries}.", (e, ip) => ReadEntry(input, e, ip)),
                    ["marks"] = (v, p) => d.Marks = input.ReadLimitedList(v, p, ChronicleValidator.MaxMarks,
                        n => $"{n} traces, au plus {ChronicleValidator.MaxMarks}.", (e, ip) => ReadMark(input, e, ip)),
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

        private static ChronicleBoardData? ReadBoard(JsonInput input, JsonElement element, string path)
        {
            var x = new ChronicleBoardData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["at"] = (v, p) => x.At = ScenarioJsonReader.ReadPoint(input, v, p),
                ["facing"] = (v, p) => x.Facing = ScenarioJsonReader.ReadPoint(input, v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
            }) ? x : null;
        }

        private static ChronicleEntryData? ReadEntry(JsonInput input, JsonElement element, string path)
        {
            var x = new ChronicleEntryData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["fact"] = (v, p) => x.Fact = input.Text(v, p),
                ["quest"] = (v, p) => x.Quest = input.Text(v, p),
                ["exploit"] = (v, p) => x.Exploit = input.Text(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
            }) ? x : null;
        }

        private static ChronicleMarkData? ReadMark(JsonInput input, JsonElement element, string path)
        {
            var x = new ChronicleMarkData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["at"] = (v, p) => x.At = ScenarioJsonReader.ReadPoint(input, v, p),
                ["facing"] = (v, p) => x.Facing = ScenarioJsonReader.ReadPoint(input, v, p),
                ["look"] = (v, p) => x.Look = input.Text(v, p),
                ["facts"] = (v, p) => x.Facts = Names(input, v, p, ChronicleValidator.MaxConditions),
                ["notFacts"] = (v, p) => x.NotFacts = Names(input, v, p, ChronicleValidator.MaxConditions),
                ["quests"] = (v, p) => x.Quests = Names(input, v, p, ChronicleValidator.MaxConditions),
                ["notFestival"] = (v, p) => x.NotFestival = input.Text(v, p),   // version 3
            }) ? x : null;
        }
    }
}
