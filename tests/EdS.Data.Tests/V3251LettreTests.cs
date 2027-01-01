using System.Text;
using EdS.Data.Json;
using EdS.Data.Saves;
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
/// V3.25.1 (« La lettre de trente ans », docs/PLAN_MARIAGE.md, décisions de Damien du 28 décembre 2026) : la quête jouée de bout en bout par
/// ses deux chemins (à qui la lettre est remise en premier), la partie rechargée de sa sauvegarde à chaque étape ; ses conditions ; la nuit
/// d'attente ; chacun à sa place aux heures demandées, Nuit Rouge comprise ; aucune autre quête cachée ni bloquée ; les lieux d'essai.
/// </summary>
[Trait("Category", "World")]
public sealed class V3251LettreTests : IDisposable
{
    private const string Letter = EssaiSave.LetterQuest, Item = "item.v325.lettre_cachetee";
    private const string Aubin = "npc.intendant_guilde", Her = "npc.maitresse_guilde", Him = "npc.capitaine", Innkeeper = "npc.aubergiste";

    /// <summary>L'heure de la chope du capitaine, sa nuit, le matin où l'on passe à la guilde, et son repas à l'auberge.</summary>
    private const int Evening = 20 * 60 + 40, Night = 23 * 60, Morning = 10 * 60, Noon = 12 * 60 + 40;

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly RedNight January = LunarCalendar.RedNightOf(2027, 1);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3251_" + Guid.NewGuid().ToString("N"));

    public V3251LettreTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static StoryBook Story => V11TestData.Book(V11TestData.Zone());

    private static readonly string[] Known =
    {
        "fact.met.capitaine", "fact.met.maitresse_guilde", "fact.met.intendant_guilde", "fact.met.aubergiste", "fact.ch1.contrat.berenger",
        "fact.ch1.maitresse.berenger", "fact.v323.machefer.verdict",
    };

    /// <summary>Un héros de rang G, le procès de Mâchefer réglé, qui peut commencer la quête.</summary>
    private static SavedCharacter Hero(IEnumerable<string>? facts = null, IDictionary<string, QuestProgress>? quests = null, string rank = "g", bool camp = true)
    {
        var q = new Dictionary<string, QuestProgress>(quests ?? new Dictionary<string, QuestProgress>());
        foreach (string id in new[] { "quest.reveil", "quest.premier_contrat", "quest.tour_silencieuse", "quest.peaux_pour_l_auberge", "quest.dette_a_l_auberge", "quest.v257.ce_qui_remonte" }) q.TryAdd(id, new QuestProgress(QuestProgress.Done));
        if (camp) q.TryAdd("quest.tour_et_camp", new QuestProgress(QuestProgress.Done));
        return V11TestData.Hero().WithXp(V11TestData.Progression.XpToLevel[17]).WithStory(new SavedStory(facts ?? Known, q, guild: rank.Length == 0 ? null : new SavedGuildCard(rank, titles: new[] { "title.guilde.recrue" })));
    }

    /// <summary>La partie : toujours reprise de sa sauvegarde, à côté d'un PNJ, à un jour et une heure donnés.</summary>
    private sealed class Game
    {
        private readonly string _path;
        private SavedCharacter _hero;
        public AdventureSession A = null!;

        public Game(string folder, SavedCharacter hero)
        {
            _path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            _hero = hero;
        }

        /// <summary>Écrit la partie, la relit, et la reprend à portée de <paramref name="npc"/>, là où son emploi du temps le met.</summary>
        public Game At(string npc, int day, int minute, long? civil = null)
        {
            if (A != null) Keep();
            Npc n = Story.Npc(npc);
            ScheduleSlot slot = n.SlotAt(minute)!;
            string zone = slot.Zone ?? n.Zone ?? AdventureSession.ZoneId;
            string safe = zone == "zone.auberge" ? "coin_du_feu" : zone == "zone.guilde" ? "salle_commune" : "place_du_village";
            foreach ((int dx, int dz) in new[] { (0, -15), (15, 0), (-15, 0), (0, 15), (12, -12), (-12, -12), (12, 12), (-12, 12) })
            {
                var at = new GroundVector(slot.Position.X + Fixed.FromRaw(dx * 1000), slot.Position.Z + Fixed.FromRaw(dz * 1000));
                SaveStore.Write(_path, new WorldSave(zone, EssaiSave.TickAt(day, minute), 0, new[] { PlayerCharacters.PlacesKey }, _hero)
                    .WithResume(new SavedResume(safe, null, new SavedResumePosition(at, new GroundVector(Fixed.Zero, Fixed.FromInt(1))))));
                A = civil is long c ? AdventureSession.LoadAt(DataDirectory, Scenarios, _path, c) : AdventureSession.Load(DataDirectory, Scenarios, _path);
                A.Advance(0.05);
                if (A.World.Narrative!.CanReach(npc)) return this;
            }
            throw new Xunit.Sdk.XunitException($"{npc} n'est pas à portée à {minute / 60} h {minute % 60:00} ({zone}).");
        }

