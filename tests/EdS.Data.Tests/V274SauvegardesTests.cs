using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>Sous-lot V2.74 (essai joué du 30 novembre 2026, point 25) : le jeu change de nom sans perdre les sauvegardes.</summary>
public class V274SauvegardesTests
{
    [Fact]
    public void L_ancien_dossier_est_a_cote_du_nouveau()
    {
        string now = Path.Combine("C:", "Users", "damie", "AppData", "LocalLow", SaveMigration.Company, SaveMigration.Product);
        Assert.Equal(Path.Combine("C:", "Users", "damie", "AppData", "LocalLow", "DefaultCompany", "unity"), SaveMigration.LegacyFolder(now));
        Assert.Equal(SaveMigration.LegacyFolder(now), SaveMigration.LegacyFolder(now + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Sans_changement_de_nom_rien_a_reprendre()
    {
        string old = Path.Combine("C:", "LocalLow", "DefaultCompany", "unity");
        Assert.Null(SaveMigration.LegacyFolder(old));   // le jeu porte encore l'ancien nom : pas de copie sur soi-même
        Assert.Null(SaveMigration.LegacyFolder(""));
        Assert.Null(SaveMigration.LegacyFolder(null!));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]    // jamais d'écrasement
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void On_ne_copie_que_vers_une_place_libre(bool legacy, bool current, bool expected) => Assert.Equal(expected, SaveMigration.ShouldCopy(legacy, current));

    [Fact]
    public void La_construction_regle_le_nom_du_jeu_et_le_lancement_reprend_les_sauvegardes()
    {
        string root = Lot93UnityPackageTests.Root;
        string build = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Editor", "EdsPcBuild.cs")).Replace("\r\n", "\n");
        Assert.Contains("PlayerSettings.companyName = SaveMigration.Company;", build, StringComparison.Ordinal);
        Assert.Contains("PlayerSettings.productName = SaveMigration.Product;", build, StringComparison.Ordinal);
        string game = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "EdsGame.cs")).Replace("\r\n", "\n");
        Assert.Contains("SaveFolderMigration.Run();", game, StringComparison.Ordinal);
    }

    [Fact]
    public void La_reprise_est_unique_et_ne_copie_que_la_sauvegarde()
    {
        string src = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SaveFolderMigration.cs")).Replace("\r\n", "\n");
        Assert.Contains("reprise-faite.txt", src, StringComparison.Ordinal);
        Assert.Contains("\"vallons.json.bak\"", src, StringComparison.Ordinal);
        Assert.Contains("File.Move(temp, target);", src, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.GetFiles", src, StringComparison.Ordinal);
        Assert.DoesNotContain("targetFree", src, StringComparison.Ordinal);   // Codex : une reprise partielle se complète
    }
}
