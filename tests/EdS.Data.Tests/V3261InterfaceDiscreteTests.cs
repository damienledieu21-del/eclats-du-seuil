using System.Text.RegularExpressions;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;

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
            (new() { ChargesBusy = true }, new[] { HudElement.Resonance }),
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
        foreach (string alert in new[] { "_target", "_chip", "_clock", "_messages", "_hintPlate", "_hint", "_notice", "_dangerTop", "_dangerBottom", "_heroic", "_levelUp", "_banner", "_screen", "_center", "_plates", "_floats", "_canvas" })
        {
            Assert.Matches(@"\b" + alert + @"\b", hud);   // le nom existe toujours : le refus porte sur quelque chose
            Assert.DoesNotMatch(Grouped(alert), hud);
        }
        // Le refus voit bien les trois écritures, et ne confond pas un nom plus long.
        foreach (string written in new[] { "UiKit.Group(_clock)", "UiKit.Group(_clock, true)", "UiKit.Group(_clock.Rect)", "UiKit.Group( _clock )" }) Assert.Matches(Grouped("_clock"), written);
        Assert.DoesNotMatch(Grouped("_clock"), "UiKit.Group(_clockFace)");
        foreach (string star in new[] { "_objectivePin", "_destinationPin", "_stars" })
            Assert.Contains("UiKit.Group(" + star + ", true);", hud, StringComparison.Ordinal);
        int update = game.IndexOf("_hud.Presence.Update(Situation(player, others), deltaTime);", StringComparison.Ordinal);
        Assert.True(update > 0 && update < game.IndexOf("_hud.Overhead(at, other", StringComparison.Ordinal)
            && update < game.IndexOf("_hud.Player(player, deltaTime);", StringComparison.Ordinal));
        Assert.Contains("Alert = _adventure != null && _adventure.MoonAlert,", game, StringComparison.Ordinal);
        Assert.Contains("s.Observe(player, others, _combat.PlayerId, _seen);", game, StringComparison.Ordinal);
        Assert.Contains("_arena.CrowdEnemies(_sectorCrowd, _neighbours, null);", game, StringComparison.Ordinal);
        Assert.Contains("_names.Solve(0, 0, NameStay);", hud, StringComparison.Ordinal);   // V3.25.7 : un nom gêné ne monte plus d'un cran : il se tait, le plus proche gagne
    }

    private static string Grouped(string name) => @"UiKit\.Group\(\s*" + name + @"\s*[,).]";

    private static CombatantView Fighter(string id, double x, long? health = 100, bool engaged = false) => new()
    {
        Id = id, Health = health, MaxHealth = health == null ? null : 100, Endurance = 50, MaxEndurance = 50, Engaged = engaged,
        Position = new GroundVector(EdS.Domain.Numerics.Fixed.FromRaw((long)(x * 10000)), EdS.Domain.Numerics.Fixed.FromRaw(0)),
    };

    private static HudSituation Seen(CombatantView me, IReadOnlyList<SkillSlot> slots, double parry, bool shown, params OtherState[] others)
    {
        var s = new HudSituation();
        s.Observe(new PlayerState(me, 100, 5, slots, null, parry), others, "heros", _ => shown);
        return s;
    }

    private static HudSituation Near(CombatantView enemy, bool shown = true) =>
        Seen(Fighter("heros", 0), Array.Empty<SkillSlot>(), 0, shown, new OtherState(enemy, true, null));

    [Fact]
    public void La_situation_se_lit_sur_le_heros_et_les_combattants()
    {
        HudSituation calm = Seen(Fighter("heros", 0), Array.Empty<SkillSlot>(), 0, true);
        Assert.Equal(default, calm);
        // Ennemi calme : proche et à l'écran ; engagé : même hors de vue, jusqu'à la portée d'un combat.
        Assert.True(Near(Fighter("loup", 21.9)).EnemyNear);
        Assert.False(Near(Fighter("loup", 22.1)).EnemyNear);
        Assert.False(Near(Fighter("loup", 10), shown: false).EnemyNear);
        Assert.True(Near(Fighter("loup", 44, engaged: true), shown: false).Fighting);
        Assert.False(Near(Fighter("loup", 46, engaged: true)).Fighting);
        Assert.False(Near(Fighter("mannequin", 7, health: null)).EnemyNear);
        Assert.True(Near(Fighter("mannequin", 5, health: null)).EnemyNear);
        CombatantView dead = Fighter("loup", 1, engaged: true), absent = Fighter("loup", 1, engaged: true), nowhere = Fighter("loup", 1, engaged: true);
        dead.IsDead = true;
        absent.IsPresent = false;
        nowhere.Position = null;
        Assert.Equal(default, Near(dead));
        Assert.Equal(default, Near(absent));
        Assert.True(Near(nowhere).Fighting);
        // Le héros : barres, garde, Charges, recharges.
        CombatantView hurt = Fighter("heros", 0, health: 99), tired = Fighter("heros", 0), charged = Fighter("heros", 0), guarding = Fighter("heros", 0);
        tired.Endurance = 49;
        charged.RampartCharges = 1;
        guarding.Guarding = true;
        Assert.True(Seen(hurt, Array.Empty<SkillSlot>(), 0, true).VitalsBusy);
        Assert.True(Seen(tired, Array.Empty<SkillSlot>(), 0, true).VitalsBusy);
        Assert.True(Seen(charged, Array.Empty<SkillSlot>(), 0, true).ChargesBusy);
        Assert.True(Seen(guarding, Array.Empty<SkillSlot>(), 0, true).GuardBusy);
        Assert.True(Seen(Fighter("heros", 0), Array.Empty<SkillSlot>(), 0.3, true).GuardBusy);
        Assert.True(Seen(Fighter("heros", 0), new[] { new SkillSlot(0, "skill.a", "A", false, 5, 8, 3, null) }, 0, true).SkillsBusy);
        Assert.False(Seen(Fighter("heros", 0), new[] { new SkillSlot(0, "skill.a", "A", false, 5, 8, 0, null) }, 0, true).SkillsBusy);
        // Compagnon blessé : le mien seulement.
        CombatantView mine = Fighter("cendre", 1, health: 60), other = Fighter("garde", 1, health: 60);
        mine.CompanionOwner = "heros";
        Assert.True(Seen(Fighter("heros", 0), Array.Empty<SkillSlot>(), 0, true, new OtherState(mine, false, null)).CompanionBusy);
        Assert.False(Seen(Fighter("heros", 0), Array.Empty<SkillSlot>(), 0, true, new OtherState(other, false, null)).CompanionBusy);
    }

    [Fact]
    public void Un_ennemi_visible_d_un_secteur_voisin_compte()
    {
        var s = new HudSituation();
        s.ObserveNeighbour(20, 10);
        Assert.False(s.EnemyNear);
        s.ObserveNeighbour(-15, 15);
        Assert.True(s.EnemyNear);
        s.ObserveNeighbour(500, 0);
        Assert.True(s.EnemyNear);   // un suivant plus loin n'efface rien
    }

    [Fact]
    public void Charges_de_Rempart_visibles_tant_qu_il_y_en_a()
    {
        HudPresence p = Calm();
        Run(p, new HudSituation { ChargesBusy = true }, 120f);
        Assert.Equal(1f, p[HudElement.Resonance]);
        Run(p, default, 5f);
        Assert.Equal(0f, p[HudElement.Resonance]);
        Assert.Contains("if (me.RampartCharges != _shownCharges) Presence.News(HudElement.Resonance);", Script("HudView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Alt_ne_reste_pas_tenu_apres_Alt_Tab()
    {
        var alt = new RevealKey();
        Assert.True(alt.Read(true, true, true));
        Assert.True(alt.Read(true, false, true));
        Assert.False(alt.Read(true, false, false));   // Alt+Tab
        Assert.False(alt.Read(true, false, true));    // au retour, le système croit encore la touche tenue
        Assert.False(alt.Read(false, false, true));   // vue relâchée : réarmée
        Assert.True(alt.Read(true, false, true));
        alt.Lost();                                   // le jeu ne tournait pas pendant la perte du focus
        Assert.False(alt.Read(true, false, true));
        Assert.True(alt.Read(true, true, true));      // pressée de nouveau
        Assert.Contains("_revealKey.Lost();", Script("EdsGame.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Panneau_de_la_pause_rangees_separees_et_jamais_sur_l_indication()
    {
        float bottom = 0f;
        foreach ((float center, float height) in PausePanelLayout.Rows)
        {
            Assert.True(center - height / 2f >= bottom + 1f, $"rangée à {center}");
            bottom = center + height / 2f;
        }
        Assert.True(bottom <= PausePanelLayout.Height - 12f);
        string hint = string.Join(" ", Enumerable.Repeat("parler à Maître Eudes", 8));   // deux lignes : la plus haute
        foreach (float width in new[] { 1440f, 1728f, 1920f, 2560f, 3840f })
        {
            var pc = new HudLayoutV21();
            pc.Update(width, 1080f, UiInsets.None, false, HudMode.Adventure, true, true);
            UiBox panel = PausePanelLayout.Box(width);
            UiBox prompt = pc.PromptFor(hint, out PlateFit fit);
            Assert.Equal(2, fit.Lines);
            foreach (UiBox place in new[] { prompt, pc[HudPart.PromptWide], pc[HudPart.Prompt] })
                Assert.False(panel.Overlaps(place, 8f), $"PC {width} : {panel} sur {place}");
            for (int i = 0; i < 7; i++) Assert.False(panel.Overlaps(pc.Skill(i)));
            Assert.False(panel.Overlaps(pc[HudPart.Compass]) || panel.Overlaps(pc[HudPart.Announce]) || panel.Overlaps(pc[HudPart.Target]));
        }
        // Téléphone : agrandi de 1,4, il reste dans l'écran, et l'indication se tait pendant la pause.
        UiBox phone = PausePanelLayout.Box(2220f, 1.4f);
        Assert.True(phone.Y >= 0f && phone.Bottom <= 1080f, phone.ToString());
        Assert.Contains("_paused && _touch.Active ? null : AdventureHint());", Script("EdsGame.cs"), StringComparison.Ordinal);
        string hud = Script("HudView.cs");
        foreach (string row in new[] { "Title", "Mouse", "Invert", "Sensitivity", "Quality", "Brightness", "Volume", "VolumeHint", "Interface", "Creator", "Quit" })
            Assert.Contains("PausePanelLayout." + row + ",", hud, StringComparison.Ordinal);
    }

    /// <summary>Une autre partie remontre tout ; le mode photo (simple <c>Hide</c>) ne change rien.</summary>
    [Fact]
    public void Autre_partie_tout_se_remontre_mais_pas_apres_une_photo()
    {
        HudPresence p = Calm();
        p.ShowAll();
        foreach (HudElement e in All) Assert.Equal(1f, p[e]);
        string hud = Script("HudView.cs"), game = Script("EdsGame.cs");
        Assert.Equal(2, Regex.Matches(game, @"_hud\?\.NewGame\(\);").Count);   // ouverture d'une partie, fermeture
        int at = hud.IndexOf("public void NewGame()", StringComparison.Ordinal);
        string body = hud.Substring(at, hud.IndexOf("\n        }", at, StringComparison.Ordinal) - at);
        Assert.Contains("Presence.ShowAll();", body, StringComparison.Ordinal);
        foreach (string field in new[] { "_newsQuest", "_newsStep", "_newsProgress", "_placeText", "_newsNight" }) Assert.Contains(field + " = ", body, StringComparison.Ordinal);
        Assert.Contains("public void Hide() => UiKit.Show(_canvas, false);", hud, StringComparison.Ordinal);
    }

    /// <summary>Zone, fête et marché réveillent la ligne du lieu ; l'heure seule et les criées de la place, non.</summary>
    [Fact]
    public void Ligne_du_lieu_ni_l_heure_ni_les_criees_ne_la_reveillent()
    {
        string hud = Script("HudView.cs");
        Assert.Contains("if (zone != _subZone || festival != _subFestival || stalls != _newsMarket)", hud, StringComparison.Ordinal);
        Assert.Equal((7, 1), (AdventureSession.MoonLineDays, AdventureSession.MoonAlertDays));   // décision de Damien du 29 décembre 2026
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