        /// <summary>La sauvegarde, relue par le vrai lecteur et réécrite à l'identique, devient la partie suivante.</summary>
        private void Keep()
        {
            A.Save();
            SaveLoadResult read = SaveJsonReader.ReadFile(_path);
            Assert.True(read.IsValid, read.Report.ToString());
            Assert.Equal(File.ReadAllText(_path, Encoding.UTF8), SaveJsonReader.Write(read.Save!));
            _hero = read.Save!.Character!;
        }

        public Narrative N => A.World.Narrative!;
        public string? Step => N.CurrentStep(Letter)?.Id;

        /// <summary>Parle à <paramref name="npc"/>, lit <paramref name="text"/>, puis donne les réponses ; ferme et laisse passer quelques ticks.</summary>
        public Game Say(string npc, string text, params string[] answers)
        {
            DialogueView view = Open(npc);
            Assert.Equal(text, view.Text);
            foreach (string answer in answers)
            {
                DialogueOption? o = view.Options.FirstOrDefault(x => x.Text == answer);
                Assert.True(o != null, $"« {answer} » absente de {view.Node} : {string.Join(", ", view.Options.Select(x => x.Text))}");
                Assert.Equal(DialogueRefusal.None, A.World.Choose(o!.Index, out DialogueView? next, out _));
                if (next != null) view = next;
            }
            N.Close();
            A.Advance(0.5);
            return this;
        }

        public DialogueView Open(string npc)
        {
            Assert.Equal(DialogueRefusal.None, A.World.Talk(npc, out DialogueView? view));
            return view!;
        }

        public string[] Answers(string npc)
        {
            string[] list = Open(npc).Options.Select(o => o.Text).ToArray();
            N.Close();
            return list;
        }
    }

    private Game Accepted(SavedCharacter? hero = null)
    {
        Game g = new Game(_folder, hero ?? Hero()).At(Aubin, 20, Morning)
            .Say(Aubin, "text.v325.aubin.offre", "text.v325.aubin.offre.pourquoi", "text.v325.aubin.offre.accepter", "text.intendant.membre.partir");
        Assert.Equal(("remettre", 1), (g.Step, g.A.World.Inventory.Count(Item)));
        return g.Say(Aubin, "text.v325.aubin.attente.remettre");
    }

    private static void Finished(Game g)
    {
        Assert.True(g.N.IsDone(Letter));
        Assert.True(g.N.HasDiscovered("discovery.v325.lettre"));
        Assert.Equal(0, g.A.World.Inventory.Count(Item));
        Assert.Equal((1, 1), (g.N.Trust(Him), g.N.Trust(Her)));
        Assert.True(g.N.Reputation("guard") > 0 && g.N.Reputation("villagers") > 0);
    }

    [Fact]
    public void Les_deux_chemins_de_bout_en_bout_donnent_la_meme_chose()
    {
        long xp = PlayedThroughHer();
        Assert.Equal(xp, PlayedThroughHim());
        Assert.True(xp > 0);
    }

