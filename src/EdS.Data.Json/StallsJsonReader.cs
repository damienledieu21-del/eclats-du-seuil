using System;
using System.Collections.Generic;
using EdS.Data.Json.Text;
using EdS.Data.Stalls;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.24.6 : lecture stricte du catalogue des échoppes d'artisan (<c>kind: "stalls"</c>, <c>data/v0/world/stalls.json</c>). La forme
    /// seulement (champ inconnu ou en double, mauvais type, listes bornées avant lecture) ; le reste va au validateur unique
    /// <see cref="StallsValidator"/>.
    /// </summary>
    public static class StallsJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "stalls.json");

        public static StallsLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, StallsReferences? references)
        {
            var report = new ValidationReport();
            return StallsValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), zones, references, report);
        }

        public static StallsLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, StallsReferences? references)
        {
            var report = new ValidationReport();
            return StallsValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), zones, references, report);
        }

        /// <summary>
        /// V3.25.3 : faits que les grandes commandes du fichier <paramref name="path"/> font apprendre (pièce là, pièce de ta main, village), pour
        /// la validation de l'histoire, lue avant elles (<see cref="RebuildJsonReader.DeclaredFacts"/>) ; vide sans fichier. Rien n'est validé ici.
        /// </summary>
        public static IReadOnlyList<string> DeclaredFacts(string path)
        {
            if (!System.IO.File.Exists(path)) return Array.Empty<string>();
            var report = new ValidationReport();
            StallsDocument d = ReadDocument(JsonInput.ReadFile(path, report), report);
            var facts = new List<string>();
            foreach (StallGrandOrderData? o in d.Data?.Grand ?? new List<StallGrandOrderData?>())
            {
                foreach (StallGrandPartData? x in o?.Parts ?? new List<StallGrandPartData?>())
                {
                    if (x?.Fact != null) facts.Add(x.Fact);
                    if (x?.Hand != null) facts.Add(x.Hand);
                }
                if (o?.Village?.Fact != null) facts.Add(o.Village.Fact);
            }
            return facts;
        }

        internal static StallsDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new StallsDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new StallsData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["quality"] = (v, p) =>
                    {
                        var q = new StallQualityData();
                        if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["superior"] = (x, xp) => q.Superior = input.Int32(x, xp),
                            ["masterwork"] = (x, xp) => q.Masterwork = input.Int32(x, xp),
                        })) d.Quality = q;
                    },
                    ["provost"] = (v, p) => d.Provost = input.Text(v, p),   // V3.24.6b (version 2) : le prévôt du marché
                    ["stalls"] = (v, p) => d.Stalls = input.ReadLimitedList(v, p, StallsValidator.MaxStalls,
                        n => $"{n} échoppes, au plus {StallsValidator.MaxStalls}.", (e, ip) => ReadStall(input, e, ip)),
                    ["cross"] = (v, p) =>   // V3.24.6d (version 4) : commandes croisées
                    {
                        var c = new StallCrossData();
                        if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["percent"] = (x, xp) => c.Percent = input.Int32(x, xp),
                            ["orders"] = (x, xp) => c.Orders = input.ReadLimitedList(x, xp, StallsValidator.MaxCrossOrders,
                                n => $"{n} commandes croisées, au plus {StallsValidator.MaxCrossOrders}.", (e, ip) => ReadCross(input, e, ip)),
                        })) d.Cross = c;
                    },
                    ["grand"] = (v, p) => d.Grand = input.ReadLimitedList(v, p, StallsValidator.MaxGrandOrders,   // V3.25.3 (version 5)
                        n => $"{n} grandes commandes, au plus {StallsValidator.MaxGrandOrders}.", (e, ip) => ReadGrand(input, e, ip)),
                    ["clients"] = (v, p) => d.Clients = ReadClients(input, v, p),   // V3.30.0 (version 6) : clients qui négocient, habitués
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static StallClientsData? ReadClients(JsonInput input, JsonElement element, string path)
        {
            var c = new StallClientsData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["hagglePercent"] = (v, p) => c.HagglePercent = input.Int32(v, p),
                ["seconds"] = (v, p) => c.Seconds = input.Int32(v, p),
                ["discountPercent"] = (v, p) => c.DiscountPercent = input.Int32(v, p),
                ["premiumPercent"] = (v, p) => c.PremiumPercent = input.Int32(v, p),
                ["regularPercent"] = (v, p) => c.RegularPercent = input.Int32(v, p),
                ["regulars"] = (v, p) => c.Regulars = input.ReadLimitedList(v, p, StallClientsValidator.MaxRegulars,
                    n => $"{n} habitués, au plus {StallClientsValidator.MaxRegulars}.", (e, ip) =>
                    {
                        var x = new StallRegularData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (y, yp) => x.Id = input.Text(y, yp),
                            ["name"] = (y, yp) => x.Name = input.Text(y, yp),
                            ["temper"] = (y, yp) => x.Temper = input.Text(y, yp),
                            ["look"] = (y, yp) => x.Look = input.Text(y, yp),
                        }) ? x : null;
                    }),
            }) ? c : null;
        }

        private static ArtisanStallData? ReadStall(JsonInput input, JsonElement element, string path)
        {
            var x = new ArtisanStallData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["profession"] = (v, p) => x.Profession = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["at"] = (v, p) => x.At = ScenarioJsonReader.ReadPoint(input, v, p),
                ["facing"] = (v, p) => x.Facing = ScenarioJsonReader.ReadPoint(input, v, p),
                ["rent"] = (v, p) => x.Rent = input.Int64(v, p),
                ["clerk"] = (v, p) => x.Clerk = input.Text(v, p),
                ["clerkDaily"] = (v, p) => x.ClerkDaily = input.Int32(v, p),
                ["dailyCap"] = (v, p) => x.DailyCap = input.Int64(v, p),
                ["open"] = (v, p) => x.Open = input.Text(v, p),
                ["close"] = (v, p) => x.Close = input.Text(v, p),
                ["reputation"] = (v, p) =>
                {
                    var r = new StallReputationData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["sale"] = (y, yp) => r.Sale = input.Int32(y, yp),
                        ["villagers"] = (y, yp) => r.Villagers = input.Int32(y, yp),
                    })) x.Reputation = r;
                },
                ["tiers"] = (v, p) => x.Tiers = input.ReadLimitedList(v, p, StallsValidator.MaxTiers,
                    n => $"{n} paliers, au plus {StallsValidator.MaxTiers}.", (e, ip) => ReadTier(input, e, ip)),
                ["demand"] = (v, p) => x.Demand = ReadDemand(input, v, p),
                ["goods"] = (v, p) => x.Goods = input.ReadLimitedList(v, p, StallsValidator.MaxGoods,
                    n => $"{n} pièces, au plus {StallsValidator.MaxGoods}.", (e, ip) => ReadGood(input, e, ip)),
                ["orderPercent"] = (v, p) => x.OrderPercent = input.Int32(v, p),
                ["orders"] = (v, p) => x.Orders = input.ReadLimitedList(v, p, StallsValidator.MaxOrders,
                    n => $"{n} commandes, au plus {StallsValidator.MaxOrders}.", (e, ip) => ReadOrder(input, e, ip)),
            }) ? x : null;
        }

        private static StallTierData? ReadTier(JsonInput input, JsonElement element, string path)
        {
            var x = new StallTierData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["floor"] = (v, p) => x.Floor = input.Int32(v, p),
                ["slots"] = (v, p) => x.Slots = input.Int32(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
            }) ? x : null;
        }

        private static StallDemandData? ReadDemand(JsonInput input, JsonElement element, string path)
        {
            var x = new StallDemandData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["base"] = (v, p) => x.Base = input.Int32(v, p),
                ["marketDay"] = (v, p) => x.MarketDay = input.Int32(v, p),
                ["festival"] = (v, p) => x.Festival = input.Int32(v, p),
                ["max"] = (v, p) => x.Max = input.Int32(v, p),
                ["rainyPercent"] = (v, p) => x.RainyPercent = input.Int32(v, p),
                ["stormyPercent"] = (v, p) => x.StormyPercent = input.Int32(v, p),
                ["twoPercent"] = (v, p) => x.TwoPercent = input.Int32(v, p),
                ["fallbackPercent"] = (v, p) => x.FallbackPercent = input.Int32(v, p),
                ["seasons"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « saison : pour cent »")) return;
                    var list = new List<KeyValuePair<string, int?>>();
                    foreach (JsonProperty s in input.UniqueProperties(v, p))
                        list.Add(new KeyValuePair<string, int?>(s.Name, input.Int32(s.Value, p + "." + s.Name)));
                    x.Seasons = list;
                },
            }) ? x : null;
        }

        private static StallGoodData? ReadGood(JsonInput input, JsonElement element, string path)
        {
            var x = new StallGoodData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["item"] = (v, p) => x.Item = input.Text(v, p),
                ["price"] = (v, p) => x.Price = input.Int64(v, p),
                ["weight"] = (v, p) => x.Weight = input.Int32(v, p),
                ["freshPercent"] = (v, p) => x.FreshPercent = input.Int32(v, p),   // V3.24.6d (version 4)
            }) ? x : null;
        }

        /// <summary>V3.24.6d (version 4) : une commande croisée.</summary>
        private static StallCrossOrderData? ReadCross(JsonInput input, JsonElement element, string path)
        {
            var x = new StallCrossOrderData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["from"] = (v, p) => x.From = input.Text(v, p),
                ["parts"] = (v, p) => x.Parts = input.ReadLimitedList(v, p, StallsValidator.MaxCrossParts,
                    n => $"{n} parts, au plus {StallsValidator.MaxCrossParts}.", (e, ip) =>
                    {
                        var part = new StallCrossPartData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["stall"] = (y, yp) => part.Stall = input.Text(y, yp),
                            ["item"] = (y, yp) => part.Item = input.Text(y, yp),
                            ["count"] = (y, yp) => part.Count = input.Int32(y, yp),
                        }) ? part : null;
                    }),
                ["days"] = (v, p) => x.Days = input.Int32(v, p),
                ["reward"] = (v, p) => x.Reward = input.Int64(v, p),
                ["reputation"] = (v, p) => x.Reputation = input.Int32(v, p),
                ["weight"] = (v, p) => x.Weight = input.Int32(v, p),
                ["seasons"] = (v, p) => x.Seasons = input.ReadLimitedList(v, p, StallsValidator.MaxSeasons,
                    n => $"{n} saisons, au plus {StallsValidator.MaxSeasons}.", (e, ip) => input.Text(e, ip)),
                ["facts"] = (v, p) => x.Facts = input.ReadLimitedList(v, p, StallsValidator.MaxOrderFacts,
                    n => $"{n} faits, au plus {StallsValidator.MaxOrderFacts}.", (e, ip) => input.Text(e, ip)),
                ["pausedBy"] = (v, p) => x.PausedBy = input.Text(v, p),   // V3.25.3 (version 5)
            }) ? x : null;
        }

        /// <summary>V3.25.3 (version 5) : une grande commande.</summary>
        private static StallGrandOrderData? ReadGrand(JsonInput input, JsonElement element, string path)
        {
            var x = new StallGrandOrderData();
            List<string?>? Facts(JsonElement v, string p) => input.ReadLimitedList(v, p, StallsValidator.MaxOrderFacts,
                n => $"{n} faits, au plus {StallsValidator.MaxOrderFacts}.", (e, ip) => input.Text(e, ip));
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["from"] = (v, p) => x.From = input.Text(v, p),
                ["facts"] = (v, p) => x.Facts = Facts(v, p),
                ["notFacts"] = (v, p) => x.NotFacts = Facts(v, p),
                ["village"] = (v, p) =>
                {
                    var g = new StallGrandVillageData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["festival"] = (y, yp) => g.Festival = input.Text(y, yp),
                        ["lane"] = (y, yp) => g.Lane = input.Text(y, yp),
                        ["days"] = (y, yp) => g.Days = input.Int32(y, yp),
                        ["fact"] = (y, yp) => g.Fact = input.Text(y, yp),
                    })) x.Village = g;
                },
                ["parts"] = (v, p) => x.Parts = input.ReadLimitedList(v, p, StallsValidator.MaxCrossParts,
                    n => $"{n} parts, au plus {StallsValidator.MaxCrossParts}.", (e, ip) =>
                    {
                        var part = new StallGrandPartData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["stall"] = (y, yp) => part.Stall = input.Text(y, yp),
                            ["item"] = (y, yp) => part.Item = input.Text(y, yp),
                            ["count"] = (y, yp) => part.Count = input.Int32(y, yp),
                            ["needed"] = (y, yp) => part.Needed = input.Boolean(y, yp),
                            ["reward"] = (y, yp) => part.Reward = input.Int64(y, yp),
                            ["reputation"] = (y, yp) => part.Reputation = input.Int32(y, yp),
                            ["fact"] = (y, yp) => part.Fact = input.Text(y, yp),
                            ["hand"] = (y, yp) => part.Hand = input.Text(y, yp),
                        }) ? part : null;
                    }),
            }) ? x : null;
        }

        private static StallOrderData? ReadOrder(JsonInput input, JsonElement element, string path)
        {
            var x = new StallOrderData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["from"] = (v, p) => x.From = input.Text(v, p),
                ["item"] = (v, p) => x.Item = input.Text(v, p),
                ["count"] = (v, p) => x.Count = input.Int32(v, p),
                ["quality"] = (v, p) => x.Quality = input.Text(v, p),
                ["days"] = (v, p) => x.Days = input.Int32(v, p),
                ["reward"] = (v, p) => x.Reward = input.Int64(v, p),
                ["reputation"] = (v, p) => x.Reputation = input.Int32(v, p),
                ["weight"] = (v, p) => x.Weight = input.Int32(v, p),
                ["pausedBy"] = (v, p) => x.PausedBy = input.Text(v, p),   // V3.25.3 (version 5)
                ["festival"] = (v, p) => x.Festival = input.Text(v, p),
                ["activity"] = (v, p) => x.Activity = input.Text(v, p),
                ["seasons"] = (v, p) => x.Seasons = input.ReadLimitedList(v, p, StallsValidator.MaxSeasons,
                    n => $"{n} saisons, au plus {StallsValidator.MaxSeasons}.", (e, ip) => input.Text(e, ip)),
                ["facts"] = (v, p) => x.Facts = input.ReadLimitedList(v, p, StallsValidator.MaxOrderFacts,   // V3.24.6c (version 3)
                    n => $"{n} faits, au plus {StallsValidator.MaxOrderFacts}.", (e, ip) => input.Text(e, ip)),
            }) ? x : null;
        }
    }
}
