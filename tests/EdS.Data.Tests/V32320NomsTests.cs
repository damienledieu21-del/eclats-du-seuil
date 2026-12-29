using System;
using System.IO;
using System.Linq;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.20 (essai en jeu du 18 décembre 2026, build de main) : les noms au-dessus des têtes (le titre « Lame de la Guilde » du héros, les
/// étiquettes des PNJ, des compagnons et des combattants) se posaient sur la ligne de l'état du monde (« Grand Solitaire : la terre tremble
/// tout près… ») ou restaient collés en haut au milieu de l'écran. Une étiquette n'est montrée que si son point d'ancrage est devant la caméra
/// et dans l'écran (<see cref="WorldLabels"/>) ; elle ne passe ni sur la ligne de l'état du monde ni sur celle du coup annoncé quand elles
/// sont affichées, chacune à sa taille, ni au-dessus du haut de l'écran (<see cref="HudLayoutV21.CoversTopLines"/>) ; la plaque de la cible
/// et les bulles de paroles en sont exemptes ; le cadre de la cible ne compte que s'il y a une cible (relecture indépendante de la PR #392).
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V32320NomsTests
{
    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    private static HudLayoutV21 Layout(float width, bool phone, HudMode mode = HudMode.Adventure, bool companion = false)
    {
        var layout = new HudLayoutV21();
        layout.Update(width, 1080f, UiInsets.None, phone, mode, true, companion);
        return layout;
    }

    public static TheoryData<float, bool, HudMode, bool> Formats()
    {
        var data = new TheoryData<float, bool, HudMode, bool>();
        foreach (float w in new[] { 1440f, 1920f, 2220f, 2400f, 2560f })
            foreach (bool phone in new[] { false, true })
                foreach (HudMode mode in new[] { HudMode.Adventure, HudMode.Training, HudMode.Network })
                    foreach (bool companion in new[] { false, true })
                        data.Add(w, phone, mode, companion);
        return data;
    }

    private const float LabelH = 26f;

    private static float TitleWidth => (float)LabelLayout.TextWidth("Lame de la Guilde", 19f);

    [Theory]
    [MemberData(nameof(Formats))]
    public void Le_titre_du_heros_sur_la_ligne_de_l_etat_du_monde_affichee_est_cache(float width, bool phone, HudMode mode, bool companion)
    {
        HudLayoutV21 layout = Layout(width, phone, mode, companion);
        UiBox state = layout[HudPart.WorldState];
        float w = TitleWidth, x = state.CenterX - w / 2f, y = state.CenterY - LabelH / 2f;
        layout.Shown(false, false, true);
        Assert.True(layout.CoversTopLines(x, y, w, LabelH));
        // Sans texte d'état du monde, rien n'est réservé à sa place.
        layout.Shown(false, false, false);
        Assert.False(layout.CoversTopLines(x, y, w, LabelH));
        // Juste sous la ligne, ou juste au-dessus : à sa taille exacte, sans marge.
        layout.Shown(true, true, true);
        UiBox announce = layout[HudPart.Announce];
        Assert.False(layout.CoversTopLines(x, state.Bottom, w, LabelH));
        Assert.True(layout.CoversTopLines(announce.CenterX - 40f, announce.CenterY - 5f, 80f, 10f));
        // Sans coup annoncé, sa ligne n'est pas réservée.
        layout.Shown(true, false, false);
        Assert.False(layout.CoversTopLines(announce.CenterX - 40f, announce.CenterY - 5f, 80f, 10f));
        // Ce qui est réservé en plus en haut tient dans 15 % de la hauteur (sur PC : 34 + 34 sur 1 080).
        if (!phone) Assert.True(state.H + announce.H <= 0.15f * layout.CanvasHeight, state + " " + announce);
    }

    [Fact]
    public void Coupee_par_le_haut_de_l_ecran_une_etiquette_est_cachee()
    {
        HudLayoutV21 layout = Layout(1920f, false);
        layout.Shown(false, false, false);
        Assert.True(layout.CoversTopLines(960f - TitleWidth / 2f, -13f, TitleWidth, LabelH));
        Assert.True(layout.CoversTopLines(100f, -1f, 50f, LabelH));
        Assert.False(layout.CoversTopLines(100f, 0f, 50f, LabelH));
    }

    [Fact]
    public void Une_cible_un_pnj_et_une_bulle_en_haut_de_l_ecran_restent_visibles()
    {
        HudLayoutV21 layout = Layout(1920f, false);
        UiBox state = layout[HudPart.WorldState], target = layout[HudPart.Target], compass = layout[HudPart.Compass];
        layout.Shown(true, false, true);
        // La plaque de la cible actuelle et une bulle de paroles posées sur la ligne de l'état du monde restent montrées.
        float x = state.CenterX - 90f, y = state.CenterY - 30f;
        Assert.False(layout.CoversTopLines(x, y, 180f, 60f, WorldLabelRole.Target));
        Assert.False(layout.CoversTopLines(x, y, 180f, 60f, WorldLabelRole.Speech));
        Assert.True(layout.CoversTopLines(x, y, 180f, 60f, WorldLabelRole.Name));
        // Le nom d'un PNJ qui parle, en haut au milieu entre le cadre de la cible et la boussole (aucun coup annoncé), reste montré.
        float gapY = target.Bottom + 4f;
        Assert.True(gapY + LabelH <= compass.Y, target + " " + compass);
        Assert.False(layout.CoversTopLines(960f - 100f, gapY, 200f, LabelH));
        Assert.False(layout.CoversPanels(960f - 100f, gapY, 200f, LabelH));
        // Sans cible, son cadre n'est pas affiché : un nom posé à sa place (en haut au milieu) reste montré ; avec une cible, non.
        layout.Shown(false, false, true);
        Assert.False(layout.CoversPanels(target.CenterX - 60f, target.CenterY - 13f, 120f, LabelH));
        Assert.False(layout.CoversTopLines(target.CenterX - 60f, target.CenterY - 13f, 120f, LabelH));
        layout.Shown(true, false, true);
        Assert.True(layout.CoversPanels(target.CenterX - 60f, target.CenterY - 13f, 120f, LabelH));
        // Le milieu de l'écran (le héros) reste libre.
        Assert.False(layout.CoversPanels(900f, 540f, 120f, 60f));
        Assert.False(layout.CoversTopLines(900f, 540f, 120f, 60f));
    }

    [Fact]
    public void Par_defaut_le_cadre_de_la_cible_compte_et_les_lignes_non()
    {
        var layout = new HudLayoutV21();
        Assert.True(layout.TargetShown);
        Assert.False(layout.AnnounceShown);
        Assert.False(layout.WorldStateShown);
    }

    [Theory]
    [InlineData(960.0, 540.0, 8.0, true)]
    [InlineData(0.0, 0.0, 0.3, true)]   // coin, à la profondeur minimale
    [InlineData(1920.0, 1080.0, 30.0, true)]   // coin opposé
    [InlineData(960.0, 540.0, -5.0, false)]   // derrière la caméra
    [InlineData(960.0, 540.0, 0.0, false)]
    [InlineData(960.0, 540.0, 0.29, false)]   // tout contre la caméra : projection sans valeur
    [InlineData(-1.0, 540.0, 8.0, false)]   // hors de l'écran à gauche : rien, pas collé au bord
    [InlineData(1921.0, 540.0, 8.0, false)]
    [InlineData(960.0, -1.0, 8.0, false)]
    [InlineData(960.0, 1081.0, 8.0, false)]   // au-dessus du haut de l'écran (y des pixels vers le haut)
    [InlineData(960.0, 50000.0, 0.31, false)]   // personnage au bord du champ, très près : projection très loin
    [InlineData(double.NaN, 540.0, 8.0, false)]
    [InlineData(960.0, double.PositiveInfinity, 8.0, false)]
    [InlineData(960.0, 540.0, double.NaN, false)]
    public void Une_etiquette_n_est_montree_que_devant_la_camera_et_dans_l_ecran(double x, double y, double depth, bool shown) =>
        Assert.Equal(shown, WorldLabels.OnScreen(x, y, depth, 1920.0, 1080.0));

    [Fact]
    public void Un_ecran_vide_ne_montre_rien()
    {
        Assert.False(WorldLabels.OnScreen(0, 0, 5, 0, 1080));
        Assert.False(WorldLabels.OnScreen(0, 0, 5, 1920, double.NaN));
    }

    [Fact]
    public void Le_hud_passe_par_les_regles_pour_les_noms_et_les_etiquettes()
    {
        string hud = Script("Game", "HudView.cs");
        const string rule = "if (!WorldLabels.OnScreen(screen.x, screen.y, screen.z, Screen.width, Screen.height)) return;";
        foreach (string method in new[] { "public void Overhead(Vector3 screen, OtherState other, bool isTarget, float opacity = 1f, bool calm = false, float distance = 0f)", "public void Label(Vector3 screen, string text, Color color, bool speech = false, string key = null, float distance = 0f, bool first = false, Vector3? place = null)" })
        {
            int at = hud.IndexOf(method, StringComparison.Ordinal);
            Assert.True(at >= 0, method);
            int body = hud.IndexOf('{', at);
            int check = hud.IndexOf(rule, body, StringComparison.Ordinal);
            int next = hud.IndexOf("public ", body, StringComparison.Ordinal);
            Assert.True(check > body && check < next, method + " : la règle de visibilité d'abord");
        }
        Assert.Contains("layout.Shown(_targetShown, _announceShown, _clockShown && _compassShown);", hud, StringComparison.Ordinal);
        Assert.Contains("WorldLabelRole role = isTarget ? WorldLabelRole.Target : WorldLabelRole.Name;", hud, StringComparison.Ordinal);
        Assert.Contains("speech ? WorldLabelRole.Speech : WorldLabelRole.Name", hud, StringComparison.Ordinal);
        Assert.Contains("if (screen.z < WorldLabels.MinDepth) return;", hud, StringComparison.Ordinal);   // textes flottants
        Assert.Contains("b.Bubble, new Color(1f, 0.95f, 0.82f), true);", Script("Game", "SpaceView.Residents.cs"), StringComparison.Ordinal);
        Assert.Contains("if (screen.z < WorldLabels.MinDepth) continue;", Script("Game", "WorldMarkers.cs"), StringComparison.Ordinal);
        Assert.Contains("if (screen.z < WorldLabels.MinDepth) continue;", Script("Game", "StageFiguresView.cs"), StringComparison.Ordinal);
    }
}
