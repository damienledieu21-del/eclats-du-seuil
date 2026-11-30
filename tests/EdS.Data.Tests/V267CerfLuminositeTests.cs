using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.67 (essai joué du 30 novembre 2026, points 1 et 9) : le cerf ne prend plus la fleur « celandine_01_2k » (elle contient
/// « elan ») ; le réglage de l'écran titre ne dit plus « Luminosité : Luminosité ».
/// </summary>
public class V267CerfLuminositeTests
{
    [Fact]
    public void La_fleur_celandine_n_est_pas_un_cerf()
    {
        string[] models =
        {
            "Assets/Style/Nature/celandine_01_2k.fbx",
            "Assets/Style/Animaux/CerfCel_WildMesh.fbx",
        };
        IReadOnlyList<string> stags = StyleRules.Candidates(models, StyleSlot.Stag);
        Assert.DoesNotContain(stags, p => p.Contains("celandine", StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith("CerfCel_WildMesh.fbx", stags[0]);
        // Seule la fleur : aucun cerf plutôt qu'une fleur géante.
        Assert.Empty(StyleRules.Candidates(new[] { "Assets/Style/Nature/celandine_01_2k.fbx" }, StyleSlot.Stag));
    }

    [Fact]
    public void Luminosite_une_seule_fois_sur_l_ecran_titre()
    {
        Assert.StartsWith("Luminosité : ", BrightnessRules.Label(100));
        string title = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "TitleView.cs"));
        Assert.DoesNotContain("\"‹   Luminosité : \" + BrightnessSetting.Label", title, StringComparison.Ordinal);
        Assert.Contains("\"‹   \" + BrightnessSetting.Label", title, StringComparison.Ordinal);
    }
}
