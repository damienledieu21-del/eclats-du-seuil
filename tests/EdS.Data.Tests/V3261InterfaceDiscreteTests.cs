using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.26.1 (décision de Damien du 29 décembre 2026 : « un HUD qui s'efface ») : ce qui se voit, quand, et ce qui ne s'efface jamais. Règle pure
/// (<see cref="HudPresence"/>) et branchement lu dans les scripts Unity ; rien n'est vu à l'écran ici.
/// </summary>
public class V3261InterfaceDiscreteTests
{
    private const float Frame = 1f / 60f;
    private static readonly HudElement[] All = Enum.GetValues<HudElement>();

    private static string Script(string name) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    private static void Run(HudPresence p, HudSituation s, float seconds)
    {
        for (float t = 0f; t < seconds; t += Frame) p.Update(s, Frame);
    }

    /// <summary>Promenade depuis assez longtemps : tout est au repos.</summary>
    private static HudPresence Calm()
    {
        var p = new HudPresence();
        Run(p, default, 15f);
        return p;
    }

    [Fact]
    public void Promenade_tranquille_tout_s_efface_sauf_la_boussole_et_la_carte()
    {
        var p = new HudPresence();
        foreach (HudElement e in All) Assert.Equal(1f, p[e]);   // début de partie : tout se montre d'abord
        Run(p, default, 15f);
        foreach (HudElement e in All)
            Assert.Equal(e == HudElement.Compass ? 0.92f : e == HudElement.MiniMap ? 0.7f : 0f, p[e], 4);
        Assert.Equal(0f, p.Strength(HudElement.Compass), 4);
    }

    [Fact]
    public void Combat_ennemi_proche_Alt_ou_reglage_tout_revient_des_la_premiere_image()
    {
        HudSituation[] needs =
        {
            new() { Fighting = true }, new() { EnemyNear = true }, new() { Reveal = true }, new() { AlwaysVisible = true },
            new() { Fighting = true, Reading = true }, new() { Reveal = true, Reading = true },   // même sous un dialogue ou un étal
        };
        foreach (HudSituation s in needs)
        {
            HudPresence p = Calm();
            p.Update(s, 0f);   // aucune durée : c'est immédiat
            foreach (HudElement e in All) Assert.Equal(1f, p[e]);
            Run(p, s, 60f);   // et rien ne s'efface tant que ça dure
            foreach (HudElement e in All) Assert.Equal(1f, p[e]);
        }
    }

    [Fact]
    public void Chaque_besoin_ne_ramene_que_son_element()
    {
        (HudSituation, HudElement[])[] cases =
        {
            (new() { VitalsBusy = true }, new[] { HudElement.Vitals }),
            (new() { SkillsBusy = true }, new[] { HudElement.Skills }),
            (new() { GuardBusy = true }, new[] { HudElement.Guard }),
            (new() { CompanionBusy = true }, new[] { HudElement.Companion }),
            (new() { Alert = true }, new[] { HudElement.Place }),
            (new() { Touch = true }, new[] { HudElement.Skills, HudElement.Companion }),   // ce qui se touche ne disparaît jamais
        };
        foreach ((HudSituation s, HudElement[] shown) in cases)
        {
            HudPresence p = Calm();
            p.Update(s, 0f);
            foreach (HudElement e in All) Assert.Equal(shown.Contains(e) ? 1f : HudPresence.Rest(e), p[e], 4);
        }
    }

    [Fact]
    public void Le_calme_revenu_l_element_attend_puis_s_efface_en_douceur()
    {
        foreach (HudElement e in All)
        {
            var p = new HudPresence();
            Run(p, default, HudPresence.Hold(e) - 0.1f);
            Assert.Equal(1f, p[e]);
            float before = 1f, largest = 0f;
            for (float t = 0f; t < 2f; t += Frame)
            {
                p.Update(default, Frame);
                Assert.True(p[e] <= before);
                largest = Math.Max(largest, before - p[e]);
                before = p[e];
            }
            Assert.Equal(HudPresence.Rest(e), p[e], 4);
            Assert.True(largest <= Frame / HudPresence.FadeSeconds + 0.001f, $"{e} : saut de {largest}");
        }
    }

    [Fact]
    public void Une_etape_changee_pendant_un_dialogue_se_lit_apres_lui()
    {
        HudPresence p = Calm();
        p.News(HudElement.QuestText);
        var talking = new HudSituation { Reading = true };
        Run(p, talking, 120f);
        Assert.Equal(1f, p[HudElement.QuestText]);
        Run(p, default, HudPresence.Hold(HudElement.QuestText) - 0.1f);
        Assert.Equal(1f, p[HudElement.QuestText]);
        Run(p, default, 2f);
        Assert.Equal(0f, p[HudElement.QuestText]);
    }

    [Fact]
    public void Dialogue_ou_etal_les_barres_s_effacent_sans_attendre_sauf_si_elles_servent()
    {
        var p = new HudPresence();
        Run(p, new HudSituation { Reading = true }, 0.4f);
        foreach (HudElement e in new[] { HudElement.Vitals, HudElement.Skills, HudElement.Guard, HudElement.Resonance, HudElement.Companion }) Assert.Equal(0f, p[e]);
        Run(p, new HudSituation { Reading = true, VitalsBusy = true }, 5f);
        Assert.Equal(1f, p[HudElement.Vitals]);
    }

    [Fact]
    public void Une_longue_image_ou_une_duree_absurde_ne_mange_pas_le_temps_de_lecture()
    {
        HudPresence p = Calm();
        p.News(HudElement.QuestText);
        p.Update(default, 30f);   // un chargement
        foreach (float bad in new[] { float.NaN, -5f, 0f }) p.Update(default, bad);
        Run(p, default, 5f);
        Assert.Equal(1f, p[HudElement.QuestText]);
    }

    [Fact]
    public void Rien_n_est_alloue_a_chaque_image()
    {
        var p = new HudPresence();
        var s = new HudSituation { VitalsBusy = true };
        float sum = 0f;
        void Once()
        {
            p.Update(s, Frame);
            p.News(HudElement.Place);
            sum += p[HudElement.Vitals] + p.Strength(HudElement.Compass) + HudPresence.NameOpacity(p[HudElement.Names], false, 5, 0.12);
        }
        for (int i = 0; i < 200; i++) Once();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) Once();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(sum > 0f);
    }

    [Fact]
    public void Noms_de_pres_ou_sous_le_regard_et_celui_de_la_quete_toujours()
    {
        Assert.Equal(1f, HudPresence.NameOpacity(0f, false, 2, 0.8));     // tout près, même de côté
        Assert.Equal(0f, HudPresence.NameOpacity(0f, false, 8, 0.5));     // plus loin, hors du regard
        Assert.Equal(1f, HudPresence.NameOpacity(0f, false, 10, -0.05));  // plus loin, regardé
        Assert.Equal(0f, HudPresence.NameOpacity(0f, false, 17, 0));      // trop loin
        Assert.Equal(1f, HudPresence.NameOpacity(0f, true, 24, 0.9));     // la quête l'attend
        Assert.Equal(1f, HudPresence.NameOpacity(1f, false, 24, 0.9));    // combat, Alt, « toujours visible »
        Assert.Equal(0f, HudPresence.NameOpacity(0f, false, double.NaN, double.NaN));
        // Continue : un pas de 5 cm ou un léger tour de tête ne fait jamais clignoter un nom.
        for (double d = 0; d < 20; d += 0.05)
            for (double c = 0; c < 0.5; c += 0.05)
            {
                float here = HudPresence.NameOpacity(0f, false, d, c);
                Assert.InRange(here, 0f, 1f);
                Assert.True(Math.Abs(here - HudPresence.NameOpacity(0f, false, d + 0.05, c)) < 0.03f);
                Assert.True(Math.Abs(here - HudPresence.NameOpacity(0f, false, d, c + 0.002)) < 0.03f);
            }
    }

    [Fact]
    public void Texte_clair_lisible_sur_la_neige_en_espace_lineaire()
    {
        static double Lum(int r, int g, int b) => HudContrast.Luminance(r / 255.0, g / 255.0, b / 255.0);
        // Cuir du panneau : 45 % de la nuance Cuir (34 2A 24) vers Suie (17 1B 1B), grain le plus clair (3 % de blanc) : UiV21Art.Framed.
        static double Mix(int a, int b) => (a + (b - a) * 0.45) / 255.0 * 0.97 + 0.03;
        double panel = HudContrast.Luminance(Mix(0x34, 0x17), Mix(0x2A, 0x1B), Mix(0x24, 0x1B));
        double parchment = Lum(0xE5, 0xD8, 0xB8), gold = Lum(0xD6, 0xAF, 0x5F), dawn = HudContrast.Luminance(1, 0.847, 0.541);
        foreach (double scene in new[] { HudContrast.Luminance(0.92, 0.92, 0.92), 1.0 })   // neige, et blanc pur
            foreach (double text in new[] { parchment, gold, dawn })
                Assert.True(HudContrast.Ratio(text, panel, HudPlates.PanelAlpha, scene) >= HudContrast.Reading,
                    $"{HudContrast.Ratio(text, panel, HudPlates.PanelAlpha, scene):0.00}");
        // L'ancien fond (0,86) ne tenait pas l'or sur du blanc pur : c'est ce qui change.
        Assert.True(HudContrast.Ratio(gold, panel, 0.86, 1.0) < HudContrast.Reading);
        // Boussole et heure au repos, sans bande : le texte se lit sur son contour sombre (0,95), même à 92 % d'opacité.
        double outline = HudContrast.Luminance(0.02, 0.03, 0.04), snow = HudContrast.Luminance(0.92, 0.92, 0.92);
        Assert.True(HudContrast.Ratio(parchment, outline, 0.95, snow, HudPresence.Rest(HudElement.Compass)) >= HudContrast.Glance);
        Assert.True(HudContrast.Ratio(gold, outline, 0.95, snow, HudPresence.Rest(HudElement.Compass)) >= HudContrast.Glance);
        Assert.Contains("EdS.Runtime.HudPlates.PanelAlpha, Gold)", Script("UiV21Art.cs"), StringComparison.Ordinal);
        Assert.Equal(21.0, HudContrast.Ratio(1, 0, 1, 1), 3);
    }

    /// <summary>Les alertes ne passent pas par la règle : leurs groupes n'existent pas, et la règle avance avant tout dessin de l'image.</summary>
    [Fact]
    public void Les_alertes_ne_s_effacent_jamais_et_le_combat_se_montre_dans_la_meme_image()
    {
        string hud = Script("HudView.cs"), game = Script("EdsGame.cs");
        foreach (string alert in new[] { "_target", "_chip", "_clock", "_messages", "_hintPlate", "_notice", "_dangerTop", "_dangerBottom", "_heroic", "_levelUp", "_screen" })
            Assert.DoesNotContain("UiKit.Group(" + alert + ")", hud, StringComparison.Ordinal);
        foreach (string star in new[] { "_objectivePin", "_destinationPin", "_stars" })
            Assert.Contains("UiKit.Group(" + star + ", true);", hud, StringComparison.Ordinal);
        int update = game.IndexOf("_hud.Presence.Update(Situation(player, others), deltaTime);", StringComparison.Ordinal);
        Assert.True(update > 0 && update < game.IndexOf("_hud.Overhead(at, other", StringComparison.Ordinal)
            && update < game.IndexOf("_hud.Player(player, deltaTime);", StringComparison.Ordinal));
        Assert.Contains("Alert = _adventure != null && (_adventure.RedNight || _adventure.MoonLine != null)", game, StringComparison.Ordinal);
    }

    [Fact]
    public void Reglage_du_joueur_garde_dans_ses_preferences_pas_dans_la_sauvegarde()
    {
        string setting = Script("HudVisibilitySetting.cs");
        Assert.Contains("PlayerPrefs.GetInt(Key, 0) == 1", setting, StringComparison.Ordinal);   // discrète par défaut
        Assert.Contains("HudVisibilitySetting.Toggle", Script("HudView.cs"), StringComparison.Ordinal);
        Assert.Contains(HelpKeys.Adventure(""), k => k.Key == "Alt (tenu)");
        string texts = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "v0", "world", "texts", "fr.json"));
        Assert.Contains("\"" + HudTextsV21.InterfaceDiscreet + "\": \"Interface : discrète\"", texts, StringComparison.Ordinal);
        Assert.Contains("\"" + HudTextsV21.InterfaceAlways + "\": \"Interface : toujours visible\"", texts, StringComparison.Ordinal);
    }
}
