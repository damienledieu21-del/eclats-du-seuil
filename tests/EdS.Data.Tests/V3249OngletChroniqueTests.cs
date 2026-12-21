using System.Text;
using EdS.Data.Chronicle;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.9 (décision de Damien du 19 décembre 2026) : l'onglet « Chronique » du livre de l'aventure, qui montre la chronique du Bourg
/// (V3.24.2) partout, sans aller au panneau de la place. Il réutilise les lignes de la fenêtre du panneau (<c>ChronicleLines</c>) et le
/// libellé « Chronique » déjà écrit. Aucun format ne change (ni sauvegarde, ni schéma) : textes 0.75.0 seulement. Cœur (lignes gardées,
/// aucune écriture), touche Z (une touche, un seul usage par contexte), source Unity (onglet, page, touche), textes qui tiennent.
/// </summary>
[Trait("Category", "World")]
public class V3249OngletChroniqueTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    private static AdventureSession Open(string? lieu)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3249_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        EssaiSaveResult result = lieu is null ? EssaiSave.Build(Data, Scenarios) : EssaiSave.Build(Data, Scenarios, lieu);
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    // --- 1. Cœur : les lignes de l'onglet -------------------------------------------------------------------------------------------

    [Fact]
    public void L_onglet_montre_les_memes_lignes_que_la_fenetre_du_panneau_partout()
    {
        AdventureSession a = Open("chronique");
        IReadOnlyList<ChronicleLine> tab = a.ChronicleTabLines();
        Assert.NotEmpty(tab);
        Assert.True(a.Interact());   // à la fenêtre du panneau : les mêmes lignes
        Assert.Equal(a.ChronicleShownLines.Select(l => l.Text), tab.Select(l => l.Text));
        Assert.Equal(a.ChronicleShownLines.Select(l => l.Summary), tab.Select(l => l.Summary));
        Assert.Equal(a.ChronicleTitle, a.Text("text.v3242.chronique.panneau"));
        Assert.Equal(tab.Count(l => !l.Summary), a.ChronicleEntryCount);
        // Ailleurs que devant le panneau : l'onglet se lit quand même (la fenêtre, non).
        AdventureSession far = Open("tour-du-hameau");
        Assert.False(far.ChronicleBoardInReach);
        Assert.False(far.ReadChronicle());
        Assert.NotEmpty(far.ChronicleTabLines());
    }

    [Fact]
    public void Les_lignes_sont_gardees_tant_que_la_chronique_ne_change_pas_et_ne_touchent_a_rien()
    {
        AdventureSession a = Open("chronique");
        IReadOnlyList<ChronicleLine> first = a.ChronicleTabLines();
        Assert.Same(first, a.ChronicleTabLines());   // aucune liste refaite à chaque image
        Assert.Same(first, a.ChronicleTabLines());
        // Lire l'onglet ne change rien au monde : la chronique sauvegardée reste identique.
        var before = a.World!.ChronicleState;
        a.ChronicleTabLines();
        Assert.Same(before, a.World!.ChronicleState);
        Assert.False(a.ChronicleOpen);
    }

    [Fact]
    public void Sans_chronique_l_onglet_est_vide_et_ne_plante_pas()
    {
        AdventureSession a = Open(null);
        IReadOnlyList<ChronicleLine> lines = a.ChronicleTabLines();
        Assert.Equal(a.ChronicleEntryCount, lines.Count(l => !l.Summary));
        Assert.True(a.Text("text.v3242.chronique.vide").Length > 0);   // le texte de la page vide existe (réutilisé)
    }

    [Fact]
    public void Au_plus_BookLines_lignes_et_une_ligne_de_resume_pour_les_plus_anciennes()
    {
        AdventureSession a = Open("chronique");
        IReadOnlyList<ChronicleLine> lines = a.ChronicleTabLines();
        Assert.True(lines.Count <= AdventureSession.BookLines + 1);
        Assert.True(lines.Count(l => l.Summary) <= 1);
        if (lines.Any(l => l.Summary)) Assert.True(lines[lines.Count - 1].Summary);
    }

    // --- 2. Touche : une touche, un seul usage par contexte ------------------------------------------------------------------------

    [Fact]
    public void Touche_Z_chronique_dans_l_exploration_et_dans_un_panneau_sans_doublon()
    {
        Assert.Equal("Z", KeyBindings.ChronicleKey);
        Assert.Contains(("Z", "chronique"), KeyBindings.In(KeyContext.Exploration));
        Assert.Contains(("Z", "chronique"), KeyBindings.In(KeyContext.Panel));
        foreach (KeyContext context in Enum.GetValues(typeof(KeyContext)))
        {
            var twice = KeyBindings.In(context).GroupBy(k => k.Key).Where(g => g.Count() > 1).Select(g => context + " " + g.Key).ToList();
            Assert.Empty(twice);
        }
        // Z n'a servi à rien d'autre : ni le mode photo, ni le souvenir (V, X), ni le combat.
        Assert.DoesNotContain(KeyBindings.In(KeyContext.Photo), k => k.Key == "Z");
        Assert.Single(KeyBindings.In(KeyContext.Exploration), k => k.Key == "Z");
        string game = Game("EdsGame.cs") + Game("EdsGame.Photo.cs") + Game("PhotoMode.cs") + Game("StoryStage.cs");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(game, @"GetKeyDown\(ChronicleKeyCode\)"));   // lue une seule fois, au bloc des écrans
        Assert.Contains("ChronicleKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.ChronicleKey)", game, StringComparison.Ordinal);
        Assert.Contains("KeyCode." + KeyBindings.ChronicleKey, game, StringComparison.Ordinal);   // MaisonTouchesTests : la table se lit dans le source
    }

    // --- 3. Source Unity ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Onglet_page_et_touche_dans_le_livre_et_le_jeu()
    {
        string book = Game("AdventureBook.cs"), page = Game("AdventureBook.Chronicle.cs"), game = Game("EdsGame.cs");
        Assert.Contains("AdventureScreens.Panel.Chronicle, \"text.v3242.chronique.livre\"", book, StringComparison.Ordinal);
        Assert.Contains("BuildChronicle(Page(AdventureScreens.Panel.Chronicle));", book, StringComparison.Ordinal);
        Assert.Contains("case AdventureScreens.Panel.Chronicle: RefreshChronicle(a); break;", book, StringComparison.Ordinal);
        Assert.Contains("case AdventureScreens.Panel.Chronicle: return KeyBindings.ChronicleKey;", book, StringComparison.Ordinal);
        Assert.Contains("Troop, Chronicle }", Game("AdventureScreens.cs"), StringComparison.Ordinal);
        // L'onglet est à côté du Journal ; la touche n'est lue que dans le bloc gardé des écrans (jamais pendant la lecture de la chronique).
        Assert.Equal(5, HudTextsV21.BookTabs.ToList().IndexOf("text.v3242.chronique.livre"));
        const string toggle = "if (Input.GetKeyDown(ChronicleKeyCode)) _screens.Toggle(AdventureScreens.Panel.Chronicle);";
        Assert.Contains(toggle, game, StringComparison.Ordinal);
        int guard = game.IndexOf("if (!TalentsOpen && !creating && !reading)", StringComparison.Ordinal);
        Assert.InRange(game.IndexOf(toggle, StringComparison.Ordinal), guard, guard + 3000);
        // Réutilise le cœur : aucune lecture de la sauvegarde ni du monde depuis la page.
        Assert.Contains("a.ChronicleTabLines()", page, StringComparison.Ordinal);
        Assert.DoesNotContain("World.", page, StringComparison.Ordinal);
        Assert.Contains("ChronicleFont = 18f, ChronicleWidth = 1360f", page, StringComparison.Ordinal);
        Assert.DoesNotContain("ShrinksToFit", page, StringComparison.Ordinal);
    }

    // --- 4. Textes -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_textes_existent_et_chaque_exploit_tient_en_deux_lignes()
    {
        AdventureSession a = Open("chronique");
        foreach (string key in new[] { "text.v3242.chronique.livre", "text.v3242.chronique.panneau", "text.v3242.chronique.vide", "text.ui.v3249.chronique.subtitle",
                     "text.ui.v3249.chronique.compte" })
            Assert.True(a.Text(key).Length > 0, key);
        Assert.Equal("0.77.0-provisoire", a.Texts!.ContentVersion);
        Assert.Contains("{0}", a.Text("text.ui.v3249.chronique.compte"), StringComparison.Ordinal);
        ChronicleBook book = a.ChronicleBook!;
        Assert.NotEmpty(book.Entries);
        foreach (ChronicleEntry e in book.Entries)
        {
            string worst = string.Format(System.Globalization.CultureInfo.InvariantCulture, a.Text("text.v3242.chronique.jour"), 99999, a.Text(e.Text));
            string old = string.Format(System.Globalization.CultureInfo.InvariantCulture, a.Text("text.v3242.chronique.avant"), a.Text(e.Text));
            foreach (string line in new[] { worst, old })
                Assert.True(JournalLayout.Lines(line, 18, 1360) <= 2, e.Id + " : " + JournalLayout.Lines(line, 18, 1360) + " lignes");
        }
        string resume = string.Format(System.Globalization.CultureInfo.InvariantCulture, a.Text("text.v3242.chronique.resume"), 999);
        Assert.True(JournalLayout.Lines(resume, 18, 1360) <= 2);
        Assert.True(JournalLayout.Lines(a.Text("text.ui.v3249.chronique.subtitle"), 20, 900) <= 1);   // la ligne du sous-titre
    }

    [Fact]
    public void Les_huit_onglets_tiennent_sur_la_ligne_des_onglets()
    {
        AdventureSession a = Open(null);
        float x = HudTextsV21.TabStart;
        Assert.Equal(8, HudTextsV21.BookTabs.Length);
        foreach (string key in HudTextsV21.BookTabs)
            x += HudTextsV21.EstimateWidth(a.Text(key), HudTextsV21.TabFont, HudTextsV21.TabSpacing) + 12f + HudTextsV21.TabPadding;
        Assert.True(x - HudTextsV21.TabPadding <= HudTextsV21.TabEnd, $"onglets jusqu'à {x - HudTextsV21.TabPadding:0} sur {HudTextsV21.TabEnd}");
        Assert.Equal(17f, HudTextsV21.TabFont);
    }
}
