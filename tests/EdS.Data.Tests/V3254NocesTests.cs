using System.Text;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.4 (« Des noces au Bourg », docs/PLAN_MARIAGE.md, décisions de Damien du 28 décembre 2026) : la quête jouée de bout en bout par tous
/// ses chemins (à qui la lettre a été remise, le témoin, les pièces de sa main, de l'artisan ou du bourg), la partie rechargée de sa sauvegarde à
/// chaque étape ; la cérémonie interrompue à chaque réplique ; un incendie à l'heure des vœux, un joueur absent, haï, occupé ailleurs ; la fête ;
/// les lieux d'essai. Personne ne peut rater ni bloquer la noce.
/// </summary>
[Trait("Category", "World")]
public sealed class V3254NocesTests : IDisposable
{
    private const string Quest = EssaiSave.WeddingQuest, Feast = EssaiSave.WeddingFeast, Accord = EssaiSave.WeddingAccord, P = "text.v3254.", F = "fact.v325.noces.";
    private const string Married = F + "maries";
    private const string Anselme = "npc.pretre", Her = "npc.maitresse_guilde", Him = "npc.capitaine", Aldric = "npc.archer_garde", Thibaut = "npc.thibaut", Provost = "npc.v3246b.prevot";
    private const int Morning = 10 * 60, Vows = 14 * 60 + 20;

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly (string Stall, string Item, int Count)[] Pieces =
    {
        ("boulangerie", "item.piece_montee", 1), ("lapidaire", "item.alliance_au_cristal", 2), ("menuiserie", "item.meuble_banc", 2), ("forge_armurerie", "item.fer_a_cheval", 2),
        ("officine", "item.elixir_de_vigueur", 2), ("poissonnerie", "item.poisson_fume", 6), ("comptoir", "item.lingot_de_cuivre", 1),
    };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3254_" + Guid.NewGuid().ToString("N"));

    public V3254NocesTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly Lazy<StoryBook> Shipped = new(() => V11TestData.Book(V3252TestData.Zone.Value));

    private static StoryBook Story => Shipped.Value;

    internal static readonly string[] Prepared = { F + "accord", F + "temoin", F + "aldric_prevenu", F + "thibaut_prevenu", F + "piece_montee", F + "alliances", F + "bancs", F + "annoncees" };

    /// <summary>Un héros de rang G, « La lettre de trente ans » finie.</summary>
    internal static SavedCharacter Hero(bool hers = true, IEnumerable<string>? facts = null, string? step = null, IDictionary<string, QuestProgress>? quests = null,
        IReadOnlyDictionary<string, long>? held = null, int reputation = 0, long money = 5_000, bool pieces = false)
    {
        var q = new Dictionary<string, QuestProgress>(quests ?? new Dictionary<string, QuestProgress>());
        foreach (string id in new[] { "quest.reveil", "quest.premier_contrat", "quest.tour_silencieuse", "quest.tour_et_camp", "quest.fleches_perdues", "quest.garde_de_nuit", "quest.v257.sous_les_paves", "quest.prime_du_borgne", "quest.v323.proces_de_machefer", "quest.v27.ronde_du_capitaine", EssaiSave.LetterQuest }) q.TryAdd(id, new QuestProgress(QuestProgress.Done));
        if (step != null) q[Quest] = new QuestProgress(step);
        string[] known =
        {
            "fact.met.capitaine", "fact.met.maitresse_guilde", "fact.met.pretre", "fact.met.thibaut", "fact.met.archer_garde", "fact.ch1.contrat.berenger", "fact.ch1.maitresse.berenger",
            "fact.v323.machefer.verdict", "fact.ch4.chef.livre", "fact.ch4.capitaine.chef", "fact.v325.lettre.remise", "fact.v325.lettre.capitaine", "fact.v325.lettre.brunehilde",
            "fact.v325.nuit.capitaine", "fact.v325.nuit.brunehilde", "fact.v325.demande", hers ? "fact.v325.brunehilde.d_abord" : "fact.v325.capitaine.d_abord",
        };
        ItemStack[] bag = pieces ? Pieces.SelectMany(p => EchoppesTestData.Stacks(p.Item, p.Count)).ToArray() : Array.Empty<ItemStack>();
        SavedCharacter hero = V11TestData.Hero(money, bag).WithXp(V11TestData.Progression.XpToLevel[17]).WithStory(new SavedStory(known.Concat(facts ?? Array.Empty<string>()), q,
            guild: new SavedGuildCard("g", titles: new[] { "title.guilde.recrue" }), festivals: held,
            reputation: reputation == 0 ? null : new Dictionary<string, int> { ["guard"] = reputation, ["villagers"] = reputation }));
        SavedStalls made = SavedStalls.Empty;
        if (pieces) foreach ((_, string item, int count) in Pieces) made = made.WithMade(item, ItemQuality.Normal, count);
        return hero.WithStalls(made);
    }

    /// <summary>La partie : toujours reprise de sa sauvegarde, à côté d'un PNJ, à un jour et une heure donnés, là où il est vraiment.</summary>
    internal sealed class Game
    {
        private readonly string _path;
        private SavedCharacter _hero;
        public AdventureSession A = null!;

        public Game(string folder, SavedCharacter hero)
        {
            _path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            _hero = hero;
        }

        private void Open(string zone, string safe, long day, int minute, GroundVector? at)
        {
            var resume = new SavedResume(safe, null, at is GroundVector p ? new SavedResumePosition(p, new GroundVector(Fixed.Zero, Fixed.FromInt(1))) : null);
            SaveStore.Write(_path, new WorldSave(zone, EssaiSave.TickAt((int)day, minute), 0, new[] { PlayerCharacters.PlacesKey }, _hero).WithResume(resume));
            A = AdventureSession.Load(DataDirectory, Scenarios, _path);
            A.Advance(0.05);
        }

        /// <summary>Écrit la partie, la relit, et la reprend à portée de <paramref name="npc"/>.</summary>
        public Game At(string npc, long day, int minute)
        {
            if (A != null) Keep();
            Open(AdventureSession.ZoneId, "place_du_village", day, minute, null);
            Npc n = Story.Npc(npc);
            string zone = A!.World.NpcZone(n) ?? AdventureSession.ZoneId;
            GroundVector there = A.World.NpcPosition(n);
            string safe = zone switch { "zone.auberge" => "coin_du_feu", "zone.guilde" => "salle_commune", "zone.chapelle" => "choeur", _ => "place_du_village" };
            foreach ((int dx, int dz) in new[] { (15, 0), (0, -15), (-15, 0), (0, 15), (12, -12), (-12, -12), (12, 12), (-12, 12) })
            {
                Open(zone, safe, day, minute, new GroundVector(there.X + Fixed.FromRaw(dx * 1000), there.Z + Fixed.FromRaw(dz * 1000)));
                if (N.CanReach(npc)) return this;
            }
            throw new Xunit.Sdk.XunitException($"{npc} n'est pas à portée le jour {day} à {minute / 60} h {minute % 60:00} ({zone}, {there}, zone ouverte {A.World.Definition?.Id}, fête {A.World.Festival?.Id}, moi {A.World.Zone.Engine.View(A.World.CombatantId).Position}, là {A.World.NpcPosition(n)}).");
        }

        /// <summary>La sauvegarde, relue par le vrai lecteur et réécrite à l'identique, devient la partie suivante.</summary>
        public SavedCharacter Keep()
        {
            A.Save();
            SaveLoadResult read = SaveJsonReader.ReadFile(_path);
            Assert.True(read.IsValid, read.Report.ToString());
            Assert.Equal(File.ReadAllText(_path, Encoding.UTF8), SaveJsonReader.Write(read.Save!));
            return _hero = read.Save!.Character!;
        }

        public Narrative N => A.World.Narrative!;
        public string? Step => N.CurrentStep(Quest)?.Id;

