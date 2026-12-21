using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.EchoppesTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.6c (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30) : la menuiserie et l'atelier de lapidaire
/// sur le moteur commun ; catalogue des échoppes en version 3 (une commande peut vouloir des faits : les gens d'une maison reconstruite ne
/// commandent qu'une fois son chantier fini) ; versions 1 et 2 encore lues ; places, or, commis, plafonds, commandes, lieux d'essai, Unity.
/// </summary>
[Trait("Category", "World")]
public class V3246cMenuiserieLapidaireTests
{
    private const string Joinery = "menuiserie", Lapidary = "lapidaire";
    private const string Crate = "item.caisse_de_marche", Bowl = "item.ecuelle_de_bois", Plank = "item.planche", Mortar = "item.mortier_de_pierre", Cut = "item.pierre_taillee",
        Pendant = "item.pendentif_de_cristal";

    private static readonly string[] NewItems = { Bowl, Crate, "item.cheval_de_bois", "item.roue_de_charrette", Mortar, "item.dalle_gravee", Pendant,
        "item.rune_porte_bonheur", "item.alliance_au_cristal" };

    private static readonly string[] NewNpcs = { "npc.v3246c.commis_menuiserie", "npc.v3246c.commis_lapidaire", "npc.v3246c.intendant_chateau" };