    /// <summary>Remise d'abord à Dame Brunehilde : c'est elle qui fait la demande. Rend l'expérience gagnée.</summary>
    private long PlayedThroughHer()
    {
        Game g = Accepted();
        long before = g.A.World.Character.Xp;
        g.At(Her, 20, Morning).Say(Her, "text.v325.brunehilde.lettre", "text.v325.brunehilde.lettre.premiere", "text.v325.brunehilde.semblant", "text.v325.brunehilde.marche.partir");
        Assert.Equal(("capitaine", 0), (g.Step, g.A.World.Inventory.Count(Item)));
        g.Say(Her, "text.v325.brunehilde.lettre.va_lui_dire");
        g.At(Him, 20, 16 * 60).Say(Him, "text.v325.capitaine.lettre", "text.v325.capitaine.lettre.second", "text.v325.capitaine.second.attend", "text.v325.capitaine.une_nuit.partir");
        Assert.Equal("nuit_capitaine", g.Step);
        // Une nuit d'attente : le soir même, à l'auberge, la demande n'est pas encore possible.
        g.At(Him, 20, Evening);
        Assert.Equal("text.v325.capitaine.nuit.avant", g.Open(Him).Text);
        Assert.Equal(new[] { "text.v3238.autre", "text.ch4.capitaine.accueil.partir" }, g.Answers(Him));
        Assert.Equal("text.v325.brunehilde.nuit.de_lui", g.At(Her, 20, Night).Open(Her).Text);
        g.At(Him, 20, Night).Say(Him, "text.v325.capitaine.nuit", "text.v325.capitaine.nuit.venez", "text.v325.capitaine.nuit.partir");
        Assert.Equal("demande", g.Step);
        Assert.Equal("text.v325.capitaine.demande.avant", g.At(Him, 21, Morning).Open(Him).Text);
        Assert.Equal("text.v325.aubin.attente", g.At(Aubin, 21, Morning).Open(Aubin).Text);
        g.At(Him, 21, Evening);
        Assert.DoesNotContain("text.v325.capitaine.demande.lui", g.Answers(Him));
        // Interrompue avant la réponse, la scène reprend au début, sans rien perdre.
        g.Say(Him, "text.v325.capitaine.demande.chope", "text.v325.capitaine.demande.elle");
        Assert.Equal("demande", g.Step);
        g.At(Him, 21, Evening).Say(Him, "text.v325.capitaine.demande.chope", "text.v325.capitaine.demande.elle", "text.v325.demande.elle.a_vous", "text.v325.demande.partir");
        Finished(g);
        return g.A.World.Character.Xp - before;
    }

    /// <summary>Remise d'abord au capitaine : c'est lui qui refait la sienne.</summary>
    private long PlayedThroughHim()
    {
        // « Sous les pavés » et la prime du Borgne finies : sinon elles sont offertes d'abord, le lendemain, comme avant.
        var done = new QuestProgress(QuestProgress.Done);
        Game g = Accepted(Hero(quests: new Dictionary<string, QuestProgress> { ["quest.v257.sous_les_paves"] = done, ["quest.prime_du_borgne"] = done }));
        long before = g.A.World.Character.Xp;
        g.At(Him, 20, 16 * 60).Say(Him, "text.v325.capitaine.lettre", "text.v325.capitaine.lettre.premier", "text.v325.capitaine.premier.que_faire", "text.v325.capitaine.a_elle.partir");
        Assert.Equal(("brunehilde", 1), (g.Step, g.A.World.Inventory.Count(Item)));   // il ne reprend pas sa lettre
        g.Say(Him, "text.v325.capitaine.lettre.a_porter");
        g.At(Her, 20, 20 * 60).Say(Her, "text.v325.brunehilde.lettre", "text.v325.brunehilde.lettre.seconde", "text.v325.brunehilde.seconde.que_dire", "text.v325.brunehilde.une_nuit.partir");
        Assert.Equal(("nuit_brunehilde", 0), (g.Step, g.A.World.Inventory.Count(Item)));
        Assert.Equal("text.v325.capitaine.nuit.d_elle", g.At(Him, 20, Evening).Open(Him).Text);
        Assert.Equal("text.v325.brunehilde.nuit.avant", g.At(Her, 20, 21 * 60).Open(Her).Text);
        g.At(Her, 21, 60).Say(Her, "text.v325.brunehilde.nuit", "text.v325.brunehilde.nuit.trois_nuits", "text.v325.brunehilde.nuit.partir");
        Assert.Equal("demande", g.Step);
        Assert.Equal("text.v325.brunehilde.demande.avant", g.At(Her, 21, Morning).Open(Her).Text);
        // À l'heure de la chope, chez elle, elle ferme son registre : elle arrive.
        Assert.Equal("text.v325.brunehilde.demande.chope", g.At(Her, 21, Evening).Open(Her).Text);
        // Le midi aussi (décision de Damien du 29 décembre 2026) : à l'auberge devant sa soupe, pas avant à son poste.
        Assert.DoesNotContain("text.v325.capitaine.demande.lui", g.At(Him, 21, Morning).Answers(Him));
        Assert.Equal("text.v325.brunehilde.demande.chope", g.At(Her, 21, Noon).Open(Her).Text);
        g.At(Him, 21, Noon);
        Assert.DoesNotContain("text.v325.capitaine.demande.elle", g.Answers(Him));
        g.Say(Him, "text.v325.capitaine.demande.chope", "text.v325.capitaine.demande.lui", "text.v325.demande.lui.a_elle", "text.v325.demande.partir");
        Finished(g);
        long gained = g.A.World.Character.Xp - before;
        // Le lendemain soir, chacun s'en souvient ; Aubin aussi.
        Assert.Equal("text.v325.capitaine.apres", g.At(Him, 22, Evening).Open(Him).Text);
        Assert.Equal("text.v325.aubergiste.apres", g.At(Innkeeper, 22, Evening).Open(Innkeeper).Text);
        Assert.Equal("text.v325.brunehilde.apres", g.At(Her, 22, 20 * 60).Open(Her).Text);
        Assert.Equal("text.v325.aubin.apres", g.At(Aubin, 23, Morning).Open(Aubin).Text);
        return gained;
    }

