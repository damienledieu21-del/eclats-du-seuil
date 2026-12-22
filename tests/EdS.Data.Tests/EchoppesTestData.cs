using System.Text;
using System.Text.Json.Nodes;
using EdS.Data.Crafting;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.6c, V3.24.6d : données livrées et parties d'essai communes aux tests des échoppes d'artisan (catalogue lu contre tous ses voisins,
/// partie devant un étal ou devant le prévôt, places des PNJ et des obstacles des Vallons).
/// </summary>
internal static class EchoppesTestData
{
    public static ItemCatalog Catalog => V11TestData.ItemsCatalog;
    public static TextCatalog Texts => V11TestData.Texts;
    public static StoryBook Tale => V3242TestData.Story.Value;
    public static readonly Lazy<ZoneDefinition> Vallons = new(V3242TestData.Vallons);

    public static readonly Lazy<CraftingBook> Craftings =
        new(() => CraftingJsonReader.ReadFile(CraftingJsonReader.PathIn(DataDirectory), Texts, Vallons.Value, Catalog).Book!);

    public static readonly Lazy<EdS.Data.Fishing.FishingBook> Fisheries =
        new(() => FishingJsonReader.ReadFile(FishingJsonReader.PathIn(DataDirectory), Texts, Vallons.Value, Catalog).Book!);

    public static JsonObject ShippedJson() => JsonNode.Parse(File.ReadAllText(StallsJsonReader.PathIn(DataDirectory)))!.AsObject();

    public static StallsLoadResult Read(Action<JsonObject>? edit = null)
    {
        JsonObject root = ShippedJson();
        edit?.Invoke(root);
        return StallsJsonReader.Read(root.ToJsonString(), new[] { Vallons.Value },
            new StallsReferences { Texts = Texts, Story = Tale, Items = Catalog, Crafting = Craftings.Value, Feasts = FetesF4EtalTests.Feasts.Value,
                WorldFacts = RebuildJsonReader.DeclaredFacts(RebuildJsonReader.PathIn(DataDirectory)), Fishing = Fisheries.Value });
    }

    public static readonly Lazy<StallsBook> Book = new(() =>
    {
        StallsLoadResult r = Read();
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    public static ArtisanStall Def(string id) => Book.Value.Stall(id)!;

    public static JsonObject StallJson(JsonObject root, string id) => root["data"]!["stalls"]!.AsArray().Single(s => (string)s!["id"]! == id)!.AsObject();

    public static int StallIndex(string id) => Book.Value.Stalls.Select((s, i) => (s.Id, i)).Single(x => x.Id == id).i;

    public static void AssertError(Action<JsonObject> edit, string path, ValidationCode code)
    {
        StallsLoadResult r = Read(edit);
        Assert.Null(r.Book);
        Assert.True(r.Report.Errors.Any(e => e.Path == path && e.Code == code), path + " attendu : " + r.Report);
    }

    // --- Parties ----------------------------------------------------------------------------------------------------------------------

    public static long TickAt(long day, int minute) => WorldEventSchedule.TickAt(new WorldClock(50), day * 1440 + minute);

    private static readonly Dictionary<(double, double), ZoneDefinition> Zones = new();

    private static ZoneDefinition ZoneAt(double x, double z)
    {
        lock (Zones)
        {
            if (!Zones.TryGetValue((x, z), out ZoneDefinition? zone)) Zones[(x, z)] = zone = V11TestData.Zone(x, z);
            return zone;
        }
    }

    /// <summary>Partie des Vallons au jour et à la minute donnés, le personnage en (x, z), échoppes en jeu, un tick joué.</summary>
    public static WorldSession At(double x, double z, long day, int minute, SavedCharacter hero, bool story = false, bool market = false)
    {
        ZoneDefinition zone = ZoneAt(x, z);
        var w = new WorldSession(new WorldSave("zone.vallons", TickAt(day, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData,
            V11TestData.Progression, Catalog, story ? V11TestData.Book(zone) : null, Craftings.Value, market: market ? new Market(V11TestData.ShippedMerchants) : null);
        w.UseStalls(Book.Value);
        w.UseFishing(Fisheries.Value);
        w.Step();
        return w;
    }

    /// <summary>Partie derrière l'étal <paramref name="stall"/> (1,5 m, à l'opposé de son sens).</summary>
    public static WorldSession AtStall(string stall, long day, int minute, SavedCharacter hero, bool story = false, bool market = false)
    {
        ArtisanStall s = Def(stall);
        return At(s.At.X.Raw / 1e4 - 1.5 * s.Facing.X.Raw / 1e4, s.At.Z.Raw / 1e4 - 1.5 * s.Facing.Z.Raw / 1e4, day, minute, hero, story, market);
    }

    public static SavedCharacter Hero(long money, params ItemStack[] items) => V11TestData.Hero(money, items);

    public static IEnumerable<ItemStack> Stacks(string item, int count)
    {
        int per = Catalog.TryGetItem(item, out ItemDefinition d) ? Math.Max(1, d.Stack) : 1;
        for (int left = count; left > 0; left -= per) yield return new ItemStack(item, Math.Min(per, left));
    }

    public static SavedStall Rented(string stall, long day, int reputation = 0, IEnumerable<SavedStallSlot>? slots = null, SavedStallOrder? order = null, long taken = -1) =>
        new SavedStall(stall, reputation, slots ?? Array.Empty<SavedStallSlot>(), day, 0, 0, 0, 0, false, order, taken);

    public static SavedCharacter WithStalls(SavedCharacter hero, IEnumerable<(string Item, int Count)> made, params SavedStall[] stalls) =>
        hero.WithStalls(new SavedStalls(made.Where(m => m.Count > 0).Select(m => new SavedMade(m.Item, ItemQuality.Normal, m.Count)), stalls));

    public static string Snapshot(WorldSession w) => SaveJsonReader.Write(w.Save());

    public static int PlaceOf(WorldSession w, string item)
    {
        for (int i = 0; i < w.Inventory.Stacks.Count; i++) if (w.Inventory.Stacks[i].Item == item && w.Inventory.Stacks[i].SignedBy is null) return i;
        return -1;
    }

    /// <summary>
    /// Adversarial (propriété) : des suites de gestes tirées au hasard (poser, reprendre, héler, livrer), avec des pièces achetées mêlées aux
    /// pièces de ta main, des pièces qui quittent le sac par une autre voie et d'autres qui y entrent : on ne vend jamais plus de pièces qu'on
    /// n'en a faites ; les pièces de ta main ne dépassent jamais ce que le sac contient ; un refus ne change rien ; le cuivre du jour ne dépasse
    /// jamais le plafond.
    /// </summary>
    public static void BuyingThenSellingNeverPays(string stall, string a, string b)
    {
        ArtisanStall def = Def(stall);
        for (int seed = 1; seed <= 5; seed++)
        {
            var random = new Random(seed * 37 + stall.Length);
            int madeA = random.Next(0, 9), boughtA = random.Next(1, 6), madeB = random.Next(0, 7), boughtB = random.Next(1, 5);
            SavedCharacter hero = WithStalls(Hero(0, Stacks(a, madeA + boughtA).Concat(Stacks(b, madeB + boughtB)).ToArray()), new[] { (a, madeA), (b, madeB) },
                Rented(stall, 40 + seed));
            WorldSession w = AtStall(stall, 40 + seed, 9 * 60, hero);
            Assert.True(w.HoldsStall(def));
            int made = madeA + madeB;
            for (int step = 0; step < 80; step++)
            {
                string before = Snapshot(w);
                int op = random.Next(6);
                string item = random.Next(2) == 0 ? a : b;
                StallRefusal r = StallRefusal.None;
                switch (op)
                {
                    case 0: r = w.PlaceOnStall(stall, random.Next(-1, w.Inventory.Stacks.Count + 1), random.Next(0, 9)); break;
                    case 1: r = w.TakeFromStall(stall, random.Next(-1, 4)); break;
                    case 2: r = w.CallCustomer(stall, out _); break;
                    case 3: r = w.DeliverOrder(stall, out _, out _); break;
                    case 4:
                        int gone = Math.Min(random.Next(1, 4), w.Inventory.Available(item));
                        if (gone > 0) Assert.Equal(InventoryRefusal.None, w.Inventory.Remove(item, gone));
                        w.Step();
                        break;
                    default:
                        w.Step();
                        if (w.Inventory.CanAdd(item, 2)) Assert.Equal(InventoryRefusal.None, w.Inventory.Add(item, 2));
                        break;
                }
                if (op <= 3 && r != StallRefusal.None) Assert.Equal(before, Snapshot(w));
                SavedStall s = w.StallsState.Of(stall)!;
                Assert.True(w.MadeOf(a, ItemQuality.Normal) + w.MadeOf(b, ItemQuality.Normal) + s.Pieces + s.Sold <= made, $"{stall}, graine {seed}, geste {step}");
                foreach (string x in new[] { a, b })
                    Assert.True(w.MadeOf(x, ItemQuality.Normal) <= w.Inventory.Stacks.Where(st => st.Item == x && st.SignedBy is null).Sum(st => st.Count));
                Assert.True(s.Earned <= def.DailyCap);
            }
        }
    }

    // --- Lieux ------------------------------------------------------------------------------------------------------------------------

    /// <summary>Toutes les places dehors des PNJ des Vallons : place, emploi du temps, abri de pluie et invités des fêtes.</summary>
    public static List<(string Npc, double X, double Z)> NpcPlaces()
    {
        var list = new List<(string, double, double)>();
        foreach (Npc n in Tale.Npcs)
        {
            if (n.Zone is null) list.Add((n.Id, n.Position.X.Raw / 1e4, n.Position.Z.Raw / 1e4));
            foreach (ScheduleSlot slot in n.Schedule.Where(s => s.Zone is null))
            {
                list.Add((n.Id, slot.Position.X.Raw / 1e4, slot.Position.Z.Raw / 1e4));
                if (slot.Rain is SchedulePlace rain) list.Add((n.Id, rain.Position.X.Raw / 1e4, rain.Position.Z.Raw / 1e4));
            }
        }
        foreach (Festival f in Tale.Festivals)
            foreach (FestivalGuest g in f.Guests) list.Add((g.Npc, g.Position.X.Raw / 1e4, g.Position.Z.Raw / 1e4));
        return list;
    }

    public static double Distance((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>Distance au plus proche obstacle des Vallons (0 : dedans).</summary>
    public static double ObstacleDistance((double X, double Z) p)
    {
        double best = double.MaxValue;
        foreach ((double X, double Z)[] poly in Vallons.Value.Setup.Space!.Obstacles.Select(o => o.Points.Select(q => (q.X.Raw / 1e4, q.Z.Raw / 1e4)).ToArray()))
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                (double ax, double az) = poly[i];
                (double bx, double bz) = poly[j];
                if ((az > p.Z) != (bz > p.Z) && p.X < (bx - ax) * (p.Z - az) / (bz - az) + ax) inside = !inside;
                double dx = bx - ax, dz = bz - az, len = dx * dx + dz * dz;
                double t = len == 0 ? 0 : Math.Clamp(((p.X - ax) * dx + (p.Z - az) * dz) / len, 0, 1);
                best = Math.Min(best, Distance(p, (ax + t * dx, az + t * dz)));
            }
            if (inside) return 0;
        }
        return best;
    }

    /// <summary>
    /// Règles des places : l'étal <paramref name="stall"/> à plus de 6 m de toute place d'un PNJ, des autres étals et de toute porte à 5 m au
    /// moins, à 2 m au moins des obstacles, sa place de tenue et celle de ses clients libres.
    /// </summary>
    public static void AssertStallPlace(string stall)
    {
        ArtisanStall s = Def(stall);
        (double X, double Z) at = (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4), facing = (s.Facing.X.Raw / 1e4, s.Facing.Z.Raw / 1e4);
        Assert.True(ObstacleDistance(at) >= 2.0, stall);
        Assert.True(ObstacleDistance((at.X + 1.5 * facing.X, at.Z + 1.5 * facing.Z)) >= 1.0, stall + " : clients");
        Assert.True(ObstacleDistance((at.X - 1.5 * facing.X, at.Z - 1.5 * facing.Z)) >= 1.0, stall + " : tenue");
        foreach ((string npc, double x, double z) in NpcPlaces()) Assert.True(Distance(at, (x, z)) > 6, $"{stall} à {Distance(at, (x, z)):0.0} m de {npc}");
        foreach (ArtisanStall o in Book.Value.Stalls.Where(o => o.Id != stall)) Assert.True(Distance(at, (o.At.X.Raw / 1e4, o.At.Z.Raw / 1e4)) > 6, stall + " / " + o.Id);
        foreach (Door d in Vallons.Value.Doors) Assert.True(Distance(at, (d.Position.X.Raw / 1e4, d.Position.Z.Raw / 1e4)) >= 5, stall + " / " + d.Id);
    }

    /// <summary>Un PNJ créé : dehors, sans emploi du temps, à 1 m au moins des obstacles, 3,5 m de toute place d'un autre PNJ et plus de 6 m des étals.</summary>
    public static void AssertNewNpcPlace(string id)
    {
        Npc n = Tale.Npc(id);
        Assert.True(n.Zone is null && n.Schedule.Count == 0, id);
        (double X, double Z) at = (n.Position.X.Raw / 1e4, n.Position.Z.Raw / 1e4);
        Assert.True(ObstacleDistance(at) >= 1.0, id);
        foreach ((string npc, double x, double z) in NpcPlaces().Where(p => p.Npc != id))
            Assert.True(Distance(at, (x, z)) >= 3.5, $"{id} à {Distance(at, (x, z)):0.00} m de {npc} ({x} ; {z})");
        foreach (ArtisanStall s in Book.Value.Stalls) Assert.True(Distance(at, (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4)) > 6, id + " / " + s.Id);
        foreach (Door d in Vallons.Value.Doors) Assert.True(Distance(at, (d.Position.X.Raw / 1e4, d.Position.Z.Raw / 1e4)) >= 5, id + " / " + d.Id);
    }

    // --- Lieux d'essai ----------------------------------------------------------------------------------------------------------------

    public static AdventureSession OpenEssai(string place)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds-echoppes-" + place + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, V3242TestData.Scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, V3242TestData.Scenarios, path);
        a.Advance(0.1);
        return a;
    }
}