        public DialogueView Open(string npc)
        {
            Assert.Equal(DialogueRefusal.None, A.World.Talk(npc, out DialogueView? view));
            return view!;
        }

        /// <summary>Parle à <paramref name="npc"/>, lit <paramref name="text"/>, donne les réponses, ferme et laisse passer quelques ticks.</summary>
        public Game Say(string npc, string text, params string[] answers)
        {
            DialogueView view = Open(npc);
            Assert.Equal(P + text, view.Text);
            foreach (string answer in answers) view = Answer(view, answer);
            N.Close();
            A.Advance(0.6);
            return this;
        }

        public DialogueView Answer(DialogueView view, string answer)
        {
            DialogueOption? o = view.Options.FirstOrDefault(x => x.Text == P + answer);
            Assert.True(o != null, $"« {answer} » absente de {view.Node} : {string.Join(", ", view.Options.Select(x => x.Text))}");
            Assert.Equal(DialogueRefusal.None, A.World.Choose(o!.Index, out DialogueView? next, out _));
            return next ?? view;
        }

        public string Journal => A.Journal().Single(j => j.Id == Quest).Step!;
    }

    private static readonly string[] Ceremony =
    {
        "voeux.ouvrir.oui", "voeux.cortege.bras", "voeux.avancer", "voeux.places.taire", "voeux.alliances.tendre", "voeux.lui.a_vous", "voeux.elle.a_vous", "voeux.elle.suite", "voeux.mot.emu", "voeux.apres.suite", "voeux.fin.vive",
    };

    private static string[] CeremonyWith(string walk, string word) => Ceremony.Select(a => a == "voeux.cortege.bras" ? "voeux.cortege." + walk : a == "voeux.mot.emu" ? "voeux.mot." + word : a).ToArray();

    // --- De bout en bout -------------------------------------------------------------------------------------------------------------------

    public enum Way { Hand, Artisan, Village }

    [Theory]
    [InlineData(true, "thibaut", Way.Hand, "emu", 0)]
    [InlineData(false, "aldric", Way.Artisan, "drole", 0)]
    [InlineData(true, "aldric", Way.Village, "solennel", -900)]   // haï de tous, sans le sou, les mains vides : la noce a lieu quand même
    public void De_bout_en_bout_rechargee_a_chaque_etape(bool hers, string witness, Way way, string word, int reputation)
    {
        Game g = new Game(_folder, Hero(hers, reputation: reputation, money: way == Way.Village ? 0 : 5_000, pieces: way == Way.Hand));
        long xp = Xp(g.At(Her, 20, 16 * 60));
        g.Say(Her, "brunehilde.offre", "brunehilde.offre.accepter", "brunehilde.accepte.partir");
        Assert.Equal("anselme", g.Step);
        g.At(Her, 20, 16 * 60 + 5).Say(Her, "brunehilde.pas_encore");
        g.At(Him, 20, 17 * 60).Say(Him, "capitaine.pas_encore");
        g.At(Anselme, 21, Morning).Say(Anselme, "anselme.demande", "anselme.demande.plus_tard");
        g.At(Anselme, 21, Morning + 5).Say(Anselme, "anselme.demande", "anselme.demande.oui", "anselme.accord.preparer", "anselme.liste.et_apres", "anselme.embellir.partir");
        Assert.Equal(("temoin", 21L, -1L), (g.Step, g.N.ContestDay(Accord), g.N.ContestDay(Feast)));
        g.At(Him, 21, 11 * 60).Say(Him, "capitaine.temoin", "capitaine.temoin.reflechir");
        g.Say(Him, "capitaine.temoin", "capitaine.temoin." + witness, "capitaine.choix.partir");
        Assert.Equal(witness, g.Step);   // le journal ne montre que le témoin choisi
        string who = witness == "aldric" ? Aldric : Thibaut;
        (double X, double Z) star = (g.A.Objective!.X, g.A.Objective.Z);
        GroundVector him = g.A.World.NpcPosition(Story.Npc(who));
        Assert.Equal((him.X.Raw / 1e4, him.Z.Raw / 1e4), star);
        g.Say(Him, "capitaine.prepa");
        g.At(who, 21, 11 * 60 + 30).Say(who, witness + ".temoin", witness + ".temoin." + (witness == "aldric" ? "rien" : "sans_ordre"), witness + ".temoin.partir");
        Assert.Equal("gateau", g.Step);
        bool hated = reputation < 0;   // la garde ne lui parle que pour une quête en cours (décision du 8 novembre 2026)
        if (!hated)
        {
            Assert.NotEqual("v3254_temoin", g.Open(who).Node);
            g.N.Close();
        }
        g.At(Anselme, 21, 12 * 60 + 30);
        Assert.Equal(P + "anselme.manque", g.Open(Anselme).Text);
        Assert.DoesNotContain(g.N.Open!.Options, o => o.Text == P + "anselme.pret.oui");
        g.N.Close();

        // Les pièces.
        long money = g.A.World.Money;
        if (way != Way.Village)
        {
            g.At(Provost, 21, 15 * 60);
            StallsBook stalls = g.A.StallsBook!;
            Assert.Equal(P + "grand.from", Assert.Single(g.A.World.GrandOrders).From);
            foreach ((string stall, _, _) in way == Way.Hand ? Pieces : Pieces.Take(3))
            {
                Assert.Equal(StallRefusal.None, way == Way.Hand ? g.A.World.DeliverGrandPart("noces", stall, out _) : g.A.World.BuyGrandPart("noces", stall, out _));
                Assert.Equal(StallRefusal.AlreadyThere, g.A.World.BuyGrandPart("noces", stall, out _));   // une seule fois
                g.A.Advance(0.2);
            }
            Assert.Equal(money + (way == Way.Hand ? 1_200 + 870 : -740), g.A.World.Money);
        }
        else
        {
            g.At(Him, 22, Morning);
            Assert.Equal("gateau", g.Step);
            g.At(Him, 23, Morning);   // deux jours après l'accord, où que soit le joueur
            g.A.Advance(0.6);
            Assert.True(g.N.Knows(F + "village"));
            Assert.Equal(0, g.A.World.Money);
        }
        g.A.Advance(0.6);
        Assert.Equal("annoncer", g.Step);
        long said = way == Way.Village ? 24 : 22;
        g.At(Anselme, said, Morning);
        Assert.Equal(P + (way == Way.Village ? "anselme.pret.village" : "anselme.pret"), g.Open(Anselme).Text);
        g.N.Close();
        g.Say(Anselme, way == Way.Village ? "anselme.pret.village" : "anselme.pret", "anselme.pret.oui", "anselme.annonce.alliances", "anselme.annonce.partir");
        Assert.Equal(("jour", said), (g.Step, g.N.ContestDay(Feast)));

        // Le jour : lu dans OccasionDay, dit par le journal, et qui ne bouge pas.
        long day = g.A.World.OccasionDay(Feast)!.Value;
        Assert.True(day > said);
        Assert.EndsWith(day == said + 1 ? "C'est demain." : $"C'est dans {day - said} jours.", g.Journal, StringComparison.Ordinal);
        g.Say(Anselme, "anselme.attente");
        g.At(Him, day - 1, 22 * 60).Say(Him, "capitaine.attente");
        Assert.EndsWith("C'est demain.", g.Journal, StringComparison.Ordinal);
        g.At(Her, day, 9 * 60).Say(Her, "brunehilde.attente");
        Assert.EndsWith("C'est aujourd'hui.", g.Journal, StringComparison.Ordinal);
        g.At(Her, day, 11 * 60).Say(Her, "brunehilde.matin");
        g.At(Him, day, 11 * 60).Say(Him, "capitaine.matin");
        g.At(Anselme, day, 11 * 60).Say(Anselme, "anselme.matin", "anselme.partir");
        Assert.Equal((Meters(g, Anselme).X, Meters(g, Anselme).Z), (g.A.Objective!.X, g.A.Objective.Z));
        g.At(who, day, 11 * 60);
        Assert.Equal(P + witness + ".avant.temoin", g.Open(who).Text);   // haï de la garde aussi : c'est la trêve
        g.N.Close();
        Assert.Equal("temoin", g.A.World.NpcActivity(Story.Npc(who)));

        // Les vœux.
        g.At(Anselme, day, Vows);
        DialogueView v = g.Open(Anselme);
        Assert.Equal("v3254_voeux", v.Node);
        var read = new List<string> { v.Text };
        foreach (string answer in CeremonyWith(hers ? "bras" : "attendre", word))
        {
            Assert.False(g.N.Knows(Married) && answer != "voeux.fin.vive");
            v = g.Answer(v, answer);
            read.Add(v.Text);
        }
        g.N.Close();
        g.A.Advance(0.6);
        Assert.Equal(!hers, read.Contains(P + "voeux.discours.lui"));
        Assert.Equal(witness == "thibaut", read.Contains(P + "voeux.places.thibaut"));
        Assert.Equal(way == Way.Hand, read.Contains(P + "voeux.alliances.main"));
        Assert.Contains(P + "voeux.apres." + word, read);
        Assert.Contains(P + "voeux.fin", read);   // la cloche n'a pas retrouvé sa corde : la marmite
        Assert.True(g.N.Knows(Married) && g.N.Knows(F + "mot." + word));
        Assert.Equal(("fete", day, day), (g.Step, g.N.ContestDay(Feast), g.A.World.OccasionDay(Feast)!.Value));
        Assert.DoesNotContain("C'est", g.Journal, StringComparison.Ordinal);
        Assert.Equal("fete", g.A.World.NpcActivity(Story.Npc(Anselme)));
        g.At(Anselme, day, Vows + 20).Say(Anselme, "anselme.fete", "fete.partir");

        // La fête, puis le dernier mot : à lui ou à elle.
        Moments(g, day, way == Way.Hand);
        string last = hers ? Him : Her, name = hers ? "capitaine" : "brunehilde";
        const int late = 22 * 60 + 30;   // haï de la garde aussi : pas de couvre-feu pendant la trêve
        g.At(last, day, late).Say(last, hers ? "capitaine.marie" : "brunehilde.mariee", name + ".adieu.rester");
        Assert.Equal("fete", g.Step);
        g.Say(last, hers ? "capitaine.marie" : "brunehilde.mariee", name + (hers ? ".adieu.gue" : ".adieu.semblant"));
        Assert.True(g.N.IsDone(Quest));
        g.At(Him, day, late + 10);
        Assert.Equal(P + "capitaine.soir", g.Open(Him).Text);
        g.N.Close();
        g.At(Her, day, late + 10);
        Assert.Equal(P + (way == Way.Hand ? "brunehilde.soir.sept" : "brunehilde.soir"), g.Open(Her).Text);
        g.N.Close();
        Assert.Equal(1_500, Xp(g) - xp);

        // Le lendemain, tout est rentré dans l'ordre ; la noce ne revient jamais.
        g.At(Her, day + 1, Morning);
        Assert.DoesNotContain("v3254", g.Open(Her).Node + g.N.Open!.Text, StringComparison.Ordinal);
        g.N.Close();
        Assert.Null(g.A.World.OccasionToday);
        Assert.Empty(g.A.World.GrandOrders);
    }

