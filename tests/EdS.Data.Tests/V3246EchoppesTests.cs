using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Crafting;
using EdS.Data.Feasts;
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
/// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30) : moteur d'échoppe commun et boulangerie.
/// Catalogue <c>stalls.json</c> (version 1, validateur unique au chemin précis), sauvegarde v46 (<c>character.stalls</c>, chaînée après la 45
/// de l'Héroïque, anciennes lues), règles pures (demande du jour, prix, offre de commande), session (louer, poser, reprendre, héler,
/// commis en ton absence, plafond du jour, commandes) avec ses refus atomiques, tests adversariaux de l'or (acheter puis revendre, pièces
/// signées d'un autre, plafond, absence) et le lieu d'essai « etal ».
/// </summary>
[Trait("Category", "World")]
public class V3246EchoppesTests
{
    private const string Stall = "boulangerie";
    private const string Pain = "item.pain_de_campagne", Croissant = "item.croissant_au_beurre", Brioche = "item.brioche_doree", Tarte = "item.tarte_renversee_aux_pommes";

    /// <summary>
    /// Place derrière l'étal (1,5 m), et loin de lui (le point sûr de la place du Bourg). V3.24.6b : l'étal 6,5 m plus au nord, hors de portée
    /// de parole de Huguet à l'écurie.
    /// </summary>
    private const double AtX = -1091.5, AtZ = -16, AwayX = -1090, AwayZ = -40;

    private static ItemCatalog Items => V11TestData.ItemsCatalog;
    private static TextCatalog Texts => V11TestData.Texts;
    private static readonly Lazy<ZoneDefinition> Vallons = new(() => V3242TestData.Vallons());
    private static readonly Lazy<CraftingBook> Crafting = new(() => CraftingJsonReader.ReadFile(CraftingJsonReader.PathIn(DataDirectory), Texts, Vallons.Value, Items).Book!);
    private static StoryBook Story => V3242TestData.Story.Value;
    private static FeastBook Feasts => FetesF4EtalTests.Feasts.Value;

    private static StallsReferences Refs => new() { Texts = Texts, Story = Story, Items = Items, Crafting = Crafting.Value, Feasts = Feasts };

