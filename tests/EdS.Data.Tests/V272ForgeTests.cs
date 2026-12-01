namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.72 (essai joué du 30 novembre 2026, point 8) : le toit de l'auvent de la forge s'efface quand le joueur ou la caméra s'en
/// approche (écran tout marron, Maëlle et Colombe cachées).
/// </summary>
public class V272ForgeTests
{
    private static string Markers() => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "WorldMarkers.cs")).Replace("\r\n", "\n");

    [Fact]
    public void Le_toit_de_l_auvent_est_enregistre_et_suit_le_joueur()
    {
        string code = Markers();
        Assert.Contains("awnings.Add(new AwningCover", code, StringComparison.Ordinal);
        Assert.Contains("FadeAwnings(player);", code, StringComparison.Ordinal);
        Assert.Contains("_awnings.Clear();", code, StringComparison.Ordinal);
        Assert.DoesNotContain("static readonly List<AwningCover>", code, StringComparison.Ordinal);   // une liste par instance
    }
}
