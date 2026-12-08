namespace EdS.Data.Tests;

/// <summary>
/// V3.08 : corrections de l'essai joué du 8 décembre 2026, soir (jeu construit, PC de Damien). Scripts Unity : vérifiés dans leurs sources.
/// </summary>
[Trait("Category", "World")]
public sealed class V308EssaiTests
{
    private static string Root => Lot93UnityPackageTests.Root;

    private static string Game(string file) => File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void Nouvelle_partie_ouverte_par_morceaux_derriere_l_ecran_titre_plein()
    {
        string game = Game("EdsGame.cs");
        // Défaut 2 : plus d'ouverture d'un bloc (2,5 s figées) ; la partie lue sur un fil de calcul puis ouverte par morceaux.
        Assert.DoesNotContain("if (BackupSave()) StartAdventure();", game);
        int choice = game.IndexOf("_title.TakeChoice() == TitleAction.NewGame", StringComparison.Ordinal);
        int reopen = game.IndexOf("StartCoroutine(ReopenAdventure());", choice, StringComparison.Ordinal);
        Assert.True(choice > 0 && reopen > choice && reopen - choice < 1200);
        Assert.Contains("_ready = false;", game.Substring(choice, reopen - choice));
        // L'écran titre reste plein : son fondu de sortie n'avance que la partie prête.
        string title = Game("TitleView.cs");
        Assert.Contains("if (canShow) _leaving += unscaledDelta;", title);
    }

    [Fact]
    public void Le_rapport_de_l_essai_pose_la_question_de_la_carriere()
    {
        string report = File.ReadAllText(Path.Combine(Root, "docs", "ESSAI_JOUE_2026-12-08_SOIR.md"));
        Assert.Contains("Questions pour Damien", report);
        Assert.Contains("niveau minimum 6", report);
    }
}
