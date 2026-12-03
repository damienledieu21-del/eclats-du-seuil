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

        // 2e remarque de Codex : l'indication est figée dans le refus quand il est collecté ; une image qui rattrape plusieurs ticks
        // (jusqu'à cinq) avant de lire les retours la garde.
        var d = new RealtimeCombat(ScenarioJsonReader.ReadFile(ScenarioTestData.ScenarioPath("espace_esquive"), ScenarioTestData.ShippedData).Setup!, "bastion");
        d.SelectTarget("ogre");
        d.SetMove(0, 1);
        for (int i = 0; i < 30; i++) d.StepOnce();
        d.SetMove(0, 0);
        d.StepOnce();
        d.DrainFeedback();
        Assert.True(d.UseSlot(0));
        for (int i = 0; i < 5; i++) d.StepOnce();
        Assert.Null(d.RefusalHint);
        CombatFeedback rejected = Assert.Single(d.DrainFeedback(), f => f.Kind == FeedbackKind.Rejected && f.CombatantId == "bastion");
        Assert.StartsWith("trop loin (", rejected.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Paves_et_bouclier_repris_apres_la_verification_a_l_ecran()
    {
        // Essai automatique du 2 décembre 2026 à 22 h 38 (code de la V2.94) : place du Bourg encore blanche au soleil, bouclier flottant.
        string root = Lot93UnityPackageTests.Root;
        // Le sol vu au centre de l'écran (relevé de 23 h 38) est la dalle « r01_paves_place » du Bourg : c'est elle qui est teintée.
        string bourg = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "SpaceView.Bourg.cs"));
        Assert.Contains("if (p.Piece == BourgModels.Paving) PavingLook(model);", bourg, StringComparison.Ordinal);
        Assert.Contains("PavingTint = new Color(0.7f, 0.66f, 0.6f);", bourg, StringComparison.Ordinal);
        Assert.Contains("tinted = Own(new Material(source)", bourg, StringComparison.Ordinal);
        Assert.Contains("_pavingMaterials.Clear();", File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "SpaceView.cs")), StringComparison.Ordinal);
        string gear = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "GearLook.cs"));
        Assert.Contains("if (!BindPosition(skins, hand.parent, root, out a0) || !BindPosition(skins, hand, root, out a1))", gear, StringComparison.Ordinal);
        Assert.Contains("along = Mathf.Clamp(along, ShieldAlongMin * lenP, ShieldAlongMax * lenP);", gear, StringComparison.Ordinal);
        Assert.Contains("apart = Mathf.Min(apart, ShieldApartMax * lenP);", gear, StringComparison.Ordinal);
        Assert.Contains("(skin.transform.localToWorldMatrix * binds[i].inverse).MultiplyPoint3x4(Vector3.zero)", gear, StringComparison.Ordinal);
        string trial = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Editor", "EdsAutoTrial.cs"));
        Assert.Contains("if (mesh == null) mesh = MeshNote(r) + ShieldNote(r);", trial, StringComparison.Ordinal);
        Assert.Contains("text.Append(place).Append(\" · \").AppendLine(SceneNote(renderers));", trial, StringComparison.Ordinal);
    }

    [Fact]
    public void V296_regles_de_la_camera_et_du_loup_du_reveil()
    {
        // Défaut 19 : un mur trop près derrière le héros fait monter la vue ; sans mur, rien ne change.
        Assert.Equal(22.0, CameraRules.RaisedPitch(22.0, 8.0, _ => CameraRules.MaxDistance));
        Assert.Equal(46.0, CameraRules.RaisedPitch(22.0, 8.0, p => p >= 46.0 ? 6.0 : 0.6));   // 22, 30, 38 bloqués ; 46 libre (V2.99 : au plus 50°)
        Assert.Equal(22.0, CameraRules.RaisedPitch(22.0, 8.0, _ => 0.6));   // nulle part mieux : la vue reste
        Assert.True(CameraRules.RaisedPitch(10.0, 8.0, p => p / 100.0) <= CameraRules.RaiseMax);
        // Défaut 8 : une vie pressée revient au plus 5 s (100 ticks de 50 ms) après le tick courant, jamais plus tard qu'avant.
        Assert.Equal(1099L, EdS.World.ZonePopulations.HurriedDue(2799, 1000, 50));
        Assert.Equal(1050L, EdS.World.ZonePopulations.HurriedDue(1050, 1000, 50));
        string root = Lot93UnityPackageTests.Root;
        string world = File.ReadAllText(Path.Combine(root, "src", "EdS.World", "WorldSession.cs"));
        Assert.Contains("population = _populations?.Step(Zone, ReservedPlaces, Wanted, HurriedPopulation)", world, StringComparison.Ordinal);
        Assert.Contains("if (_host != null) _host.Hurried = HurriedPopulation;", world, StringComparison.Ordinal);
        Assert.Contains("o.Populations.Step(o.Zone, reserved?.Invoke(o.Name) ?? 0, o.Wanted, Hurried)",
            File.ReadAllText(Path.Combine(root, "src", "EdS.World", "Sectors.cs")), StringComparison.Ordinal);
        Assert.Equal(new[] { "loup1", "loup2" }, EdS.World.WorldSession.OpeningWolves);
        // Défauts 1, 3, 29, 30, 31, 34 : branchements de l'interface.
        string Game(string file) => File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", file));
        Assert.Contains("else if (up && !_downSeen)", Game("TitleView.cs"), StringComparison.Ordinal);   // V3.01 : up = Input ou IMGUI
        Assert.Contains("_hud.Center(_paused && open && !(_creator != null && _creator.Open) ? \"Pause\" : null", Game("EdsGame.cs"), StringComparison.Ordinal);
        Assert.Equal("sans objet", HeroLooks.ValueText(new EdS.Data.Saves.SavedLook("female", 1, false, false, 0, 0), HeroPart.Beard, null));
        Assert.Contains("MapName(p, m.Name, 16f, UiKit.Dawn, ObjectiveNameOffset(p, youAt), 5.0, null);", Game("AdventureBook.cs"), StringComparison.Ordinal);
        Assert.Contains("== TalentTreeView.Result.Switched && _adventure != null) _screens.Show(_talentView.SwitchTo);", Game("EdsGame.cs"), StringComparison.Ordinal);
        Assert.Contains("SlotLabelFont = 14f, SlotNameFont = 15f", Game("AdventureBook.Equipment.cs"), StringComparison.Ordinal);
        Assert.Contains("bool crowd = lookId != null && !lookId.StartsWith(\"npc.\", System.StringComparison.Ordinal) && catalog.HumanVillagers",
            Game("HumanBodies.cs"), StringComparison.Ordinal);
        Assert.Equal(200, MapFog.Alpha);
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
