using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.68 (essai joué du 30 novembre 2026, point 2) : le modèle d'un personnage est un fichier qui a un corps, pas un maillage vide
/// ou de taille nulle (le paysan « Pull Plant Idle »).
/// </summary>
public class V268PaysanTests
{
    [Theory]
    [InlineData(0, 1.8, false)]
    [InlineData(5000, 0.0, false)]
    [InlineData(5000, 0.04, false)]
    [InlineData(5000, double.NaN, false)]
    [InlineData(5000, double.PositiveInfinity, false)]
    [InlineData(5000, 0.05, true)]
    [InlineData(12000, 1.8, true)]
    public void Un_corps_a_des_sommets_et_une_hauteur(int vertices, double height, bool expected) =>
        Assert.Equal(expected, StyleRules.HasBody(vertices, height));

    [Fact]
    public void La_preparation_choisit_un_fichier_avec_un_corps()
    {
        string editor = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsStyle.cs"));
        Assert.Contains("Load(f) is GameObject g && HasBody(g)", editor, StringComparison.Ordinal);
        Assert.DoesNotContain("g.GetComponentInChildren<SkinnedMeshRenderer>() != null);", editor, StringComparison.Ordinal);
    }
}
