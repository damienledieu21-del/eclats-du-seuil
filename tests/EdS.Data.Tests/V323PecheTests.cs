using System.Text.Json.Nodes;
using EdS.Data.Fishing;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Seasons;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23 (pêche à l'écran) : pêche en schéma 2 : poste sur la glace du lac (« passage », pêche sous la glace seulement glace praticable),
/// concours de pêche du lac (prises au concours, rivaux tirés par la clé du concours, prix donné une fois par le juge, tout ou rien) ;
/// carnet et invites pour Unity (<see cref="AdventureSession.FishingNotes"/>), règles d'affichage de la canne et du bouchon
/// (<see cref="FishingLook"/>).
/// </summary>
[Trait("Category", "World")]
public class V323PecheTests
{
    private static TextCatalog Texts => StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;
    private static readonly Lazy<ItemCatalog> Items = new(() => ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!);

    private static FishingLoadResult Load(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(FishingJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate?.Invoke(root);
        return FishingJsonReader.Read(root.ToJsonString(), Texts, Zone(), Items.Value);
    }

    private static JsonObject D(JsonObject root) => root["data"]!.AsObject();

    /// <summary>Le gué du moulin posé au point sûr du village (où entre le personnage), poste du concours ; le juge tout près.</summary>
    private static readonly Lazy<FishingBook> AtVillage = new(() => Load(root =>
    {
        D(root)["spots"]![2]!["position"] = new JsonArray(-18, -12);
        D(root)["contest"]!["spots"] = new JsonArray("ponton_ouest", "gue_du_moulin");
        D(root)["contest"]!["judge"] = new JsonArray(-16, -12);
    }).Book!);

    /// <summary>Tick du monde au jour <paramref name="day"/>, à <paramref name="minute"/> (horloge du monde par défaut, 8 h au tick 0).</summary>
    private static long TickAt(long day, int minute) => WorldEventSchedule.TickAt(new WorldClock(50), day * 1440 + minute);

    private static WorldSession Open(long tick, FishingBook? book = null, ItemStack[]? bag = null)
    {
        ZoneDefinition zone = Zone();
        var hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithItems(bag ?? new[] { new ItemStack("item.ver_de_terre", 40) },
            new Dictionary<string, string>());
        var w = new WorldSession(new WorldSave("zone.vallons", tick, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression,
            ItemsCatalog, Book(zone));
        w.UseFishing(book ?? AtVillage.Value);
        w.Step();
        return w;
    }

    private static void Wait(WorldSession w, long tick)
    {
        while (w.Zone.WorldTick < tick) w.Step();
    }

    /// <summary>Lance au gué (posé au village) et ferre à la touche : la prise et sa taille.</summary>
    private static FishingCatch Catch(WorldSession w)
    {
        Assert.Equal(FishingRefusal.None, w.Cast("gue_du_moulin"));
        Wait(w, w.BiteTick!.Value);
        Assert.True(w.IsBiting);
        Assert.Equal(FishingRefusal.None, w.Strike(out FishingOutcome outcome, out FishingCatch? caught));
        Assert.Equal(FishingOutcome.Caught, outcome);
        return caught!;
    }

    [Fact]
    public void Donnees_en_schema_2_la_glace_et_le_concours()
    {
        FishingLoadResult r = Load();
        Assert.True(r.IsValid, r.Report.ToString());
        FishingBook b = r.Book!;
        Assert.Equal((2, 2, "0.5.0-provisoire"), (b.SchemaVersion, FishingValidator.CurrentSchemaVersion, b.ContentVersion));   // V3.23.5 : fenêtre de 2,5 s (décision de Damien du 14 décembre 2026)   // V3.23.27 : rive des saules dormants
        FishingSpot ice = b.Spot("trou_dans_la_glace")!;
        Assert.Equal("glace_du_lac", ice.Passage);
        Assert.Contains("item.lotte", ice.Fish);
        Assert.Contains("item.omble_chevalier", ice.Fish);
        Assert.All(b.Spots.Where(s => s.Id != ice.Id), s => Assert.Null(s.Passage));
        FishingContest c = b.Contest!;
        Assert.Equal(("concours_du_lac", 7, 6, 360, 600), (c.Id, c.EveryDays, c.Day, c.FromMinute, c.ToMinute));
        Assert.Equal(new[] { "ponton_ouest", "rive_est" }, c.Spots);
        Assert.Equal(4, c.Rivals.Count);
        Assert.Equal(new long[] { 200, 100, 50 }, c.Prizes.Select(p => p.Money));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "fishing.schema.json"))
            .IsValid(System.Text.Json.JsonDocument.Parse(File.ReadAllText(FishingJsonReader.PathIn(DataDirectory))).RootElement));
        // Les deux poissons de la glace ont leur valeur chez les marchands et leur nom au catalogue.
        Assert.Equal("Lotte du lac", Items.Value.Item("item.lotte").Name);
        Assert.Equal("Omble chevalier", Items.Value.Item("item.omble_chevalier").Name);
    }

    [Fact]
    public void Donnees_invalides_refusees_avec_leur_chemin()
    {
        string First(Action<JsonObject> m) { FishingLoadResult r = Load(m); Assert.False(r.IsValid); return r.Report.Errors[0].Path; }
        // Un poste de passage hors de son obstacle, un passage inconnu, un poste sur la glace sans passage.
        Assert.Equal("$.data.spots[3].position", First(root => D(root)["spots"]![3]!["position"] = new JsonArray(-9, -54)));
        Assert.Equal("$.data.spots[3].passage", First(root => D(root)["spots"]![3]!["passage"] = "pont_des_fees"));
        Assert.Equal("$.data.spots[3].position", First(root => D(root)["spots"]![3]!.AsObject().Remove("passage")));
        // Le concours : jour hors de la période, fin avant le début, poste inconnu ou de la glace, juge dans l'eau, prix vide, rival à l'envers.
        Assert.Equal("$.data.contest.day", First(root => D(root)["contest"]!["day"] = 7));
        Assert.Equal("$.data.contest.toMinute", First(root => D(root)["contest"]!["toMinute"] = 300));
        // Revue Codex de la PR #369 : une fin à minuit (1440) ne laisse aucune minute pour réclamer le prix le même jour : refusée.
        Assert.Equal("$.data.contest.toMinute", First(root => D(root)["contest"]!["toMinute"] = 1440));
        Assert.Equal("$.data.contest.spots[0]", First(root => D(root)["contest"]!["spots"]![0] = "mare"));
        Assert.Equal("$.data.contest.spots[0]", First(root => D(root)["contest"]!["spots"]![0] = "trou_dans_la_glace"));
        Assert.Equal("$.data.contest.judge", First(root => D(root)["contest"]!["judge"] = new JsonArray(5, -44)));
        Assert.Equal("$.data.contest.prizes[0]", First(root => D(root)["contest"]!["prizes"]![0] = new JsonObject()));
        Assert.Equal("$.data.contest.rivals[0].maxCm", First(root => D(root)["contest"]!["rivals"]![0]!["maxCm"] = 1));
        Assert.Equal("$.data.contest.prizes[0].items[0].item", First(root => D(root)["contest"]!["prizes"]![0]!["items"]![0]!["item"] = "item.licorne"));
        // En version 1 : ni passage ni concours.
        Assert.Equal("$.data.spots[3].passage", First(root => { root["schemaVersion"] = 1; D(root).Remove("contest"); }));
        Assert.Equal("$.data.contest", First(root => { root["schemaVersion"] = 1; D(root)["spots"]!.AsArray().RemoveAt(3); }));
        FishingLoadResult v1 = Load(root =>
        {
            root["schemaVersion"] = 1;
            D(root)["spots"]!.AsArray().RemoveAt(3);
            D(root).Remove("contest");
        });
        Assert.True(v1.IsValid, v1.Report.ToString());
        Assert.Null(v1.Book!.Contest);
    }

    [Fact]
    public void Sous_la_glace_seulement_glace_praticable()
    {
        WorldSession w = Open(0, Load().Book!);
        FishingSpot ice = w.FishingBook!.Spot("trou_dans_la_glace")!;
        // Sans contenu saisonnier ni date : la glace est fermée (option prudente) ; le lancer est refusé sans rien changer.
        Assert.False(w.SpotOpen(ice));
        Assert.Equal(FishingRefusal.Closed, w.Cast(ice.Id));
        Assert.Equal(40, w.Inventory.Count("item.ver_de_terre"));
        Assert.True(w.SpotOpen(w.FishingBook.Spot("ponton_ouest")!));
        w.UseSeasons(SeasonJsonReader.ReadFile(SeasonJsonReader.PathIn(DataDirectory), Zone()).Book!);
        w.SetCivilTime(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        w.Step();
        Assert.True(w.SpotOpen(ice));
        Assert.Equal(FishingRefusal.NotHere, w.Cast(ice.Id));   // ouverte, mais le héros est au village
        w.SetCivilTime(new DateTimeOffset(2027, 7, 10, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        w.Step();
        Assert.False(w.SpotOpen(ice));
        Assert.Null(w.FishingSpotNear(ice.Position));   // un poste fermé n'est jamais « à portée »
    }

    [Fact]
    public void Concours_la_plus_belle_prise_le_classement_et_le_prix_une_seule_fois()
    {
        // Jour de concours (6), à 9 h 58 : une prise compte, puis le concours finit à 10 h.
        WorldSession w = Open(TickAt(6, 9 * 60 + 58));
        FishingContestView before = w.FishingContestNow!;
        Assert.True(before.Today && before.Open && !before.Over);
        Assert.Equal(6, before.NextDay);
        Assert.Equal(ContestRefusal.NotOver, w.ClaimContest(out _));
        FishingCatch first = Catch(w);
        int best = w.FishingContestNow!.BestCm;
        Assert.Equal(first.Cm, best);
        SavedEvent line = w.Character.Events.Single(e => e.Id == "zone.vallons/fishing.concours_du_lac");
        Assert.Equal((6L, (long)best, EventOutcome.None), (line.Last, line.Won, line.Outcome));
        Wait(w, TickAt(6, 10 * 60) + 1);
        FishingContestView over = w.FishingContestNow!;
        Assert.True(over.Over && !over.Open && !over.Claimed);
        Assert.Equal(5, over.Standings.Count);
        Assert.Equal(over.Standings.OrderByDescending(s => s.Cm).Select(s => s.Cm), over.Standings.Select(s => s.Cm));
        Assert.Equal(over.Standings.TakeWhile(s => !s.IsPlayer).Count() + 1, over.Rank);
        // Une prise après la fin ne compte plus.
        Catch(w);
        Assert.Equal(best, w.FishingContestNow!.BestCm);
        // Le classement des rivaux est le même à chaque lecture (tiré par la clé du concours).
        Assert.Equal(over.Standings.Select(s => (s.Name, s.Cm)), w.FishingContestNow.Standings.Select(s => (s.Name, s.Cm)));
        long money = w.Money;
        int flies = w.Inventory.Count("item.mouche_de_mai"), worms = w.Inventory.Count("item.ver_de_terre");
        Assert.Equal(ContestRefusal.None, w.ClaimContest(out FishingContestView? after));
        Assert.True(after!.Claimed);
        FishingPrize? prize = over.Prize;
        Assert.Equal(money + (prize?.Money ?? 0), w.Money);
        int flyPrize = prize?.Items.Where(i => i.Key == "item.mouche_de_mai").Sum(i => i.Value) ?? 0;
        int wormPrize = prize?.Items.Where(i => i.Key == "item.ver_de_terre").Sum(i => i.Value) ?? 0;
        Assert.Equal((flies + flyPrize, worms + wormPrize), (w.Inventory.Count("item.mouche_de_mai"), w.Inventory.Count("item.ver_de_terre")));
        Assert.Equal(ContestRefusal.AlreadyClaimed, w.ClaimContest(out _));
        Assert.Equal(money + (prize?.Money ?? 0), w.Money);
        // Gardé par la sauvegarde (registre des événements), sans changer de format.
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!;
        Assert.Equal(EventOutcome.Won, saved.Character!.Events.Single(e => e.Id == "zone.vallons/fishing.concours_du_lac").Outcome);
    }

    [Fact]
    public void Concours_sans_prise_hors_du_jour_et_loin_du_juge()
    {
        WorldSession none = Open(TickAt(6, 10 * 60) + 1);
        Assert.Equal(ContestRefusal.NoCatch, none.ClaimContest(out _));
        WorldSession other = Open(TickAt(5, 60));
        Assert.False(other.FishingContestNow!.Today);
        Assert.Equal(6, other.FishingContestNow.NextDay);
        Assert.Equal(ContestRefusal.NoContest, other.ClaimContest(out _));
        WorldSession far = Open(TickAt(6, 9 * 60 + 58), Load(root => D(root)["spots"]![0]!["position"] = new JsonArray(-18, -12)).Book!);
        Assert.Equal(FishingRefusal.None, far.Cast("ponton_ouest"));
        Wait(far, far.BiteTick!.Value);
        Assert.Equal(FishingRefusal.None, far.Strike(out _, out _));
        Wait(far, TickAt(6, 10 * 60) + 1);
        Assert.True(far.FishingContestNow!.BestCm > 0);
        Assert.False(far.NearContestJudge);   // le juge du lac est loin du village
        Assert.Equal(ContestRefusal.NotHere, far.ClaimContest(out _));
    }

    [Fact]
    public void Prix_tout_ou_rien_sac_plein()
    {
        // Sac rempli d'objets distincts : le prix (des appâts) ne rentre pas, rien n'est donné, il reste à prendre.
        WorldSession w = Open(TickAt(6, 9 * 60 + 58));
        Catch(w);
        Wait(w, TickAt(6, 10 * 60) + 1);
        if (w.FishingContestNow!.Prize is null || w.FishingContestNow.Prize.Items.Count == 0) return;   // sans objet au prix, rien à vérifier
        string[] fill = ItemsCatalog.Items.Where(i => i.Id != "item.ver_de_terre" && i.Id != "item.mouche_de_mai").Select(i => i.Id).ToArray();
        foreach (string id in fill) { if (w.Inventory.Add(id, 1) != InventoryRefusal.None) break; }
        long money = w.Money;
        ContestRefusal r = w.ClaimContest(out _);
        if (r == ContestRefusal.Full)
        {
            Assert.Equal(money, w.Money);
            Assert.False(w.FishingContestNow!.Claimed);
        }
        else Assert.Equal(ContestRefusal.None, r);   // une pile d'appâts déjà là a reçu le prix
    }

    /// <summary>
    /// Revue Codex de la PR #369 (P1) : un prix de deux objets dont le second ne rentre pas ne change rien au sac, même avec des piles
    /// partielles (avant : le premier remplissait une pile, puis son retrait vidait la dernière, et une place se libérait).
    /// </summary>
    [Fact]
    public void Prix_refuse_sac_inchange_avec_des_piles_partielles()
    {
        FishingBook book = Load(root =>
        {
            D(root)["spots"]![2]!["position"] = new JsonArray(-18, -12);
            D(root)["contest"]!["spots"] = new JsonArray("ponton_ouest", "gue_du_moulin");
            D(root)["contest"]!["judge"] = new JsonArray(-16, -12);
            foreach (JsonNode? rival in D(root)["contest"]!["rivals"]!.AsArray())
            {
                rival!["minCm"] = 1;
                rival["maxCm"] = 1;
            }
            foreach (JsonNode? prize in D(root)["contest"]!["prizes"]!.AsArray())
                prize!["items"] = new JsonArray(new JsonObject { ["item"] = "item.ver_de_terre", ["count"] = 1 },
                    new JsonObject { ["item"] = "item.mouche_de_mai", ["count"] = 1 });
        }).Book!;
        WorldSession w = Open(TickAt(6, 9 * 60 + 58), book, new[] { new ItemStack("item.ver_de_terre", 49), new ItemStack("item.ver_de_terre", 2) });
        Catch(w);   // l'appât vient de la dernière pile : 49 et 1
        Wait(w, TickAt(6, 10 * 60) + 1);
        Assert.Equal(1, w.FishingContestNow!.Rank);
        foreach (var item in ItemsCatalog.Items.Where(i => i.Id != "item.ver_de_terre" && i.Id != "item.mouche_de_mai"))
            if (w.Inventory.Add(item.Id, 1) != InventoryRefusal.None) break;
        var before = w.Inventory.SaveInto(w.Character).Inventory.Select(st => (st.Item, st.Count)).ToList();
        Assert.Contains(("item.ver_de_terre", 49), before);
        Assert.Contains(("item.ver_de_terre", 1), before);
        long money = w.Money;
        Assert.Equal(ContestRefusal.Full, w.ClaimContest(out _));
        Assert.Equal(before, w.Inventory.SaveInto(w.Character).Inventory.Select(st => (st.Item, st.Count)).ToList());
        Assert.Equal(money, w.Money);
        Assert.False(w.FishingContestNow!.Claimed);
    }

    /// <summary>
    /// Revue Codex de la PR #369 (P2) : les trous dans la glace se montrent selon l'état de leur objet (créé actif, caché à la sortie de la
    /// zone), jamais selon un cache à part qui pouvait se désaccorder.
    /// </summary>
    [Fact]
    public void Trous_dans_la_glace_suivent_l_etat_de_leur_objet()
    {
        string view = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "FishingView.cs"));
        Assert.DoesNotContain("_holesShown", view, StringComparison.Ordinal);
        Assert.Contains("_holes.activeSelf != open", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Affichage_de_la_canne_et_du_bouchon()
    {
        (double x, double z) = FishingLook.BobberPoint(10, 20, 0, 2);
        Assert.Equal((10.0, 26.0), (x, z));
        Assert.Equal((10.0, 26.0), FishingLook.BobberPoint(10, 20, 0, 0) is var d ? (d.X, d.Z) : default);
        Assert.Equal(0, FishingLook.CastProgress(-1));
        Assert.Equal(1, FishingLook.CastProgress(5));
        Assert.Equal(0.5, FishingLook.CastProgress(FishingLook.CastSeconds / 2), 6);
        Assert.Equal(FishingLook.CastArc, FishingLook.ArcHeight(0.5), 6);
        Assert.Equal(0, FishingLook.ArcHeight(0));
        Assert.Equal(0, FishingLook.ArcHeight(1));
        for (double t = 0; t < 10; t += 0.05)
        {
            Assert.InRange(FishingLook.BobberDrop(FishingLineState.Waiting, t), -0.06, 0.02);
            Assert.InRange(FishingLook.BobberDrop(FishingLineState.Biting, t), -FishingLook.BiteDip - 0.031, -FishingLook.BiteDip + 0.031);
            Assert.InRange(FishingLook.RodPitch(FishingLineState.Waiting, 1, t), 28, 32);
        }
        Assert.Equal(0, FishingLook.BobberDrop(FishingLineState.Missed, 3));
        Assert.True(FishingLook.LineSag(FishingLineState.Biting, 1) < FishingLook.LineSag(FishingLineState.Waiting, 1));
        Assert.Equal(0, FishingLook.LineDrop(0, 0.3));
        Assert.Equal(0, FishingLook.LineDrop(1, 0.3));
        Assert.Equal(-0.3, FishingLook.LineDrop(0.5, 0.3), 6);
    }
}
