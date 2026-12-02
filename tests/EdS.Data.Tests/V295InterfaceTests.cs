using System;
using System.IO;
using System.Linq;
using EdS.Data.Json;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V2.95 (essai joué du 2 décembre 2026) : textes, étiquettes et aides de l'interface corrigés après l'essai.</summary>
[Trait("Category", "Runtime")]
public sealed class V295InterfaceTests
{
    [Theory]
    [InlineData("Odile", "d'Odile")]
    [InlineData("Maëlle", "de Maëlle")]
    [InlineData("Évrard", "d'Évrard")]
    [InlineData("Hugues", "de Hugues")]
    [InlineData("  Yves", "d'Yves")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void De_s_elide_devant_une_voyelle(string? name, string expected) => Assert.Equal(expected, FrenchText.Of(name));

    [Fact]
    public void Une_etiquette_de_la_scene_ne_passe_pas_sur_les_panneaux_du_haut()
    {
        var layout = new HudLayoutV21();
        UiBox vitals = layout[HudPart.Vitals];
        Assert.True(layout.CoversPanels(vitals.X + 5f, vitals.Y + 5f, 20f, 20f));
        UiBox map = layout[HudPart.MiniMap];
        Assert.True(layout.CoversPanels(map.X + 1f, map.Y + 1f, 10f, 10f));
        // Le milieu de l'écran reste libre.
        Assert.False(layout.CoversPanels(900f, 540f, 120f, 60f));
    }

    [Theory]
    [InlineData(0.0, 0.0, 6.0, 0.0, 2.5, 0.5, 0.5, "trop loin (5,0 m ; portée 2,5 m) : approche-toi")]
    [InlineData(0.0, 0.0, 3.0, 4.0, 2.5, 0.5, 0.5, "trop loin (4,0 m ; portée 2,5 m) : approche-toi")]
    [InlineData(0.0, 0.0, 3.5, 0.0, 2.5, 0.5, 0.5, null)]   // bords à 2,5 m : à portée
    [InlineData(0.0, 0.0, 3.54, 0.0, 2.5, 0.5, 0.5, null)]   // tolérance de 5 cm
    [InlineData(1.0, 1.0, 1.0, 1.0, 2.5, 0.5, 0.5, null)]   // même place
    public void Trop_loin_compte_l_ecart_entre_les_bords(double mx, double mz, double tx, double tz, double reach, double mr, double tr, string? expected) =>
        Assert.Equal(expected, CombatHints.TooFar(mx, mz, mr, tx, tz, tr, reach));

    [Fact]
    public void Trop_loin_ne_parle_que_d_un_ennemi_designe()
    {
        Assert.Null(CombatHints.TooFar(null, null, null));
        string hints = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "CombatHints.cs"));
        Assert.Contains("combat.Targeting != SkillTargeting.Enemy", hints, StringComparison.Ordinal);
    }

    [Fact]
    public void L_indication_de_portee_ne_suit_que_le_refus_de_la_competence()
    {
        // Revue Codex de la PR #311 : « trop loin » complète le refus qui suit la demande de compétence, pas un refus plus tard
        // (esquive contre un mur…) ; une parade ou une esquive demandée l'efface aussi.
        var c = new RealtimeCombat(ScenarioJsonReader.ReadFile(ScenarioTestData.ScenarioPath("espace_esquive"), ScenarioTestData.ShippedData).Setup!, "bastion");
        c.SelectTarget("ogre");
        c.SetMove(0, 1);
        for (int i = 0; i < 30; i++) c.StepOnce();
        c.SetMove(0, 0);
        Assert.True(c.UseSlot(0));
        Assert.StartsWith("trop loin (", c.RefusalHint, StringComparison.Ordinal);
        c.Dodge();
        Assert.Null(c.RefusalHint);
        Assert.True(c.UseSlot(0));
        Assert.NotNull(c.RefusalHint);
        c.StepOnce();
        Assert.NotNull(c.RefusalHint);
        for (int i = 0; i < RealtimeCombat.RefusalHintTicks; i++) c.StepOnce();
        Assert.Null(c.RefusalHint);
    }

    [Fact]
    public void Le_texte_des_jours_de_N_et_des_morts_est_branche()
    {
        string root = Lot93UnityPackageTests.Root;
        string session = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "AdventureSession.cs"));
        Assert.Contains("\"jour {0}, {1:00} h {2:00}\", t.Day + 1", session, StringComparison.Ordinal);
        string fr = File.ReadAllText(Path.Combine(root, "data", "v0", "world", "texts", "fr.json"));
        Assert.Contains("\"text.ui.home.none\"", fr, StringComparison.Ordinal);
        Assert.Contains("\"text.ui.home.not_here\"", fr, StringComparison.Ordinal);
        string game = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "EdsGame.cs"));
        Assert.Contains("else a.ExplainHome();", game, StringComparison.Ordinal);
        Assert.Contains("if (other.View.IsDead) continue;", game, StringComparison.Ordinal);
    }
}
