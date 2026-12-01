namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.70 (essai joué du 30 novembre 2026, points 4 et 5) : un voyage rapide grisé dit pourquoi au clic ; un appui sans clic derrière
/// lui est écrit dans le journal du jeu.
/// </summary>
public class V270ClicsTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    [Fact]
    public void Un_voyage_refuse_dit_pourquoi()
    {
        Assert.Contains("else refused?.Invoke();", Game("UiKit.cs"), StringComparison.Ordinal);
        Assert.Contains("() => RefuseTravel(index)", Game("AdventureBook.Travel.cs"), StringComparison.Ordinal);
        // Revue Codex de la PR #284 : le refus s'affiche dans le livre (au-dessus du HUD), plus par les annonces du HUD qu'il recouvre.
        Assert.DoesNotContain("TakeTravelNotice", Game("EdsGame.cs"), StringComparison.Ordinal);
        Assert.Contains("_travelState.Value = !string.IsNullOrEmpty(_travelNotice) ? _travelNotice", Game("AdventureBook.Travel.cs"), StringComparison.Ordinal);
        // Revue Codex : le refus est oublié dès qu'on quitte la carte (ou le livre).
        Assert.Contains("if (!book || screens.Open != AdventureScreens.Panel.Map) _travelNotice = null;", Game("AdventureBook.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_appui_sans_clic_est_ecrit_dans_le_journal()
    {
        string kit = Game("UiKit.cs");
        Assert.Contains("ClickWatch.Up(name, eventData)", kit, StringComparison.Ordinal);
        Assert.Contains("ClickWatch.Clicked(name);", kit, StringComparison.Ordinal);
        Assert.Contains("Relâché sans clic", kit, StringComparison.Ordinal);
        Assert.Contains("ClickWatch.Tick();", Game("EdsGame.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_textes_de_refus_existent()
    {
        string texts = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "data", "v0", "world", "texts", "fr.json"));
        foreach (string key in new[] { "incombat", "notdiscovered", "alreadyhere", "unavailable" })
            Assert.Contains("\"text.ui.travel." + key + "\"", texts, StringComparison.Ordinal);
    }
}
