using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Json.Text;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Items;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.21 : lecture stricte du catalogue des donjons (<c>kind: "dungeons"</c>, <c>data/v0/world/dungeons.json</c>) : réveil renforcé,
    /// donjons, pièges, portes fermées. La forme seulement (champ inconnu ou en double, mauvais type, listes bornées avant lecture) ; les
    /// scénarios des pièges sont lus par le lecteur des scénarios (validateur des scénarios) ; le reste va au validateur unique
    /// <see cref="DungeonValidator"/>.
    /// </summary>
    public static class DungeonJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "dungeons.json");

        /// <param name="scenariosDirectory">Dossier des scénarios (« scenarios ») : ceux des pièges y sont lus.</param>
        /// <param name="skipUnlinked">Données d'essai réduites : ce qui est dans une zone non reliée est laissé de côté.</param>
        public static DungeonLoadResult ReadFile(string path, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts, string scenariosDirectory,
            GameData data, ExplorationBook? exploration, bool skipUnlinked = false)
        {
            var report = new ValidationReport();
            DungeonDocument document = ReadDocument(JsonInput.ReadFile(path, report), report);
            return DungeonValidator.Validate(document, zones, items, texts, Scenarios(document, scenariosDirectory, data, zones, skipUnlinked), exploration, report, skipUnlinked);
        }

        public static DungeonLoadResult Read(string json, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts, string scenariosDirectory,
            GameData data, ExplorationBook? exploration)
        {
            var report = new ValidationReport();
            DungeonDocument document = ReadDocument(JsonInput.Utf8(json, report), report);
            return DungeonValidator.Validate(document, zones, items, texts, Scenarios(document, scenariosDirectory, data, zones, false), exploration, report);
        }

        /// <summary>Les scénarios nommés par les pièges, lus une fois chacun (un nom mal formé n'est pas lu : le validateur le refuse).</summary>
        private static IReadOnlyDictionary<string, ScenarioLoadResult> Scenarios(DungeonDocument document, string directory, GameData data,
            IReadOnlyList<ZoneDefinition> zones, bool skipUnlinked)
        {
            if (directory is null) throw new ArgumentNullException(nameof(directory));
            if (data is null) throw new ArgumentNullException(nameof(data));
            var result = new Dictionary<string, ScenarioLoadResult>(StringComparer.Ordinal);
            if (document.Data?.Traps is null) return result;
            foreach (TrapData? t in document.Data.Traps)
            {
                if (t?.Scenario is not string name || result.ContainsKey(name) || !DungeonValidator.ScenarioName.IsMatch(name)) continue;
                if (skipUnlinked && (t.Zone is null || zones.All(z => z.Id != t.Zone))) continue;
                string file = System.IO.Path.Combine(directory, name + ".json");
                if (System.IO.File.Exists(file)) result[name] = ScenarioJsonReader.ReadFile(file, data);
            }
            return result;
        }

        internal static DungeonDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new DungeonDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new DungeonCatalogData();
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["erance"] = (v, p) => d.Erance = ReadErance(input, v, p),
                    ["heroic"] = (v, p) => d.Heroic = ReadHeroic(input, v, p),   // V3.24.4 (version 2)
                    ["dungeons"] = (v, p) => d.Dungeons = input.ReadLimitedList(v, p, DungeonValidator.MaxDungeons, n => $"{n} donjons, au plus {DungeonValidator.MaxDungeons}.", (e, ip) => ReadDungeon(input, e, ip)),
                    ["traps"] = (v, p) => d.Traps = input.ReadLimitedList(v, p, DungeonValidator.MaxTraps, n => $"{n} pièges, au plus {DungeonValidator.MaxTraps}.", (e, ip) => ReadTrap(input, e, ip)),
                    ["locks"] = (v, p) => d.Locks = input.ReadLimitedList(v, p, DungeonValidator.MaxLocks, n => $"{n} portes fermées, au plus {DungeonValidator.MaxLocks}.", (e, ip) => ReadLock(input, e, ip)),
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static EranceRulesData? ReadErance(JsonInput input, JsonElement element, string path)
        {
            var x = new EranceRulesData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["percents"] = (v, p) => x.Percents = input.ReadLimitedList(v, p, DungeonValidator.MaxRanks, n => $"{n} rangs, au plus {DungeonValidator.MaxRanks}.",
                    (e, ip) => input.Int32(e, ip) is int n ? new Box(n) : null)?.Select(b => b?.Value).ToList(),
                ["cooldownDays"] = (v, p) => x.CooldownDays = input.Int32(v, p),
            }) ? x : null;
        }

        /// <summary>V3.24.4 (version 2) : règles communes de l'Héroïque (la version est vérifiée par le validateur).</summary>
        private static HeroicRulesData? ReadHeroic(JsonInput input, JsonElement element, string path)
        {
            var x = new HeroicRulesData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["percent"] = (v, p) => x.Percent = input.Int32(v, p),
                ["rules"] = (v, p) => x.Rules = input.ReadLimitedList(v, p, DungeonValidator.MaxHeroicRules, n => $"{n} règles, au plus {DungeonValidator.MaxHeroicRules}.",
                    (e, ip) =>
                    {
                        var r = new HeroicRuleData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (rv, rp) => r.Id = input.Text(rv, rp),
                            ["kind"] = (rv, rp) => r.Kind = input.Text(rv, rp),
                            ["name"] = (rv, rp) => r.Name = input.Text(rv, rp),
                            ["text"] = (rv, rp) => r.Text = input.Text(rv, rp),
                            ["damagePercent"] = (rv, rp) => r.DamagePercent = input.Int32(rv, rp),
                            ["rearmSeconds"] = (rv, rp) => r.RearmSeconds = input.Int32(rv, rp),
                            ["noticePercent"] = (rv, rp) => r.NoticePercent = input.Int32(rv, rp),
                        }) ? r : null;
                    }),
                ["week"] = (v, p) => x.Week = input.ReadLimitedList(v, p, DungeonValidator.MaxHeroicRules, n => $"{n} règles de la semaine, au plus {DungeonValidator.MaxHeroicRules}.",
                    (e, ip) => input.Text(e, ip)),
            }) ? x : null;
        }

        /// <summary>V3.24.4 (version 2) : l'Héroïque d'un donjon : règle propre, pierre, temps des paliers.</summary>
        private static DungeonHeroicData? ReadDungeonHeroic(JsonInput input, JsonElement element, string path)
        {
            var x = new DungeonHeroicData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["rule"] = (v, p) => x.Rule = input.Text(v, p),
                ["stone"] = (v, p) => x.Stone = ScenarioJsonReader.ReadPoint(input, v, p),
                ["tiers"] = (v, p) =>
                {
                    var t = new HeroicTiersData();
                    x.Tiers = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["bronze"] = (tv, tp) => t.Bronze = input.Int32(tv, tp),
                        ["silver"] = (tv, tp) => t.Silver = input.Int32(tv, tp),
                        ["gold"] = (tv, tp) => t.Gold = input.Int32(tv, tp),
                    }) ? t : null;
                },
            }) ? x : null;
        }

        private sealed class Box
        {
            public int Value { get; }
            public Box(int value) => Value = value;
        }

        private static DungeonData? ReadDungeon(JsonInput input, JsonElement element, string path)
        {
            var x = new DungeonData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["zones"] = (v, p) => x.Zones = input.ReadLimitedList(v, p, DungeonValidator.MaxZonesPerDungeon, n => $"{n} niveaux, au plus {DungeonValidator.MaxZonesPerDungeon}.", (e, ip) => input.Text(e, ip)),
                ["chief"] = (v, p) =>
                {
                    var c = new DungeonChiefData();
                    x.Chief = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["zone"] = (cv, cp) => c.Zone = input.Text(cv, cp),
                        ["id"] = (cv, cp) => c.Id = input.Text(cv, cp),
                    }) ? c : null;
                },
                ["seal"] = (v, p) =>
                {
                    var s = new DungeonSealData();
                    x.Seal = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["zone"] = (sv, sp) => s.Zone = input.Text(sv, sp),
                        ["position"] = (sv, sp) => s.Position = ScenarioJsonReader.ReadPoint(input, sv, sp),
                    }) ? s : null;
                },
                ["first"] = (v, p) => x.First = ExplorationJsonReader.ReadRewards(input, v, p),
                ["again"] = (v, p) => x.Again = ExplorationJsonReader.ReadRewards(input, v, p),
                ["heroic"] = (v, p) => x.Heroic = ReadDungeonHeroic(input, v, p),   // V3.24.4 (version 2)
            }) ? x : null;
        }

        private static TrapData? ReadTrap(JsonInput input, JsonElement element, string path)
        {
            var x = new TrapData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["kind"] = (v, p) => x.Kind = input.Text(v, p),
                ["name"] = (v, p) => x.Name = input.Text(v, p),
                ["clue"] = (v, p) => x.Clue = input.Text(v, p),
                ["notice"] = (v, p) => x.Notice = input.Decimal(v, p),
                ["scenario"] = (v, p) => x.Scenario = input.Text(v, p),
                ["tide"] = (v, p) => x.Tide = input.Boolean(v, p),
                ["disarm"] = (v, p) =>
                {
                    var dd = new TrapDisarmData();
                    x.Disarm = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["kind"] = (dv, dp) => dd.Kind = input.Text(dv, dp),
                        ["position"] = (dv, dp) => dd.Position = ScenarioJsonReader.ReadPoint(input, dv, dp),
                        ["name"] = (dv, dp) => dd.Name = input.Text(dv, dp),
                    }) ? dd : null;
                },
            }) ? x : null;
        }

        private static DoorLockData? ReadLock(JsonInput input, JsonElement element, string path)
        {
            var x = new DoorLockData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["zone"] = (v, p) => x.Zone = input.Text(v, p),
                ["door"] = (v, p) => x.Door = input.Text(v, p),
                ["requires"] = (v, p) => x.Requires = input.Text(v, p),
                ["text"] = (v, p) => x.Text = input.Text(v, p),
            }) ? x : null;
        }
    }
}
