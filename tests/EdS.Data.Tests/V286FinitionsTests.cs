using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>V2.86 : finitions demandées après l'essai complet du 1er décembre 2026 (« fais tout en les regroupant »).</summary>
[Trait("Category", "Runtime")]
public class V286FinitionsTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray())).Replace("\r\n", "\n");

    private static string Game(string file) => Read("unity", "Assets", "EdS", "Game", file);

    [Fact]
    public void Au_reveil_la_bulle_d_etape_est_seule()
    {
        string root = Path.Combine(Path.GetTempPath(), "eds-v286-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            // Nouvelle partie : la bulle d'étape du réveil est à l'écran (le HUD cache l'aide et la quête suivie qui la répète).
            AdventureSession a = AdventureSession.Load(ScenarioTestData.DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(root, "vallons.json"));
            a.Advance(0.05);
            Assert.True(a.OpeningStepShown);
        }
        finally { Directory.Delete(root, true); }
        string game = Game("EdsGame.cs"), hud = Game("HudView.cs");
        Assert.Contains("bool helpShown = _help && open && !(_creator != null && _creator.Open) && !a.OpeningStepShown;", game, StringComparison.Ordinal);
        Assert.Contains("if (followed != null && followed.Id == EdS.World.StoryConversions.Opening && a.OpeningStepShown) followed = null;", hud, StringComparison.Ordinal);
        // Le choix de l'aide (H) est gardé, relu au démarrage (pas dans l'initialiseur : Unity l'interdit).
        Assert.Contains("_help = PlayerPrefs.GetInt(HelpPref, 1) == 1;", game, StringComparison.Ordinal);
        Assert.Contains("PlayerPrefs.SetInt(HelpPref, _help ? 1 : 0);", game, StringComparison.Ordinal);
        Assert.DoesNotContain("MakeHuman apparaissent ici", Game("HeroCreatorView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Quitter_l_aventure_ramene_au_titre()
    {
        string game = Game("EdsGame.cs");
        int quit = game.IndexOf("_quitAdventure = false;", StringComparison.Ordinal);
        string after = game.Substring(quit, 1200);
        Assert.Contains("_title.Begin();", after, StringComparison.Ordinal);
        Assert.Contains("StartCoroutine(ReopenAdventure(true));", after, StringComparison.Ordinal);   // V3.06 : la partie relue sur un fil de calcul
        Assert.DoesNotContain("Load(0, null);", after, StringComparison.Ordinal);
        Assert.Contains("_paused = false;", after, StringComparison.Ordinal);   // relecture : « Continuer » ne retombe pas dans la pause
        string title = Game("TitleView.cs");
        Assert.Contains("_shown = -1f;\n            _leaving = -1f;\n            _choice = TitleAction.None;", title, StringComparison.Ordinal);
    }

    [Fact]
    public void Libelles_de_l_equipement_sans_chevauchement()
    {
        // Colonnes : x 60 (libellés à droite, 122 à 227) et x 576 (libellés à gauche, 463 à 568) ; places du milieu : libellés centrés sous la
        // case, sur 105 px. Aucun intervalle horizontal ne se recouvre entre une colonne et une place du milieu.
        const float size = 54f, side = 105f;
        (float X0, float X1) left = (60f + size + 8f, 60f + size + 8f + side), right = (576f - 8f - side, 576f - 8f);
        foreach (float x in new[] { 254f, 380f })
        {
            (float X0, float X1) inner = (x + size / 2f - side / 2f, x + size / 2f + side / 2f);
            Assert.True(inner.X0 >= left.X1 || inner.X1 <= left.X0, $"place du milieu à {x} sur la colonne de gauche");
            Assert.True(inner.X1 <= right.X0 || inner.X0 >= right.X1, $"place du milieu à {x} sur la colonne de droite");
        }
        // Verticalement : le nom d'une place du milieu (sous la case, jusqu'à case + 103 px) s'arrête au-dessus de la case centrale suivante.
        Assert.True(190f + size + 17f + 32f <= 300f);   // arme et bouclier, puis l'éclat
        Assert.True(380f + size + 17f + 32f <= 486f);   // reliques, puis l'outil
        Assert.True(300f + size <= 380f);                // l'éclat, puis les reliques
        string eq = Game("AdventureBook.Equipment.cs");
        Assert.Contains("(\"shard\", 317f, 300f, true), (\"tool\", 317f, 486f, true),", eq, StringComparison.Ordinal);
        Assert.Contains("(\"weapon\", 254f, 190f, false), (\"shield\", 380f, 190f, true), (\"relic_1\", 254f, 380f, false), (\"relic_2\", 380f, 380f, true),", eq, StringComparison.Ordinal);
        Assert.Contains("private const float SideLabel = 105f;", eq, StringComparison.Ordinal);
    }

    [Fact]
    public void Atelier_carte_et_sol()
    {
        string book = Game("AdventureBook.cs");
        Assert.Contains("UiText state = Text(card, UiFace.Body, 13f, UiKit.Teal, TextAnchor.UpperLeft, 98f, 112f, 380f, 34f, 0f, 0f);\n                state.Wrap();", book, StringComparison.Ordinal);
        Assert.Contains("LabelLayout.TextWidth(text, size) * 1.12 + 14.0, size + 10f", book, StringComparison.Ordinal);
        Assert.Contains("_mapLayout.Solve(MapNames.Shift,", book, StringComparison.Ordinal);   // V3.27.1 : selon le grossissement
        string markers = Game("WorldMarkers.cs");
        Assert.Contains("r.sharedMaterial = Faint(r.sharedMaterial, 0.28f);", markers, StringComparison.Ordinal);
        Assert.Contains("Material sill = Faint(Made(new Color(0.35f, 0.22f, 0.08f)), 0.35f);", markers, StringComparison.Ordinal);
        string space = Game("SpaceView.cs");
        // V2.90 : l'herbe (filtre en parallèle) lit la place à part ; les deux autres décors passent encore par OnSquare.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(space, "OnSquare\\(x, z, ").Count);
        Assert.Contains("!(square && x >= sq.X0 - 0.3f && x <= sq.X1 + 0.3f && z >= sq.Z0 - 0.3f && z <= sq.Z1 + 0.3f)", space, StringComparison.Ordinal);
    }
}
