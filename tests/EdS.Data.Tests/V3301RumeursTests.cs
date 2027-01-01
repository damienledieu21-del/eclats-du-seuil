using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EdS.Data.Chronicle;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Rares;
using EdS.Data.Rumors;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Randomness;
using EdS.Tools.Saves;
using EdS.World;
using Xunit.Abstractions;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.30.1 (« les villageois se souviennent », décisions de Damien du 1er janvier 2027) : une rumeur part d'un vrai fait du joueur, voyage avec
/// ceux qui font la route, se déforme sans devenir méconnaissable, s'éteint ; elle ne ment jamais sur un danger ou un trésor ; certaines sont
/// des pistes vraies. Rien de sauvegardé, tout se recalcule.
/// </summary>
[Trait("Category", "World")]
[Collection("V258 villageois")]   // le même monde d'habitants partagé (ses mémoires ne sont pas faites pour plusieurs fils)
public sealed class V3301RumeursTests
{
    private readonly ITestOutputHelper _out;
    public V3301RumeursTests(ITestOutputHelper output) => _out = output;

    private const int H = 60, J = 1440;
    private const string Tx = RumorsValidator.TextPrefix;
    private static string Scenarios => Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly Lazy<(AdventureSession A, RumorsBook Book, TextCatalog Texts, ZoneDefinition Zone)> Jeu = new(() =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3301_" + Guid.NewGuid().ToString("N"));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, Path.Combine(folder, "partie.json"));
        a.Advance(0.05);
        return (a, a.RumorsBook!, StoryJsonReader.ReadTextsFile(RumorsJsonReader.TextsPathIn(DataDirectory)).Texts!, a.World.Definition!);
    });

    private static RumorsBook Book => Jeu.Value.Book;
    private static RumorRelay Relay(string id) => Book.Relay(id)!;
    private static RumorTeller Teller(bool female = false) => new(Book, Jeu.Value.Texts, Jeu.Value.A.Text) { NpcName = id => "text." + id + ".name", Female = female };

    /// <summary>Un loup battu près de la ferme, le jour <paramref name="day"/> à 14 h.</summary>
    private static RumorDeed Loup(long day = 4, int count = 1) =>
        new("loup@" + day + "/840", Tx + "beast.loup", RumorForm.Beast, RumorTruth.Tale, day, 14 * H, -60, -55, 7, count, "champs");

    private static RumorDeed Fait(RumorDeedEntry e, long day) => new(e.Id + "@" + day, e.Text, e.Form, e.Truth, day, 14 * H, e.X, e.Z, e.Days, 1, "champs", "text.v322.rare.croc_d_argent.name");

    private static IEnumerable<RumorDeed> Faits(long day) =>
        Book.Deeds.Select(e => Fait(e, day)).Concat(Book.Beasts.Select(b => new RumorDeed(b.Id + "@" + day + "/840", b.Text, RumorForm.Beast, RumorTruth.Tale, day, 14 * H, -60, -55, b.Days, 1, "champs")));

    // --- Catalogue -----------------------------------------------------------------------------------------------------------------

    private static RumorsLoadResult Lu(Action<JsonNode> change, RumorsReferences? references = null)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(RumorsJsonReader.PathIn(DataDirectory)))!;
        change(root["data"]!);
        return RumorsJsonReader.Read(root.ToJsonString(), references ?? new RumorsReferences { Zone = Jeu.Value.Zone, Texts = Jeu.Value.Texts, Chronicle = Jeu.Value.A.ChronicleBook,
            Exploration = Jeu.Value.A.Exploration, Rares = Jeu.Value.A.Rares });
    }

    [Fact]
    public void Catalogue_livre_valide_et_refus_au_chemin_precis()
    {
        Assert.True(Lu(_ => { }).IsValid);
        void Refuse(string path, Action<JsonNode> change)
        {
            RumorsLoadResult r = Lu(change);
            Assert.False(r.IsValid, path);
            Assert.Contains(path + " :", r.Report.ToString().Replace("  ", " "));
        }
        Refuse("$.data.relays[1].id", d => d["relays"]![1]!["id"] = "auberge");
        Refuse("$.data.relays[0].temper", d => d["relays"]![0]!["temper"] = "menteur");
        Refuse("$.data.links[0].to", d => d["links"]![0]!["to"] = "nulle_part");
        Refuse("$.data.links[0].carrier", d => d["links"]![0]!["carrier"] = "pigeon");
        Refuse("$.data.links[0].leave", d => d["links"]![0]!["leave"] = 1440);
        Refuse("$.data.links", d => { foreach (JsonNode? l in d["links"]!.AsArray().Where(l => (string?)l!["to"] == "chateau").ToList()) d["links"]!.AsArray().Remove(l); });
        Refuse("$.data.places[0].place", d => d["places"]![0]!["place"] = "atlantide");
        Refuse("$.data.beasts[0].id", d => d["beasts"]![0]!["id"] = "dahu");
        Refuse("$.data.deeds[0].chronicle", d => d["deeds"]![0]!["chronicle"] = "jamais_fait");   // jamais inventé
        Refuse("$.data.deeds[0]", d => d["deeds"]![0]!["moment"] = "rare");
        int pille = Book.Deeds.ToList().FindIndex(e => e.Id == "hameau_pille");
        Refuse($"$.data.deeds[{pille}].truth", d => d["deeds"]![pille]!["truth"] = "tale");   // un revers est un danger : il ne se raconte pas
        Refuse("$.data.leads[0].key", d => d["leads"]![0]!["key"] = "treasure.coffre_imaginaire");   // une piste est toujours vraie
        int cloitre = Book.Leads.ToList().FindIndex(l => l.Key == "puzzle.plaques_du_cloitre");
        Refuse($"$.data.leads[{cloitre}].level", d => d["leads"]![cloitre]!["level"] = 3);
        Refuse("$.data.leads[0].passages", d => d["leads"]![0]!["passages"] = new JsonArray("porte_secrete"));
        Refuse("$.data.leads[0].from", d => d["leads"]![0]!["from"] = new JsonArray());
        Assert.Contains("inconnu", Lu(d => d["leads"]![0]!["at"] = 3).Report.ToString());
    }

    [Fact]
    public void Textes_tous_utilises_courts_dans_le_ton_et_repris_pour_Damien()
    {
        IReadOnlyDictionary<string, string> texts = Jeu.Value.Texts.Entries;
        var modern = new Regex(@"\b(ok|super|cool|stress|timing|bug|mec|kilomètres?|minutes?)\b", RegexOptions.IgnoreCase);
        foreach (KeyValuePair<string, string> t in texts)
        {
            Assert.StartsWith(Tx, t.Key);
            Assert.DoesNotMatch(modern, t.Value);
            Assert.True(t.Value.Length <= 74, t.Key + " : " + t.Value);
            Assert.DoesNotMatch(@"\{(?!H\}|h\}|le\}|p\}|x\}|0\}|1\})", t.Value);
        }
        // Le document relu par Damien dit la même chose, texte pour texte.
        string doc = File.ReadAllText(Path.Combine(RepositoryRoot, "docs", "TEXTES_V330_RUMEURS.md"));
        Assert.Equal(texts.Select(t => $"- {t.Value} <!-- {t.Key.Substring(Tx.Length)} -->").OrderBy(l => l, StringComparer.Ordinal),
            doc.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).OrderBy(l => l, StringComparer.Ordinal));
        // Rien que l'histoire garde pour elle : aucun fait de l'Envers, des Échos qui racontent, du nom gratté, de Colin ni de l'Érance.
        string all = string.Join("\n", texts.Values);
        foreach (string kept in new[] { "Attend", "Envers", "Galeran", "Ysolde", "Colin", "Érance", "gratté", "Sans-Repos", "Rassembleur", "treize" }) Assert.DoesNotContain(kept, all);
        Assert.DoesNotContain(Book.Deeds, d => d.Chronicle != null && Regex.IsMatch(d.Chronicle, "^(colin|nom_|echos|erance|reflet|abbe_renverse|ombre)"));
    }

    private static string RepositoryRoot
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "EdS.sln"))) d = d.Parent;
            return d!.FullName;
        }
    }

    // --- Ceux qui portent ------------------------------------------------------------------------------------------------------------

    private static RumorRelay? Ici(double x, double z, string? interior = null) => interior is null ? RumorRules.RelayAt(Book, x, z) : RumorRules.RelayIn(Book, interior);

    /// <summary>
    /// Chaque porteur fait vraiment la route : un PNJ est aux deux lieux à ces heures-là d'après son emploi du temps ; un habitant de ce métier va
    /// de l'un à l'autre dans sa journée ; un convoi ne va pas plus vite qu'une charrette au trot.
    /// </summary>
    [Fact]
    public void Chaque_porteur_fait_vraiment_la_route()
    {
        StoryBook story = V11TestData.Book(Jeu.Value.Zone);
        var world = V258VillageoisTests.SharedWorld;
        var plain = new VillageContext(WardrobeSeason.Spring, false, false, false);
        foreach (RumorLink l in Book.Links)
        {
            RumorRelay from = Relay(l.From), to = Relay(l.To);
            int arrive = (l.Leave + l.Minutes) % J;
            if (l.Carrier.StartsWith("npc.", StringComparison.Ordinal))
            {
                Npc npc = story.Npc(l.Carrier);
                var slots = npc.Schedule;
                RumorRelay? At(int minute)
                {
                    var slot = slots.LastOrDefault(s => s.Minute <= minute) ?? slots[slots.Count - 1];
                    string? zone = slot.Zone ?? npc.Zone;
                    return Ici(slot.Position.X.Raw / 1e4, slot.Position.Z.Raw / 1e4, zone is null || zone == "zone.vallons" ? null : zone);
                }
                // Parti du lieu juste avant l'heure dite, arrivé à l'autre à l'heure dite.
                Assert.True(ReferenceEquals(At((l.Leave + J - 1) % J), from) || Near(slots, from), $"{l.Carrier} n'est pas à « {l.From} » à {l.Leave}");
                Assert.True(ReferenceEquals(At(arrive), to) || Near(slots, to), $"{l.Carrier} n'est pas à « {l.To} » à {arrive}");
            }
            else if (l.Carrier.StartsWith("trade.", StringComparison.Ordinal))
            {
                var trade = (VillagerTrade)Enum.Parse(typeof(VillagerTrade), l.Carrier.Substring(6), true);
                bool walked = world.Residents.Where(r => r.Trade == trade).Any(r =>
                {
                    LifePose a = VillageLife.At(world, r, (l.Leave + J - 20) % J, plain), b = VillageLife.At(world, r, (arrive + 20) % J, plain);
                    return ReferenceEquals(Ici(a.X, a.Z), from) && ReferenceEquals(Ici(b.X, b.Z), to);
                });
                Assert.True(walked, $"aucun {trade} ne va de « {l.From} » à « {l.To} » ({l.Leave} → {arrive})");
            }
            else
            {
                double away = Math.Sqrt(Math.Pow(from.X - to.X, 2) + Math.Pow(from.Z - to.Z, 2)) - from.Radius - to.Radius;
                Assert.True(away / l.Minutes <= 17, $"{l.From} → {l.To} : {away / l.Minutes:0.0} m par minute, trop vite pour une charrette");
            }
        }
        // À une trentaine de mètres près : Garance, aux vergers, et Aldric, à la terrasse, sont au bord du lieu.
        static bool Near(IReadOnlyList<ScheduleSlot> slots, RumorRelay r) => slots.Any(s => (s.Zone is null || s.Zone == "zone.vallons")
            && Math.Sqrt(Math.Pow(s.Position.X.Raw / 1e4 - r.X, 2) + Math.Pow(s.Position.Z.Raw / 1e4 - r.Z, 2)) <= r.Radius + 32);
    }

    /// <summary>La caravane d'Ambre porte les nouvelles à ses vraies heures : à dix minutes près, elle est aux deux lieux quand le lien le dit.</summary>
    [Fact]
    public void La_caravane_porte_les_nouvelles_a_son_horaire()
    {
        JsonNode c = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "caravans.json")))!["data"]!["caravans"]![0]!;
        List<(double X, double Z)> route = c["route"]!.AsArray().Select(p => ((double)p![0]!, (double)p[1]!)).ToList();
        double pace = (double)c["metersPerMinute"]!;
        int start = (int)TimeSpan.ParseExact((string)c["start"]!, @"hh\:mm", CultureInfo.InvariantCulture).TotalMinutes;
        bool There(RumorRelay r, int minute)
        {
            var (x, z, _) = VillageRoads.Along(route, (minute - start) * pace);
            return ReferenceEquals(Ici(x, z), r);
        }
        List<RumorLink> links = Book.Links.Where(l => l.Carrier == "cart.caravane").ToList();
        Assert.Equal(3, links.Count);
        foreach (RumorLink l in links)
        {
            Assert.Contains(Enumerable.Range(l.Leave - 10, 21), m => There(Relay(l.From), m));
            Assert.Contains(Enumerable.Range(l.Leave + l.Minutes - 10, 21), m => There(Relay(l.To), m));
        }
    }

    // --- Lieux-dits et pistes ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_piste_mene_au_bon_lieu_dit_et_pas_avant_son_niveau()
    {
        ZoneDefinition zone = Jeu.Value.Zone;
        ExplorationBook exploration = Jeu.Value.A.Exploration!;
        RaresBook rares = Jeu.Value.A.Rares!;
        foreach (RumorLead l in Book.Leads)
        {
            Place place = zone.Places.Single(p => p.Id == l.Place);
            GroundVector? at = exploration.Of(l.Key) is EdS.Data.Exploration.Discovery d ? (d is Hunt h ? h.Steps[0].Position : d.Position) : null;
            if (l.Kind == "rare")
            {
                NamedRare r = rares.ById(l.Target)!;
                Population bete = zone.Populations.Single(p => p.Creature == r.Creature);
                at = bete.Template.Placement!.Position;
                Assert.Equal(zone.Id, r.Zone);
                Assert.True(l.Level >= (bete.Level ?? 1), l.Key + " : niveau de la bête");
                Assert.True(l.Level >= r.When.Level);
                Assert.Equal(r.When.Facts, l.Facts);   // ce que l'histoire ferme encore reste tu
            }
            if (at is GroundVector p2)
            {
                double x = p2.X.Raw / 1e4, z = p2.Z.Raw / 1e4;
                double dx = Math.Max(0, Math.Max(place.Min.X.Raw / 1e4 - x, x - place.Max.X.Raw / 1e4)), dz = Math.Max(0, Math.Max(place.Min.Z.Raw / 1e4 - z, z - place.Max.Z.Raw / 1e4));
                Assert.True(Math.Sqrt(dx * dx + dz * dz) <= 60, $"{l.Key} : à {Math.Sqrt(dx * dx + dz * dz):0} m de « {l.Place} »");
                Assert.True(zone.MinLevelAt(p2) <= l.Level, l.Key + " : niveau du lieu");
            }
            else Assert.Contains(l.Kind, new[] { "contest", "event" });
            Assert.NotEqual(RumorTruth.Tale, l.Truth);   // un danger ou un trésor, jamais un conte
            // Au nord du ravin des Ronces, à l'ouest de la rivière : on n'y va qu'une fois un passage ouvert par l'histoire.
            if (at is GroundVector far && far.Z.Raw > 281 * 10_000L && far.Z.Raw < 1_200 * 10_000L && far.X.Raw < 250 * 10_000L) Assert.NotEmpty(l.Passages);
        }
        // Là où vivent les bêtes dont on parle, il y a un lieu-dit pour le dire.
        foreach (Population p in zone.Populations)
        {
            if (Book.BeastOf(Jeu.Value.A.Collections!.SpeciesOf(p.Creature)?.Id) is null || p.Template.Placement?.Position is not GroundVector at) continue;
            Assert.True(zone.Places.Any(o => o.Contains(at) && Book.Place(o.Id) != null), p.Creature + " : aucun lieu-dit");
        }
    }

    [Theory]
    [InlineData(0, 400, "au nord")]
    [InlineData(300, 300, "au nord-est")]
    [InlineData(400, 0, "à l'est")]
    [InlineData(0, -400, "au sud")]
    [InlineData(-400, 10, "à l'ouest")]
    [InlineData(-300, 290, "au nord-ouest")]
    public void Une_piste_donne_une_direction_et_un_lieu_dit_pas_un_point(int dx, int dz, string where)
    {
        RumorRelay inn = Relay("auberge");
        string said = Teller().Lead(Book.Leads[0], inn, inn.X + dx, inn.Z + dz, RumorWhen.Night);
        Assert.Equal($"Une lavandière a laissé un coffre, au sud du village. C'est {where} d'ici. Cette nuit, pas une autre.", said);
        Assert.DoesNotMatch(@"\d", said);
        Assert.Contains("tout près", Teller().Lead(Book.Leads[0], inn, inn.X + 20, inn.Z, RumorWhen.Always));
    }

    // --- Le voyage --------------------------------------------------------------------------------------------------------------------

    /// <summary>L'exemple de Damien : un loup près de la ferme ; le soir à l'auberge, une meute de dix ; le lendemain au hameau, un loup grand comme une vache.</summary>
    [Fact]
    public void Un_loup_pres_de_la_ferme_toute_une_semaine()
    {
        RumorDeed loup = Loup();
        RumorTeller teller = Teller();
        string? Dit(string relay, long day, int minute)
        {
            RumorTelling? t = RumorRules.At(Book, loup, Relay(relay), day * J + minute);
            return t is null ? null : teller.Claim(loup, t.Shape, relay, (int)day) + (teller.Ornament(loup, t.Shape, relay, (int)day) is string o ? " " + o : "");
        }
        var table = new StringBuilder("Jour 4, 14 h : un loup tué près de la ferme.\n");
        foreach ((long day, int minute, string hour) in new[] { (4L, 15 * H, "15 h"), (4, 20 * H, "20 h"), (5, 12 * H, "midi"), (6, 12 * H, "midi"), (7, 12 * H, "midi"), (8, 20 * H, "20 h"), (10, 12 * H, "midi"), (11, 15 * H, "15 h") })
            foreach (RumorRelay r in Book.Relays)
                if (Dit(r.Id, day, minute) is string said) table.AppendLine($"Jour {day}, {hour}, {Jeu.Value.Texts.Get(r.Text)} : {said}");
        _out.WriteLine(table.ToString());

        Assert.Equal("L'aventurier a tué un loup, près de la ferme.", Said(Dit("champs", 4, 15 * H)));
        Assert.Null(Dit("auberge", 4, 18 * H));   // Achille n'est pas encore à l'auberge
        Assert.Contains("une meute de dix loups, près de la ferme", Dit("auberge", 4, 20 * H));
        Assert.Null(Dit("hameau", 4, 23 * H));
        Assert.Contains("un loup grand comme une vache, près de la ferme", Dit("hameau", 5, 12 * H));
        Assert.Null(Dit("bergerie", 5, 12 * H));   // les hautes collines l'apprennent plus tard
        Assert.NotNull(Dit("bergerie", 6, 16 * H));
        Assert.Null(Dit("abbaye", 5, 12 * H));
        // Elle s'éteint : sept jours après, plus personne n'en parle.
        Assert.All(Book.Relays, r => Assert.Null(Dit(r.Id, 11, 14 * H)));
        Assert.True(RumorRules.At(Book, loup, Relay("auberge"), 10 * J)!.Fading);
        Assert.False(RumorRules.At(Book, loup, Relay("auberge"), 5 * J)!.Fading);

        static string Said(string? t) => t is null ? "" : Regex.Replace(t, "^(On dit que l'aventurier a eu|L'aventurier a abattu)", "L'aventurier a tué");
    }

    [Fact]
    public void Chaque_maillon_reste_reconnaissable_et_tout_se_recalcule()
    {
        foreach (long day in Enumerable.Range(0, 40))
            foreach (RumorDeed d in Faits(day))
            {
                RumorRelay origin = RumorRules.Origin(Book, d.X, d.Z);
                IReadOnlyDictionary<string, RumorLink> roads = RumorRules.Roads(Book, origin);
                Assert.Equal(Book.Relays.Count - 1, roads.Count);   // elle peut arriver partout
                foreach (RumorRelay r in Book.Relays)
                    if (Enumerable.Range(0, d.Days * 4).Select(k => RumorRules.At(Book, d, r, day * J + d.Minute + k * 360)).FirstOrDefault(t => t != null) is RumorTelling t)
                    {
                        Assert.Equal(t.Link?.From, roads.TryGetValue(r.Id, out RumorLink? l) ? l.From : null);
                        Assert.True(Changes(t.Before, t.Shape) <= 1, $"{d.Key} à {r.Id} : {t.Before} → {t.Shape}");   // un porteur, une chose changée
                        RumorTelling again = RumorRules.At(Book, d, r, t.Arrived)!;
                        Assert.Equal(t.Shape, again.Shape);
                        if (d.Form != RumorForm.Beast) Assert.Equal(0, t.Shape.Where);   // l'endroit d'un chef ou d'un donjon ne change pas
                        else Assert.Contains(d.Text.Substring(d.Text.LastIndexOf('.') + 1) switch { "echo" => "Écho", "rodeur" => "rôdeur", "lievre" => "lièvre", var b => b }, Teller().Prey(d, t.Shape));
                    }
            }

        // Le nombre et la taille comptent pour une seule chose : qui agrandit revient à un seul.
        static int Changes(RumorShape a, RumorShape b) => (a.Number != b.Number || a.Size != b.Size ? 1 : 0) + (a.Where != b.Where ? 1 : 0) + (a.Who != b.Who ? 1 : 0) + (a.Hero != b.Hero ? 1 : 0);
    }

    [Fact]
    public void Plus_loin_plus_deforme()
    {
        double Degree(string relay) => Enumerable.Range(1, 300).Select(day => Loup(day)).Select(d => (double)RumorRules.At(Book, d, Relay(relay), RumorRules.At(Book, d, Relay(relay), (d.Day + 6) * J)!.Arrived)!.Shape.Degree).Average();
        double home = Degree("champs"), inn = Degree("auberge"), hamlet = Degree("hameau"), hills = Degree("bergerie");
        _out.WriteLine($"champs {home:0.00}, auberge {inn:0.00}, hameau {hamlet:0.00}, bergerie {hills:0.00}");
        Assert.Equal(0, home);
        Assert.True(inn > home && hills > inn && hills > hamlet, $"{home} {inn} {hamlet} {hills}");
    }

    /// <summary>Décision de Damien : elles ne mentent jamais sur un danger ou un trésor ; ni chemin, ni âge, ni conteur, ni mot du joueur n'y change rien.</summary>
    [Fact]
    public void Jamais_faux_sur_un_danger_ou_un_tresor()
    {
        RumorTeller teller = Teller();
        int seen = 0;
        foreach (long day in Enumerable.Range(0, 60))
            foreach (RumorDeed d in Faits(day).Where(f => f.Truth != RumorTruth.Tale))
            {
                var words = Book.Relays.Select(r => new RumorWord(d.Key, r.Id, d.At, true)).ToList();   // le joueur en rajoute partout
                foreach (RumorRelay r in Book.Relays)
                    for (long now = d.At; now < d.At + d.Days * J; now += 7 * H)
                        if (RumorRules.At(Book, d, r, now, words) is RumorTelling t)
                        {
                            seen++;
                            Assert.True(t.Shape.IsTrue);
                            Assert.Null(teller.Ornament(d, t.Shape, r.Id, seen));
                            Assert.All(teller.Snippet(t, r.Id, seen).Lines.Where(l => l.Text.Contains("dix")), _ => Assert.Fail("un danger grossi"));
                        }
            }
        Assert.True(seen > 1000);
        Assert.Equal(new[] { "bande_passee", "caravane_pillee", "defaite", "feu_perdu", "hameau_pille" }, Book.Deeds.Where(e => e.Truth == RumorTruth.Danger).Select(e => e.Id).OrderBy(i => i));
        // Un revers ne se déforme sous aucun caractère ; les pistes n'ont pas de déformation du tout : le même texte partout, à chaque tour.
        foreach (RumorTemper temper in Enum.GetValues<RumorTemper>())
            for (ulong seed = 0; seed < 50; seed++) Assert.True(RumorRules.Pass(default, RumorForm.Loss, temper, true, new Pcg32(seed)).IsTrue);
        foreach (RumorLead l in Book.Leads)
            foreach (RumorRelay r in Book.Relays)
                for (int turn = 0; turn < 12; turn++)
                    Assert.Equal(Jeu.Value.Texts.Get(l.Text), teller.Snippet(l, r, 0, 0, RumorWhen.Always, "qui" + turn, turn).Lines[0].Text);
    }

    [Fact]
    public void Le_mot_du_joueur_court_avec_la_rumeur_puis_s_oublie()
    {
        // Un jour où le hameau l'aurait dit « grand comme une vache ».
        RumorDeed loup = Loup();
        RumorRelay village = Relay("village"), hamlet = Relay("hameau"), inn = Relay("auberge");
        long said = 5 * J + 9 * H;   // le lendemain matin, au village : « Il n'y en avait qu'un. »
        RumorShape innBefore = RumorRules.At(Book, loup, inn, 6 * J)!.Shape;
        var truth = new[] { new RumorWord(loup.Key, inn.Id, said, false) };
        Assert.False(RumorRules.At(Book, loup, inn, said - 1, truth)!.Shape.IsTrue);
        Assert.True(RumorRules.At(Book, loup, inn, said, truth)!.Shape.IsTrue);
        Assert.True(RumorRules.At(Book, loup, inn, said + RumorRules.WordDays * J - 1, truth)!.Shape.IsTrue);
        Assert.False(RumorRules.At(Book, loup, inn, said + RumorRules.WordDays * J, truth)!.Shape.IsTrue);   // la légende revient
        // Le hameau n'écoute pas l'auberge : rien n'y change ; la place du Bourg, si, quand le mot y arrive.
        Assert.Equal(RumorRules.At(Book, loup, hamlet, 6 * J)!.Shape, RumorRules.At(Book, loup, hamlet, 6 * J, truth)!.Shape);
        RumorRelay square = Relay("place");
        RumorTelling late = RumorRules.At(Book, loup, square, said + J, truth)!;
        Assert.Equal(inn.Id, late.Link!.From);
        Assert.True(late.Before.IsTrue);
        // En rajouter : plus gros, et un héros plus grand ; ce qui suit part de là.
        RumorShape boast = RumorRules.At(Book, loup, inn, said, new[] { new RumorWord(loup.Key, inn.Id, said, true) })!.Shape;
        Assert.True(boast.Degree > innBefore.Degree && boast.Hero > 0, boast.ToString());
        Assert.NotNull(village);
    }

    [Fact]
    public void Nombres_racontes_et_en_lettres()
    {
        Assert.Equal(new[] { 1, 3, 10, 30 }, Enumerable.Range(0, 4).Select(k => RumorRules.Told(1, k)));
        Assert.Equal(new[] { 4, 9, 20, 40 }, Enumerable.Range(0, 4).Select(k => RumorRules.Told(4, k)));
        Assert.Equal(100, RumorRules.Told(100, 3));
        Assert.Equal(new[] { "un", "seize", "dix-sept", "vingt et un", "quarante", "soixante et onze", "soixante-dix-sept", "quatre-vingts", "quatre-vingt-un", "quatre-vingt-dix", "quatre-vingt-onze", "quatre-vingt-dix-neuf", "cent" },
            new[] { 1, 16, 17, 21, 40, 71, 77, 80, 81, 90, 91, 99, 100 }.Select(RumorTeller.Number));
    }

    // --- Les mots ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Repliques_entieres_courtes_et_jamais_deux_fois_de_suite_la_meme()
    {
        foreach (bool female in new[] { false, true })
        {
            RumorTeller teller = Teller(female);
            foreach (RumorDeed d in Faits(3).Concat(Enumerable.Range(3, 60).Select(day => Loup(day, 1 + day % 9))))
                foreach (RumorRelay r in Book.Relays)
                    if (RumorRules.At(Book, d, r, d.At + d.Days * J - 1) is RumorTelling t)
                        for (int turn = 0; turn < 6; turn++)
                        {
                            RumorSnippet s = teller.Snippet(t, "a|b", turn);
                            Assert.InRange(s.Lines.Count, 2, 3);
                            foreach ((int _, string line) in s.Lines.Append((0, teller.Greeting(t, "a", turn))))
                            {
                                Assert.True(line.Length <= RumorTeller.MaxLine, line.Length + " : " + line);
                                string[] bubble = RumorTeller.Bubble(line).Split('\n');
                                Assert.InRange(bubble.Length, 1, 2);
                                Assert.All(bubble, b => Assert.InRange(b.Length, 1, 62));
                                Assert.Equal("«\u00a0" + line + "\u00a0»", string.Join(" ", bubble));
                                Assert.DoesNotMatch(@"[{}]|text\.v3301", line);
                                Assert.True(!char.IsLower(line[0]), line);
                                Assert.DoesNotMatch(@"[.?!] [a-zéèà]", line.Replace("… ", ""));
                                Assert.DoesNotContain(female ? "l'aventurier " : "l'aventurière", line, StringComparison.OrdinalIgnoreCase);
                            }
                            Assert.NotEqual(teller.Snippet(t, "a|b", turn + 1).Lines[0].Text, s.Lines[0].Text);
                        }
        }
        // Une liste entière avant d'en redire une.
        RumorTeller one = Teller();
        Assert.Equal(12, Enumerable.Range(0, 12).Select(k => one.Pick("open", "qui", k)).Distinct().Count());
    }

    // --- À l'oreille -------------------------------------------------------------------------------------------------------------------

    private sealed class Place2 : IWhisperStage
    {
        public readonly List<(string A, string B, double X, double Z)> List = new();
        public int Asked;
        public int Pairs { get { Asked++; return List.Count; } }
        public void Pair(int i, out string a, out string b, out double x, out double z) => (a, b, x, z) = List[i];
        public bool Together(string a, string b, out double x, out double z)
        {
            int i = List.FindIndex(p => p.A == a && p.B == b);
            (x, z) = i < 0 ? (0, 0) : (List[i].X, List[i].Z);
            return i >= 0;
        }
    }

    [Fact]
    public void Une_bribe_a_la_fois_un_temps_mort_et_le_silence_quand_il_approche()
    {
        var heard = new List<string>();
        var snippet = new RumorSnippet(new[] { (0, "Un."), (1, "Deux."), (0, "Trois.") }, "treasure.coffre_de_la_lavandiere");
        var hush = new RumorSnippet(new[] { (0, "Chut !"), (1, "Le sel.") }, null);
        var w = new RumorWhispers((_, _, _, _, _) => snippet, (_, _) => hush, (lead, who) => heard.Add(lead + " " + who));
        var stage = new Place2 { List = { ("loin", "l2", 60, 0), ("a", "b", 8, 0), ("c", "d", 11, 0) } };
        List<(double T, string Who, string Text)> Run(double from, double to, Func<double, (double X, bool Silent)> hero)
        {
            var said = new List<(double, string, string)>();
            for (double t = from; t < to; t += 0.1)
                if (w.Step(t, hero(t).Silent, hero(t).X, 0, stage) is WhisperLine l) said.Add((t, l.Speaker, l.Text));
            return said;
        }
        var first = Run(0, 30, _ => (0, false));
        Assert.Equal(new[] { ("a", "Un."), ("b", "Deux."), ("a", "Trois.") }, first.Select(f => (f.Who, f.Text)));   // la paire la plus proche, seule
        Assert.True(first[0].T >= RumorWhispers.FirstSeconds - 0.11);
        Assert.True(first[1].T - first[0].T >= RumorWhispers.LineMin - 0.11);
        Assert.Equal(new[] { "treasure.coffre_de_la_lavandiere a" }, heard);
        int asked = stage.Asked;
        Assert.Empty(Run(30, first[2].T + RumorWhispers.PauseSeconds, _ => (0, false)));   // temps mort
        Assert.Equal(asked, stage.Asked);   // et rien n'est cherché pendant ce temps
        var second = Run(first[2].T + RumorWhispers.PauseSeconds, 80, t => (t < 47 ? 0 : 6, false));   // il approche au milieu
        Assert.Equal(new[] { "Un.", "Deux.", "Chut !", "Le sel." }, second.Select(f => f.Text).Take(4));
        Assert.Single(heard);   // une piste coupée n'est pas entendue
        Assert.Empty(Run(80, 200, _ => (0, true)));   // combat, dialogue, cérémonie, scène
        Assert.Equal("Un.", Run(200, 206, _ => (0, false)).Single().Text);
        stage.List.Clear();   // ils s'en vont : la bribe s'arrête
        Assert.Empty(Run(206, 240, _ => (0, false)));
        Assert.False(w.Active);
    }

    // --- Dans l'aventure --------------------------------------------------------------------------------------------------------------

    /// <summary>La partie d'essai du Bourg (niveau 25, chapitres 1 à 4 finis), trois exploits datés d'il y a deux jours, le héros à cette place.</summary>
    private static string Partie(double x, double z, string folder)
    {
        JsonNode root = JsonNode.Parse(Essai.Value)!;
        JsonNode hero = root["data"]!["character"]!;
        long day = Jour(Essai.Value);
        string[] dated = { "croc_gris", "gardien_de_la_grotte", "machefer_livre" };
        List<string> ids = hero["chronicle"]!["entries"]!.AsArray().Select(e => (string)e!["id"]!).ToList();
        var entries = new JsonArray();
        foreach (string id in ids.Except(dated)) entries.Add(new JsonObject { ["id"] = id });
        foreach (string id in ids.Intersect(dated)) entries.Add(new JsonObject { ["id"] = id, ["day"] = day - 2 });
        hero["chronicle"]!["since"] = day - 3;
        hero["chronicle"]!["entries"] = entries;
        root["data"]!["resume"]!["position"] = new JsonObject { ["at"] = new JsonArray(x, z), ["facing"] = new JsonArray(0, 1) };
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "partie.json");
        File.WriteAllText(path, root.ToJsonString());
        return path;
    }

    private static long Jour(string save) => new WorldClock(50).At(SaveJsonReader.Read(save).Save!.WorldTick).Day;

    private static readonly Lazy<string> Essai = new(() => EssaiSave.Build(DataDirectory, Scenarios, "bourg").Text);

    private static void Avec(double x, double z, Action<AdventureSession, string> test)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3301_" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Partie(x, z, folder);
            AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
            a.Advance(0.05);
            Assert.Equal(25, a.World.Level);
            test(a, path);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Quoi_de_neuf_apres_les_reponses_de_l_histoire_et_rien_dans_la_sauvegarde()
    {
        Avec(1.9, -3.9, (a, path) =>   // à côté d'Aldric, au gué
        {
            a.World.Talk("npc.archer_garde", out _);   // première rencontre : il a mieux à dire
            Assert.DoesNotContain("Quoi de neuf ?", a.DialogueAnswers);
            a.CloseDialogue();
            a.World.Talk("npc.archer_garde", out DialogueView? view);
            Assert.Equal(new[] { "Et tes flèches ?", "J'ai abattu Croc-Gris, au pré.", "Quoi de neuf ?" }, a.DialogueAnswers);
            a.Save();
            string before = File.ReadAllText(path);
            string greeting = a.DialogueText!;
            Assert.Equal(DialogueRefusal.NoSuchChoice, a.Choose(3));
            Assert.Equal(DialogueRefusal.None, a.Choose(2));
            Assert.Matches("^.+ : « .*l'aventurier.* »", a.DialogueText!.ToLowerInvariant());
            RumorTelling told = a.RumorsAt(a.RumorsBook!.Relay("village")!)[0];
            Assert.False(told.Shape.IsTrue);
            Assert.Equal(new[] { "Non. Voilà comment c'était, pour de vrai.", "Et encore, ce n'est pas tout…", "Et à part ça ?", "Revenons à nos affaires." }, a.DialogueAnswers);
            a.Choose(0);   // la vérité, en un mot
            Assert.True(a.RumorsAt(told.Relay).Single(t => t.Deed.Key == told.Deed.Key).Shape.IsTrue);
            Assert.Equal(new[] { "Et à part ça ?", "Revenons à nos affaires." }, a.DialogueAnswers);
            while (a.DialogueAnswers.Count > 1) a.Choose(a.DialogueAnswers.Count - 2);   // jusqu'à la piste
            Assert.Matches("« .+ C'est .+ d'ici\\..* »$", a.DialogueText!);
            a.Choose(0);
            Assert.Equal(greeting, a.DialogueText);   // rien de l'histoire n'a bougé
            Assert.Equal(view!.Node, a.Dialogue!.Node);
            a.Save();
            JsonNode was = JsonNode.Parse(before)!, now = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(was["schemaVersion"]!.ToJsonString(), now["schemaVersion"]!.ToJsonString());
            Assert.Equal(was["data"]!.ToJsonString(), now["data"]!.ToJsonString());   // aucun format nouveau, rien de gardé
            a.Choose(1);   // et ses réponses mènent toujours où elles menaient
            Assert.NotEqual(view.Node, a.Dialogue?.Node);
        });
    }

    [Fact]
    public void Au_chargement_les_faits_dates_se_racontent_de_meme()
    {
        Avec(1.9, -3.9, (a, path) =>
        {
            List<string> Dit(AdventureSession s) => s.RumorsBook!.Relays.SelectMany(r => s.RumorsAt(r).Select(t => r.Id + " " + t.Deed.Key + " " + t.Shape + " " + t.Arrived)).ToList();
            List<string> said = Dit(a);
            Assert.True(said.Count >= 8);
            a.Save();
            AdventureSession again = AdventureSession.Load(DataDirectory, Scenarios, path);
            again.Advance(0.05);
            Assert.Equal(said, Dit(again));
        });
    }

    private static object? Prive(object o, string method, params object?[] args) =>
        o.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(o, args);

    [Fact]
    public void Une_chasse_un_salut_une_bribe_et_un_client_a_l_etal()
    {
        Avec(-60, -50, (a, _) =>
        {
            int known = a.RumorDeeds().Count;
            for (int i = 0; i < 3; i++)   // trois loups près de la ferme, comptés comme le bestiaire les compte
            {
                Prive(a.World, "CountVictory", null, "loup");
                a.Advance(0.05);
            }
            RumorDeed hunt = a.RumorDeeds().Single(d => d.Form == RumorForm.Beast);
            Assert.Equal((known + 1, 3, "champs", a.World.Zone.Time.Day), (a.RumorDeeds().Count, hunt.Count, hunt.Place, hunt.Day));
            Prive(a.World, "CountVictory", null, "chauve_souris_grotte");   // de cela, personne ne parle
            a.Advance(0.05);
            Assert.Equal(known + 1, a.RumorDeeds().Count);
            // Un salut sur quatre reste ordinaire ; les autres parlent de lui. Rien là où l'on ne sait rien.
            List<string?> greetings = Enumerable.Range(0, 40).Select(i => a.RumorGreeting("habitant/" + i, -25, -8, i)).ToList();
            Assert.InRange(greetings.Count(g => g is null), 2, 20);
            Assert.Null(a.RumorGreeting("habitant/1", 600, 600, 0));
            Assert.True(a.RumorKnownAt(-25, -8));
            // L'entrée des clients de l'étal : une phrase, la même toute l'heure, ou rien.
            string? line = a.RumorLine("client/boulangerie/12", -25, -8);
            Assert.NotNull(line);
            Assert.Equal(line, a.RumorLine("client/boulangerie/12", -25, -8));
            Assert.InRange(line!.Length, 10, RumorTeller.MaxLine);
            Assert.Null(a.RumorLine("client/boulangerie/12", 600, 600));
            Assert.Null(a.RumorLine("", -25, -8));
            // Une bribe sur trois est la piste du jour.
            Assert.Equal(new[] { true, true, false, true, true, false }, Enumerable.Range(0, 6).Select(i => a.RumorTalk("h1", "h2", -25, -8, i)!.Lead is null));
            Assert.False(a.RumorsSilent);
            Assert.Equal(a.RumorTalk("h1", "h2", -25, -8, 0)!.Lines, a.RumorTalk("h2", "h1", -25, -8, 0)!.Lines);
        });
    }

    [Fact]
    public void Une_piste_suivie_jusqu_au_bout_est_reconnue_une_fois()
    {
        const string key = "treasure.coffre_de_la_lavandiere";
        Avec(-9, -22.2, (a, _) =>
        {
            RumorLead lead = a.RumorsBook!.Leads.Single(l => l.Key == key);
            Assert.Equal(RumorWhen.Always, a.World.LeadOpens(lead));
            a.HearLead(key, "habitant/maison1/0");
            Assert.Equal(DiscoveryRefusal.None, a.World.OpenTreasure("coffre_de_la_lavandiere", out DiscoveryNotice? _));
            Assert.Equal(RumorWhen.Closed, a.World.LeadOpens(lead));   // trouvée : on n'en parle plus
            Assert.DoesNotContain(a.RumorsBook.Relays, r => a.LeadAt(r)?.Lead.Key == key);
            string said = a.RumorGreeting("habitant/maison3/0", -25, -8, 0)!;   // un mot, au même lieu
            Assert.Contains("Coffre de la lavandière", said);
            Assert.DoesNotContain("Coffre de la lavandière", a.RumorGreeting("habitant/maison3/0", -25, -8, 1) ?? "");
        });
        Avec(1.9, -3.9, (a, _) =>   // donnée par Aldric : c'est lui qui en parle, à « Quoi de neuf ? »
        {
            a.World.Talk("npc.archer_garde", out DialogueView? _);
            a.CloseDialogue();
            a.HearLead("stone.pierre_des_sept_couronnes", "npc.archer_garde");   // hors catalogue : jamais reconnue
            a.HearLead(key, "npc.archer_garde");
            System.Reflection.FieldInfo hero = typeof(WorldSession).GetField("_character", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var found = (SavedCharacter)hero.GetValue(a.World)!;
            hero.SetValue(a.World, found.WithExploration(found.Exploration.WithDone(key)));   // ouvert, loin d'ici
            Assert.Null(a.RumorGreeting("habitant/maison3/0", 600, 600, 0));
            a.World.Talk("npc.archer_garde", out DialogueView? _);
            a.Choose(a.DialogueAnswers.Count - 1);
            Assert.Contains("Coffre de la lavandière", a.DialogueText);
            Assert.Equal(new[] { "Et à part ça ?", "Revenons à nos affaires." }, a.DialogueAnswers);
            a.Choose(1);
            a.Choose(a.DialogueAnswers.Count - 1);
            Assert.DoesNotContain("Coffre de la lavandière", a.DialogueText);
        });
    }

    [Fact]
    public void Le_lieu_d_essai_parle_deja_de_lui()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3301_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "partie.json");
            File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, EssaiSave.RumorPlace).Text);
            AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
            a.Advance(0.05);
            Assert.InRange(a.World.Zone.Time.Minute, 19 * H + 20, 19 * H + 25);
            foreach (string relay in new[] { "auberge", "place", "village", "hameau" }) Assert.Equal(3, a.RumorsAt(a.RumorsBook!.Relay(relay)!).Count);
            Assert.NotNull(a.RumorTalk("h1", "h2", -1101, -32, 0));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Une piste comptée ne se dit que si elle sera vraie avant la fin de la nuit : la créature rare vient bien, à l'heure dite.</summary>
    [Fact]
    public void Une_creature_rare_est_annoncee_le_bon_jour_a_la_bonne_heure()
    {
        AdventureSession a = Jeu.Value.A;
        NamedRare rare = a.Rares!.ById("l_affame")!;
        RumorLead lead = Book.Leads.Single(l => l.Key == "rare.l_affame");
        Assert.Equal(RumorWhen.Closed, a.World.LeadOpens(lead));   // niveau 1 : trop tôt, il n'en saura rien
        Avec(1.9, -3.9, (b, _) =>
        {
            WorldTime now = b.World.Zone.Time;
            foreach (RumorLead l in Book.Leads.Where(l => l.Kind == "rare"))
            {
                NamedRare r = b.Rares!.ById(l.Target)!;
                bool comes = RareRules.Rolls(r.Zone, RareRules.Occasion(now), r) && b.World.RareUnlocked(r) && !b.World.RareSlain(r) && Enumerable.Range(0, (int)((RareRules.Occasion(now) + 1) * J + 5 * H - now.Day * J - now.Minute) / 10)
                    .Select(k => now.Day * J + now.Minute + k * 10L).Select(m => new WorldTime(m / J, (int)(m % J)))
                    .Any(t => RareRules.Moment(r.When, t.Phase, WorldWeather.At(r.Zone, t).Kind, b.World.SeasonIndex, false));
                RumorWhen when = b.World.LeadOpens(l);
                if (!comes) Assert.Equal(RumorWhen.Closed, when);
                if (when is RumorWhen.Dusk) Assert.Contains("dusk", r.When.Phases);
                if (when is RumorWhen.Night) Assert.True(r.When.Phases.Count == 0 || r.When.Phases.Contains("night"));
            }
        });
        Assert.Contains("dusk", rare.When.Phases);
    }

    // --- Relecture indépendante de la PR #453 -------------------------------------------------------------------------------------------

    private static readonly WorldClock Horloge = new(50);

    /// <summary>Les Vallons au niveau 25, tous les passages ouverts, ce que les pistes supposent déjà su et trouvé ; rien de ce qu'elles montrent.</summary>
    private static WorldSession Vallons(long minute, long? utc = null)
    {
        long xp = 0;
        while (V11TestData.Progression.LevelFor(xp) < 25) xp += 500;
        string[] facts = Book.Leads.SelectMany(l => l.Facts).Append("fact.v323.machefer.verdict").Distinct().ToArray();
        ExplorationBook exploration = Jeu.Value.A.Exploration!;
        string[] found = Book.Leads.Select(l => exploration.Of(l.Key)).OfType<EdS.Data.Exploration.Discovery>().SelectMany(d => d.Conditions.Requires).Distinct().ToArray();
        Assert.DoesNotContain(Book.Leads, l => found.Contains(l.Key));   // aucune piste n'en suppose une autre
        SavedCharacter hero = V11TestData.Hero().WithXp(xp).WithStory(new SavedStory(facts, new Dictionary<string, QuestProgress>()))
            .WithExploration(new SavedExploration(found, Array.Empty<KeyValuePair<string, int>>()));
        ZoneDefinition zone = V11TestData.Zone();
        var w = new WorldSession(new WorldSave(zone.Id, WorldEventSchedule.TickAt(Horloge, minute), 0,
                zone.Passages.Select(p => zone.PassageKey(p.Id)).Append(PlayerCharacters.PlacesKey), hero),
            zone, ShippedData, V11TestData.Progression, V11TestData.ItemsCatalog, V11TestData.Book(zone), seasons: utc is null ? null : Jeu.Value.A.World.Seasons, civilUtcSeconds: utc);
        w.UseExploration(exploration);
        w.UseRares(Jeu.Value.A.Rares);
        w.UseFishing(Jeu.Value.A.World.FishingBook);
        for (int i = 0; i < 3; i++) w.Step();
        return w;
    }

    /// <summary>Chacune des 38 pistes a un moment du monde où elle se dit ; celles qui sont comptées, à un jour trouvé par les règles du jeu elles-mêmes.</summary>
    [Fact]
    public void Chaque_piste_s_ouvre_au_moins_une_fois()
    {
        const string zone = "zone.vallons";
        var days = new Dictionary<long, WorldSession>();
        WorldSession Day(long day) => days.TryGetValue(day, out WorldSession? w) ? w : days[day] = Vallons(day * J + 5 * H);
        var opened = new List<string>();
        foreach (RumorLead l in Book.Leads.Where(l => l.Kind != "event"))
        {
            Func<WorldTime, int, bool> holds;
            Func<long, bool> drawn = _ => true;
            if (l.Kind == "rare")
            {
                NamedRare r = Jeu.Value.A.Rares!.ById(l.Target)!;
                drawn = day => RareRules.Rolls(zone, day, r);
                holds = (t, season) => RareRules.Moment(r.When, t.Phase, WorldWeather.At(zone, t).Kind, season, false);
            }
            else if (l.Kind == "contest") holds = (t, _) => t.Day % Jeu.Value.A.World.FishingBook!.Contest!.EveryDays == Jeu.Value.A.World.FishingBook!.Contest!.Day && t.Minute == 10 * H - 10;
            else
            {
                DiscoveryConditions c = Jeu.Value.A.Exploration!.Of(l.Key)!.Conditions;
                holds = (t, season) => Discoveries.Hold(c, t.Phase, WorldWeather.At(zone, t).Kind, season, false, SavedExploration.Empty, requires: false);
            }
            // Le moment et le pas suivant : de 5 h à 5 h, à la saison du monde de ce jour.
            long found = Enumerable.Range(1, 800).FirstOrDefault(day => drawn(day) && Enumerable.Range(0, 143).Any(k =>
            {
                long m = day * (long)J + 5 * H + k * 10;
                int season = WorldCalendar.SeasonIndexOf(day);
                return holds(new WorldTime(m / J, (int)(m % J)), season) && (l.Kind == "contest" || holds(new WorldTime((m + 10) / J, (int)((m + 10) % J)), season));
            }));
            Assert.True(found > 0, l.Key + " : aucun jour");
            RumorWhen when = Day(found).LeadOpens(l);
            Assert.True(when != RumorWhen.Closed, $"{l.Key} : fermée le jour {found}");
            opened.Add(l.Key);
        }
        // Les dangers : annoncés, puis en cours, puis plus rien.
        foreach (RumorLead l in Book.Leads.Where(l => l.Kind == "event"))
        {
            WorldEventDefinition e = V11TestData.Zone().EventOf(l.Target)!;
            bool fire = e.Kind == WorldEventKind.Fire;
            long? utc = fire ? EssaiSave.SummerProbe : null;
            EventOccurrence o = WorldEventSchedule.Next(zone, zone, e, 2 * J)!;
            Assert.Equal(RumorWhen.Closed, Vallons(o.AnnounceAt - 30, utc).LeadOpens(l));
            Assert.Equal(RumorWhen.Today, Vallons(o.AnnounceAt + e.AnnounceMinutes / 2, utc).LeadOpens(l));
            Assert.Equal(RumorWhen.Now, Vallons(o.StartAt + 2, utc).LeadOpens(l));
            if (fire) Assert.Equal(RumorWhen.Closed, Vallons(o.StartAt + 2, EssaiSave.WinterProbe).LeadOpens(l));   // hors saison, il n'a pas lieu : on n'en dit rien
            opened.Add(l.Key);
        }
        Assert.Equal(Book.Leads.Select(l => l.Key).OrderBy(k => k, StringComparer.Ordinal), opened.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(38, opened.Count);
    }

    [Fact]
    public void Le_feu_aux_champs_se_crie_au_village()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3301_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "partie.json");
            File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, EssaiSave.FirePlace, EssaiSave.SummerProbe).Text);
            AdventureSession a = AdventureSession.LoadAt(DataDirectory, Scenarios, path, EssaiSave.SummerProbe);
            for (int i = 0; i < 1200 && a.World.FieldFireNow is null; i++) a.Advance(0.5);
            Assert.NotNull(a.World.FieldFireNow);
            foreach (string relay in new[] { "champs", "village" })
            {
                (RumorLead lead, RumorWhen when) = a.LeadAt(a.RumorsBook!.Relay(relay)!)!.Value;
                Assert.Equal(("event.incendie_champ", RumorWhen.Now), (lead.Key, when));
            }
            RumorSnippet said = a.RumorTalk("h1", "h2", -62, -16, 0)!;   // un danger passe avant toute nouvelle
            Assert.Equal("Ça brûle aux champs ! Des seaux, vite !", said.Lines[0].Text);
            Assert.EndsWith("C'est maintenant.", said.Lines[1].Text);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void La_journee_d_etal_se_raconte_encore_le_lendemain()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3301_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            JsonNode root = JsonNode.Parse(EssaiSave.Build(DataDirectory, Scenarios, "etal").Text)!;
            JsonNode stall = root["data"]!["character"]!["stalls"]!["rented"]!["boulangerie"]!;
            long day = (long)stall["day"]!;
            stall["sold"] = 3;   // trois pièces vendues en personne, puis minuit approche
            stall["earned"] = 30;
            root["data"]!["worldTick"] = WorldEventSchedule.TickAt(Horloge, day * J + J - 2);
            string path = Path.Combine(folder, "partie.json");
            File.WriteAllText(path, root.ToJsonString());
            AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
            a.Advance(0.05);
            string key = "etal@" + day;
            Assert.Contains(a.RumorDeeds(), d => d.Key == key);
            for (int i = 0; i < 60; i++) a.Advance(0.5);
            Assert.Equal(day + 1, a.World.Zone.Time.Day);
            Assert.Equal(0, a.World.StallsState.Of("boulangerie")!.Sold);   // la sauvegarde l'a oublié
            RumorDeed held = a.RumorDeeds().Single(d => d.Key == key);      // le Bourg, non
            RumorRelay square = a.RumorsBook!.Relay("place")!;
            Assert.NotNull(RumorRules.At(a.RumorsBook, held, square, (day + 1) * J + 12 * H));
            Assert.Null(RumorRules.At(a.RumorsBook, held, square, (day + held.Days) * (long)J + J));   // puis, trois jours après, lui aussi
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Une_creature_rare_est_du_cote_ou_elle_vient_vraiment()
    {
        AdventureSession a = Jeu.Value.A;
        var winds = new Dictionary<string, double> { ["au nord"] = 0, ["au nord-est"] = 45, ["à l'est"] = 90, ["au sud-est"] = 135, ["au sud"] = 180, ["au sud-ouest"] = 225, ["à l'ouest"] = 270, ["au nord-ouest"] = 315 };
        RumorTeller teller = Teller();
        int seen = 0;
        foreach (RumorLead l in Book.Leads.Where(l => l.Kind == "rare"))
        {
            GroundVector den = Jeu.Value.Zone.Populations.Single(p => p.Creature == a.Rares!.ById(l.Target)!.Creature).Template.Placement!.Position;
            double x = den.X.Raw / 1e4, z = den.Z.Raw / 1e4;
            Assert.Equal((x, z), a.LeadTo(l));
            foreach (RumorRelay r in l.From.Select(Relay))
            {
                string said = teller.Direction(r, a.LeadTo(l).X, a.LeadTo(l).Z);
                double away = Math.Sqrt(Math.Pow(x - r.X, 2) + Math.Pow(z - r.Z, 2));
                if (said == "C'est tout près d'ici.") { Assert.True(away < RumorTeller.NearMeters, l.Key + " de " + r.Id); continue; }
                double told = winds[Regex.Match(said, "^C'est (.+) d'ici\\.$").Groups[1].Value], real = Math.Atan2(x - r.X, z - r.Z) * 180 / Math.PI;
                double gap = Math.Abs(((told - real) % 360 + 540) % 360 - 180);
                Assert.True(gap <= 22.51, $"{l.Key} vu de {r.Id} : « {said} », à {gap:0}° du vrai");
                seen++;
            }
        }
        Assert.True(seen >= 9);
        RumorLead ronce = Book.Leads.Single(l => l.Key == "rare.mere_ronce");
        Assert.Equal("C'est à l'ouest d'ici.", teller.Direction(Relay("foret"), a.LeadTo(ronce).X, a.LeadTo(ronce).Z));
    }

    [Fact]
    public void On_ne_se_detourne_pas_de_son_ouvrage_et_on_se_tait_derriere_une_fenetre()
    {
        LifePose Pose(VillagerActivity activity, bool moving = false, bool hidden = false) => new(0, 0, 0, activity, LifePlace.Work, moving, hidden);
        foreach (double away in new[] { 3.0, 6.9, 9.0, 11.0 })
        {
            Assert.False(VillageLife.LooksAtPlayer(Pose(VillagerActivity.Gather), away, VillageLife.KnownRange));
            Assert.False(VillageLife.LooksAtPlayer(Pose(VillagerActivity.Talk, moving: true), away, VillageLife.KnownRange));
            Assert.False(VillageLife.LooksAtPlayer(Pose(VillagerActivity.Talk, hidden: true), away, VillageLife.KnownRange));
            Assert.True(VillageLife.LooksAtPlayer(Pose(VillagerActivity.Talk), away, VillageLife.KnownRange));
            Assert.Equal(away <= VillageLife.AttentionRange, VillageLife.LooksAtPlayer(Pose(VillagerActivity.Talk), away));
        }
        Assert.False(VillageLife.LooksAtPlayer(Pose(VillagerActivity.Talk), 11.5, VillageLife.KnownRange));
        Avec(-60, -50, (a, _) =>
        {
            Assert.False(a.RumorsSilent);
            foreach ((string window, object open, object? shut) in new (string, object, object?)[] { ("Shop", "merchant.epicerie", null), ("GuildOpen", true, false), ("FeastStallOpen", true, false),
                ("ArenaOpen", true, false), ("StallOpen", "boulangerie", null), ("ChronicleOpen", true, false) })
            {
                System.Reflection.PropertyInfo p = typeof(AdventureSession).GetProperty(window)!;
                p.SetValue(a, open);
                Assert.True(a.RumorsSilent, window);
                p.SetValue(a, shut);
                Assert.False(a.RumorsSilent, window);
            }
        });
    }
}
