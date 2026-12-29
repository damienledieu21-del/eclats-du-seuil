using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Chronicle;
using EdS.Data.Collections;
using EdS.Data.Items;
using EdS.Data.Json;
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
/// V3.24.6d (« une échoppe pour chaque métier », décisions 7 à 11 de Damien du 19 décembre 2026, 20 h 30) : la poissonnerie (la fraîcheur
/// compte : un poisson pêché ce jour vaut plus), le comptoir de minerai, les commandes croisées entre métiers (tout d'un coup auprès du
/// prévôt, ou rien) et le titre « Maître artisan des Vallons » avec son enseigne ; échoppes en version 4, sauvegarde v48, collections en
/// version 5 ; or : poisson et minerai achetés, trouvés ou rachetés ne se vendent pas.
/// </summary>
[Trait("Category", "World")]
public class V3246dPoissonnerieComptoirTests
{
    private const string Fish = "poissonnerie", Ore = "comptoir";
    private const string Roach = "item.gardon", Perch = "item.perche", Trout = "item.truite", Smoked = "item.poisson_fume", Iron = "item.minerai_de_fer", Bar = "item.lingot_de_fer";
    private const string Wedding = "noces_du_bourg", TitleId = "title.v3246d.maitre_artisan", ExploitId = "exploit.v3246d_maitre_artisan", Sign = "item.meuble_enseigne_du_maitre";

    private static readonly string[] All = { "boulangerie", "forge_armurerie", "officine", "menuiserie", "lapidaire", Fish, Ore };
    private static readonly string[] NewNpcs = { "npc.v3246d.commis_poissonnerie", "npc.v3246d.commis_comptoir", "npc.v3246d.crieur_du_ponton", "npc.v3246d.chef_des_mineurs" };

    private static WorldSession AtProvost(long day, int minute, SavedCharacter hero) => At(EssaiSave.ProvostX, EssaiSave.ProvostZ + 2, day, minute, hero, story: true);