    private static StallsLoadResult ReadStalls(Action<JsonObject>? edit = null)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(StallsJsonReader.PathIn(DataDirectory)))!.AsObject();
        edit?.Invoke(root);
        return StallsJsonReader.Read(root.ToJsonString(), new[] { Vallons.Value }, Refs);
    }

    private static readonly Lazy<StallsBook> Book = new(() =>
    {
        StallsLoadResult r = ReadStalls();
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static ArtisanStall Bakery => Book.Value.Stall(Stall)!;

    /// <summary>
    /// V3.24.6b : le catalogue livré relu en version 1 (sans prévôt du marché) : le repli de la V3.24.6, où l'on loue à l'étal (les tests de
    /// la location à l'étal le gardent ; la location auprès du prévôt est dans <c>V3246bForgeOfficineTests</c>).
    /// </summary>
    internal static readonly Lazy<StallsBook> BookV1 = new(() =>
    {
        StallsLoadResult r = ReadStalls(root =>
        {
            root["schemaVersion"] = 1;
            root["data"]!.AsObject().Remove("provost");
            WithoutOrderFacts(root);   // V3.24.6c : les faits d'une commande sont de la version 3
        });
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    /// <summary>V3.30.0 : sans le bloc de la version 6 (les clients qui négocient) : chacun paie le prix affiché, comme avant.</summary>
    internal static void WithoutClients(JsonObject root) => root["data"]!.AsObject().Remove("clients");

    /// <summary>V3.25.4 : sans les champs de la version 5 (la grande commande des noces et les commandes qu'elle met en pause).</summary>
    internal static void WithoutGrand(JsonObject root)
    {
        WithoutClients(root);
        root["data"]!.AsObject().Remove("grand");
        foreach (JsonNode? o in root["data"]!["stalls"]!.AsArray().SelectMany(s => s!["orders"]!.AsArray()).Concat(root["data"]!["cross"]?["orders"]!.AsArray() ?? new JsonArray()))
            o!.AsObject().Remove("pausedBy");
    }

    /// <summary>V3.24.6d : sans les champs de la version 4 (commandes croisées, fraîcheur).</summary>
    internal static void WithoutCross(JsonObject root)
    {
        WithoutGrand(root);
        root["data"]!.AsObject().Remove("cross");
        foreach (JsonNode? s in root["data"]!["stalls"]!.AsArray())
            foreach (JsonNode? g in s!["goods"]!.AsArray()) g!.AsObject().Remove("freshPercent");
    }

    /// <summary>V3.24.6c : sans les commandes qui veulent un fait (version 3), pour relire le catalogue livré dans une version d'avant.</summary>
    internal static void WithoutOrderFacts(JsonObject root)
    {
        WithoutCross(root);
        foreach (JsonNode? s in root["data"]!["stalls"]!.AsArray())
        {
            JsonArray orders = s!["orders"]!.AsArray();
            for (int i = orders.Count - 1; i >= 0; i--) if (orders[i]!["facts"] != null) orders.RemoveAt(i);
        }
    }

    private static JsonObject StallJson(JsonObject root) => root["data"]!["stalls"]![0]!.AsObject();

    private static void AssertError(StallsLoadResult r, string path, ValidationCode code)
    {
        Assert.Null(r.Book);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }

    private static long TickAt(long day, int minute) => WorldEventSchedule.TickAt(new WorldClock(50), day * 1440 + minute);

    private static readonly Dictionary<(double, double), ZoneDefinition> Zones = new();

    private static ZoneDefinition ZoneAt(double x, double z)
    {
        lock (Zones)
        {
            if (!Zones.TryGetValue((x, z), out ZoneDefinition? zone)) Zones[(x, z)] = zone = V11TestData.Zone(x, z);
            return zone;
        }
    }

    /// <summary>Partie des Vallons au jour et à la minute donnés, le personnage en (<paramref name="x"/>, <paramref name="z"/>), échoppes en jeu, un tick joué.</summary>
    private static WorldSession At(double x, double z, long day, int minute, SavedCharacter hero, bool story = false, bool market = false, StallsBook? book = null)
    {
        ZoneDefinition zone = ZoneAt(x, z);
        var w = new WorldSession(new WorldSave("zone.vallons", TickAt(day, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData,
            V11TestData.Progression, Items, story ? V11TestData.Book(zone) : null, Crafting.Value, market: market ? new Market(V11TestData.ShippedMerchants) : null);
        w.UseStalls(book ?? Book.Value);
        w.Step();
        return w;
    }

    private static SavedCharacter Hero(long money, params ItemStack[] items) => V11TestData.Hero(money, items);

    /// <summary><paramref name="count"/> pièces de <paramref name="item"/> en piles de dix au plus (aucune si 0).</summary>
    private static IEnumerable<ItemStack> Stacks(string item, int count)
    {
        for (int left = count; left > 0; left -= 10) yield return new ItemStack(item, Math.Min(10, left));
    }

    private static SavedStall Rented(long day, int served = 0, int reputation = 0, IEnumerable<SavedStallSlot>? slots = null, long earned = 0,
        SavedStallOrder? order = null, long taken = -1) =>
        new SavedStall(Stall, reputation, slots ?? Array.Empty<SavedStallSlot>(), day, served, 0, 0, earned, false, order, taken);

    private static SavedCharacter WithStalls(SavedCharacter hero, IEnumerable<(string Item, int Count)> made, SavedStall? stall) =>
        hero.WithStalls(new SavedStalls(made.Select(m => new SavedMade(m.Item, ItemQuality.Normal, m.Count)), stall is null ? Array.Empty<SavedStall>() : new[] { stall }));

    private static string Snapshot(WorldSession w) => SaveJsonReader.Write(w.Save());

    private static int PlaceOf(WorldSession w, string item, bool signed = false)
    {
        for (int i = 0; i < w.Inventory.Stacks.Count; i++)
            if (w.Inventory.Stacks[i].Item == item && (w.Inventory.Stacks[i].SignedBy != null) == signed) return i;
        return -1;
    }

    // --- Formats --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Versions_et_catalogue_livre()
    {
        Assert.Equal((50, 46, 45), (SaveValidator.CurrentSchemaVersion, SaveValidator.StallsSince, SaveValidator.HeroicSince));   // chaînée après la 45 de l'Héroïque (PR #407)
        Assert.Equal((6, 16, 16, 999, 9_999, 1000), (StallsValidator.CurrentSchemaVersion, SavedStalls.MaxStalls, SavedStalls.MaxSlots, SavedStalls.MaxSlotCount,
            SavedStalls.MaxMade, SavedStalls.MaxReputation));
        Assert.Equal("0.92.0-provisoire", Texts.ContentVersion);   // 0.83.0 : correctifs de la Nuit Rouge (failles de la lune) ; 0.79.0 : nuits de lune fendue (V3.24.7, après la V3.24.8) ; 0.78.0 : Échos qui racontent (V3.24.8, PR #414) ; 0.77.0 : forge-armurerie, officine, prévôt (V3.24.6b ; 0.76.0 : album complet, PR #413 ; 0.75.0 : onglet Chronique, PR #412 ; 0.74.0 : météo, PR #409) ; 0.72.0 : donjons héroïques (PR #407)
        StallsBook book = Book.Value;
        Assert.Equal("0.6.0-provisoire", book.ContentVersion);   // V3.24.6b : forge-armurerie, officine, prévôt du marché (version 2)
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "stalls.schema.json"))
            .IsValid(JsonDocument.Parse(File.ReadAllText(StallsJsonReader.PathIn(DataDirectory))).RootElement));
        Assert.Equal((125, 150), (book.SuperiorPercent, book.MasterworkPercent));
        ArtisanStall s = Bakery;
        // Décisions de Damien : l'étal du marché du Bourg, distinct de la boutique de Firmin (Bastien y reste commis) ; Firmin vend un peu en
        // l'absence du joueur (trois pièces par jour au plus) ; un plafond de gains par jour à l'échoppe.
        Assert.Equal(("cuisine", "zone.vallons", "npc.boulanger", 3), (s.Profession, s.Zone, s.Clerk, s.ClerkDaily));
        Assert.True(s.DailyCap > 0);
        Assert.Equal(new[] { 6, 9, 12 }, s.Tiers.Select(t => t.Slots));
        Assert.Equal(new[] { 0, 300, 700 }, s.Tiers.Select(t => t.Floor));
        Assert.Equal(new[] { "Mitron", "Fournier", "Maître boulanger des Vallons" }, s.Tiers.Select(t => Texts.Get(t.Name)));
        Assert.Equal((420, 1080), (s.Open, s.Close));
        // Seules les pièces de ta main : chaque pièce sort d'une recette de cuisine.
        Assert.All(s.Goods, g => Assert.True(StallsValidator.MadeBy(Crafting.Value, "cuisine", g.Item), g.Item));
        Assert.Contains(s.Goods, g => g.Item == "item.piece_montee");
        Assert.All(s.Orders, o => Assert.NotNull(s.Good(o.Item)));
        Assert.All(s.Orders, o => Assert.True(Texts.Has(o.From), o.From));
        Assert.Equal(new[] { "festival.lanternes", "festival.liens", "festival.carnaval", "festival.foire", "festival.moissons" },
            s.Orders.Where(o => o.Festival != null).Select(o => o.Festival));
        // L'étal se tient au nord de la place du marché, hors des obstacles, à plus de 6 m de tout PNJ (on le tient à 3 m sans PNJ à portée de parole).
        Assert.Equal((EssaiSave.StallX, EssaiSave.StallZ), (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4));
        // Distinct des boutiques des marchands : la boulangerie de Firmin garde son commis Bastien.
        Assert.Equal("npc.commis", V11TestData.ShippedMerchants.Merchant("merchant.boulangerie").Npc);
        // Les trois recettes nouvelles de la boulangerie.
        foreach (string r in new[] { "recipe.cuisine.pain_benit", "recipe.cuisine.galette_des_lanternes", "recipe.cuisine.piece_montee" })
            Assert.Equal("four_de_firmin", Crafting.Value.Recipe(r).Place);
    }

    [Fact]
    public void Catalogue_refuse_au_chemin_precis()
    {
        const string p = "$.data.stalls[0]";
        AssertError(ReadStalls(r => r["schemaVersion"] = StallsValidator.CurrentSchemaVersion + 1), "$.schemaVersion", ValidationCode.UnsupportedSchemaVersion);
        AssertError(ReadStalls(r => r["data"]!["bonus"] = 1), "$.data.bonus", ValidationCode.UnknownField);
        AssertError(ReadStalls(r => r["data"]!["quality"]!["masterwork"] = 110), "$.data.quality.masterwork", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["profession"] = "alchimie"), p + ".profession", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["zone"] = "zone.nulle_part"), p + ".zone", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["clerk"] = "npc.personne"), p + ".clerk", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["clerkDaily"] = 11), p + ".clerkDaily", ValidationCode.OutOfRange);
        AssertError(ReadStalls(r => StallJson(r)["dailyCap"] = 0), p + ".dailyCap", ValidationCode.OutOfRange);
        AssertError(ReadStalls(r => StallJson(r)["close"] = "06:00"), p + ".close", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["open"] = "7h"), p + ".open", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["tiers"]![0]!["floor"] = 10), p + ".tiers[0].floor", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["tiers"]![2]!["floor"] = 200), p + ".tiers[2].floor", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["tiers"]![1]!["slots"] = 5), p + ".tiers[1].slots", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["tiers"]![1]!["slots"] = 17), p + ".tiers[1].slots", ValidationCode.OutOfRange);
        AssertError(ReadStalls(r => StallJson(r)["demand"]!["max"] = 65), p + ".demand.max", ValidationCode.OutOfRange);
        AssertError(ReadStalls(r => StallJson(r)["demand"]!["stormyPercent"] = 90), p + ".demand.stormyPercent", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["demand"]!["seasons"]!["hiver"] = 100), p + ".demand.seasons.hiver", ValidationCode.UnknownReference);
        // Une pièce qui n'est pas de la main du métier (une épée, achetée ou forgée) ne se vend pas à la boulangerie.
        AssertError(ReadStalls(r => StallJson(r)["goods"]![0]!["item"] = "item.epee_du_milicien"), p + ".goods[0].item", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["goods"]![1]!["item"] = Pain), p + ".goods[1].item", ValidationCode.DuplicateId);
        AssertError(ReadStalls(r => StallJson(r)["goods"]![0]!["item"] = "item.inconnu"), p + ".goods[0].item", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["goods"]![0]!["price"] = 0), p + ".goods[0].price", ValidationCode.OutOfRange);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![0]!["item"] = "item.levain"), p + ".orders[0].item", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![0]!["quality"] = "superior"), p + ".orders[0].quality", ValidationCode.InvalidValue);   // le pain n'a pas de qualité
        AssertError(ReadStalls(r => StallJson(r)["orders"]![0]!["quality"] = "masterwork"), p + ".orders[0].quality", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![0]!["activity"] = "banquet"), p + ".orders[0].activity", ValidationCode.InvalidValue);   // sans fête
        AssertError(ReadStalls(r => StallJson(r)["orders"]![7]!["activity"] = "joute"), p + ".orders[7].activity", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![6]!["festival"] = "festival.marche"), p + ".orders[6].festival", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![1]!["id"] = "pain_du_hameau"), p + ".orders[1].id", ValidationCode.DuplicateId);
        AssertError(ReadStalls(r => StallJson(r)["orders"]![0]!["days"] = 0), p + ".orders[0].days", ValidationCode.OutOfRange);
        // Une échoppe par métier : une deuxième échoppe de cuisine est refusée.
        AssertError(ReadStalls(r =>
        {
            JsonObject copy = JsonNode.Parse(StallJson(r).ToJsonString())!.AsObject();
            copy["id"] = "boulangerie_bis";
            copy["goods"] = new JsonArray(new JsonObject { ["item"] = "item.friture_du_lac", ["price"] = 10, ["weight"] = 1 });
            copy.Remove("orders");
            r["data"]!["stalls"]!.AsArray().Add(copy);
        }), $"$.data.stalls[{Book.Value.Stalls.Count}].profession", ValidationCode.DuplicateId);   // après toutes les échoppes livrées
    }

    private static SavedStalls SampleStalls() => new SavedStalls(
        new[] { new SavedMade(Pain, ItemQuality.Normal, 5), new SavedMade(Brioche, ItemQuality.Superior, 1) },
        new[]
        {
            new SavedStall(Stall, 120, new[] { new SavedStallSlot(Pain, ItemQuality.Normal, false, 4), new SavedStallSlot(Tarte, ItemQuality.Superior, true, 1) },
                12, 3, 2, 1, 40, true, new SavedStallOrder("pain_du_hameau", 14), 12, 2, new[] { new KeyValuePair<string, long>("festival.moissons", 2026) }),
        });

    private static string SaveText(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));

    private static IEnumerable<string> PathsOf(SaveLoadResult r) => r.Report.Errors.Select(e => e.Path);

    [Fact]
    public void Sauvegarde_v46_aller_retour_et_versions_d_avant()
    {
        string text = SaveText(Hero(0).WithStalls(SampleStalls()));
        Assert.Contains(SaveVersion.Current, text, StringComparison.Ordinal);
        Assert.Contains("      \"stalls\": {\"made\": [{\"item\": \"item.brioche_doree\", \"quality\": \"superior\", \"count\": 1}, {\"item\": \"item.pain_de_campagne\", \"count\": 5}], "
            + "\"rented\": {\"boulangerie\": {\"reputation\": 120, \"day\": 12, \"served\": 3, \"sold\": 2, \"clerk\": 1, \"earned\": 40, \"held\": true, "
            + "\"slots\": [{\"item\": \"item.pain_de_campagne\", \"count\": 4}, {\"item\": \"item.tarte_renversee_aux_pommes\", \"quality\": \"superior\", \"signed\": true, \"count\": 1}], "
            + "\"order\": {\"id\": \"pain_du_hameau\", \"due\": 14}, \"taken\": 12, \"orders\": 2, \"feasts\": {\"festival.moissons\": 2026}}}},\n", text, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(read.Save!));   // forme canonique
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(text).RootElement));
        SavedStall s = read.Save!.Character!.Stalls.Of(Stall)!;
        Assert.Equal((120, 12L, 3, 2, 1, 40L, true, "pain_du_hameau", 14L, 12L, 2), (s.Reputation, s.Day, s.Served, s.Sold, s.Clerk, s.Earned, s.Held, s.Order!.Id, s.Order.Due, s.Taken, s.Orders));
        Assert.Equal(5, read.Save.Character.Stalls.MadeOf(Pain, ItemQuality.Normal));
        // Sans échoppe, rien n'est écrit ; une sauvegarde de version 45 (ou 44) est lue sans échoppe et réécrite en 46 ; « stalls » y est inconnu.
        string plain = SaveText(Hero(0));
        Assert.DoesNotContain("\"stalls\"", plain, StringComparison.Ordinal);
        foreach (int old in new[] { 45, 44 })
        {
            SaveLoadResult before = SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": " + old));
            Assert.True(before.IsValid, before.Report.ToString());
            Assert.True(before.Save!.Character!.Stalls.IsEmpty);
            Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(before.Save), StringComparison.Ordinal);
            Assert.Contains("$.data.character.stalls", PathsOf(SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": " + old))));
        }
        // L'Héroïque (v45) et les échoppes (v46) vont ensemble : l'Héroïque écrit d'abord, puis les échoppes ; une v45 avec son Héroïque est
        // lue telle quelle et réécrite en 46.
        var heroic = new SavedHeroic(new[] { new SavedHeroicRecord("crypte_chapelle", 36_000, 1) }, null, Array.Empty<string>());
        string both = SaveText(Hero(0).WithHeroic(heroic).WithStalls(SampleStalls()));
        int heroicAt = both.IndexOf("      \"heroic\": {", StringComparison.Ordinal), stallsAt = both.IndexOf("      \"stalls\": {", StringComparison.Ordinal);
        Assert.True(heroicAt > 0 && stallsAt > heroicAt, both);
        SaveLoadResult bothRead = SaveJsonReader.Read(both);
        Assert.True(bothRead.IsValid, bothRead.Report.ToString());
        Assert.Equal(both, SaveJsonReader.Write(bothRead.Save!));
        Assert.Equal((36_000L, false), (bothRead.Save!.Character!.Heroic.Records[0].Best, bothRead.Save.Character.Stalls.IsEmpty));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(both).RootElement));
        SaveLoadResult heroicOnly = SaveJsonReader.Read(SaveText(Hero(0).WithHeroic(heroic)).Replace(SaveVersion.Current, "\"schemaVersion\": 45"));
        Assert.True(heroicOnly.IsValid, heroicOnly.Report.ToString());
        Assert.Equal((false, true), (heroicOnly.Save!.Character!.Heroic.IsEmpty, heroicOnly.Save.Character.Stalls.IsEmpty));
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(heroicOnly.Save), StringComparison.Ordinal);
        Assert.True(SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": 33")).IsValid);
        // Formes refusées au chemin précis.
        const string r = "$.data.character.stalls.rented.boulangerie";
        Assert.Contains("$.data.character.stalls", PathsOf(SaveJsonReader.Read(plain.Replace("      \"crafts\"", "      \"stalls\": {},\n      \"crafts\""))));
        Assert.Contains(r + ".held", PathsOf(SaveJsonReader.Read(text.Replace("\"held\": true", "\"held\": false"))));
        Assert.Contains(r + ".served", PathsOf(SaveJsonReader.Read(text.Replace("\"served\": 3, ", ""))));
        Assert.Contains(r, PathsOf(SaveJsonReader.Read(text.Replace("\"reputation\": 120", "\"reputation\": 1001"))));
        Assert.Contains(r, PathsOf(SaveJsonReader.Read(text.Replace("\"served\": 3", "\"served\": 65"))));
        Assert.Contains(r + ".slots[1]", PathsOf(SaveJsonReader.Read(text.Replace("\"quality\": \"superior\", \"signed\": true", "\"quality\": \"masterwork\""))));
        Assert.Contains("$.data.character.stalls.made[0].quality", PathsOf(SaveJsonReader.Read(text.Replace("\"quality\": \"superior\", \"count\": 1}, {\"item\": \"item.pain",
            "\"quality\": \"masterwork\", \"count\": 1}, {\"item\": \"item.pain"))));
        Assert.Contains("$.data.character.stalls.made[1]", PathsOf(SaveJsonReader.Read(text.Replace("\"count\": 5}", "\"count\": 0}"))));
        Assert.Contains(r + ".taken", PathsOf(SaveJsonReader.Read(text.Replace("\"taken\": 12", "\"taken\": -1"))));
        Assert.Contains(r + ".orders", PathsOf(SaveJsonReader.Read(text.Replace("\"orders\": 2", "\"orders\": 0"))));
        Assert.Contains(r + ".bonus", PathsOf(SaveJsonReader.Read(text.Replace("\"reputation\": 120", "\"reputation\": 120, \"bonus\": 1"))));
        Assert.Contains("$.data.character.stalls", PathsOf(SaveJsonReader.Read(text.Replace("\"count\": 1}, {\"item\": \"item.pain_de_campagne\", \"count\": 5}",
            "\"count\": 1}, {\"item\": \"item.brioche_doree\", \"quality\": \"superior\", \"count\": 5}"))));   // pièce de ta main en double
    }

    // --- Règles pures ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Demande_du_jour_deterministe_et_bornee()
    {
        ArtisanStall s = Bakery;
        Assert.Equal(10, StallRules.ClientCount(s, "spring", false, false, WeatherMood.Fair));
        Assert.Equal(18, StallRules.ClientCount(s, "spring", true, false, WeatherMood.Changeable));
        Assert.Equal(24, StallRules.ClientCount(s, "winter", true, true, WeatherMood.Fair));   // 22 × 110 % = 24, au plus 24
        Assert.Equal(6, StallRules.ClientCount(s, "spring", false, false, WeatherMood.Rainy));   // moins de monde sous l'averse
        Assert.Equal(4, StallRules.ClientCount(s, "spring", false, false, WeatherMood.Stormy));
        Assert.Equal(9, StallRules.ClientCount(s, "summer", false, false, WeatherMood.Fair));
        for (long day = 0; day < 30; day++)
        {
            IReadOnlyList<StallCustomer> a = StallRules.Customers(s, "zone.vallons", day, "spring", day % 7 == 3, false, WeatherMood.Fair);
            IReadOnlyList<StallCustomer> b = StallRules.Customers(s, "zone.vallons", day, "spring", day % 7 == 3, false, WeatherMood.Fair);
            Assert.Equal(a.Select(c => (c.Index, c.Minute, c.Wish, c.Count, c.FallbackRoll)), b.Select(c => (c.Index, c.Minute, c.Wish, c.Count, c.FallbackRoll)));
            Assert.All(a, c => Assert.InRange(c.Minute, s.Open, s.Close - 1));
            Assert.All(a, c => Assert.NotNull(s.Good(c.Wish)));
            Assert.All(a, c => Assert.InRange(c.Count, 1, 2));
            Assert.Equal(a.OrderBy(c => c.Minute).ThenBy(c => c.Index).Select(c => c.Index), a.Select(c => c.Index));
        }
        // Deux jours différents, deux journées différentes.
        Assert.NotEqual(StallRules.Customers(s, "zone.vallons", 1, "spring", false, false, WeatherMood.Fair).Select(c => c.Minute),
            StallRules.Customers(s, "zone.vallons", 2, "spring", false, false, WeatherMood.Fair).Select(c => c.Minute));
        Assert.Equal("zone.vallons/stall/boulangerie/12", StallRules.DayKey("zone.vallons", Stall, 12));
    }

    [Fact]
    public void Prix_qualite_et_palier_des_villageois()
    {
        StallsBook book = Book.Value;
        StallGood pain = Bakery.Good(Pain)!;
        Assert.Equal(14, StallRules.Price(book, pain, ItemQuality.Normal, 100));
        Assert.Equal(18, StallRules.Price(book, pain, ItemQuality.Superior, 100));   // 17,5 arrondi au plus proche
        Assert.Equal(21, StallRules.Price(book, pain, ItemQuality.Masterwork, 100));
        Assert.Equal(17, StallRules.Price(book, pain, ItemQuality.Normal, 120));   // héros des villageois
        Assert.Equal(10, StallRules.Price(book, pain, ItemQuality.Normal, 70));   // haï
        Assert.Equal((1000, 0, 250), (StallRules.Gain(990, 40), StallRules.Gain(0, 0), StallRules.Gain(200, 50)));
    }

    [Fact]
    public void Offre_de_commande_fete_d_abord_une_fois_par_edition()
    {
        ArtisanStall s = Bakery;
        var none = new Dictionary<string, long>();
        // Pendant les Moissons (édition 2026) : la couronne des Moissons, une fois par édition.
        Func<string, long?> moissons = f => f == "festival.moissons" ? 2026 : (long?)null;
        Assert.Equal("couronne_des_moissons", StallRules.Offer(s, "zone.vallons", 5, "autumn", moissons, none)!.Id);
        StallOrder? after = StallRules.Offer(s, "zone.vallons", 5, "autumn", moissons, new Dictionary<string, long> { ["festival.moissons"] = 2026 });
        Assert.True(after is null || after.Festival is null);
        Assert.Equal("couronne_des_moissons", StallRules.Offer(s, "zone.vallons", 5, "autumn", moissons, new Dictionary<string, long> { ["festival.moissons"] = 2025 })!.Id);
        // Hors des fêtes : une commande ordinaire environ un jour sur deux, toujours la même pour le même jour.
        int offered = 0;
        for (long day = 0; day < 200; day++)
        {
            StallOrder? o = StallRules.Offer(s, "zone.vallons", day, "spring", _ => null, none);
            Assert.Same(o, StallRules.Offer(s, "zone.vallons", day, "spring", _ => null, none));
            if (o is null) continue;
            Assert.Null(o.Festival);
            offered++;
        }
        Assert.InRange(offered, 70, 130);
    }

    // --- Session ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Louer_poser_reprendre_refus_atomiques()
    {
        // V3.24.6b : le repli sans prévôt du marché (catalogue de version 1) : on loue à l'étal. Avec le prévôt, voir V3246bForgeOfficineTests.
        // Trop loin de l'étal, puis sans assez de cuivre : rien ne change.
        StallsBook v1 = BookV1.Value;
        WorldSession away = At(AwayX, AwayZ, 20, 9 * 60, Hero(500), book: v1);
        Assert.Null(away.StallInReach());
        string before = Snapshot(away);
        Assert.Equal(StallRefusal.TooFar, away.RentStall(Stall));
        Assert.Equal(before, Snapshot(away));
        WorldSession poor = At(AtX, AtZ, 20, 9 * 60, Hero(100), book: v1);
        Assert.Same(v1.Stall(Stall), poor.StallInReach());
        before = Snapshot(poor);
        Assert.Equal(StallRefusal.NotEnoughMoney, poor.RentStall(Stall));
        Assert.Equal(before, Snapshot(poor));
        Assert.Equal(StallRefusal.Unknown, poor.RentStall("echoppe_inconnue"));
        Assert.Equal(StallRefusal.NotRented, poor.PlaceOnStall(Stall, 0, 1));
        // Louée : le loyer payé, l'étal vide, les clients déjà passés ce jour-là ne repassent pas.
        WorldSession w = At(AtX, AtZ, 20, 9 * 60, WithStalls(Hero(500, new ItemStack(Pain, 8), new ItemStack(Croissant, 4)), new[] { (Pain, 5) }, null), book: v1);
        Assert.Equal(StallRefusal.None, w.RentStall(Stall));
        Assert.Equal(StallRefusal.AlreadyRented, w.RentStall(Stall));
        Assert.Equal(350, w.Money);
        SavedStall s = w.StallsState.Of(Stall)!;
        Assert.Equal((0, 20L, 0), (s.Reputation, s.Day, s.Slots.Count));
        Assert.Equal(w.StallCustomers(Bakery).Count(c => c.Minute <= 9 * 60), s.Served);
        // Poser : au plus les pièces de ta main (5 des 8 pains) ; les croissants ne sont pas de ta main.
        int pains = PlaceOf(w, Pain);
        before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Stall, pains, 6));
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Stall, PlaceOf(w, Croissant), 1));
        Assert.Equal(StallRefusal.NothingThere, w.PlaceOnStall(Stall, pains, 9));
        Assert.Equal(StallRefusal.NothingThere, w.PlaceOnStall(Stall, 99, 1));
        Assert.Equal(before, Snapshot(w));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Stall, pains, 5));
        Assert.Equal((3, 0), (w.Inventory.Count(Pain), w.MadeOf(Pain, ItemQuality.Normal)));
        Assert.Equal(new[] { (Pain, 5) }, w.StallsState.Of(Stall)!.Slots.Select(x => (x.Item, x.Count)));
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Stall, PlaceOf(w, Pain), 1));   // les trois autres ont été achetées
        // Reprendre : les pains reviennent au sac et redeviennent de ta main.
        Assert.Equal(StallRefusal.None, w.TakeFromStall(Stall, 0));
        Assert.Equal((8, 5, 0), (w.Inventory.Count(Pain), w.MadeOf(Pain, ItemQuality.Normal), w.StallsState.Of(Stall)!.Slots.Count));
        Assert.Equal(StallRefusal.NothingThere, w.TakeFromStall(Stall, 0));
        // Sauvegardée puis relue : l'échoppe louée et les pièces de ta main.
        SavedCharacter saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!.Character!;
        Assert.Equal((5, 20L), (saved.Stalls.MadeOf(Pain, ItemQuality.Normal), saved.Stalls.Of(Stall)!.Day));
    }

    [Fact]
    public void Etal_plein_et_pieces_signees()
    {
        // Six cases au premier palier (« mitron ») : une septième sorte de pièce ne tient pas.
        var made = new[] { (Pain, 10), (Croissant, 10), (Brioche, 10), ("item.miche_de_seigle", 10), ("item.chausson_aux_pommes", 10), ("item.pain_benit", 10), ("item.piece_montee", 1) };
        SavedCharacter hero = WithStalls(Hero(0, made.Select(m => new ItemStack(m.Item1, m.Item2)).ToArray()), made, Rented(20));
        WorldSession w = At(AtX, AtZ, 20, 6 * 60, hero);
        // Pain : 10 pièces, une case pleine (piles de 10) ; puis cinq autres sortes ; la septième : plus de place.
        for (int i = 0; i < 6; i++) Assert.Equal(StallRefusal.None, w.PlaceOnStall(Stall, PlaceOf(w, made[i].Item1), 10));
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.StallFull, w.PlaceOnStall(Stall, PlaceOf(w, "item.piece_montee"), 1));
        Assert.Equal(before, Snapshot(w));
        // Une pièce signée d'un autre ne se pose pas ; signée de ta main, sans compte de pièces faites.
        SavedCharacter signed = WithStalls(Hero(0, new ItemStack(Tarte, 1, null, ItemQuality.Superior, "odile"), new ItemStack(Tarte, 1, null, ItemQuality.Superior, "bastion")),
            Array.Empty<(string, int)>(), Rented(20));
        WorldSession s = At(AtX, AtZ, 20, 6 * 60, signed);
        before = Snapshot(s);
        Assert.Equal(StallRefusal.NotYours, s.PlaceOnStall(Stall, 0, 1));
        Assert.Equal(before, Snapshot(s));
        Assert.Equal(StallRefusal.None, s.PlaceOnStall(Stall, 1, 1));
        SavedStallSlot slot = s.StallsState.Of(Stall)!.Slots.Single();
        Assert.Equal((Tarte, ItemQuality.Superior, true, 1), (slot.Item, slot.Quality, slot.Signed, slot.Count));
        // Reprise : elle revient signée de ta main (une place du sac).
        Assert.Equal(StallRefusal.None, s.TakeFromStall(Stall, 0));
        Assert.Equal(1, s.Inventory.CountSigned(Tarte, "bastion", ItemQuality.Superior));
        // Une pièce que l'échoppe ne vend pas (une épée) : refusée.
        SavedCharacter sword = WithStalls(Hero(0, new ItemStack("item.epee_du_milicien", 1)), Array.Empty<(string, int)>(), Rented(20));
        Assert.Equal(StallRefusal.NotSellable, At(AtX, AtZ, 20, 6 * 60, sword).PlaceOnStall(Stall, 0, 1));
    }

    [Fact]
    public void Clients_heles_plafond_reputation_et_villageois()
    {
        var made = new[] { (Pain, 10), (Croissant, 10), (Brioche, 10), ("item.miche_de_seigle", 10), ("item.chausson_aux_pommes", 10), ("item.pain_benit", 10) };
        SavedCharacter hero = WithStalls(Hero(0, made.Select(m => new ItemStack(m.Item1, m.Item2)).ToArray()), made, Rented(21, served: 0));
        // Avant l'ouverture du marché (7 h) : on ne hèle personne.
        WorldSession w = At(AtX, AtZ, 21, 6 * 60 + 59, hero, story: true);
        Assert.Equal(StallRefusal.Closed, w.CallCustomer(Stall, out _));
        foreach ((string item, int count) in made) Assert.Equal(StallRefusal.None, w.PlaceOnStall(Stall, PlaceOf(w, item), count));
        Assert.Equal(0, w.Narrative!.Reputation("villagers"));
        for (int i = 0; i < 160 && w.Zone.Time.Minute < 7 * 60; i++) w.Step();   // 7 h : le marché ouvre (une minute du monde : 150 ticks)
        Assert.Equal(7 * 60, w.Zone.Time.Minute);
        w.DrainStallNotices();
        long money = w.Money;
        int customers = w.StallCustomers(Bakery).Count;
        var sales = new List<StallNotice>();
        StallRefusal last = StallRefusal.None;
        for (int i = 0; i < 64 && last == StallRefusal.None; i++)
        {
            last = w.CallCustomer(Stall, out StallNotice? n);
            if (last == StallRefusal.None && n != null && n.Kind == StallNoticeKind.Sale) sales.Add(n);
        }
        Assert.Contains(last, new[] { StallRefusal.NoCustomer, StallRefusal.CapReached, StallRefusal.Empty });
        SavedStall s = w.StallsState.Of(Stall)!;
        Assert.NotEmpty(sales);
        Assert.True(s.Earned <= Bakery.DailyCap, $"{s.Earned} cuivre pour un plafond de {Bakery.DailyCap}");
        Assert.Equal(sales.Sum(n => n.Copper), s.Earned);
        Assert.Equal(money + s.Earned, w.Money);
        Assert.Equal(sales.Sum(n => n.Count), s.Sold);
        Assert.Equal(0, s.Clerk);
        Assert.Equal(Math.Min(1000, 2 * s.Sold), s.Reputation);   // deux points de réputation de métier par pièce vendue en personne
        Assert.True(s.Held);
        Assert.True(s.Served <= customers);
        // Les villageois : +1 pour le jour de marché tenu, une seule fois.
        w.Step();
        Assert.Equal(1, w.Narrative.Reputation("villagers"));
        // Le plafond du jour : rien ne se vend au-delà.
        if (last == StallRefusal.CapReached)
        {
            string before = Snapshot(w);
            Assert.Equal(StallRefusal.CapReached, w.CallCustomer(Stall, out _));
            Assert.Equal(before, Snapshot(w));
        }
    }

    [Fact]
    public void En_ton_absence_le_commis_vend_trois_pieces_au_plus_sans_reputation()
    {
        var slots = new[] { new SavedStallSlot(Pain, ItemQuality.Normal, false, 10), new SavedStallSlot(Croissant, ItemQuality.Normal, false, 10),
            new SavedStallSlot(Brioche, ItemQuality.Normal, false, 10) };
        for (long day = 30; day < 36; day++)
        {
            // La veille, aucun client n'est encore passé ; le joueur est loin de l'étal, avant l'ouverture du marché du jour.
            SavedCharacter hero = WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(day - 1, reputation: 50, slots: slots));
            WorldSession w = At(AwayX, AwayZ, day, 6 * 60, hero);
            SavedStall s = w.StallsState.Of(Stall)!;
            IReadOnlyList<StallNotice> notices = w.DrainStallNotices();
            int sold = 30 - s.Pieces;
            Assert.InRange(sold, 0, Bakery.ClerkDaily);
            Assert.All(notices, n => Assert.Equal(StallNoticeKind.ClerkSale, n.Kind));
            Assert.Equal(sold, notices.Sum(n => n.Count));
            Assert.Equal(w.Money, notices.Sum(n => n.Copper));
            Assert.Equal(50, s.Reputation);   // sans réputation
            Assert.Equal((day, 0, 0, 0, 0L, false), (s.Day, s.Served, s.Sold, s.Clerk, s.Earned, s.Held));   // la journée nouvelle commence
        }
    }

    /// <summary>
    /// Adversarial (propriété) : des suites de gestes tirées au hasard (poser, reprendre, héler, livrer), avec des pièces achetées mêlées aux
    /// pièces de ta main, et (relecture indépendante de la PR #408) des pièces qui quittent le sac par une autre voie (vendues au marchand,
    /// mangées, rangées au coffre : retirées, puis le temps passe) et d'autres qui y entrent (achetées, reçues) : on ne vend jamais plus de
    /// pièces qu'on n'en a faites ; les pièces de ta main ne dépassent jamais ce que le sac contient ; un refus ne change rien ; le cuivre du
    /// jour ne dépasse jamais le plafond, et le gain net ne dépasse jamais ce que valent les pièces faites.
    /// </summary>
    [Fact]
    public void Acheter_puis_revendre_ne_rapporte_rien_propriete()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var random = new Random(seed);
            int madePains = random.Next(0, 12), boughtPains = random.Next(1, 8), madeCroissants = random.Next(0, 8), boughtCroissants = random.Next(0, 5);
            SavedCharacter hero = WithStalls(Hero(0, Stacks(Pain, madePains + boughtPains).Concat(Stacks(Croissant, Math.Max(1, madeCroissants + boughtCroissants))).ToArray()),
                new[] { (Pain, madePains), (Croissant, madeCroissants) }.Where(m => m.Item2 > 0), Rented(40 + seed));
            WorldSession w = At(AtX, AtZ, 40 + seed, 9 * 60, hero);
            int made = madePains + madeCroissants;
            long earnedTotal = 0;
            long maxUnit = Math.Max(w.StallPrice(Bakery, Pain, ItemQuality.Normal), w.StallPrice(Bakery, Croissant, ItemQuality.Normal));
            for (int step = 0; step < 80; step++)
            {
                string before = Snapshot(w);
                int op = random.Next(6);
                string item = random.Next(2) == 0 ? Pain : Croissant;
                StallRefusal r = StallRefusal.None;
                switch (op)
                {
                    case 0: r = w.PlaceOnStall(Stall, random.Next(-1, w.Inventory.Stacks.Count + 1), random.Next(0, 12)); break;
                    case 1: r = w.TakeFromStall(Stall, random.Next(-1, 4)); break;
                    case 2: r = w.CallCustomer(Stall, out _); break;
                    case 3: r = w.DeliverOrder(Stall, out _, out _); break;
                    case 4:
                        // Sortie du sac par une autre voie (marchand, repas, coffre), puis le temps passe.
                        int gone = Math.Min(random.Next(1, 4), w.Inventory.Available(item));
                        if (gone > 0) Assert.Equal(InventoryRefusal.None, w.Inventory.Remove(item, gone));
                        w.Step();
                        break;
                    default:
                        // Entrée d'une pièce achetée ou reçue (après le tick, comme un achat qui borne d'abord) : elle n'est pas de ta main.
                        w.Step();
                        if (w.Inventory.CanAdd(item, 2)) Assert.Equal(InventoryRefusal.None, w.Inventory.Add(item, 2));
                        break;
                }
                if (op <= 3 && r != StallRefusal.None) Assert.Equal(before, Snapshot(w));
                SavedStall s = w.StallsState.Of(Stall)!;
                int onStall = s.Pieces, credit = w.MadeOf(Pain, ItemQuality.Normal) + w.MadeOf(Croissant, ItemQuality.Normal);
                // Pièces de ta main : celles du compte, celles de l'étal et celles vendues n'excèdent jamais celles faites au départ.
                Assert.True(credit + onStall + s.Sold <= made, $"graine {seed}, geste {step} : {credit} + {onStall} + {s.Sold} > {made}");
                // Jamais plus de pièces de ta main que le sac n'en contient (le compte gardé, borné à chaque tick).
                foreach (string x in new[] { Pain, Croissant })
                    Assert.True(w.MadeOf(x, ItemQuality.Normal) <= w.Inventory.Stacks.Where(st => st.Item == x && st.SignedBy is null).Sum(st => st.Count));
                if (op >= 4)
                    foreach (string x in new[] { Pain, Croissant })
                        Assert.True(w.StallsState.MadeOf(x, ItemQuality.Normal) <= w.Inventory.Count(x), $"graine {seed}, geste {step} : compte gardé de {x}");
                Assert.True(s.Earned <= Bakery.DailyCap);
                earnedTotal = s.Earned;
            }
            Assert.Equal(earnedTotal, w.Money);
            // Gain net : jamais plus que les pièces faites au départ, chacune au prix de l'étal.
            Assert.True(w.Money <= made * maxUnit, $"graine {seed} : {w.Money} cuivre pour {made} pièces de ta main");
        }
    }

    /// <summary>
    /// Relecture indépendante de la PR #408 (grave) : fabriquer, vendre au marchand, racheter, puis poser ou livrer ne rapporte rien : une
    /// pièce de ta main sortie du sac perd sa marque pour de bon, la pièce rachetée ne la retrouve pas (ni dans le même instant, ni après une
    /// reprise), et la sauvegarde garde le compte borné.
    /// </summary>
    [Fact]
    public void Fabriquer_vendre_racheter_puis_poser_ou_livrer_ne_rapporte_rien()
    {
        // Au four de Firmin : trois pains fabriqués, de ta main.
        WorldSession oven = At(-1075.5, -31.5, 20, 9 * 60, Hero(100, new ItemStack("item.farine_de_ble", 3), new ItemStack("item.levain", 1)));
        Assert.Equal(CraftRefusal.None, oven.Craft("recipe.cuisine.pain_de_campagne", out _));
        Assert.Equal(3, oven.MadeOf(Pain, ItemQuality.Normal));
        SavedCharacter crafted = oven.Save().Character!;
        // À la taverne du Bourg (elle vend du pain) : vendus, puis rachetés dans le même instant (sans tick entre les deux).
        WorldSession inn = At(-940, -61.6, 20, 12 * 60, crafted, story: true, market: true);
        Assert.Equal(3, inn.MadeOf(Pain, ItemQuality.Normal));
        Assert.Equal(TradeRefusal.None, inn.Sell("merchant.taverne_ville", Pain, 3));
        Assert.Equal(0, inn.MadeOf(Pain, ItemQuality.Normal));   // borné au sac aussitôt
        Assert.Equal(TradeRefusal.None, inn.Buy("merchant.taverne_ville", Pain, 3));
        Assert.Equal((3, 0, 0), (inn.Inventory.Count(Pain), inn.MadeOf(Pain, ItemQuality.Normal), inn.StallsState.MadeOf(Pain, ItemQuality.Normal)));
        SavedCharacter bought = inn.Save().Character!;
        Assert.True(bought.Stalls.IsEmpty);   // écrit tel quel dans la sauvegarde
        // À l'étal, la partie reprise là, une commande de pains en cours : les pains rachetés ne se posent ni ne se livrent.
        SavedCharacter atStall = bought.WithStalls(new SavedStalls(Array.Empty<SavedMade>(),
            new[] { Rented(20, order: new SavedStallOrder("pain_du_hameau", 22), taken: 20) }));
        WorldSession w = At(AtX, AtZ, 20, 12 * 60, atStall);
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Stall, PlaceOf(w, Pain), 1));
        Assert.Equal(StallRefusal.Missing, w.DeliverOrder(Stall, out _, out _));
        Assert.Equal(before, Snapshot(w));
        Assert.Equal(0, w.OrderPiecesAt(Bakery, Bakery.Order("pain_du_hameau")!));
        // Même chose sans reprise : pains de ta main mangés (retirés, le temps passe), puis d'autres reçus : ils ne se posent pas.
        WorldSession eat = At(AtX, AtZ, 20, 12 * 60, WithStalls(Hero(0, new ItemStack(Pain, 4)), new[] { (Pain, 4) }, Rented(20)));
        Assert.Equal(InventoryRefusal.None, eat.Inventory.Remove(Pain, 4));
        eat.Step();
        Assert.Equal(0, eat.StallsState.MadeOf(Pain, ItemQuality.Normal));
        Assert.Equal(InventoryRefusal.None, eat.Inventory.Add(Pain, 4));
        Assert.Equal(StallRefusal.NotMade, eat.PlaceOnStall(Stall, PlaceOf(eat, Pain), 1));
    }

    /// <summary>
    /// Revue Codex de la PR #408 (P1) : après une vente (ou toute sortie de pièces de ta main du sac) sans tick entre les deux, chaque refus
    /// (achat, rachat, coffre, dialogue, et chaque geste de l'échoppe) laisse la partie identique : la même instance des échoppes, la même
    /// sauvegarde ; un geste accepté borne alors les pièces de ta main au sac d'avant lui.
    /// </summary>
    [Fact]
    public void Refus_apres_une_vente_sans_tick_ne_changent_rien()
    {
        // À la taverne du Bourg : trois pains de ta main vendus ; le compte gardé (3) n'est pas encore borné (aucun tick), la lecture l'est (0).
        WorldSession inn = At(-940, -61.6, 20, 12 * 60, WithStalls(Hero(100, new ItemStack(Pain, 3)), new[] { (Pain, 3) }, Rented(20)), story: true, market: true);
        Assert.Equal(TradeRefusal.None, inn.Sell("merchant.taverne_ville", Pain, 3));
        Assert.Equal((3, 0), (inn.StallsState.MadeOf(Pain, ItemQuality.Normal), inn.MadeOf(Pain, ItemQuality.Normal)));
        Assert.Equal(0, inn.Save().Character!.Stalls.MadeOf(Pain, ItemQuality.Normal));   // la sauvegarde écrit le compte borné, sans rien changer
        void Unchanged(Func<object> refused, object expected)
        {
            SavedStalls stalls = inn.StallsState;
            string before = Snapshot(inn);
            Assert.Equal(expected, refused());
            Assert.Same(stalls, inn.StallsState);
            Assert.Equal(before, Snapshot(inn));
        }
        Unchanged(() => inn.Buy("merchant.taverne_ville", Pain, 0), TradeRefusal.InvalidCount);
        Unchanged(() => inn.Buy("merchant.taverne_ville", "item.inconnu", 1), TradeRefusal.UnknownItem);
        Unchanged(() => inn.Buy("merchant.taverne_ville", Brioche, 1), TradeRefusal.NotForSale);
        Unchanged(() => inn.BuyBack("merchant.taverne_ville", 99), TradeRefusal.NothingToBuyBack);
        Unchanged(() => inn.ChestTake(0, 1), inn.ChestTake(0, 1));   // pas de maison ici : refusé
        Assert.NotEqual(HomeRefusal.None, inn.ChestTake(0, 1));
        Unchanged(() => inn.Choose(0, out _, out _), inn.Choose(0, out _, out _));   // aucun dialogue ouvert : refusé
        Assert.NotEqual(DialogueRefusal.None, inn.Choose(0, out _, out _));
        foreach (Func<StallRefusal> gesture in new Func<StallRefusal>[] { () => inn.PlaceOnStall(Stall, 0, 1), () => inn.CallCustomer(Stall, out _),
                     () => inn.TakeOrder(Stall), () => inn.DeliverOrder(Stall, out _, out _), () => inn.RentStall(Stall) })
            Unchanged(() => gesture(), gesture());   // loin de l'étal (ou déjà louée) : refusé
        // Accepté : l'achat borne d'abord les pièces de ta main au sac d'avant lui (0), puis les pains achetés entrent.
        Assert.Equal(TradeRefusal.None, inn.Buy("merchant.taverne_ville", Pain, 3));
        Assert.Equal((0, 3), (inn.StallsState.MadeOf(Pain, ItemQuality.Normal), inn.Inventory.Count(Pain)));

        // À l'étal : quatre de six pains de ta main sortis du sac (vendus, mangés, rangés) sans tick ; chaque refus de l'échoppe ne change rien.
        SavedCharacter hero = WithStalls(Hero(0, new ItemStack(Pain, 6), new ItemStack(Croissant, 2)), new[] { (Pain, 6) },
            Rented(20, slots: new[] { new SavedStallSlot(Croissant, ItemQuality.Normal, false, 1) }, order: new SavedStallOrder("pain_du_hameau", 22), taken: 20));
        WorldSession w = At(AtX, AtZ, 20, 6 * 60, hero);
        Assert.Equal(InventoryRefusal.None, w.Inventory.Remove(Pain, 4));
        Assert.Equal((6, 2), (w.StallsState.MadeOf(Pain, ItemQuality.Normal), w.MadeOf(Pain, ItemQuality.Normal)));
        void Same(Func<StallRefusal> refused, StallRefusal expected)
        {
            SavedStalls stalls = w.StallsState;
            string before = Snapshot(w);
            Assert.Equal(expected, refused());
            Assert.Same(stalls, w.StallsState);
            Assert.Equal(before, Snapshot(w));
        }
        Same(() => w.PlaceOnStall(Stall, PlaceOf(w, Pain), 3), StallRefusal.NothingThere);   // deux pains au sac
        Same(() => w.PlaceOnStall(Stall, PlaceOf(w, Croissant), 1), StallRefusal.NotMade);   // croissants achetés
        Same(() => w.TakeFromStall(Stall, 9), StallRefusal.NothingThere);
        Same(() => w.CallCustomer(Stall, out _), StallRefusal.Closed);   // 6 h : marché fermé
        Same(() => w.TakeOrder(Stall), StallRefusal.OrderPending);
        Same(() => w.DeliverOrder(Stall, out _, out _), StallRefusal.Missing);   // deux pains de ta main pour six
        Same(() => w.RentStall(Stall), StallRefusal.AlreadyRented);
        // Accepté : la pose garde le compte borné (deux de ta main, deux posés : plus aucun).
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Stall, PlaceOf(w, Pain), 2));
        Assert.Equal((0, 0), (w.StallsState.MadeOf(Pain, ItemQuality.Normal), w.MadeOf(Pain, ItemQuality.Normal)));
        // Reprendre les deux pains posés les rend à ta main (et seulement eux).
        int slot = w.StallsState.Of(Stall)!.Slots.Select((x, i) => (x, i)).Single(t => t.x.Item == Pain).i;
        Assert.Equal(StallRefusal.None, w.TakeFromStall(Stall, slot));
        Assert.Equal((2, 2), (w.MadeOf(Pain, ItemQuality.Normal), w.Inventory.Count(Pain)));
    }

    /// <summary>
    /// Relecture indépendante de la PR #408 (moyen) : la réserve du combat à l'ouverture de la session laisse libres les pièces de ta main
    /// (et seulement elles) ; un compte plus grand que le sac est borné dès l'ouverture (la réserve ne descend jamais sous zéro) ; tout
    /// poser puis vouloir manger : plus rien à boire, aucune exception aux ticks.
    /// </summary>
    [Fact]
    public void Reserve_du_combat_et_pieces_de_ta_main()
    {
        Assert.Equal(8, At(AwayX, AwayZ, 20, 6 * 60, Hero(0, new ItemStack(Pain, 8))).Inventory.Reserved(Pain));   // sans pièce de ta main
        WorldSession some = At(AwayX, AwayZ, 20, 6 * 60, WithStalls(Hero(0, new ItemStack(Pain, 8)), new[] { (Pain, 5) }, null));
        Assert.Equal((3, 5, 5), (some.Inventory.Reserved(Pain), some.MadeOf(Pain, ItemQuality.Normal), some.Inventory.Available(Pain)));
        WorldSession stale = At(AwayX, AwayZ, 20, 6 * 60, WithStalls(Hero(0, new ItemStack(Pain, 4)), new[] { (Pain, 12) }, null));
        Assert.Equal((0, 4, 4), (stale.Inventory.Reserved(Pain), stale.MadeOf(Pain, ItemQuality.Normal), stale.Save().Character!.Stalls.MadeOf(Pain, ItemQuality.Normal)));
        WorldSession all = At(AtX, AtZ, 20, 6 * 60, WithStalls(Hero(0, new ItemStack(Pain, 5)), new[] { (Pain, 5) }, Rented(20)));
        Assert.Equal(0, all.Inventory.Reserved(Pain));
        Assert.Equal(StallRefusal.None, all.PlaceOnStall(Stall, PlaceOf(all, Pain), 5));
        Assert.DoesNotContain(Pain, all.Drinkable());
        Assert.Throws<InvalidOperationException>(() => all.Drink(Pain));
        for (int i = 0; i < 5; i++) all.Step();
        Assert.Equal((5, 0), (all.StallsState.Of(Stall)!.Pieces, all.Inventory.Count(Pain)));
    }

    [Fact]
    public void Fabrication_compte_les_pieces_de_ta_main()
    {
        // Au four de Firmin : trois pains fabriqués sont de ta main (sans marque).
        WorldSession w = At(-1075.5, -31.5, 20, 9 * 60, Hero(0, new ItemStack("item.farine_de_ble", 3), new ItemStack("item.levain", 1)));
        Assert.Equal(CraftRefusal.None, w.Craft("recipe.cuisine.pain_de_campagne", out CraftEvent? done));
        Assert.Equal(3, done!.Count);
        Assert.Equal(3, w.MadeOf(Pain, ItemQuality.Normal));
        // Le levain (qui ne se vend pas à l'étal) ne se compte pas ; sans catalogue des échoppes, rien ne se compte.
        WorldSession levain = At(-1075.5, -31.5, 20, 9 * 60, Hero(0, new ItemStack("item.farine_de_ble", 2)));
        Assert.Equal(CraftRefusal.None, levain.Craft("recipe.cuisine.levain", out _));
        Assert.True(levain.StallsState.IsEmpty);
        WorldSession none = At(-1075.5, -31.5, 20, 9 * 60, Hero(0, new ItemStack("item.farine_de_ble", 3), new ItemStack("item.levain", 1)));
        none.UseStalls(null);
        Assert.Equal(CraftRefusal.None, none.Craft("recipe.cuisine.pain_de_campagne", out _));
        Assert.True(none.StallsState.IsEmpty);
    }

    [Fact]
    public void Commande_prise_livree_ou_perdue()
    {
        // Prise : un jour où l'échoppe en offre une (sans fête : pas d'histoire).
        long day = Enumerable.Range(60, 40).Select(d => (long)d).First(d => StallRules.Offer(Bakery, "zone.vallons", d, WorldCalendar.Seasons[WorldCalendar.SeasonIndexOf(d)],
            _ => null, new Dictionary<string, long>()) != null);
        StallOrder offer = StallRules.Offer(Bakery, "zone.vallons", day, WorldCalendar.Seasons[WorldCalendar.SeasonIndexOf(day)], _ => null, new Dictionary<string, long>())!;
        WorldSession w = At(AtX, AtZ, day, 9 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(day)));
        Assert.Same(offer, w.StallOffer(Bakery));
        Assert.Equal(StallRefusal.NoOrder, w.DeliverOrder(Stall, out _, out _));
        Assert.Equal(StallRefusal.None, w.TakeOrder(Stall));
        Assert.Equal((offer.Id, day + offer.Days, day), (w.StallsState.Of(Stall)!.Order!.Id, w.StallsState.Of(Stall)!.Order!.Due, w.StallsState.Of(Stall)!.Taken));
        Assert.Null(w.StallOffer(Bakery));
        Assert.Equal(StallRefusal.OrderPending, w.TakeOrder(Stall));
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.Missing, w.DeliverOrder(Stall, out _, out _));
        Assert.Equal(before, Snapshot(w));

        // Livrée : quatre pains de l'étal, puis deux du sac (de ta main) ; les pains achetés ne comptent pas.
        var order = new SavedStallOrder("pain_du_hameau", 72);
        SavedCharacter hero = WithStalls(Hero(0, new ItemStack(Pain, 5)), new[] { (Pain, 2) },
            Rented(70, reputation: 280, slots: new[] { new SavedStallSlot(Pain, ItemQuality.Normal, false, 4) }, order: order, taken: 70));
        WorldSession d = At(AtX, AtZ, 70, 6 * 60, hero);
        Assert.Equal(6, d.OrderPiecesAt(Bakery, Bakery.Order("pain_du_hameau")!));
        Assert.Equal(StallRefusal.None, d.DeliverOrder(Stall, out long reward, out _));
        SavedStall s = d.StallsState.Of(Stall)!;
        Assert.Equal((110L, 110L, 310, 1, 0, 3, 0), (reward, d.Money, s.Reputation, s.Orders, s.Slots.Count, d.Inventory.Count(Pain), d.MadeOf(Pain, ItemQuality.Normal)));
        Assert.Null(s.Order);
        Assert.Contains(d.DrainStallNotices(), n => n.Kind == StallNoticeKind.TierUp && n.Reputation == 1);   // « fournier »
        // Pas assez de pièces de ta main (deux faites, cinq achetées) : rien ne change.
        WorldSession short_ = At(AtX, AtZ, 70, 6 * 60, WithStalls(Hero(0, new ItemStack(Pain, 7)), new[] { (Pain, 2) }, Rented(70, order: order, taken: 70)));
        before = Snapshot(short_);
        Assert.Equal(StallRefusal.Missing, short_.DeliverOrder(Stall, out _, out _));
        Assert.Equal(before, Snapshot(short_));
        // Perdue : le dernier jour passé, la commande disparaît (rien d'autre n'est perdu).
        WorldSession late = At(AwayX, AwayZ, 73, 6 * 60, WithStalls(Hero(0, new ItemStack(Pain, 6)), new[] { (Pain, 6) }, Rented(73, order: order, taken: 70)));
        Assert.Null(late.StallsState.Of(Stall)!.Order);
        Assert.Contains(late.DrainStallNotices(), n => n.Kind == StallNoticeKind.OrderExpired && n.Order == "pain_du_hameau");
        Assert.Equal((6, 6), (late.Inventory.Count(Pain), late.MadeOf(Pain, ItemQuality.Normal)));
    }

    // --- Lieu d'essai et affichage -----------------------------------------------------------------------------------------------

    private static AdventureSession OpenEssai()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3246_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, V3242TestData.Scenarios, EssaiSave.StallPlace).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, V3242TestData.Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    [Fact]
    public void Lieu_d_essai_etal_l_echoppe_en_jeu()
    {
        Assert.Contains(EssaiSave.Places, p => p.Id == EssaiSave.StallPlace);
        Assert.Contains(EssaiSave.StallPlace, EssaiSave.Usage, StringComparison.Ordinal);
        AdventureSession a = OpenEssai();
        Assert.NotNull(a.StallsBook);
        Assert.Same(a.StallsBook!.Stall(Stall), a.StallHere);
        Assert.Equal("F : tenir ton échoppe (Boulangerie)", a.StallHint);
        Assert.True(a.Interact());
        Assert.Equal(Stall, a.StallOpen);
        Assert.True(a.StallRented);
        Assert.Equal("Boulangerie", a.StallTitle);
        Assert.StartsWith("Mitron · réputation de métier 290 / 1000 · 6 cases · palier suivant : Fournier à 300", a.StallTierText, StringComparison.Ordinal);
        Assert.Contains("Firmin a vendu 0 sur 3", a.StallDayText, StringComparison.Ordinal);
        Assert.Single(a.StallSlots());
        // Au sac : deux brioches achetées ne sont pas de ta main (4 sur 6), la tarte signée l'est.
        StallBagLine brioches = a.StallBag().Single(l => l.Item == Brioche);
        Assert.Equal(4, brioches.Placeable);
        Assert.Equal("Brioche dorée ×6 · de ta main : 4", brioches.Text);
        Assert.Equal(1, a.StallBag().Single(l => l.Item == Tarte).Placeable);
        // La commande « Le pain du hameau » est prête : livrée, cuivre et réputation de métier.
        Assert.True(a.StallOrderReady);
        long money = a.World.Money;
        a.DrainMessages();
        Assert.True(a.DeliverStallOrder());
        Assert.Equal(money + 110, a.World.Money);
        Assert.Contains(a.DrainMessages(), m => m == "Commande livrée : +110 cuivre, +30 de réputation de métier.");
        // Poser les brioches de ta main, héler : un client achète, la vente s'annonce et un client s'arrête à l'étal.
        Assert.True(a.PlaceOnStall(brioches.Place, 4));
        Assert.False(a.PlaceOnStall(a.StallBag().Single(l => l.Item == Brioche).Place, 1));
        Assert.Contains(a.DrainMessages(), m => m.StartsWith("Échoppe : seules se vendent les pièces de ta main", StringComparison.Ordinal));
        int calls = 0;
        var news = new List<string>();
        // V3.30.0 : c'est un habitué ou un passant qui a un caractère ; s'il marchande, le héler encore le sert au prix affiché.
        while (!news.Any(m => m.Contains(" t'achète ", StringComparison.Ordinal)) && a.StallCanCall && calls++ < 20)
        {
            a.CallCustomer();
            news.AddRange(a.DrainMessages());
        }
        Assert.NotEmpty(a.StallVisits);
        Assert.Contains(news, m => m.Contains(" t'achète ", StringComparison.Ordinal));
        a.CloseStall();
        Assert.Null(a.StallOpen);
        // Sauvegardée puis rechargée : l'échoppe telle quelle.
        a.Save();
        SavedStall saved = SaveJsonReader.ReadFile(a.SavePath).Save!.Character!.Stalls.Of(Stall)!;
        Assert.Equal(a.World.StallsState.Of(Stall)!.Reputation, saved.Reputation);
        Assert.Equal(1, saved.Orders);
    }

    [Fact]
    public void Unity_branche_la_fenetre_de_l_echoppe()
    {
        string root = Lot93UnityPackageTests.Root;
        string game = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "EdsGame.cs"));
        string view = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "StallView.cs"));
        // Comme la chronique : la fenêtre fige le jeu, couvre les boutons, bloque les raccourcis ; Échap ou F la ferment ; la touche qui
        // la ferme ne la rouvre pas.
        Assert.Contains("reading = reading || atStall || watching;", game, StringComparison.Ordinal);   // V3.24.8 : et la scène d'un Écho
        Assert.Contains("|| a.StallOpen != null || _stallClosedAt == Time.frameCount ||", game, StringComparison.Ordinal);
        Assert.Contains("|| _adventure.StallOpen != null", game, StringComparison.Ordinal);
        Assert.Contains("a.CloseStall();", game, StringComparison.Ordinal);
        Assert.Contains("_stall.DrawPanel(_adventure)", game, StringComparison.Ordinal);
        Assert.Contains("a.StallHint is string stall", game, StringComparison.Ordinal);
        foreach (string call in new[] { "a.RentStall()", "a.TakeFromStall(", "a.PlaceOnStall(", "a.CallCustomer()", "a.TakeStallOrder()", "a.DeliverStallOrder()" })
            Assert.Contains(call, view, StringComparison.Ordinal);
        // Chaque texte cité par la fenêtre et les annonces existe (textes 0.73.0).
        string runtime = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "AdventureSession.Stalls.cs")) + view;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(runtime, "\"(text\\.v3246\\.[a-z0-9_.]+)\""))
            if (!m.Groups[1].Value.EndsWith(".", StringComparison.Ordinal)) Assert.True(Texts.Has(m.Groups[1].Value), m.Groups[1].Value);   // « why. » : préfixe
        foreach (StallRefusal r in Enum.GetValues<StallRefusal>().Where(r => r != StallRefusal.None))
            Assert.True(Texts.Has("text.v3246.stall.why." + r.ToString().ToLowerInvariant()), r.ToString());
    }
}
