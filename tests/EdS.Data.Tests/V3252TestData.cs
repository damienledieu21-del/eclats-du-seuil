using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Merchants;
using EdS.Data.Moon;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Time;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.2 : une noce d'essai dans l'histoire livrée, portée en version 21 par les tests seulement (rien de tel dans les données livrées) : une
/// fête d'occasion, un célébrant à deux pas du départ (il demande, retient un jour, commence, célèbre), une mariée à deux places (avant et
/// après les vœux) et une journée d'après, un colporteur de passage pour la noce.
/// </summary>
internal static class V3252TestData
{
    public const string Noce = "festival.essai_noces", Accord = Noce + ".accord", Done = "fact.essai.noces.maries", Asked = "fact.essai.noces.demandees",
        Celebrant = "npc.essai_celebrant", Bride = "npc.essai_mariee", Guest = "npc.essai_colporteur", Dialogue = "dialogue.essai_celebrant";

    public static readonly double[] CelebrantAt = { -16.5, -12 }, Before = { -18, -14 }, After = { -20, -12 }, HomeAt = { -16, -14 }, EveningAt = { -20, -14 };

    private static JsonArray P(double[] p) => new(p[0], p[1]);

    private static JsonObject If(string kind, string id) => new() { ["if"] = kind, ["id"] = id };

    private static JsonObject Do(string kind, string id, string? lane = null)
    {
        var o = new JsonObject { ["do"] = kind, ["id"] = id };
        if (lane != null) o["lane"] = lane;
        return o;
    }

    private static JsonObject Choice(JsonArray conditions, JsonArray effects, string? next) =>
        new() { ["text"] = "text.pretre.accueil.partir", ["conditions"] = conditions, ["effects"] = effects, ["next"] = next };

