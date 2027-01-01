using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Validation;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using Xunit.Abstractions;
using static EdS.Data.Tests.EchoppesTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.30.0 (clients de l'étal qui négocient, décision de Damien du 1er janvier 2027 : jusqu'à 15 % de moins, jusqu'à 10 % de plus, plafond du jour
/// inchangé) : bloc « clients » de <c>stalls.json</c> version 6, souvenirs des habitués (sauvegarde v49), règles pures, commande du moteur et ses refus
/// atomiques, équilibre (ignorer : comme avant ; marchander parfaitement : jamais plus que le plafond), et l'affichage portable.
/// </summary>
[Trait("Category", "World")]
public class V330ClientsTests
{
    private readonly ITestOutputHelper _output;

    public V330ClientsTests(ITestOutputHelper output) => _output = output;

    private static StallClientBook Clients => Book.Value.Clients!;

    /// <summary>Le catalogue livré, sans les clients qui négocient (version 5) : le jeu d'avant.</summary>
    private static readonly Lazy<StallsBook> Before = new(() =>
    {
        StallsLoadResult r = Read(root =>
        {
            V3246EchoppesTests.WithoutClients(root);
            root["schemaVersion"] = 5;
        });
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static IEnumerable<SavedStallSlot> Full(ArtisanStall def, ItemQuality quality = ItemQuality.Normal) =>
        def.Goods.Select(g => new SavedStallSlot(g.Item, quality, quality == ItemQuality.Masterwork, 60));

    private static WorldSession Day(ArtisanStall def, long day, int reputation = 0, IEnumerable<SavedRegular>? regulars = null, bool before = false,
        ItemQuality quality = ItemQuality.Normal, bool light = false)
    {
        IEnumerable<SavedStallSlot> slots = light ? def.Goods.OrderBy(g => g.Price).Take(3).Select(g => new SavedStallSlot(g.Item, quality, false, 3)) : Full(def, quality);
        var stall = new SavedStall(def.Id, reputation, slots, day, 0, 0, 0, 0, false, regulars: regulars);
        WorldSession w = AtStall(def.Id, day, def.Open, WithStalls(Hero(1000), Array.Empty<(string, int)>(), stall));
        if (before) w.UseStalls(Before.Value);
        return w;
    }

    private static SavedStall State(WorldSession w, string stall) => w.StallsState.Of(stall)!;

    /// <summary>Hèle les clients du jour jusqu'à la première scène qui convient ; les autres sont servis au prix affiché.</summary>
    private static (WorldSession World, StallScene Scene) Scene(Func<StallScene, bool> wanted, int reputation = 0, IEnumerable<SavedRegular>? regulars = null,
        ItemQuality quality = ItemQuality.Normal)
    {
        foreach (ArtisanStall def in Book.Value.Stalls)
            for (long day = 1; day < 120; day++)
            {
                IReadOnlyList<StallVisitor> visitors = StallHaggleRules.Visitors(Clients, def, def.Zone, day, StallRules.Customers(def, def.Zone, day, "spring", false, false, WeatherMood.Fair));
                if (!visitors.Any(v => v.Haggles)) continue;
                WorldSession w = Day(def, day, reputation, regulars, quality: quality);
                while (w.CallCustomer(def.Id, out _) == StallRefusal.None)
                    if (w.StallHaggle is StallScene s && wanted(s)) return (w, s);
            }
        throw new InvalidOperationException("Aucune scène de ce genre.");
    }

    // --- Formats ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Catalogue_version_6_et_versions_d_avant()
    {
        Assert.Equal((6, 6, 15, 10), (StallsValidator.CurrentSchemaVersion, StallsValidator.ClientsSince, StallClientsValidator.MaxDiscountPercent, StallClientsValidator.MaxPremiumPercent));
        Assert.Equal((25, 30, 15, 10, 60, 18), (Clients.HagglePercent, Clients.Seconds, Clients.DiscountPercent, Clients.PremiumPercent, Clients.RegularPercent, Clients.Regulars.Count));
        Assert.Equal(8, Clients.Regulars.Select(r => r.Temper).Distinct().Count());
        Assert.Equal(Enum.GetNames<StallTemper>().Length, StallClientsValidator.Tempers.Count);
        Assert.Null(Before.Value.Clients);
        AssertError(r => r["schemaVersion"] = 5, "$.data.clients", ValidationCode.UnknownField);
        static JsonObject C(JsonObject r) => r["data"]!["clients"]!.AsObject();
        static JsonObject R0(JsonObject r) => C(r)["regulars"]![0]!.AsObject();
        AssertError(r => C(r)["discountPercent"] = 16, "$.data.clients.discountPercent", ValidationCode.OutOfRange);
        AssertError(r => C(r)["premiumPercent"] = 11, "$.data.clients.premiumPercent", ValidationCode.OutOfRange);
        AssertError(r => C(r)["hagglePercent"] = 51, "$.data.clients.hagglePercent", ValidationCode.OutOfRange);
        AssertError(r => C(r).Remove("seconds"), "$.data.clients.seconds", ValidationCode.MissingField);
        AssertError(r => C(r)["rabais"] = 1, "$.data.clients.rabais", ValidationCode.UnknownField);
        AssertError(r => R0(r)["id"] = "ligier", "$.data.clients.regulars[1].id", ValidationCode.DuplicateId);
        AssertError(r => R0(r)["temper"] = "grognon", "$.data.clients.regulars[0].temper", ValidationCode.UnknownReference);
        AssertError(r => R0(r)["look"] = "dragon", "$.data.clients.regulars[0].look", ValidationCode.UnknownReference);
        AssertError(r => R0(r)["look"] = "fillette", "$.data.clients.regulars[0].look", ValidationCode.InvalidValue);
        AssertError(r => R0(r)["name"] = "text.v330.habitue.personne", "$.data.clients.regulars[0].name", ValidationCode.UnknownReference);
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "stalls.schema.json"));
        Assert.True(schema.IsValid(JsonDocument.Parse(ShippedJson().ToJsonString()).RootElement));
    }

    [Fact]
    public void Sauvegarde_v49_aller_retour_et_v48_lue()
    {
        Assert.Equal((49, 49, 48), (SaveValidator.CurrentSchemaVersion, SaveValidator.RegularsSince, SaveValidator.CrossOrdersSince));
        var regulars = new[] { new SavedRegular("toinon", 12, "item.pain_de_campagne", StallDeal.Posted), new SavedRegular("ligier", 11, "item.miche_de_seigle", StallDeal.Less),
            new SavedRegular("landry", 9, "item.brioche_doree", StallDeal.Refused), new SavedRegular("quentin", 9, "item.brioche_doree", StallDeal.More) };
        SavedCharacter hero = WithStalls(Hero(5), Array.Empty<(string, int)>(), new SavedStall("boulangerie", 40, Array.Empty<SavedStallSlot>(), 12, 3, 2, 0, 30, true, regulars: regulars));
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
        Assert.Contains("\"regulars\": {\"landry\": {\"day\": 9, \"item\": \"item.brioche_doree\", \"deal\": \"refused\"}", text, StringComparison.Ordinal);
        Assert.Contains("\"toinon\": {\"day\": 12, \"item\": \"item.pain_de_campagne\"}", text, StringComparison.Ordinal);
        SaveLoadResult again = SaveJsonReader.Read(text);
        Assert.True(again.IsValid, again.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(again.Save!));
        Assert.Equal(StallDeal.Less, again.Save!.Character!.Stalls.Of("boulangerie")!.Regular("ligier")!.Deal);
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(text).RootElement));
        // Une version 48 sans souvenir est lue et mise à jour ; avec eux, elle est refusée au chemin.
        string Old(string t) => t.Replace("\"schemaVersion\": 49", "\"schemaVersion\": 48");
        Assert.Contains(SaveJsonReader.Read(Old(text)).Report.Errors, e => e.Path == "$.data.character.stalls.rented.boulangerie.regulars" && e.Code == ValidationCode.UnknownField);
        string bare = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey },
            WithStalls(Hero(5), Array.Empty<(string, int)>(), new SavedStall("boulangerie", 40, Array.Empty<SavedStallSlot>(), 12, 3, 2, 0, 30, true))));
        SaveLoadResult old = SaveJsonReader.Read(Old(bare));
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.Empty(old.Save!.Character!.Stalls.Of("boulangerie")!.Regulars);
        Assert.Equal(bare, SaveJsonReader.Write(old.Save));
        foreach ((string from, string to) in new[] { ("\"deal\": \"less\"", "\"deal\": \"posted\""), ("\"deal\": \"less\"", "\"deal\": \"volé\""), ("\"day\": 11, ", ""), ("\"day\": 11", "\"day\": -1"),
                     ("\"ligier\"", "\"Ligier !\""), ("\"item\": \"item.miche_de_seigle\"", "\"item\": \"miche\"") })
        {
            Assert.Contains(from, text, StringComparison.Ordinal);
            SaveLoadResult bad = SaveJsonReader.Read(text.Replace(from, to));
            Assert.False(bad.IsValid);
            Assert.All(bad.Report.Errors, e => Assert.StartsWith("$.data.character.stalls.rented.boulangerie.regulars.", e.Path, StringComparison.Ordinal));
        }
    }

    // --- Règles pures ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Caracteres_stables_et_marchandage_rare()
    {
        int all = 0, haggles = 0, known = 0;
        var tempers = new HashSet<StallTemper>();
        var of = new Dictionary<string, StallTemper>();
        foreach (ArtisanStall def in Book.Value.Stalls)
            for (long day = 0; day < 200; day++)
            {
                IReadOnlyList<StallCustomer> customers = StallRules.Customers(def, def.Zone, day, "summer", day % 7 == 0, false, WeatherMood.Fair);
                IReadOnlyList<StallVisitor> a = StallHaggleRules.Visitors(Clients, def, def.Zone, day, customers), b = StallHaggleRules.Visitors(Clients, def, def.Zone, day, customers);
                Assert.Equal(customers, a.Select(v => v.Customer));   // même heure, même envie qu'avant
                Assert.Equal(a.Select(v => (v.Regular?.Id, v.Temper, v.Haggles, v.Seed)), b.Select(v => (v.Regular?.Id, v.Temper, v.Haggles, v.Seed)));
                string[] regulars = a.Where(v => v.Regular != null).Select(v => v.Regular!.Id).ToArray();
                Assert.Equal(regulars.Length, regulars.Distinct().Count());   // une fois par jour et par étal
                foreach (StallVisitor v in a)
                {
                    all++;
                    if (v.Haggles) haggles++;
                    tempers.Add(v.Temper);
                    if (v.Regular is null) { Assert.NotEqual(StallTemper.Loyal, v.Temper); continue; }
                    known++;
                    Assert.Equal(StallHaggleRules.Favourite(def, v.Regular), v.Customer.Wish);   // il revient pour sa pièce
                    if (!of.TryAdd(v.Regular.Id, v.Temper)) Assert.Equal(of[v.Regular.Id], v.Temper);
                }
            }
        Assert.Equal(8, tempers.Count);
        Assert.Equal(18, of.Count);
        Assert.InRange(haggles * 100 / all, 22, 28);
        Assert.InRange(known * 100 / all, 25, 60);
    }

    [Fact]
    public void Prix_entiers_jamais_hors_des_bornes()
    {
        for (long posted = 1; posted <= 900; posted++)
        {
            Assert.Equal(posted, StallHaggleRules.At(posted, 100));
            for (int percent = 85; percent <= 110; percent++)
            {
                long price = StallHaggleRules.At(posted, percent);
                Assert.True(price >= 1 && price * 100 >= posted * 85 && price * 100 <= posted * 110, $"{posted} à {percent} %");
            }
        }
        int scenes = 0;
        foreach (StallTemper temper in Enum.GetValues<StallTemper>())
            foreach (ItemQuality quality in Enum.GetValues<ItemQuality>())
                foreach (long posted in new long[] { 1, 7, 14, 20, 38, 180, 680 })
                    foreach (long room in new[] { posted - 1, posted, posted + 3, 10_000 })
                        for (int roll = 0; roll < 100; roll += 9)
                            for (int mood = -2; mood <= 2; mood++)
                                foreach (SavedRegular? memory in new[] { null, new SavedRegular("x", 1, "item.pain", StallDeal.Less), new SavedRegular("x", 1, "item.pain", StallDeal.Refused) })
                                {
                                    var visitor = new StallVisitor(new StallCustomer(0, 600, "item.pain", 1, 0), null, temper, true, roll, mood, 1);
                                    var slot = new SavedStallSlot("item.pain", quality, quality == ItemQuality.Masterwork, 2);
                                    StallScene? s = StallHaggleRules.Open(Clients, visitor, slot, false, 1, posted, room, new StallCrowd(true, WeatherMood.Fair, 1), 2, memory);
                                    if (s is null) continue;
                                    scenes++;
                                    Assert.True(posted <= room && s.Offer != posted && s.Offer >= 1 && s.Offer * 100 >= posted * 85 && s.Offer * 100 <= posted * 110);
                                    Assert.True(s.MaxCounter <= room && s.MaxCounter * 100 <= posted * 110 && s.Reserve <= s.MaxCounter && s.Reserve >= s.Offer);
                                    for (long c = s.Offer + 1; c <= s.MaxCounter; c++)
                                    {
                                        StallReply r = StallHaggleRules.Reply(s, StallAnswer.Counter, c);
                                        if (r.Kind == StallReplyKind.Left) Assert.True(StallHaggleRules.CanLeave(temper) && memory?.Deal != StallDeal.Less);
                                        else Assert.InRange(r.Copper, s.Offer, c);
                                    }
                                }
        Assert.True(scenes > 5_000, scenes.ToString());
    }

    // --- En jeu -----------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Accepter_tenir_proposer_et_jamais_deux_fois()
    {
        (WorldSession w, StallScene s) = Scene(x => !x.Gift && x.Posted >= 40);
        long money = w.Money;
        SavedStall before = State(w, s.Stall);
        string frozen = Snapshot(w);
        // Refus : rien ne change, la scène reste.
        void Refused(StallRefusal expected, int ticket, StallAnswer answer, long counter = 0)
        {
            Assert.Equal(expected, w.AnswerStall(s.Stall, ticket, answer, counter, out StallNotice? none));
            Assert.Null(none);
            Assert.Same(s, w.StallHaggle);
            Assert.Equal((money, before.Served, before.Pieces, frozen), (w.Money, State(w, s.Stall).Served, State(w, s.Stall).Pieces, Snapshot(w)));
        }
        Refused(StallRefusal.NoHaggle, s.Ticket - 1, StallAnswer.Accept);
        Refused(StallRefusal.NoHaggle, s.Ticket, (StallAnswer)9);
        Refused(StallRefusal.BadPrice, s.Ticket, StallAnswer.Counter, s.Offer);
        Refused(StallRefusal.BadPrice, s.Ticket, StallAnswer.Counter, s.MaxCounter + 1);
        Refused(StallRefusal.BadPrice, s.Ticket, StallAnswer.Counter, long.MaxValue);
        Assert.Equal(StallRefusal.Unknown, w.AnswerStall("nulle_part", s.Ticket, StallAnswer.Accept, 0, out _));
        // Accepter : son prix, une vente en personne comme les autres ; la même réponse une seconde fois ne vend rien.
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out StallNotice? sold));
        SavedStall after = State(w, s.Stall);
        Assert.Equal((StallNoticeKind.Sale, s.Offer, s.Count), (sold!.Kind, sold.Copper, sold.Count));
        Assert.Equal((money + s.Offer, before.Served + 1, before.Pieces - s.Count, before.Earned + s.Offer, before.Reputation + 2 * s.Count),
            (w.Money, after.Served, after.Pieces, after.Earned, after.Reputation));
        Assert.Null(w.StallHaggle);
        frozen = Snapshot(w);
        Assert.Equal(StallRefusal.NoHaggle, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out _));
        Assert.Equal(frozen, Snapshot(w));

        // Tenir le prix, même devant qui rechigne : le prix affiché, comme sans rien répondre.
        (w, s) = Scene(x => !x.Gift && x.Reserve < x.Posted && StallHaggleRules.CanLeave(x.Visitor.Temper));
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Hold, 0, out sold));
        Assert.Equal((StallNoticeKind.Sale, s.Posted), (sold!.Kind, sold.Copper));
        // Un client content : plus que le prix affiché, jamais plus de 10 %.
        (w, s) = Scene(x => x.Gift && x.Posted >= 40);
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out sold));
        Assert.True(sold!.Copper > s.Posted && sold.Copper * 100 <= s.Posted * 110);
        // Trop demander à qui peut partir : il part, la pièce reste, rien d'autre n'est perdu.
        (w, s) = Scene(x => StallHaggleRules.Reply(x, StallAnswer.Counter, x.MaxCounter).Kind == StallReplyKind.Left);
        money = w.Money;
        before = State(w, s.Stall);
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Counter, s.MaxCounter, out StallNotice? left));
        after = State(w, s.Stall);
        Assert.Equal(StallNoticeKind.Left, left!.Kind);
        Assert.Equal((money, before.Served + 1, before.Pieces, before.Earned, before.Reputation), (w.Money, after.Served, after.Pieces, after.Earned, after.Reputation));
        // La poire en deux : une dernière offre, à accepter ou non, sans autre contre-offre.
        (w, s) = Scene(x => x.Posted >= 40 && StallHaggleRules.Reply(x, StallAnswer.Counter, x.Reserve + 1) is { Kind: StallReplyKind.LastOffer } && x.Reserve < x.MaxCounter);
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Counter, s.Reserve + 1, out _));
        StallScene last = w.StallHaggle!;
        Assert.True(last.Last && last.Offer > s.Offer && last.Offer <= s.Reserve + 1 && last.Ticket != s.Ticket);
        Assert.Equal(StallRefusal.NoHaggle, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out _));
        Assert.Equal(StallRefusal.BadPrice, w.AnswerStall(s.Stall, last.Ticket, StallAnswer.Counter, last.Offer + 1, out _));
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, last.Ticket, StallAnswer.Accept, 0, out sold));
        Assert.Equal(last.Offer, sold!.Copper);
    }

    [Fact]
    public void Sans_reponse_ou_en_s_eloignant_le_prix_affiche()
    {
        // Le client vient tout seul, à son heure ; le joueur ne fait rien : au bout de sa patience, le prix affiché.
        ArtisanStall def = Def("menuiserie");
        long day = 1;
        StallVisitor[] visitors;
        while (true)
        {
            WorldSession probe = Day(def, day);
            visitors = probe.StallVisitors(def).ToArray();
            int first = Array.FindIndex(visitors, v => v.Haggles && v.Temper == StallTemper.Stingy);
            if (first >= 0 && visitors[first].Customer.Minute > def.Open + 5 && visitors.Count(v => v.Customer.Minute == visitors[first].Customer.Minute) == 1) { visitors = visitors[..(first + 1)]; break; }
            day++;
        }
        StallVisitor him = visitors[^1];
        WorldSession At(int minute)
        {
            var stall = new SavedStall(def.Id, 0, Full(def), day, visitors.Length - 1, 0, 0, 0, false);
            return AtStall(def.Id, day, minute, WithStalls(Hero(100), Array.Empty<(string, int)>(), stall));
        }
        WorldSession w = At(him.Customer.Minute);
        StallScene scene = w.StallHaggle!;
        Assert.Same(him.Customer.Wish, scene.Visitor.Customer.Wish);
        Assert.Equal(scene.Tick + 30 * 20, scene.Until);
        // La sauvegarde écrit la vente au prix affiché ; la partie, elle, attend toujours la réponse.
        SavedCharacter written = w.Save().Character!;
        Assert.Equal((100 + scene.Posted, visitors.Length, scene.Posted), (written.Money, written.Stalls.Of(def.Id)!.Served, written.Stalls.Of(def.Id)!.Earned));
        Assert.Equal((100, visitors.Length - 1), (w.Money, State(w, def.Id).Served));
        Assert.Same(scene, w.StallHaggle);
        w.DrainStallNotices();
        for (int i = 0; i < 599; i++) w.Step();
        Assert.Same(scene, w.StallHaggle);
        w.Step();
        Assert.Null(w.StallHaggle);
        Assert.Equal(100 + scene.Posted, w.Money);
        StallNotice sale = Assert.Single(w.DrainStallNotices(), n => n.Kind == StallNoticeKind.Sale && n.Scene != null);
        Assert.Equal((scene.Posted, 2 * scene.Count), (sale.Copper, sale.Reputation));
        // Une pièce reprise pendant qu'il hésite : il en prend une autre, ou passe ; jamais une pièce qui n'y est plus.
        w = At(him.Customer.Minute);
        int slot = State(w, def.Id).Slots.Select((x, i) => (x, i)).First(x => x.x.Item == w.StallHaggle!.Item).i;
        string gone = w.StallHaggle!.Item;
        var fewer = State(w, def.Id).Slots.Where((_, i) => i != slot);
        Assert.Contains(w.TakeFromStall(def.Id, slot), new[] { StallRefusal.None, StallRefusal.BagFull });
        if (State(w, def.Id).Slots.All(x => x.Item != gone))
        {
            Assert.Equal(StallRefusal.NoHaggle, w.AnswerStall(def.Id, w.StallHaggle!.Ticket, StallAnswer.Accept, 0, out _));
            w.Step();
            Assert.DoesNotContain(w.DrainStallNotices(), n => n.Kind == StallNoticeKind.Sale && n.Item == gone);
        }
        Assert.NotEmpty(fewer);
    }

    /// <summary>
    /// Équilibre, sur les sept échoppes et <c>Days</c> jours, tous les clients hélés : qui ignore tout finit la journée exactement comme avant (bourse, étal,
    /// réputation) ; qui marchande parfaitement ne dépasse jamais le plafond du jour. Étal plein (<paramref name="light"/> faux) : le plafond arrête déjà les
    /// ventes, marchander n'y change presque rien ; étal modeste (neuf petites pièces) : jusqu'à quelques pour cent de plus.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ignorer_comme_avant_et_marchander_sous_le_plafond(bool light)
    {
        const int Days = 24;
        foreach (ArtisanStall def in Book.Value.Stalls)
        {
            long ignored = 0, perfect = 0, kind = 0, scenes = 0, clients = 0;
            IReadOnlyList<SavedRegular> friends = Array.Empty<SavedRegular>();
            int capped = 0;
            IReadOnlyList<SavedRegular> memory = Array.Empty<SavedRegular>();
            for (long day = 30; day < 30 + Days; day++)
            {
                WorldSession old = Day(def, day, before: true, light: light), idle = Day(def, day, regulars: memory, light: light), best = Day(def, day, regulars: memory, light: light);
                while (old.CallCustomer(def.Id, out _) == StallRefusal.None) { }
                while (idle.CallCustomer(def.Id, out _) == StallRefusal.None) { }
                SavedStall a = State(old, def.Id), b = State(idle, def.Id);
                if (idle.StallHaggle != null) b = idle.Save().Character!.Stalls.Of(def.Id)!;   // le dernier attend encore : il paiera le prix affiché
                Assert.Equal((old.Money, a.Served, a.Sold, a.Earned, a.Reputation, a.Held), (idle.StallHaggle != null ? idle.Save().Character!.Money : idle.Money, b.Served, b.Sold, b.Earned, b.Reputation, b.Held || idle.StallHaggle != null));
                Assert.Equal(a.Slots.Select(x => (x.Item, x.Quality, x.Count)), b.Slots.Select(x => (x.Item, x.Quality, x.Count)));
                while (best.StallHaggle != null || best.CallCustomer(def.Id, out _) == StallRefusal.None)
                {
                    if (!(best.StallHaggle is StallScene s)) continue;
                    scenes++;
                    (StallAnswer? answer, long counter) = Best(s);
                    if (answer is StallAnswer act) Assert.Equal(StallRefusal.None, best.AnswerStall(def.Id, s.Ticket, act, counter, out _));
                    else Assert.Equal(StallRefusal.None, best.CallCustomer(def.Id, out _));
                }
                SavedStall c = State(best, def.Id);
                Assert.True(c.Earned <= def.DailyCap && best.Money == 1000 + c.Earned, $"{def.Id}, jour {day} : {c.Earned} sur {def.DailyCap}");
                memory = c.Regulars;
                // Qui accepte tout, et que ses habitués contents paient de retour : sous le plafond aussi.
                WorldSession soft = Day(def, day, regulars: friends, light: light);
                while (soft.StallHaggle != null || soft.CallCustomer(def.Id, out _) == StallRefusal.None)
                    if (soft.StallHaggle is StallScene s) Assert.Equal(StallRefusal.None, soft.AnswerStall(def.Id, s.Ticket, StallAnswer.Accept, 0, out _));
                Assert.True(State(soft, def.Id).Earned <= def.DailyCap);
                friends = State(soft, def.Id).Regulars;
                kind += State(soft, def.Id).Earned;
                ignored += a.Earned;
                perfect += c.Earned;
                clients += c.Served;
                if (c.Earned == def.DailyCap) capped++;
            }
            _output.WriteLine($"{def.Id} : plafond {def.DailyCap}, ignorer {ignored / Days}, tout accepter {kind / Days}, parfait {perfect / Days} par jour ({(perfect - ignored) * 1000 / ignored / 10.0} %), {scenes} scènes pour {clients} clients, plafond atteint {capped} jours sur {Days}");
            Assert.InRange(perfect * 100.0 / ignored, 98, 110);
            Assert.InRange(kind * 100.0 / ignored, 85, 110);
        }
    }

    /// <summary>La meilleure réponse, connue d'avance (null : attendre, le prix affiché).</summary>
    private static (StallAnswer?, long) Best(StallScene s)
    {
        long best = s.Posted;
        (StallAnswer?, long) answer = (null, 0);
        if (s.Offer > best) { best = s.Offer; answer = (StallAnswer.Accept, 0); }
        if (!s.Last)
            for (long c = s.Offer + 1; c <= s.MaxCounter; c++)
            {
                StallReply r = StallHaggleRules.Reply(s, StallAnswer.Counter, c);
                if (r.Kind != StallReplyKind.Left && r.Copper > best) { best = r.Copper; answer = (StallAnswer.Counter, c); }
            }
        return answer;
    }

    [Fact]
    public void Un_habitue_se_souvient()
    {
        (WorldSession w, StallScene s) = Scene(x => x.Visitor.Regular?.Temper == StallTemper.Stingy && x.Posted >= 40);
        string who = s.Visitor.Regular!.Id;
        long day = s.Day;
        Assert.Equal(StallRefusal.None, w.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out _));
        SavedCharacter hero = SaveJsonReader.Read(Snapshot(w)).Save!.Character!;
        SavedRegular memory = hero.Stalls.Of(s.Stall)!.Regular(who)!;
        Assert.Equal((day, s.Item, StallDeal.Less), (memory.Day, memory.Item, memory.Deal));
        // La fois d'après : après un bon prix, même un radin est content et donne un peu plus ; après un refus, il demande un peu moins de rabais.
        StallScene Again(StallDeal? deal)
        {
            WorldSession x = Day(Def(s.Stall), day, regulars: deal is StallDeal d ? new[] { new SavedRegular(who, day, s.Item, d) } : null);
            while (x.StallHaggle?.Visitor.Regular?.Id != who) Assert.Equal(StallRefusal.None, x.CallCustomer(s.Stall, out _));
            Assert.Equal(deal, x.StallHaggle!.Memory?.Deal);
            return x.StallHaggle;
        }
        StallScene fresh = Again(null), kind = Again(StallDeal.Less), firm = Again(StallDeal.Refused);
        Assert.True(!fresh.Gift && kind.Gift && kind.Reserve > fresh.Reserve);
        Assert.True(firm.Offer > fresh.Offer && firm.Reserve >= fresh.Reserve);
        Assert.Equal((StallDeal.Posted, StallDeal.Less, StallDeal.More), (StallHaggleRules.DealOf(100, 96), StallHaggleRules.DealOf(100, 95), StallHaggleRules.DealOf(100, 101)));
        // En ton absence, le commis vend comme avant : personne ne marchande, personne ne s'en souvient.
        ArtisanStall def = Def(s.Stall);
        WorldSession away = At(-1090, -40, day, def.Close, WithStalls(Hero(0), Array.Empty<(string, int)>(), new SavedStall(def.Id, 0, Full(def), day, 0, 0, 0, 0, false)));
        Assert.Null(away.StallHaggle);
        Assert.Empty(State(away, def.Id).Regulars);
        Assert.Equal(def.ClerkDaily, State(away, def.Id).Clerk);
        Assert.Equal(StallRefusal.TooFar, away.AnswerStall(def.Id, 1, StallAnswer.Accept, 0, out _));
    }

    [Fact]
    public void Deux_joueurs_chacun_son_client()
    {
        (WorldSession a, StallScene s) = Scene(x => !x.Gift && x.Posted >= 40);
        WorldSession b = Day(Def(s.Stall), s.Day);
        while (b.StallHaggle?.Visitor.Customer.Index != s.Visitor.Customer.Index) Assert.Equal(StallRefusal.None, b.CallCustomer(s.Stall, out _));
        StallScene other = b.StallHaggle!;
        Assert.Equal((s.Offer, s.Posted, s.Reserve), (other.Offer, other.Posted, other.Reserve));   // le même jour amène les mêmes gens
        long money = b.Money;
        Assert.Equal(StallRefusal.None, a.AnswerStall(s.Stall, s.Ticket, StallAnswer.Accept, 0, out _));
        Assert.Same(other, b.StallHaggle);
        Assert.Equal(money, b.Money);
    }

    // --- Affichage portable -----------------------------------------------------------------------------------------------------------------

    private static AdventureSession OpenEssai()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v330_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(ScenarioTestData.DataDirectory, V3242TestData.Scenarios, EssaiSave.StallPlace).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(ScenarioTestData.DataDirectory, V3242TestData.Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    private sealed class Gossip : IStallGossip
    {
        public readonly List<StallGossipContext> Asked = new();
        public string? Line(StallGossipContext client)
        {
            Asked.Add(client);
            return "Il paraît qu'un loup en vaut dix.";
        }
    }

    [Fact]
    public void La_scene_a_l_etal_d_essai()
    {
        AdventureSession a = OpenEssai();
        var gossip = new Gossip();
        a.StallGossip = gossip;
        Assert.True(a.Interact());
        StallBagLine brioches = a.StallBag().Single(l => l.Item == "item.brioche_doree");
        Assert.True(a.PlaceOnStall(brioches.Place, 4));
        int calls = 0, bought = 0;
        while (a.StallHaggle is null && a.StallCanCall && calls++ < 20)
        {
            a.DrainMessages();
            Assert.True(a.CallCustomer());
            bought += a.DrainMessages().Count(m => m.Contains(" t'achète ", StringComparison.Ordinal));
        }
        StallHaggleView v = a.StallHaggle!;
        // docs/UNITY.md (V3.30.0) : au lieu d'essai, le cinquième client hélé est Toinon.
        Assert.Equal((5, "toinon", true), (calls, a.World.StallHaggle!.Visitor.Regular?.Id, a.World.StallHaggle.Gift));
        _output.WriteLine($"{calls} clients hélés : {v.Title} | {v.Memory} | {v.Words} | {v.Piece} | {v.Offer} | {v.Mood} | {v.Accept} | {v.Hold} | {v.Counter}");
        Assert.Equal(bought, gossip.Asked.Count);   // une rumeur par client qui achète au prix affiché, aucune pendant un marchandage
        if (bought > 0) Assert.Contains(a.StallVisits, x => x.Words == "« Il paraît qu'un loup en vaut dix. »");
        Assert.All(new[] { v.Title, v.Words, v.Piece, v.Offer, v.Mood, v.Accept, v.Hold }, t => Assert.False(string.IsNullOrEmpty(t) || t.Contains("text.", StringComparison.Ordinal) || t.Contains('{'), t));
        Assert.Same(v, a.StallHaggle);   // rien de refait d'une image à l'autre
        // L'écran fermé, l'invite discrète ; rouvert, la scène est là.
        a.CloseStall();
        Assert.StartsWith("F : répondre à ton client (", a.StallHint, StringComparison.Ordinal);
        Assert.True(a.Interact());
        a.DrainMessages();
        long money = a.World.Money;
        StallScene scene = a.World.StallHaggle!;
        a.AnswerStallKey(0);
        Assert.Null(a.StallHaggle);
        Assert.Equal(money + scene.Offer, a.World.Money);
        Assert.Contains("(prix affiché : " + scene.Posted + ")", Assert.Single(a.DrainMessages(), m => m.Contains(" t'achète ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.StartsWith("Vendu : +" + scene.Offer, a.StallOutcome!.Value.Result, StringComparison.Ordinal);
        Assert.StartsWith("« ", a.StallOutcome.Value.Words, StringComparison.Ordinal);
        Assert.DoesNotContain(a.StallVisits, x => x.Haggling);
        a.DismissStallOutcome();
        Assert.Null(a.StallOutcome);
        Assert.StartsWith("F : tenir ton échoppe", Closed(a), StringComparison.Ordinal);
    }

    /// <summary>
    /// Relecture indépendante de la PR #452 : l'écran de l'étal fige le monde ; des clients hélés coup sur coup arrivent au même tick. Chaque visite a son
    /// corps, et celui qui marchande l'a toujours, même quand le plafond est atteint.
    /// </summary>
    [Fact]
    public void Clients_heles_au_meme_tick_chacun_son_corps()
    {
        AdventureSession a = OpenEssai();
        Assert.True(a.Interact());
        Assert.True(a.PlaceOnStall(a.StallBag().Single(l => l.Item == "item.brioche_doree").Place, 4));
        while (a.StallHaggle is null) Assert.True(a.CallCustomer());
        IReadOnlyList<StallVisit> visits = a.StallVisits;
        Assert.True(visits.Count >= 3 && visits.Select(v => v.Tick).Distinct().Count() == 1, "même tick : le monde est figé");
        Assert.Equal(visits.Count, visits.Select(v => v.Client.Id).Distinct().Count());   // pas de jumeaux
        StallVisit haggler = visits[^1];
        Assert.True(haggler.Haggling && visits.Count(v => v.Haggling) == 1);
        foreach (int cap in new[] { 1, 2, 3 })
        {
            // Les corps déjà là quand il arrive : ceux des premiers clients, jusqu'au plafond.
            var shown = new List<StallVisit>();
            foreach (StallVisit v in visits.Take(visits.Count - 1))
            {
                int rank = StallClients.BodyFor(shown, v, cap);
                Assert.Equal(shown.Count < cap ? shown.Count : -1, rank);
                if (rank >= 0) shown.Add(v);
            }
            int his = StallClients.BodyFor(shown, haggler, cap);
            Assert.InRange(his, 0, cap - 1);
            if (his < shown.Count) shown.RemoveAt(his);   // comme StallView : le corps remplacé s'en va, le nouveau se range à la fin
            shown.Add(haggler);
            Assert.True(shown.Count <= cap);
            for (int i = 0; i < shown.Count; i++) Assert.Equal(i, StallClients.BodyFor(shown, shown[i], cap));
        }
        Assert.Equal(-1, StallClients.BodyFor(new[] { haggler }, visits[0], 1));   // un client servi ne prend pas la place de celui qui marchande
        string view = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "StallView.Clients.cs"));
        Assert.Contains("StallClients.BodyFor(_shown, visit, cap)", view, StringComparison.Ordinal);
        Assert.Contains("ReferenceEquals(_shown[rank], visit)", view, StringComparison.Ordinal);
        Assert.DoesNotContain("Tick == tick", view, StringComparison.Ordinal);

        // Un voyage pendant la scène : vendu au prix affiché, annoncé une fois à l'arrivée, et plus personne ne marchande.
        StallScene scene = a.World.StallHaggle!;
        a.CloseStall();
        a.DrainMessages();
        long money = a.World.Money;
        string to = Vallons.Value.SafePoints.Select(p => p.Id).First(p => a.CanTravel("zone.vallons", p) == TravelRefusal.None);
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", to));
        for (int i = 0; i < 5; i++) a.Advance(0.05);
        Assert.Equal(money + scene.Posted, a.World.Money);
        Assert.Contains("+" + scene.Posted + " cuivre", Assert.Single(a.DrainMessages(), m => m.StartsWith("Toinon t'achète ", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.DoesNotContain(a.StallVisits, v => v.Haggling);
    }

    /// <summary>Relecture indépendante de la PR #452 : la première vente du jour finie par une sauvegarde tient le jour, une seule fois.</summary>
    [Fact]
    public void Le_jour_tenu_du_par_une_sauvegarde_compte_une_fois()
    {
        (WorldSession w, StallScene s) = Scene(x => x.Posted >= 40);
        ArtisanStall def = Def(s.Stall);
        // La même scène, première vente en personne du jour, avec l'histoire en jeu.
        int served = State(w, def.Id).Served;
        SavedCharacter hero = WithStalls(Hero(0), Array.Empty<(string, int)>(), new SavedStall(def.Id, 0, Full(def), s.Day, served, 0, 0, 0, false));
        WorldSession first = AtStall(def.Id, s.Day, def.Open, hero, story: true);
        if (first.StallHaggle is null) Assert.Equal(StallRefusal.None, first.CallCustomer(def.Id, out _));
        Assert.NotNull(first.StallHaggle);
        int Villagers(WorldSession x) => x.Narrative!.FactionReputations.TryGetValue("villagers", out int v) ? v : 0;
        int before = Villagers(first);
        SavedCharacter written = SaveJsonReader.Read(Snapshot(first)).Save!.Character!;
        SavedStall due = written.Stalls.Of(def.Id)!;
        Assert.True(due.Sold > 0 && !due.Held);
        Assert.False(State(first, def.Id).Held);
        Assert.Equal(before, Villagers(first));
        // Rouverte ailleurs, le même jour, après la fermeture : plus rien ne s'y vend en personne, le jour est tenu quand même.
        WorldSession again = At(-1090, -40, s.Day, def.Close, written, story: true);
        Assert.True(State(again, def.Id).Held);
        Assert.Equal(before + def.VillagersReputation, Villagers(again));
        for (int i = 0; i < 5; i++) again.Step();
        SavedCharacter twice = SaveJsonReader.Read(Snapshot(again)).Save!.Character!;
        Assert.Equal(before + def.VillagersReputation, Villagers(At(-1090, -40, s.Day, def.Close + 1, twice, story: true)));
        // Rouverte le lendemain : compté avant que la journée ne tourne.
        WorldSession next = At(-1090, -40, s.Day + 1, 60, written, story: true);
        Assert.Equal((s.Day + 1, false, before + def.VillagersReputation), (State(next, def.Id).Day, State(next, def.Id).Held, Villagers(next)));
        // Une autre échoppe déjà tenue ce jour-là : le jour a déjà compté.
        string second = Book.Value.Stalls.First(x => x.Id != def.Id).Id;
        SavedCharacter both = written.WithStalls(written.Stalls.With(new SavedStall(second, 0, Array.Empty<SavedStallSlot>(), s.Day, 60, 1, 0, 10, true)));
        foreach (long day in new[] { s.Day, s.Day + 1 }) Assert.Equal(before, Villagers(At(-1090, -40, day, def.Close, both, story: true)));
    }

    private static string Closed(AdventureSession a)
    {
        a.CloseStall();
        return a.StallHint!;
    }

    [Fact]
    public void Chaque_caractere_a_ses_mots_sans_redite_proche()
    {
        var talk = new StallTalk(Texts);
        foreach (StallTemper temper in Enum.GetValues<StallTemper>())
        {
            string t = StallClientsValidator.Tempers[(int)temper];
            bool gift = temper == StallTemper.Loyal || temper == StallTemper.Generous;
            Assert.True(talk.Count(t + ".look") >= 4 && talk.Count(t + ".wait") >= 2 && talk.Count(t + ".deal") >= 3 && talk.Count(t + ".firm") >= 3, t);
            Assert.True(gift || talk.Count(t + ".ask") >= 4, t);
            Assert.True(!(gift || temper == StallTemper.Connoisseur) || talk.Count(t + ".gift") >= 4, t);
            Assert.True(!StallHaggleRules.CanLeave(temper) || talk.Count(t + ".leave") >= 3, t);
            Assert.True(temper == StallTemper.Hurried || talk.Count(t + ".split") >= 3, t);
            Assert.True(Texts.Has("text.v330.caractere." + t) && Texts.Has("text.v330.passant." + t));
        }
        foreach (string s in new[] { "signed", "superior", "masterwork", "fresh", "fallback", "festive", "rain", "storm", "famous", "orders", "bought", "less", "more", "refused", "content" }) Assert.True(talk.Count(s) >= 3, s);
        for (uint seed = 0; seed < 40; seed++)
        {
            string[] four = Enumerable.Range(0, 4).Select(_ => talk.Say("talkative.look", seed)).ToArray();
            Assert.Equal(4, four.Distinct().Count());
        }
        Assert.Equal(string.Empty, talk.Say("inconnu", 3));
        Assert.Equal("« Quoi ? »", StallTalk.Fold("« Quoi ? »"));
        foreach (string x in Texts.Entries.Where(e => e.Key.StartsWith(StallTalk.Prefix, StringComparison.Ordinal)).Select(e => "« " + e.Value + " »"))
        {
            string[] lines = StallTalk.Fold(x).Split('\n');
            Assert.Equal(x, string.Join(" ", lines));
            Assert.InRange(lines.Length, 1, 2);
            Assert.All(lines, l => Assert.InRange(l.Length, 1, 54));
            Assert.True(lines.Length == 1 || "?!:;»".IndexOf(lines[1][0]) < 0, x);
        }
        string[] all = Texts.Entries.Where(e => e.Key.StartsWith(StallTalk.Prefix, StringComparison.Ordinal)).Select(e => e.Value).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.All(all, x => Assert.InRange(x.Length, 2, 95));
        // Tout est dans le document à relire.
        string doc = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "docs", "TEXTES_V330_CLIENTS.md"));
        Assert.All(Texts.Entries.Where(e => e.Key.StartsWith("text.v330.", StringComparison.Ordinal)), e => Assert.Contains(e.Value, doc, StringComparison.Ordinal));
    }

    [Fact]
    public void Il_hesite_s_eloigne_et_revient_sans_sauter()
    {
        ArtisanStall def = Def("boulangerie");
        StallPaths paths = StallClients.Paths(def, Vallons.Value.Setup.Space!.Obstacles, Book.Value.Stalls);
        foreach (StallRegular r in Clients.Regulars)
        {
            var visitor = new StallVisitor(new StallCustomer(0, 600, "item.pain_de_campagne", 1, 0), r, r.Temper, true, 0, 0, 1);
            StallClient c = StallClients.Of(def.Id, 500, visitor), other = StallClients.Of(def.Id, 9_000, visitor);
            Assert.Equal((c.Id, c.Model), (other.Id, other.Model));   // toujours la même allure
            Assert.NotNull(VillagerKit.Of(c.Model));
            Assert.Equal(r.Temper == StallTemper.Child, c.Trade == VillagerTrade.Child);
            double walk = StallClients.Walks(c, paths).In;
            foreach (double answered in new[] { 2.0, walk + 2, walk + 5, walk + 6.4, walk + 8, 40 })
            {
                StallClientPose last = StallClients.At(c, paths, 0, StallStay.Haggling(double.PositiveInfinity));
                bool back = false;
                double end = StallClients.Duration(c, paths, StallStay.Haggling(answered));
                for (double t = 0.05; t < end; t += 0.05)
                {
                    // Tant qu'on n'a pas répondu, le séjour n'a pas de fin ; puis il s'en va de là où il est.
                    StallStay stay = StallStay.Haggling(t < answered ? double.PositiveInfinity : answered);
                    StallClientPose p = StallClients.At(c, paths, t, stay);
                    double step = Math.Sqrt((p.X - last.X) * (p.X - last.X) + (p.Z - last.Z) * (p.Z - last.Z));
                    Assert.True(p.Shown && step <= StallClients.Speed * c.Pace * 0.05 + 1e-6, $"{r.Id} à {t:F2} s : {step:F3} m");
                    back |= p.Back;
                    if (p.Back) Assert.Equal(VillagerActivity.Look, StallClients.Gesture(p, false));
                    if (t < walk) Assert.False(StallClients.Speaks(c, paths, t, stay, p));
                    last = p;
                }
                Assert.False(StallClients.At(c, paths, end, StallStay.Haggling(answered)).Shown);
                if (answered == 40) Assert.True(back);
            }
            Assert.True(double.IsPositiveInfinity(StallClients.Duration(c, paths, StallStay.Haggling(double.PositiveInfinity))));
        }
    }

    [Fact]
    public void Unity_branche_la_scene()
    {
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string all = File.ReadAllText(Path.Combine(game, "EdsGame.cs")), view = File.ReadAllText(Path.Combine(game, "StallView.cs")), clients = File.ReadAllText(Path.Combine(game, "StallView.Clients.cs"));
        Assert.Contains("else if (atStall) ReadStallHaggle(a);", all, StringComparison.Ordinal);
        Assert.Contains("_stall?.Bubbles(camera", all, StringComparison.Ordinal);
        Assert.Contains("if (a.StallHaggle != null || a.StallOutcome != null) return Haggle(a);", view, StringComparison.Ordinal);
        Assert.Contains("a.AnswerStall(EdS.World.StallAnswer.Counter)", view, StringComparison.Ordinal);
        Assert.Contains("StallClients.Gesture(pose, c.Speaks)", clients, StringComparison.Ordinal);
    }
}
