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
/// et dans l'écran (<see cref="WorldLabels"/>) ; la zone du haut au milieu (cible ou boss, coup annoncé, boussole, état du monde, jusqu'au
/// bord et au-delà) est réservée (<see cref="HudLayoutV21.TopReserved"/>, dans <see cref="HudLayoutV21.CoversPanels"/>).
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

    [Theory]
    [MemberData(nameof(Formats))]
    public void La_zone_du_haut_couvre_la_cible_la_boussole_et_l_etat_du_monde(float width, bool phone, HudMode mode, bool companion)
    {
        HudLayoutV21 layout = Layout(width, phone, mode, companion);
        UiBox top = layout.TopReserved;
        Assert.False(top.IsEmpty);
        Assert.Equal(0f, top.Y);
        foreach (HudPart part in new[] { HudPart.Target, HudPart.Announce, HudPart.Compass, HudPart.WorldState })
        {
            UiBox b = layout[part];
            if (b.IsEmpty) continue;
            Assert.True(b.Inside(top), part + " " + b + " hors de " + top);
            // Une étiquette posée sur cette partie, ou juste au-dessus d'elle, n'est jamais montrée.
            Assert.True(layout.CoversPanels(b.CenterX - 60f, b.CenterY - 10f, 120f, 20f), part.ToString());
            Assert.True(layout.CoversPanels(b.CenterX - 60f, b.Y - 25f, 120f, 20f), part + " (au-dessus)");
        }
        // La bande ne déborde pas sur la mini-carte, et le milieu de l'écran (le héros) reste libre. Sur un écran étroit, elle passe sous la
        // vie (effets, compagnon) ou à côté des quêtes : place déjà prise par l'interface, où une étiquette n'est pas montrée non plus.
        Assert.False(top.Overlaps(layout[HudPart.MiniMap]), "mini-carte " + layout[HudPart.MiniMap] + " / " + top);
        Assert.True(top.Bottom < layout.CanvasHeight / 2f, "bande " + top);
        Assert.False(layout.CoversPanels(layout.CanvasWidth / 2f - 60f, layout.CanvasHeight / 2f, 120f, 26f));
    }

    [Fact]
    public void Le_titre_du_heros_sur_la_ligne_de_l_etat_du_monde_n_est_pas_montre()
    {
        HudLayoutV21 layout = Layout(1920f, false);
        UiBox state = layout[HudPart.WorldState];
        // Défaut de l'essai : « LAME DE LA GUILDE » au milieu, sur la ligne « Grand Solitaire : la terre tremble tout près, là dans 3 min ».
        float w = (float)LabelLayout.TextWidth("Lame de la Guilde", 19f);
        Assert.True(layout.CoversPanels(960f - w / 2f, state.CenterY - 13f, w, 26f));
        // Collée en haut au milieu, à moitié hors de l'écran : pas montrée non plus.
        Assert.True(layout.CoversPanels(960f - w / 2f, -13f, w, 26f));
        Assert.True(layout.CoversPanels(960f - w / 2f, -400f, w, 26f));
        // Sous la bande, au milieu de l'écran (sur le héros), elle reste montrée.
        UiBox top = layout.TopReserved;
        Assert.False(layout.CoversPanels(960f - w / 2f, top.Bottom + 1f, w, 26f));
        Assert.False(layout.CoversPanels(900f, 540f, 120f, 60f));
        // En haut, hors de la bande et des panneaux des bords (entre le signal et la bande), elle reste montrée.
        UiBox signal = layout[HudPart.Signal];
        Assert.True(top.X - signal.Right > 60f);
        Assert.False(layout.CoversPanels(signal.Right + 5f, 120f, top.X - signal.Right - 10f, 26f));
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
    public void Le_hud_passe_par_la_regle_pour_les_noms_et_les_etiquettes()
    {
        string hud = Script("Game", "HudView.cs");
        const string rule = "if (!WorldLabels.OnScreen(screen.x, screen.y, screen.z, Screen.width, Screen.height)) return;";
        foreach (string method in new[] { "public void Overhead(Vector3 screen, OtherState other, bool isTarget)", "public void Label(Vector3 screen, string text, Color color)" })
        {
            int at = hud.IndexOf(method, StringComparison.Ordinal);
            Assert.True(at >= 0, method);
            int body = hud.IndexOf('{', at);
            int check = hud.IndexOf(rule, body, StringComparison.Ordinal);
            int next = hud.IndexOf("public ", body, StringComparison.Ordinal);
            Assert.True(check > body && check < next, method + " : la règle de visibilité d'abord");
            Assert.True(hud.IndexOf("CoversPanels", body, StringComparison.Ordinal) < next, method + " : la zone réservée ensuite");
        }
    }
}
