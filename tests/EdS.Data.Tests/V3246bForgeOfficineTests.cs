using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Crafting;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.6b (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30, et du 20 décembre 2026) : la
/// forge-armurerie et l'officine sur le moteur commun, par les données seulement ; le prévôt du marché, auprès de qui se louent les étals
/// (catalogue des échoppes en version 2, la version 1 encore lue : on y loue à l'étal) ; le repli d'une partie d'avant lui qui a déjà loué la
/// boulangerie ; l'histoire en version 19 (128 PNJ et dialogues) ; les villageois gagnés une fois par jour tenu, quelle que soit l'échoppe ;
/// tests adversariaux de l'or pour les nouveaux métiers (acheter puis revendre, plafond du jour, commis) ; lieux d'essai « forge »,
/// « officine » et « prevot ».
/// </summary>
[Trait("Category", "World")]
public class V3246bForgeOfficineTests
{
    private const string Forge = "forge_armurerie", Officine = "officine", Bakery = "boulangerie", Provost = "npc.v3246b.prevot";
    private const string Fer = "item.fer_a_cheval", Pointes = "item.pointes_de_fleche", Potion = "item.potion_de_soin", Tisane = "item.tisane_de_sauge";

    private static ItemCatalog Items => V11TestData.ItemsCatalog;
    private static TextCatalog Texts => V11TestData.Texts;
    private static readonly Lazy<ZoneDefinition> Vallons = new(() => V3242TestData.Vallons());
    private static readonly Lazy<CraftingBook> Crafting = new(() => CraftingJsonReader.ReadFile(CraftingJsonReader.PathIn(DataDirectory), Texts, Vallons.Value, Items).Book!);
    private static StoryBook Story => V3242TestData.Story.Value;

    private static StallsReferences Refs => new() { Texts = Texts, Story = Story, Items = Items, Crafting = Crafting.Value, Feasts = FetesF4EtalTests.Feasts.Value };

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

    private static ArtisanStall Def(string id) => Book.Value.Stall(id)!;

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