    // --- Formats ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Echoppes_version_4_au_chemin_precis()
    {
        Assert.Equal((5, 4), (StallsValidator.CurrentSchemaVersion, StallsValidator.CrossSince));
        Assert.Equal((5, "0.5.0-provisoire", 25), (Book.Value.SchemaVersion, Book.Value.ContentVersion, Book.Value.CrossPercent));
        // La version 3 est encore lue, sans fraîcheur ni commandes croisées, et ne connaît pas ces champs.
        StallsLoadResult v3 = Read(r => { r["schemaVersion"] = 3; V3246EchoppesTests.WithoutCross(r); });
        Assert.True(v3.IsValid, v3.Report.ToString());
        Assert.Empty(v3.Book!.CrossOrders);
        Assert.All(v3.Book.Stalls.SelectMany(s => s.Goods), g => Assert.False(g.Freshens));
        AssertError(r => r["schemaVersion"] = 3, "$.data.cross", ValidationCode.UnknownField);
        AssertError(r => r["schemaVersion"] = 3, $"$.data.stalls[{StallIndex(Fish)}].goods[0].freshPercent", ValidationCode.UnknownField);
        string good = $"$.data.stalls[{StallIndex(Fish)}].goods[0]";
        foreach (int bad in new[] { 0, 100, 301, int.MaxValue, int.MinValue })
            AssertError(r => StallJson(r, Fish)["goods"]![0]!["freshPercent"] = bad, good + ".freshPercent", ValidationCode.OutOfRange);
        // Un poisson est de la main de la pêche ; un pain, non ; un poisson n'est pas de la main du minage.
        AssertError(r => StallJson(r, Fish)["goods"]![0]!["item"] = "item.levain", good + ".item", ValidationCode.InvalidValue);
        AssertError(r =>
        {
            StallJson(r, Fish)["goods"]!.AsArray().RemoveAt(0);
            StallJson(r, Ore)["goods"]![0]!["item"] = Roach;
        }, $"$.data.stalls[{StallIndex(Ore)}].goods[0].item", ValidationCode.InvalidValue);
        // Commandes croisées.
        static JsonObject Cross(JsonObject r) => r["data"]!["cross"]!.AsObject();
        static JsonObject First(JsonObject r) => Cross(r)["orders"]![0]!.AsObject();
        const string p = "$.data.cross.orders[0]";
        AssertError(r => Cross(r)["percent"] = 101, "$.data.cross.percent", ValidationCode.OutOfRange);
        AssertError(r => Cross(r)["orders"] = new JsonArray(), "$.data.cross.orders", ValidationCode.OutOfRange);
        AssertError(r => Cross(r)["bonus"] = 1, "$.data.cross.bonus", ValidationCode.UnknownField);
        AssertError(r => r["data"]!.AsObject().Remove("provost"), "$.data.cross", ValidationCode.InvalidValue);
        AssertError(r => First(r)["reward"] = 0, p + ".reward", ValidationCode.OutOfRange);
        AssertError(r => { First(r)["parts"]!.AsArray().RemoveAt(2); First(r)["parts"]!.AsArray().RemoveAt(1); }, p + ".parts", ValidationCode.OutOfRange);
        AssertError(r => First(r)["parts"]![1]!["stall"] = "echoppe_inconnue", p + ".parts[1].stall", ValidationCode.UnknownReference);
        AssertError(r => { First(r)["parts"]![1]!["stall"] = "boulangerie"; First(r)["parts"]![1]!["item"] = "item.pain_de_campagne"; }, p + ".parts[1].stall", ValidationCode.DuplicateId);
        AssertError(r => First(r)["parts"]![1]!["item"] = Trout, p + ".parts[1].item", ValidationCode.UnknownReference);
        AssertError(r => First(r)["parts"]![1]!["count"] = 21, p + ".parts[1].count", ValidationCode.OutOfRange);
        AssertError(r => First(r)["parts"]![1]!["count"] = int.MaxValue, p + ".parts[1].count", ValidationCode.OutOfRange);
        AssertError(r => First(r)["reward"] = 840, p + ".reward", ValidationCode.InvalidValue);   // pas plus que les pièces à l'étal
        AssertError(r => First(r)["reward"] = long.MaxValue, p + ".reward", ValidationCode.OutOfRange);
        AssertError(r => First(r)["facts"] = new JsonArray("fact.rebuild.chateau_de_sable.done"), p + ".facts[0]", ValidationCode.UnknownReference);
        AssertError(r => First(r)["seasons"] = new JsonArray("spring", "spring"), p + ".seasons[1]", ValidationCode.DuplicateId);
        AssertError(r => Cross(r)["orders"]![1]!["id"] = Wedding, "$.data.cross.orders[1].id", ValidationCode.DuplicateId);
        // Des valeurs extrêmes permises (prix au plus, 20 pièces, fraîcheur de 300 %) ne débordent pas.
        AssertError(r =>
        {
            foreach (string id in All) foreach (JsonNode? g in StallJson(r, id)["goods"]!.AsArray()) { g!["price"] = StallsValidator.MaxPrice; g["freshPercent"] = 300; }
            foreach (JsonNode? x in Cross(r)["orders"]![6]!["parts"]!.AsArray()) x!["count"] = 20;
            Cross(r)["orders"]![6]!["reward"] = StallsValidator.MaxReward;
        }, "$.data.cross.orders[6].reward", ValidationCode.InvalidValue);
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "stalls.schema.json"));
        JsonObject shipped = ShippedJson();
        Assert.True(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));
        First(shipped)["parts"]!.AsArray().Clear();
        Assert.False(schema.IsValid(JsonDocument.Parse(shipped.ToJsonString()).RootElement));
    }

    [Fact]
    public void Sauvegarde_v48_aller_retour_versions_d_avant_et_refus()
    {
        Assert.Equal((48, 48, 47, 46), (SaveValidator.CurrentSchemaVersion, SaveValidator.CrossOrdersSince, SaveValidator.EchoesSince, SaveValidator.StallsSince));
        static string Text(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
        var stalls = new SavedStalls(new[] { new SavedMade(Trout, ItemQuality.Normal, 5, 3, 12), new SavedMade(Perch, ItemQuality.Normal, 2) },
            new[] { Rented(Fish, 12, 40, new[] { new SavedStallSlot(Trout, ItemQuality.Normal, false, 4, 12), new SavedStallSlot(Trout, ItemQuality.Normal, false, 1) }) },
            new SavedCrossOrders(new SavedStallOrder(Wedding, 18), 12, 2));
        string text = Text(Hero(0).WithStalls(stalls));
        Assert.Contains("{\"item\": \"item.truite\", \"count\": 5, \"fresh\": 3, \"day\": 12}", text, StringComparison.Ordinal);
        Assert.Contains("\"slots\": [{\"item\": \"item.truite\", \"count\": 4, \"day\": 12}, {\"item\": \"item.truite\", \"count\": 1}]", text, StringComparison.Ordinal);
        Assert.Contains("\"cross\": {\"order\": {\"id\": \"noces_du_bourg\", \"due\": 18}, \"taken\": 12, \"done\": 2}", text, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(read.Save!));
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json"));
        Assert.True(schema.IsValid(JsonDocument.Parse(text).RootElement));
        // Une sauvegarde v47 ou v46 avec ses échoppes est lue telle quelle, réécrite en 48 ; les champs nouveaux y sont inconnus, au chemin précis.
        string plain = Text(Hero(0).WithStalls(new SavedStalls(new[] { new SavedMade(Trout, ItemQuality.Normal, 5) }, new[] { Rented(Fish, 12) })));
        foreach (int old in new[] { 47, 46 })
        {
            SaveLoadResult before = SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": " + old));
            Assert.True(before.IsValid, before.Report.ToString());
            Assert.Equal(plain, SaveJsonReader.Write(before.Save!));
            string[] refused = SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": " + old)).Report.Errors.Where(e => e.Code == ValidationCode.UnknownField)
                .Select(e => e.Path).ToArray();
            const string s = "$.data.character.stalls";
            Assert.Equal(new[] { s + ".made[1].fresh", s + ".made[1].day", s + ".rented.poissonnerie.slots[0].day", s + ".cross" }.OrderBy(x => x, StringComparer.Ordinal),
                refused.OrderBy(x => x, StringComparer.Ordinal));
        }
        void Refused(string from, string to, string path) =>
            Assert.Contains("$.data.character.stalls" + path, SaveJsonReader.Read(text.Replace(from, to, StringComparison.Ordinal)).Report.Errors.Select(e => e.Path));
        Refused("\"fresh\": 3, ", "", ".made[1].fresh");
        Refused("\"fresh\": 3, \"day\": 12", "\"fresh\": 3", ".made[1].day");
        Refused("\"fresh\": 3", "\"fresh\": 0", ".made[1].fresh");
        Refused("\"fresh\": 3", "\"fresh\": 6", ".made[1]");   // plus de fraîches que de pièces
        Refused("\"count\": 4, \"day\": 12", "\"count\": 4, \"day\": -1", ".rented.poissonnerie.slots[0].day");
        Refused("\"count\": 4, \"day\": 12", "\"count\": 4, \"day\": 9000000000000000000", ".rented.poissonnerie.slots[0]");
        Refused("\"taken\": 12, \"done\": 2", "\"done\": 2", ".cross.taken");
        Refused("\"done\": 2", "\"done\": 0", ".cross.done");
        Refused("\"done\": 2", "\"done\": 1000001", ".cross");
    }

    // --- Données ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Poissonnerie_et_comptoir_par_les_donnees()
    {
        Assert.Equal(All, Book.Value.Stalls.Select(s => s.Id));   // une échoppe par métier, les sept
        Assert.Equal(Craftings.Value.Professions.Select(p => p.Id).OrderBy(p => p, StringComparer.Ordinal), Book.Value.Stalls.Select(s => s.Profession).OrderBy(p => p, StringComparer.Ordinal));
        ArtisanStall fish = Def(Fish), ore = Def(Ore);
        Assert.Equal(("peche", NewNpcs[0], 3, 300L, 200L), (fish.Profession, fish.Clerk, fish.ClerkDaily, fish.DailyCap, fish.Rent));
        Assert.Equal(("minage", NewNpcs[1], 3, 400L, 200L), (ore.Profession, ore.Clerk, ore.ClerkDaily, ore.DailyCap, ore.Rent));
        Assert.Equal(new[] { "Pêcheur du ponton", "Poissonnier du marché", "Maître poissonnier des Vallons" }, fish.Tiers.Select(t => Texts.Get(t.Name)));
        Assert.Equal(new[] { "Piqueur de filon", "Fondeur du marché", "Maître fondeur des Vallons" }, ore.Tiers.Select(t => Texts.Get(t.Name)));
        int heroPercent = Tale.Reputation.SellPrices.Max();
        foreach (ArtisanStall s in new[] { fish, ore })
        {
            Assert.Equal(new[] { (0, 6), (300, 9), (700, 12) }, s.Tiers.Select(t => (t.Floor, t.Slots)));
            Assert.All(s.Goods, g => Assert.True(StallsValidator.MadeBy(Craftings.Value, s.Profession, g.Item, Fisheries.Value), g.Item));
            Assert.All(s.Goods, g => Assert.True(Catalog.TryGetItem(g.Item, out ItemDefinition d) && d.Type == ItemType.Material, g.Item));   // jamais de puissance
            // Toute pièce, même fraîche et au meilleur palier des villageois, tient sous le plafond du jour.
            Assert.All(s.Goods, g => Assert.True(StallRules.Price(Book.Value, g, ItemQuality.Normal, heroPercent, true) <= s.DailyCap, g.Item));
            Assert.All(s.Orders, o => Assert.True(o.Reward > s.Good(o.Item)!.Price * o.Count, o.Id));
            Assert.All(s.Orders, o => Assert.True(Texts.Has(o.From), o.From));
        }
        // La fraîcheur : les sept poissons, et eux seuls (ni le fumé ni le panier).
        Assert.Equal(Fisheries.Value.Fish.Select(f => f.Item).OrderBy(i => i, StringComparer.Ordinal),
            Book.Value.Stalls.SelectMany(s => s.Goods).Where(g => g.Freshens).Select(g => g.Item).OrderBy(i => i, StringComparer.Ordinal));
        // Ni poisson ni minerai ne s'achète à un marchand (rien à revendre).
        foreach (StallGood g in fish.Goods.Concat(ore.Goods))
            Assert.DoesNotContain(V11TestData.ShippedMerchants.Merchants, m => m.Offers.Any(o => o.Item == g.Item));
        // Commandes croisées : au moins deux métiers, une récompense bien plus grosse que les pièces à l'étal ; un mariage, une garnison, un banquet.
        Assert.All(Book.Value.CrossOrders, o =>
        {
            long worth = o.Parts.Sum(p => Def(p.Stall).Good(p.Item)!.Price * p.Count);
            Assert.True(o.Reward * 2 >= worth * 3, $"{o.Id} : {o.Reward} pour {worth}");
            Assert.True(Texts.Has(o.From), o.From);
        });
        Assert.Equal(new[] { "item.piece_montee", "item.meuble_lit", "item.alliance_au_cristal" }, Book.Value.CrossOrder(Wedding)!.Parts.Select(p => p.Item));
        Assert.Equal(All, Book.Value.CrossOrder("vitrine_des_sept_metiers")!.Parts.Select(p => p.Stall));
    }

    [Fact]
    public void Etals_et_PNJ_places_loin_des_autres()
    {
        foreach (string s in All) AssertStallPlace(s);
        foreach (string npc in NewNpcs) AssertNewNpcPlace(npc);
        Assert.Equal((EssaiSave.FishStallX, EssaiSave.FishStallZ), (Def(Fish).At.X.Raw / 1e4, Def(Fish).At.Z.Raw / 1e4));
        Assert.Equal((EssaiSave.OreStallX, EssaiSave.OreStallZ), (Def(Ore).At.X.Raw / 1e4, Def(Ore).At.Z.Raw / 1e4));
        foreach (string name in new[] { "Nicolin", "Berthe", "maître artisan" })
            Assert.Contains(name, Texts.Get("text.v3246b.prevot.commis.reponse") + Texts.Get("text.v3246b.prevot.paliers.reponse"), StringComparison.Ordinal);
    }

    // --- La fraîcheur -----------------------------------------------------------------------------------------------------------------

    /// <summary>Pêche au ponton jusqu'à la première prise ; rend la partie et le poisson.</summary>
    private static (WorldSession World, string Fish) Catch(SavedCharacter hero, long day, int minute)
    {
        WorldSession w = At(-9, -52, day, minute, hero);
        Assert.Equal(FishingRefusal.None, w.Cast("ponton_ouest"));
        long bite = w.BiteTick!.Value;
        while (w.Zone.WorldTick < bite) w.Step();
        Assert.Equal(FishingRefusal.None, w.Strike(out FishingOutcome outcome, out FishingCatch? caught));
        Assert.Equal(FishingOutcome.Caught, outcome);
        return (w, caught!.Fish);
    }

    [Fact]
    public void Un_poisson_peche_est_de_ta_main_et_frais_le_jour_meme()
    {
        (WorldSession w, string fish) = Catch(Hero(0, new ItemStack("item.ver_de_terre", 5)), 20, 8 * 60);
        Assert.Equal((1, 1), (w.MadeOf(fish, ItemQuality.Normal), w.FreshOf(fish, ItemQuality.Normal)));
        SavedCharacter hero = w.Save().Character!;
        Assert.Equal((1, 1, 20L), hero.Stalls.Made.Where(m => m.Item == fish).Select(m => (m.Count, m.Fresh, m.FreshDay)).Single());
        hero = hero.WithStalls(new SavedStalls(hero.Stalls.Made, new[] { Rented(Fish, 20) }));
        // Posé le jour même : prix du jour (150 %) ; le lendemain, prix ordinaire, sans rien perdre.
        WorldSession today = AtStall(Fish, 20, 9 * 60, hero);
        Assert.Equal(StallRefusal.None, today.PlaceOnStall(Fish, PlaceOf(today, fish), 1));
        SavedStallSlot slot = today.StallsState.Of(Fish)!.Slots.Single();
        Assert.True(today.IsFresh(slot));
        StallGood good = Def(Fish).Good(fish)!;
        Assert.Equal((good.Price * 3 + 1) / 2, today.StallPrice(Def(Fish), fish, ItemQuality.Normal, true));
        Assert.Equal(good.Price, today.StallPrice(Def(Fish), fish, ItemQuality.Normal));
        // Repris le jour même : il est encore frais.
        Assert.Equal(StallRefusal.None, today.TakeFromStall(Fish, 0));
        Assert.Equal((1, 1), (today.MadeOf(fish, ItemQuality.Normal), today.FreshOf(fish, ItemQuality.Normal)));
        WorldSession tomorrow = AtStall(Fish, 21, 9 * 60, today.Save().Character!);
        Assert.Equal((1, 0), (tomorrow.MadeOf(fish, ItemQuality.Normal), tomorrow.FreshOf(fish, ItemQuality.Normal)));
        Assert.Equal(StallRefusal.None, tomorrow.PlaceOnStall(Fish, PlaceOf(tomorrow, fish), 1));
        Assert.False(tomorrow.IsFresh(tomorrow.StallsState.Of(Fish)!.Slots.Single()));
    }

    [Fact]
    public void Frais_et_d_hier_ne_se_melangent_pas_et_vieillissent_la_nuit()
    {
        // Sept truites de ta main dont quatre du jour, et deux d'ailleurs : cinq posées, les fraîches d'abord, dans leur case à elles.
        SavedCharacter hero = Hero(0, new ItemStack(Trout, 9)).WithStalls(new SavedStalls(new[] { new SavedMade(Trout, ItemQuality.Normal, 7, 4, 30) }, new[] { Rented(Fish, 30) }));
        WorldSession w = AtStall(Fish, 30, 7 * 60, hero);
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Fish, 0, 8));
        Assert.Equal(before, Snapshot(w));
        Assert.Equal(StallRefusal.None, w.PlaceOnStall(Fish, 0, 5));
        Assert.Equal(new[] { (4, 30L), (1, -1L) }, w.StallsState.Of(Fish)!.Slots.Select(s => (s.Count, s.FreshDay)));
        Assert.Equal((2, 0), (w.MadeOf(Trout, ItemQuality.Normal), w.FreshOf(Trout, ItemQuality.Normal)));
        // Un client paie le poisson du jour plus cher ; jamais au-delà du plafond.
        long fresh = w.StallPrice(Def(Fish), Trout, ItemQuality.Normal, true);
        StallNotice? sale = null;
        for (int i = 0; i < 40 && sale is null; i++)
            if (w.CallCustomer(Fish, out StallNotice? n) != StallRefusal.None) break;
            else if (n?.Kind == StallNoticeKind.Sale) sale = n;
        Assert.NotNull(sale);
        Assert.Equal(fresh * sale!.Count, sale.Copper);
        // La nuit passe : les poissons ne sont plus frais, et rejoignent la même case (jamais plus de cases) ; le commis vend au prix ordinaire.
        SavedCharacter evening = w.Save().Character!;
        int left = evening.Stalls.Of(Fish)!.Pieces;
        WorldSession next = At(-1070, -38, 31, 5 * 60, evening);
        SavedStall after = next.StallsState.Of(Fish)!;
        Assert.All(after.Slots, s => Assert.Equal(-1, s.FreshDay));
        Assert.True(after.Slots.Count <= 1 && after.Pieces <= left);
        // Règle pure : cases pleines d'abord, rien n'est perdu.
        IReadOnlyList<SavedStallSlot> aged = StallRules.Aged(new[] { new SavedStallSlot(Perch, ItemQuality.Normal, false, 8), new SavedStallSlot(Perch, ItemQuality.Normal, false, 5, 30),
            new SavedStallSlot(Trout, ItemQuality.Normal, false, 2, 31) }, 31, _ => 10);
        Assert.Equal(new[] { (Perch, 10, -1L), (Perch, 3, -1L), (Trout, 2, 31L) }, aged.Select(s => (s.Item, s.Count, s.FreshDay)));
    }

    /// <summary>
    /// Revue Codex de la PR #419 : la nuit regroupe les poissons d'hier quel que soit l'ordre des cases (les frais se posent en premier) : jamais
    /// une case de trop, aucune pièce perdue ni gagnée, aucune case au-dessus de sa taille, qualités et poissons jamais mêlés.
    /// </summary>
    [Fact]
    public void La_nuit_regroupe_les_cases_quel_que_soit_leur_ordre()
    {
        SavedStallSlot Slot(string item, int count, long fresh = -1, ItemQuality quality = ItemQuality.Normal) => new SavedStallSlot(item, quality, false, count, fresh);
        Assert.Equal(new[] { (Perch, 10, -1L) }, StallRules.Aged(new[] { Slot(Perch, 5, 30), Slot(Perch, 5) }, 31, _ => 10).Select(s => (s.Item, s.Count, s.FreshDay)));
        Assert.Equal(new[] { (Perch, 10, -1L) }, StallRules.Aged(new[] { Slot(Perch, 5), Slot(Perch, 5, 30) }, 31, _ => 10).Select(s => (s.Item, s.Count, s.FreshDay)));
        var random = new Random(419);
        for (int run = 0; run < 300; run++)
        {
            var slots = Enumerable.Range(0, random.Next(1, 9)).Select(_ => Slot(random.Next(2) == 0 ? Perch : Trout, random.Next(1, 11),
                random.Next(3) switch { 0 => -1, 1 => 30, _ => 31 }, random.Next(4) == 0 ? ItemQuality.Superior : ItemQuality.Normal)).ToList();
            if (!slots.Any(s => s.FreshDay == 30)) slots.Add(Slot(Perch, 1, 30));
            IReadOnlyList<SavedStallSlot> aged = StallRules.Aged(slots, 31, _ => 10);
            Assert.True(aged.Count <= slots.Count);
            Assert.All(aged, s => Assert.True(s.Count is >= 1 and <= 10 && s.FreshDay is -1 or 31));
            foreach (var kind in slots.GroupBy(s => (s.Item, s.Quality, Today: s.FreshDay == 31)))
            {
                var after = aged.Where(s => (s.Item, s.Quality, s.FreshDay == 31) == kind.Key).ToList();
                Assert.Equal(kind.Sum(s => s.Count), after.Sum(s => s.Count));
                if (!kind.Key.Today) Assert.Equal((kind.Sum(s => s.Count) + 9) / 10, after.Count);
            }
        }
    }

    // --- L'or -------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Fish, Trout, Smoked)]
    [InlineData(Ore, Iron, Bar)]
    public void Acheter_puis_revendre_ne_rapporte_rien(string stall, string a, string b) => BuyingThenSellingNeverPays(stall, a, b);

    /// <summary>
    /// Pêcher, vendre au marchand, racheter dans le même instant ou plus tard : le poisson racheté n'est plus de ta main, ni frais ; de même un
    /// minerai trouvé (coffre, butin) ne se vend pas, mais le lingot qu'on en coule est de ta main.
    /// </summary>
    [Fact]
    public void Poisson_vendu_puis_rachete_et_minerai_trouve()
    {
        (WorldSession pond, string fish) = Catch(Hero(500, new ItemStack("item.ver_de_terre", 5)), 20, 8 * 60);
        SavedCharacter hero = pond.Save().Character!;
        hero = hero.WithStalls(new SavedStalls(hero.Stalls.Made, new[] { Rented(Fish, 20, order: new SavedStallOrder("friture_de_la_criee", 22), taken: 20) }));
        WorldSession shop = At(-940, -61.6, 20, 12 * 60, hero, story: true, market: true);
        Assert.Equal(1, shop.FreshOf(fish, ItemQuality.Normal));
        Assert.Equal(TradeRefusal.None, shop.Sell("merchant.taverne_ville", fish, 1));
        Assert.Equal(TradeRefusal.None, shop.BuyBack("merchant.taverne_ville", 0));
        Assert.Equal((1, 0, 0), (shop.Inventory.Count(fish), shop.MadeOf(fish, ItemQuality.Normal), shop.FreshOf(fish, ItemQuality.Normal)));
        WorldSession w = AtStall(Fish, 20, 12 * 60 + 30, shop.Save().Character!);
        string before = Snapshot(w);
        Assert.Equal(StallRefusal.NotMade, w.PlaceOnStall(Fish, PlaceOf(w, fish), 1));
        Assert.Equal(StallRefusal.Missing, w.DeliverOrder(Fish, out _, out _));
        Assert.Equal(before, Snapshot(w));
        // Minerai trouvé : il ne se pose pas ; le lingot coulé, si.
        WorldSession forge = At(-20, -4, 20, 9 * 60, Hero(0, new ItemStack(Iron, 5)));
        Assert.Equal(CraftRefusal.None, forge.Craft("recipe.comptoir.lingot_de_fer", out _));
        Assert.Equal((0, 1), (forge.MadeOf(Iron, ItemQuality.Normal), forge.MadeOf(Bar, ItemQuality.Normal)));
        hero = forge.Save().Character!;
        WorldSession counter = AtStall(Ore, 20, 9 * 60, hero.WithStalls(new SavedStalls(hero.Stalls.Made, new[] { Rented(Ore, 20) })));
        Assert.Equal(StallRefusal.NotMade, counter.PlaceOnStall(Ore, PlaceOf(counter, Iron), 1));
        Assert.Equal(StallRefusal.None, counter.PlaceOnStall(Ore, PlaceOf(counter, Bar), 1));
    }

    /// <summary>Miner compte : le filon de la carrière, au comptoir ; sac plein, rien ne change.</summary>
    [Fact]
    public void Miner_compte_pour_le_comptoir()
    {
        WorldSession w = At(31, -14, 20, 9 * 60, Hero(0, new ItemStack(Iron, 3)));
        Assert.Equal(CraftRefusal.None, w.Gather("filon_ouest", out _));
        Assert.Equal((4, 1, 0), (w.Inventory.Count(Iron), w.MadeOf(Iron, ItemQuality.Normal), w.FreshOf(Iron, ItemQuality.Normal)));   // un minerai n'a pas de fraîcheur
    }

    [Theory]
    [InlineData(Fish, Roach, Smoked)]
    [InlineData(Ore, Iron, Bar)]
    public void Commis_trois_pieces_au_plus_et_plafond_du_jour(string stall, string a, string b)
    {
        ArtisanStall def = Def(stall);
        for (long day = 30; day < 35; day++)
        {
            var slots = new[] { new SavedStallSlot(a, ItemQuality.Normal, false, 10), new SavedStallSlot(b, ItemQuality.Normal, false, 10) };
            WorldSession away = At(-1070, -38, day, 6 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(stall, day - 1, 50, slots)));
            Assert.InRange(20 - away.StallsState.Of(stall)!.Pieces, 0, 3);
            Assert.Equal(50, away.StallsState.Of(stall)!.Reputation);
            WorldSession w = AtStall(stall, day, 9 * 60, WithStalls(Hero(0), Array.Empty<(string, int)>(), Rented(stall, day, 0, slots)));
            for (int i = 0; i < 64 && w.CallCustomer(stall, out _) == StallRefusal.None; i++) { }
            Assert.InRange(w.StallsState.Of(stall)!.Earned, 1, def.DailyCap);
        }
    }

    // --- Commandes croisées -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Offre_croisee_deterministe_une_fois_les_echoppes_louees()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int days = 0;
        for (long day = 0; day < 800; day++)
        {
            Assert.Null(StallRules.CrossOffer(Book.Value, "zone.vallons", day, "autumn", id => id == "boulangerie", _ => true));   // une seule échoppe : jamais
            StallCrossOrder? two = StallRules.CrossOffer(Book.Value, "zone.vallons", day, "autumn", id => id is "forge_armurerie" or Ore, _ => true);
            Assert.True(two is null || two.Id == "garnison_de_la_tour");
            StallCrossOrder? o = StallRules.CrossOffer(Book.Value, "zone.vallons", day, "winter", _ => true, _ => false);
            Assert.Same(o, StallRules.CrossOffer(Book.Value, "zone.vallons", day, "winter", _ => true, null));
            if (o is null) continue;
            days++;
            seen.Add(o.Id);
        }
        Assert.InRange(days, 140, 260);   // environ un jour sur quatre
        Assert.DoesNotContain("vendanges_du_chateau", seen);   // l'été et l'automne
        Assert.DoesNotContain("hospice_reconstruit", seen);   // le dortoir n'est pas reconstruit
        Assert.Contains(Wedding, seen);
        Assert.Contains("vitrine_des_sept_metiers", seen);
    }

    /// <summary>
    /// Saisons (rangs 0 à 3) où l'on trouve <paramref name="item"/> : nœuds, pêche, étals des marchands, ou une recette dont tous les ingrédients se
    /// trouvent ; vide : introuvable.
    /// </summary>
    private static HashSet<int> FoundIn(string item, IReadOnlyList<string>? above = null)
    {
        var path = new List<string>(above ?? Array.Empty<string>());
        var found = new HashSet<int>();
        if (path.Contains(item)) return found;
        path.Add(item);
        static IEnumerable<int> Of(IReadOnlyList<EdS.Domain.Time.Season> s) => s.Count == 0 ? Enumerable.Range(0, 4) : s.Select(x => (int)x);
        foreach (var node in Craftings.Value.Nodes.Where(n => n.Item == item)) found.UnionWith(Of(node.Seasons));
        foreach (var fish in Fisheries.Value.Fish.Where(f => f.Item == item)) found.UnionWith(Of(fish.Seasons));
        foreach (var offer in V11TestData.ShippedMerchants.Merchants.SelectMany(m => m.Offers).Where(o => o.Item == item))
            found.UnionWith(offer.Seasons.Count == 0 ? Enumerable.Range(0, 4) : offer.Seasons.Select(s => WorldCalendar.Seasons.ToList().IndexOf(s)));
        foreach (var recipe in Craftings.Value.Recipes.Where(r => r.Output.Item == item))
        {
            var seasons = new HashSet<int>(Of(recipe.Seasons));
            foreach (var input in recipe.Inputs) seasons.IntersectWith(FoundIn(input.Item, path));
            found.UnionWith(seasons);
        }
        return found;
    }

    /// <summary>Saisons d'une commande où <paramref name="item"/> ne s'est trouvé ni cette saison ni celle d'avant (le stock d'une saison sert encore).</summary>
    private static IEnumerable<string> TooLate(string item, IReadOnlyList<string> offered)
    {
        HashSet<int> found = FoundIn(item);
        return (offered.Count == 0 ? WorldCalendar.Seasons : offered).Where(s =>
        {
            int at = WorldCalendar.Seasons.ToList().IndexOf(s);
            return !found.Contains(at) && !found.Contains((at + 3) % 4);
        });
    }

    /// <summary>
    /// Relecture indépendante de la PR #419 : toute commande croisée se remplit : chaque pièce se trouve (ingrédients compris) pendant au moins une
    /// de ses saisons, et la commande n'est jamais proposée plus d'une saison après la dernière récolte. Le même contrôle des commandes
    /// ordinaires : celles de l'officine qui comptent sur un stock plus ancien sont connues et gardées (validées par Damien, PR #415) ; aucune autre.
    /// </summary>
    [Fact]
    public void Commandes_dont_les_ingredients_se_trouvent_en_leur_saison()
    {
        Assert.Equal(new[] { 0 }, FoundIn("item.tisane_de_sauge"));   // la sauge de pluie : au printemps
        Assert.Equal(new[] { 0 }, FoundIn("item.onguent_des_simples"));   // la primevère argentée : au printemps
        Assert.Equal(4, FoundIn("item.piece_montee").Count);
        Assert.Empty(FoundIn("item.trophee_brisaille"));
        foreach (StallCrossOrder o in Book.Value.CrossOrders)
            foreach (StallCrossPart part in o.Parts)
            {
                IReadOnlyList<string> offered = o.Seasons.Count == 0 ? WorldCalendar.Seasons : o.Seasons;
                Assert.True(offered.Any(s => FoundIn(part.Item).Contains(WorldCalendar.Seasons.ToList().IndexOf(s))), $"{o.Id} : {part.Item} jamais trouvable en sa saison");
                Assert.True(!TooLate(part.Item, o.Seasons).Any(), $"{o.Id} : {part.Item} introuvable ({string.Join(", ", TooLate(part.Item, o.Seasons))})");
            }
        Assert.Equal(new[] { "banquet_du_marche", "hospice_reconstruit" }, Book.Value.CrossOrders.Where(o => o.Seasons.SequenceEqual(new[] { "spring", "summer" })).Select(o => o.Id));
        string[] late = Book.Value.Stalls.SelectMany(s => s.Orders)
            .Where(o => TooLate(o.Item, o.Festival is null ? o.Seasons : new[] { WorldCalendar.Seasons[Tale.Festival(o.Festival).Season!.Value] }).Any()).Select(o => o.Id).ToArray();
        Assert.Equal(new[] { "tisanes_de_l_infirmerie", "onguents_de_la_moisson", "tisanes_de_gaspard", "onguents_des_mercenaires", "tisanes_du_givre" }, late);
        Assert.All(late, id => Assert.NotNull(Def("officine").Order(id)));
    }

    private static SavedCharacter CrossHero(long day, string order, int reputation, long due, params (string Item, int Bag, int Made)[] pieces)
    {
        SavedCharacter hero = Hero(0, pieces.SelectMany(p => Stacks(p.Item, p.Bag)).ToArray());
        return hero.WithStalls(new SavedStalls(pieces.Where(p => p.Made > 0).Select(p => new SavedMade(p.Item, ItemQuality.Normal, p.Made)),
            All.Select(id => Rented(id, day, reputation)), new SavedCrossOrders(new SavedStallOrder(order, due), day, 0)));
    }

    [Fact]
    public void Commande_croisee_livree_d_un_coup_ou_rien()
    {
        // Une alliance achetée sur deux : il manque une pièce de ta main ; rien ne change, aucune pièce ne part.
        WorldSession short1 = AtProvost(20, 9 * 60, CrossHero(20, Wedding, 100, 25, ("item.piece_montee", 1, 1), ("item.meuble_lit", 1, 1), ("item.alliance_au_cristal", 2, 1)));
        string before = Snapshot(short1);
        Assert.Equal(StallRefusal.Missing, short1.DeliverCrossOrder(out long none));
        Assert.Equal(StallRefusal.OrderPending, short1.TakeCrossOrder());
        Assert.Equal(0, none);
        Assert.Equal(before, Snapshot(short1));
        // Loin du prévôt : refusé, rien ne change.
        SavedCharacter ready = CrossHero(20, Wedding, 100, 25, ("item.piece_montee", 1, 1), ("item.meuble_lit", 2, 1), ("item.alliance_au_cristal", 1, 1));
        SavedStalls st = ready.Stalls.With(Rented("lapidaire", 20, 100, new[] { new SavedStallSlot("item.alliance_au_cristal", ItemQuality.Normal, false, 3) }));
        ready = ready.WithStalls(st);
        WorldSession away = AtStall("boulangerie", 20, 6 * 60, ready, story: true);
        before = Snapshot(away);
        Assert.Equal(StallRefusal.SeeProvost, away.DeliverCrossOrder(out _));
        Assert.Equal(StallRefusal.SeeProvost, away.TakeCrossOrder());
        Assert.Equal(before, Snapshot(away));
        // Tout y est (deux alliances prises à l'étal du lapidaire) : cuivre, réputation dans chacun des trois métiers, et eux seuls.
        WorldSession w = AtProvost(20, 6 * 60, ready);
        StallCrossOrder order = Book.Value.CrossOrder(Wedding)!;
        Assert.Same(order, w.CrossOrder);
        Assert.Equal(StallRefusal.None, w.DeliverCrossOrder(out long reward));
        Assert.Equal((order.Reward, order.Reward), (reward, w.Money));
        foreach (string id in All)
            Assert.Equal(order.Parts.Any(p => p.Stall == id) ? 100 + order.Reputation : 100, w.StallsState.Of(id)!.Reputation);
        Assert.Equal((0, 1, 1), (w.Inventory.Count("item.piece_montee"), w.Inventory.Count("item.meuble_lit"), w.Inventory.Count("item.alliance_au_cristal")));
        Assert.Equal(1, w.StallsState.Of("lapidaire")!.Pieces);   // trois à l'étal, deux livrées
        Assert.Equal((0, 0, 1), (w.MadeOf("item.piece_montee", ItemQuality.Normal), w.MadeOf("item.meuble_lit", ItemQuality.Normal), w.MadeOf("item.alliance_au_cristal", ItemQuality.Normal)));
        Assert.Equal((null, 20L, 1), (w.StallsState.Cross.Order, w.StallsState.Cross.Taken, w.StallsState.Cross.Done));
        Assert.All(All, id => Assert.Equal(0, w.StallsState.Of(id)!.Earned));   // hors du plafond du jour, comme les autres commandes
        Assert.Equal(StallRefusal.NoOrder, w.DeliverCrossOrder(out _));
        Assert.Null(w.CrossOffer());   // une par jour au plus
        w.Step();
        Assert.Equal(1, w.StallsState.Cross.Done);
    }

    [Fact]
    public void Commande_croisee_prise_puis_perdue_sans_perdre_de_piece()
    {
        // Le premier jour où le prévôt en propose une.
        for (long day = 20; day < 80; day++)
        {
            SavedCharacter hero = Hero(0, new ItemStack("item.piece_montee", 1)).WithStalls(new SavedStalls(new[] { new SavedMade("item.piece_montee", ItemQuality.Normal, 1) },
                All.Select(id => Rented(id, day))));
            WorldSession w = AtProvost(day, 9 * 60, hero);
            if (w.CrossOffer() is not StallCrossOrder offer)
            {
                Assert.Equal(StallRefusal.NoOrder, w.TakeCrossOrder());
                continue;
            }
            Assert.Equal(StallRefusal.None, w.TakeCrossOrder());
            Assert.Equal((offer.Id, day + offer.Days, day), (w.StallsState.Cross.Order!.Id, w.StallsState.Cross.Order.Due, w.StallsState.Cross.Taken));
            // Le dernier jour, elle tient encore ; le lendemain, elle est perdue, mais pas la pièce montée.
            WorldSession last = AtProvost(day + offer.Days, 9 * 60, w.Save().Character!);
            Assert.NotNull(last.CrossOrder);
            WorldSession late = AtProvost(day + offer.Days + 1, 9 * 60, w.Save().Character!);
            Assert.Null(late.StallsState.Cross.Order);
            Assert.Contains(late.DrainStallNotices(), n => n.Kind == StallNoticeKind.CrossExpired && n.Order == offer.Id);
            Assert.Equal((1, 1), (late.Inventory.Count("item.piece_montee"), late.MadeOf("item.piece_montee", ItemQuality.Normal)));
            return;
        }
        Assert.Fail("aucune commande croisée en soixante jours");
    }

    // --- Maître artisan des Vallons -------------------------------------------------------------------------------------------------------

    [Fact]
    public void Titre_et_enseigne_quand_les_sept_echoppes_sont_au_palier_maximal()
    {
        Assert.Equal((5, 5), (CollectionsValidator.CurrentSchemaVersion, CollectionsValidator.MasterStallsSince));
        CollectionsBook collections = V317CollectionsTests.Catalog;
        Exploit e = collections.ExploitById(ExploitId)!;
        Assert.Equal((CollectionMetric.MasterStalls, (long)Book.Value.Stalls.Count), (e.When.Metric!.Value, e.When.AtLeast));
        Assert.Equal((TitleId, null, 0, Sign), (e.Reward!.Title, e.Reward.Look, e.Reward.Slots, e.Reward.Piece));   // ni place ni puissance
        Assert.Equal("Maître artisan des Vallons", Texts.Get(collections.Title(TitleId)!.Name));
        Assert.True(Catalog.TryGetItem(Sign, out ItemDefinition sign) && sign.Slot is null && sign.Type == ItemType.Material);
        Assert.Contains(MaisonContenuTests.Shipped.Value.Furniture, f => f.Item == Sign);
        Assert.Equal(LotCModels.ForItem("item.trophee_brisaille"), LotCModels.ForItem(Sign));
        // Six sur sept : rien ; la septième à 699 non plus ; à 700, le titre et l'enseigne, une seule fois.
        foreach ((int seventh, bool earned) in new[] { (699, false), (700, true) })
        {
            SavedCharacter hero = Hero(0).WithStalls(new SavedStalls(Array.Empty<SavedMade>(), All.Select(id => Rented(id, 20, id == Ore ? seventh : 1000))));
            WorldSession w = At(-1070, -38, 20, 9 * 60, hero);
            w.UseCollections(collections);
            for (int i = 0; i < 45; i++) w.Step();
            Assert.Equal(earned ? 7 : 6, w.MasterStalls);
            Assert.Equal(earned, w.CollectionsState.Exploits.Contains(ExploitId));
            Assert.Equal(earned ? 1 : 0, w.Inventory.Count(Sign));
        }
        // La version 4 des collections ne connaît pas la grandeur.
        JsonObject root = JsonNode.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(ScenarioTestData.DataDirectory)))!.AsObject();
        root["schemaVersion"] = 4;
        int at = root["data"]!["exploits"]!.AsArray().Select((x, i) => ((string)x!["id"]!, i)).Single(x => x.Item1 == ExploitId).i;
        CollectionsLoadResult refused = CollectionsJsonReader.Read(root.ToJsonString(), Texts, Catalog);
        Assert.Contains(refused.Report.Errors, x => x.Path == $"$.data.exploits[{at}].when.metric" && x.Code == ValidationCode.UnknownReference);
        V3249AlbumCompletTests.WithoutMasterStalls(root);
        CollectionsLoadResult v4 = CollectionsJsonReader.Read(root.ToJsonString(), Texts, Catalog);
        Assert.True(v4.Book != null, v4.Report.ToString());
    }

    // --- La Chronique du Bourg retient le titre (décision de Damien du 23 décembre 2026) ----------------------------------------------------

    private const string Entry = "maitre_artisan";

    [Fact]
    public void Chronique_le_titre_au_septieme_metier_une_seule_fois_apres_rechargement()
    {
        AdventureSession a = OpenEssai(EssaiSave.CrossPlace);
        for (int i = 0; i < 40; i++) a.Advance(0.1);
        Assert.Equal(6, a.World.MasterStalls);
        Assert.False(a.World.ChronicleState.Has(Entry));   // six métiers sur sept : rien
        Assert.True(a.Interact());
        a.Choose(a.DialogueAnswers.ToList().FindIndex(x => x.StartsWith("[Commande croisée] Livrer", StringComparison.Ordinal)));
        a.CloseDialogue();
        a.DrainMessages();
        for (int i = 0; i < 40; i++) a.Advance(0.1);
        Assert.Equal(a.World.WorldDay, Assert.Single(a.World.ChronicleState.Entries, x => x.Id == Entry).Day);
        Assert.Contains(a.DrainMessages(), m => m.Contains("Maître artisan des Vallons", StringComparison.Ordinal) && m.Contains("chronique", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(a.ChronicleTabLines(), l => l.Text.Contains("Maître artisan des Vallons", StringComparison.Ordinal));   // l'onglet du livre
        a.Save();
        SavedCharacter saved = SaveJsonReader.ReadFile(a.SavePath).Save!.Character!;
        Assert.Single(saved.Chronicle.Entries, x => x.Id == Entry);
        WorldSession again = At(-1070, -38, a.World.WorldDay + 5, 9 * 60, saved, story: true);
        again.UseCollections(V317CollectionsTests.Catalog);
        again.UseChronicle(a.ChronicleBook);
        for (int i = 0; i < 45; i++) again.Step();
        Assert.Equal(saved.Chronicle.Entries.Single(x => x.Id == Entry).Day, Assert.Single(again.ChronicleState.Entries, x => x.Id == Entry).Day);
        Assert.DoesNotContain(again.DrainChronicleEntries(), x => x.Id == Entry);
    }

    [Theory]
    [InlineData(3L, 30L)]     // chronique déjà tenue : au prochain passage, au jour de ce passage
    [InlineData(null, null)]  // partie d'avant la chronique : « avant que l'on tienne la chronique », sans jour
    public void Chronique_sauvegarde_ancienne_qui_a_deja_le_titre(long? since, long? expected)
    {
        ChronicleBook chronicle = OpenEssai(EssaiSave.CrossPlace).ChronicleBook!;
        SavedCharacter hero = Hero(0).WithCollections(SavedCollections.Empty.WithExploit(ExploitId));
        if (since is long d) hero = hero.WithChronicle(new SavedChronicle(d, Array.Empty<SavedChronicleEntry>()));
        WorldSession w = At(-1070, -38, 30, 9 * 60, hero, story: true);
        w.UseCollections(V317CollectionsTests.Catalog);
        w.UseChronicle(chronicle);
        for (int i = 0; i < 45; i++) w.Step();
        Assert.Equal(expected, Assert.Single(w.ChronicleState.Entries, x => x.Id == Entry).Day);
    }

    [Fact]
    public void Chronique_version_2_haut_fait_au_chemin_precis()
    {
        ChronicleBook book = OpenEssai(EssaiSave.CrossPlace).ChronicleBook!;
        Assert.Equal((3, ExploitId), (book.SchemaVersion, book.Entry(Entry)!.Exploit));
        // V3.25.6 : sans l'entrée ni les traces des noces (version 3), l'entrée du maître artisan est la dernière, comme en version 2.
        JsonObject shipped = JsonNode.Parse(File.ReadAllText(ChronicleJsonReader.PathIn(ScenarioTestData.DataDirectory)))!.AsObject();
        V257TestData.ChronicleWithoutNoces(shipped);
        string json = shipped.ToJsonString();
        int count = book.Entries.Count - 1;
        ChronicleLoadResult Read(Action<JsonObject> edit)
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            edit(root);
            return ChronicleJsonReader.Read(root.ToJsonString(), new[] { V3242TestData.Vallons() }, null, null, V317CollectionsTests.Catalog);
        }
        static JsonNode Last(JsonObject r) => r["data"]!["entries"]!.AsArray()[^1]!;
        string at = $"$.data.entries[{count - 1}]";
        void Refused(Action<JsonObject> edit, string path, ValidationCode code)
        {
            ChronicleLoadResult r = Read(edit);
            Assert.True(r.Report.Errors.Any(e => e.Path == path && e.Code == code), path + " : " + r.Report);
        }
        Refused(r => r["schemaVersion"] = 1, at + ".exploit", ValidationCode.UnknownField);
        // Un catalogue version 1 complet, sans « exploit », se lit ; le schéma refuse comme le code un « exploit » en version 1.
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "chronicle.schema.json"));
        bool Schema(Action<JsonObject> edit)
        {
            JsonObject root = JsonNode.Parse(json)!.AsObject();
            edit(root);
            return schema.IsValid(JsonDocument.Parse(root.ToJsonString()).RootElement);
        }
        static void Version1(JsonObject r)
        {
            r["schemaVersion"] = 1;
            r["data"]!["entries"]!.AsArray().RemoveAt(r["data"]!["entries"]!.AsArray().Count - 1);
        }
        ChronicleLoadResult v1 = Read(Version1);
        Assert.True(v1.IsValid, v1.Report.ToString());
        Assert.Equal((1, count - 1), (v1.Book!.SchemaVersion, v1.Book.Entries.Count));
        Assert.True(Schema(_ => { }));
        Assert.True(Schema(Version1));
        Assert.False(Schema(r => r["schemaVersion"] = 1));
        // Un haut fait ne règle qu'une entrée.
        Refused(r => r["data"]!["entries"]!.AsArray().Add(new JsonObject { ["id"] = "double", ["exploit"] = ExploitId, ["text"] = "text.v3246d.chronique.maitre_artisan" }),
            $"$.data.entries[{count}].exploit", ValidationCode.DuplicateId);
        Refused(r => Last(r)["exploit"] = "exploit.inconnu", at + ".exploit", ValidationCode.UnknownReference);
        Refused(r => Last(r)["exploit"] = "mauvais", at + ".exploit", ValidationCode.InvalidValue);
        Refused(r => Last(r)["fact"] = "fact.x", at, ValidationCode.InvalidValue);
    }

    // --- Lieux d'essai et Unity ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(EssaiSave.FishStallPlace, Fish, "Poissonnerie", "Nicolin a vendu 0 sur 3", 165)]
    [InlineData(EssaiSave.OreStallPlace, Ore, "Comptoir de minerai", "Berthe a vendu 0 sur 3", 265)]
    public void Lieux_d_essai_des_etals(string place, string stall, string title, string clerk, long reward)
    {
        AdventureSession a = OpenEssai(place);
        Assert.Same(a.StallsBook!.Stall(stall), a.StallHere);
        Assert.True(a.Interact());
        Assert.Equal((stall, title), (a.StallOpen, a.StallTitle));
        Assert.Contains("réputation de métier 290 / 1000", a.StallTierText, StringComparison.Ordinal);
        Assert.Contains(clerk, a.StallDayText, StringComparison.Ordinal);
        if (stall == Fish)
        {
            StallBagLine roach = a.StallBag().Single(l => l.Item == Roach);
            Assert.Equal(6, roach.Placeable);   // deux gardons d'ailleurs ne se posent pas
            Assert.EndsWith("dont 4 du jour", roach.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("du jour", a.StallBag().Single(l => l.Item == Perch).Text, StringComparison.Ordinal);
        }
        else Assert.Equal(0, a.StallBag().Single(l => l.Item == "item.minerai_d_argent").Placeable);
        long money = a.World.Money;
        Assert.True(a.DeliverStallOrder());
        Assert.Equal(money + reward, a.World.Money);
        string mine = stall == Fish ? Roach : Iron;
        StallBagLine line = a.StallBag().First(l => l.Item == mine);
        Assert.True(a.PlaceOnStall(line.Place, line.Placeable));
        if (stall == Fish) Assert.Contains(a.StallSlots(), s => s.Text.StartsWith("Gardon (du jour) ×4", StringComparison.Ordinal)
            && s.Text.Contains(" " + a.World.StallPrice(Def(Fish), Roach, ItemQuality.Normal, true) + " ", StringComparison.Ordinal));
        for (int i = 0; i < 30 && a.StallVisits.Count == 0 && a.StallCanCall; i++) a.CallCustomer();
        Assert.NotEmpty(a.StallVisits);
    }

    [Fact]
    public void Lieu_d_essai_commande_croisee_jusqu_au_titre()
    {
        AdventureSession a = OpenEssai(EssaiSave.CrossPlace);
        Assert.Equal(6, a.World.MasterStalls);
        Assert.True(a.Interact());
        int deliver = a.DialogueAnswers.ToList().FindIndex(x => x.StartsWith("[Commande croisée] Livrer Les fiancés du Bourg", StringComparison.Ordinal));
        Assert.True(deliver >= 0, string.Join(" | ", a.DialogueAnswers));
        Assert.Contains("Alliance au cristal 2/2", a.DialogueAnswers[deliver], StringComparison.Ordinal);
        long money = a.World.Money;
        a.DrainMessages();
        Assert.Equal(DialogueRefusal.None, a.Choose(deliver));
        Assert.Equal(money + 1500, a.World.Money);
        Assert.Contains(a.DrainMessages(), m => m == "Commande croisée livrée : +1500 cuivre, +90 de réputation dans chaque métier (Boulangerie, Menuiserie, Atelier de lapidaire).");
        Assert.Equal(7, a.World.MasterStalls);
        a.CloseDialogue();
        for (int i = 0; i < 40; i++) a.Advance(0.1);
        Assert.True(a.World.CollectionsState.Exploits.Contains(ExploitId), string.Join(" | ", a.DrainMessages()));
        Assert.Equal(1, a.World.Inventory.Count(Sign));
        a.Save();
        Assert.Equal(1, SaveJsonReader.ReadFile(a.SavePath).Save!.Character!.Stalls.Cross.Done);
    }

    /// <summary>
    /// Essai en jeu du 21 décembre 2026 : avec sept échoppes, le prévôt n'affiche jamais plus de six réponses (la fenêtre et les touches 1 à 9
    /// suffisent), louées, à louer ou mêlées, commande croisée ou non, à tous ses nœuds ; « Au revoir » toujours en dernier ; toutes les échoppes
    /// s'atteignent.
    /// </summary>
    [Theory]
    [InlineData(EssaiSave.CrossPlace)]   // les sept louées, une commande croisée en cours
    [InlineData(EssaiSave.ProvostPlace)]   // une louée, puis toutes, une à une
    public void Le_prevot_montre_six_reponses_au_plus_et_au_revoir_en_dernier(string place)
    {
        AdventureSession a = OpenEssai(place);
        Assert.True(a.Interact());
        void Check()
        {
            Assert.InRange(a.DialogueAnswers.Count, 1, AdventureSession.MaxProvostAnswers);
            Assert.Equal("Au revoir, maître Eudes.", a.DialogueAnswers[a.DialogueAnswers.Count - 1]);
            Assert.Equal(1, a.DialogueAnswers.Count(x => x == "Au revoir, maître Eudes."));
        }
        void Pick(string label)
        {
            Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().FindIndex(x => x.StartsWith(label, StringComparison.Ordinal))));
            Check();
        }
        HashSet<string> Walk(string menu, string prefix)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Pick(menu);
            for (int page = 0; page < 4; page++)
            {
                seen.UnionWith(a.DialogueAnswers.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)));
                if (a.DialogueAnswers.Contains("La suite…")) Pick("La suite…");
            }
            Pick("Revenir");
            return seen;
        }
        Assert.Equal(6, AdventureSession.MaxProvostAnswers);
        Check();
        foreach (string question in new[] { "Et ces paliers", "Et qui tient l'étal", "Et les commandes croisées ?", "Et ces paliers", "Et les commandes croisées ?" }) Pick(question);
        a.CloseDialogue();
        Assert.True(a.Interact());
        int mine = a.World.StallsState.Rented.Count;
        for (int step = mine; ; step++)
        {
            Assert.Equal(step, Walk("Mon registre…", "[Registre]").Count);
            if (step == 7) break;
            Assert.Equal(7 - step, Walk("Louer un étal…", "[Étal]").Count);
            Pick("Louer un étal…");
            Pick("[Étal]");
            Assert.Equal(step + 1, a.World.StallsState.Rented.Count);
            if (a.DialogueAnswers.Contains("Revenir")) Pick("Revenir");
        }
        Assert.DoesNotContain("Louer un étal…", a.DialogueAnswers);   // plus rien à louer
        // « Au revoir » referme, même depuis un menu ; le dialogue suivant reprend au principal.
        Pick("Mon registre…");
        Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.Count - 1));
        Assert.Null(a.Dialogue);
        Assert.Equal(DialogueRefusal.NoSuchChoice, a.Choose(0));
        Assert.True(a.Interact());
        Assert.Contains("Mon registre…", a.DialogueAnswers);
        Assert.Equal(DialogueRefusal.NoSuchChoice, a.Choose(6));
    }

    [Fact]
    public void Titre_de_l_etal_au_singulier()
    {
        AdventureSession a = OpenEssai(EssaiSave.StallPlace);
        Assert.True(a.Interact());
        Assert.Equal("L'étal (1 case prise sur 6)", a.StallSlotsTitle);
        StallBagLine line = a.StallBag().First(l => l.Item == "item.croissant_au_beurre");
        Assert.True(a.PlaceOnStall(line.Place, 1));
        Assert.Equal("L'étal (2 cases prises sur 6)", a.StallSlotsTitle);
        Assert.True(a.TakeFromStall(1) && a.TakeFromStall(0));
        Assert.Equal("L'étal (0 case prise sur 6)", a.StallSlotsTitle);
    }

    [Fact]
    public void Unity_couleurs_formes_et_textes()
    {
        string root = Lot93UnityPackageTests.Root;
        foreach (string profession in new[] { "peche", "minage" })
            foreach (string cell in new[] { "toile_", "nappe_", "enseigne_" }) Assert.True(EdS.Runtime.StallAtlas.Has(cell + profession), cell + profession);
        string runtime = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "AdventureSession.Stalls.cs"));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(runtime, "\"(text\\.v3246d\\.[a-z0-9_.]+)\""))
            Assert.True(Texts.Has(m.Groups[1].Value), m.Groups[1].Value);
    }
}
