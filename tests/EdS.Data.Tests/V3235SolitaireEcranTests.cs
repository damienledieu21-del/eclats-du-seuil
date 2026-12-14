using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.WorldBosses;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.5 (essai en jeu du 14 décembre 2026, 16 h 22 à 16 h 32, build de la branche v3.23.3-cendre, sauvegarde d'essai « vallons-village » :
/// Bastion niveau 25, Gaspard et Cendre actifs) : aucun avis visible pendant les signes du Grand Solitaire ; près du gué du moulin, des
/// annonces au sol sans le corps du boss près du héros ; une sauvegarde en plein combat à 1 PV sur 2 400, phase enragée, sans participation ;
/// à la pêche, l'invite « attends que le bouchon plonge » restée une minute. Sauvegardes du jeu copiées dans <c>Fixtures/v3.23.5</c>.
/// </summary>
[Trait("Category", "World")]
public sealed class V3235SolitaireEcranTests : IDisposable
{
    /// <summary>Début des signes de l'occurrence vue en jeu (lundi 14 décembre 2026, 16 h 21 min 59 s, heure de Paris).</summary>
    private const long SignsMs = 1797261719000;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3235_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession Load(string dir, string file)
    {
        Directory.CreateDirectory(_folder);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", dir, file), Path.Combine(_folder, "partie.json"), true);
        return AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
    }

    private AdventureSession Village() => Load("v3.23.3", "vallons-village.json");

    private static TextCatalog Texts => StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;

    /// <summary>Un pas de 50 ms vers (<paramref name="x"/>, <paramref name="z"/>) (arrêt à moins de 1 m).</summary>
    private static void StepToward(AdventureSession a, double x, double z)
    {
        if (a.World.Zone.Engine.View(a.World.CombatantId).Position is GroundVector p)
        {
            double dx = x - p.X.Raw / 10000.0, dz = z - p.Z.Raw / 10000.0;
            if (dx * dx + dz * dz > 1) a.Combat.SetMove(dx, dz);
            else a.Combat.SetMove(0, 0);
        }
        a.Advance(0.05);
    }

    // --- 1. Les signes -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_signe_est_dit_avec_sa_direction_et_la_ligne_d_etat_les_montre()
    {
        AdventureSession a = Village();
        a.SetCivilTime(SignsMs / 1000 - 5);
        var said = new List<string>();
        string? statusAt30s = null;
        int announcedBefore = a.WorldBossAnnounced;
        for (int i = 0; i < 20 * 200; i++)
        {
            a.Advance(0.05);
            said.AddRange(a.DrainMessages());
            if (i == 20 * 35) statusAt30s = a.WorldBossStatus;
        }
        // Héros place du village (−18, −12), pré des Loups (−10, 30) : au nord.
        int ground = said.FindIndex(m => m == "La terre tremble au nord : le Grand Solitaire s'éveille. Il sera là dans 3 min.");
        int sky = said.FindIndex(m => m == "Le ciel se refroidit au nord : le Grand Solitaire approche. Encore 2 min.");
        int animals = said.FindIndex(m => m == "Les bêtes quittent la route au nord : le Grand Solitaire arrive !");
        int appeared = said.FindIndex(m => m.StartsWith("Le Grand Solitaire est sorti du Seuil.", StringComparison.Ordinal));
        Assert.True(ground >= 0 && sky > ground && animals > sky && appeared > animals, string.Join(" | ", said));
        // Avant, la ligne d'état restait vide pendant les trois minutes de signes.
        Assert.Equal("Grand Solitaire : la terre tremble au nord, là dans 3 min", statusAt30s);
        // Les grands avis (écrits en grand au-dessus du personnage dans Unity) : trois signes et l'apparition.
        Assert.Equal(announcedBefore + 4, a.WorldBossAnnounced);
        Assert.StartsWith("Le Grand Solitaire est sorti du Seuil.", a.LastWorldBossAnnounce, StringComparison.Ordinal);
    }

    [Fact]
    public void Directions_et_textes_des_signes()
    {
        Assert.Equal("near", AdventureSession.TowardKey(10, 10));
        Assert.Equal("north", AdventureSession.TowardKey(8, 42));
        Assert.Equal("east", AdventureSession.TowardKey(100, 0));
        Assert.Equal("southwest", AdventureSession.TowardKey(-60, -60));
        Assert.Equal("west", AdventureSession.TowardKey(-100, 1));
        TextCatalog t = Texts;
        foreach (string k in new[] { "near", "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" })
            Assert.True(t.Has("text.ui.worldboss.toward." + k), k);
        foreach (string k in new[] { "ground", "sky", "animals" })
        {
            Assert.True(t.Has("text.ui.worldboss.sign." + k), k);
            Assert.True(t.Has("text.ui.worldboss.sign_name." + k), k);
        }
        Assert.Equal(new[] { "ground", "sky", "animals", "" },
            new[] { WorldBossSign.Ground, WorldBossSign.Sky, WorldBossSign.Animals, WorldBossSign.None }.Select(WorldSession.SignKey));
        Assert.Equal("0.59.0-provisoire", t.ContentVersion);
    }

    // --- 2 et 3. La forme et les créatures ------------------------------------------------------------------------------------------

    [Fact]
    public void Dans_les_vallons_la_forme_prend_une_equipe_en_treve_avec_toutes_les_creatures()
    {
        AdventureSession a = Village();
        CombatSetup setup = a.World.Zone.Engine.Setup;
        string hero = a.World.Zone.Engine.PresenceOf(a.World.CombatantId).Team;
        IEnumerable<string> teams = setup.Combatants.Select(c => c.Team);
        // « meute » (celle des données) se bat avec le gibier : la forme prend les échos, en trêve avec la meute, les bandits et le gibier.
        Assert.False(setup.AtTruce("meute", "gibier"));
        Assert.Equal("echos", WorldSession.FormTeam(setup, teams, "meute", hero));
        // Une équipe des données déjà en trêve avec tout le monde est gardée ; sans trêve possible, celle des données, comme avant.
        Assert.Equal("bandits", WorldSession.FormTeam(setup, teams, "bandits", hero));
        Assert.Equal("meute", WorldSession.FormTeam(setup, new[] { "meute", "cristaux" }, "meute", hero));
        // Jamais l'équipe du personnage.
        Assert.NotEqual(hero, WorldSession.FormTeam(setup, teams, hero, hero));
    }

    /// <summary>
    /// Le défaut de la sauvegarde « pendant-solitaire » (1 PV sur 2 400, phase enragée, aucune participation) : la forme (équipe « meute »)
    /// se battait avec le gibier ; une créature n'en tue jamais une autre (le coup s'arrête à 1 PV, moteur, relecture de la PR #104), et la
    /// vie perdue blessait l'événement sans participation (<see cref="WorldBossEvent.Wound"/>). Ici, un sanglier posé contre la forme.
    /// </summary>
    [Fact]
    public void La_forme_ne_se_bat_pas_avec_un_sanglier_et_l_evenement_garde_sa_vie()
    {
        AdventureSession a = Village();
        a.World.SetCompanionsForTest(new SavedCompanions(2, a.World.Companions.Recruited, Array.Empty<string>()));   // ni Gaspard ni Cendre
        a.SetCivilTime(SignsMs / 1000 + 170);
        int guard = 0;
        while (a.World.WorldBossForm("grand_solitaire") is not string f || !a.World.Zone.Engine.View(f).IsPresent)
        {
            Assert.True(++guard < 20 * 120, "forme engagée");
            StepToward(a, 3, -11);   // vers le gué du moulin
        }
        CombatEngine engine = a.World.Zone.Engine;
        string form = a.World.WorldBossForm("grand_solitaire")!;
        Assert.Equal("echos", engine.View(form).Team);
        CombatantView fv = engine.View(form);
        var boar = (AssailantSetup)engine.Setup.Combatants.First(c => c.Id == "sanglier2");
        var at = GroundVector.FromRaw(fv.Position!.Value.X.Raw - 50_000, fv.Position.Value.Z.Raw);
        engine.Join(new AssailantSetup("sanglier_v3235", boar.Team, boar.Armor, boar.MagicResistance, null, boar.FirstAttackMs, boar.IntervalMs, boar.Attacks,
            boar.Initiative, boar.StatusResistance, boar.Triggers, boar.Health, new CombatantPlacement(at, Fixed.FromRaw(6_000), fv.Facing),
            checked(engine.CurrentTick * engine.TickMilliseconds), boar.Behavior));
        WorldBossEvent e = a.World.WorldBossNow("grand_solitaire")!;
        for (int i = 0; i < 20 * 30; i++)
        {
            a.Combat.SetMove(0, 0);
            a.Advance(0.05);
            Assert.DoesNotContain(engine.DealtLastTick, d => (d.Source == "sanglier_v3235" && d.Target == form) || (d.Source == form && d.Target == "sanglier_v3235"));
            if (engine.View(form).IsPresent) Assert.NotEqual("sanglier_v3235", engine.View(form).CurrentTarget);
        }
        Assert.Equal(e.MaxHealth, e.Health);
        Assert.Empty(e.Contributions);
    }

    [Fact]
    public void La_sauvegarde_en_plein_combat_est_relue_telle_quelle()
    {
        AdventureSession a = Load("v3.23.5", "pendant-solitaire.json");
        SavedWorldBossOccurrence o = Assert.Single(a.World.Character.WorldBosses.Occurrences);
        Assert.Equal((1L, 2400L, 2, 0), (o.Health, o.MaxHealth, o.Plate, o.Contributions.Count));
        // Un état atteignable sous les règles d'avant (vie perdue sous les coups des bêtes) : reprise telle quelle, sans participation.
        Assert.Null(WorldBossSaves.Problem(a.World.WorldBosses!.Bosses[0], o));
        WorldBossEvent e = a.World.WorldBossNow("grand_solitaire")!;
        Assert.Equal((WorldBossStage.Roaming, 1L, 2), (e.Stage, e.Health, e.PlatePhase));
    }

    [Fact]
    public void Les_formes_du_grand_solitaire_sont_l_aurochs_partout_et_restent_visibles()
    {
        foreach (string id in new[] { "grand_solitaire_calme", "grand_solitaire_blesse", "grand_solitaire_enrage_v2" })
        {
            Assert.Equal(StyleSlot.Aurochs, StyleRules.ForCombatant(id, false));
            Assert.Equal(3.4, StyleRules.BeastHeight(id));
            Assert.True(StyleRules.AlwaysShown(id));
        }
        Assert.False(StyleRules.AlwaysShown("loup1"));
        Assert.Equal(StyleSlot.Wolf, StyleRules.ForCombatant("cendre_v2", false));
        string Unity(string f) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", f));
        Assert.Contains("AurochsModel.Dress(body)", Unity("SectorCrowdView.cs"));
        Assert.Contains("!StyleRules.AlwaysShown(v.Id)", Unity("ArenaView.cs"));
        string game = Unity("EdsGame.cs");
        Assert.Contains("a.WorldBossAnnounced > _shownBossAnnounces", game);
        Assert.Contains("a.BitesAnnounced > _shownBites", game);
    }

    // --- 4. La pêche ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Apres_la_touche_manquee_l_invite_dit_que_le_poisson_a_file()
    {
        AdventureSession a = Village();
        for (int i = 0; i < 20 * 30 && a.FishingSpotInReach?.Id != "gue_du_moulin"; i++) StepToward(a, 3, -11);
        a.Combat.SetMove(0, 0);
        Assert.True(a.CastLine(a.FishingSpotInReach!));
        a.DrainMessages();
        Assert.Equal("F : ramener la ligne (attends que le bouchon plonge)", a.FishingHint);
        int bites = a.BitesAnnounced;
        while (!a.World.IsBiting) a.Advance(0.05);
        Assert.Equal("F : ferrer !", a.FishingHint);
        Assert.Equal(bites + 1, a.BitesAnnounced);
        while (a.World.IsBiting) a.Advance(0.05);
        a.Advance(0.05);
        Assert.True(a.World.BitePassed);
        // Avant : « attends que le bouchon plonge » jusqu'à F, puis seulement « Trop tard ».
        Assert.Equal("F : ramener la ligne (le poisson a filé)", a.FishingHint);
        for (int i = 0; i < 40; i++) a.Advance(0.05);
        Assert.Equal(1, a.DrainMessages().Count(m => m == "Le poisson a filé avec l'appât. Ramène ta ligne (F), puis relance."));
        Assert.True(a.StrikeLine() == false);
        Assert.Contains("Trop tard : le poisson a filé avec l'appât.", a.DrainMessages());
        Assert.Null(a.World.CastSpot);
    }
}
