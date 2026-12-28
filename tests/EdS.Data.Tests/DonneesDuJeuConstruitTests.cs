using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Essai du 28 décembre 2026 (PC de Damien) : un jeu construit lisait les données du dépôt voisin, plus neuves que lui, puis ouvrait l'arène
/// d'entraînement sans le dire. Choix du dossier des données, écran de refus, sauvegarde intacte.
/// </summary>
public sealed class DonneesDuJeuConstruitTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    private static string Temp() => Path.Combine(Path.GetTempPath(), "eds-construit-" + Guid.NewGuid().ToString("N"));

    private static void Write(string root, string relative, string text = "{}")
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void Un_jeu_construit_prend_ses_donnees_emportees_quand_elles_sont_completes()
    {
        string temp = Temp(), repo = Path.Combine(temp, "depot"), bundled = Path.Combine(temp, "eds");
        try
        {
            Write(repo, "data/v0/a.json");
            Write(repo, "scenarios/s.json");
            BundledData.CopyTo(repo, bundled);
            Assert.True(BundledData.IsComplete(bundled));
            Assert.Equal(bundled, BundledData.ChooseRoot(false, repo, bundled));
            Assert.Equal(repo, BundledData.ChooseRoot(true, repo, bundled));   // l'éditeur joue le dépôt
            Assert.Equal(bundled, BundledData.ChooseRoot(true, Path.Combine(temp, "absent"), bundled));

            File.Delete(Path.Combine(bundled, "scenarios", "s.json"));   // incomplètes : le dépôt sert
            Assert.False(BundledData.IsComplete(bundled));
            Assert.Equal(repo, BundledData.ChooseRoot(false, repo, bundled));
            Assert.Equal(bundled, BundledData.ChooseRoot(false, Path.Combine(temp, "absent"), bundled));   // sans dépôt : l'erreur dira ce qui manque

            File.Delete(Path.Combine(bundled, BundledData.IndexFile));
            Assert.False(BundledData.IsComplete(bundled));
            Assert.Equal(repo, BundledData.ChooseRoot(false, repo, bundled));
            File.WriteAllText(Path.Combine(bundled, BundledData.IndexFile), "# empreinte 00\n");   // liste vide
            Assert.False(BundledData.IsComplete(bundled));
            File.WriteAllText(Path.Combine(bundled, BundledData.IndexFile), "../x.json\n");
            Assert.False(BundledData.IsComplete(bundled));
            Assert.Equal(repo, BundledData.ChooseRoot(false, repo, Path.Combine(temp, "rien")));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Les_donnees_emportees_suffisent_et_un_refus_ne_touche_pas_la_sauvegarde()
    {
        string temp = Temp(), bundled = Path.Combine(temp, "eds"), save = Path.Combine(temp, "sauvegardes", "vallons.json");
        try
        {
            BundledData.CopyTo(Lot93UnityPackageTests.Root, bundled);
            string data = Path.Combine(bundled, "data", "v0"), scenarios = Path.Combine(bundled, "scenarios");
            AdventureSession session = AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000);   // tout ce que le jeu lit est emporté
            Assert.Null(session.SaveProblem);
            Assert.False(File.Exists(save));   // ouvrir n'écrit rien
            session.Save();
            byte[] before = File.ReadAllBytes(save);

            // Une sauvegarde que ce programme ne lit pas (plus neuve) : refus, rien d'écrit ni de déplacé.
            File.WriteAllText(save, "{\"schemaVersion\": 9999}");
            byte[] unreadable = File.ReadAllBytes(save);
            AdventureSession refused = AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000);
            var error = Assert.Throws<InvalidDataException>(() => AdventureRefusal.RequireReadableSave(refused.SaveProblem));
            Assert.Equal(AdventureRefusal.SaveUnreadable, AdventureRefusal.Sentence(error));
            Assert.Equal(unreadable, File.ReadAllBytes(save));
            Assert.Equal(new[] { save }, Directory.GetFiles(Path.GetDirectoryName(save)!));

            // Des données que ce programme refuse : même garantie.
            File.WriteAllBytes(save, before);
            string chronicle = Directory.GetFiles(data, "*chronicle*.json", SearchOption.AllDirectories).Single();
            File.WriteAllText(chronicle, "{\"schemaVersion\": 9999}");
            Exception? refusal = Record.Exception(() => AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000));
            Assert.IsType<InvalidDataException>(refusal);
            Assert.Equal(AdventureRefusal.DataRefused, AdventureRefusal.Sentence(refusal!));
            Assert.Equal(before, File.ReadAllBytes(save));
            Assert.Equal(new[] { save }, Directory.GetFiles(Path.GetDirectoryName(save)!));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Une_phrase_simple_par_sorte_d_erreur()
    {
        Assert.Equal(AdventureRefusal.FileBlocked, AdventureRefusal.Sentence(new IOException("x")));
        Assert.Equal(AdventureRefusal.Unexpected, AdventureRefusal.Sentence(new InvalidOperationException("x")));
        Assert.Equal(AdventureRefusal.SaveUnreadable, AdventureRefusal.Sentence(new InvalidDataException("Sauvegarde refusée (maison du joueur) : x")));
        AdventureRefusal.RequireReadableSave(null);
    }

    [Fact]
    public void Le_jeu_montre_le_refus_et_jamais_l_arene()
    {
        Assert.Contains("done(BundledData.ChooseRoot(Application.isEditor, repoRoot, bundled), null);", Game("GameFiles.cs"), StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        // Aucun chemin d'échec de l'aventure ne charge la scène d'entraînement.
        Assert.DoesNotContain("Load(0, null);\n                Say(", game, StringComparison.Ordinal);
        Assert.DoesNotContain("Aventure indisponible", game, StringComparison.Ordinal);
        Assert.Contains("AdventureRefusal.RequireReadableSave(_adventure.SaveProblem);", game, StringComparison.Ordinal);
        Assert.Contains("if (_refusal != null) return;", game, StringComparison.Ordinal);
        Assert.Contains("DrawRefusal();", game, StringComparison.Ordinal);
        Assert.Contains("StartCoroutine(RetryAdventure());", game, StringComparison.Ordinal);
        Assert.Contains("Application.Quit();", game, StringComparison.Ordinal);
        int refuse = game.IndexOf("private void RefuseAdventure(string sentence, string detail)", StringComparison.Ordinal);
        string body = game.Substring(refuse, game.IndexOf("private IEnumerator RetryAdventure()", refuse, StringComparison.Ordinal) - refuse);
        Assert.Contains("_adventure = null;", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Save", body.Replace("(<see cref=\"SaveAdventure\"/>)", ""), StringComparison.Ordinal);
    }
}