    // --- Formats ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Formats_version_3_faits_d_une_commande_au_chemin_precis()
    {
        Assert.Equal((4, 3, 2, 1), (StallsValidator.CurrentSchemaVersion, StallsValidator.OrderFactsSince, StallsValidator.ProvostSince, StallsValidator.FirstSchemaVersion));
        Assert.Equal((4, "0.4.0-provisoire"), (Book.Value.SchemaVersion, Book.Value.ContentVersion));
        // Les versions d'avant sont encore lues (sans les faits, et sans prévôt en version 1), et ne connaissent pas le champ nouveau.
        foreach (int version in new[] { 1, 2 })
        {
            StallsLoadResult old = Read(r =>
            {
                r["schemaVersion"] = version;
                if (version == 1) r["data"]!.AsObject().Remove("provost");
                V3246EchoppesTests.WithoutOrderFacts(r);
            });
            Assert.True(old.IsValid, old.Report.ToString());
            Assert.Equal(version, old.Book!.SchemaVersion);
            Assert.All(old.Book.Stalls.SelectMany(s => s.Orders), o => Assert.Empty(o.Facts));
        }
        int stall = StallIndex(Joinery), order = Def(Joinery).Orders.Select((o, i) => (o.Id, i)).Single(x => x.Id == "tables_du_hameau").i;
        string path = $"$.data.stalls[{stall}].orders[{order}].facts";
        JsonObject Order(JsonObject r) => StallJson(r, Joinery)["orders"]![order]!.AsObject();
        AssertError(r => r["schemaVersion"] = 2, path, ValidationCode.UnknownField);
        AssertError(r => r["schemaVersion"] = StallsValidator.CurrentSchemaVersion + 1, "$.schemaVersion", ValidationCode.UnsupportedSchemaVersion);
        AssertError(r => r["schemaVersion"] = int.MaxValue, "$.schemaVersion", ValidationCode.UnsupportedSchemaVersion);
        AssertError(r => Order(r)["facts"] = new JsonArray(), path, ValidationCode.OutOfRange);
        AssertError(r => Order(r)["facts"] = new JsonArray("hameau"), path + "[0]", ValidationCode.InvalidValue);
        AssertError(r => Order(r)["facts"] = new JsonArray("fact.rebuild.hameau.done", "fact.rebuild.hameau.done"), path + "[1]", ValidationCode.DuplicateId);
        AssertError(r => Order(r)["facts"] = new JsonArray("fact.rebuild.chateau_de_sable.done"), path + "[0]", ValidationCode.UnknownReference);
        AssertError(r => Order(r)["facts"] = "fact.rebuild.hameau.done", path, ValidationCode.WrongType);
        AssertError(r => Order(r)["facts"] = new JsonArray("fact.a", "fact.b", "fact.c", "fact.d", "fact.e"), path, ValidationCode.LimitExceeded);
        AssertError(r => Order(r)["reward"] = long.MaxValue, $"$.data.stalls[{stall}].orders[{order}].reward", ValidationCode.OutOfRange);
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "stalls.schema.json"));
        JsonObject shipped = ShippedJson();
        Assert.True(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));
        Order(shipped)["facts"] = new JsonArray("hameau");
        Assert.False(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));
    }

    [Fact]
    public void Menuiserie_et_lapidaire_par_les_donnees()
    {
        ArtisanStall joinery = Def(Joinery), lapidary = Def(Lapidary);
        Assert.Equal(("bucheronnage", NewNpcs[0], 3, 450L, 200L), (joinery.Profession, joinery.Clerk, joinery.ClerkDaily, joinery.DailyCap, joinery.Rent));
        Assert.Equal(("taille_de_pierre", NewNpcs[1], 3, 450L, 200L), (lapidary.Profession, lapidary.Clerk, lapidary.ClerkDaily, lapidary.DailyCap, lapidary.Rent));
        Assert.Equal(new[] { "Compagnon du rabot", "Menuisier du marché", "Maître menuisier des Vallons" }, joinery.Tiers.Select(t => Texts.Get(t.Name)));
        Assert.Equal(new[] { "Tailleur de pierre", "Lapidaire du marché", "Maître lapidaire des Vallons" }, lapidary.Tiers.Select(t => Texts.Get(t.Name)));
        int heroPercent = Tale.Reputation.SellPrices.Max();
        foreach (ArtisanStall s in new[] { joinery, lapidary })
        {
            Assert.Equal(new[] { (0, 6), (300, 9), (700, 12) }, s.Tiers.Select(t => (t.Floor, t.Slots)));
            Assert.All(s.Goods, g => Assert.True(StallsValidator.MadeBy(Craftings.Value, s.Profession, g.Item), g.Item));
            Assert.All(s.Goods, g => Assert.Same(s, Book.Value.SellerOf(g.Item)));
            Assert.All(s.Orders, o => Assert.True(Texts.Has(o.From), o.From));
            // Jamais de puissance : ni équipement, ni gemme ni rune qui se sertit (elles valent aussi plus que le plafond du jour).
            Assert.All(s.Goods, g => Assert.True(Catalog.TryGetItem(g.Item, out ItemDefinition d) && d.Type == ItemType.Material, g.Item));
            Assert.All(s.Goods, g => Assert.False(Catalog.Forge.TryGetGem(g.Item, out _) || Catalog.Forge.TryGetRune(g.Item, out _), g.Item));
            // Toute pièce peut se vendre, même au meilleur palier des villageois : son prix tient sous le plafond du jour.
            Assert.All(s.Goods, g => Assert.True(StallRules.Price(Book.Value, g, ItemQuality.Normal, heroPercent) <= s.DailyCap, g.Item));
            // Une commande rapporte plus que les mêmes pièces vendues une à une.
            Assert.All(s.Orders, o => Assert.True(o.Reward > s.Good(o.Item)!.Price * o.Count, o.Id));
        }
        // Planches et pierres taillées s'achètent au charron plus cher que l'étal ne les vend au palier neutre.
        foreach ((string item, ArtisanStall s) in new[] { (Plank, joinery), (Cut, lapidary) })
            Assert.True(V11TestData.ShippedMerchants.Merchant("merchant.charron_hameau").Offers.Single(o => o.Item == item).Price > s.Good(item)!.Price, item);
        // Des meubles et des caisses à la menuiserie ; pierres, bijoux, runes porte-bonheur et meubles de pierre chez le lapidaire.
        foreach (string i in new[] { Plank, Crate, "item.meuble_lit", "item.meuble_table" }) Assert.NotNull(joinery.Good(i));
        foreach (string i in new[] { Cut, Pendant, "item.rune_porte_bonheur", "item.meuble_banc_de_pierre" }) Assert.NotNull(lapidary.Good(i));
        // Clients du plan : mariages, maisons reconstruites, château viticole.
        Assert.Contains("fiancés", Texts.Get(joinery.Order("meubles_du_mariage")!.From), StringComparison.Ordinal);
        Assert.Contains("fiancés", Texts.Get(lapidary.Order("alliances_du_mariage")!.From), StringComparison.Ordinal);
        Assert.StartsWith("Enguerrand", Texts.Get(lapidary.Order("dalles_du_pressoir")!.From), StringComparison.Ordinal);
        Assert.Equal(new[] { "fact.rebuild.hameau.done", "fact.rebuild.dortoir_de_l_abbaye.done", "fact.rebuild.moulin_a_foulon.done", "fact.rebuild.pont_effondre.done",
            "fact.rebuild.tour_de_signal.done" }, joinery.Orders.SelectMany(o => o.Facts));
        Assert.Equal(new[] { ("festival.artisans", "chef_oeuvre"), ("festival.givre", "presents") }, joinery.Orders.Where(o => o.Festival != null).Select(o => (o.Festival!, o.Activity!)));
        Assert.Equal(new[] { ("festival.lanternes", "voeu"), ("festival.liens", "amities") }, lapidary.Orders.Where(o => o.Festival != null).Select(o => (o.Festival!, o.Activity!)));
        // Objets nouveaux : une recette, une valeur au marchand, une icône.
        foreach (string item in NewItems)
        {
            Assert.Single(Craftings.Value.Recipes, r => r.Output.Item == item);
            Assert.True(V11TestData.ShippedMerchants.Values[item] < Book.Value.SellerOf(item)!.Good(item)!.Price, item);
        }
        Assert.All(Craftings.Value.Recipes.Where(r => r.Id.StartsWith("recipe.menuiserie.", StringComparison.Ordinal)), r => Assert.Equal(("bucheronnage", "moulin"), (r.Profession, r.Place)));
        Assert.All(Craftings.Value.Recipes.Where(r => r.Id.StartsWith("recipe.lapidaire.", StringComparison.Ordinal)), r => Assert.Equal(("taille_de_pierre", "carriere"), (r.Profession, r.Place)));
    }

    [Fact]
    public void Etals_et_PNJ_places_loin_des_autres()
    {
        AssertStallPlace(Joinery);
        AssertStallPlace(Lapidary);
        foreach (string npc in NewNpcs) AssertNewNpcPlace(npc);
        Assert.Equal((EssaiSave.JoineryStallX, EssaiSave.JoineryStallZ), (Def(Joinery).At.X.Raw / 1e4, Def(Joinery).At.Z.Raw / 1e4));
        Assert.Equal((EssaiSave.LapidaryStallX, EssaiSave.LapidaryStallZ), (Def(Lapidary).At.X.Raw / 1e4, Def(Lapidary).At.Z.Raw / 1e4));
        // L'intendant au château viticole : à moins de 30 m de son point sûr.
        Npc steward = Tale.Npc(NewNpcs[2]);
        Assert.True(Distance((steward.Position.X.Raw / 1e4, steward.Position.Z.Raw / 1e4), (-1326, -715)) < 30);
        // Le prévôt parle des nouveaux commis.
        foreach (string name in new[] { "Guillemette", "Odon" }) Assert.Contains(name, Texts.Get("text.v3246b.prevot.commis.reponse"), StringComparison.Ordinal);
    }

    // --- Commandes d'une maison reconstruite --------------------------------------------------------------------------------------------

    [Fact]
    public void Une_maison_reconstruite_ne_commande_qu_une_fois_son_chantier_fini()
    {
        ArtisanStall s = Def(Joinery);
        var none = new Dictionary<string, long>();
        var without = new HashSet<string>(StringComparer.Ordinal);
        var with = new HashSet<string>(StringComparer.Ordinal);
        var facts = new HashSet<string>(StringComparer.Ordinal) { "fact.rebuild.hameau.done" };
        long offered = -1;
        for (long day = 0; day < 600; day++)
        {
            StallOrder? a = StallRules.Offer(s, "zone.vallons", day, "spring", _ => null, none);
            Assert.Same(a, StallRules.Offer(s, "zone.vallons", day, "spring", _ => null, none, _ => false));   // aucun fait connu : la même offre
            if (a != null) without.Add(a.Id);
            StallOrder? b = StallRules.Offer(s, "zone.vallons", day, "spring", _ => null, none, facts.Contains);
            if (b != null) with.Add(b.Id);
            if (b?.Id == "tables_du_hameau" && offered < 0) offered = day;
        }
        Assert.DoesNotContain(without, id => s.Order(id)!.Facts.Count > 0);
        Assert.Contains("tables_du_hameau", with);
        Assert.DoesNotContain("lits_du_dortoir", with);   // le dortoir n'est pas reconstruit
        // En jeu : le même jour, la commande ne s'offre qu'au personnage qui a relevé le hameau.
        SavedCharacter hero = WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(Joinery, offered));
        WorldSession before = AtStall(Joinery, offered, 9 * 60, hero);
        Assert.NotEqual("tables_du_hameau", before.StallOffer(s)?.Id);
        WorldSession after = AtStall(Joinery, offered, 9 * 60, hero.WithStory(new SavedStory(facts)));
        if (after.Season != "spring") return;   // la saison du jour du monde peut écarter d'autres commandes : le tirage diffère alors
        Assert.Equal("tables_du_hameau", after.StallOffer(s)!.Id);
        Assert.Equal(StallRefusal.None, after.TakeOrder(Joinery));
        Assert.Equal("tables_du_hameau", after.StallsState.Of(Joinery)!.Order!.Id);
    }

    // --- L'or -------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Joinery, Plank, Bowl)]
    [InlineData(Lapidary, Cut, Mortar)]
    public void Acheter_puis_revendre_ne_rapporte_rien(string stall, string a, string b) => BuyingThenSellingNeverPays(stall, a, b);

    /// <summary>
    /// Des planches achetées au charron se travaillent (la caisse est de ta main) mais ne se posent pas ; la planche sciée de ta main, vendue
    /// ou donnée puis rachetée, ne retrouve pas sa marque.
    /// </summary>
    [Fact]
    public void Planches_achetees_au_charron_et_pieces_travaillees()
    {
        // Au moulin : deux planches sciées (trois bois), puis une caisse faite de deux des dix planches du sac (huit achetées).
        WorldSession mill = At(-4, 8, 20, 9 * 60, Hero(0, new ItemStack("item.bois", 3), new ItemStack(Plank, 8)));
        Assert.Equal(CraftRefusal.None, mill.Craft("recipe.planche_du_moulin", out _));
        Assert.Equal((10, 2), (mill.Inventory.Count(Plank), mill.MadeOf(Plank, ItemQuality.Normal)));
        Assert.Equal(CraftRefusal.None, mill.Craft("recipe.menuiserie.caisse_de_marche", out _));
        Assert.Equal((8, 2, 1), (mill.Inventory.Count(Plank), mill.MadeOf(Plank, ItemQuality.Normal), mill.MadeOf(Crate, ItemQuality.Normal)));
        SavedCharacter hero = mill.Save().Character!;
        hero = hero.WithStalls(new SavedStalls(hero.Stalls.Made, new[] { Rented(Joinery, 20) }));
        WorldSession w = AtStall(Joinery, 20, 9 * 60, hero);
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Joinery, PlaceOf(w, Plank), 3));
        Assert.Equal(before, Snapshot(w));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Joinery, PlaceOf(w, Plank), 2));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Joinery, PlaceOf(w, Crate), 1));
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Joinery, PlaceOf(w, Plank), 1));   // les six autres sont achetées
        // Sorties du sac (vendues, données au chantier), d'autres rachetées : la marque est perdue pour de bon.
        Assert.Equal(StallRefusal.None, w.TakeFromStall(Joinery, 0));
        Assert.Equal(2, w.MadeOf(Plank, ItemQuality.Normal));
        Assert.Equal(InventoryRefusal.None, w.Inventory.Remove(Plank, 8));
        w.Step();
        Assert.Equal(InventoryRefusal.None, w.Inventory.Add(Plank, 8));
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Joinery, PlaceOf(w, Plank), 1));
    }

    [Theory]
    [InlineData(Joinery, Crate, Bowl)]
    [InlineData(Lapidary, Mortar, Pendant)]
    public void Commis_trois_pieces_au_plus_et_plafond_du_jour(string stall, string a, string b)
    {
        ArtisanStall def = Def(stall);
        var slots = new[] { new SavedStallSlot(a, ItemQuality.Normal, false, 10), new SavedStallSlot(b, ItemQuality.Normal, false, 10) };
        for (long day = 30; day < 35; day++)
        {
            WorldSession away = At(-1070, -38, day, 6 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(stall, day - 1, 50, slots)));
            SavedStall left = away.StallsState.Of(stall)!;
            Assert.InRange(20 - left.Pieces, 0, 3);
            Assert.Equal(50, left.Reputation);   // le commis vend sans réputation
            // En personne : héler tous les clients du jour ne dépasse jamais le plafond ; deux points par pièce.
            WorldSession w = AtStall(stall, day, 9 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(stall, day, 0, slots)));
            for (int i = 0; i < 64 && w.CallCustomer(stall, out _) == StallRefusal.None; i++) { }
            SavedStall s = w.StallsState.Of(stall)!;
            Assert.InRange(s.Earned, 1, def.DailyCap);
            Assert.Equal(2 * s.Sold, s.Reputation);
        }
    }

    // --- Lieux d'essai et Unity ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(EssaiSave.JoineryStallPlace, Joinery, "Menuiserie", "Compagnon du rabot · réputation de métier 290 / 1000 · 6 cases · palier suivant : Menuisier du marché à 300",
        "Guillemette a vendu 0 sur 3", Plank, Bowl, 390)]
    [InlineData(EssaiSave.LapidaryStallPlace, Lapidary, "Atelier de lapidaire", "Tailleur de pierre · réputation de métier 290 / 1000 · 6 cases · palier suivant : Lapidaire du marché à 300",
        "Odon a vendu 0 sur 3", Cut, Pendant, 250)]
    public void Lieux_d_essai(string place, string stall, string title, string tier, string clerk, string bought, string mine, long reward)
    {
        Assert.Contains(EssaiSave.Places, p => p.Id == place);
        AdventureSession a = OpenEssai(place);
        Assert.Same(a.StallsBook!.Stall(stall), a.StallHere);
        Assert.True(a.Interact());
        Assert.Equal((stall, title), (a.StallOpen, a.StallTitle));
        Assert.StartsWith(tier, a.StallTierText, StringComparison.Ordinal);
        Assert.Contains(clerk, a.StallDayText, StringComparison.Ordinal);
        Assert.Equal(0, a.StallBag().First(l => l.Item == bought).Placeable);   // achetées : elles ne se posent pas
        Assert.True(a.StallOrderReady);
        long money = a.World.Money;
        Assert.True(a.DeliverStallOrder());
        Assert.Equal(money + reward, a.World.Money);
        Assert.Equal(1, a.World.StallsBook!.Stall(stall)!.TierIndex(a.World.StallsState.Of(stall)!.Reputation));   // le palier de 300 est passé
        StallBagLine line = a.StallBag().First(l => l.Item == mine && l.Placeable > 0);
        Assert.True(a.PlaceOnStall(line.Place, line.Placeable));
        for (int i = 0; i < 30 && a.StallVisits.Count == 0 && a.StallCanCall; i++) a.CallCustomer();
        Assert.NotEmpty(a.StallVisits);
    }

    /// <summary>Le prévôt loue aussi les deux échoppes nouvelles, sans rien changer à lui.</summary>
    [Fact]
    public void Le_prevot_loue_la_menuiserie_et_le_lapidaire()
    {
        AdventureSession a = OpenEssai(EssaiSave.ProvostPlace);
        Assert.True(a.Interact());
        foreach ((string stall, string title) in new[] { (Joinery, "Menuiserie"), (Lapidary, "Atelier de lapidaire") })
        {
            long money = a.World.Money;
            if (!a.DialogueAnswers.Contains("Revenir")) Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().IndexOf("Louer un étal…")));   // V3.24.6d : le menu
            for (int page = 0; page < 3 && !a.DialogueAnswers.Any(x => x.Contains($"« {title} »", StringComparison.Ordinal)); page++)
                Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().IndexOf("La suite…")));
            int rent = a.DialogueAnswers.ToList().IndexOf($"[Étal] Louer l'étal « {title} » (200 cuivre)");
            Assert.True(rent >= 0, string.Join(" | ", a.DialogueAnswers));
            Assert.Equal(DialogueRefusal.None, a.Choose(rent));
            Assert.Equal(money - 200, a.World.Money);
            Assert.NotNull(a.World.StallsState.Of(stall));
        }
    }

    [Fact]
    public void Unity_couleurs_et_formes_des_metiers()
    {
        string view = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "StallView.cs"));
        foreach (string profession in new[] { "bucheronnage", "taille_de_pierre" })
            Assert.Equal(3, view.Split($"\"{profession}\"").Length - 1);   // rayures, teinte, forme
        Assert.Contains("ShapeOf(s, size, out Vector3 scale)", view, StringComparison.Ordinal);
    }
}
