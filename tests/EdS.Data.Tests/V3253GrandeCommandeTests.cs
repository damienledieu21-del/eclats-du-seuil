using System.Text.Json.Nodes;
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
using static EdS.Data.Tests.EchoppesTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.3 (« un grand mariage au village », décisions de Damien du 28 décembre 2026) : échoppes en version 5, la grande commande aux sept métiers :
/// trois pièces nécessaires, quatre qui embellissent ; de ta main, par l'artisan, ou apportées par le village après deux jours du monde. Aucune
/// échoppe obligatoire, sauvegarde inchangée. Données d'essai seulement (la noce d'essai de <see cref="V3252TestData"/>).
/// </summary>
[Trait("Category", "World")]
public sealed class V3253GrandeCommandeTests
{
    private const string Village = "fact.essai.grande.village", Open = V3252TestData.Asked;

    private static readonly (string Stall, string Item, int Count, bool Needed, long Reward)[] Parts =
    {
        ("boulangerie", "item.piece_montee", 1, true, 0), ("lapidaire", "item.alliance_au_cristal", 2, true, 0), ("menuiserie", "item.meuble_banc", 2, true, 0),
        ("forge_armurerie", "item.fer_a_cheval", 2, false, 0), ("officine", "item.elixir_de_vigueur", 2, false, 0),
        ("poissonnerie", "item.poisson_fume", 6, false, 0), ("comptoir", "item.lingot_de_cuivre", 1, false, 0),
    };

    private static string Fact(string stall) => "fact.essai.grande." + stall;

    private static string Hand(string stall) => Fact(stall) + ".main";

    private static void AddGrand(JsonObject root)
    {
        root["schemaVersion"] = 5;
        JsonObject d = root["data"]!.AsObject();
        d["grand"] = new JsonArray(new JsonObject
        {
            ["id"] = "essai", ["from"] = "text.v3246d.cross.noces_du_bourg.from", ["facts"] = new JsonArray(Open), ["notFacts"] = new JsonArray(V3252TestData.Done),
            ["village"] = new JsonObject { ["festival"] = V3252TestData.Noce, ["lane"] = "accord", ["days"] = 2, ["fact"] = Village },
            ["parts"] = new JsonArray(Parts.Select(p => (JsonNode)new JsonObject
            {
                ["stall"] = p.Stall, ["item"] = p.Item, ["count"] = p.Count, ["needed"] = p.Needed, ["reward"] = Price(p.Stall, p.Item) * p.Count * 2, ["reputation"] = 30,
                ["fact"] = Fact(p.Stall), ["hand"] = Hand(p.Stall),
            }).ToArray()),
        });
        d["cross"]!["orders"]!.AsArray().Single(o => (string)o!["id"]! == "noces_du_bourg")!["pausedBy"] = "essai";
    }

    private static long Price(string stall, string item) => Def(stall).Good(item)!.Price;

    private static readonly Lazy<StoryBook> Tale = new(() =>
    {
        IEnumerable<string> facts = Parts.SelectMany(p => new[] { Fact(p.Stall), Hand(p.Stall) }).Append(Village);
        StoryLoadResult r = StoryJsonReader.ReadStory(V3252TestData.Root().ToJsonString(), Texts, V3252TestData.Zone.Value, Catalog, V16TestData.Interiors, null, facts);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Story!;
    });

    private static StallsLoadResult ReadGrand(Action<JsonObject>? edit = null)
    {
        JsonObject root = ShippedJson();
        AddGrand(root);
        edit?.Invoke(root);
        return StallsJsonReader.Read(root.ToJsonString(), new[] { Vallons.Value }, new StallsReferences
        {
            Texts = Texts, Story = Tale.Value, Items = Catalog, Crafting = Craftings.Value, Feasts = FetesF4EtalTests.Feasts.Value,
            WorldFacts = RebuildJsonReader.DeclaredFacts(RebuildJsonReader.PathIn(ScenarioTestData.DataDirectory)), Fishing = Fisheries.Value,
        });
    }

