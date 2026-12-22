using System.Text.Json.Nodes;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Une réplique du moment (retrouvailles, activité, saison…) ne cache jamais le texte d'un nœud qui propose ou fait rendre une quête : elle est
/// au-dessus (<see cref="DialogueView.Below"/>). Sans cela, « Je t'en rapporte trois. » se lisait sans savoir trois quoi.
/// </summary>
[Trait("Category", "World")]
public sealed class V3247OffresLisiblesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3247o_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    /// <summary>L'aventure dans l'auberge, le héros à côté de Mathurin.</summary>
    private AdventureSession AtTheInn(SavedCharacter hero, string? data = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        // La salle à 18 h 30, Mathurin derrière son comptoir.
        SaveStore.Write(save, new WorldSave("zone.auberge", EssaiSave.TickAt(20, 18 * 60 + 30), 0, new[] { PlayerCharacters.PlacesKey }, hero)
            .WithResume(new SavedResume("coin_du_feu", null, new SavedResumePosition(
                new GroundVector(EdS.Domain.Numerics.Fixed.Zero, EdS.Domain.Numerics.Fixed.FromRaw(14_000)),
                new GroundVector(EdS.Domain.Numerics.Fixed.Zero, EdS.Domain.Numerics.Fixed.FromInt(1))))));
        AdventureSession a = AdventureSession.Load(data ?? DataDirectory, Scenarios, save);
        a.Advance(0.05);
        Assert.True(a.World.Narrative!.CanReach("npc.aubergiste"));
        return a;
    }

    private static SavedCharacter Hero(params (string Quest, string Step)[] quests) => V11TestData.Hero()
        .WithStory(new SavedStory(new[] { "fact.met.aubergiste" }, quests.ToDictionary(q => q.Quest, q => new QuestProgress(q.Step))));

    [Fact]
    public void La_quete_de_Mathurin_se_lit_et_se_prend_quand_on_le_connait_deja()
    {
        AdventureSession a = AtTheInn(Hero());
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.aubergiste", out DialogueView? view));
        Assert.Equal("accueil", view!.Node);
        Assert.NotEqual("text.aubergiste.accueil", view.Text);   // une réplique de retrouvailles
        Assert.Equal("text.aubergiste.accueil", view.Below);
        Assert.Equal(a.Text(view.Text) + "\n" + a.Text("text.aubergiste.accueil"), a.DialogueText);
        Assert.Contains("peaux de loup", a.DialogueText, StringComparison.Ordinal);
        Assert.True(a.DialogueTextTaller);
        Assert.Equal(DialogueRefusal.None, a.Choose(a.DialogueAnswers.ToList().IndexOf("Je t'en rapporte trois.")));
        Assert.True(a.World.Narrative!.IsActive("quest.peaux_pour_l_auberge"));
        Assert.Equal(a.Text(a.Dialogue!.Text), a.DialogueText);
    }

    [Fact]
    public void Sans_quete_a_prendre_ni_a_rendre_la_replique_remplace_toujours_le_texte()
    {
        AdventureSession a = AtTheInn(Hero(("quest.peaux_pour_l_auberge", QuestProgress.Done)));
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.aubergiste", out DialogueView? view));
        Assert.Equal("apres", view!.Node);
        Assert.Null(view.Below);
        Assert.Equal(a.Text(view.Text), a.DialogueText);
    }

    /// <summary>Les données livrées, plus une réplique de retrouvailles sur le nœud <paramref name="node"/> de Mathurin.</summary>
    private string DataWithGreetingOn(string node)
    {
        string copy = Path.Combine(_folder, "data");
        foreach (string file in Directory.EnumerateFiles(DataDirectory, "*", SearchOption.AllDirectories))
        {
            string to = Path.Combine(copy, Path.GetRelativePath(DataDirectory, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        string path = Path.Combine(copy, "world", "story.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        JsonNode dialogue = root["data"]!["dialogues"]!.AsArray().Single(d => (string?)d!["id"] == "dialogue.aubergiste")!;
        dialogue["nodes"]!.AsArray().Single(n => (string?)n!["id"] == node)!["lines"] = new JsonArray(new JsonObject
        {
            ["conditions"] = new JsonArray(new JsonObject { ["if"] = "fact", ["id"] = "fact.met.aubergiste" }),
            ["text"] = "text.v1910.aubergiste.retrouvailles",
        });
        File.WriteAllText(path, root.ToJsonString());
        return copy;
    }

    [Fact]
    public void Le_texte_d_une_quete_a_rendre_reste_affiche_apres_que_l_etape_est_franchie()
    {
        // « Parler à Mathurin » : l'étape est remplie en ouvrant le dialogue, et franchie au tick suivant, dialogue encore ouvert.
        AdventureSession a = AtTheInn(Hero(("quest.bourg_d_aube", "mathurin")), DataWithGreetingOn("ch2_vol"));
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.aubergiste", out DialogueView? view));
        Assert.Equal("ch2_vol", view!.Node);
        Assert.NotNull(view.Below);
        string shown = a.DialogueText!;
        a.Advance(0.2);
        Assert.NotEqual("mathurin", a.World.Narrative!.CurrentStep("quest.bourg_d_aube")!.Id);
        Assert.Equal("ch2_vol", a.Dialogue!.Node);
        Assert.Equal(view.Below, a.Dialogue.Below);
        Assert.Equal(shown, a.DialogueText);
    }

    /// <summary>
    /// Les répliques d'un fait de l'histoire qui redisent toute l'affaire à leur façon (vérifiées à la main). Une nouvelle réplique de ce genre
    /// sur un nœud de quête s'ajoute ici seulement si elle se suffit : on y lit ce qu'on propose ou ce qu'on rend.
    /// </summary>
    private static readonly string[] WholeTexts =
    {
        "text.v323.machefer.josse.bourse.ordre", "text.v3242.revanche.josse.offre.parjure", "text.v323.machefer.thibaut.cache.traces",
        "text.v323.machefer.reflet.exil", "text.v323.machefer.reflet.parjure", "text.v323.machefer.reflet.carriere",
        "text.v257.capitaine.machefer.livre", "text.v323.machefer.reflet.retour.piece", "text.v323.machefer.capitaine.verdict.marche",
    };

    [Fact]
    public void Aucune_replique_ne_cache_une_quete_a_prendre_ou_a_rendre()
    {
        StoryBook story = V11TestData.Book(V11TestData.Zone());
        var rewritten = new List<string>();
        foreach (Dialogue d in story.Dialogues)
            foreach (DialogueNode n in d.Nodes)
            {
                bool business = n.Choices.Any(c => c.Effects.Any(e => e.Kind is EffectKind.StartQuest or EffectKind.Contest))
                    || d.Entries.Any(e => e.Node == n.Id && e.Conditions.Any(c => c.Kind is ConditionKind.QuestAt or ConditionKind.QuestReward));
                if (!business) continue;
                foreach (DialogueLine line in n.Lines)
                {
                    // La lune : la réplique reprend elle-même le texte du nœud (PR #423). Sur un concours, celle qui passe devant tant qu'il est
                    // ouvert le reprend ; la suivante ne vient que concours fermé, sans rien à cacher.
                    if (line.Conditions.Any(c => c.Kind == ConditionKind.Moon))
                    {
                        bool closedContest = !n.Choices.Any(c => c.Effects.Any(e => e.Kind == EffectKind.StartQuest))
                            && n.Lines.TakeWhile(l => l != line).Any(l => l.Conditions.Any(c => c.Kind == ConditionKind.ContestOpen));
                        if (!closedContest) Assert.True(V11TestData.Texts.Get(line.Text).EndsWith("\n" + V11TestData.Texts.Get(n.Text), StringComparison.Ordinal), line.Text);
                    }
                    else if (line.Conditions.Any(c => c.Kind == ConditionKind.Fact && !c.Id.StartsWith("fact.met.", StringComparison.Ordinal)))
                        rewritten.Add(line.Text);
                    // Les autres (connaissance, activité, saison, réputation…) : le moteur garde le texte du nœud dessous.
                }
            }
        Assert.Equal(WholeTexts.Order(StringComparer.Ordinal), rewritten.Distinct().Order(StringComparer.Ordinal));
    }
}