    private static long Xp(Game g) => g.A.World.Character.Xp;

    private static (double X, double Z) Meters(Game g, string npc)
    {
        GroundVector p = g.A.World.NpcPosition(Story.Npc(npc));
        return (p.X.Raw / 1e4, p.Z.Raw / 1e4);
    }

    /// <summary>Les quatre moments, chacun une seule fois, la partie rechargée entre eux.</summary>
    private static void Moments(Game g, long day, bool hand)
    {
        (string Npc, string Key, string Answer, string Text)[] moments =
        {
            ("npc.aubergiste", "toast", hand ? "fete.toast.tour" : "fete.toast.registre", "fete.toast"), ("npc.boulanger", "gateau", "fete.gateau.couper", hand ? "fete.gateau.main" : "fete.gateau"),
            ("npc.habitant", "bal", hand ? "fete.bal.rosalie" : "fete.bal.maelle", "fete.bal"), (Aldric, "buffet", "fete.buffet.relever", hand ? "fete.buffet.poissons" : "fete.buffet"),
        };
        int minute = 16 * 60;
        foreach ((string npc, string key, string answer, string text) in moments)
        {
            g.At(npc, day, minute += 30).Say(npc, text, "fete.pas_encore");
            Assert.False(g.N.Knows(F + "fete." + key));
            g.Say(npc, text, answer, "fete.partir");
            Assert.True(g.N.Knows(F + "fete." + key));
            if (npc == Aldric) continue;   // relevé, il est déjà parti danser
            DialogueView after = g.Open(npc);
            Assert.DoesNotContain(after.Options, o => o.Text == P + answer);   // une seule fois
            g.N.Close();
        }
        Assert.Equal("danse", g.A.World.NpcActivity(Story.Npc(Aldric)));
    }

    [Fact]
    public void Frere_Anselme_la_donne_aussi_et_tout_peut_se_faire_dans_le_desordre()
    {
        // « On ne dit rien à personne avant d'avoir vu frère Anselme » : qui l'écoute commence la quête chez lui.
        Game g = new Game(_folder, Hero()).At(Anselme, 20, Morning).Say(Anselme, "anselme.demande", "anselme.demande.oui", "anselme.accord.preparer", "anselme.embellir.partir");
        Assert.Equal("temoin", g.Step);
        // Les pièces avant le témoin : le journal attend le témoin, puis saute tout ce qui est fait.
        g.At(Provost, 20, 15 * 60);
        foreach ((string stall, _, _) in Pieces.Take(3)) Assert.Equal(StallRefusal.None, g.A.World.BuyGrandPart("noces", stall, out _));
        g.A.Advance(0.3);
        Assert.Equal("temoin", g.Step);
        Assert.DoesNotContain(g.At(Anselme, 20, 18 * 60).Open(Anselme).Options, o => o.Text == P + "anselme.pret.oui");
        g.N.Close();
        g.At(Him, 21, Morning).Say(Him, "capitaine.temoin", "capitaine.temoin.aldric");
        g.At(Aldric, 21, Morning).Say(Aldric, "aldric.temoin", "aldric.temoin.rien");
        g.A.Advance(1);
        Assert.Equal("annoncer", g.Step);
    }

    // --- La cérémonie ----------------------------------------------------------------------------------------------------------------------

    /// <summary>Le jour de la noce du premier jour qui convient, sans date réelle.</summary>
    internal static readonly Lazy<long> Day = new(() => At(20, 12 * 60, Hero(facts: Prepared, step: "jour", held: Held(20))).OccasionDay(Feast)!.Value);

    internal static Dictionary<string, long> Held(long day) => new() { [Accord] = Math.Max(0, day - 2), [Feast] = day };

    /// <summary>Une session dehors, sans aventure : à deux pas de <paramref name="npc"/> s'il est donné.</summary>
    internal static WorldSession At(long day, int minute, SavedCharacter hero, long? utc = null, string? npc = null)
    {
        WorldSession Open(GroundVector? at) => V3252TestData.Open(new WorldSave("zone.vallons", V3252TestData.TickAt(day, minute) - 1, 0, new[] { PlayerCharacters.PlacesKey }, hero), utc, Story, at);
        WorldSession w = Open(null);
        if (npc is null) return w;
        GroundVector p = w.NpcPosition(Story.Npc(npc));
        foreach ((int dx, int dz) in new[] { (15, 0), (0, -15), (-15, 0), (0, 15) })
        {
            WorldSession near = Open(new GroundVector(p.X + Fixed.FromRaw(dx * 1000), p.Z + Fixed.FromRaw(dz * 1000)));
            if (near.Narrative!.CanReach(npc)) return near;
        }
        throw new Xunit.Sdk.XunitException(npc + " hors de portée.");
    }