    private static readonly Lazy<StallsBook> Grand = new(() =>
    {
        StallsLoadResult r = ReadGrand();
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static SavedCharacter Hero(long agreed, long money, IEnumerable<SavedStall>? rented = null, IEnumerable<string>? facts = null, bool made = true, params (string Item, int Count)[] bag)
    {
        SavedCharacter hero = EchoppesTestData.Hero(money, bag.SelectMany(b => Stacks(b.Item, b.Count)).ToArray());
        hero = hero.WithStory(new SavedStory(new[] { Open }.Concat(facts ?? Array.Empty<string>()), festivals: new Dictionary<string, long> { [V3252TestData.Accord] = agreed }));
        SavedStalls stalls = SavedStalls.Empty;
        if (made) foreach ((string item, int count) in bag) stalls = stalls.WithMade(item, ItemQuality.Normal, count);
        foreach (SavedStall s in rented ?? Array.Empty<SavedStall>()) stalls = stalls.With(s);
        return hero.WithStalls(stalls);
    }

    private static WorldSession Play(double x, double z, long day, int minute, SavedCharacter hero)
    {
        ZoneDefinition zone = V11TestData.Zone(x, z);
        var w = new WorldSession(new WorldSave("zone.vallons", TickAt(day, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ScenarioTestData.ShippedData,
            V11TestData.Progression, Catalog, Tale.Value, Craftings.Value);
        w.UseStalls(Grand.Value);
        w.UseFishing(Fisheries.Value);
        w.Step();
        return w;
    }

    private static WorldSession AtProvost(long day, SavedCharacter hero) => Play(EssaiSave.ProvostX, EssaiSave.ProvostZ + 2, day, 9 * 60, hero);

    private static string State(WorldSession w) => SaveJsonReader.Write(w.Save());

    // ---- Format ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Version_5_lue_les_versions_d_avant_aussi_et_rien_de_livre()
    {
        Assert.Equal((5, 5, 4, 28), (StallsValidator.CurrentSchemaVersion, StallsValidator.GrandSince, StallsValidator.MaxGrandOrders, StallsValidator.MaxVillageDays));
        Assert.Equal((4, 0), (Book.Value.SchemaVersion, Book.Value.GrandOrders.Count));
        StallGrandOrder o = Assert.Single(Grand.Value.GrandOrders);
        Assert.Equal((V3252TestData.Accord, 2, Village, 7, 3), (o.VillageKey, o.VillageDays, o.VillageFact, o.Parts.Count, o.Parts.Count(p => p.Needed)));
        Assert.All(o.Parts, p => Assert.Equal(Price(p.Stall, p.Item) * p.Count, p.Price));
        Assert.Equal("essai", Grand.Value.CrossOrder("noces_du_bourg")!.PausedBy);
        StallsLoadResult old = ReadGrand(r => r["schemaVersion"] = 4);
        Assert.Equal(new[] { "$.data.cross.orders[0].pausedBy", "$.data.grand" }, old.Report.Errors.Select(e => e.Path).OrderBy(x => x, StringComparer.Ordinal));
        Assert.All(old.Report.Errors, e => Assert.Equal(ValidationCode.UnknownField, e.Code));
        // Les faits d'une grande commande, connus de l'histoire lue avant elle.
        string path = Path.Combine(Path.GetTempPath(), "eds-v3253-" + Guid.NewGuid().ToString("N") + ".json");
        JsonObject root = ShippedJson();
        AddGrand(root);
        File.WriteAllText(path, root.ToJsonString());
        try { Assert.Equal(15, StallsJsonReader.DeclaredFacts(path).Distinct().Count()); }
        finally { File.Delete(path); }
        Assert.Empty(StallsJsonReader.DeclaredFacts(path));
        Assert.Empty(StallsJsonReader.DeclaredFacts(StallsJsonReader.PathIn(ScenarioTestData.DataDirectory)));
    }

    [Fact]
    public void Refus_au_chemin_precis()
    {
        void Bad(string suffix, Action<JsonObject> change)
        {
            StallsLoadResult r = ReadGrand(root => change(root["data"]!["grand"]![0]!.AsObject()));
            Assert.Null(r.Book);
            Assert.Contains("$.data.grand[0]" + suffix, r.Report.Errors.Select(e => e.Path));
        }
        static JsonObject Part(JsonObject o, int i) => o["parts"]![i]!.AsObject();
        Bad(".id", o => o["id"] = "Pas Bon");
        Bad(".from", o => o.Remove("from"));
        Bad(".facts", o => o.Remove("facts"));
        Bad(".facts[0]", o => o["facts"] = new JsonArray("fact.jamais.appris"));
        Bad(".notFacts[0]", o => o["notFacts"] = new JsonArray(Open));
        Bad(".facts", o => o["facts"] = new JsonArray(Fact("comptoir")));   // elle ne s'ouvre pas sur sa propre pièce
        Bad(".village", o => o.Remove("village"));   // sans le village, l'histoire pourrait se bloquer
        Bad(".village.festival", o => o["village"]!["festival"] = "festival.marche");
        Bad(".village.festival", o => o["village"]!["lane"] = "jamais");
        Bad(".village.days", o => o["village"]!["days"] = 0);
        Bad(".village.fact", o => o["village"]!["fact"] = Fact("comptoir"));
        Bad(".parts", o => { for (int i = 0; i < 3; i++) Part(o, i)["needed"] = false; });
        Bad(".parts", o => o["parts"] = new JsonArray());
        Bad(".parts[0].stall", o => Part(o, 0)["stall"] = "inconnue");
        Bad(".parts[1].stall", o => Part(o, 1)["stall"] = "boulangerie");
        Bad(".parts[0].item", o => Part(o, 0)["item"] = "item.fer_a_cheval");
        Bad(".parts[0].count", o => Part(o, 0)["count"] = 21);
        Bad(".parts[0].needed", o => Part(o, 0).Remove("needed"));
        Bad(".parts[0].reward", o => Part(o, 0)["reward"] = Price("boulangerie", "item.piece_montee"));   // pas plus que l'étal
        Bad(".parts[0].fact", o => Part(o, 0)["fact"] = "fact.met.pretre");
        Bad(".parts[1].hand", o => Part(o, 1)["hand"] = Fact("boulangerie"));
        Assert.Contains("$.data.cross.orders[0].pausedBy", ReadGrand(r => r["data"]!["cross"]!["orders"]![0]!["pausedBy"] = "autre").Report.Errors.Select(e => e.Path));
        Assert.Contains("$.data.grand", ReadGrand(r => { r["data"]!.AsObject().Remove("provost"); r["data"]!.AsObject().Remove("cross"); }).Report.Errors.Select(e => e.Path));
    }

    // ---- En jeu ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Ouverte_par_ses_faits_et_autres_fiances_en_pause()
    {
        StallGrandOrder o = Grand.Value.GrandOrders[0];
        Assert.Same(o, AtProvost(20, Hero(20, 0)).GrandOrder);
        SavedCharacter none = EchoppesTestData.Hero(0);
        WorldSession closed = AtProvost(20, none);
        Assert.Null(closed.GrandOrder);
        Assert.Equal(StallRefusal.NoOrder, closed.BuyGrandPart("boulangerie", out _));
        Assert.Null(AtProvost(20, Hero(20, 0, facts: new[] { V3252TestData.Done })).GrandOrder);
        // La commande croisée des noces ne se propose jamais pendant ce temps ; les autres, si.
        SavedStall[] all = Grand.Value.Stalls.Select(s => Rented(s.Id, 20)).ToArray();
        var seen = new HashSet<string>();
        var free = new HashSet<string>();
        for (long day = 20; day < 120; day++)
        {
            string? With(bool paused) => StallRules.CrossOffer(Grand.Value, "zone.vallons", day, "spring", _ => true, _ => true, id => paused && id == "essai")?.Id;
            if (With(true) is string a) seen.Add(a);
            if (With(false) is string b) free.Add(b);
        }
        Assert.DoesNotContain("noces_du_bourg", seen);
        Assert.Contains("noces_du_bourg", free);
        Assert.NotEmpty(seen);
        WorldSession w = AtProvost(20, Hero(20, 0, all));
        Assert.NotEqual("noces_du_bourg", w.CrossOffer()?.Id);
    }

    [Fact]
    public void De_ta_main_louee_ou_non_payee_une_seule_fois()
    {
        (string, int)[] bag = { ("item.alliance_au_cristal", 2), ("item.piece_montee", 1) };
        WorldSession w = AtProvost(20, Hero(20, 100, new[] { Rented("lapidaire", 20, 5) }, bag: bag));
        StallGrandOrder o = w.GrandOrder!;
        StallGrandPart rings = o.Part("lapidaire")!, cake = o.Part("boulangerie")!;
        Assert.Equal((2, 1, 0), (w.GrandPiecesAt(rings), w.GrandPiecesAt(cake), w.GrandPiecesAt(o.Part("menuiserie")!)));
        Assert.Equal(StallRefusal.None, w.DeliverGrandPart("lapidaire", out long gold));
        Assert.Equal((rings.Reward, 100 + rings.Reward, 35), (gold, w.Money, w.StallsState.Of("lapidaire")!.Reputation));
        Assert.True(w.GrandDelivered(rings) && w.GrandByHand(rings));
        // Échoppe jamais louée : payée aussi, sans réputation de métier ; elle n'est pas louée pour autant.
        Assert.Equal(StallRefusal.None, w.DeliverGrandPart("boulangerie", out _));
        Assert.Null(w.StallsState.Of("boulangerie"));
        Assert.Equal((0, 0), (w.Inventory.Count("item.alliance_au_cristal"), w.Inventory.Count("item.piece_montee")));
        // Une seule fois, relue comme en jeu.
        string before = State(w);
        Assert.Equal(StallRefusal.AlreadyThere, w.DeliverGrandPart("boulangerie", out gold));
        Assert.Equal((0, StallRefusal.AlreadyThere, before), (gold, w.BuyGrandPart("lapidaire", out _), State(w)));
        SaveLoadResult read = SaveJsonReader.Read(before);
        Assert.True(read.IsValid, read.Report.ToString());
        WorldSession again = AtProvost(20, read.Save!.Character!);
        Assert.True(again.GrandByHand(cake));
        Assert.Equal(StallRefusal.AlreadyThere, again.DeliverGrandPart("boulangerie", out _));
    }

    [Fact]
    public void Par_l_artisan_prix_d_etal_sans_recompense_et_refus_sans_effet()
    {
        StallGrandPart benches = Grand.Value.GrandOrders[0].Part("menuiserie")!;
        WorldSession w = AtProvost(20, Hero(20, benches.Price, made: false, bag: new[] { ("item.meuble_banc", 2), ("item.fer_a_cheval", 2) }));
        // Des pièces achetées ou trouvées ne sont pas de ta main.
        string before = State(w);
        Assert.Equal((0, StallRefusal.Missing), (w.GrandPiecesAt(benches), w.DeliverGrandPart("menuiserie", out _)));
        Assert.Equal(StallRefusal.Missing, w.DeliverGrandPart("forge_armurerie", out _));
        Assert.Equal(StallRefusal.Unknown, w.BuyGrandPart("inconnue", out _));
        Assert.Equal(before, State(w));
        Assert.Equal(StallRefusal.None, w.BuyGrandPart("menuiserie", out long paid));
        Assert.Equal((benches.Price, 0L, 2), (paid, w.Money, w.Inventory.Count("item.meuble_banc")));
        Assert.True(w.GrandDelivered(benches));
        Assert.False(w.GrandByHand(benches));
        before = State(w);
        Assert.Equal((StallRefusal.NotEnoughMoney, before), (w.BuyGrandPart("boulangerie", out paid), State(w)));
        Assert.Equal(0, paid);
        // Bourse pleine : rien ne part.
        WorldSession rich = AtProvost(20, Hero(20, Coins.Max, bag: new[] { ("item.piece_montee", 1) }));
        before = State(rich);
        Assert.Equal((StallRefusal.PurseFull, before), (rich.DeliverGrandPart("boulangerie", out _), State(rich)));
        // Loin du prévôt et de l'étal : refusé ; à l'étal de l'échoppe : possible, pour elle seule.
        WorldSession away = Play(-18, -12, 20, 9 * 60, Hero(20, 10_000));
        Assert.Equal(StallRefusal.TooFar, away.BuyGrandPart("boulangerie", out _));
        ArtisanStall s = Def("lapidaire");
        WorldSession stall = Play(s.At.X.Raw / 1e4 - 1.5 * s.Facing.X.Raw / 1e4, s.At.Z.Raw / 1e4 - 1.5 * s.Facing.Z.Raw / 1e4, 20, 9 * 60, Hero(20, 10_000));
        Assert.Equal(StallRefusal.None, stall.BuyGrandPart("lapidaire", out _));
    }

    [Fact]
    public void Le_village_complete_apres_deux_jours_ou_que_soit_le_joueur()
    {
        SavedCharacter hero = Hero(20, 0, facts: new[] { Fact("boulangerie"), Hand("boulangerie") });
        foreach (long day in new long[] { 20, 21 })
        {
            WorldSession early = Play(-18, -12, day, 23 * 60, hero);
            Assert.False(early.Narrative!.Knows(Fact("lapidaire")) || early.Narrative.Knows(Village));
        }
        foreach (long day in new long[] { 22, 60 })   // absent longtemps : pareil au retour
        {
            WorldSession w = Play(-18, -12, day, 1, hero);
            foreach (var p in Parts)
            {
                Assert.Equal(p.Needed, w.Narrative!.Knows(Fact(p.Stall)));
                Assert.Equal(p.Stall == "boulangerie", w.Narrative.Knows(Hand(p.Stall)));
            }
            Assert.True(w.Narrative!.Knows(Village));
            StallNotice n = Assert.Single(w.DrainStallNotices(), x => x.Kind == StallNoticeKind.VillageBrought);
            Assert.Equal(("essai", 2), (n.Order, n.Count));
            w.Step();
            Assert.Empty(w.DrainStallNotices());
            // Celles qui embellissent restent possibles, et le jour ne coûte rien.
            WorldSession later = AtProvost(day, w.Save().Character!);
            Assert.Equal(StallRefusal.AlreadyThere, later.BuyGrandPart("lapidaire", out _));
            Assert.Equal(StallRefusal.NotEnoughMoney, later.BuyGrandPart("comptoir", out _));
        }
        // Rien ne manque : le village n'a rien à apporter.
        WorldSession full = Play(-18, -12, 30, 60, Hero(20, 0, facts: Parts.Where(p => p.Needed).Select(p => Fact(p.Stall))));
        Assert.False(full.Narrative!.Knows(Village));
        // Jour jamais retenu (sauvegarde retouchée) : rien ne bloque, tout de suite.
        SavedCharacter bare = EchoppesTestData.Hero(0).WithStory(new SavedStory(new[] { Open }));
        Assert.True(Play(-18, -12, 5, 60, bare).Narrative!.Knows(Fact("menuiserie")));
    }

    /// <summary>Quel que soit l'ordre, chaque part arrive une seule fois ; acheter pour redonner ne rapporte jamais ; aucune partie ne reste bloquée.</summary>
    [Fact]
    public void Propriete_ordres_au_hasard_jamais_deux_fois_jamais_bloquee()
    {
        var random = new Random(3253);
        for (int run = 0; run < 12; run++)
        {
            (string, int)[] bag = Parts.Where(_ => random.Next(2) == 0).Select(p => (p.Item, p.Count)).ToArray();
            SavedStall[] rented = Parts.Where(_ => random.Next(2) == 0).Select(p => Rented(p.Stall, 20)).ToArray();
            WorldSession w = AtProvost(20, Hero(20, random.Next(3) * 1000, rented, bag: bag));
            StallGrandOrder o = w.GrandOrder!;
            long money = w.Money;
            var done = new HashSet<string>();
            for (int step = 0; step < 25; step++)
            {
                StallGrandPart p = o.Parts[random.Next(o.Parts.Count)];
                bool hand = random.Next(2) == 0;
                string before = State(w);
                StallRefusal r = hand ? w.DeliverGrandPart(p.Stall, out long copper) : w.BuyGrandPart(p.Stall, out copper);
                if (r != StallRefusal.None) { Assert.Equal(before, State(w)); continue; }
                Assert.True(done.Add(p.Stall));
                Assert.Equal(hand, w.GrandByHand(p));
                Assert.Equal(hand ? p.Reward : p.Price, copper);
                money += hand ? p.Reward : -p.Price;
                Assert.Equal(money, w.Money);
            }
            WorldSession later = Play(-18, -12, 22, 60, w.Save().Character!);
            Assert.All(o.Parts.Where(p => p.Needed), p => Assert.True(later.GrandDelivered(p)));
        }
    }

    // ---- À l'écran ----------------------------------------------------------------------------------------------------------------

    /// <summary>La partie d'essai du prévôt (sept échoppes louées, une commande croisée en cours), la grande commande ouverte, avec ses données.</summary>
    private static AdventureSession OnScreen(string place, int agreedBefore = 0)
    {
        string data = ScenarioTestData.CopyData((file, text) =>
        {
            if (file != "world/story.json" && file != "world/stalls.json") return text;
            JsonObject root = JsonNode.Parse(text)!.AsObject();
            if (file == "world/story.json") V3252TestData.AddWedding(root);
            else AddGrand(root);
            return root.ToJsonString();
        });
        string scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
        JsonObject save = JsonNode.Parse(EssaiSave.Build(ScenarioTestData.DataDirectory, scenarios, place).Text)!.AsObject();
        JsonObject story = save["data"]!["character"]!["story"]!.AsObject();
        story["facts"] = new JsonArray(story["facts"]!.AsArray().Select(f => (string)f!).Append(Open).OrderBy(f => f, StringComparer.Ordinal).Select(f => (JsonNode)f).ToArray());
        long day = new WorldClock(50).At((long)save["data"]!["worldTick"]!).Day;
        story["festivals"] = new JsonObject { [V3252TestData.Accord] = day - agreedBefore };
        string path = Path.Combine(data, "partie.json");
        File.WriteAllText(path, save.ToJsonString());
        SaveLoadResult read = SaveJsonReader.ReadFile(path);
        Assert.True(read.IsValid, read.Report.ToString());
        AdventureSession a = AdventureSession.Load(data, scenarios, path);
        a.Advance(0.1);
        return a;
    }

    [Fact]
    public void Chez_le_prevot_six_reponses_au_plus_et_les_sept_parts_se_remettent()
    {
        AdventureSession a = OnScreen(EssaiSave.CrossPlace);
        Assert.NotNull(a.World.CrossOrder);
        Assert.True(a.Interact());
        void Pick(string label)
        {
            int i = a.DialogueAnswers.ToList().FindIndex(x => x.StartsWith(label, StringComparison.Ordinal));
            Assert.True(i >= 0, label + " : " + string.Join(" | ", a.DialogueAnswers));
            Assert.Equal(DialogueRefusal.None, a.Choose(i));
            Assert.InRange(a.DialogueAnswers.Count, 2, AdventureSession.MaxProvostAnswers);
            Assert.Equal("Au revoir, maître Eudes.", a.DialogueAnswers[^1]);
        }
        Assert.InRange(a.DialogueAnswers.Count, 2, AdventureSession.MaxProvostAnswers);
        Assert.Contains(a.DialogueAnswers, x => x.EndsWith(" : 0 pièces sur 7…", StringComparison.Ordinal));
        Assert.Contains(a.DialogueAnswers, x => x.StartsWith("[Commande croisée] Livrer", StringComparison.Ordinal));   // celle en cours se livre toujours
        Pick("[Grande commande] Les fiancés");
        Pick("La suite…");
        Pick("Revenir");
        Pick("[Grande commande] Les fiancés");
        // La partie d'essai porte deux alliances et une pièce montée de ta main : données ; le reste, à l'artisan.
        for (int k = 0; k < 7; k++)
        {
            if (!a.DialogueAnswers.Any(x => x.StartsWith("[Grande commande] ", StringComparison.Ordinal))) Pick("La suite…");
            Pick("[Grande commande] ");
        }
        StallGrandOrder o = a.World.GrandOrder!;
        Assert.All(o.Parts, p => Assert.True(a.World.GrandDelivered(p)));
        Assert.True(a.World.GrandByHand(o.Part("lapidaire")!));
        Assert.DoesNotContain(a.DialogueAnswers, x => x.StartsWith("[Grande commande]", StringComparison.Ordinal));
        a.Save();
        Assert.Contains(Hand("lapidaire"), SaveJsonReader.ReadFile(a.SavePath).Save!.Character!.Story.Facts);
        Assert.DoesNotContain(a.DrainMessages(), m => m.Contains("text.", StringComparison.Ordinal));
    }

    [Fact]
    public void Dans_la_fenetre_de_l_etal_puis_le_village_l_annonce()
    {
        AdventureSession a = OnScreen(EssaiSave.OreStallPlace);
        Assert.True(a.Interact());
        Assert.Equal("comptoir", a.StallOpen);
        Assert.Contains("Lingot de cuivre ×1, pour embellir", a.StallGrandText!, StringComparison.Ordinal);
        Assert.NotEmpty(a.StallGrandButton);
        Assert.True(a.GiveStallGrandPart());
        Assert.Null(a.StallGrandText);
        Assert.Equal(string.Empty, a.StallGrandButton);
        Assert.False(a.GiveStallGrandPart());
        AdventureSession late = OnScreen(EssaiSave.OreStallPlace, 2);
        late.Advance(0.2);
        Assert.Contains(late.DrainMessages(), m => m.StartsWith("Le village a apporté ce qui manquait", StringComparison.Ordinal));
    }
}
