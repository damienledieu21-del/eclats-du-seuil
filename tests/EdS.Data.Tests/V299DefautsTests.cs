using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Domain.Combat;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.TestSupport;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V2.99 (essai joué du 3 décembre 2026, 29 défauts ; réponses de Damien : le loup du moulin reste aussi fort, guider vers le Bourg dès le début,
/// construire le jeu ; et « notre perso marche toujours du mauvais sens ») : règles du cœur et branchements de Unity des corrections.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V299DefautsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v299_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    /// <summary>Aventure reprise dans les Vallons, l'ouverture à l'étape <paramref name="step"/>, ces clés déjà consommées.</summary>
    private AdventureSession Opening(string step, params string[] consumed)
    {
        string path = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var story = new SavedStory(new[] { "fact.ch1.reveil.porte" },
            new Dictionary<string, QuestProgress> { [StoryConversions.Opening] = new QuestProgress(step) }, null, null, StoryConversions.Opening);
        // Deux potions : sans objet de soin, l'étape « boire » se remplit d'elle-même (relecture de la PR #94).
        SavedCharacter hero = V11TestData.Hero(0, new ItemStack("item.potion_de_soin", 2)).WithStory(story);
        SaveStore.Write(path, new WorldSave("zone.vallons", 0, 1, consumed, hero));
        return V11TestData.Adventure(path);
    }

    [Fact]
    public void Les_corps_humains_regardent_devant_eux()
    {
        // « notre perso marche toujours du mauvais sens » : le modèle de Quaternius regardait vers l'arrière de son corps.
        Assert.Equal(180f, HumanLooks.BodyYaw);
        string look = Script("Game", "StyleLook.cs");
        Assert.Contains("look.transform.localRotation = Quaternion.Euler(0f, HumanLooks.BodyYaw, 0f);", look, StringComparison.Ordinal);
        Assert.DoesNotContain("look.transform.localRotation = Quaternion.identity;", look, StringComparison.Ordinal);
        // Les personnages de MakeHuman gardent leur propre réglage.
        Assert.Contains("look.transform.localRotation = Quaternion.Euler(0f, made.Yaw, 0f);", look, StringComparison.Ordinal);
    }

    [Fact]
    public void Titre_et_reglages()
    {
        // Défaut 1 : un cran de qualité ne recharge plus rien (il compte au prochain lancement).
        string quality = Script("Game", "DeviceQuality.cs");
        int cycle = quality.IndexOf("public static void Cycle()", StringComparison.Ordinal);
        string body = quality.Substring(cycle, quality.IndexOf('}', cycle) - cycle);
        Assert.DoesNotContain("Apply()", body, StringComparison.Ordinal);
        Assert.Contains("public static int Limit => Session.MipLimit;", quality, StringComparison.Ordinal);
        // Défauts 2 et 3 : rangées qui rétrécissent au lieu de déborder, aide sous le menu, aide du volume au menu de pause.
        string title = Script("Game", "TitleView.cs");
        Assert.Contains("Hud.CenteredFit(rect, RowText(i)", title, StringComparison.Ordinal);
        Assert.Contains("_qualityHint = DeviceQuality.Hint;", title, StringComparison.Ordinal);
        Assert.Contains("TitleMenu.Hint(action)", title, StringComparison.Ordinal);
        Assert.Contains("canal suivant", TitleMenu.Hint(TitleAction.Volume), StringComparison.Ordinal);
        Assert.NotEqual("", TitleMenu.Hint(TitleAction.Brightness));
        Assert.NotEqual("", TitleMenu.Hint(TitleAction.Resolution));
        Assert.Equal("", TitleMenu.Hint(TitleAction.Textures));   // la sienne vient de la machine (MachineTier.Hint)
        Assert.Equal("", TitleMenu.Hint(TitleAction.Continue));
        Assert.Contains("_volumeHint.Value = SoundRules.ChannelHint;", Script("Game", "HudView.cs"), StringComparison.Ordinal);
        // Défaut 5 : rien du jeu sous le créateur de personnage.
        Assert.Contains("_hud.Backdrop(_creator != null && _creator.Open);", Script("Game", "EdsGame.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Odile", "à Odile", "d'Odile")]
    [InlineData("Maëlle", "à Maëlle", "de Maëlle")]
    [InlineData("Le capitaine Bérenger, de la garde", "au capitaine Bérenger, de la garde", "du capitaine Bérenger, de la garde")]
    [InlineData("La meunière", "à la meunière", "de la meunière")]
    [InlineData("L'abbé Anselme", "à l'abbé Anselme", "de l'abbé Anselme")]
    [InlineData("Les Vaudry", "aux Vaudry", "des Vaudry")]
    [InlineData("Lison", "à Lison", "de Lison")]
    [InlineData("Léon", "à Léon", "de Léon")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    public void Article_contracte(string? name, string to, string of)
    {
        // Défaut 11 : « F : parler à Le capitaine Bérenger » devient « F : parler au capitaine Bérenger ».
        Assert.Equal(to, FrenchText.To(name));
        Assert.Equal(of, FrenchText.Of(name));
    }

    [Fact]
    public void Textes_du_jeu()
    {
        // Défaut 11 : le modèle porte la préposition (contractée avec l'article du nom).
        Assert.Equal("F : parler {0}", V11TestData.Texts.Get("text.ui.talk_hint"));
        Assert.Contains("FrenchText.To(a.Text(npc.Name))", Script("Game", "EdsGame.cs"), StringComparison.Ordinal);
        // Défaut 28 : plus de « point(s) ».
        Assert.Equal("0 point d'Éclat", FrenchText.Count(0, "point d'Éclat", "points d'Éclat"));
        Assert.Equal("1 point d'Éclat", FrenchText.Count(1, "point d'Éclat", "points d'Éclat"));
        Assert.Equal("3 points d'Éclat", FrenchText.Count(3, "point d'Éclat", "points d'Éclat"));
        Assert.DoesNotContain("(s)", V11TestData.Texts.Get("text.ui.talents.header"), StringComparison.Ordinal);
        // Défaut 29 : la carte d'aventurier dit où est la Guilde.
        Assert.Contains("Bourg d'Aube", V11TestData.Texts.Get("text.ui.guild.not_member"), StringComparison.Ordinal);
        // Défaut 24 : sans cheval, un seul message.
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("else if (!rider.HasMount) Say(\"Tu n'as pas de monture.\");", game, StringComparison.Ordinal);
        Assert.DoesNotContain("Arrête-toi pour appeler ton cheval.", game, StringComparison.Ordinal);
        Assert.Equal("Pas de monture ici.", FrenchText.Sentence("pas de monture ici"));
        Assert.Equal("Arrête-toi pour monter.", FrenchText.Sentence("arrête-toi pour monter"));
        Assert.Equal("Déjà en selle !", FrenchText.Sentence("déjà en selle !"));
        Assert.Equal("", FrenchText.Sentence(null));
    }

    [Fact]
    public void Reveil_bulle_et_repere_du_loup()
    {
        // Défaut 7 : aux gestes du réveil, l'objectif est le loup du moulin le plus proche (sa vie en cours, ou sa place).
        AdventureSession a = Opening("frapper");
        Assert.Equal("frapper", a.World.Narrative!.CurrentStep(StoryConversions.Opening)!.Id);
        MapMarker goal = a.Objective!;
        Assert.Equal(MapMarkerKind.Objective, goal.Kind);
        var places = WorldSession.OpeningWolves.Select(w => a.World.Definition!.PopulationOf(w)!.Template.Placement!.Position)
            .Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();
        var lives = WorldSession.OpeningWolves.Select(a.World.CurrentCreature).Select(a.World.Zone.Engine.View).Where(v => v.Position != null)
            .Select(v => (v.Position!.Value.X.Raw / 10000.0, v.Position!.Value.Z.Raw / 10000.0)).ToList();
        Assert.Contains((goal.X, goal.Z), places.Concat(lives));
        Assert.Contains(a.MapMarkers(), m => m.Kind == MapMarkerKind.Objective);
        // Boire : pas de repère (on boit où l'on est).
        AdventureSession drink = Opening("boire");
        Assert.Equal("boire", drink.World.Narrative!.CurrentStep(StoryConversions.Opening)!.Id);
        Assert.Null(drink.Objective);
        // Défaut 8 : l'étape suivante du réveil est dans sa bulle ; pas d'annonce « Journal : … » en double.
        string session = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "AdventureSession.cs"));
        Assert.Contains("if (e.Id != StoryConversions.Opening && World.Narrative?.CurrentStep(e.Id) is QuestStep next) Say(\"text.ui.quest_step\"", session,
            StringComparison.Ordinal);
        // Défaut 9 : sur PC, la bulle à droite (à la place du cadre de la quête), plus à gauche sur Odile.
        Assert.Contains("new Rect(w - 64f - width + 40f * (1f - pop), 290f, width, height)", Script("Game", "StoryStage.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Le_Bourg_se_trouve_des_le_debut()
    {
        // Décision de Damien du 3 décembre 2026 (défaut 22) : tant que le Bourg n'est pas découvert, son repère est sur la boussole et sur les cartes.
        AdventureSession a = Opening("odile");
        MapMarker town = a.Destination!;
        Assert.Equal((MapMarkerKind.Destination, "Bourg d'Aube"), (town.Kind, town.Name));
        Assert.True(town.X < -1000, $"le Bourg est à l'ouest : {town.X}");
        Assert.Contains(a.MapMarkers(), m => m.Kind == MapMarkerKind.Destination);
        // Découvert (son point sûr approché une fois) : plus de repère.
        AdventureSession known = Opening("odile", "zone.vallons/safe/" + AdventureSession.TownSafePoint);
        Assert.Null(known.Destination);
        Assert.DoesNotContain(known.MapMarkers(), m => m.Kind == MapMarkerKind.Destination);
        // Branchements : boussole, petite carte, grande carte à travers le brouillard, panneaux lisibles de plus loin.
        string hud = Script("Game", "HudView.cs");
        Assert.Contains("CompassPins(facingYaw, cx, cz);", hud, StringComparison.Ordinal);
        Assert.Contains("case MapMarkerKind.Destination:", hud, StringComparison.Ordinal);
        Assert.Contains("m.Kind != MapMarkerKind.Destination && !MapFog.Visible(seen, m.X, m.Z)", Script("Game", "AdventureBook.cs"), StringComparison.Ordinal);
        Assert.Contains("WaySignLabelRange);", Script("Game", "WorldMarkers.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Camera_contre_un_mur()
    {
        // Défauts 12 et 13 : la vue monte au plus de 50°, et seulement si la montée laisse au moins 1,2 m ; sinon elle reste.
        Assert.Equal(50.0, CameraRules.RaiseMax);
        Assert.Equal(22.0, CameraRules.RaisedPitch(22.0, 8.0, p => 0.3 + p / 100.0));   // 0,52 à 0,8 m : rien ne vaut la peine
        Assert.Equal(38.0, CameraRules.RaisedPitch(22.0, 8.0, p => p >= 38.0 ? 3.0 : 0.4));
        Assert.True(CameraRules.RaisedPitch(22.0, 8.0, p => p / 20.0) <= CameraRules.RaiseMax);
        Assert.True(CameraRules.BodyShown(1.6));
        Assert.True(CameraRules.BodyShown(CameraRules.HideBodyWithin));
        Assert.False(CameraRules.BodyShown(0.4));
        Assert.Contains("_nearHide.Update(_arena.Player, CameraRules.BodyShown(_camera.ShownDistance), Time.time);", Script("Game", "EdsGame.cs"), StringComparison.Ordinal);
        // Défaut 14 : un passant entre la caméra (0, 0) et le héros (0, 10).
        Assert.True(CameraRules.HidesHero(0, 0, 0, 10, 0.2, 5, 0.35));
        Assert.False(CameraRules.HidesHero(0, 0, 0, 10, 2.0, 5, 0.35));    // à côté de la ligne
        Assert.False(CameraRules.HidesHero(0, 0, 0, 10, 0, 9.5, 0.35));    // tout contre le héros : il reste
        Assert.False(CameraRules.HidesHero(0, 0, 0, 10, 0, 12, 0.35));     // derrière le héros
        Assert.False(CameraRules.HidesHero(0, 0, 0, 10, 0, -1, 0.35));     // derrière la caméra
        Assert.False(CameraRules.HidesHero(3, 3, 3, 3, 3, 3, 0.35));       // caméra sur le héros
    }

    [Fact]
    public void Etiquettes_de_la_scene()
    {
        // Défaut 16 : un atelier qui porte le nom d'une porte toute proche (le moulin d'Odile) n'a pas d'étiquette à lui ; les autres la gardent.
        AdventureSession a = Opening("odile");
        IReadOnlyList<WorldMarker> doors = a.Doors();
        WorldMarker mill = a.Workshops().Single(w => w.Id == "moulin");
        Assert.Contains(doors, d => d.Name == mill.Name);
        Assert.True(AdventureSession.SameAsNearDoor(mill, doors));
        Assert.All(a.Workshops().Where(w => w.Id != "moulin"), w => Assert.False(AdventureSession.SameAsNearDoor(w, doors), w.Id));
        Assert.False(AdventureSession.SameAsNearDoor(mill, Array.Empty<WorldMarker>()));
        // Défaut 15 : une étiquette de la scène sur un panneau du jeu n'est pas montrée (comme celles des combattants).
        Assert.Contains("_layout.CoversPanels(lx - lw / 2f, ly - LabelHeight / 2f, lw, LabelHeight)", Script("Game", "HudView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Recettes_et_recoltes()
    {
        AdventureSession a = Opening("odile");
        // Défaut 26 : la pomme du verger dit à quoi elle sert.
        string? use = a.MaterialUse("item.pomme_du_verger");
        Assert.NotNull(use);
        Assert.StartsWith("Sert à faire : ", use, StringComparison.Ordinal);
        Assert.Contains("pommes", use!, StringComparison.Ordinal);
        Assert.Null(a.MaterialUse("item.objet_inexistant"));
        // Défaut 26 : l'icône du pack est la pomme rouge (le nom des images ne dit pas le fruit).
        string[] pack =
        {
            "Assets/Fantasy RPG Icons Pack/Asset/Fruit Icons/No Background/Fruit_Icon_NoBG_41.png",
            "Assets/Fantasy RPG Icons Pack/Asset/Fruit Icons/No Background/Fruit_Icon_NoBG_01.png",
            "Assets/Fantasy RPG Icons Pack/Asset/Fruit Icons/Background/Fruit_Icon_01.png",
        };
        Assert.Equal(pack[1], ItemIcons.Pick("item.pomme_du_verger", pack));
        Assert.Equal(pack[2], ItemIcons.Pick("item.pomme_du_verger", new[] { pack[0], pack[2] }));
        // Défaut 27 : au-dessus de son niveau, le risque se dit aussi quand il manque des matériaux.
        RecipeEntry? risky = a.Recipes().FirstOrDefault(r => r.LevelGap > 0 && r.Refusal == EdS.World.CraftRefusal.NotEnough);
        if (risky != null)
        {
            string state = a.RecipeState(risky);
            Assert.StartsWith(V11TestData.Texts.Get("text.ui.craft.notenough"), state, StringComparison.Ordinal);
            Assert.Contains("%", state, StringComparison.Ordinal);
        }
        RecipeEntry? tooHigh = a.Recipes().FirstOrDefault(r => r.Refusal == EdS.World.CraftRefusal.LevelTooLow);
        if (tooHigh != null) Assert.Equal(V11TestData.Texts.Get("text.ui.craft.leveltoolow"), a.RecipeState(tooHigh));
        Assert.Contains("card.State.Value = a.RecipeState(r);", Script("Game", "AdventureBook.cs"), StringComparison.Ordinal);
        // Défaut 25 : une récolte s'écrit au-dessus du personnage.
        Assert.Equal(0, a.GathersAnnounced);
        Assert.Equal("", a.LastGather);
        Assert.Contains("a.GathersAnnounced > _shownGathers", Script("Game", "EdsGame.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Carte_avec_zoom()
    {
        // Défaut 23 : la molette grossit par deux en gardant le point sous la souris, jusqu'à 8.
        var zoom = new MapZoom();
        Assert.Equal((1, 0.0, 0.0), (zoom.Level, zoom.U0, zoom.V0));
        Assert.True(zoom.Step(1, 0.25, 0.75));
        Assert.Equal(2, zoom.Level);
        (double x, double y) = zoom.ToView(0.25, 0.75);
        Assert.Equal(0.25, x, 9);
        Assert.Equal(0.75, y, 9);
        Assert.True(zoom.Step(1, 0.25, 0.75));
        Assert.True(zoom.Step(1, 0.25, 0.75));
        Assert.False(zoom.Step(1, 0.25, 0.75));   // déjà à 8
        Assert.Equal(MapZoom.MaxLevel, zoom.Level);
        Assert.True(zoom.Shows(0.25, 0.75));
        Assert.False(zoom.Shows(0.9, 0.1));
        (double u, double v) = zoom.FromView(0.5, 0.5);
        Assert.InRange(u, zoom.U0, zoom.U0 + zoom.Size);
        Assert.InRange(v, zoom.V0, zoom.V0 + zoom.Size);
        // La vue ne sort jamais de la carte, même en grossissant au bord.
        var edge = new MapZoom();
        edge.Step(1, 0.0, 1.0);
        Assert.Equal((0.0, 0.5), (edge.U0, edge.V0));
        Assert.True(edge.Step(-1, 0.1, 0.9));
        Assert.Equal((1, 0.0, 0.0), (edge.Level, edge.U0, edge.V0));
        Assert.False(edge.Step(-1, 0.5, 0.5));
        // À l'ouverture : la vue entoure la zone découverte (en début de partie, le village).
        var fit = new MapZoom();
        fit.Fit(0.40, 0.40, 0.45, 0.44);
        Assert.Equal(8, fit.Level);
        Assert.True(fit.Shows(0.40, 0.40) && fit.Shows(0.45, 0.44));
        fit.Fit(0.1, 0.1, 0.9, 0.9);
        Assert.Equal(1, fit.Level);
        fit.Fit(double.NaN, 0, 1, 1);
        Assert.Equal(1, fit.Level);
        AdventureSession a = Opening("odile");
        (double minU, double minV, double maxU, double maxV) = MapZoom.Explored(a.World.Explored, a.RegionMap);
        Assert.True(minU <= maxU && minV <= maxV);
        Assert.True(maxU - minU < 0.5, "en début de partie, peu de carte découverte");
        string book = Script("Game", "AdventureBook.cs");
        Assert.Contains("ZoomMap(a, map, x0, y0, w, h);", book, StringComparison.Ordinal);
        Assert.Contains("area.gameObject.AddComponent<RectMask2D>();", book, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_coup_ne_s_annonce_qu_a_portee()
    {
        // Défaut 21 : une créature qui n'est pas engagée, ou dont la cible est hors de portée de son coup, n'a pas de compte à rebours.
        ScenarioLoadResult loaded = ScenarioJsonReader.ReadFile(ScenarioPath("vallons_demo"), ShippedData);
        Assert.True(loaded.IsValid, loaded.Report.ToString());
        var engine = new CombatEngine(loaded.Setup!, new MemoryCombatLog());
        string player = engine.CombatantIds.First(id => engine.View(id).Kind == CombatantKind.Character);
        bool someQuiet = false;
        for (int tick = 0; tick < 200 && engine.Step(); tick++)
        {
            CombatantView me = engine.View(player);
            IReadOnlyList<OtherState> others = CombatDisplay.Others(engine, player);
            foreach (OtherState o in others)
            {
                bool announced = CombatDisplay.Announces(engine, o.View, me);
                if (!announced) Assert.Null(o.NextAttackSeconds);
                if (!o.View.Engaged)
                {
                    Assert.False(announced);
                    someQuiet = true;
                }
            }
        }
        Assert.True(someQuiet, "des bêtes calmes dans les Vallons");
        // Un coup dans le scénario des annonces (assaillants sans comportement, tout près) s'annonce bien.
        ScenarioLoadResult close = ScenarioJsonReader.ReadFile(ScenarioPath("espace_annonces"), ShippedData);
        Assert.True(close.IsValid, close.Report.ToString());
        var near = new CombatEngine(close.Setup!, new MemoryCombatLog());
        string hero = near.CombatantIds.First(id => near.View(id).Kind == CombatantKind.Character);
        bool seen = false;
        for (int tick = 0; tick < 400 && near.Step() && !seen; tick++)
            seen = CombatDisplay.Others(near, hero).Any(o => o.IsEnemy && o.NextAttackSeconds != null);
        Assert.True(seen, "un coup annoncé à portée");
    }

    [Fact]
    public void Decor_et_effets()
    {
        // Défaut 6 : la couverture d'Odile pliée en ballot de laine, plus une plaque orange.
        string stage = Script("Game", "StoryStage.cs");
        Assert.Contains("Vector3.Lerp(new Vector3(0.55f, 0.16f, 0.42f), new Vector3(1.1f, 0.05f, 1.5f), onBody)", stage, StringComparison.Ordinal);
        Assert.DoesNotContain("new Color(0.48f, 0.2f, 0.14f)", stage, StringComparison.Ordinal);
        // Défaut 17 : plus de pyramides plates pour les arbres simplifiés de la région.
        string cells = Script("Game", "CellStreamView.cs");
        Assert.DoesNotContain("Pyramid(", cells, StringComparison.Ordinal);
        Assert.Contains("Cone(foot + Vector3.up * ((1.5f + 1.9f * tier) * s)", cells, StringComparison.Ordinal);
        // Défaut 19 : plus le nuage du pack à la mort d'une bête.
        string effects = Script("Game", "Effects.cs");
        int death = effects.IndexOf("public void Death(Vector3 feet)", StringComparison.Ordinal);
        Assert.DoesNotContain("Pack(StyleVfx.Death", effects.Substring(death, effects.IndexOf('}', death) - death), StringComparison.Ordinal);
    }
}