    /// <summary>Devant frère Anselme, sur le parvis, la noce tombée ce jour-là (verdict donné, comme porté d'une session à l'autre) : un jour accepté sans être idéal.</summary>
    private static WorldSession Fallen(long day, int minute, SavedCharacter hero, long? utc)
    {
        WorldSession w = V3252TestData.Open(new WorldSave("zone.vallons", V3252TestData.TickAt(day, minute) - 1, 0, new[] { PlayerCharacters.PlacesKey }, hero), utc, Story,
            new GroundVector(Fixed.FromRaw((long)Math.Round((EssaiSave.AnselmeX + 1.5) * Fixed.Scale)), Fixed.FromRaw((long)Math.Round(EssaiSave.AnselmeZ * Fixed.Scale))));
        w.CarryOccasionDays(new WorldSession.OccasionDays(day, (utc is null ? 0 : 1) + (w.MoonHere ? 2 : 0), new[] { day - 1 }, new long?[] { day }));
        w.Step();
        Assert.Equal(Feast, w.Festival!.Id);
        return w;
    }

    internal static DialogueView Talk(WorldSession w, string npc)
    {
        Assert.Equal(DialogueRefusal.None, w.Talk(npc, out DialogueView? view));
        return view!;
    }

    private static DialogueView Choose(WorldSession w, DialogueView view, string answer)
    {
        Assert.Equal(DialogueRefusal.None, w.Choose(view.Options.Single(o => o.Text == P + answer).Index, out DialogueView? next, out _));
        return next ?? view;
    }

    [Fact]
    public void Interrompue_a_chaque_replique_elle_reprend_au_debut_sans_rien_perdre()
    {
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.aldric"), step: "jour", held: Held(20));
        for (int stop = 0; stop < Ceremony.Length; stop++)
        {
            WorldSession w = At(Day.Value, Vows, hero, npc: Anselme);
            DialogueView v = Talk(w, Anselme);
            for (int i = 0; i < stop; i++) v = Choose(w, v, Ceremony[i]);
            bool wed = stop >= Ceremony.Length - 1;   // il ne manque plus que « Vive les mariés ! »
            Assert.Equal(wed, w.Narrative!.Knows(Married));
            SavedCharacter back = w.Save().Character!;
            WorldSession again = At(Day.Value, Vows + 5, back, npc: Anselme);
            Assert.Equal((!wed, w.Money), (again.CeremonyOpen(Feast), again.Money));
            Assert.Equal(wed ? "v3254_attente" : "v3254_voeux", Talk(again, Anselme).Node);
            foreach (string word in new[] { "emu", "drole", "solennel" }) Assert.Equal(wed && word == "emu", again.Narrative!.Knows(F + "mot." + word));   // rien d'appris à moitié
        }
    }

    [Fact]
    public void Cloche_rendue_elle_sonne_sinon_la_marmite()
    {
        foreach (bool bell in new[] { true, false })
        {
            var quests = bell ? new Dictionary<string, QuestProgress> { ["quest.cloches_de_la_chapelle"] = new QuestProgress(QuestProgress.Done) } : null;
            WorldSession w = At(Day.Value, Vows, Hero(facts: Prepared.Append(F + "temoin.aldric"), step: "jour", held: Held(20), quests: quests), npc: Anselme);
            DialogueView v = Talk(w, Anselme);
            foreach (string a in Ceremony.SkipLast(1)) v = Choose(w, v, a);
            Assert.Equal(P + (bell ? "voeux.fin.cloche" : "voeux.fin"), v.Text);
        }
    }

