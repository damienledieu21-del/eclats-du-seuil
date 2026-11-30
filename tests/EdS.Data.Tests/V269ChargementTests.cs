namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.69 (essai joué du 30 novembre 2026, point 3) : un changement de zone montre l'écran de chargement avant de construire la
/// zone, et chronomètre la construction dans le journal du jeu.
/// </summary>
public class V269ChargementTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    [Fact]
    public void L_ecran_est_montre_avant_la_construction_de_la_zone()
    {
        string game = Game("EdsGame.cs");
        Assert.Contains("if (a.Opened != _shownSession) ChangeSession(a);", game, StringComparison.Ordinal);
        int hold = game.IndexOf("_loading.StartHold(", StringComparison.Ordinal);
        int build = game.IndexOf("                ShowAdventureSession();\n            }\n            catch (Exception e)", StringComparison.Ordinal);
        Assert.True(hold > 0 && build > hold, "l'écran de chargement doit être tenu avant la construction de la zone");
        Assert.Contains("Debug.Log(\"Changement de zone : \"", game, StringComparison.Ordinal);
        Assert.Contains("_loading.EndHold();", game, StringComparison.Ordinal);   // dans un finally : l'écran n'est jamais tenu à jamais
    }

    [Fact]
    public void L_ecran_tenu_est_opaque_et_ne_se_laisse_pas_abreger()
    {
        string view = Game("LoadingView.cs");
        Assert.Contains("float alpha = Holding ? 1f", view, StringComparison.Ordinal);
        Assert.Contains("if (!Active || Holding) return;", view, StringComparison.Ordinal);
    }
}