    /// <summary>Réponses de l'accueil : 0 l'accord (jour retenu), 1 la demande, 2 la cérémonie (si elle peut commencer), 3 au revoir.</summary>
    public static void AddWedding(JsonObject root)
    {
        V257TestData.WithoutNoces(root);   // V3.25.4 : les noces livrées, remplacées par celles d'essai
        root["schemaVersion"] = 21;
        JsonObject d = root["data"]!.AsObject();
        d["npcs"]!.AsArray().Add(new JsonObject { ["id"] = Celebrant, ["name"] = "text.ch2.npc.lison.name", ["position"] = P(CelebrantAt), ["dialogue"] = Dialogue });
        d["npcs"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Bride, ["name"] = "text.ch2.npc.lison.name", ["position"] = P(HomeAt), ["dialogue"] = Dialogue,
            ["schedule"] = new JsonArray(new JsonObject { ["at"] = "06:00", ["activity"] = "maison", ["position"] = P(HomeAt) }),
            ["schedules"] = new JsonArray(new JsonObject
            {
                ["facts"] = new JsonArray(Done),
                ["slots"] = new JsonArray(new JsonObject { ["at"] = "06:00", ["activity"] = "maison", ["position"] = P(HomeAt) },
                    new JsonObject { ["at"] = "18:00", ["activity"] = "feu", ["position"] = P(EveningAt) },
                    new JsonObject { ["at"] = "22:00", ["activity"] = "maison", ["position"] = P(HomeAt) }),
            }),
        });
        d["npcs"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Guest, ["name"] = "text.ch2.npc.lison.name", ["position"] = P(new[] { -21.0, -11 }), ["dialogue"] = Dialogue, ["festivals"] = new JsonArray(Noce),
        });
        d["dialogues"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Dialogue,
            ["entries"] = new JsonArray(new JsonObject { ["conditions"] = new JsonArray(), ["node"] = "accueil" }),
            ["nodes"] = new JsonArray(
                new JsonObject
                {
                    ["id"] = "accueil", ["text"] = "text.pretre.accueil",
                    ["choices"] = new JsonArray(
                        Choice(new JsonArray(), new JsonArray(Do("appoint", Noce, "accord")), "accueil"),
                        Choice(new JsonArray(), new JsonArray(Do("appoint", Noce), Do("setFact", Asked)), "accueil"),
                        Choice(new JsonArray(If("ceremony", Noce)), new JsonArray(), "voeux"),
                        Choice(new JsonArray(), new JsonArray(), null)),
                },
                new JsonObject
                {
                    ["id"] = "voeux", ["text"] = "text.pretre.accueil",
                    ["choices"] = new JsonArray(Choice(new JsonArray(If("notFact", Done)),
                        new JsonArray(Do("celebrate", Noce), new JsonObject { ["do"] = "giveMoney", ["value"] = 100 }), "accueil")),
                }),
        });
        d["festivals"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Noce, ["name"] = "text.ch2.npc.lison.name", ["from"] = "10:00", ["to"] = "23:59",
            ["occasion"] = new JsonObject
            {
                ["done"] = Done, ["ceremony"] = new JsonObject { ["from"] = "14:00", ["to"] = "20:00" },
                ["clear"] = new JsonObject { ["from"] = "14:00", ["to"] = "18:00" },
            },
            ["guests"] = new JsonArray(
                new JsonObject { ["npc"] = Celebrant, ["position"] = P(CelebrantAt), ["activity"] = "chapelle" },
                new JsonObject { ["npc"] = Bride, ["position"] = P(Before), ["activity"] = "attente", ["notFacts"] = new JsonArray(Done) },
                new JsonObject { ["npc"] = Bride, ["position"] = P(After), ["activity"] = "bal", ["facts"] = new JsonArray(Done) }),
        });
    }

    public static JsonObject Root()
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)))!.AsObject();
        AddWedding(root);
        return root;
    }

    private static readonly Lazy<ZoneDefinition> Plain = new(() => V11TestData.Zone());

    private static readonly Lazy<MoonBook> MoonCatalog = new(() =>
        MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory), Plain.Value, ItemsCatalog, ShippedMerchants, Texts).Book!);

    public static readonly Lazy<ZoneDefinition> Zone = new(() => MoonCatalog.Value.ApplyTo(Plain.Value));

    public static StoryLoadResult Read(JsonObject root) => StoryJsonReader.ReadStory(root.ToJsonString(), Texts, Zone.Value, ItemsCatalog, V16TestData.Interiors, null, V16TestData.WorldFacts);

    public static readonly Lazy<StoryBook> Book = new(() =>
    {
        StoryLoadResult r = Read(Root());
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Story!;
    });

    public static long Utc(int y, int mo, int d, int h = 12) => new DateTimeOffset(y, mo, d, h, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    public static SavedCharacter Hero(long? appointed = null, bool done = false, params string[] facts)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression);
        return hero.WithStory(new SavedStory(facts.Concat(done ? new[] { Done } : Array.Empty<string>()), festivals: appointed is long a
            ? new Dictionary<string, long> { [Noce] = a } : null));
    }

    public static WorldSession Open(long day, int minute, SavedCharacter hero, long? utc = null, StoryBook? book = null) =>
        Open(new WorldSave("zone.vallons", TickAt(day, minute) - 1, 0, new[] { PlayerCharacters.PlacesKey }, hero), utc, book);

    public static WorldSession Open(WorldSave save, long? utc = null, StoryBook? book = null, EdS.Domain.Space.GroundVector? place = null)
    {
        var w = new WorldSession(save, Zone.Value, ShippedData, Progression, ItemsCatalog, book ?? Book.Value, market: new Market(ShippedMerchants), place: place, exactPlace: place != null);
        w.UseMoon(MoonCatalog.Value);
        if (utc is long u) w.SetCivilTime(u);
        w.Step();
        return w;
    }

    /// <summary>Sauvegarde écrite puis relue (le format, pas seulement l'objet), et partie rouverte.</summary>
    public static WorldSession Reopen(WorldSession w, long? utc = null)
    {
        SaveLoadResult read = SaveJsonReader.Read(SaveJsonReader.Write(w.Save()));
        Assert.True(read.IsValid, read.Report.ToString());
        return Open(read.Save!, utc);
    }

    public static long TickAt(long day, int minute)
    {
        var clock = new WorldClock(50);
        return WorldEventSchedule.TickAt(clock, checked(day * WorldClock.MinutesPerDay + minute));
    }

    public static Npc Npc(string id) => Book.Value.Npc(id);
}
