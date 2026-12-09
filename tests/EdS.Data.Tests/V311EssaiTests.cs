using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.11 : corrections de l'essai joué du 9 décembre 2026 (nuit) et choix de Damien du 9 décembre 2026, 9 h 41 (« Je choisis tes
/// recommandations puis 3.11 »). Ce qu'il faut réunir pour une étape, compté dans le sac ; textes ; scripts Unity : vérifiés dans leurs sources.
/// </summary>
[Trait("Category", "World")]
public sealed class V311EssaiTests : IDisposable
{
    private const string Mission = "quest.traces_sous_le_moulin";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v311_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession AtTheLockedDoor(params ItemStack[] bag)
    {
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        var story = new SavedStory(Array.Empty<string>(), new Dictionary<string, QuestProgress> { [Mission] = new QuestProgress("passage") },
            new Dictionary<string, int>());
        SavedCharacter hero = PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression).WithStory(story);
        string save = Path.Combine(_folder, "partie" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero.WithItems(hero.Inventory.Concat(bag), hero.Equipment)));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        return a;
    }

    [Fact]
    public void Le_journal_compte_ce_qu_il_faut_reunir_pour_la_porte_du_moulin()
    {
        // Défaut 7 : la ferrure que Maëlle pose, et, tant qu'elle manque, le minerai de sa recette (trois à la forge).
        Assert.Equal("Ferrure 0/1 · Minerai de fer 0/3", AtTheLockedDoor().StepNeeds(Mission));
        Assert.Equal("Ferrure 0/1 · Minerai de fer 2/3", AtTheLockedDoor(new ItemStack("item.minerai_de_fer", 2)).StepNeeds(Mission));
        Assert.Equal("Ferrure 0/1 · Minerai de fer 3/3", AtTheLockedDoor(new ItemStack("item.minerai_de_fer", 5)).StepNeeds(Mission));
        Assert.Equal("Ferrure 1/1", AtTheLockedDoor(new ItemStack("item.ferrure", 1)).StepNeeds(Mission));
        Assert.Null(AtTheLockedDoor().StepNeeds("quest.inconnue"));
    }

    [Fact]
    public void Les_textes_de_Maelle_et_de_la_meute()
    {
        string texts = File.ReadAllText(Path.Combine(DataDirectory, "world", "texts", "fr.json"));
        // Défaut 6 : le joueur demande à Maëlle de poser la ferrure ; la porte s'ouvre à la halte suivante (comme le dit le journal).
        Assert.Contains("\"text.maelle.ferrure.poser\": \"La ferrure tiendra : pose-la sur la porte du moulin.\"", texts, StringComparison.Ordinal);
        Assert.Contains("\"text.maelle.faite\": \"Voilà. La porte du moulin s'ouvrira après ta prochaine halte.", texts, StringComparison.Ordinal);   // V3.12 : suite
        // Question 1 (choix C de Damien) : le niveau conseillé de la meute, dès l'entrée du pré.
        // V3.12 (choix A3 de Damien) : avec l'équipement donné au chapitre 1.
        Assert.Contains("Méfie-toi de la meute (niveau 4 conseillé, avec l'équipement d'Odile et de Maëlle).\"", texts, StringComparison.Ordinal);
        Assert.Contains("Vaincs trois loups pour approcher (niveau 4 conseillé, avec l'équipement d'Odile et de Maëlle).\"", texts, StringComparison.Ordinal);
        Assert.Contains("\"text.ui.journal.needs\": \"À réunir :\"", texts, StringComparison.Ordinal);
    }

    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void La_halte_se_construit_par_morceaux()
    {
        // Défauts 1 et 2 : toute session après la première (halte comprise) passe par la construction par morceaux, sa carte préparée sur un
        // fil de calcul puis gardée parmi les cartes connues (la reprise suivante la reprend).
        string game = Game("EdsGame.cs");
        Assert.Contains("bool stepped = _shownZone != null;", game, StringComparison.Ordinal);
        Assert.DoesNotContain("bool stepped = zoneChange || revive;", game, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_moulin_passe_en_transparence_avec_la_camera_dedans()
    {
        // Défaut 5 : sous l'avant-toit du moulin, la caméra dans sa boîte le fait passer en transparence (comme un porche, V3.00).
        string space = Game("SpaceView.cs");
        Assert.Contains("AddModelOccluders(mill, true);", space, StringComparison.Ordinal);
        Assert.Contains("HasShell = shell, ShellMin = shell ? box.min : Vector3.zero, ShellMax = shell ? box.max : Vector3.zero", space, StringComparison.Ordinal);
        string book = Game("AdventureBook.cs");
        Assert.Contains("string needs = q.Done ? null : a.StepNeeds(q.Id);", book, StringComparison.Ordinal);
    }
}
