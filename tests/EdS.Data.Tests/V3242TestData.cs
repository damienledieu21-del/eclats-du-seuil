using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>V3.24.2 : données livrées lues sans retouche (zone des Vallons, textes, histoire) pour les tests de la chronique et des conséquences.</summary>
internal static class V3242TestData
{
    public static string Scenarios => Path.Combine(AppContext.BaseDirectory, "scenarios");

    public static TextCatalog Texts => V11TestData.Texts;

    private static string ZoneJson => File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, "zone.vallons"));

    public static ZoneDefinition Vallons()
    {
        ZoneLoadResult r = ZoneJsonReader.Read(ZoneJson, Scenarios, ShippedData, V11TestData.ItemsCatalog);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Zone!;
    }

    public static readonly Lazy<StoryBook> Story = new(() => V11TestData.Book(V11TestData.Zone()));

    public static int EventIndex(string id) =>
        JsonNode.Parse(ZoneJson)!["data"]!["events"]!.AsArray().Select((e, i) => ((string)e!["id"]!, i)).Single(x => x.Item1 == id).i;

    public static JsonObject Event(JsonObject root, string id) =>
        root["data"]!["events"]!.AsArray().Single(e => (string)e!["id"]! == id)!.AsObject();

    public static void AssertZoneError(Action<JsonObject> edit, string path, ValidationCode code)
    {
        JsonObject root = JsonNode.Parse(ZoneJson)!.AsObject();
        edit(root);
        ZoneLoadResult r = ZoneJsonReader.Read(root.ToJsonString(), Scenarios, ShippedData, V11TestData.ItemsCatalog);
        Assert.Null(r.Zone);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }
}
