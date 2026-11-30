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

    // --- Revue Codex de la PR #288 : la copie jouée sur de vrais dossiers temporaires -------------------------------------------------------

    private static (string Old, string New, string Root) Folders()
    {
        string root = Path.Combine(Path.GetTempPath(), "eds-v274-" + Guid.NewGuid().ToString("N"));
        string old = Path.Combine(root, "DefaultCompany", "unity"), now = Path.Combine(root, "Eclats", "Eclats");
        Directory.CreateDirectory(Path.Combine(old, SaveMigration.Folder));
        return (old, now, root);
    }

    private static void Put(string folder, string name, string text) => File.WriteAllText(Path.Combine(folder, SaveMigration.Folder, name), text);

    private static string Get(string folder, string name) => File.ReadAllText(Path.Combine(folder, SaveMigration.Folder, name));

    [Fact]
    public void La_copie_reprend_la_sauvegarde_et_son_bak_une_seule_fois()
    {
        var (old, now, root) = Folders();
        try
        {
            Put(old, "vallons.json", "ancienne");
            Put(old, "vallons.json.bak", "secours");
            Put(old, "autre.txt", "rien");
            Assert.Equal(new[] { "vallons.json", "vallons.json.bak" }, SaveMigration.Copy(old, now));
            Assert.Equal("ancienne", Get(now, "vallons.json"));
            Assert.Equal("secours", Get(now, "vallons.json.bak"));
            Assert.False(File.Exists(Path.Combine(now, SaveMigration.Folder, "autre.txt")));
            Assert.False(File.Exists(Path.Combine(now, SaveMigration.Folder, "vallons.json.tmp")));
            Assert.True(File.Exists(Path.Combine(now, SaveMigration.Folder, SaveMigration.Marker)));
            Assert.Equal("ancienne", Get(old, "vallons.json"));   // rien n'est supprimé
            // « Nouvelle partie » met la sauvegarde de côté : le marqueur empêche de la ramener.
            File.Delete(Path.Combine(now, SaveMigration.Folder, "vallons.json"));
            Assert.Empty(SaveMigration.Copy(old, now));
            Assert.False(File.Exists(Path.Combine(now, SaveMigration.Folder, "vallons.json")));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void La_copie_n_ecrase_jamais_une_sauvegarde_deja_la()
    {
        var (old, now, root) = Folders();
        try
        {
            Put(old, "vallons.json", "ancienne");
            Directory.CreateDirectory(Path.Combine(now, SaveMigration.Folder));
            Put(now, "vallons.json", "nouvelle");
            Assert.Empty(SaveMigration.Copy(old, now));
            Assert.Equal("nouvelle", Get(now, "vallons.json"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Une_reprise_interrompue_se_complete_au_lancement_suivant()
    {
        var (old, now, root) = Folders();
        try
        {
            Put(old, "vallons.json", "ancienne");
            Put(old, "vallons.json.bak", "secours");
            // Échec simulé sur le .bak : un dossier occupe la place de son fichier temporaire.
            Directory.CreateDirectory(Path.Combine(now, SaveMigration.Folder, "vallons.json.bak.tmp"));
            Assert.ThrowsAny<Exception>(() => SaveMigration.Copy(old, now));
            Assert.Equal("ancienne", Get(now, "vallons.json"));   // le premier est passé
            Assert.False(File.Exists(Path.Combine(now, SaveMigration.Folder, SaveMigration.Marker)));   // pas de marqueur : on recommencera
            Directory.Delete(Path.Combine(now, SaveMigration.Folder, "vallons.json.bak.tmp"));
            Assert.Equal(new[] { "vallons.json.bak" }, SaveMigration.Copy(old, now));
            Assert.Equal("secours", Get(now, "vallons.json.bak"));
            Assert.True(File.Exists(Path.Combine(now, SaveMigration.Folder, SaveMigration.Marker)));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Le_jeu_passe_par_la_copie_testee()
    {
        string src = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SaveFolderMigration.cs")).Replace("\r\n", "\n");
        Assert.Contains("SaveMigration.Copy(legacy, Application.persistentDataPath)", src, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Copy", src, StringComparison.Ordinal);
    }
}
