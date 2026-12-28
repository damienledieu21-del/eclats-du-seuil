using EdS.Runtime;
using EdS.Data.Saves;
using EdS.World;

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
            File.WriteAllText(save, "{ tronqué");
            byte[] unreadable = File.ReadAllBytes(save);
            AdventureSession refused = AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000);
            var error = Assert.Throws<InvalidDataException>(() => AdventureRefusal.RequireReadableSave(refused.SaveProblem, refused.SaveFromNewer));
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

    private static string Newer => "{\"schemaVersion\": " + (EdS.Data.Saves.SaveValidator.CurrentSchemaVersion + 1) + ", \"nouveau\": 1}";

    private static WorldSave Sample(long tick) => new("zone.vallons", tick, 1, new[] { "zone.vallons/1/quest/loup1" });

    [Fact]
    public void Une_sauvegarde_plus_neuve_abimee_ou_illisible_n_est_jamais_perdue()
    {
        string temp = Temp(), path = Path.Combine(temp, "vallons.json"), backup = SaveStore.BackupPath(path);
        try
        {
            SaveStore.Write(path, Sample(100));
            SaveStore.Write(path, Sample(200));
            byte[] older = File.ReadAllBytes(backup);

            // Principal plus neuf, copie lisible : refus, la copie n'est pas reprise, rien d'écrit.
            File.WriteAllText(path, Newer);
            SaveReadResult read = SaveStore.Read(path);
            Assert.True(read.FromNewer);
            Assert.Null(read.Save);
            Assert.Equal(AdventureRefusal.NewerSave, AdventureRefusal.Sentence(
                Assert.Throws<InvalidDataException>(() => AdventureRefusal.RequireReadableSave(read.Problem, read.FromNewer))));
            Assert.Equal(Newer, File.ReadAllText(path));
            Assert.Equal(older, File.ReadAllBytes(backup));
            Assert.Equal(2, Directory.GetFiles(temp).Length);

            // Principal abîmé, copie lisible : reprise, le principal gardé à part (une seule fois pour le même contenu), même après une écriture.
            File.WriteAllText(path, "{ tronqué");
            Assert.True(SaveStore.Read(path).FromBackup);
            Assert.True(SaveStore.Read(path).FromBackup);
            SaveStore.Write(path, Sample(300));
            Assert.Equal("{ tronqué", File.ReadAllText(path + SaveStore.DamagedSuffix));
            Assert.False(File.Exists(path + SaveStore.DamagedSuffix + ".2"));
            File.WriteAllText(path, "{ autre");
            Assert.True(SaveStore.Read(path).FromBackup);
            Assert.Equal("{ autre", File.ReadAllText(path + SaveStore.DamagedSuffix + ".2"));

            // Les deux illisibles : un motif, rien d'écrit ni de déplacé.
            File.WriteAllText(path, "{ a");
            File.WriteAllText(backup, "{ b");
            int files = Directory.GetFiles(temp).Length;
            SaveReadResult broken = SaveStore.Read(path);
            Assert.True(broken.Unreadable);
            Assert.False(broken.FromNewer);
            Assert.Equal("{ a", File.ReadAllText(path));
            Assert.Equal("{ b", File.ReadAllText(backup));
            Assert.Equal(files, Directory.GetFiles(temp).Length);

            // « Nouvelle partie » puis échec : tout revient ; une place reprise n'est pas écrasée.
            var moved = SaveStore.SetAsideKeeping(path);
            Assert.False(File.Exists(path));
            Assert.True(SaveStore.TryRestore(moved));
            Assert.Equal("{ a", File.ReadAllText(path));
            Assert.Equal("{ b", File.ReadAllText(backup));
            moved = SaveStore.SetAsideKeeping(path);
            File.WriteAllText(path, "nouvelle");
            Assert.False(SaveStore.TryRestore(moved));
            Assert.Equal("nouvelle", File.ReadAllText(path));
            Assert.Equal("{ a", File.ReadAllText(moved[0].Value));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Un_principal_demesure_est_garde_a_part_sans_etre_charge_en_memoire()
    {
        // Revue Codex de la PR #430 : refusé par le lecteur borné (32 Mio), il était pourtant chargé entier pour la copie.
        string temp = Temp(), path = Path.Combine(temp, "vallons.json"), kept = path + SaveStore.DamagedSuffix;
        try
        {
            SaveStore.Write(path, Sample(100));
            SaveStore.Write(path, Sample(200));
            long size = 3 * EdS.Data.Json.SaveJsonReader.MaxBytes;
            using (FileStream stream = File.Create(path)) stream.SetLength(size);

            long before = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(SaveStore.Read(path).FromBackup);   // copie gardée
            Assert.True(SaveStore.Read(path).FromBackup);   // même contenu : comparé, pas recopié
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < size / 4);
            Assert.Equal(size, new FileInfo(kept).Length);
            Assert.False(File.Exists(kept + ".2"));

            // Même taille, dernier octet différent : une deuxième copie.
            using (FileStream stream = File.OpenWrite(path))
            {
                stream.Position = size - 1;
                stream.WriteByte(1);
            }
            Assert.True(SaveStore.Read(path).FromBackup);
            Assert.Equal(size, new FileInfo(kept + ".2").Length);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Un_identifiant_inconnu_dans_la_sauvegarde_accuse_la_sauvegarde()
    {
        string temp = Temp(), save = Path.Combine(temp, "vallons.json"), root = Lot93UnityPackageTests.Root;
        string data = Path.Combine(root, "data", "v0"), scenarios = Path.Combine(root, "scenarios");
        try
        {
            AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000).Save();
            string text = File.ReadAllText(save);
            Assert.Contains("item.", text, StringComparison.Ordinal);
            File.WriteAllText(save, System.Text.RegularExpressions.Regex.Replace(text, "item\\.[a-z0-9_]+", "item.venu_de_demain"));
            byte[] before = File.ReadAllBytes(save);
            Exception? refusal = Record.Exception(() => AdventureSession.LoadAt(data, scenarios, save, 1_800_000_000));
            Assert.NotNull(refusal);
            Assert.True(AdventureRefusal.SaveInCause(refusal!), refusal!.ToString());
            Assert.Equal(AdventureRefusal.SaveUnreadable, AdventureRefusal.Sentence(refusal));
            Assert.Equal(before, File.ReadAllBytes(save));
            Assert.Single(Directory.GetFiles(temp));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Le_menu_de_refus_propose_une_nouvelle_partie_pour_la_sauvegarde_seulement()
    {
        var data = new RefusalMenu(false);
        Assert.Equal(new[] { RefusalAction.Retry, RefusalAction.Quit }, new[] { data.ItemAt(0), data.ItemAt(1) });
        Assert.Equal(2, data.Count);

        var menu = new RefusalMenu(true);
        Assert.Equal(3, menu.Count);
        menu.Move(1);
        Assert.Equal(RefusalAction.None, menu.Activate());
        Assert.True(menu.Confirming);
        Assert.Equal(RefusalAction.Back, menu.ItemAt(menu.Selected));   // par défaut : ne rien effacer
        menu.Back();
        Assert.False(menu.Confirming);
        Assert.Equal(RefusalAction.NewGame, menu.ItemAt(menu.Selected));
        menu.Activate();
        menu.Move(1);
        Assert.Equal(RefusalAction.NewGame, menu.Activate());
        menu.Move(-1);
        Assert.Equal(RefusalAction.Quit, menu.Activate());
    }

    [Fact]
    public void Une_phrase_simple_par_sorte_d_erreur()
    {
        Assert.Equal(AdventureRefusal.FileBlocked, AdventureRefusal.Sentence(new IOException("x")));
        Assert.Equal(AdventureRefusal.Unexpected, AdventureRefusal.Sentence(new InvalidOperationException("x")));
        Assert.Equal(AdventureRefusal.SaveUnreadable, AdventureRefusal.Sentence(new InvalidDataException("Sauvegarde refusée (maison du joueur) : x")));
        AdventureRefusal.RequireReadableSave(null, false);
    }

    [Fact]
    public void Le_jeu_montre_le_refus_et_jamais_l_arene()
    {
        Assert.Contains("string chosen = BundledData.ChooseRoot(Application.isEditor, repoRoot, bundled);", Game("GameFiles.cs"), StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        // Aucun chemin d'échec de l'aventure ne charge la scène d'entraînement.
        Assert.DoesNotContain("Load(0, null);\n                Say(", game, StringComparison.Ordinal);
        Assert.DoesNotContain("Aventure indisponible", game, StringComparison.Ordinal);
        Assert.Contains("AdventureRefusal.RequireReadableSave(_adventure.SaveProblem, _adventure.SaveFromNewer);", game, StringComparison.Ordinal);
        Assert.Contains("if (_refusal != null)   // écran de refus", game, StringComparison.Ordinal);
        Assert.Contains("DrawRefusal();", game, StringComparison.Ordinal);
        Assert.Contains("StartCoroutine(RetryAdventure());", game, StringComparison.Ordinal);
        Assert.Contains("Application.Quit();", game, StringComparison.Ordinal);
        Assert.Contains("done(chosen, null);", Game("GameFiles.cs"), StringComparison.Ordinal);
        Assert.Contains("if (!Overlay) ReadRefusalKeys();", game, StringComparison.Ordinal);
        Assert.Contains("!SaveStore.TryRestore(_setAside)", game, StringComparison.Ordinal);
        Assert.Contains("_music?.Destroy();", game, StringComparison.Ordinal);
        Assert.Contains("existing == index && BundledData.IsComplete(target)", Game("GameFiles.cs"), StringComparison.Ordinal);
        Assert.Contains("Debug.LogWarning(\"Données emportées incomplètes (manque : \"", Game("GameFiles.cs"), StringComparison.Ordinal);
        int refuse = game.IndexOf("private void RefuseAdventure(string sentence, string detail, bool saveInCause = false)", StringComparison.Ordinal);
        string body = game.Substring(refuse, game.IndexOf("private IEnumerator RetryAdventure()", refuse, StringComparison.Ordinal) - refuse);
        Assert.Contains("_adventure = null;", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SaveAdventure", body, StringComparison.Ordinal);
    }
}
