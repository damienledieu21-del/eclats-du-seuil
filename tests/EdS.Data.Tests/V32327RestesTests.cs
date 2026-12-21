using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Crafting;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using EdS.Data.Exploration;
using EdS.Data.Fishing;
using EdS.Data.Validation;
using EdS.Domain.Numerics;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.27 (« retrouve ce que t'as avec ChatGPT et regarde si tout est fait », Damien, 19 décembre 2026) : les restes des Vallons.
/// (1) Les modèles du lot C déjà payés reliés à la mine et aux grottes noyées : métiers en version 5 (zone d'un nœud), nœuds des dessous,
/// objets et tables de butin des grottes noyées, curiosités à exposer, meubles de la crypte de la chapelle.
/// </summary>
[Trait("Category", "World")]
public sealed class V32327RestesTests
{
    private static string ScenariosDirectory => Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly Lazy<IReadOnlyList<ZoneDefinition>> LinkedZones = new(() =>
    {
        WorldZonesLoadResult r = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", ScenariosDirectory, ShippedData, ItemsCatalog);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Zones;
    });

    private static ZoneDefinition Vallons => LinkedZones.Value[0];

    private static ZoneDefinition ZoneOf(string id) => LinkedZones.Value.Single(z => z.Id == id);

    private static CraftingLoadResult CraftingRead(Action<JsonObject>? mutate = null, bool linked = true)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(CraftingJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate?.Invoke(root);
        string path = Path.Combine(Path.GetTempPath(), "eds_v32327_" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, root.ToJsonString());
        try
        {
            return CraftingJsonReader.ReadFile(path, Texts, Vallons, ItemsCatalog, linked ? LinkedZones.Value.Skip(1).ToList() : null);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static CraftingBook Crafting => CraftingRead().Book!;

    private static JsonObject NodeOf(JsonObject root, string id) =>
        root["data"]!["nodes"]!.AsArray().Select(n => n!.AsObject()).Single(n => (string)n["id"]! == id);

    private static string FirstError(CraftingLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path + " " + r.Report.Errors[0].Code;
    }

    // --- Métiers, version 5 ------------------------------------------------------------------------------------------------

    [Fact]
    public void Metiers_en_version_5_avec_les_noeuds_des_dessous()
    {
        CraftingLoadResult r = CraftingRead();
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal(5, r.Book!.SchemaVersion);
        string[] dessous = { "zone.mine_galeries", "zone.mine_filons", "zone.mine_cristaux", "zone.grottes_noyees_bassins", "zone.grottes_noyees_epaves" };
        var placed = r.Book.Nodes.Where(n => n.Zone != null).ToList();
        Assert.Equal(17, placed.Count);
        Assert.All(placed, n => Assert.Contains(n.Zone, dessous));
        Assert.All(dessous, z => Assert.Contains(placed, n => n.Zone == z));   // chaque niveau a sa récolte
        // Chaque nœud des dessous est dans l'aire de sa zone, hors de tout obstacle, à plus de 4 m de ses portes.
        foreach (GatheringNode n in placed)
        {
            ZoneDefinition z = ZoneOf(n.Zone!);
            CombatSpace space = z.Setup.Space!;
            Assert.True(n.Position.X >= space.Min.X && n.Position.X <= space.Max.X && n.Position.Z >= space.Min.Z && n.Position.Z <= space.Max.Z, n.Id);
            Assert.DoesNotContain(space.Obstacles, o => Inside(o, n.Position));
            Assert.All(z.Doors, d => Assert.True(Distance(d.Position, n.Position) > 4, n.Id + " / " + d.Id));
        }
        // Les nœuds de la zone de l'histoire ne nomment pas de zone (inchangés).
        Assert.Equal(31, r.Book.Nodes.Count(n => n.Zone is null));   // 30, et le cresson des sources (printemps)
        // Chaque objet récolté dans les dessous sert à une recette.
        Assert.All(placed.Select(n => n.Item).Distinct(), item => Assert.Contains(r.Book.Recipes, x => x.Inputs.Any(i => i.Item == item)));   // le champignon : la marmite du pêcheur
    }

    private static double D(EdS.Domain.Numerics.Fixed f) => f.Raw / 10_000.0;

    private static double Distance(GroundVector a, GroundVector b)
    {
        double dx = D(a.X) - D(b.X), dz = D(a.Z) - D(b.Z);
        return Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Le point est dans le polygone de l'obstacle (règle du rayon).</summary>
    private static bool Inside(SpaceObstacle o, GroundVector p)
    {
        bool c = false;
        for (int i = 0, j = o.Points.Count - 1; i < o.Points.Count; j = i++)
        {
            double xi = D(o.Points[i].X), zi = D(o.Points[i].Z), xj = D(o.Points[j].X), zj = D(o.Points[j].Z), x = D(p.X), z = D(p.Z);
            if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) c = !c;
        }
        return c;
    }

    [Fact]
    public void Zone_d_un_noeud_refusee_avec_son_chemin()
    {
        int i = Crafting.Nodes.ToList().FindIndex(n => n.Id == "filon_argent_filons_est");
        string at = $"$.data.nodes[{i}]";
        Assert.Equal(at + ".zone InvalidValue", FirstError(CraftingRead(r => NodeOf(r, "filon_argent_filons_est")["zone"] = "mine_filons")));
        Assert.Equal(at + ".zone InvalidValue", FirstError(CraftingRead(r => NodeOf(r, "filon_argent_filons_est")["zone"] = "zone.vallons")));   // la zone de l'histoire ne se nomme pas
        // Une zone que la partie n'a pas chargée : forme seulement (le nœud ne se récolte que dans sa zone).
        Assert.True(CraftingRead(r => { NodeOf(r, "filon_argent_filons_est")["zone"] = "zone.mine_inconnue"; NodeOf(r, "filon_argent_filons_est")["position"] = new JsonArray(28, 400); }).IsValid);
        Assert.Equal(at + ".position OutOfRange", FirstError(CraftingRead(r => NodeOf(r, "filon_argent_filons_est")["position"] = new JsonArray(28, 400))));
        // Sans les zones reliées, la zone n'est contrôlée que dans sa forme (le lecteur de la partie les fournit toujours).
        Assert.True(CraftingRead(r => NodeOf(r, "filon_argent_filons_est")["position"] = new JsonArray(28, 400), linked: false).IsValid);
        Assert.Equal(at + ".zone InvalidValue", FirstError(CraftingRead(r => NodeOf(r, "filon_argent_filons_est")["zone"] = "mine", linked: false)));
    }

    [Fact]
    public void Version_4_encore_lue_sans_zone_ni_saison_de_recette()
    {
        // Le fichier d'avant (version 4, sans les nœuds des dessous ni les plats de saison) est encore lu.
        CraftingLoadResult v4 = CraftingRead(r =>
        {
            r["schemaVersion"] = 4;
            JsonArray nodes = r["data"]!["nodes"]!.AsArray();
            foreach (JsonNode? n in nodes.Where(n => n!["zone"] != null).ToList()) nodes.Remove(n);
            JsonArray recipes = r["data"]!["recipes"]!.AsArray();
            foreach (JsonNode? x in recipes.Where(x => x!["seasons"] != null).ToList()) recipes.Remove(x);
        });
        Assert.True(v4.IsValid, v4.Report.ToString());
        Assert.Equal(4, v4.Book!.SchemaVersion);
        // En version 4, une zone de nœud est refusée ; la version 3 est refusée.
        Assert.Contains(CraftingRead(r => r["schemaVersion"] = 4).Report.Errors, e => e.Path.EndsWith(".zone", StringComparison.Ordinal) && e.Code == ValidationCode.InvalidValue);
        Assert.Contains(CraftingRead(r => r["schemaVersion"] = 3).Report.Errors, e => e.Path == "$.schemaVersion");
    }

    // --- Récolte dans les dessous ----------------------------------------------------------------------------------------------

    private static WorldSession Open(ZoneDefinition zone, double x, double z)
    {
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(22);
        var w = new WorldSession(new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression, ItemsCatalog,
            crafting: Crafting, storyZone: "zone.vallons", place: GroundVector.FromRaw((long)Math.Round(x * 10_000), (long)Math.Round(z * 10_000)), exactPlace: true);
        w.Step();
        return w;
    }

    [Fact]
    public void Recolte_dans_la_mine_et_refus_ailleurs_sans_rien_changer()
    {
        GatheringNode argent = Crafting.Nodes.Single(n => n.Id == "filon_argent_filons_est");
        WorldSession mine = Open(ZoneOf("zone.mine_filons"), D(argent.Position.X), D(argent.Position.Z) - 1.5);
        Assert.True(mine.NodeHere(argent));
        Assert.False(mine.NodeHere(Crafting.Nodes.Single(n => n.Id == "filon_ouest")));   // un nœud des Vallons n'est pas ici
        Assert.Equal(CraftRefusal.NotHere, mine.Gather("cristaux_de_roche_ouest", out _));   // un nœud d'un autre niveau de la mine
        Assert.Equal(CraftRefusal.None, mine.Gather("filon_argent_filons_est", out CraftEvent? got));
        Assert.Equal(("item.minerai_d_argent", 1, "minage", 18L), (got!.Item, got.Count, got.Profession, got.Xp));
        Assert.Equal(1, mine.Inventory.Available("item.minerai_d_argent"));
        Assert.Equal(CraftRefusal.Depleted, mine.Gather("filon_argent_filons_est", out _));

        // Dans les Vallons, à la même place qu'un nœud de la mine : refusé (autre zone), et rien ne change.
        WorldSession dehors = Open(Vallons, D(argent.Position.X), D(argent.Position.Z));
        int before = dehors.Inventory.Stacks.Count;
        Assert.Equal(CraftRefusal.NotHere, dehors.Gather("filon_argent_filons_est", out CraftEvent? none));
        Assert.Null(none);
        Assert.Equal(before, dehors.Inventory.Stacks.Count);
        Assert.True(dehors.Workshop!.IsReady("filon_argent_filons_est", dehors.Zone.WorldTick));
    }

    [Fact]
    public void Amas_du_Seuil_rares_et_raffines_a_la_forge()
    {
        GatheringNode[] amas = Crafting.Nodes.Where(n => n.Item == "item.eclat_brut_du_seuil").OrderBy(n => n.Count).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, amas.Select(n => n.Count));   // petit, moyen, grand
        Assert.All(amas, n => Assert.True(n.RespawnMs >= 1_800_000, n.Id));   // une demi-heure au moins : l'éclat de Seuil reste rare
        Recipe raffine = Crafting.Recipes.Single(r => r.Id == "recipe.eclat_de_seuil_raffine");
        Assert.Equal(("item.eclat_brut_du_seuil", 5), raffine.Inputs.Single());
        Assert.Equal(("item.eclat_de_seuil", 1), raffine.Output);
    }

    // --- Butins des grottes noyées -------------------------------------------------------------------------------------------

    [Fact]
    public void Butins_des_grottes_noyees_dans_leurs_tables_et_les_drops_d_avant_gardes()
    {
        ItemCatalog items = ItemsCatalog;
        var tables = new[] { "zone.grottes_noyees_bassins", "zone.grottes_noyees_epaves" }.Select(ZoneOf)
            .SelectMany(z => z.Populations.Select(p => p.Loot).Concat(z.Chiefs.Select(c => c.Loot))).Where(l => l != null).Distinct().ToList();
        Assert.Equal(9, tables.Count(t => t!.StartsWith("loot.noyees.", StringComparison.Ordinal)));   // crapauds et feux follets gardent les leurs
        var dropped = new HashSet<string>();
        foreach (string id in tables!)
        {
            Assert.True(items.TryGetLoot(id, out LootTable table), id);
            foreach (LootDrop d in table.Drops) dropped.Add(d.Item);
            // La table d'origine (ses drops, dans l'ordre) est gardée en tête : le butin d'avant ne change pas.
            string? origin = V318CreaturesDonjonsTests.DrownedBase(id);
            if (origin == id || id == "loot.noyees.echo_de_l_epave") continue;   // l'Écho de l'épave : table refaite (16 drops au plus)
            Assert.True(items.TryGetLoot(origin!, out LootTable before), origin);
            Assert.Equal(before.Drops.Select(d => (d.Item, d.Count, d.ChancePercent)), table.Drops.Take(before.Drops.Count).Select(d => (d.Item, d.Count, d.ChancePercent)));
        }
        // Les 25 butins tombent tous dans les grottes ; les cinq paliers montent avec les niveaux (11 à 15).
        Assert.Equal(25, LotCModels.DrownedLoot.Count);
        Assert.All(LotCModels.DrownedLoot, id => Assert.Contains(id, dropped));
        for (int tier = 0; tier < 5; tier++)
            foreach (string id in LotCModels.DrownedLoot.Skip(tier * 5).Take(4))
                Assert.Equal(11 + tier, items.Item(id).RequiredLevel);
        // Les curiosités (cinquième de chaque palier) s'exposent chez soi, comme les trophées.
        var furniture = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "home.json")))!["data"]!["furniture"]!.AsArray()
            .Select(f => (string)f!["item"]!).ToHashSet();
        for (int tier = 0; tier < 5; tier++)
            Assert.Contains(LotCModels.DrownedLoot[tier * 5 + 4], furniture);
    }

    [Fact]
    public void Butin_tire_de_la_cle_de_l_evenement()
    {
        Assert.True(ItemsCatalog.TryGetLoot("loot.noyees.echo_de_l_epave", out LootTable table));
        var a = Loot.Roll(table, "zone.grottes_noyees_epaves/echo_de_l_epave/3");
        var b = Loot.Roll(table, "zone.grottes_noyees_epaves/echo_de_l_epave/3");
        Assert.Equal(a.Select(x => (x.Item, x.Count)), b.Select(x => (x.Item, x.Count)));
        // Sur mille victoires, la curiosité de Nacre-Muette tombe, mais rarement (5 %).
        int shells = Enumerable.Range(0, 1000).Count(i => Loot.Roll(table, "essai/" + i).Any(x => x.Item == "item.double_coquille_de_nacre_muette"));
        Assert.InRange(shells, 20, 90);
    }

    // --- Modèles du lot C ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Modeles_de_la_mine_des_grottes_noyees_et_de_la_crypte_relies()
    {
        string[] codes =
        {
            "C_RE_MI_C14", "C_RE_MI_C16", "C_RE_MI_D04", "C_RE_MI_D05", "C_RE_MI_D06", "C_RE_MI_D07", "C_RE_MI_D08", "C_RE_O11", "C_RE_O12_A", "C_RE_O12_B",
            "C_IN2_C_1_02", "C_IN2_C_1_03",
        };
        Assert.All(codes.Concat(Enumerable.Range(0, 25).Select(i => $"C_BU_L0{i / 5 + 1}_0{i % 5 + 1}")), c => Assert.True(LotCModels.Find(c)!.Linked, c));
        // Plus aucune raison périmée : rien n'attend plus « la mine », « les grottes noyées » ni « la crypte de la chapelle ».
        Assert.DoesNotContain(LotCModels.All, m => m.Pending != null && (m.Pending.Contains("grottes noyées") || m.Pending.Contains("la mine") || m.Pending.Contains("crypte de la chapelle")));
        Assert.Equal("C_RE_MI_D08", LotCModels.ForNode("amas_du_seuil_cristaux_grand"));
        Assert.Equal("C_BU_L05_05", LotCModels.ForItem("item.double_coquille_de_nacre_muette"));
        Assert.Equal("C_IN2_C_1_03", LotCModels.ForCrypt(LotCModels.ChapelCrypt, "coffre_crypte_2"));
        Assert.Null(LotCModels.ForCrypt("crypte_de_l_abbaye", "coffre_crypte_2"));   // le reliquaire de l'abbaye garde le coffre du kit
        Assert.Equal(1.0, LotCModels.NodeScale("C_RE_O12_A"));   // les lamelles à l'échelle réelle, comme les filons
        Assert.Equal(2.0, LotCModels.NodeScale("C_RE_O11"));   // le cresson grossi comme les autres plantes
    }

    // --- (2) Plats des quatre saisons ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("recipe.cuisine.bouillon_des_sources", "spring", "item.bouillon_des_sources", "C_RE_C01")]
    [InlineData("recipe.cuisine.galette_des_moissons", "summer", "item.galette_des_moissons", "C_RE_C02")]
    [InlineData("recipe.cuisine.poelee_du_sous_bois", "autumn", "item.poelee_du_sous_bois", "C_RE_C03")]
    [InlineData("recipe.cuisine.marmite_du_pecheur", "winter", "item.marmite_du_pecheur", "C_RE_C04")]
    public void Plats_de_saison_une_saison_chacun(string recipe, string season, string dish, string model)
    {
        Recipe r = Crafting.Recipes.Single(x => x.Id == recipe);
        Assert.Equal(new[] { EdS.Domain.Time.SeasonCalendar.Parse(season)!.Value }, r.Seasons);
        Assert.Equal((dish, 1), r.Output);
        Assert.Equal("cuisine", r.Profession);
        ItemDefinition meal = ItemsCatalog.Item(dish);
        Assert.Equal((ItemType.Boon, BoonKind.Meal), (meal.Type, meal.Boon));
        Assert.Equal(model, LotCModels.ForItem(dish));
        Assert.False(string.IsNullOrWhiteSpace(Texts.Get(r.Name)));
        Assert.NotEqual(r.Name, Texts.Get(r.Name));
    }

    [Fact]
    public void Saisons_d_une_recette_refusees_avec_leur_chemin()
    {
        JsonObject RecipeOf(JsonObject root) => root["data"]!["recipes"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string)x["id"]! == "recipe.cuisine.poelee_du_sous_bois");
        int i = Crafting.Recipes.ToList().FindIndex(x => x.Id == "recipe.cuisine.poelee_du_sous_bois");
        Assert.Equal($"$.data.recipes[{i}].seasons InvalidValue", FirstError(CraftingRead(r => RecipeOf(r)["seasons"] = new JsonArray())));
        Assert.Equal($"$.data.recipes[{i}].seasons[0] UnknownReference", FirstError(CraftingRead(r => RecipeOf(r)["seasons"] = new JsonArray("automne"))));
        Assert.Equal($"$.data.recipes[{i}].seasons[1] DuplicateId", FirstError(CraftingRead(r => RecipeOf(r)["seasons"] = new JsonArray("autumn", "autumn"))));
    }

    private static long Utc(int y, int mo, int d) => new DateTimeOffset(y, mo, d, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    [Fact]
    public void Poelee_du_sous_bois_seulement_en_automne_et_refus_sans_rien_changer()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression)
            .WithItems(new[] { new ItemStack("item.cepe", 4), new ItemStack("item.trompette_du_sous_bois", 4), new ItemStack("item.beurre_de_baratte", 2) },
                new Dictionary<string, string>())
            .WithProfessions(new Dictionary<string, long> { ["cuisine"] = 400 });   // niveau 6 : jamais raté
        WorldSession Cook()
        {
            var w = new WorldSession(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero), Vallons, ShippedData, Progression, ItemsCatalog,
                crafting: Crafting, place: GroundVector.FromRaw(262_000, -135_000), exactPlace: true);   // au feu de camp de Gaspard
            w.Step();
            return w;
        }
        // Sans date fournie : la saison réelle est inconnue, la recette de saison est refusée (comme les nœuds de saison).
        WorldSession unknown = Cook();
        Assert.Equal(CraftRefusal.RecipeOutOfSeason, unknown.CanCraft("recipe.cuisine.poelee_du_sous_bois"));
        WorldSession spring = Cook();
        spring.SetCivilTime(Utc(2027, 4, 10));
        var before = spring.Inventory.Stacks.Select(x => (x.Item, x.Count)).ToList();
        Assert.Equal(CraftRefusal.RecipeOutOfSeason, spring.Craft("recipe.cuisine.poelee_du_sous_bois", out CraftEvent? none));
        Assert.Null(none);
        Assert.Equal(before, spring.Inventory.Stacks.Select(x => (x.Item, x.Count)).ToList());   // refus atomique
        // En automne : la poêlée se fait ; une recette de toute l'année reste possible en toute saison.
        WorldSession autumn = Cook();
        autumn.SetCivilTime(Utc(2026, 10, 20));
        Assert.Equal(CraftRefusal.None, autumn.Craft("recipe.cuisine.poelee_du_sous_bois", out CraftEvent? made));
        Assert.Equal(("item.poelee_du_sous_bois", 1), (made!.Item, made.Count));
        Assert.Equal(2, autumn.Inventory.Available("item.cepe"));
        Assert.NotEqual(CraftRefusal.RecipeOutOfSeason, spring.CanCraft("recipe.cuisine.friture_du_lac"));
        // Le cresson des sources ne pousse qu'au printemps, près du ruisseau.
        GatheringNode cresson = Crafting.Nodes.Single(n => n.Id == "cresson_sources");
        Assert.Equal((null, "item.cresson_des_sources"), (cresson.Zone, cresson.Item));
        Assert.Equal(new[] { EdS.Domain.Time.Season.Spring }, cresson.Seasons);
        Assert.Equal("C_RE_S02", LotCModels.ForNode("cresson_sources"));
    }

    // --- (3) Écran titre dans l'Envers ------------------------------------------------------------------------------------------

    [Fact]
    public void Ecran_titre_de_l_Envers_quand_la_derniere_partie_y_est()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32327_" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach ((string zone, bool envers) in new[] { ("zone.envers_vallons", true), ("zone.vallons", false) })
            {
                string save = Path.Combine(folder, zone, "sauvegarde.json");
                Directory.CreateDirectory(Path.GetDirectoryName(save)!);
                SaveStore.Write(save, new WorldSave(zone, 0, 0, Array.Empty<string>(), Hero()));
                AdventureSession a = Adventure(save);
                Assert.Equal(envers, a.InEnvers);
                TitleMix mix = TitleScreen.Pick(a.SeasonShown.Season, 780, a.InEnvers);
                Assert.Equal(envers, mix.Primary.IsEnvers);
                if (envers) Assert.Equal("EdsInterface/Titre/1920/titre_13_envers", TitleScreen.ResourcePath(mix.Primary, DeviceTier.Full));
            }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
        // L'écran titre reçoit l'état de la partie chargée (plus de « false » en attendant).
        string game = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "EdsGame.cs"));
        Assert.Contains("TitleScreen.Pick(_adventure.SeasonShown.Season, (int)_adventure.World.Zone.Time.Minute, _adventure.InEnvers);", game, StringComparison.Ordinal);
        Assert.DoesNotContain("pas encore d'état Envers", game, StringComparison.Ordinal);
    }

    // --- (4) Île des saules dormants -----------------------------------------------------------------------------------------------

    [Fact]
    public void Secret_d_hiver_de_l_ile_des_saules_dormants()
    {
        ExplorationLoadResult r = ExplorationJsonReader.ReadFile(ExplorationJsonReader.PathIn(DataDirectory), LinkedZones.Value, ItemsCatalog, Texts);
        Assert.True(r.IsValid, r.Report.ToString());
        ExplorationBook book = r.Book!;
        Place island = Vallons.Places.Single(p => p.Id == "ile_des_saules_dormants");
        bool OnIsland(GroundVector at) => at.X >= island.Min.X && at.X <= island.Max.X && at.Z >= island.Min.Z && at.Z <= island.Max.Z;
        Treasure chest = book.Treasures.Single(t => t.Id == "coffret_des_saules_dormants");
        EngravedStone stele = book.Stones.Single(t => t.Id == "stele_des_saules_dormants");
        Assert.True(OnIsland(chest.Position) && OnIsland(stele.Position));
        Assert.Equal("couronnes", stele.Era);
        Assert.Contains("saules", Texts.Get(stele.Text), StringComparison.Ordinal);
        // On n'y va qu'à pied sur la glace : l'île est entourée du lac, la bande de glace (passage d'hiver) y mène.
        Passage ice = Vallons.Passages.Single(p => p.Id == "glace_du_lac");
        SpaceObstacle band = Vallons.Setup.Space!.Obstacles.Single(o => o.Id == ice.Obstacle);
        Assert.True(band.Points.Max(p => p.Z) >= island.Max.Z - Fixed.FromInt(5) && band.Points.Min(p => p.X) <= island.Min.X + Fixed.FromInt(20));
        // Les hauts faits de l'exploration suivent : tous les trésors, toutes les pierres, toutes les découvertes, et le plus haut rang.
        string collections = File.ReadAllText(Path.Combine(DataDirectory, "world", "collections.json"));
        JsonArray exploits = JsonNode.Parse(collections)!["data"]!["exploits"]!.AsArray();
        int At(string id) => (int)exploits.Single(e => (string)e!["id"]! == id)!["when"]!["atLeast"]!;
        Assert.Equal(book.Treasures.Count, At("exploit.tous_les_tresors"));
        Assert.Equal(book.Stones.Count, At("exploit.memoire_d_orsedia"));
        int all = book.All.Count;   // trésors, pierres, cartes, énigmes, chasses et (V3.24.1) cloches
        Assert.Equal(99, all);   // V3.24.8 : treize Échos et la tombe sans nom ; V3.24.5 : la pierre de l'orage ; V3.24.1 : 82 ; V3.23.27 : le coffret et la stèle des saules dormants
        Assert.Equal(all, At("exploit.enfant_des_vallons"));
        Assert.Equal(all, book.Ranks[^1].At);
        // Le poste de pêche de la rive des saules dormants.
        FishingLoadResult fishing = FishingJsonReader.ReadFile(FishingJsonReader.PathIn(DataDirectory), Texts, Vallons, ItemsCatalog);
        Assert.True(fishing.IsValid, fishing.Report.ToString());
        FishingSpot spot = fishing.Book!.Spots.Single(x => x.Id == "saules_dormants");
        Assert.True(OnIsland(spot.Position));
        Assert.Contains("item.lotte", spot.Fish);
    }
}
