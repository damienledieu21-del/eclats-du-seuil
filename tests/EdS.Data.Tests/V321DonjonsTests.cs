using System.Text.Json.Nodes;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.21 (donjons au max) : le catalogue des donjons (<c>dungeons.json</c>, version 1) et son validateur unique à chemin précis ; les
/// scénarios des pièges ; la sauvegarde v37 (<c>character.erance</c>).
/// </summary>
[Trait("Category", "World")]
public sealed class V321DonjonsTests
{
    internal static IReadOnlyList<ZoneDefinition> Linked { get; } = new[] { GrandeCarteLieux.Vallons.Value }.Concat(V16TestData.Interiors).ToList();

    internal static ExplorationBook Exploration { get; } = ExplorationJsonReader.ReadFile(ExplorationJsonReader.PathIn(DataDirectory), Linked, ItemsCatalog, Texts).Book!;

    private static string Shipped => File.ReadAllText(DungeonJsonReader.PathIn(DataDirectory));

    internal static DungeonLoadResult Read(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(Shipped)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        return DungeonJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, Texts, ScenariosDirectory, ShippedData, Exploration);
    }

    internal static DungeonBook Book { get; } = Read().Book!;

    [Fact]
    public void Donnees_livrees_valides_et_chaque_donjon_a_ses_pieges()
    {
        DungeonLoadResult r = Read();
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal((1, 37, 37), (DungeonValidator.CurrentSchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.EranceSince));
        Assert.Equal(7, r.Book!.Dungeons.Count);
        foreach (Dungeon d in r.Book.Dungeons)
        {
            Assert.True(r.Book.Traps.Count(t => d.Zones.Contains(t.Zone)) >= 2, d.Id);
            foreach (string z in d.Zones.Where(z => Linked.First(l => l.Id == z).Doors.Count > 0 && z != "zone.crypte_reliquaire"))
                Assert.True(r.Book.Traps.Any(t => t.Zone == z), $"{d.Id} : aucun piège dans {z}");
        }
        // Les six genres de pièges sont là ; la marée n'est que dans les grottes noyées.
        Assert.Equal(6, r.Book.Traps.Select(t => t.Kind).Distinct().Count());
        Assert.All(r.Book.Traps.Where(t => t.Tide), t => Assert.StartsWith("zone.grottes_noyees", t.Zone));
    }

    [Theory]
    [InlineData("team", "\"pieges\"", "\"echos\"", "équipe")]
    [InlineData("health", null, "500", "immortel")]
    [InlineData("speed", "0.1", "3", "ne bouge pas")]
    [InlineData("shape", "\"circle\"", "\"target\"", "zone annoncée")]
    [InlineData("rawDamage", "14", "80", "dégâts bruts")]
    [InlineData("radius_attack", "1.5", "9", "portée")]
    public void Combattant_de_piege_hors_des_regles_refuse_au_chemin_du_piege(string field, string? from, string to, string why)
    {
        string dir = Path.Combine(Path.GetTempPath(), "eds_v321_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "zones"));
            foreach (string f in Directory.GetFiles(Path.Combine(ScenariosDirectory, "zones"))) File.Copy(f, Path.Combine(dir, "zones", Path.GetFileName(f)));
            string path = Path.Combine(dir, "zones", "crypte_chapelle_pieges.json");
            JsonObject s = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            JsonObject trap = s["data"]!["combatants"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string)c["id"]! == "piege_dalles_des_humbles");
            JsonObject attack = trap["attacks"]![0]!.AsObject();
            switch (field)
            {
                case "health": trap["health"] = JsonNode.Parse(to); break;
                case "shape": attack["shape"] = JsonNode.Parse(to); attack.Remove("center"); attack.Remove("radius"); attack.Remove("telegraphMs"); attack["range"] = 1.2; break;
                case "rawDamage": attack["rawDamage"] = JsonNode.Parse(to); break;
                case "radius_attack": attack["radius"] = JsonNode.Parse(to); attack["telegraphMs"] = 3000; break;
                default: trap[field] = JsonNode.Parse(to); break;
            }
            _ = from;
            File.WriteAllText(path, s.ToJsonString());
            DungeonLoadResult r = DungeonJsonReader.Read(Shipped, Linked, ItemsCatalog, Texts, dir, ShippedData, Exploration);
            Assert.False(r.IsValid);
            ValidationError e = Assert.Single(r.Report.Errors);
            int index = Book.Traps.ToList().FindIndex(t => t.Id == "dalles_des_humbles");
            Assert.Equal($"$.data.traps[{index}].scenario", e.Path);
            Assert.Contains(why, e.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Refus_du_catalogue_au_chemin_precis()
    {
        int dalles = Book.Traps.ToList().FindIndex(t => t.Id == "dalles_des_humbles");
        void Refused(Action<JsonObject> mutate, string path, ValidationCode code)
        {
            DungeonLoadResult r = Read(mutate);
            Assert.False(r.IsValid);
            Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
        }
        Refused(d => d["traps"]![dalles]!["kind"] = "foudre", $"$.data.traps[{dalles}].kind", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["notice"] = 40, $"$.data.traps[{dalles}].notice", ValidationCode.OutOfRange);
        Refused(d => d["traps"]![dalles]!["disarm"]!["position"] = new JsonArray(-25, 2), $"$.data.traps[{dalles}].disarm.position", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["tide"] = true, $"$.data.traps[{dalles}].tide", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["scenario"] = "../zones/x", $"$.data.traps[{dalles}].scenario", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["id"] = Book.Traps[0].Id, $"$.data.traps[{dalles}].id", ValidationCode.DuplicateId);
        Refused(d => d["erance"]!["percents"] = new JsonArray(150, 140), "$.data.erance.percents[1]", ValidationCode.InvalidValue);
        Refused(d => d["erance"]!["percents"] = new JsonArray(100), "$.data.erance.percents[0]", ValidationCode.OutOfRange);
        Refused(d => d["dungeons"]![0]!["chief"]!["id"] = "personne", "$.data.dungeons[0].chief.id", ValidationCode.UnknownReference);
        Refused(d => d["dungeons"]![0]!["seal"]!["position"] = new JsonArray(0, -2), "$.data.dungeons[0].seal.position", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![1]!["zones"]!.AsArray().Add("zone.grotte_cascade"), "$.data.dungeons[1].zones[3]", ValidationCode.DuplicateId);
        Refused(d => d["dungeons"]![0]!["zones"] = new JsonArray("zone.vallons"), "$.data.dungeons[0].zones[0]", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![0]!["first"] = new JsonObject(), "$.data.dungeons[0].first", ValidationCode.InvalidValue);
    }
}
