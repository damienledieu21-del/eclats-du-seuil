using System;
using System.Collections.Generic;
using EdS.Data.Collections;
using EdS.Data.Crafting;
using EdS.Data.Homes;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Story;
using EdS.Data.Validation;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.17 : lecture stricte du catalogue des collections (<c>kind: "collections"</c>, <c>data/v0/world/collections.json</c>). La forme
    /// seulement ; le reste va au validateur unique <see cref="CollectionsValidator"/>.
    /// </summary>
    public static class CollectionsJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "collections.json");

        public static CollectionsLoadResult ReadFile(string path, TextCatalog texts, ItemCatalog items, StoryBook? story = null, CraftingBook? crafting = null, HomeBook? home = null)
        {
            var report = new ValidationReport();
            return CollectionsValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), texts, items, story, crafting, report, home);
        }

        public static CollectionsLoadResult Read(string json, TextCatalog texts, ItemCatalog items, StoryBook? story = null, CraftingBook? crafting = null, HomeBook? home = null)
        {
            var report = new ValidationReport();
            return CollectionsValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), texts, items, story, crafting, report, home);
        }

        internal static CollectionsDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new CollectionsDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new CollectionsData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["bestiary"] = (v, p) =>
                    {
                        var b = new BestiaryData();
                        if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["thresholds"] = (e, ep) => b.Thresholds = Ints(input, e, ep, 8),
                            ["bonusPermille"] = (e, ep) => b.BonusPermille = Ints(input, e, ep, 8),
                            ["species"] = (e, ep) => b.Species = input.ReadLimitedList(e, ep, CollectionsValidator.MaxSpecies,
                                n => $"{n} espèces, au plus {CollectionsValidator.MaxSpecies}.", (x, xp) => ReadSpecies(input, x, xp)),
                        })) d.Bestiary = b;
                    },
                    ["exploits"] = (v, p) => d.Exploits = input.ReadLimitedList(v, p, CollectionsValidator.MaxExploits,
                        n => $"{n} hauts faits, au plus {CollectionsValidator.MaxExploits}.", (x, xp) => ReadExploit(input, x, xp)),
                    ["tiers"] = (v, p) => d.Tiers = input.ReadLimitedList(v, p, CollectionsValidator.MaxTiers,
                        n => $"{n} paliers, au plus {CollectionsValidator.MaxTiers}.", (x, xp) =>
                        {
                            var t = new PointTierData();
                            return input.ReadFields(x, xp, new Dictionary<string, Action<JsonElement, string>>
                            {
                                ["points"] = (e, ep) => t.Points = input.Int32(e, ep),
                                ["reward"] = (e, ep) => t.Reward = ReadReward(input, e, ep),
                            }) ? t : null;
                        }),
                    ["titles"] = (v, p) => d.Titles = input.ReadLimitedList(v, p, CollectionsValidator.MaxTitles,
                        n => $"{n} titres, au plus {CollectionsValidator.MaxTitles}.", (x, xp) => ReadNamed(input, x, xp)),
                    ["looks"] = (v, p) => d.Looks = input.ReadLimitedList(v, p, CollectionsValidator.MaxLooks,
                        n => $"{n} apparences, au plus {CollectionsValidator.MaxLooks}.", (x, xp) => ReadNamed(input, x, xp)),
                    ["books"] = (v, p) => d.Books = input.ReadLimitedList(v, p, CollectionsValidator.MaxBooks,
                        n => $"{n} livres, au plus {CollectionsValidator.MaxBooks}.", (x, xp) => ReadBook(input, x, xp)),
                    ["trophies"] = (v, p) => d.Trophies = input.ReadLimitedList(v, p, CollectionsValidator.MaxTrophies,
                        n => $"{n} trophées, au plus {CollectionsValidator.MaxTrophies}.", (x, xp) => ReadTrophy(input, x, xp)),
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static List<int?>? Ints(JsonInput input, JsonElement element, string path, int max)
        {
            if (!input.RequireKind(element, JsonValueKind.Array, path, "tableau d'entiers")) return null;
            if (element.GetArrayLength() > max) { input.Report.Add(path, ValidationCode.LimitExceeded, $"au plus {max} valeurs."); return null; }
            var list = new List<int?>();
            int i = 0;
            foreach (JsonElement e in element.EnumerateArray()) list.Add(input.Int32(e, $"{path}[{i++}]"));
            return list;
        }

        private static List<string?>? Strings(JsonInput input, JsonElement element, string path, int max, string what) =>
            input.ReadLimitedList(element, path, max, n => $"{n} {what}, au plus {max}.", (e, ep) => input.Text(e, ep));

        private static SpeciesData? ReadSpecies(JsonInput input, JsonElement element, string path)
        {
            var s = new SpeciesData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => s.Id = input.Text(v, p),
                ["name"] = (v, p) => s.Name = input.Text(v, p),
                ["group"] = (v, p) => s.Group = input.Text(v, p),
                ["creatures"] = (v, p) => s.Creatures = Strings(input, v, p, CollectionsValidator.MaxCreatures, "créatures"),
                ["habitat"] = (v, p) => s.Habitat = input.Text(v, p),
                ["lore"] = (v, p) => s.Lore = input.Text(v, p),
                ["weakness"] = (v, p) => s.Weakness = input.Text(v, p),
                ["loot"] = (v, p) => s.Loot = Strings(input, v, p, CollectionsValidator.MaxLoot, "objets"),
                ["title"] = (v, p) => s.Title = input.Text(v, p),
                ["thresholds"] = (v, p) => s.Thresholds = Ints(input, v, p, 8),   // V3.22 (version 3) : paliers propres
            }) ? s : null;
        }

        private static ExploitData? ReadExploit(JsonInput input, JsonElement element, string path)
        {
            var x = new ExploitData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["category"] = (v, p) => x.Category = input.Text(v, p),
                ["points"] = (v, p) => x.Points = input.Int32(v, p),
                ["hidden"] = (v, p) => x.Hidden = input.Boolean(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
                ["hint"] = (v, p) => x.Hint = input.Text(v, p),
                ["when"] = (v, p) =>
                {
                    var c = new ConditionData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["fact"] = (e, ep) => c.Fact = input.Text(e, ep),
                        ["facts"] = (e, ep) => c.Facts = Strings(input, e, ep, CollectionsValidator.MaxConditionIds, "faits"),
                        ["quest"] = (e, ep) => c.Quest = input.Text(e, ep),
                        ["quests"] = (e, ep) => c.Quests = Strings(input, e, ep, CollectionsValidator.MaxConditionIds, "quêtes"),
                        ["metric"] = (e, ep) => c.Metric = input.Text(e, ep),
                        ["species"] = (e, ep) => c.Species = input.Text(e, ep),
                        ["profession"] = (e, ep) => c.Profession = input.Text(e, ep),
                        ["trophy"] = (e, ep) => c.Trophy = input.Text(e, ep),
                        ["book"] = (e, ep) => c.Book = input.Text(e, ep),
                        ["atLeast"] = (e, ep) => c.AtLeast = input.Int64(e, ep),
                    })) x.When = c;
                },
                ["reward"] = (v, p) => x.Reward = ReadReward(input, v, p),
            }) ? x : null;
        }

        private static RewardData? ReadReward(JsonInput input, JsonElement element, string path)
        {
            var r = new RewardData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["title"] = (v, p) => r.Title = input.Text(v, p),
                ["look"] = (v, p) => r.Look = input.Text(v, p),
                ["slots"] = (v, p) => r.Slots = input.Int32(v, p),
                ["piece"] = (v, p) => r.Piece = input.Text(v, p),   // V3.24.9 (version 4)
            }) ? r : null;
        }

        private static NamedData? ReadNamed(JsonInput input, JsonElement element, string path)
        {
            var n = new NamedData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => n.Id = input.Text(v, p),
                ["name"] = (v, p) => n.Name = input.Text(v, p),
            }) ? n : null;
        }

        private static BookData? ReadBook(JsonInput input, JsonElement element, string path)
        {
            var b = new BookData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => b.Id = input.Text(v, p),
                ["item"] = (v, p) => b.Item = input.Text(v, p),
                ["title"] = (v, p) => b.Title = input.Text(v, p),
                ["author"] = (v, p) => b.Author = input.Text(v, p),
                ["category"] = (v, p) => b.Category = input.Text(v, p),
                ["pages"] = (v, p) => b.Pages = Strings(input, v, p, CollectionsValidator.MaxPages, "pages"),
            }) ? b : null;
        }

        private static TrophyData? ReadTrophy(JsonInput input, JsonElement element, string path)
        {
            var t = new TrophyData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => t.Id = input.Text(v, p),
                ["name"] = (v, p) => t.Name = input.Text(v, p),
                ["fact"] = (v, p) => t.Fact = input.Text(v, p),
                ["item"] = (v, p) => t.Item = input.Text(v, p),
                ["piece"] = (v, p) => t.Piece = input.Text(v, p),
                ["title"] = (v, p) => t.Title = input.Text(v, p),
            }) ? t : null;
        }
    }
}