    // --- Conditions ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_rang_G_la_commence_et_chaque_condition_compte()
    {
        string First(SavedCharacter hero) => new Game(_folder, hero).At(Aubin, 20, Morning).Open(Aubin).Node;
        Assert.Equal("v325_offre", First(Hero()));
        Assert.Equal("v325_offre", First(Hero(Known.Where(f => f != "fact.v323.machefer.verdict").Append("fact.ch4.chef.abattu"))));   // Mâchefer tué au camp
        Assert.Equal("membre", First(Hero(Known.Where(f => f != "fact.v323.machefer.verdict").Append("fact.ch4.chef.livre"))));   // livré, pas encore jugé
        Assert.Equal("membre", First(Hero(Known.Where(f => f != "fact.ch1.contrat.berenger"))));
        Assert.Equal("membre", First(Hero(Known.Where(f => f != "fact.ch1.maitresse.berenger"))));
        Assert.Equal("membre", First(Hero(camp: false)));
        // La paie du premier contrat pas encore choisie : le capitaine doit pouvoir la rappeler, la lettre attend.
        Assert.Equal("membre", First(Hero(quests: new Dictionary<string, QuestProgress> { ["quest.premier_contrat"] = new QuestProgress(QuestProgress.Reward) })));
        // Aubin la propose aussi à l'auberge, à l'heure de sa soupe.
        Assert.Equal("v325_offre", new Game(_folder, Hero()).At(Aubin, 20, 12 * 60 + 15).Open(Aubin).Node);
    }

    [Fact]
    public void Plus_tard_ne_ferme_rien_et_l_offre_revient_entiere()
    {
        Game g = new Game(_folder, Hero()).At(Aubin, 20, Morning).Say(Aubin, "text.v325.aubin.offre", "text.v325.aubin.offre.plus_tard");
        Assert.False(g.N.IsActive(Letter));
        DialogueView view = g.Open(Aubin);
        Assert.Equal(("text.v325.aubin.offre", (string?)null), (view.Text, view.Below));   // rien ne cache l'offre
        Assert.Contains("lettre cachetée", g.A.Text(view.Text), StringComparison.Ordinal);
    }

