using EdS.Data.Json;
using EdS.Data.Scenarios;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Data.WorldBosses;
using EdS.Domain;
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
        // V3.23.13 : l'essai du 14 décembre 2026 est d'avant la cage de la garde, sur la ligne droite de la place du village au gué du moulin.
        return AdventureSession.Load(DataDirectory, WithoutGuardCageDirectory, Path.Combine(_folder, "partie.json"));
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
        Assert.Equal("0.69.0-provisoire", t.ContentVersion);   // textes de la V3.23.5
        Assert.True(t.Has("text.ui.worldboss.toward.far"));
    }

    // --- 2 et 3. La forme et les créatures ------------------------------------------------------------------------------------------

    /// <summary>
    /// Le défaut de la sauvegarde « pendant-solitaire » (1 PV sur 2 400, phase enragée, aucune participation) : la forme (équipe « meute »)
    /// se battait avec le gibier ; une créature n'en tue jamais une autre (le coup s'arrête à 1 PV) et la vie perdue blessait l'événement
    /// sans participation. Avant le correctif, un sanglier posé contre elle la faisait tomber à 780/2 400 en 4 min. Cas réel (relecture
    /// indépendante de la PR #377) : Gaspard et Cendre actifs ; la forme reste l'ennemie du héros et de son compagnon.
    /// </summary>
    [Fact]
    public void La_forme_ne_se_bat_pas_avec_un_sanglier_et_reste_l_ennemie_du_heros()
    {
        AdventureSession a = Village();
        Assert.Equal(new[] { "companion.gaspard", "companion.cendre" }, a.World.Companions.Active);
        a.SetCivilTime(SignsMs / 1000 + 170);
        int guard = 0;
        while (a.World.WorldBossForm("grand_solitaire") is not string f || !a.World.Zone.Engine.View(f).IsPresent)
        {
            Assert.True(++guard < 20 * 120, "forme engagée");
            StepToward(a, 3, -11);   // vers le gué du moulin
        }
        a.World.HeroStrikeForTest("grand_solitaire");   // V3.23.12 : les compagnons ne combattent qu'après le premier coup du héros
        CombatEngine engine = a.World.Zone.Engine;
        string form = a.World.WorldBossForm("grand_solitaire")!;
        string hero = a.World.CombatantId;
        CombatantView fv = engine.View(form);
        Assert.Equal("meute", fv.Team);   // l'équipe des données : la trêve n'y est pour rien, le moteur la tient à l'écart des bêtes
        var boar = (AssailantSetup)engine.Setup.Combatants.First(c => c.Id == "sanglier2");
        Assert.False(engine.Setup.AtTruce("meute", boar.Team));
        var at = GroundVector.FromRaw(fv.Position!.Value.X.Raw - 50_000, fv.Position.Value.Z.Raw);
        engine.Join(new AssailantSetup("sanglier_v3235", boar.Team, boar.Armor, boar.MagicResistance, null, boar.FirstAttackMs, boar.IntervalMs, boar.Attacks,
            boar.Initiative, boar.StatusResistance, boar.Triggers, boar.Health, new CombatantPlacement(at, Fixed.FromRaw(6_000), fv.Facing),
            checked(engine.CurrentTick * engine.TickMilliseconds), boar.Behavior));
        WorldBossEvent e = a.World.WorldBossNow("grand_solitaire")!;
        bool heroSide = false;
        for (int i = 0; i < 20 * 60 && e.IsFightable; i++)
        {
            a.Combat.SetMove(0, 0);
            a.Advance(0.05);
            if (a.World.WorldBossForm("grand_solitaire") is not string now || !engine.HasCombatant(now)) continue;
            Assert.DoesNotContain(engine.DealtLastTick, d => (d.Source == "sanglier_v3235" && d.Target == now) || (d.Source == now && d.Target == "sanglier_v3235"));
            CombatantView v = engine.View(now);
            if (v.IsPresent) Assert.NotEqual("sanglier_v3235", v.CurrentTarget);
            heroSide |= v.CurrentTarget == hero || v.CurrentTarget == "gaspard"
                || engine.DealtLastTick.Any(d => d.Target == now && (d.Source == hero || d.Source == "gaspard"));
        }
        Assert.True(heroSide, "la forme se bat avec le héros et son compagnon");
        // Revue Codex de la PR #377 : la forme entrée (et celle de chaque phase) garde les deux champs des données.
        foreach (AssailantSetup joined in engine.CompletedSetup().Combatants.OfType<AssailantSetup>().Where(c => c.Id.StartsWith("grand_solitaire", StringComparison.Ordinal)))
            Assert.Equal((50, true), (joined.CompanionDamagePercent, joined.Aloof));
        // Toute la vie perdue par l'événement l'a été sous les coups du héros et de son compagnon : comptée dans sa participation.
        long counted = e.Contributions.Where(c => c.Key == hero).Sum(c => c.Value);
        Assert.Equal(e.MaxHealth - e.Health, counted);
        Assert.True(counted > 0);
    }

    /// <summary>Décision de Damien du 14 décembre 2026 : les compagnons ne font que la moitié de leurs dégâts à un boss du monde (moteur 0.39.0).</summary>
    [Fact]
    public void Un_compagnon_ne_fait_que_la_moitie_de_ses_degats_a_une_forme_du_boss()
    {
        CombatSetup baseSetup = ScenarioJsonReader.ReadFile(ScenarioPath("espace_compagnon"), ShippedData).Setup!;
        CombatSetup halved = With(baseSetup, c => c.Team == "meute" ? Copy(c, 50, aloof: true) : c);
        (string Target, long Amount) first = FirstHit(baseSetup, "nyx"), firstHalved = FirstHit(halved, "nyx");
        Assert.Equal(first.Target, firstHalved.Target);
        Assert.Equal(first.Amount / 2, firstHalved.Amount);
        Assert.True(first.Amount >= 2);
        // Les coups du personnage, eux, ne changent pas ; « à l'écart des bêtes » ne touche ni le héros ni son compagnon.
        Assert.Equal(FirstHit(baseSetup, "bastion"), FirstHit(halved, "bastion"));
        // Journal au format 33 : les deux champs sont écrits (hors des valeurs par défaut) et le rejeu est identique, octet par octet.
        var log = new MemoryCombatLog();
        CombatEngine.Run(halved, log);
        Assert.Contains("\"companionDamagePercent\":50", log.Lines[0]);
        Assert.Contains("\"aloof\":true", log.Lines[0]);
        Assert.Contains("\"formatVersion\":33", log.Lines[0]);
        Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(log.Lines, ShippedData).Status);
        // Validation : pourcentage dans [0, 100], jamais un compagnon à l'écart des bêtes.
        Assert.Contains(With(baseSetup, c => c.Team == "meute" ? Copy(c, 101, aloof: false) : c).Validate(), v => v.Fields.Any(f => f.EndsWith(".companionDamagePercent", StringComparison.Ordinal)));
        Assert.Contains(With(baseSetup, c => c.Companion != null ? Copy(c, 100, aloof: true) : c).Validate(), v => v.Fields.Any(f => f.EndsWith(".aloof", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Revue Codex de la PR #377 (P2) : les copies d'un assaillant de modèle (montée de niveau d'une zone, réapparition, créatures d'événement,
    /// arène, pièges, passage de secteur, formes des chefs) gardaient tout sauf <c>companionDamagePercent</c> et <c>aloof</c>. Une seule copie,
    /// <see cref="AssailantSetup.Copy"/>, les reprend ; plus aucune construction à la main hors des lectures et des fabriques.
    /// </summary>
    [Fact]
    public void Les_copies_d_un_assaillant_gardent_aloof_et_la_part_des_compagnons()
    {
        CombatSetup setup = ScenarioJsonReader.ReadFile(ScenarioPath("zones/grand_solitaire"), ShippedData).Setup!;
        AssailantSetup form = setup.Combatants.OfType<AssailantSetup>().First();
        Assert.Equal((50, true), (form.CompanionDamagePercent, form.Aloof));
        // Montée de niveau d'une zone (ZoneScaling.Strengthen, aussi pour les formes des chefs).
        AssailantSetup strong = ZoneScaling.Strengthen(form, 150);
        Assert.Equal((50, true), (strong.CompanionDamagePercent, strong.Aloof));
        Assert.True(strong.Health > form.Health);
        // Réapparition, arrivée, passage : la copie.
        AssailantSetup copy = form.Copy("grand_solitaire_calme_v9", null, form.Attacks, 7, form.Placement, 0, form.Behavior, null, null);
        Assert.Equal((50, true, "grand_solitaire_calme_v9", 7L, form.Team), (copy.CompanionDamagePercent, copy.Aloof, copy.Id, copy.Health!.Value, copy.Team));
        // Structure : « new AssailantSetup( » seulement dans les lectures, les fabriques et la forme du boss du monde (aloof forcé).
        string[] allowed = { "CombatSetup.cs", "ScenarioValidator.cs", "CompanionModel.cs", "WorldSession.WorldBoss.cs", "SectorMeasures.cs" };
        string src = Path.Combine(Lot93UnityPackageTests.Root, "src");
        var offenders = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !allowed.Contains(Path.GetFileName(f)))
            .Where(f => File.ReadAllText(f).Contains("new AssailantSetup(", StringComparison.Ordinal)).Select(Path.GetFileName).ToList();
        Assert.Empty(offenders);
    }

    /// <summary>
    /// Revue Codex de la PR #377 (P1) : la meute se propage par une relation symétrique (<c>Allied</c>) : une créature de son équipe
    /// n'entraîne pas un assaillant à l'écart des bêtes (et ne lui apprend pas où est le héros), ni l'inverse. Témoin : sans « aloof », le
    /// loup lointain est bien entraîné par la meute.
    /// </summary>
    [Theory]
    [InlineData(false, false, true)]   // témoin : la meute entraîne le loup lointain
    [InlineData(false, true, false)]   // le lointain est à l'écart des bêtes : le proche (créature) ne l'entraîne pas
    [InlineData(true, false, false)]   // le proche est à l'écart des bêtes : il n'entraîne pas le lointain (créature)
    public void La_meute_ne_passe_jamais_entre_une_creature_et_un_assaillant_a_l_ecart(bool nearAloof, bool farAloof, bool farEngaged)
    {
        CombatSetup s = ScenarioJsonReader.ReadFile(ScenarioPath("espace_compagnon"), ShippedData).Setup!;
        AssailantSetup Placed(string id, double x, double z, bool aloof)
        {
            var a = (AssailantSetup)s.Combatants.First(c => c.Id == id);
            var b = a.Behavior!;
            var behavior = new AssailantBehavior(b.MaxRange, b.MinRange, b.AggroRange, b.Encircle, pack: true, b.Flee, b.Wander, b.Route);
            var place = new CombatantPlacement(new GroundVector(Fixed.FromRaw((long)(x * 10_000)), Fixed.FromRaw((long)(z * 10_000))), a.Placement!.Radius,
                a.Placement.Facing, a.Placement.Speed);
            return new AssailantSetup(a.Id, a.Team, a.Armor, a.MagicResistance, null, a.FirstAttackMs, a.IntervalMs, a.Attacks, a.Initiative, a.StatusResistance,
                a.Triggers, a.Health, place, a.ArrivalMs, behavior, a.Carried, null, AssailantSetup.FullCompanionDamage, aloof);
        }
        // Héros en (−4, 0), à l'arrêt ; le proche (1,5 ; 0) le voit (6 m d'engagement) ; le lointain (8 ; 3) ne voit que le proche (5,96 m entre les bords).
        var combatants = new List<CombatantSetup> { s.Combatants.First(c => c.Id == "bastion"), Placed("loup_a", 1.5, 0, nearAloof), Placed("loup_b", 8, 3, farAloof) };
        var setup = new CombatSetup(s.Seed, s.DurationMs, s.Stats, s.Damage, s.Progression, s.Combat, combatants, Array.Empty<CombatCommand>(), s.Data, s.Space, s.Zone, s.Truces);
        Assert.Empty(setup.Validate());
        var engine = new CombatEngine(setup, NullCombatLog.Instance);
        bool far = false;
        for (int i = 0; i < 40 && !engine.IsFinished; i++)
        {
            engine.Step();
            Assert.True(engine.View("loup_a").Engaged || i < 2, "le proche voit le héros");
            far |= engine.View("loup_b").Engaged;
        }
        Assert.Equal(farEngaged, far);
    }

    /// <summary>
    /// Revue Codex de la PR #377 (P2) : une cible imposée entre un assaillant à l'écart des bêtes et une créature d'une autre équipe est
    /// refusée à la validation (au champ <c>target</c>), dans les deux sens ; à la résolution, ils ne se touchent jamais (ni coup, ni dégât),
    /// alors que, sans « aloof », la créature d'une autre équipe la plus proche est attaquée.
    /// </summary>
    [Fact]
    public void Une_cible_imposee_entre_aloof_et_creature_est_refusee_et_rien_ne_passe_entre_eux()
    {
        CombatSetup s = ScenarioJsonReader.ReadFile(ScenarioPath("espace_compagnon"), ShippedData).Setup!;
        AssailantSetup Wolf(string id, string team, string? target, bool aloof, double x, double z)
        {
            var a = (AssailantSetup)s.Combatants.First(c => c.Id == id);
            var place = new CombatantPlacement(new GroundVector(Fixed.FromRaw((long)(x * 10_000)), Fixed.FromRaw((long)(z * 10_000))), a.Placement!.Radius,
                a.Placement.Facing, a.Placement.Speed);
            return new AssailantSetup(a.Id, team, a.Armor, a.MagicResistance, target, a.FirstAttackMs, a.IntervalMs, a.Attacks, a.Initiative, a.StatusResistance,
                a.Triggers, a.Health, place, a.ArrivalMs, a.Behavior, a.Carried, null, AssailantSetup.FullCompanionDamage, aloof);
        }
        CombatSetup Build(params AssailantSetup[] wolves) => new(s.Seed, s.DurationMs, s.Stats, s.Damage, s.Progression, s.Combat,
            new CombatantSetup[] { s.Combatants.First(c => c.Id == "bastion") }.Concat(wolves), Array.Empty<CombatCommand>(), s.Data, s.Space, s.Zone, s.Truces);
        // Validation : dans les deux sens, au chemin de la cible.
        IReadOnlyList<RuleViolation> v1 = Build(Wolf("loup_a", "meute", "loup_b", true, 2, 0.5), Wolf("loup_b", "gibier", null, false, 3, -1.5)).Validate();
        Assert.Contains(v1, v => v.Fields.Contains("combatants[1].target") && v.Message.Contains("à l'écart des bêtes", StringComparison.Ordinal));
        IReadOnlyList<RuleViolation> v2 = Build(Wolf("loup_a", "meute", null, true, 2, 0.5), Wolf("loup_b", "gibier", "loup_a", false, 3, -1.5)).Validate();
        Assert.Contains(v2, v => v.Fields.Contains("combatants[2].target") && v.Message.Contains("à l'écart des bêtes", StringComparison.Ordinal));
        // Témoin : sans « aloof », les deux loups d'équipes ennemies, côte à côte, se battent.
        Assert.True(Hits(Build(Wolf("loup_a", "meute", null, false, 6, 0), Wolf("loup_b", "gibier", null, false, 7.5, 0))) > 0);
        // À l'écart des bêtes : aucun coup ni dégât entre eux, quel que soit celui qui l'est ; le héros reste leur ennemi.
        Assert.Equal(0, Hits(Build(Wolf("loup_a", "meute", null, true, 6, 0), Wolf("loup_b", "gibier", null, false, 7.5, 0))));
        Assert.Equal(0, Hits(Build(Wolf("loup_a", "meute", null, false, 6, 0), Wolf("loup_b", "gibier", null, true, 7.5, 0))));
    }

    /// <summary>Coups (et dégâts) échangés entre loup_a et loup_b pendant le combat ; le héros, lui, doit être visé.</summary>
    private static int Hits(CombatSetup setup)
    {
        var engine = new CombatEngine(setup, NullCombatLog.Instance);
        int hits = 0;
        bool hero = false;
        for (int i = 0; i < 400 && !engine.IsFinished; i++)
        {
            engine.Step();
            hits += engine.DealtLastTick.Count(d => (d.Source == "loup_a" && d.Target == "loup_b") || (d.Source == "loup_b" && d.Target == "loup_a"));
            hero |= engine.View("loup_a").CurrentTarget == "bastion" || engine.View("loup_b").CurrentTarget == "bastion";
        }
        Assert.True(hero || hits > 0);
        return hits;
    }

    private static (string Target, long Amount) FirstHit(CombatSetup setup, string source)
    {
        var engine = new CombatEngine(setup, NullCombatLog.Instance);
        for (int i = 0; i < 2000 && !engine.IsFinished; i++)
        {
            engine.Step();
            foreach (DealtDamage d in engine.DealtLastTick)
                if (d.Source == source && d.Amount > 0) return (d.Target, d.Amount);
        }
        throw new InvalidOperationException("aucun coup de " + source);
    }

    private static CombatSetup With(CombatSetup s, Func<AssailantSetup, AssailantSetup> change) =>
        new(s.Seed, s.DurationMs, s.Stats, s.Damage, s.Progression, s.Combat, s.Combatants.Select(c => c is AssailantSetup a ? change(a) : c), s.Commands, s.Data,
            s.Space, s.Zone, s.Truces);

    private static AssailantSetup Copy(AssailantSetup a, int percent, bool aloof) =>
        new(a.Id, a.Team, a.Armor, a.MagicResistance, a.Target, a.FirstAttackMs, a.IntervalMs, a.Attacks, a.Initiative, a.StatusResistance, a.Triggers, a.Health,
            a.Placement, a.ArrivalMs, a.Behavior, a.Carried, a.Companion, percent, aloof);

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
