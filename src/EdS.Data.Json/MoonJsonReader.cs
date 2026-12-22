using System;
using System.Collections.Generic;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Merchants;
using EdS.Data.Moon;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.24.7 : lecture stricte du catalogue de la lune fendue (<c>kind: "moon"</c>, <c>data/v0/world/moon.json</c>). La forme seulement
    /// (champ inconnu ou en double, mauvais type, listes bornées avant lecture ; une faille a la forme d'un événement du monde de zone) ; le
    /// reste va au validateur unique <see cref="MoonValidator"/>.
    /// </summary>
    public static class MoonJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "moon.json");

        public static MoonLoadResult ReadFile(string path, ZoneDefinition zone, ItemCatalog items, MerchantBook? merchants, TextCatalog? texts,
            StoryBook? story = null)
        {
            var report = new ValidationReport();
            return MoonValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), zone, items, merchants, texts, report, story);
        }

        public static MoonLoadResult Read(string json, ZoneDefinition zone, ItemCatalog items, MerchantBook? merchants, TextCatalog? texts,
            StoryBook? story = null)
        {
            var report = new ValidationReport();
            return MoonValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), zone, items, merchants, texts, report, story);
        }

        internal static MoonDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new MoonDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new MoonData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["zone"] = (v, p) => d.Zone = input.Text(v, p),
                    ["creatures"] = (v, p) => d.Creatures = Names(input, v, p, MoonValidator.MaxCreatures),
                    ["mistEchoes"] = (v, p) => d.MistEchoes = input.Boolean(v, p),
                    ["rifts"] = (v, p) => d.Rifts = input.ReadLimitedList(v, p, ZoneValidator.MaxEvents,
                        n => $"{n} failles, au plus {ZoneValidator.MaxEvents}.", (e, ip) => ZoneJsonReader.ReadEvent(input, e, ip)),
                    ["openMerchants"] = (v, p) => d.OpenMerchants = Names(input, v, p, MoonValidator.MaxOpenMerchants),
                    ["peddler"] = (v, p) => d.Peddler = input.Text(v, p),
                    ["signs"] = (v, p) => d.Signs = ReadSigns(input, v, p),
                    ["homes"] = (v, p) => d.Homes = input.ReadLimitedList(v, p, MoonValidator.MaxHomes,
                        n => $"{n} portes, au plus {MoonValidator.MaxHomes}.", (e, ip) => ReadHome(input, e, ip)),   // version 2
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

        private static MoonHomeData? ReadHome(JsonInput input, JsonElement element, string path)
        {
            var x = new MoonHomeData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["npc"] = (v, p) => x.Npc = input.Text(v, p),
                ["position"] = (v, p) => x.Position = ScenarioJsonReader.ReadPoint(input, v, p),
                ["words"] = (v, p) => x.Words = input.Text(v, p),   // version 3
            }) ? x : null;
        }

        private static MoonSignsData? ReadSigns(JsonInput input, JsonElement element, string path)
        {
            var x = new MoonSignsData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["red"] = (v, p) => x.Red = input.Text(v, p),
                ["omen"] = (v, p) => x.Omen = input.Text(v, p),
                ["end"] = (v, p) => x.End = input.Text(v, p),
            }) ? x : null;
        }
    }
}