    // --- Les autres quêtes -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucune_autre_quete_n_est_cachee_chez_le_capitaine_ni_chez_Brunehilde()
    {
        StoryBook story = Story;
        Dialogue him = story.Dialogue("dialogue.capitaine"), her = story.Dialogue("dialogue.maitresse_guilde");
        // Une entrée de plus chez chacun (deux au plus permises chez le capitaine), et de la place pour les noces.
        Assert.Equal((31, 1), (him.Entries.Count, him.Entries.Count(e => e.Node.StartsWith("v325_", StringComparison.Ordinal))));
        Assert.Equal((13, 1), (her.Entries.Count, her.Entries.Count(e => e.Node.StartsWith("v325_", StringComparison.Ordinal))));
        // Avant elle, tout ce qui se rend ou se décide ; les offres, elles, restent à une réponse de là.
        foreach (Dialogue d in new[] { him, her })
        {
            int letter = d.Entries.ToList().FindIndex(e => e.Node == "v325_lettre");
            // Les seules étapes placées après sont celles de quêtes que la lettre suppose finies, leur récompense choisie comprise.
            // « Le Bourg d'Aube » : son étape « guilde » est l'inscription, déjà faite (l'offre d'Aubin demande le rang G par l'aveu de Brunehilde).
            HashSet<string> done = DoneBefore(story, Letter);
            Assert.Contains("quest.premier_contrat", done);
            done.Add("quest.bourg_d_aube");
            Assert.All(d.Entries.Skip(letter + 1), e => Assert.DoesNotContain(e.Conditions,
                c => c.Kind is ConditionKind.QuestAt or ConditionKind.QuestReward && !done.Contains(c.Id)));
        }
        // Le capitaine, la lettre en cours : l'offre de « Sous les pavés » se prend encore ; Brunehilde : la prime du Borgne.
        Game g = Accepted();
        g.At(Him, 20, 16 * 60).Say(Him, "text.v325.capitaine.lettre", "text.v3238.autre", "text.v3238.capitaine.v257_egouts_offre", "text.v257.capitaine.egouts.accepter");
        Assert.True(g.N.IsActive("quest.v257.sous_les_paves"));
        Assert.Contains("text.v325.capitaine.lettre.premier", g.Answers(Him));   // et la lettre reste devant l'attente de l'autre quête
        g.At(Her, 20, 17 * 60);
        Assert.Contains("text.v325.brunehilde.prime", g.Answers(Her));
        Assert.Contains("text.v325.brunehilde.lettre.premiere", g.Answers(Her));
    }