    [Fact]
    public void Hors_des_heures_elle_attend_et_chaque_heure_a_son_mot()
    {
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(20));
        foreach ((int minute, string? text) in new (int, string?)[] { (10 * 60 + 30, "anselme.matin"), (13 * 60 + 58, "anselme.matin"), (14 * 60 + 1, null), (19 * 60 + 58, null), (20 * 60 + 1, "anselme.soir"), (22 * 60 + 5, "anselme.nuit") })
        {
            WorldSession w = At(Day.Value, minute, hero, npc: Anselme);
            DialogueView v = Talk(w, Anselme);
            Assert.Equal(text is null, w.CeremonyOpen(Feast));
            Assert.Equal(text is null ? "v3254_voeux" : "v3254_attente", v.Node);
            if (text != null) Assert.Equal(P + text, v.Text);
        }
    }

    [Fact]
    public void Joueur_absent_la_noce_se_reporte_sans_fin()
    {
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(20));
        long day = Day.Value;
        for (int missed = 0; missed < 5; missed++)
        {
            long next = At(day + 1, 12 * 60, hero).OccasionDay(Feast)!.Value;
            Assert.True(next > day);
            day = next;
        }
        WorldSession w = At(day, Vows, hero, npc: Anselme);
        DialogueView v = Talk(w, Anselme);
        foreach (string a in Ceremony) v = Choose(w, v, a);
        Assert.True(w.Narrative!.Knows(Married));
        // Le soir manqué, le journal le dit.
        string path = Path.Combine(_folder, "soir.json");
        SaveStore.Write(path, new WorldSave("zone.vallons", EssaiSave.TickAt((int)Day.Value, 20 * 60 + 5), 0, new[] { PlayerCharacters.PlacesKey }, hero));
        AdventureSession a1 = AdventureSession.Load(DataDirectory, Scenarios, path);
        a1.Advance(0.1);
        Assert.EndsWith("un autre jour sera choisi.", a1.Journal().Single(j => j.Id == Quest).Step, StringComparison.Ordinal);
    }

    /// <summary>
    /// Un incendie aux champs à l'heure des vœux (le seul trouble livré de l'après-midi ; un jour accepté sans être idéal) : frère Anselme attend,
    /// puis la cérémonie s'ouvre dès que c'est fini, le jour même ou un autre.
    /// </summary>
    [Fact]
    public void Un_incendie_a_l_heure_de_la_ceremonie_ne_la_fait_qu_attendre()
    {
        long utc = V3252TestData.Utc(2027, 7, 12);
        var fire = Story.Troubles.Single(e => e.Id == "incendie_champ");
        EventOccurrence o = Enumerable.Range(20, 300).Select(d => WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", fire, d))
            .First(x => x != null && x.StartAt - x.Day * 1440 >= 14 * 60 + 5 && x.EndAt - x.Day * 1440 < 19 * 60)!;
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(o.Day - 1));
        WorldSession On(long minute)
        {
            return Fallen(o.Day, (int)(minute - o.Day * 1440), hero, utc);
        }
        WorldSession before = On(o.StartAt - 2);
        Assert.Equal("v3254_voeux", Talk(before, Anselme).Node);
        before.Narrative!.Close();
        for (int i = 0; i < 1_200 && before.FieldFireNow is null; i++) before.Step();
        Assert.NotNull(before.FieldFireNow);
        Assert.Equal(P + "anselme.matin", Talk(before, Anselme).Text);
        WorldSession after = On(o.EndAt + 5);
        DialogueView v = Talk(after, Anselme);
        foreach (string a in Ceremony) v = Choose(after, v, a);
        Assert.True(after.Narrative!.Knows(Married));
    }

    /// <summary>L'attaque du hameau commence après 20 h 30 : elle ne touche ni les vœux, ni la fête, ni les places des mariés.</summary>
    [Fact]
    public void L_attaque_du_soir_ne_touche_ni_les_voeux_ni_la_fete()
    {
        var raid = Story.Troubles.Single(e => e.Id == "attaque_hameau");
        EventOccurrence o = Enumerable.Range(20, 200).Select(d => WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", raid, d)).First(x => x != null)!;
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(o.Day - 1));
        WorldSession w = Fallen(o.Day, 19 * 60 + 50, hero, null);
        DialogueView v = Talk(w, Anselme);
        Assert.Equal("v3254_voeux", v.Node);
        foreach (string a in Ceremony) v = Choose(w, v, a);
        SavedCharacter wed = w.Save().Character!;
        WorldSession night = At(o.Day, (int)(o.StartAt - o.Day * 1440) + 5, wed);
        Assert.Contains(night.WorldEvents, e => e.Event.Id == "attaque_hameau");
        Assert.Equal(Feast, night.Festival!.Id);
        Assert.Equal(("epoux", "epoux"), (night.NpcActivity(Story.Npc(Him)), night.NpcActivity(Story.Npc(Her))));
        Assert.Equal("refuge", night.NpcActivity(Story.Npc("npc.doyen")));
    }

    [Fact]
    public void La_Nuit_Rouge_remet_la_noce_et_ne_la_perd_pas()
    {
        RedNight red = LunarCalendar.RedNightOf(2027, 1);
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(20));
        WorldSession w = At(Day.Value, Vows, hero, red.StartUtc - 1_800);
        Assert.False(w.CeremonyOpen(Feast));
        long later = w.OccasionDay(Feast)!.Value;
        Assert.True(later > Day.Value);
        Assert.True(At(later, Vows, hero, red.EndUtc + 86_400 * 3, Anselme).OccasionDay(Feast) >= later);
        WorldSession after = At(Day.Value, Vows, hero, red.EndUtc + 86_400 * 5, Anselme);
        Assert.Equal("v3254_voeux", Talk(after, Anselme).Node);
    }

    // --- La trêve de la garde -----------------------------------------------------------------------------------------------------------------

    private static SavedCharacter Hated(bool wed, long held, bool sideQuests = false)
    {
        SavedCharacter h = Hero(facts: Prepared.Append(F + "temoin.thibaut").Concat(wed ? new[] { Married, F + "adieu" } : Array.Empty<string>()), step: wed ? null : "jour",
            quests: wed ? new Dictionary<string, QuestProgress> { [Quest] = new QuestProgress(QuestProgress.Done) } : null, held: Held(held), reputation: -900);
        if (!sideQuests) return h;
        var left = h.Story.Quests.Where(q => q.Key is not ("quest.fleches_perdues" or "quest.garde_de_nuit")).ToDictionary(q => q.Key, q => q.Value);
        return h.WithStory(new SavedStory(h.Story.Facts, left, guild: h.Story.Guild, reputation: h.Story.Reputation, festivals: h.Story.Festivals));
    }

    /// <summary>
    /// Décision de Damien du 29 décembre 2026, 3 h 19 : haï de la garde, le joueur reste au bourg et parle à Aldric et à Thibaut tant que dure la
    /// noce, célébrée ou non ; à minuit, un autre jour ou la noce remise, les règles d'avant reviennent. Réputation et commerce ne changent pas.
    /// </summary>
    [Fact]
    public void Treve_de_la_garde_le_jour_des_noces_seulement_jusqu_a_minuit()
    {
        long day = Day.Value;
        foreach (bool wed in new[] { false, true })
        {
            SavedCharacter hero = Hated(wed, wed ? day : 20);
            foreach ((long on, int minute, bool truce, bool night) in new[]
            {
                (day, 1 * 60, false, true), (day, 9 * 60 + 58, false, false), (day, 10 * 60 + 1, true, false), (day, 22 * 60, true, true), (day, 23 * 60 + 58, true, true), (day, 23 * 60 + 59, true, true),
                (day + 1, 2, false, true), (day + 1, 22 * 60 + 30, false, true), (day - 1, 22 * 60 + 30, false, true),
            })
            {
                if (wed && on < day) continue;
                WorldSession w = At(on, minute, hero, npc: Provost);
                if (on != day && w.OccasionToday != null) continue;   // un autre jour de noce
                Assert.Equal((truce, night && !truce ? "place_du_village" : null), (w.FeastTruce, w.CurfewSafePoint));
                foreach (string guard in new[] { Aldric, Thibaut }) Assert.Equal(!truce, w.Narrative!.IsShunnedBy(guard));
                Assert.Equal((-900, 0), (w.Narrative!.Reputation("guard"), w.Narrative.StandingIndex("guard")));
            }
            // Ils parlent vraiment, sans froideur ; hors de la trêve, non.
            foreach ((string guard, string text) in new[] { (Aldric, wed ? "fete.buffet" : "aldric.avant"), (Thibaut, wed ? "thibaut.fete.temoin" : "thibaut.avant.temoin") })
            {
                WorldSession w = At(day, 22 * 60 + 5, hero, npc: guard);
                Assert.Equal(P + text, Talk(w, guard).Text);
                Assert.False(w.Narrative!.LastTalkCold);
            }
            WorldSession after = At(day + 1, Morning, hero, npc: Aldric);
            Assert.Equal(DialogueRefusal.Shunned, after.Talk(Aldric, out _));
        }
    }

    [Fact]
    public void Treve_noce_remise_le_nouveau_jour_seulement()
    {
        SavedCharacter hero = Hated(false, 20);
        long next = At(Day.Value + 1, 12 * 60, hero).OccasionDay(Feast)!.Value;
        for (long d = Day.Value + 1; d <= next; d++)
        {
            WorldSession w = At(d, 22 * 60 + 30, hero, npc: Provost);
            Assert.Equal((d == next, d == next ? null : "place_du_village"), (w.FeastTruce, w.CurfewSafePoint));
        }
        // La Nuit Rouge remet la noce : pas de trêve ce soir-là.
        RedNight red = LunarCalendar.RedNightOf(2027, 1);
        WorldSession night = At(Day.Value, 22 * 60 + 30, hero, red.StartUtc + 600, Provost);
        Assert.False(night.FeastTruce);
        Assert.Equal("place_du_village", night.CurfewSafePoint);
    }

    /// <summary>
    /// La trêve suit la partie rechargée au milieu de la soirée, jusqu'à minuit où la garde le reconduit ; ce qu'il fait pendant la noce compte : un
    /// recel fait baisser sa réputation comme un autre jour, et qui devient haï ce soir-là est chassé dès minuit.
    /// </summary>
    [Fact]
    public void Treve_rechargee_en_pleine_soiree_puis_minuit_et_les_delits_comptent()
    {
        Game g = new Game(_folder, Hated(true, Day.Value)).At(Provost, Day.Value, 22 * 60 + 5);
        g.A.Advance(3);
        Assert.Equal(0, g.A.Expulsions);
        g.At(Provost, Day.Value, 23 * 60 + 58);
        for (int i = 0; i < 400 && g.A.World.Zone.Time.Day == Day.Value; i++) { Assert.Equal(0, g.A.Expulsions); g.A.Advance(0.05); }
        Assert.Equal(Day.Value + 1, g.A.World.Zone.Time.Day);
        g.A.Advance(0.2);
        Assert.Equal((1, "place_du_village"), (g.A.Expulsions, g.A.World.LastSafePoint));

        SavedCharacter hero = Hated(true, Day.Value);
        SavedStory s = hero.Story;
        hero = hero.WithStory(new SavedStory(s.Facts, s.Quests, guild: s.Guild, festivals: s.Festivals, reputation: new Dictionary<string, int> { ["guard"] = -598 }));
        WorldSession w = At(Day.Value, 22 * 60 + 5, hero, npc: Provost);
        Assert.NotEqual(0, w.Narrative!.StandingIndex("guard"));
        w.Narrative.Fenced(10);
        w.Step();
        Assert.True(w.Narrative.Reputation("guard") <= -600);
        Assert.Equal(0, w.Narrative.StandingIndex("guard"));
        Assert.Null(w.CurfewSafePoint);
        Assert.Equal("place_du_village", At(Day.Value + 1, 5, w.Save().Character!, npc: Provost).CurfewSafePoint);
    }

    /// <summary>La trêve n'offre pas de quête secondaire nouvelle à qui la garde hait (décision du 8 novembre 2026) : Aldric parle de la noce.</summary>
    [Fact]
    public void Treve_sans_quete_secondaire_nouvelle()
    {
        SavedCharacter hero = Hated(false, 20, sideQuests: true);
        Assert.Equal("v3254_invite", Talk(At(Day.Value, 15 * 60, hero, npc: Aldric), Aldric).Node);
        SavedStory s = hero.Story;
        SavedCharacter known = hero.WithStory(new SavedStory(s.Facts, s.Quests, guild: s.Guild, festivals: s.Festivals));
        Assert.Equal("demande", Talk(At(Day.Value, 15 * 60, known, npc: Aldric), Aldric).Node);   // sans haine : comme à toute fête
    }

    /// <summary>
    /// Revue Codex de la PR #436 : même par « Autre chose », qui passe des noces aux offres, ni réponse, ni réplique, ni quête secondaire nouvelle
    /// chez le capitaine pour qui la garde hait ; sans haine, « Sous les pavés » s'y propose comme avant.
    /// </summary>
    [Fact]
    public void Treve_sans_quete_secondaire_nouvelle_derriere_une_reponse()
    {
        const string other = "text.v3238.autre", sewers = "quest.v257.sous_les_paves", offer = "text.v3238.capitaine.v257_egouts_offre";
        SavedCharacter hero = Hated(false, 20);
        SavedStory s = hero.Story;
        hero = hero.WithStory(new SavedStory(s.Facts, s.Quests.Where(q => q.Key != sewers).ToDictionary(q => q.Key, q => q.Value), guild: s.Guild,
            reputation: s.Reputation, festivals: s.Festivals));
        SavedCharacter known = hero.WithStory(new SavedStory(hero.Story.Facts, hero.Story.Quests, guild: s.Guild, festivals: s.Festivals));
        foreach ((SavedCharacter who, bool hated) in new[] { (hero, true), (known, false) })
        {
            WorldSession w = At(Day.Value, 15 * 60, who, npc: Him);
            Narrative n = w.Narrative!;
            DialogueView view = Talk(w, Him);
            Assert.Equal("v3254_noces", view.Node);
            var events = new List<StoryEvent>();
            Assert.Equal(DialogueRefusal.None, n.Choose(view.Options.Single(o => o.Text == other).Index, events, out DialogueView? list));
            Assert.Equal(("v3238_autre", !hated), (list!.Node, list.Options.Any(o => o.Text == offer)));
            Assert.Equal(hated ? "text.v3238.capitaine.rien" : "text.v3238.capitaine.autre", list.Text);
            Assert.Contains(list.Options, o => o.Text == "text.v3238.autre.fin");   // jamais sans issue
            int hidden = Story.Dialogue("dialogue.capitaine").Node("v3238_autre").Choices.ToList().FindIndex(c => c.Text == offer);
            Assert.Equal(hated ? DialogueRefusal.NoSuchChoice : DialogueRefusal.None, n.Choose(hidden, events, out _));
            Assert.False(n.IsActive(sewers));
        }
    }

    // --- Après la fête, sans avoir dit au revoir ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(Him, "capitaine.marie", "capitaine.adieu.heureux", "capitaine.adieu.drole", "drole")]
    [InlineData(Her, "brunehilde.mariee", "brunehilde.adieu.heureuse", "brunehilde.adieu.solennel", "solennel")]
    public void La_fete_quittee_trop_tot_la_quete_se_finit_quand_meme(string npc, string text, string answer, string remembered, string word)
    {
        string[] wed = Prepared.Concat(new[] { F + "temoin.aldric", Married, F + "mot." + word }).ToArray();
        Game g = new Game(_folder, Hero(facts: wed, step: "fete", held: Held(20))).At(Anselme, 30, Morning).Say(Anselme, "anselme.apres_fete");
        g.At(npc, 30, 17 * 60);
        DialogueView v = g.Open(npc);
        Assert.Equal(P + text, v.Text);
        v = g.Answer(v, answer);
        Assert.Equal(P + remembered, v.Text);   // ils se souviennent du mot de la cérémonie
        g.N.Close();
        g.A.Advance(0.6);
        Assert.True(g.N.IsDone(Quest));
    }

    // --- Rien de caché, rien de bloqué --------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucune_autre_quete_ne_cache_ce_qui_fait_avancer_la_noce()
    {
        // Avant chaque entrée qui fait avancer la noce, seulement ce qui se rend ou se décide sur-le-champ (étape ou récompense d'une quête).
        (string Dialogue, string Node)[] keys =
        {
            ("maitresse_guilde", "v3254_offre"), ("maitresse_guilde", "v3254_noces"), ("capitaine", "v3254_noces"), ("pretre", "v3254_voeux"), ("pretre", "v3254_demande"), ("pretre", "v3254_prepa"),
            ("archer_garde", "v3254_temoin"), ("thibaut", "v3254_temoin"), ("archer_garde", "v3254_buffet"), ("aubergiste", "v3254_toast"), ("boulanger", "v3254_gateau"), ("habitant", "v3254_bal"),
        };
        foreach ((string dialogue, string node) in keys)
        {
            var before = Story.Dialogue("dialogue." + dialogue).Entries.TakeWhile(e => e.Node != node).Where(e => !e.Node.StartsWith("v3254_", StringComparison.Ordinal) && e.Node != "v325_lettre");
            Assert.All(before, e => Assert.Contains(e.Conditions, c => c.Kind is ConditionKind.QuestAt or ConditionKind.QuestReward));
        }
        // Et chacun garde le chemin de ses autres quêtes : « Autre chose à me demander ? », la prime du Grand Borgne.
        foreach ((string dialogue, string node, string text) in new[] { ("capitaine", "v3254_noces", "text.v3238.autre"), ("pretre", "v3254_prepa", "text.v3238.autre"), ("pretre", "v3254_attente", "text.v3238.autre"),
            ("pretre", "v3254_demande", "text.v3238.autre"), ("maitresse_guilde", "v3254_noces", "text.v325.brunehilde.prime"), ("maitresse_guilde", "v3254_offre", "text.v325.brunehilde.prime") })
            Assert.Contains(Story.Dialogue("dialogue." + dialogue).Node(node).Choices, c => c.Text == text);
        Assert.Equal((31, 32), (Story.Dialogue("dialogue.capitaine").Entries.Count, StoryValidator.MaxEntries));   // une entrée de libre
    }

    public enum State { Asked, Preparing, Announced, Wed }

    /// <summary>
    /// Relecture indépendante de la PR #436 : ses entrées des noces passent avant celles de la veillée, du marché et de l'accueil, et peuvent durer sans
    /// fin (« plus tard », le dernier mot jamais dit) : la veillée, le concours des contes et l'offrande restent à une réponse, six affichées au plus.
    /// </summary>
    [Theory]
    [InlineData(State.Asked, "v3254_demande", "text.v3254.anselme.demande.oui")]
    [InlineData(State.Preparing, "v3254_prepa", "text.v3254.anselme.pret.oui")]
    [InlineData(State.Announced, "v3254_attente", null)]
    [InlineData(State.Wed, "v3254_attente", null)]
    public void Chez_frere_Anselme_la_veillee_le_concours_des_contes_et_l_offrande_restent_ouverts(State state, string node, string? forward)
    {
        SavedCharacter hero = state switch
        {
            State.Asked => Hero(),
            State.Preparing => Hero(facts: Prepared.SkipLast(1), step: "annoncer", held: new Dictionary<string, long> { [Accord] = 5 }),
            State.Announced => Hero(facts: Prepared, step: "jour", held: Held(18)),
            _ => Hero(facts: Prepared.Append(Married), step: "fete", held: Held(8)),
        };
        string[] Open(Game g)
        {
            DialogueView v = g.Open(Anselme);
            Assert.Equal(node, v.Node);
            Assert.InRange(v.Options.Count, 1, 6);
            if (forward != null) Assert.Contains(v.Options, o => o.Text == forward);   // ce qui fait avancer la noce reste devant
            return v.Options.Select(o => o.Text).ToArray();
        }
        DialogueView Pick(Game g, string text)
        {
            Assert.Equal(DialogueRefusal.None, g.A.World.Choose(g.N.Open!.Options.Single(o => o.Text == text).Index, out DialogueView? next, out _));
            return next!;
        }
        // Le concours des contes du marché (sa semaine) : on y gagne le livre, puis la réponse disparaît.
        Game g = new Game(_folder, hero).At(Anselme, 19, 8 * 60 + 30);
        Assert.Contains(P + "anselme.contes", Open(g));
        Assert.Equal("v210_marche", Pick(g, P + "anselme.contes").Node);
        Assert.Equal("v210_marche_livre", Pick(g, "text.v210.anselme.marche.conter").Node);
        Assert.Equal(1, g.A.World.Inventory.Count("item.livre_de_contes"));
        g.N.Close();
        Assert.DoesNotContain(P + "anselme.contes", Open(g));
        g.N.Close();
        // La veillée des contes.
        g = new Game(_folder, hero).At(Anselme, 105, 18 * 60 + 30);
        Assert.Contains(P + "anselme.veillee", Open(g));
        Assert.Equal("v210_veillee", Pick(g, P + "anselme.veillee").Node);
        Assert.Equal("v210_conte", Pick(g, "text.v210.anselme.conter").Node);
        g.N.Close();
        // L'offrande, un jour ordinaire : une seule fois.
        g = new Game(_folder, hero).At(Anselme, 20, Morning);
        long money = g.A.World.Money;
        string[] plain = Open(g);
        Assert.DoesNotContain(P + "anselme.contes", plain);
        Assert.DoesNotContain(P + "anselme.veillee", plain);
        Assert.Equal("merci", Pick(g, "text.pretre.accueil.offrande").Node);
        Assert.Equal((money - 10, 1), (g.A.World.Money, g.N.Trust(Anselme)));
        g.N.Close();
        Assert.DoesNotContain("text.pretre.accueil.offrande", Open(g));
    }

    /// <summary>
    /// Même relecture : hors du jour des noces, aucune entrée des noces qui peut durer ne cache un concours ou une réponse à effet. Restent permis : la
    /// remarque unique du capitaine sur la cicatrice (elle attend la fin de la quête) et l'aveu de Dame Brunehilde (la quête le suppose entendu).
    /// </summary>
    [Fact]
    public void Aucune_entree_des_noces_qui_dure_ne_cache_une_reponse_a_effet()
    {
        var hidden = new List<string>();
        foreach (Dialogue d in Story.Dialogues)
        {
            HashSet<string> Reach(string from)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var todo = new Stack<string>(new[] { from });
                while (todo.Count > 0)
                    if (todo.Pop() is string n && seen.Add(n)) foreach (DialogueChoice c in d.Node(n).Choices) if (c.Next != null) todo.Push(c.Next);
                return seen;
            }
            for (int i = 0; i < d.Entries.Count; i++)
            {
                DialogueEntry ours = d.Entries[i];
                // « Témoin » : la seule réponse de la noce éteint l'entrée ; les autres entrées ne valent que le jour des noces.
                if (!ours.Node.StartsWith("v3254_", StringComparison.Ordinal) || ours.Node == "v3254_temoin" || ours.Conditions.Any(c => c.Kind is ConditionKind.Festival or ConditionKind.Ceremony)) continue;
                HashSet<string> open = Reach(ours.Node);
                var said = open.SelectMany(n => d.Node(n).Choices).Select(c => c.Text).ToHashSet(StringComparer.Ordinal);
                foreach (DialogueEntry after in d.Entries.Skip(i + 1).Where(e => !e.Node.StartsWith("v3254_", StringComparison.Ordinal)))
                    foreach (DialogueChoice c in Reach(after.Node).Except(open).SelectMany(n => d.Node(n).Choices).Where(c => c.Effects.Count > 0 && !said.Contains(c.Text)))
                        hidden.Add(after.Node);
            }
        }
        Assert.Equal(new[] { "ch1_berenger_membre", "v261_propagee" }, hidden.Distinct().OrderBy(x => x, StringComparer.Ordinal));
        Assert.Contains(Story.Dialogue("dialogue.maitresse_guilde").Node("v3254_noces").Choices, c => c.Next == "guilde");   // les rangs de la guilde aussi
    }

    /// <summary>Même relecture : passé l'heure, les mariés n'envoient plus le héros faire commencer frère Anselme ; de 19 h à 20 h, encore.</summary>
    [Fact]
    public void Le_soir_des_noces_les_maries_disent_juste()
    {
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(20));
        foreach ((string npc, string who) in new[] { (Him, "capitaine"), (Her, "brunehilde") })
            foreach ((int minute, string text) in new[] { (11 * 60, "matin"), (15 * 60, "matin"), (19 * 60 + 30, "matin"), (20 * 60 + 5, "tard"), (22 * 60 + 30, "tard") })
            {
                WorldSession w = At(Day.Value, minute, hero, npc: npc);
                Assert.Equal(P + who + "." + text, Talk(w, npc).Text);
                Assert.Equal(minute >= 14 * 60 && text == "matin", w.CeremonyOpen(Feast));
            }
    }

    [Fact]
    public void Aldric_de_garde_la_nuit_et_Thibaut_en_plein_proces_se_laissent_prevenir()
    {
        // La garde de nuit commencée : en plein jour, Aldric entend quand même la nouvelle.
        var busy = new Dictionary<string, QuestProgress> { ["quest.garde_de_nuit"] = new QuestProgress("nuit"), ["quest.fleches_perdues"] = new QuestProgress(Story.Quest("quest.fleches_perdues").Steps[0].Id) };
        Game g = new Game(_folder, Hero(facts: new[] { F + "accord", F + "temoin", F + "temoin.aldric", F + "thibaut_prevenu" }, step: "aldric", quests: busy)).At(Aldric, 21, Morning);
        g.Say(Aldric, "aldric.temoin", "aldric.temoin.rien");
        Assert.NotEqual("aldric", g.Step);
        Assert.Equal("ch1_garde_jour", g.Open(Aldric).Node);   // et sa quête continue
    }

    // --- Quête 1 : Dame Brunehilde vient à l'auberge ------------------------------------------------------------------------------------------

    [Fact]
    public void Dame_Brunehilde_est_a_l_auberge_pendant_la_demande_puis_a_sa_table()
    {
        Npc her = Story.Npc(Her);
        SavedCharacter Asking(bool asked, bool accord = false)
        {
            SavedCharacter h = Hero();
            var facts = h.Story.Facts.Where(f => asked || f != "fact.v325.demande").Concat(accord ? new[] { F + "accord" } : Array.Empty<string>());
            var quests = h.Story.Quests.ToDictionary(q => q.Key, q => q.Value);
            if (!asked) quests[EssaiSave.LetterQuest] = new QuestProgress(EssaiSave.LetterLastStep);
            return h.WithStory(new SavedStory(facts, quests, guild: h.Story.Guild));
        }
        (string?, string?) Where(int minute, SavedCharacter hero) { WorldSession w = At(21, minute, hero); return (w.NpcZone(her), w.NpcActivity(her)); }
        SavedCharacter waiting = Asking(false), engaged = Asking(true);
        Assert.Equal(("zone.guilde", "comptoir"), Where(12 * 60 + 40, waiting));   // elle ferme son registre : « J'arrive. »
        Assert.Equal(("zone.auberge", "seuil_auberge"), Where(13 * 60, waiting));
        Assert.Equal(("zone.guilde", "feu"), Where(20 * 60 + 40, waiting));
        Assert.Equal(("zone.auberge", "seuil_auberge"), Where(21 * 60, waiting));
        Assert.Equal(("zone.auberge", "taverne"), Where(13 * 60, engaged));   // la réponse donnée, elle ne disparaît pas : elle est à table
        Assert.Equal(("zone.auberge", "taverne"), Where(21 * 60, engaged));
        Assert.Equal(("zone.guilde", "tableau"), Where(13 * 60, Asking(true, true)));   // les noces à préparer : retour à ses heures
        Assert.Equal(("zone.guilde", "tableau"), Where(13 * 60, V11TestData.Hero()));
        Game g = new Game(_folder, waiting).At(Her, 21, 21 * 60);
        g.Say(Her, "brunehilde.seuil");
        g.At(Him, 21, 21 * 60);
        DialogueView v = g.Open(Him);
        Assert.Equal("text.v325.capitaine.demande.chope", v.Text);
    }

    // --- La commande, les places, les textes --------------------------------------------------------------------------------------------------

    [Fact]
    public void Grande_commande_livree_et_autres_mariages_en_pause()
    {
        StallsBook book = EchoppesTestData.Book.Value;
        StallGrandOrder o = Assert.Single(book.GrandOrders);
        Assert.Equal((Accord, 2, F + "village"), (o.VillageKey, o.VillageDays, o.VillageFact));
        Assert.Equal(Pieces.Select(p => (p.Stall, p.Item, p.Count)), o.Parts.Select(p => (p.Stall, p.Item, p.Count)));
        Assert.Equal((740L, 1_200L, 582L, 870L), (o.Parts.Where(p => p.Needed).Sum(p => p.Price), o.Parts.Where(p => p.Needed).Sum(p => p.Reward),
            o.Parts.Where(p => !p.Needed).Sum(p => p.Price), o.Parts.Where(p => !p.Needed).Sum(p => p.Reward)));   // docs/PLAN_MARIAGE.md, section 4
        Assert.Equal(new[] { "alliances_du_mariage", "meubles_du_mariage", "piece_montee_du_mariage" },
            book.Stalls.SelectMany(s => s.Orders).Where(x => x.PausedBy == "noces").Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal("noces", book.CrossOrder("noces_du_bourg")!.PausedBy);
    }

    [Theory]
    [InlineData("aldric")]
    [InlineData("thibaut")]
    public void Chacun_a_sa_place_loin_des_autres_des_murs_et_des_etals(string witness)
    {
        Festival f = Story.Festival(Feast);
        Assert.Equal((16, 28), (f.Guests.Select(g => g.Npc).Distinct().Count(), f.Guests.Count));
        foreach (bool wed in new[] { false, true })
        {
            SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin." + witness).Concat(wed ? new[] { Married } : Array.Empty<string>()), step: wed ? "fete" : "jour", held: wed ? new Dictionary<string, long> { [Feast] = Day.Value } : Held(20));
            WorldSession w = At(Day.Value, 15 * 60, hero);
            Assert.Equal(Feast, w.Festival!.Id);
            var places = f.Guests.Select(g => g.Npc).Distinct().Select(n => (Npc: n, At: w.NpcPosition(Story.Npc(n)))).Select(x => (x.Npc, At: (X: x.At.X.Raw / 1e4, Z: x.At.Z.Raw / 1e4))).ToList();
            foreach (var p in places)
            {
                Assert.Null(w.NpcZone(Story.Npc(p.Npc)));   // dehors
                Assert.True(EchoppesTestData.ObstacleDistance(p.At) >= 0.55, p.Npc);
                Assert.All(places.Where(q => q.Npc != p.Npc), q => Assert.True(EchoppesTestData.Distance(p.At, q.At) >= 1.6, $"{p.Npc} / {q.Npc}"));
                Assert.All(EchoppesTestData.Book.Value.Stalls, s => Assert.True(EchoppesTestData.Distance(p.At, (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4)) > 6, p.Npc + " / " + s.Id));
            }
            // À 2,5 m de frère Anselme, côté place, la touche d'action lui parle : personne n'est plus près.
            if (!wed)
            {
                (double X, double Z) me = (EssaiSave.AnselmeX + 2.5, EssaiSave.AnselmeZ);
                Assert.Equal(Anselme, places.OrderBy(p => EchoppesTestData.Distance(me, p.At)).First().Npc);
                Assert.Equal("temoin", w.NpcActivity(Story.Npc(witness == "aldric" ? Aldric : Thibaut)));
            }
            Assert.Equal(Anselme, places.Single(p => p.Npc == Anselme).Npc);
        }
    }

    [Fact]
    public void Textes_courts_dans_le_style_du_jeu_et_tous_employes()
    {
        string data = File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)) + File.ReadAllText(StallsJsonReader.PathIn(DataDirectory));
        string[] forbidden = { "ok", "super", "cool", "stress", "timing", "bug", "mec", "en fait", "kilomètre", "minute" };
        List<string> keys = V11TestData.Texts.Entries.Keys.Where(k => k.StartsWith(P, StringComparison.Ordinal)).ToList();
        Assert.InRange(keys.Count, 150, 250);
        foreach (string key in keys)
        {
            string text = V11TestData.Texts.Get(key);
            if (!key.StartsWith(P + "jour.", StringComparison.Ordinal)) Assert.Contains("\"" + key + "\"", data, StringComparison.Ordinal);
            Assert.InRange(text.Length, 5, 260);
            Assert.DoesNotContain("...", text, StringComparison.Ordinal);
            Assert.DoesNotContain("’", text, StringComparison.Ordinal);
            Assert.Equal(text.Count(c => c == '«'), text.Count(c => c == '»'));
            string words = " " + new string(text.ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray()) + " ";
            Assert.All(forbidden, w => Assert.DoesNotContain(" " + w + " ", words, StringComparison.Ordinal));
        }
    }

    // --- Lieux d'essai ------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(EssaiSave.WeddingOfferPlace, Her, "v3254_offre")]
    [InlineData(EssaiSave.WeddingPriestPlace, Anselme, "v3254_demande")]
    [InlineData(EssaiSave.WeddingWitnessPlace, Him, "v3254_noces")]
    [InlineData(EssaiSave.WeddingAldricPlace, Aldric, "v3254_temoin")]
    [InlineData(EssaiSave.WeddingThibautPlace, Thibaut, "v3254_temoin")]
    [InlineData(EssaiSave.WeddingProvostPlace, Provost, null)]
    [InlineData(EssaiSave.WeddingReadyPlace, Anselme, "v3254_prepa")]
    [InlineData(EssaiSave.WeddingMorningPlace, Anselme, "v3254_attente")]
    [InlineData(EssaiSave.WeddingVowsPlace, Anselme, "v3254_voeux")]
    [InlineData(EssaiSave.WeddingOtherVowsPlace, Anselme, "v3254_voeux")]
    [InlineData(EssaiSave.WeddingFeastPlace, "npc.aubergiste", "v3254_toast")]
    [InlineData(EssaiSave.WeddingFarewellPlace, Him, "v3254_noces")]
    public void Chaque_scene_a_son_lieu_d_essai(string place, string npc, string? node)
    {
        string path = Path.Combine(_folder, place + ".json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
        a.Advance(0.1);
        // La touche d'action vise bien la bonne personne.
        Assert.Equal(npc, a.NpcInReach?.Id);
        Assert.Equal(DialogueRefusal.None, a.World.Talk(npc, out DialogueView? view));
        if (node != null) Assert.Equal(node, view!.Node);
        else
        {
            Assert.Equal("gateau", a.World.Narrative!.CurrentStep(Quest)!.Id);
            Assert.Equal(StallRefusal.None, a.World.DeliverGrandPart("noces", "lapidaire", out _));
            Assert.Equal(StallRefusal.Missing, a.World.DeliverGrandPart("noces", "boulangerie", out _));
            Assert.Equal(StallRefusal.None, a.World.BuyGrandPart("noces", "boulangerie", out _));
        }
        if (place == EssaiSave.WeddingReadyPlace) Assert.Contains(view!.Options, o => o.Text == P + "anselme.pret.oui");
        Assert.Contains(place, EssaiSave.Usage, StringComparison.Ordinal);
    }
}
