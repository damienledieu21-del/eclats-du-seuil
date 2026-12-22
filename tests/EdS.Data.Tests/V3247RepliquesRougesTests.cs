using System.Text.RegularExpressions;
using EdS.Data.Json;
using EdS.Data.Moon;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Décision de Damien du 22 décembre 2026 : la Nuit Rouge, chaque PNJ rentré dit d'abord, derrière sa porte, une phrase propre à lui
/// (<c>homes[].words</c> de <c>moon.json</c>, version 3) ; ceux qui restent (l'aubergiste, la garde) ont la leur dans l'histoire. Ses quêtes
/// restent toutes à prendre et à rendre ; les autres nuits, rien ne change.
/// </summary>
[Trait("Category", "World")]
public sealed class V3247RepliquesRougesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3247r_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly long InRedNight = LunarCalendar.RedNightOf(2027, 1).StartUtc + 600;

    private static readonly Lazy<MoonBook> Lune = new(() => MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory),
        ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog).Zones[0], V11TestData.ItemsCatalog,
        V11TestData.ShippedMerchants, V11TestData.Texts).Book!);

    private static string Words(string npc) => V11TestData.Texts.Get(Lune.Value.WordsOf(npc)!);

    private static SavedCharacter Hero(IEnumerable<string>? facts = null, params (string Quest, string Step)[] quests) =>
        V11TestData.Hero().WithStory(new SavedStory(facts, quests.ToDictionary(q => q.Quest, q => new QuestProgress(q.Step))));

    /// <summary>L'aventure à 22 h 05, le héros devant la porte de Nuit Rouge de <paramref name="npc"/> (ou à <paramref name="at"/>).</summary>
    private AdventureSession Night(string npc, bool red, SavedCharacter hero, GroundVector? at = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        hero = hero.WithRebuilds(new SavedRebuilds(new[] { new SavedRebuild("hameau", 0, null, true) }));   // le charron est revenu
        GroundVector place = V3247LuneCorrectifsTests.Standing(at ?? Lune.Value.HomeOf(npc)!.Value);
        SaveStore.Write(save, new WorldSave("zone.vallons", EssaiSave.TickAt(20, 22 * 60 + 5), 0, new[] { PlayerCharacters.PlacesKey }, hero)
            .WithResume(new SavedResume("place_du_bourg", null, new SavedResumePosition(place, new GroundVector(EdS.Domain.Numerics.Fixed.Zero, EdS.Domain.Numerics.Fixed.FromInt(1))))));
        AdventureSession a = red ? AdventureSession.LoadAt(DataDirectory, Scenarios, save, InRedNight) : AdventureSession.Load(DataDirectory, Scenarios, save);
        a.Advance(0.05);
        a.DrainMessages();
        Assert.Equal(red, a.World.RedNightHere);
        return a;
    }

    private static string Talk(AdventureSession a, string npc)
    {
        Assert.Equal(DialogueRefusal.None, a.World.Talk(npc, out _));
        return a.DialogueText!;
    }

    // ---- Les phrases ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Tout_PNJ_rentre_a_sa_phrase_et_aucune_ne_ressemble_a_une_autre()
    {
        Assert.Equal(39, Lune.Value.Homes.Count);
        var said = Lune.Value.Homes.Select(h => (h.Npc, Key: h.Words!)).ToList();
        said.AddRange(Stay.Select(n => ("npc." + n, RedKey(n))));
        Assert.All(said, s => Assert.True(V11TestData.Texts.Has(s.Key), s.Npc));
        Assert.Equal(said.Count, said.Select(s => V11TestData.Texts.Get(s.Key)).Distinct(StringComparer.Ordinal).Count());
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string npc, string key) in said)
        {
            string text = V11TestData.Texts.Get(key);
            Assert.InRange(text.Length, 40, 230);   // deux lignes de la fenêtre du dialogue
            Assert.DoesNotMatch("[\u2019\u00a0\u202f]", text);   // apostrophes et espaces des textes existants
            // Pas deux phrases qui se ressemblent : aucune suite de cinq mots en commun, hors de l'indication « (À travers la porte) ».
            string[] words = Regex.Matches(Regex.Replace(text, @"^\([^)]*\)", "").ToLowerInvariant(), @"\p{L}+").Select(m => m.Value).ToArray();
            foreach (string run in Enumerable.Range(0, Math.Max(0, words.Length - 4)).Select(i => string.Join(' ', words.Skip(i).Take(5))).Distinct())
                Assert.True(seen.TryAdd(run, npc), $"{npc} et {seen[run]} : « {run} »");
        }
    }

    /// <summary>Ceux qui restent la Nuit Rouge et ont leur réplique dans l'histoire (condition « moon ») ; Vesprin ne vient que cette nuit-là.</summary>
    private static readonly string[] Stay = { "aubergiste", "gaspard", "capitaine", "archer_garde", "thibaut", "v3242.guetteur_hameau", "guetteuse", "habitant" };

    private static string RedKey(string npc) => "text.v3247.lune." + npc.Split('.').Last() + ".rouge";

    private static readonly HashSet<ConditionKind> Quests = new()
    { ConditionKind.QuestAt, ConditionKind.QuestActive, ConditionKind.QuestReward, ConditionKind.QuestNotStarted, ConditionKind.ContestOpen, ConditionKind.NotFact };

    [Fact]
    public void L_aubergiste_et_la_garde_ont_leur_phrase_sur_chaque_accueil_et_les_PNJ_rentres_seulement_dans_la_lune()
    {
        StoryBook story = V11TestData.Book(V11TestData.Zone());
        static bool Red(DialogueLine l) => l.Conditions.Any(c => c.Kind == ConditionKind.Moon && c.Id == "red");
        foreach (string who in Stay)
        {
            Dialogue d = story.Dialogue(story.Npc("npc." + who).Dialogue);
            // « La nuit » passait avant la réplique de Gaspard : elle ne se voyait jamais. Chaque accueil l'a, en premier.
            foreach (DialogueEntry e in d.Entries.Where(e => !e.Conditions.Any(c => Quests.Contains(c.Kind))))
            {
                DialogueLine line = d.Nodes.Single(n => n.Id == e.Node).Lines[0];
                Assert.True(Red(line) && V11TestData.Texts.Get(line.Text).StartsWith(V11TestData.Texts.Get(RedKey(who)), StringComparison.Ordinal), who + " " + e.Node);
            }
        }
        // Une réplique ne cache jamais une offre : là où une réponse commence une quête ou inscrit à un concours, le texte du nœud est dessous.
        int offers = 0;
        foreach (DialogueNode n in story.Dialogues.SelectMany(d => d.Nodes).Where(n => n.Lines.Any(Red)
            && n.Choices.Any(c => c.Effects.Any(e => e.Kind == EffectKind.StartQuest || e.Kind == EffectKind.Contest))))
        {
            offers++;
            Assert.EndsWith("\n" + V11TestData.Texts.Get(n.Text), V11TestData.Texts.Get(n.Lines.First(Red).Text), StringComparison.Ordinal);
        }
        Assert.Equal(3, offers);   // les peaux de Mathurin, les deux concours de tir d'Aldric
        foreach (MoonHome h in Lune.Value.Homes)
            Assert.DoesNotContain(story.Dialogue(story.Npc(h.Npc).Dialogue).Nodes.SelectMany(n => n.Lines), Red);
    }

    // ---- Derrière la porte ------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("npc.lison")]
    [InlineData("npc.maelle")]   // « la nuit » passait avant sa réplique de l'histoire
    [InlineData("npc.v3246b.prevot")]
    [InlineData("npc.v3246d.commis_comptoir")]
    [InlineData("npc.fauconnier")]
    [InlineData("npc.charron_hameau")]
    public void La_phrase_remplace_l_accueil_et_les_reponses_restent(string npc)
    {
        // Les quêtes de Lison, de Maëlle et d'Aymar sont finies : il ne reste que leur accueil.
        SavedCharacter hero = Hero(new[] { StoryValidator.MetFact(npc) }, ("quest.traces_sous_le_moulin", QuestProgress.Done), ("quest.puits_qui_murmure", QuestProgress.Done),
            ("quest.apprentie_de_maelle", QuestProgress.Done), ("quest.v320.serment_de_galeran", QuestProgress.Done), ("quest.v32327.dressage_de_virevent", QuestProgress.Done));
        AdventureSession red = Night(npc, true, hero);
        Assert.True(red.World.NpcBehindDoor(red.World.Narrative!.Book.Npc(npc)));
        Assert.Equal(Words(npc), Talk(red, npc));
        Assert.False(red.DialogueTextTaller);
        // La même nuit sans la lune, à sa place : l'accueil d'avant, les mêmes réponses.
        AdventureSession plain = Night(npc, false, hero);
        GroundVector at = plain.World.NpcPosition(plain.World.Narrative!.Book.Npc(npc));
        plain = Night(npc, false, hero, at);
        string text = Talk(plain, npc);
        Assert.Null(plain.World.DoorWords);
        Assert.Equal(plain.Text(plain.Dialogue!.Text), text);
        Assert.NotEqual(Words(npc), text);
        Assert.Equal(plain.Dialogue.Node, red.Dialogue!.Node);
        // Les réponses de l'histoire (une réponse de fête dépend de la date, donnée la Nuit Rouge seulement).
        Assert.Equal(plain.Dialogue.Options.Select(o => (o.Index, o.Text)), red.Dialogue.Options.Select(o => (o.Index, o.Text)));
    }

    [Fact]
    public void Une_quete_se_prend_derriere_la_porte()
    {
        AdventureSession a = Night("npc.boulanger", true, Hero(new[] { "fact.met.boulanger" }));
        string text = Talk(a, "npc.boulanger");
        Assert.Equal("accueil", a.Dialogue!.Node);
        // La demande reste entière, la phrase au-dessus.
        Assert.Equal(Words("npc.boulanger") + "\n" + a.Text(a.Dialogue.Text), text);
        Assert.True(a.DialogueTextTaller);
        Assert.Contains("deux miches", text, StringComparison.Ordinal);
        Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().FindIndex(r => r.StartsWith("Donnez-les-moi", StringComparison.Ordinal))));
        Assert.Equal("odile", a.World.Narrative!.CurrentStep("quest.pain_du_matin")?.Id);
        // La suite du dialogue est celle des autres nuits.
        Assert.Null(a.World.DoorWords);
        Assert.False(a.DialogueTextTaller);
        Assert.Equal(a.Text(a.Dialogue!.Text), a.DialogueText);
    }

    /// <summary>L'aventure à 22 h 05 la Nuit Rouge, dans l'intérieur <paramref name="zone"/>, le héros à côté de <paramref name="npc"/>.</summary>
    private AdventureSession Inside(string zone, string npc, SavedCharacter hero)
    {
        AdventureSession Open(SavedResume? resume)
        {
            string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
            Directory.CreateDirectory(Path.GetDirectoryName(save)!);
            var game = new WorldSave(zone, EssaiSave.TickAt(20, 22 * 60 + 5), 0, new[] { PlayerCharacters.PlacesKey }, hero);
            SaveStore.Write(save, resume is null ? game : game.WithResume(resume));
            AdventureSession a = AdventureSession.LoadAt(DataDirectory, Scenarios, save, InRedNight);
            a.Advance(0.05);
            return a;
        }
        AdventureSession door = Open(null);
        Assert.Equal(MoonSky.Red, door.World.MoonSky);
        GroundVector to = door.World.NpcPosition(door.World.Narrative!.Book.Npc(npc));
        foreach ((int x, int z) in new[] { (0, 2), (2, 0), (0, -2), (-2, 0) })
        {
            var at = new GroundVector(to.X + EdS.Domain.Numerics.Fixed.FromInt(x), to.Z + EdS.Domain.Numerics.Fixed.FromInt(z));
            AdventureSession a = Open(new SavedResume(door.World.Definition!.Entry.Id, null, new SavedResumePosition(at, new GroundVector(EdS.Domain.Numerics.Fixed.Zero, EdS.Domain.Numerics.Fixed.FromInt(1)))));
            if (a.World.Narrative!.CanReach(npc)) return a;
        }
        throw new InvalidOperationException($"{npc} hors de portée dans {zone}.");
    }

    [Fact]
    public void L_offre_de_Mathurin_reste_lisible_et_se_prend_la_Nuit_Rouge()
    {
        AdventureSession a = Inside("zone.auberge", "npc.aubergiste", Hero(new[] { "fact.met.aubergiste" }));
        Assert.Equal(V11TestData.Texts.Get(RedKey("aubergiste")) + "\n" + a.Text(a.World.Narrative!.Book.Dialogue("dialogue.aubergiste").Node("accueil").Text), Talk(a, "npc.aubergiste"));
        Assert.Contains("peaux de loup", a.DialogueText, StringComparison.Ordinal);
        Assert.True(a.DialogueTextTaller);
        Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().IndexOf("Je t'en rapporte trois.")));
        Assert.True(a.World.Narrative.IsActive("quest.peaux_pour_l_auberge"));
    }

    [Fact]
    public void Rosalie_parle_chez_elle_pas_a_travers_une_porte()
    {
        AdventureSession a = Inside("zone.maison", "npc.habitant", Hero(new[] { "fact.met.habitant" }, ("quest.chat_de_rosalie", QuestProgress.Done), ("quest.derniere_lanterne", QuestProgress.Done)));
        string text = Talk(a, "npc.habitant");
        Assert.Equal(V11TestData.Texts.Get(RedKey("habitant")), text);
        Assert.DoesNotContain("porte)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Une_quete_se_rend_derriere_la_porte()
    {
        AdventureSession a = Night("npc.boulanger", true, Hero(new[] { "fact.met.boulanger" }, ("quest.pain_du_matin", "retour")));
        long money = a.World.Character.Money;
        string text = Talk(a, "npc.boulanger");
        Assert.Equal("retour", a.Dialogue!.Node);
        Assert.StartsWith(Words("npc.boulanger") + "\nLivrées toutes les deux ?", text, StringComparison.Ordinal);
        Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().IndexOf("Merci, Firmin.")));
        for (int i = 0; i < 4; i++) a.Advance(0.05);
        Assert.True(a.World.Narrative!.IsDone("quest.pain_du_matin"));
        Assert.Equal(money + 60, a.World.Character.Money);
    }

    [Fact]
    public void Au_premier_dialogue_il_se_presente_aussi()
    {
        AdventureSession a = Night("npc.v3246b.commis_forge", true, Hero());
        Assert.Equal(Words("npc.v3246b.commis_forge") + "\n" + a.Text("text.v3246b.commis_forge.accueil"), Talk(a, "npc.v3246b.commis_forge"));
        a.CloseDialogue();
        Assert.Null(a.World.DoorWords);
        Assert.Equal(Words("npc.v3246b.commis_forge"), Talk(a, "npc.v3246b.commis_forge"));   // il le connaît, maintenant
    }

    [Fact]
    public void Renart_compagnon_n_est_pas_derriere_sa_porte()
    {
        SavedCharacter hero = Hero(new[] { "fact.met.renart" }).WithCompanions(new SavedCompanions(1, new[] { new SavedCompanion("companion.renart") }, new[] { "companion.renart" }));
        AdventureSession a = Night("npc.renart", true, hero);
        for (int i = 0; i < 20; i++) a.Advance(0.05);
        Assert.False(a.World.NpcBehindDoor(a.World.Narrative!.Book.Npc("npc.renart")));
        Assert.NotEqual(Words("npc.renart"), Talk(a, "npc.renart"));
        Assert.Null(a.World.DoorWords);
    }

    [Fact]
    public void Le_capitaine_reste_dehors_et_dit_la_sienne()
    {
        SavedCharacter hero = Hero(new[] { "fact.met.capitaine" });
        AdventureSession find = Night("npc.capitaine", true, hero, Lune.Value.HomeOf("npc.renart"));
        GroundVector at = find.World.NpcPosition(find.World.Narrative!.Book.Npc("npc.capitaine"));
        Assert.Equal(V11TestData.Texts.Get(RedKey("capitaine")), Talk(Night("npc.capitaine", true, hero, at), "npc.capitaine"));
        Assert.StartsWith("La nuit, la garde des Vallons, c'est moi", Talk(Night("npc.capitaine", false, hero, at), "npc.capitaine"), StringComparison.Ordinal);
    }

    [Fact]
    public void La_fenetre_du_dialogue_prend_deux_lignes_de_plus()
    {
        string book = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.cs"));
        Assert.Contains("float above = a.DialogueTextTaller ? 56f : 0f;", book, StringComparison.Ordinal);
        // Revue Codex de la PR #423 : les réponses, placées depuis le haut, descendent d'autant (elles couvraient la fin du texte).
        Assert.Contains("_speech.Rect.sizeDelta = new Vector2(1220f, 80f + above);", book, StringComparison.Ordinal);
        Assert.Contains("UiKit.Place(_answers[i].Rect, new Vector2(650f, 160f + above + i * 50f)", book, StringComparison.Ordinal);
        Assert.Contains("float height = 170f + above + answers.Count * 50f + 50f;", book, StringComparison.Ordinal);
    }
}