    /// <summary>Les quêtes que <paramref name="quest"/> suppose finies, de proche en proche.</summary>
    private static HashSet<string> DoneBefore(StoryBook story, string quest)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        var todo = new Stack<string>(new[] { quest });
        while (todo.Count > 0)
            foreach (StoryCondition c in story.Quest(todo.Pop()).Requires.Where(c => c.Kind == ConditionKind.QuestDone))
                if (done.Add(c.Id)) todo.Push(c.Id);
        return done;
    }

    [Fact]
    public void Hai_de_la_garde_on_peut_quand_meme_la_finir()
    {
        // La réputation ne bloque jamais une quête commencée (décision du 8 novembre 2026).
        SavedCharacter hero = Hero();
        SavedStory s = hero.Story;
        hero = hero.WithStory(new SavedStory(s.Facts, s.Quests, guild: s.Guild, reputation: new Dictionary<string, int> { ["guard"] = -900 }));
        Game g = Accepted(hero);
        g.At(Him, 20, 16 * 60).Say(Him, "text.v325.capitaine.lettre", "text.v325.capitaine.lettre.premier");
        Assert.Equal("brunehilde", g.Step);
    }

    // --- Nuit Rouge ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_Nuit_Rouge_n_empeche_pas_la_nuit_d_attente()
    {
        long red = January.StartUtc + 600;
        Dictionary<string, QuestProgress> At(string step) => new() { [Letter] = new QuestProgress(step) };
        Game him = new Game(_folder, Hero(Known.Append("fact.v325.lettre.remise").Append("fact.v325.lettre.capitaine").Append("fact.v325.lettre.brunehilde")
            .Append("fact.v325.brunehilde.d_abord").Append("fact.v325.nuit.brunehilde"), At("nuit_capitaine"))).At(Him, 20, Night, red);
        Assert.True(him.A.World.RedNightNow);
        him.Say(Him, "text.v325.capitaine.nuit", "text.v325.capitaine.nuit.courte");
        Assert.Equal("demande", him.Step);
        Game her = new Game(_folder, Hero(Known.Append("fact.v325.lettre.remise").Append("fact.v325.lettre.capitaine").Append("fact.v325.lettre.brunehilde")
            .Append("fact.v325.capitaine.d_abord").Append("fact.v325.nuit.capitaine"), At("nuit_brunehilde"))).At(Her, 20, Night, red);
        her.Say(Her, "text.v325.brunehilde.nuit", "text.v325.brunehilde.nuit.reponse");
        Assert.Equal("demande", her.Step);
    }

    // --- Données ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucune_fete_n_enleve_les_trois_a_leur_heure()
    {
        // Les grandes fêtes durent des jours réels : si l'un d'eux y était invité, la demande à l'auberge attendrait la fin de la fête.
        StoryBook story = Story;
        foreach (string npc in new[] { Aubin, Her, Him })
            Assert.All(story.Festivals.Where(f => f.Occasion is null), f => Assert.DoesNotContain(f.Guests, x => x.Npc == npc));   // leurs noces viennent après
        Assert.Equal(("chope", "zone.auberge"), (story.Npc(Him).SlotAt(Evening)!.Activity, story.Npc(Him).SlotAt(Evening)!.Zone));
        Assert.Equal(("taverne", "zone.auberge"), (story.Npc(Him).SlotAt(Noon)!.Activity, story.Npc(Him).SlotAt(Noon)!.Zone));
        Assert.Equal(new[] { "zone.auberge", "zone.auberge", null, null },
            new[] { 12 * 60 + 30, 13 * 60 + 59, 12 * 60 + 29, 14 * 60 }.Select(m => story.Npc(Him).SlotAt(m)!.Zone));
        Assert.Equal("poste", story.Npc(Him).SlotAt(Night)!.Activity);
    }

    [Fact]
    public void Textes_courts_dans_le_style_du_jeu_et_tous_employes()
    {
        string story = File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory));
        string[] forbidden = { "ok", "super", "cool", "stress", "timing", "bug", "mec", "en fait", "kilomètre", "minute" };
        List<string> keys = V11TestData.Texts.Entries.Keys.Where(k => k.StartsWith("text.v325.", StringComparison.Ordinal)).ToList();
        Assert.Equal(72, keys.Count);
        foreach (string key in keys)
        {
            string text = V11TestData.Texts.Get(key);
            Assert.Contains("\"" + key + "\"", story, StringComparison.Ordinal);
            Assert.InRange(text.Length, 5, 260);
            Assert.DoesNotContain("...", text, StringComparison.Ordinal);
            Assert.DoesNotContain("’", text, StringComparison.Ordinal);
            Assert.Equal(text.Count(c => c == '«'), text.Count(c => c == '»'));
            string words = " " + new string(text.ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray()) + " ";
            Assert.All(forbidden, w => Assert.DoesNotContain(" " + w + " ", words, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Formats_inchanges_et_contenu_versionne()
    {
        Assert.Equal((21, "0.59.0-provisoire"), (Story.SchemaVersion, Story.ContentVersion));
        Assert.Equal("0.92.0-provisoire", V11TestData.Texts.ContentVersion);
        Assert.Equal((50, 21), (SaveValidator.CurrentSchemaVersion, StoryValidator.CurrentSchemaVersion));
    }

    // --- Lieux d'essai ---------------------------------------------------------------------------------------------------------------------

    private AdventureSession Trial(string place)
    {
        string path = Path.Combine(_folder, place + ".json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    [Fact]
    public void Lieu_d_essai_au_debut_de_la_quete()
    {
        AdventureSession a = Trial(EssaiSave.LetterPlace);
        Assert.Equal(DialogueRefusal.None, a.World.Talk(Aubin, out DialogueView? view));
        Assert.Equal("v325_offre", view!.Node);
        Assert.Equal(DialogueRefusal.None, a.World.Choose(view.Options.Single(o => o.Text == "text.v325.aubin.offre.accepter").Index, out _, out _));
        Assert.True(a.World.Narrative!.IsActive(Letter));
        Assert.Contains(EssaiSave.LetterPlace, EssaiSave.Usage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EssaiSave.LetterHerPlace, "text.v325.capitaine.demande.elle")]
    [InlineData(EssaiSave.LetterHimPlace, "text.v325.capitaine.demande.lui")]
    public void Lieux_d_essai_de_la_demande(string place, string answer)
    {
        AdventureSession a = Trial(place);
        Assert.Equal("demande", a.World.Narrative!.CurrentStep(Letter)!.Id);
        Assert.Equal(DialogueRefusal.None, a.World.Talk(Him, out DialogueView? view));
        Assert.Contains(view!.Options, o => o.Text == answer);
    }
}
