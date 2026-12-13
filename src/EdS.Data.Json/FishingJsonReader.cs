using System;
using System.Collections.Generic;
using EdS.Data.Fishing;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// Pêche et carnet : lecture stricte de la pêche (<c>kind: "fishing"</c>, <c>data/v0/world/fishing.json</c>). La forme seulement ; le reste
    /// va au validateur unique <see cref="FishingValidator"/>.
    /// </summary>
    public static class FishingJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "fishing.json");

        public static FishingLoadResult ReadFile(string path, TextCatalog texts, ZoneDefinition zone, ItemCatalog items)
        {
            var report = new ValidationReport();
            return FishingValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), texts, zone, items, report);
        }

        public static FishingLoadResult Read(string json, TextCatalog texts, ZoneDefinition zone, ItemCatalog items)
        {
            var report = new ValidationReport();
            return FishingValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), texts, zone, items, report);
        }

        internal static FishingDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new FishingDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new FishingData();
                List<string?>? Texts(JsonElement v, string p, int max) => input.ReadLimitedList(v, p, max, n => $"{n} entrées, au plus {max}.", (e, ip) => input.Text(e, ip));
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["biteMinMs"] = (v, p) => d.BiteMinMs = input.Int64(v, p),
                    ["biteMaxMs"] = (v, p) => d.BiteMaxMs = input.Int64(v, p),
                    ["windowMs"] = (v, p) => d.WindowMs = input.Int64(v, p),
                    ["range"] = (v, p) => d.Range = input.Decimal(v, p),
                    ["spots"] = (v, p) => d.Spots = input.ReadLimitedList(v, p, FishingValidator.MaxSpots, n => $"{n} postes, au plus {FishingValidator.MaxSpots}.", (e, ip) =>
                    {
                        var s = new FishingSpotData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (v2, p2) => s.Id = input.Text(v2, p2),
                            ["name"] = (v2, p2) => s.Name = input.Text(v2, p2),
                            ["position"] = (v2, p2) => s.Position = ScenarioJsonReader.ReadPoint(input, v2, p2),
                            ["fish"] = (v2, p2) => s.Fish = Texts(v2, p2, FishingValidator.MaxFish),
                            ["passage"] = (v2, p2) => s.Passage = input.Text(v2, p2),   // V3.23 (schéma 2) : pêche sous la glace
                        }) ? s : null;
                    }),
                    ["fish"] = (v, p) => d.Fish = input.ReadLimitedList(v, p, FishingValidator.MaxFish, n => $"{n} espèces, au plus {FishingValidator.MaxFish}.", (e, ip) =>
                    {
                        var f = new FishData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (v2, p2) => f.Item = input.Text(v2, p2),
                            ["weight"] = (v2, p2) => f.Weight = input.Int32(v2, p2),
                            ["minCm"] = (v2, p2) => f.MinCm = input.Int32(v2, p2),
                            ["maxCm"] = (v2, p2) => f.MaxCm = input.Int32(v2, p2),
                            ["seasons"] = (v2, p2) => f.Seasons = Texts(v2, p2, 4),
                            ["phases"] = (v2, p2) => f.Phases = Texts(v2, p2, 4),
                        }) ? f : null;
                    }),
                    ["baits"] = (v, p) => d.Baits = Texts(v, p, FishingValidator.MaxBaits),   // décision de Damien du 15 novembre 2026
                    ["contest"] = (v, p) =>   // V3.23 (schéma 2) : concours de pêche du lac
                    {
                        var c = new FishingContestData();
                        if (!input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (v2, p2) => c.Id = input.Text(v2, p2),
                            ["name"] = (v2, p2) => c.Name = input.Text(v2, p2),
                            ["everyDays"] = (v2, p2) => c.EveryDays = input.Int32(v2, p2),
                            ["day"] = (v2, p2) => c.Day = input.Int32(v2, p2),
                            ["fromMinute"] = (v2, p2) => c.FromMinute = input.Int32(v2, p2),
                            ["toMinute"] = (v2, p2) => c.ToMinute = input.Int32(v2, p2),
                            ["spots"] = (v2, p2) => c.Spots = Texts(v2, p2, FishingValidator.MaxSpots),
                            ["judge"] = (v2, p2) => c.Judge = ScenarioJsonReader.ReadPoint(input, v2, p2),
                            ["rivals"] = (v2, p2) => c.Rivals = input.ReadLimitedList(v2, p2, FishingValidator.MaxRivals, n => $"{n} pêcheurs, au plus {FishingValidator.MaxRivals}.", (e, ip) =>
                            {
                                var x = new FishingRivalData();
                                return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["name"] = (v3, p3) => x.Name = input.Text(v3, p3),
                                    ["minCm"] = (v3, p3) => x.MinCm = input.Int32(v3, p3),
                                    ["maxCm"] = (v3, p3) => x.MaxCm = input.Int32(v3, p3),
                                }) ? x : null;
                            }),
                            ["prizes"] = (v2, p2) => c.Prizes = input.ReadLimitedList(v2, p2, FishingValidator.MaxPrizes, n => $"{n} prix, au plus {FishingValidator.MaxPrizes}.", (e, ip) =>
                            {
                                var x = new FishingPrizeData();
                                return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["money"] = (v3, p3) => x.Money = input.Int64(v3, p3),
                                    ["items"] = (v3, p3) => x.Items = input.ReadLimitedList(v3, p3, FishingValidator.MaxPrizeItems, n => $"{n} objets, au plus {FishingValidator.MaxPrizeItems}.", (e4, ip4) =>
                                    {
                                        var it = new FishingPrizeItemData();
                                        return input.ReadFields(e4, ip4, new Dictionary<string, Action<JsonElement, string>>
                                        {
                                            ["item"] = (v5, p5) => it.Item = input.Text(v5, p5),
                                            ["count"] = (v5, p5) => it.Count = input.Int32(v5, p5),
                                        }) ? it : null;
                                    }),
                                }) ? x : null;
                            }),
                        })) return;
                        d.Contest = c;
                    },
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }
    }
}