    private static WorldSession At(double x, double z, long day, int minute, SavedCharacter hero, bool story = false, StallsBook? book = null)
    {
        ZoneDefinition zone = ZoneAt(x, z);
        var w = new WorldSession(new WorldSave("zone.vallons", TickAt(day, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData,
            V11TestData.Progression, Items, story ? V11TestData.Book(zone) : null, Crafting.Value);
        w.UseStalls(book ?? Book.Value);
        w.Step();
        return w;
    }

    /// <summary>Place derrière l'étal <paramref name="stall"/> (1,5 m, à l'opposé de son sens).</summary>
    private static (double X, double Z) Behind(string stall)
    {
        ArtisanStall s = Def(stall);
        return (s.At.X.Raw / 1e4 - 1.5 * s.Facing.X.Raw / 1e4, s.At.Z.Raw / 1e4 - 1.5 * s.Facing.Z.Raw / 1e4);
    }

    private static WorldSession AtStall(string stall, long day, int minute, SavedCharacter hero, bool story = false)
    {
        (double x, double z) = Behind(stall);
        return At(x, z, day, minute, hero, story);
    }

    /// <summary>Devant le prévôt du marché (2 m au sud de lui).</summary>
    private static WorldSession AtProvost(long day, int minute, SavedCharacter hero, bool story = true) =>
        At(EssaiSave.ProvostX, EssaiSave.ProvostZ + 2, day, minute, hero, story);

    private static SavedCharacter Hero(long money, params ItemStack[] items) => V11TestData.Hero(money, items);

    private static IEnumerable<ItemStack> Stacks(string item, int count, int per = 5)
    {
        for (int left = count; left > 0; left -= per) yield return new ItemStack(item, Math.Min(per, left));
    }

    private static SavedStall Rented(string stall, long day, int reputation = 0, IEnumerable<SavedStallSlot>? slots = null, SavedStallOrder? order = null, long taken = -1) =>
        new SavedStall(stall, reputation, slots ?? Array.Empty<SavedStallSlot>(), day, 0, 0, 0, 0, false, order, taken);

    private static SavedCharacter WithStalls(SavedCharacter hero, IEnumerable<(string Item, int Count)> made, params SavedStall[] stalls) =>
        hero.WithStalls(new SavedStalls(made.Where(m => m.Count > 0).Select(m => new SavedMade(m.Item, ItemQuality.Normal, m.Count)), stalls));

    private static string Snapshot(WorldSession w) => SaveJsonReader.Write(w.Save());

    private static int PlaceOf(WorldSession w, string item)
    {
        for (int i = 0; i < w.Inventory.Stacks.Count; i++) if (w.Inventory.Stacks[i].Item == item && w.Inventory.Stacks[i].SignedBy is null) return i;
        return -1;
    }

    // --- Formats ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Formats_versions_et_prevot_au_chemin_precis()
    {
        // Catalogue des échoppes en version 2 : le prévôt du marché ; la version 1 reste lue (sans prévôt : on loue à l'étal).
        Assert.Equal((4, 2, 1), (StallsValidator.CurrentSchemaVersion, StallsValidator.ProvostSince, StallsValidator.FirstSchemaVersion));   // V3.24.6c : version 3 (faits d'une commande)
        StallsBook book = Book.Value;
        Assert.Equal((4, "0.4.0-provisoire", Provost), (book.SchemaVersion, book.ContentVersion, book.Provost));
        StallsBook v1 = V3246EchoppesTests.BookV1.Value;
        Assert.Equal(1, v1.SchemaVersion);
        Assert.Null(v1.Provost);
        Assert.Equal(book.Stalls.Select(s => s.Id), v1.Stalls.Select(s => s.Id));
        AssertError(ReadStalls(r => r["schemaVersion"] = 1), "$.data.provost", ValidationCode.UnknownField);   // le prévôt n'existe pas en version 1
        AssertError(ReadStalls(r => r["data"]!["provost"] = "npc.personne"), "$.data.provost", ValidationCode.UnknownReference);
        AssertError(ReadStalls(r => r["data"]!["provost"] = "prevot"), "$.data.provost", ValidationCode.InvalidValue);
        AssertError(ReadStalls(r => r["data"]!["provost"] = 3), "$.data.provost", ValidationCode.WrongType);
        Assert.True(ReadStalls(r =>
        {
            r["data"]!.AsObject().Remove("provost");
            r["data"]!.AsObject().Remove("cross");   // V3.24.6d : les commandes croisées demandent un prévôt
        }).IsValid);   // version 2 sans prévôt : permis (on loue à l'étal)
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "stalls.schema.json"));
        JsonObject shipped = JsonNode.Parse(File.ReadAllText(StallsJsonReader.PathIn(DataDirectory)))!.AsObject();
        Assert.True(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));
        shipped["schemaVersion"] = 1;
        shipped["data"]!.AsObject().Remove("provost");
        Assert.True(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));

        // Histoire en version 19 : 128 PNJ et 128 dialogues (64 avant) ; le prévôt, les deux commis et sœur Hildegarde (version 20 depuis la V3.24.7 : la lune).
        Assert.Equal((20, 19, 18, 128, 128, 64, 64), (StoryValidator.CurrentSchemaVersion, StoryValidator.Schema19, StoryValidator.Schema18, StoryValidator.MaxNpcs, StoryValidator.MaxDialogues,
            StoryValidator.MaxNpcsBefore19, StoryValidator.MaxDialoguesBefore19));
        Assert.Equal((20, "0.56.0-provisoire"), (Story.SchemaVersion, Story.ContentVersion));   // 0.49.0 : météo (PR #409)
        Assert.True(Story.Npcs.Count > 64);
        foreach (string npc in new[] { Provost, "npc.v3246b.commis_forge", "npc.v3246b.commis_officine", "npc.v3246b.soeur_infirmiere" }) Assert.True(Story.HasNpc(npc), npc);
        JsonObject story = JsonNode.Parse(File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)))!.AsObject();
        story["schemaVersion"] = 18;   // une histoire de version 18 garde ses 64 PNJ au plus
        StoryLoadResult old = StoryJsonReader.ReadStory(story.ToJsonString(), Texts, V11TestData.Zone(), Items, V16TestData.Interiors);
        Assert.Null(old.Story);
        Assert.Contains(old.Report.Errors, e => e.Path == "$.data.npcs");

        // Versions des données (textes 0.78.0, objets 0.40.0, marchands 0.33.0 : nuits de lune fendue, V3.24.7 ; textes 0.77.0, objets 0.39.0, métiers 0.22.0 ; 0.74.0, 0.37.0 : météo, PR #409 ; textes 0.75.0 : onglet Chronique, PR #412 ;
        // textes 0.76.0, objets 0.38.0 : album complet, PR #413).
        Assert.Equal("0.84.0-provisoire", Texts.ContentVersion);
        Assert.Equal("0.43.0-provisoire", Items.ContentVersion);
        Assert.Equal("0.24.0-provisoire", Crafting.Value.ContentVersion);
        Assert.Equal("0.35.0-provisoire", V11TestData.ShippedMerchants.ContentVersion);
    }

    [Fact]
    public void Forge_armurerie_et_officine_par_les_donnees()
    {
        ArtisanStall forge = Def(Forge), officine = Def(Officine);
        // Décisions de Damien : un commis par métier, trois pièces par jour au plus sans réputation ; un plafond de gains par jour à chaque échoppe.
        Assert.Equal(("forge", "zone.vallons", "npc.v3246b.commis_forge", 3, 350L, 200L), (forge.Profession, forge.Zone, forge.Clerk, forge.ClerkDaily, forge.DailyCap, forge.Rent));
        Assert.Equal(("herboristerie", "zone.vallons", "npc.v3246b.commis_officine", 3, 300L, 200L),
            (officine.Profession, officine.Zone, officine.Clerk, officine.ClerkDaily, officine.DailyCap, officine.Rent));
        Assert.Equal(new[] { "Frappeur", "Forgeron du marché", "Maître armurier des Vallons" }, forge.Tiers.Select(t => Texts.Get(t.Name)));
        Assert.Equal(new[] { "Cueilleur de simples", "Herboriste du marché", "Maître herboriste des Vallons" }, officine.Tiers.Select(t => Texts.Get(t.Name)));
        foreach (ArtisanStall s in new[] { forge, officine })
        {
            Assert.Equal(new[] { 6, 9, 12 }, s.Tiers.Select(t => t.Slots));
            Assert.Equal(new[] { 0, 300, 700 }, s.Tiers.Select(t => t.Floor));
            // Seules les pièces de ta main : chaque pièce sort d'une recette ou d'une récolte du métier ; une pièce, une échoppe.
            Assert.All(s.Goods, g => Assert.True(StallsValidator.MadeBy(Crafting.Value, s.Profession, g.Item), g.Item));
            Assert.All(s.Goods, g => Assert.Same(s, Book.Value.SellerOf(g.Item)));
            Assert.All(s.Orders, o => Assert.NotNull(s.Good(o.Item)));
            Assert.All(s.Orders, o => Assert.True(Texts.Has(o.From), o.From));
            // Des pièces à vendre aux villageois, jamais un équipement (la réputation de métier ne donne jamais de puissance).
            Assert.All(s.Goods, g => Assert.True(Items.TryGetItem(g.Item, out ItemDefinition d) && d.Type != ItemType.Equipment, g.Item));
            Assert.True(Texts.Has(s.Name));
        }
        // Forge-armurerie : fers, outils, pièces d'armure ; la garde et les mercenaires commandent.
        foreach (string item in new[] { Fer, Pointes, "item.anneaux_de_maille", "item.serpe", "item.ferrure" }) Assert.NotNull(forge.Good(item));
        foreach (string o in new[] { "pointes_des_archers", "anneaux_de_la_releve", "pierres_des_mercenaires", "lot_de_la_garnison" }) Assert.NotNull(forge.Order(o));
        Assert.StartsWith("Aldric", Texts.Get(forge.Order("pointes_des_archers")!.From), StringComparison.Ordinal);
        Assert.Contains("mercenaires", Texts.Get(forge.Order("pierres_des_mercenaires")!.From), StringComparison.Ordinal);
        Assert.Equal(new[] { ("festival.grand_tournoi", "tir"), ("festival.artisans", "atelier") },
            forge.Orders.Where(o => o.Festival != null).Select(o => (o.Festival!, o.Activity!)));
        // Officine : l'abbaye et les malades, selon la saison (rhumes d'hiver, fièvres d'été).
        StallOrder colds = officine.Order("tisanes_de_l_infirmerie")!, fevers = officine.Order("febrifuges_de_l_hospice")!;
        Assert.True(colds.InSeason("winter") && !colds.InSeason("summer"));
        Assert.True(fevers.InSeason("summer") && !fevers.InSeason("winter"));
        Assert.StartsWith("Sœur Hildegarde", Texts.Get(colds.From), StringComparison.Ordinal);
        Assert.StartsWith("Frère Aubin", Texts.Get(fevers.From), StringComparison.Ordinal);
        Assert.True(officine.Demand.SeasonPercent("winter") > 100 && officine.Demand.SeasonPercent("summer") > 100);
        Assert.Equal(new[] { ("festival.givre", "presents"), ("festival.grand_tournoi", "joute") },
            officine.Orders.Where(o => o.Festival != null).Select(o => (o.Festival!, o.Activity!)));
        // Les recettes nouvelles (forge et herboristerie), à la forge de Maëlle.
        foreach (string r in new[] { "recipe.forge.fer_a_cheval", "recipe.forge.pointes_de_fleche", "recipe.forge.anneaux_de_maille", "recipe.forge.serpe",
                     "recipe.herboristerie.tisane_de_sauge", "recipe.herboristerie.febrifuge_de_lune", "recipe.herboristerie.onguent_des_simples" })
            Assert.Equal("forge", Crafting.Value.Recipe(r).Place);
    }

    /// <summary>
    /// Les étals et le prévôt au marché du Bourg : hors des obstacles ; chaque étal à plus de 6 m de toute place d'un PNJ des Vallons (emploi
    /// du temps, abri de pluie et place de fête compris : on tient l'étal à 3 m sans PNJ à portée de parole) et des autres étals (on n'en tient
    /// qu'un) ; les commis à plus de 6 m des étals. Relecture indépendante de la PR #415 : le prévôt était à 1,6 m de la promenade de l'habitant
    /// (16 h à 17 h), F pouvait ouvrir le mauvais dialogue ; il est maintenant à plus de 6 m de toute place d'un PNJ (on lui parle à 3 m sans
    /// autre PNJ à portée), à 5 m au moins de toute porte (3 m de parole et 2 m de porte), au bout est de la place pavée, à l'entrée de la rue du
    /// Marché (aucun point de la place pavée n'est à plus de 6 m de toutes les places des PNJ). Les nouveaux PNJ (prévôt, Perrot, Mélisse et
    /// sœur Hildegarde, à l'abbaye) : hors des obstacles, à 3,5 m au moins les uns des autres et de toute place d'un autre PNJ.
    /// </summary>
    [Fact]
    public void Etals_et_prevot_places_au_marche_du_bourg()
    {
        ZoneDefinition zone = Vallons.Value;
        var obstacles = zone.Setup.Space!.Obstacles.Select(o => o.Points.Select(p => (p.X.Raw / 1e4, p.Z.Raw / 1e4)).ToArray()).ToList();
        var npcPlaces = new List<(string Npc, double X, double Z)>();
        foreach (Npc n in Story.Npcs)
        {
            if (n.Zone is null) npcPlaces.Add((n.Id, n.Position.X.Raw / 1e4, n.Position.Z.Raw / 1e4));
            foreach (ScheduleSlot slot in n.Schedule.Where(s => s.Zone is null))
            {
                npcPlaces.Add((n.Id, slot.Position.X.Raw / 1e4, slot.Position.Z.Raw / 1e4));
                if (slot.Rain is SchedulePlace rain) npcPlaces.Add((n.Id, rain.Position.X.Raw / 1e4, rain.Position.Z.Raw / 1e4));
            }
        }
        foreach (Festival f in Story.Festivals)
            foreach (FestivalGuest g in f.Guests) npcPlaces.Add((g.Npc, g.Position.X.Raw / 1e4, g.Position.Z.Raw / 1e4));
        Assert.Contains(npcPlaces, p => p.Npc == "npc.habitant" && (p.X, p.Z) == (-1088.5, -41.8));   // la promenade de 16 h, dans la liste
        double Dist((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        List<(double X, double Z)> stalls = Book.Value.Stalls.Select(s => (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4)).ToList();
        Assert.Equal((EssaiSave.ForgeStallX, EssaiSave.ForgeStallZ), stalls[1]);
        Assert.Equal((EssaiSave.OfficineStallX, EssaiSave.OfficineStallZ), stalls[2]);
        foreach ((double X, double Z) s in stalls)
        {
            Assert.True(ObstacleDistance(obstacles, s) >= 2.0, $"étal ({s.X} ; {s.Z}) trop près d'un obstacle");
            foreach ((string npc, double x, double z) in npcPlaces) Assert.True(Dist(s, (x, z)) > 6, $"étal ({s.X} ; {s.Z}) à {Dist(s, (x, z)):0.0} m de {npc}");
            foreach ((double X, double Z) other in stalls.Where(o => o != s)) Assert.True(Dist(s, other) > 6);
        }
        // Le prévôt : à plus de 6 m de toute place d'un autre PNJ, à 5 m au moins de toute porte, au bout de la place pavée du Bourg.
        Npc provost = Story.Npc(Provost);
        (double X, double Z) eudes = (EssaiSave.ProvostX, EssaiSave.ProvostZ);
        Assert.Equal(eudes, (provost.Position.X.Raw / 1e4, provost.Position.Z.Raw / 1e4));
        Assert.True(provost.Zone is null && provost.Schedule.Count == 0);
        foreach ((string npc, double x, double z) in npcPlaces.Where(p => p.Npc != Provost))
            Assert.True(Dist(eudes, (x, z)) > 6, $"prévôt à {Dist(eudes, (x, z)):0.00} m de {npc} ({x} ; {z})");
        foreach (Door d in zone.Doors)
        {
            (double X, double Z) door = (d.Position.X.Raw / 1e4, d.Position.Z.Raw / 1e4);
            Assert.True(Dist(eudes, door) >= 5, $"prévôt à {Dist(eudes, door):0.00} m de la porte {d.Id}");
        }
        Road square = zone.Roads.Single(r => r.Id == "place_du_bourg");
        Assert.Equal(2, square.Points.Count);
        (double X, double Z) a = (square.Points[0].X.Raw / 1e4, square.Points[0].Z.Raw / 1e4), b = (square.Points[1].X.Raw / 1e4, square.Points[1].Z.Raw / 1e4);
        double t = Math.Clamp(((eudes.X - a.X) * (b.X - a.X) + (eudes.Z - a.Z) * (b.Z - a.Z)) / ((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z)), 0, 1);
        double beyond = Dist(eudes, (a.X + t * (b.X - a.X), a.Z + t * (b.Z - a.Z))) - square.Width.Raw / 2e4;
        Assert.True(beyond > 0 && beyond < 4, $"prévôt à {beyond:0.00} m du bord de la place pavée");   // au bout de la place, pas dessus (voir plus haut)
        Assert.True(Dist(eudes, (-1090, -40)) < 20);   // à moins de 20 m du point sûr de la place du Bourg
        // Les nouveaux PNJ : hors des obstacles, à 3,5 m au moins les uns des autres et des places des autres PNJ ; le prévôt et les commis
        // à plus de 6 m des étals.
        string[] created = { Provost, "npc.v3246b.commis_forge", "npc.v3246b.commis_officine", "npc.v3246b.soeur_infirmiere" };
        foreach (string id in created)
        {
            Npc n = Story.Npc(id);
            Assert.True(n.Zone is null && n.Schedule.Count == 0, id);
            (double X, double Z) at = (n.Position.X.Raw / 1e4, n.Position.Z.Raw / 1e4);
            Assert.True(ObstacleDistance(obstacles, at) >= 1.0, id);
            foreach ((string npc, double x, double z) in npcPlaces.Where(p => p.Npc != id))
                Assert.True(Dist(at, (x, z)) >= 3.5, $"{id} à {Dist(at, (x, z)):0.00} m de {npc} ({x} ; {z})");
            if (id != "npc.v3246b.soeur_infirmiere")
                foreach ((double X, double Z) s in stalls) Assert.True(Dist(at, s) > 6, id);
        }
    }

    private static double ObstacleDistance(List<(double X, double Z)[]> obstacles, (double X, double Z) p)
    {
        double best = double.MaxValue;
        foreach ((double X, double Z)[] poly in obstacles)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                (double ax, double az) = poly[i];
                (double bx, double bz) = poly[j];
                if ((az > p.Z) != (bz > p.Z) && p.X < (bx - ax) * (p.Z - az) / (bz - az) + ax) inside = !inside;
                double dx = bx - ax, dz = bz - az, len = dx * dx + dz * dz;
                double t = len == 0 ? 0 : Math.Clamp(((p.X - ax) * dx + (p.Z - az) * dz) / len, 0, 1);
                best = Math.Min(best, Math.Sqrt(Math.Pow(p.X - (ax + t * dx), 2) + Math.Pow(p.Z - (az + t * dz), 2)));
            }
            if (inside) return 0;
        }
        return best;
    }

    // --- Le prévôt du marché ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_prevot_loue_les_etals_refus_atomiques()
    {
        // À l'étal de la forge-armurerie : avec le prévôt au catalogue, on ne loue plus à l'étal ; rien ne change.
        WorldSession atStall = AtStall(Forge, 20, 9 * 60, Hero(1000), story: true);
        Assert.Same(Def(Forge), atStall.StallInReach());
        Assert.False(atStall.ProvostInReach());
        string before = Snapshot(atStall);
        Assert.Equal(StallRefusal.SeeProvost, atStall.RentStall(Forge));
        Assert.Equal(before, Snapshot(atStall));
        // Sans histoire, pas de prévôt à qui parler : refusé.
        WorldSession noStory = AtProvost(20, 9 * 60, Hero(1000), story: false);
        Assert.False(noStory.ProvostInReach());
        Assert.Equal(StallRefusal.SeeProvost, noStory.RentStall(Forge));
        // Devant le prévôt, sans assez de cuivre : rien ne change.
        WorldSession poor = AtProvost(20, 9 * 60, Hero(150));
        Assert.True(poor.ProvostInReach());
        Assert.Null(poor.StallInReach());
        before = Snapshot(poor);
        Assert.Equal(StallRefusal.NotEnoughMoney, poor.RentStall(Forge));
        Assert.Equal(StallRefusal.Unknown, poor.RentStall("echoppe_inconnue"));
        Assert.Equal(before, Snapshot(poor));
        // Louées auprès de lui, toutes deux, sans se tenir à leur étal : le loyer payé, l'étal vide, les clients déjà passés ne repassent pas.
        WorldSession w = AtProvost(20, 9 * 60, Hero(1000));
        Assert.Equal(StallRefusal.None, w.RentStall(Forge));
        Assert.Equal(StallRefusal.AlreadyRented, w.RentStall(Forge));
        Assert.Equal(StallRefusal.None, w.RentStall(Officine));
        Assert.Equal(600, w.Money);
        foreach (string id in new[] { Forge, Officine })
        {
            SavedStall s = w.StallsState.Of(id)!;
            Assert.Equal((0, 20L, 0), (s.Reputation, s.Day, s.Slots.Count));
            Assert.Equal(w.StallCustomers(Def(id)).Count(c => c.Minute <= 9 * 60), s.Served);
        }
        // Les gestes de l'étal se font toujours à l'étal (le prévôt ne vend rien pour toi).
        Assert.Equal(StallRefusal.TooFar, w.CallCustomer(Forge, out _));
        // Sauvegardées puis relues.
        SavedCharacter saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!.Character!;
        Assert.NotNull(saved.Stalls.Of(Forge));
        Assert.NotNull(saved.Stalls.Of(Officine));
    }

    /// <summary>
    /// Repli : une partie d'avant le prévôt (sauvegarde v46 de la V3.24.6) qui a loué la boulangerie à l'étal la garde telle quelle : relue
    /// sans changement, tenue à l'étal comme avant ; la location des autres étals passe par le prévôt.
    /// </summary>
    [Fact]
    public void Repli_une_partie_d_avant_le_prevot_garde_sa_boulangerie()
    {
        SavedCharacter old = WithStalls(Hero(500, new ItemStack("item.pain_de_campagne", 5)), new[] { ("item.pain_de_campagne", 5) },
            new SavedStall(Bakery, 120, Array.Empty<SavedStallSlot>(), 20, 3, 0, 0, 0, false, null, -1));
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", TickAt(20, 9 * 60), 0, new[] { PlayerCharacters.PlacesKey }, old));
        Assert.Contains("\"rented\": {\"boulangerie\": {\"reputation\": 120", text, StringComparison.Ordinal);
        SavedCharacter read = SaveJsonReader.Read(text).Save!.Character!;
        Assert.Equal(old.Stalls.Of(Bakery)!.Reputation, read.Stalls.Of(Bakery)!.Reputation);
        WorldSession w = AtStall(Bakery, 20, 9 * 60, read);
        Assert.True(w.HoldsStall(Def(Bakery)));
        Assert.Equal(StallRefusal.AlreadyRented, w.RentStall(Bakery));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Bakery, PlaceOf(w, "item.pain_de_campagne"), 5));
        Assert.Equal(StallRefusal.SeeProvost, w.RentStall(Forge));   // les autres étals : auprès du prévôt
    }

    // --- L'or : rien d'acheté ne se revend, plafond, commis -----------------------------------------------------------------------------

    /// <summary>
    /// Adversarial (propriété), pour la forge-armurerie et l'officine : des suites de gestes tirées au hasard (poser, reprendre, héler, livrer),
    /// avec des pièces achetées mêlées aux pièces de ta main, des pièces qui quittent le sac par une autre voie et d'autres qui y entrent : on
    /// ne vend jamais plus de pièces qu'on n'en a faites ; les pièces de ta main ne dépassent jamais ce que le sac contient ; un refus ne
    /// change rien ; le cuivre du jour ne dépasse jamais le plafond de l'échoppe, et le gain net jamais ce que valent les pièces faites.
    /// </summary>
    [Theory]
    [InlineData(Forge, Fer, Pointes)]
    [InlineData(Officine, Potion, Tisane)]
    public void Acheter_puis_revendre_ne_rapporte_rien_forge_et_officine(string stall, string a, string b)
    {
        ArtisanStall def = Def(stall);
        for (int seed = 1; seed <= 5; seed++)
        {
            var random = new Random(seed * 31 + stall.Length);
            int madeA = random.Next(0, 10), boughtA = random.Next(1, 6), madeB = random.Next(0, 8), boughtB = random.Next(0, 5);
            SavedCharacter hero = WithStalls(Hero(0, Stacks(a, madeA + boughtA).Concat(Stacks(b, Math.Max(1, madeB + boughtB))).ToArray()),
                new[] { (a, madeA), (b, madeB) }, Rented(stall, 40 + seed));
            WorldSession w = AtStall(stall, 40 + seed, 9 * 60, hero);
            Assert.True(w.HoldsStall(def));
            int made = madeA + madeB;
            long maxUnit = Math.Max(w.StallPrice(def, a, ItemQuality.Normal), w.StallPrice(def, b, ItemQuality.Normal));
            for (int step = 0; step < 80; step++)
            {
                string before = Snapshot(w);
                int op = random.Next(6);
                string item = random.Next(2) == 0 ? a : b;
                StallRefusal r = StallRefusal.None;
                switch (op)
                {
                    case 0: r = w.PlaceOnStall(stall, random.Next(-1, w.Inventory.Stacks.Count + 1), random.Next(0, 12)); break;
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
                int credit = w.MadeOf(a, ItemQuality.Normal) + w.MadeOf(b, ItemQuality.Normal);
                Assert.True(credit + s.Pieces + s.Sold <= made, $"{stall}, graine {seed}, geste {step} : {credit} + {s.Pieces} + {s.Sold} > {made}");
                foreach (string x in new[] { a, b })
                    Assert.True(w.MadeOf(x, ItemQuality.Normal) <= w.Inventory.Stacks.Where(st => st.Item == x && st.SignedBy is null).Sum(st => st.Count));
                Assert.True(s.Earned <= def.DailyCap);
            }
            Assert.True(w.Money <= made * maxUnit, $"{stall}, graine {seed} : {w.Money} cuivre pour {made} pièces de ta main");
        }
    }

    /// <summary>
    /// Fabriquer compte (fers à cheval à la forge, potions et tisanes à l'herboristerie) ; acheter, non : des potions achetées au guérisseur
    /// ne se posent pas à l'officine, ni ne se livrent pour une commande.
    /// </summary>
    [Fact]
    public void Fabriquer_compte_acheter_non()
    {
        WorldSession forge = At(-20, -4, 20, 9 * 60, Hero(0, new ItemStack("item.minerai_de_fer", 4), new ItemStack("item.herbe_de_l_aube", 3),
            new ItemStack("item.sauge_de_pluie", 1)));
        Assert.Equal(CraftRefusal.None, forge.Craft("recipe.forge.fer_a_cheval", out _));
        Assert.Equal(CraftRefusal.None, forge.Craft("recipe.potion_de_soin", out _));
        Assert.Equal(CraftRefusal.None, forge.Craft("recipe.herboristerie.tisane_de_sauge", out _));
        Assert.Equal((1, 1, 3), (forge.MadeOf(Fer, ItemQuality.Normal), forge.MadeOf(Potion, ItemQuality.Normal), forge.MadeOf(Tisane, ItemQuality.Normal)));
        // À l'officine, avec deux potions achetées en plus et une commande de quatre potions en cours : une seule se pose, aucune ne se livre.
        SavedCharacter crafted = forge.Save().Character!;
        SavedCharacter hero = crafted.WithItems(crafted.Inventory.Concat(new[] { new ItemStack(Potion, 2) }).ToList(), crafted.Equipment)
            .WithStalls(crafted.Stalls.With(Rented(Officine, 20, order: new SavedStallOrder("potions_de_la_garde", 22), taken: 20)));
        WorldSession w = AtStall(Officine, 20, 9 * 60, hero);
        Assert.Equal((3, 1), (w.Inventory.Count(Potion), w.MadeOf(Potion, ItemQuality.Normal)));
        int bought = w.Inventory.Stacks.Select((x, i) => (x, i)).First(t => t.x.Item == Potion && t.x.Count == 2).i;
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Officine, bought, 2));
        Assert.Equal(StallRefusal.Missing, w.DeliverOrder(Officine, out _, out _));
        Assert.Equal(before, Snapshot(w));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Officine, PlaceOf(w, Potion), 1));
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Officine, PlaceOf(w, Potion), 1));
        // Une pièce d'un autre métier ne se pose pas ici : le fer à cheval est de la forge-armurerie.
        Assert.Equal(StallRefusal.NotSellable, w.PlaceOnStall(Officine, PlaceOf(w, Fer), 1));
    }

    [Theory]
    [InlineData(Forge, Fer, Pointes)]
    [InlineData(Officine, Potion, Tisane)]
    public void En_ton_absence_le_commis_vend_trois_pieces_au_plus_sans_reputation(string stall, string a, string b)
    {
        ArtisanStall def = Def(stall);
        var slots = new[] { new SavedStallSlot(a, ItemQuality.Normal, false, 10), new SavedStallSlot(b, ItemQuality.Normal, false, 10) };
        for (long day = 30; day < 36; day++)
        {
            WorldSession w = At(-1070, -38, day, 6 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(stall, day - 1, reputation: 50, slots: slots)));
            SavedStall s = w.StallsState.Of(stall)!;
            IReadOnlyList<StallNotice> notices = w.DrainStallNotices();
            int sold = 20 - s.Pieces;
            Assert.InRange(sold, 0, def.ClerkDaily);
            Assert.Equal(3, def.ClerkDaily);
            Assert.All(notices, n => Assert.Equal(StallNoticeKind.ClerkSale, n.Kind));
            Assert.Equal(sold, notices.Sum(n => n.Count));
            Assert.Equal(w.Money, notices.Sum(n => n.Copper));
            Assert.True(w.Money <= def.DailyCap);
            Assert.Equal(50, s.Reputation);   // sans réputation
        }
    }

    /// <summary>
    /// Clients hélés à la forge-armurerie : le cuivre du jour ne dépasse jamais son plafond (350), deux points de réputation de métier par pièce
    /// vendue en personne. Puis à la boulangerie le même jour : les villageois ne gagnent leur point du jour tenu qu'une fois (V3.24.6b).
    /// </summary>
    [Fact]
    public void Plafond_de_la_forge_et_villageois_une_fois_par_jour()
    {
        var made = new[] { (Fer, 10), (Pointes, 10), ("item.ferrure", 5), ("item.serpe", 5) };
        var bakeryShelf = new[] { new SavedStallSlot("item.pain_de_campagne", ItemQuality.Normal, false, 10), new SavedStallSlot("item.croissant_au_beurre", ItemQuality.Normal, false, 10) };
        SavedCharacter hero = WithStalls(Hero(0, made.SelectMany(m => Stacks(m.Item1, m.Item2)).ToArray()), made,
            Rented(Forge, 21), Rented(Bakery, 21, slots: bakeryShelf));
        WorldSession w = AtStall(Forge, 21, 9 * 60, hero, story: true);
        foreach ((string item, int count) in made)
            while (PlaceOf(w, item) >= 0 && w.MadeOf(item, ItemQuality.Normal) > 0)
                Assert.Equal(StallRefusal.None, w.PlaceOnStall(Forge, PlaceOf(w, item), Math.Min(w.MadeOf(item, ItemQuality.Normal), w.Inventory.Stacks[PlaceOf(w, item)].Count)));
        Assert.Equal(0, w.Narrative!.Reputation("villagers"));
        w.DrainStallNotices();
        var sales = new List<StallNotice>();
        StallRefusal last = StallRefusal.None;
        for (int i = 0; i < 64 && last == StallRefusal.None; i++)
        {
            last = w.CallCustomer(Forge, out StallNotice? n);
            if (last == StallRefusal.None && n != null && n.Kind == StallNoticeKind.Sale) sales.Add(n);
        }
        Assert.Contains(last, new[] { StallRefusal.NoCustomer, StallRefusal.CapReached, StallRefusal.Empty });
        SavedStall s = w.StallsState.Of(Forge)!;
        Assert.NotEmpty(sales);
        Assert.True(s.Earned <= Def(Forge).DailyCap, $"{s.Earned} cuivre pour un plafond de {Def(Forge).DailyCap}");
        Assert.Equal(sales.Sum(n => n.Copper), s.Earned);   // la boulangerie, elle, a vendu par Firmin avant neuf heures
        Assert.Equal(Math.Min(1000, 2 * s.Sold), s.Reputation);
        w.Step();
        Assert.Equal(1, w.Narrative.Reputation("villagers"));
        // Le même jour, à la boulangerie : une vente en personne, mais pas de second point pour les villageois.
        WorldSession bakery = AtStall(Bakery, 21, 9 * 60 + 30, w.Save().Character!, story: true);
        Assert.True(bakery.StallsState.Of(Forge)!.Held);
        for (int i = 0; i < 40 && !bakery.StallsState.Of(Bakery)!.Held; i++)
            if (bakery.CallCustomer(Bakery, out _) != StallRefusal.None) break;
        Assert.True(bakery.StallsState.Of(Bakery)!.Held);   // une vente en personne à la boulangerie aussi
        bakery.Step();
        Assert.Equal(1, bakery.Narrative!.Reputation("villagers"));
    }

    /// <summary>L'officine change de commandes selon la saison : jamais de fébrifuges l'hiver, jamais de tisanes de l'infirmerie l'été.</summary>
    [Fact]
    public void Commandes_de_l_officine_selon_la_saison()
    {
        ArtisanStall o = Def(Officine);
        var seen = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        for (long day = 0; day < 400; day++)
        {
            string season = WorldCalendar.Seasons[WorldCalendar.SeasonIndexOf(day)];
            if (!(StallRules.Offer(o, "zone.vallons", day, season, _ => null, new Dictionary<string, long>()) is StallOrder offer)) continue;
            Assert.True(offer.InSeason(season), $"{offer.Id} offerte en {season}");
            if (!seen.TryGetValue(season, out HashSet<string>? set)) seen[season] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(offer.Id);
        }
        Assert.Contains("tisanes_de_l_infirmerie", seen["winter"]);
        Assert.DoesNotContain("febrifuges_de_l_hospice", seen["winter"]);
        Assert.Contains("febrifuges_de_l_hospice", seen["summer"]);
        Assert.DoesNotContain("tisanes_de_l_infirmerie", seen["summer"]);
        // Les clients aussi : plus de monde l'hiver qu'au printemps, même jour de semaine, sans fête ni marché.
        Assert.True(StallRules.ClientCount(o, "winter", false, false, WeatherMood.Fair) > StallRules.ClientCount(o, "spring", false, false, WeatherMood.Fair));
    }

    // --- Lieux d'essai et Unity ---------------------------------------------------------------------------------------------------------

    private static AdventureSession OpenEssai(string place)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds-v3246b-" + place + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, V3242TestData.Scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, V3242TestData.Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    [Theory]
    [InlineData(EssaiSave.ForgeStallPlace, Forge, "Forge-armurerie", "Frappeur · réputation de métier 290 / 1000 · 6 cases · palier suivant : Forgeron du marché à 300",
        "Perrot a vendu 0 sur 3", "item.pierre_a_aiguiser", Fer, 4, 260)]
    [InlineData(EssaiSave.OfficineStallPlace, Officine, "Officine", "Cueilleur de simples · réputation de métier 290 / 1000 · 6 cases · palier suivant : Herboriste du marché à 300",
        "Mélisse a vendu 0 sur 3", Potion, Tisane, 6, 280)]
    public void Lieux_d_essai_forge_et_officine(string place, string stall, string title, string tier, string clerk, string bought, string mine, int placeable, long reward)
    {
        Assert.Contains(EssaiSave.Places, p => p.Id == place);
        Assert.Contains(place, EssaiSave.Usage, StringComparison.Ordinal);
        AdventureSession a = OpenEssai(place);
        Assert.Same(a.StallsBook!.Stall(stall), a.StallHere);
        Assert.Equal($"F : tenir ton échoppe ({title})", a.StallHint);
        Assert.True(a.Interact());
        Assert.Equal(stall, a.StallOpen);
        Assert.True(a.StallRented);
        Assert.Equal(title, a.StallTitle);
        Assert.StartsWith(tier, a.StallTierText, StringComparison.Ordinal);
        Assert.Contains(clerk, a.StallDayText, StringComparison.Ordinal);
        Assert.Single(a.StallSlots());
        // Les pièces achetées ne se posent pas : potions (4 de ta main sur 6) ou pierres à aiguiser (aucune de ta main).
        StallBagLine boughtLine = a.StallBag().First(l => l.Item == bought);
        Assert.Equal(bought == Potion ? 4 : 0, boughtLine.Placeable);
        Assert.Equal(placeable, a.StallBag().Where(l => l.Item == mine).Sum(l => l.Placeable));
        // La commande est prête : livrée, cuivre et réputation de métier.
        Assert.True(a.StallOrderReady);
        long money = a.World.Money;
        a.DrainMessages();
        Assert.True(a.DeliverStallOrder());
        Assert.Equal(money + reward, a.World.Money);
        // Poser, héler : un client achète.
        StallBagLine line = a.StallBag().First(l => l.Item == mine && l.Placeable > 0);
        Assert.True(a.PlaceOnStall(line.Place, line.Placeable));
        int calls = 0;
        while (a.StallVisits.Count == 0 && a.StallCanCall && calls++ < 30) a.CallCustomer();
        Assert.NotEmpty(a.StallVisits);
        a.CloseStall();
    }

    [Fact]
    public void Lieu_d_essai_prevot_louer_et_lire_le_registre()
    {
        Assert.Contains(EssaiSave.Places, p => p.Id == EssaiSave.ProvostPlace);
        AdventureSession a = OpenEssai(EssaiSave.ProvostPlace);
        Assert.True(a.World.ProvostInReach());
        Assert.True(a.Interact());
        Assert.Equal("Maître Eudes, le prévôt du marché", a.DialogueNpc);
        // V3.24.6d (essai en jeu) : deux menus, « Louer un étal… » et « Mon registre… », au lieu d'une ligne par échoppe.
        int Answer(string label)
        {
            int at = a.DialogueAnswers.ToList().IndexOf(label);
            Assert.True(at >= 0, label + " absent de : " + string.Join(" | ", a.DialogueAnswers));
            return at;
        }
        // La boulangerie, louée à l'étal par une partie d'avant le prévôt (repli) : au registre ; la forge et l'officine à louer.
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Mon registre…")));
        Assert.DoesNotContain(a.DialogueAnswers, x => x.StartsWith("[Étal]", StringComparison.Ordinal));
        a.DrainMessages();
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("[Registre] Où en est mon échoppe « Boulangerie » ?")));
        Assert.Contains(a.DrainMessages(), m => m == "Le prévôt lit son registre : « Boulangerie », Mitron · réputation de métier 120 / 1000 · 6 cases "
            + "· palier suivant : « Fournier » à 300 (9 cases).");
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Revenir")));
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Louer un étal…")));
        Assert.DoesNotContain(a.DialogueAnswers, x => x.Contains("« Boulangerie »", StringComparison.Ordinal));
        Assert.Contains("[Étal] Louer l'étal « Officine » (200 cuivre)", a.DialogueAnswers);
        long money = a.World.Money;
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("[Étal] Louer l'étal « Forge-armurerie » (200 cuivre)")));
        Assert.Equal(money - 200, a.World.Money);
        Assert.Contains(a.DrainMessages(), m => m == "Le prévôt inscrit ton nom à son registre : l'étal « Forge-armurerie » est à toi (200 cuivre). En ton absence, Perrot le tiendra.");
        Assert.DoesNotContain("[Étal] Louer l'étal « Forge-armurerie » (200 cuivre)", a.DialogueAnswers);
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Revenir")));
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Mon registre…")));
        Assert.Contains("[Registre] Où en est mon échoppe « Forge-armurerie » ?", a.DialogueAnswers);
        Assert.Equal(DialogueRefusal.None, a.Choose(Answer("Revenir")));
        // Le dialogue parle des paliers et des commis.
        Assert.Contains(a.DialogueAnswers, x => x == "Et ces paliers, de quoi s'agit-il ?");
        a.CloseDialogue();
        a.Save();
        Assert.NotNull(SaveJsonReader.ReadFile(a.SavePath).Save!.Character!.Stalls.Of(Forge));
    }

    [Fact]
    public void Unity_loue_aupres_du_prevot_et_textes()
    {
        string root = Lot93UnityPackageTests.Root;
        string view = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "StallView.cs"));
        Assert.Contains("if (!a.StallRentByProvost && Hud.Button(", view, StringComparison.Ordinal);
        Assert.Contains("StripeOf(s)", view, StringComparison.Ordinal);
        Assert.Contains("GoodsOf(s, slot.Quality", view, StringComparison.Ordinal);
        string runtime = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "AdventureSession.Stalls.cs"));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(runtime, "\"(text\\.v3246b\\.[a-z0-9_.]+)\""))
            Assert.True(Texts.Has(m.Groups[1].Value), m.Groups[1].Value);
        Assert.True(Texts.Has("text.v3246.stall.why.seeprovost"));
        string game = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "AdventureSession.cs"));
        Assert.Contains("ProvostMenu is IReadOnlyList<", game, StringComparison.Ordinal);
    }
}
