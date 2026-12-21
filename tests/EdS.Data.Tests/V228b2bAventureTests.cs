using System.Text.Json.Nodes;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Stats;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;
using static EdS.Data.Tests.V228b2PassageTests;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.28b (2b) (PLAN_GRANDE_CARTE.md § 7) : l'aventure (<see cref="AdventureSession"/>) et le pont temps réel
/// (<see cref="RealtimeCombat"/>) suivent le personnage à chaque passage de secteur (moteur et identité du moment), et une session
/// terminée est renouvelée sans coupure sous la partie solo (zone sans chef ni événement du monde).
/// Zones d'essai : celle du V2.28b (2a) (512 × 256 m, deux secteurs) et des Vallons agrandis vers l'est (deux secteurs, sans chef ni événement).
/// </summary>
[Trait("Category", "Sector")]
public class V228b2bAventureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v228b2b_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie", "sauvegarde.json");

    /// <summary>Pont temps réel sur la partie, branché comme celui de l'aventure.</summary>
    private static RealtimeCombat Bridge(WorldSession w) =>
        new(w.Zone.Setup, w.Zone.Engine, w.CombatantId, () => w.Step(), Fixed.FromInt(20),
            () => new CombatBinding(w.Zone.Setup, w.Zone.Engine, w.CombatantId), () => w.RenewsSessions);

    private static ZoneDefinition Short(long durationMs = 2_000) => Essai(scenario: s => s["data"]!["durationMs"] = durationMs);

    private static double X(RealtimeCombat c) => c.Player().View.Position!.Value.X.Raw / 1e4;

    // --- Pont temps réel ------------------------------------------------------------------------------------------------

    [Fact]
    public void Pont_temps_reel_suit_le_personnage_d_un_secteur_a_l_autre()
    {
        WorldSession w = Open(TwoSectors.Value);
        RealtimeCombat c = Bridge(w);
        c.SetMove(1, 0);   // vers l'est ; la marche est emportée d'une session à l'autre
        for (int i = 0; i < 4000 && w.Passages == 0; i++) c.StepOnce();
        Assert.Equal(1, w.Passages);
        Assert.Equal((w.CombatantId, 1), (c.PlayerId, c.Rebinds));
        Assert.Equal(w.Zone.Engine.CurrentTick, c.Tick);   // le temps du pont est celui du moteur d'arrivée
        c.StepOnce();   // arrivée au tick qui suit le passage
        PlayerState me = c.Player();
        Assert.Equal(w.CombatantId, me.View.Id);
        Assert.True(me.View.IsPresent);
        Assert.Contains(c.Others(), o => o.Id == "loup_est");
        Assert.DoesNotContain(c.Others(), o => o.Id == "loup_ouest");
        double x = X(c);
        for (int i = 0; i < 40; i++) c.StepOnce();
        Assert.True(X(c) > x + 5, "la marche continue de l'autre côté");
        // Près du loup de l'est, il devient la cible (cible choisie dans le moteur d'arrivée). V3.00 (défaut 21 de l'essai du 3 décembre
        // 2026) : une bête calme n'est choisie d'elle-même qu'à 10 m au plus (TargetKeeper.QuietRangeMeters) : à 15 m, pas encore.
        c.SetMove(0, 0);
        for (int i = 0; i < 4000 && X(c) < 385; i++)
        {
            GroundVector p = c.Player().View.Position!.Value;
            c.SetMove(390 - p.X.Raw / 1e4, 128 - p.Z.Raw / 1e4);
            c.StepOnce();
        }
        if (!w.Zone.Engine.View("loup_est").Engaged) Assert.Null(c.TargetId);
        for (int i = 0; i < 4000 && X(c) < 391; i++)
        {
            GroundVector p = c.Player().View.Position!.Value;
            c.SetMove(395 - p.X.Raw / 1e4, 128 - p.Z.Raw / 1e4);
            c.StepOnce();
        }
        c.SetMove(0, 0);
        c.StepOnce();
        Assert.Equal("loup_est", c.TargetId);
        // Retour à l'ouest : l'identité y a déjà servi, le pont suit bastion_p1.
        for (int i = 0; i < 6000 && w.Passages < 2; i++)
        {
            c.SetMove(-1, 0);
            c.StepOnce();
        }
        Assert.Equal(2, w.Passages);
        Assert.Equal(("bastion_p1", 2), (c.PlayerId, c.Rebinds));
        Assert.Contains(c.Others(), o => o.Id == "loup_ouest");
        Assert.False(c.IsFinished);
    }

    [Fact]
    public void Retours_du_dernier_tick_de_l_ancien_moteur_releves_avant_le_rebranchement()
    {
        // Ordre au passage : relever (retours du dernier tick de l'ancien moteur), propager, puis remplacer. Le rebranchement a lieu au tick
        // même où un coup porté au mannequin donne ses premiers retours : ils ne sont pas perdus, et rien n'est compté deux fois ensuite.
        TrainingSession training = TrainingSession.Load(DataDirectory, MannequinPath);
        CombatSetup setup = training.Setup;
        var plain = new RealtimeCombat(setup, training.PlayerId);
        long first = -1;
        IReadOnlyList<CombatFeedback> expected = Array.Empty<CombatFeedback>();
        for (int i = 0; i < 400 && first < 0; i++)
        {
            plain.UseSlot(0);
            plain.StepOnce();
            IReadOnlyList<CombatFeedback> got = plain.DrainFeedback();
            if (got.Any(f => f.Kind != FeedbackKind.Unavailable && f.Kind != FeedbackKind.Rejected))
            {
                first = plain.Tick;
                expected = got;
            }
        }
        Assert.True(first > 0, "aucun retour du coup porté");

        var a = new CombatEngine(setup, NullCombatLog.Instance);
        var b = new CombatEngine(setup, NullCombatLog.Instance);
        CombatEngine current = a;
        var c = new RealtimeCombat(setup, a, training.PlayerId, () =>
            {
                current.Step();
                if (ReferenceEquals(current, a) && a.CurrentTick == first) current = b;
            }, null, () => new CombatBinding(setup, current, training.PlayerId), null);
        IReadOnlyList<CombatFeedback> atSwitch = Array.Empty<CombatFeedback>();
        for (int i = 0; i < 400 && c.Rebinds == 0; i++)
        {
            if (c.Rebinds == 0) c.UseSlot(0);
            c.StepOnce();
            atSwitch = c.DrainFeedback();
        }
        Assert.Equal(1, c.Rebinds);
        Assert.Equal(0, c.Tick);   // le moteur d'arrivée (neuf)
        Assert.Equal(expected.Select(f => (f.Kind, f.CombatantId, f.Amount)), atSwitch.Select(f => (f.Kind, f.CombatantId, f.Amount)));
        c.StepOnce();
        Assert.DoesNotContain(c.DrainFeedback(), f => f.Kind != FeedbackKind.Unavailable && f.Kind != FeedbackKind.Rejected);
    }

    [Fact]
    public void Session_terminee_renouvelee_sans_coupure_sous_le_pont()
    {
        ZoneDefinition zone = Short();
        WorldSession w = Open(zone);
        Assert.True(w.RenewsSessions);
        RealtimeCombat c = Bridge(w);
        long health = c.Player().View.Health!.Value;
        long start = w.Zone.WorldTick;
        Zone firstSession = w.Zone;
        for (int i = 0; i < 100; i++)
        {
            c.StepOnce();
            Assert.False(c.IsFinished);
        }
        // 40 ticks par session : deux renouvellements, sans tick perdu (horloge du monde continue), sans passage.
        Assert.Equal(2, w.Renewals);
        Assert.Equal((0, 2), (w.Passages, c.Rebinds));
        Assert.NotSame(firstSession, w.Zone);
        Assert.Equal(start + 100, w.Zone.WorldTick);
        Assert.Equal(w.Zone.Engine.CurrentTick, c.Tick);
        Assert.Equal(w.CombatantId, c.PlayerId);
        Assert.True(c.Player().View.IsPresent);
        Assert.Equal(health, c.Player().View.Health);
        Assert.Contains(c.Others(), o => o.Id == "loup_ouest");
        // La sauvegarde après un renouvellement se relit et reprend au même tick du monde.
        WorldSave save = w.Save();
        Assert.Equal(w.Zone.WorldTick, save.WorldTick);
        WorldSession again = Open(zone, save);
        Assert.Equal("s00_00", again.Sector);
    }

    [Fact]
    public void Vallons_avec_evenements_du_monde_session_renouvelee_sans_coupure()
    {
        // Sous-lot V2.28b (2c) : les événements du monde sont liés au secteur de leur lieu ; les Vallons livrés (chefs, événements)
        // renouvellent désormais une session terminée sans coupure (avant : reprise au dernier point sûr).
        ZoneDefinition zone = Zone(scenario: s => s["data"]!["durationMs"] = 2_000);
        WorldSession w = Play(zone, Hero());
        Assert.True(w.OnSectors);
        Assert.True(w.RenewsSessions);
        RealtimeCombat c = Bridge(w);
        for (int i = 0; i < 100; i++)
        {
            c.StepOnce();
            Assert.False(c.IsFinished);
        }
        Assert.True(w.Renewals >= 2);
        Assert.Equal(w.Renewals, c.Rebinds);
    }

    [Fact]
    public void Sans_combattant_le_pont_ne_leve_pas()
    {
        // Reprise d'un passage, refus pour de bon, et reprise pendant un renouvellement : à chaque tick, le pont avance et se lit sans lever.
        foreach (string mode in new[] { "reprise", "refus", "renouvellement" })
        {
            WorldSession w = Open(mode == "renouvellement" ? Short() : TwoSectors.Value);
            RealtimeCombat c = Bridge(w);
            SectorWorld host = w.Host!;
            for (int i = 0; i < 30; i++) c.StepOnce();
            if (mode == "refus") host.RefuseForTest("bastion", "essai");
            else host.ResumeForTest("bastion");
            long tick = host.WorldTick;
            for (int i = 0; i < 40; i++)
            {
                c.SetMove(1, 0);
                c.SetGuard(i % 2 == 0);
                c.UseSlot(0);
                c.NextTarget();
                c.StepOnce();
                _ = c.Player();
                _ = c.Others();
                _ = c.Announced();
                _ = c.DrainFeedback();
            }
            Assert.Equal(tick + 40, host.WorldTick);
            if (mode == "refus")
            {
                Assert.Equal("essai", w.SectorRefusal);
                Assert.False(host.IsFollowed("bastion"));
                continue;
            }
            Assert.Null(w.SectorRefusal);
            Assert.True(host.IsFollowed("bastion"));
            Assert.Equal(w.CombatantId, c.PlayerId);
            Assert.True(c.Player().View.IsPresent);
            if (mode == "renouvellement") Assert.Equal(1, w.Renewals);
        }
    }

    /// <summary>Remplit le registre de la partie pour qu'il reste <paramref name="spare"/> clés sous la borne du tick qui vient.</summary>
    private static void FillTo(WorldSession w, int spare)
    {
        SectorWorld host = w.Host!;
        long room = SaveValidator.MaxConsumed - host.NextTickRegistryNeed;
        for (int i = 0; i < room - spare; i++) Assert.True(w.Zone.Consume($"zone.essai/test/plein{i:D4}"));
        Assert.Equal(spare, SaveValidator.MaxConsumed - host.NextTickRegistryNeed);
    }

    private static WorldSession NearlyFull(ZoneDefinition zone)
    {
        var keys = Enumerable.Range(0, SaveValidator.MaxConsumed - 500).Select(i => $"zone.essai/test/k{i:D6}").Append(PlayerCharacters.PlacesKey);
        return new WorldSession(new WorldSave(zone.Id, 0, 0, keys, Hero()), zone, ShippedData, Progression, ItemsCatalog);
    }

    [Fact]
    public void Renouvellement_au_plafond_du_registre_reprise_comme_avant_sans_exception()
    {
        // Atomicité : accepté juste à la borne (la session est renouvelée). Une clé de trop : relecture indépendante de la PR #158, le
        // renouvellement n'est pas tenté (il serait refusé à chaque tick, par une exception) : la session terminée mène à la reprise au
        // dernier point sûr, comme avant ; aucun tick n'avance, rien ne change, rien ne lève.
        foreach (int spare in new[] { 0, -1 })
        {
            WorldSession w = NearlyFull(Short());
            RealtimeCombat c = Bridge(w);
            while (!w.Zone.IsOver) c.StepOnce();
            FillTo(w, spare);
            Zone before = w.Zone;
            long tick = w.Host!.WorldTick, bridgeTick = c.Tick;
            if (spare == 0)
            {
                Assert.True(w.RenewsSessions);
                c.StepOnce();
                Assert.Equal((1, 1), (w.Renewals, c.Rebinds));
                continue;
            }
            Assert.False(w.RenewsSessions);
            Assert.True(c.IsFinished);
            for (int i = 0; i < 5; i++)
            {
                c.StepOnce();
                Assert.Equal(0, c.Advance(0.25));
            }
            Assert.Same(before, w.Zone);
            Assert.Equal((tick, bridgeTick, 0, 0), (w.Host!.WorldTick, c.Tick, w.Renewals, c.Rebinds));
        }
    }

    [Fact]
    public void Renouvellement_au_plafond_avec_deux_secteurs_ouverts_l_un_seul_renouvele()
    {
        // La borne compte tous les secteurs ouverts : celui du personnage se renouvelle, l'autre (ouvert plus tard) continue sa session.
        foreach (int spare in new[] { 0, -1 })
        {
            WorldSession w = NearlyFull(Short());
            RealtimeCombat c = Bridge(w);
            for (int i = 0; i < 4000 && w.Host!.OpenSectors.Count < 2; i++)
            {
                c.SetMove(1, 0);
                c.StepOnce();
            }
            c.SetMove(0, 0);
            Assert.Equal(2, w.Host!.OpenSectors.Count);
            Assert.Equal("s00_00", w.Sector);
            Zone east = w.Host.SectorZone("s01_00")!;
            for (int i = 0; i < 100 && !w.Zone.IsOver; i++) c.StepOnce();
            Assert.True(w.Zone.IsOver);
            Assert.False(east.IsOver);
            int renewals = w.Renewals;
            FillTo(w, spare);
            Zone before = w.Zone;
            if (spare == 0)
            {
                c.StepOnce();
                Assert.Equal(renewals + 1, w.Renewals);
                Assert.NotSame(before, w.Zone);
                Assert.Same(east, w.Host.SectorZone("s01_00"));
                continue;
            }
            Assert.True(c.IsFinished);
            for (int i = 0; i < 5; i++) c.StepOnce();
            Assert.Same(before, w.Zone);
            Assert.Equal(renewals, w.Renewals);
        }
    }

    [Fact]
    public void Mort_pendant_un_renouvellement_la_partie_ne_suit_pas_et_ne_leve_pas()
    {
        // Un loup qui tue d'un coup, à côté de l'entrée : la défaite termine la session ; l'hôte la renouvelle sans le personnage (mort, il
        // garde sa dernière vue) ; le pont avance sans lever, la partie reste vaincue (reprise par l'aventure) et se sauvegarde.
        ZoneDefinition zone = Essai(scenario: s =>
        {
            s["data"]!["durationMs"] = 2_000;
            JsonObject wolf = s["data"]!["combatants"]!.AsArray().Single(x => (string)x!["id"]! == "loup_ouest")!.AsObject();
            wolf["position"] = new JsonArray(66, 128);
            foreach (JsonNode? attack in wolf["attacks"]!.AsArray()) attack!["rawDamage"] = 100_000;
        });
        WorldSession w = Open(zone);
        RealtimeCombat c = Bridge(w);
        for (int i = 0; i < 400 && !w.IsDefeated; i++) c.StepOnce();
        Assert.True(w.IsDefeated);
        for (int i = 0; i < 100; i++)
        {
            c.StepOnce();
            _ = c.Player();
            _ = c.Others();
        }
        Assert.Equal((0, 0), (w.Renewals, c.Rebinds));
        Assert.True(c.Player().View.IsDead);
        Assert.True(w.Host!.WorldTick > 100);
        w.Save();
    }

    [Fact]
    public void Demandes_ponctuelles_gardees_pour_le_premier_tick_de_l_arrivant()
    {
        // Relecture indépendante de la PR #158 : au tick où le combattant d'arrivée n'est pas encore là, une parade demandée n'est plus
        // perdue sans retour : elle part au premier tick où il est présent.
        WorldSession w = Open(TwoSectors.Value);
        RealtimeCombat c = Bridge(w);
        c.SetMove(1, 0);
        for (int i = 0; i < 4000 && c.Rebinds == 0; i++) c.StepOnce();
        Assert.Equal(1, c.Rebinds);
        Assert.False(c.Player().View.IsPresent);
        c.Parry();
        c.StepOnce();   // arrivée : il n'est pas encore là quand les commandes partent
        Assert.True(c.Player().View.IsPresent);
        for (int i = 0; i < 40; i++) c.StepOnce();
        CombatantView me = w.Zone.Engine.View(w.CombatantId);
        Assert.True(me.Counters.FailedParries + me.Counters.PerfectParries > 0,
            $"la parade demandée à l'arrivée n'a pas été faite ({me.ParryRecoveryUntilTick}, {me.Counters.CommandsRejected}, {string.Join(";", c.DrainFeedback().Select(f => f.Kind + " " + f.Detail))})");
    }

    [Fact]
    public void Premier_tick_du_combattant_d_arrivee_rendu_dans_les_retours()
    {
        // Relecture indépendante de la PR #158 : le combattant d'arrivée est nouveau ; ce qu'il a fait ou reçu avant le rebranchement (son
        // premier tick, après un renouvellement) est rendu, pas effacé par la nouvelle référence des compteurs.
        TrainingSession training = TrainingSession.Load(DataDirectory, MannequinPath);
        CombatSetup setup = training.Setup;
        var b = new CombatEngine(setup, NullCombatLog.Instance);
        b.Submit(new CombatCommand(0, training.PlayerId, CombatAction.Parry));
        for (int i = 0; i < 40; i++) b.Step();
        CombatantCounters before = b.View(training.PlayerId).Counters;
        Assert.True(before.FailedParries + before.PerfectParries > 0, "essai : la parade du moteur d'arrivée n'a rien compté");
        var a = new CombatEngine(setup, NullCombatLog.Instance);
        CombatEngine current = a;
        var c = new RealtimeCombat(setup, a, training.PlayerId, () =>
            {
                current.Step();
                current = b;
            }, null, () => new CombatBinding(setup, current, training.PlayerId), null);
        c.StepOnce();
        Assert.Equal(1, c.Rebinds);
        IReadOnlyList<CombatFeedback> got = c.DrainFeedback();
        Assert.Contains(got, f => f.CombatantId == training.PlayerId && (f.Kind == FeedbackKind.FailedParry || f.Kind == FeedbackKind.PerfectParry));
    }

    /// <summary>
    /// Ticks du monde (pas de la partie) pendant lesquels le combattant du personnage porte le bonus d'un élixir de <paramref name="ticks"/>
    /// ticks, sur <paramref name="steps"/> pas ; <paramref name="east"/> : en marchant vers l'est (passage de secteur).
    /// </summary>
    private static int BoostedTicks(ZoneDefinition zone, int ticks, int steps, bool east = false)
    {
        SavedCharacter hero = Hero().WithBoons(new[] { new SavedBoon(BoonKind.Elixir, "item.elixir_de_vigueur", ticks) });
        var w = new WorldSession(new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression, ItemsCatalog);
        GearBonus boosted = w.CombatGear;
        int count = 0;
        bool sent = false;
        for (int i = 0; i < steps; i++)
        {
            CombatEngine e = w.Zone.Engine;
            CombatantView me = e.View(w.CombatantId);
            if (east && me.IsPresent && (!sent || me.MoveDirection is null))
            {
                e.Submit(new CombatCommand(e.CurrentTick * e.TickMilliseconds, w.CombatantId, new GroundVector(Fixed.One, Fixed.Zero)));
                sent = true;
            }
            string before = w.CombatantId;
            w.Step();
            // Bonus en vigueur pendant le tick qui vient d'être joué, chez le combattant qui l'a joué : celui que la partie suit s'il est là
            // (après un renouvellement, l'arrivant joue déjà ce tick) ; sinon (passage : l'arrivant n'arrive qu'au tick suivant) le sortant.
            CombatantView now = w.Zone.Engine.View(w.CombatantId);
            CombatantView played = now.IsPresent ? now : e.View(before);
            if ((played.IsPresent || played.HasLeft) && !played.IsDead && boosted.Equals(played.Gear)) count++;
        }
        return count;
    }

    [Fact]
    public void Bonus_qui_expire_autour_d_un_renouvellement_dure_exactement_son_temps()
    {
        // Revue Codex de la PR #158 (1er tour) : un élixir qui expire au dernier tick d'une session, au premier de la suivante ou autour, agit
        // exactement autant de ticks que sans renouvellement (règle « Fini » de MONDE.md : il quitte le combat au tick suivant).
        ZoneDefinition renewed = Short(), long_ = TwoSectors.Value;
        foreach (int ticks in Enumerable.Range(34, 12))   // session de 40 ticks, ouverte au premier pas : renouvellement vers le 40e
        {
            int expected = BoostedTicks(long_, ticks, 120);
            Assert.True(expected > 30, $"essai : {expected}");
            Assert.Equal((ticks, expected), (ticks, BoostedTicks(renewed, ticks, 120)));
        }
    }

    [Fact]
    public void Bonus_qui_expire_autour_d_un_passage_dure_exactement_son_temps()
    {
        // Même règle à un passage de secteur (V2.28b (2a)) : le combattant d'arrivée porte le bonus voulu dès son premier tick.
        ZoneDefinition zone = TwoSectors.Value;
        WorldSession timing = Open(zone);
        CombatEngine first = timing.Zone.Engine;
        first.Submit(new CombatCommand(first.CurrentTick * first.TickMilliseconds, timing.CombatantId, new GroundVector(Fixed.One, Fixed.Zero)));
        int passage = 1;
        while (timing.Passages == 0)
        {
            timing.Step();
            passage++;
        }
        foreach (int ticks in Enumerable.Range(passage - 4, 9))
        {
            int still = BoostedTicks(zone, ticks, passage + 20);
            int walking = BoostedTicks(zone, ticks, passage + 20, east: true);
            Assert.Equal((ticks, still), (ticks, walking));
        }
    }

    // --- Aventure ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Données et scénarios copiés, Vallons agrandis vers l'est (jusqu'à x = 300 : deux secteurs, s07_06 et s08_06), sans chef ni événement
    /// du monde (sinon une seule session), avec un point sûr « seuil_est » près du bord ; durée de session réglable.
    /// </summary>
    internal (string Data, string Scenarios) TwoSectorVallons(long? durationMs = null, int maxX = 300)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (ScenariosDirectory, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string scenarioPath = Path.Combine(scenarios, "zones", "vallons.json");
        JsonObject scenario = JsonNode.Parse(File.ReadAllText(scenarioPath))!.AsObject();
        VallonsBefore(scenario);   // sous-lot V2.28c : le cœur d'avant la surface étendue, agrandi vers l'est seulement
        scenario["data"]!["space"]!["bounds"]!["max"]![0] = maxX;
        if (durationMs is long d) scenario["data"]!["durationMs"] = d;
        // Le bord du secteur du cœur (x = 140) passe à 6 m d'un archer bandit : il est reculé de 8 m (une population part de l'intérieur).
        scenario["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "bandit_arc1")!["position"] = new JsonArray(126, 68);
        File.WriteAllText(scenarioPath, scenario.ToJsonString());
        string zonePath = Path.Combine(data, "world", "zones", "vallons.json");
        JsonObject zone = JsonNode.Parse(File.ReadAllText(zonePath))!.AsObject();
        ZoneBefore(zone);   // relecture de la PR #167 : sans les passages de la surface
        string storyPath = Path.Combine(data, "world", "story.json");
        JsonNode storyBefore = JsonNode.Parse(File.ReadAllText(storyPath))!;
        StoryBefore(storyBefore);   // sous-lot V2.28c (4) : sans la quête des passages de la vallée
        File.WriteAllText(storyPath, storyBefore.ToJsonString());
        string bossesPath = Path.Combine(data, "world", "worldbosses.json");
        JsonNode bossesBefore = JsonNode.Parse(File.ReadAllText(bossesPath))!;
        WorldBossesBefore(bossesBefore);   // sous-lot V2.30.1 : la cible « bourg » au bord du cœur, comme avant le déménagement
        File.WriteAllText(bossesPath, bossesBefore.ToJsonString());
        SeasonsBefore(data);   // sous-lot V2.36 : l'île des saules dormants est hors de l'aire réduite
        foreach (string key in new[] { "events", "boss", "chiefs" }) zone["data"]!.AsObject().Remove(key);
        zone["data"]!["safePoints"]!.AsArray().Add(new JsonObject { ["id"] = "seuil_est", ["name"] = "Seuil de l'est", ["position"] = new JsonArray(124, 0) });
        File.WriteAllText(zonePath, zone.ToJsonString());
        // Sous-lot V2.43.2a : les recettes dont l'atelier est hors de l'aire d'avant (cabane du bûcheron, gradins de la carrière) sont retirées.
        string craftingPath = Path.Combine(data, "world", "crafting.json");
        JsonNode crafting = JsonNode.Parse(File.ReadAllText(craftingPath))!;
        var kept = zone["data"]!["places"]!.AsArray().Select(n => (string)n!["id"]!).ToHashSet(StringComparer.Ordinal);
        var recipes = crafting["data"]!["recipes"]!.AsArray();
        foreach (var r in recipes.Where(r => !kept.Contains((string)r!["place"]!)).ToList()) recipes.Remove(r);
        // … et les nœuds de récolte hors de l'aire réduite (forêt profonde, grande carrière).
        var bounds = scenario["data"]!["space"]!["bounds"]!;
        static double D(JsonNode n) => double.Parse(n.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);
        bool Within(JsonNode p) => D(p[0]!) >= D(bounds["min"]![0]!) && D(p[0]!) <= D(bounds["max"]![0]!)
            && D(p[1]!) >= D(bounds["min"]![1]!) && D(p[1]!) <= D(bounds["max"]![1]!);
        var nodes = crafting["data"]!["nodes"]!.AsArray();
        foreach (var n in nodes.Where(n => !Within(n!["position"]!)).ToList()) nodes.Remove(n);
        File.WriteAllText(craftingPath, crafting.ToJsonString());
        // Sous-lot V2.43.2b : sans les chantiers (la plupart de leurs lieux sont hors de l'aire d'avant).
        File.Delete(Path.Combine(data, "world", "corruption.json"));   // V2.42.1 : sans la corruption (ses terres sortent de l'aire d'avant)
        File.Delete(Path.Combine(data, "world", "caravans.json"));   // V2.41.1 : sans les caravanes (leur route sort de l'aire d'avant)
        File.Delete(Path.Combine(data, "world", "rebuilds.json"));
        File.Delete(Path.Combine(data, "world", "home.json"));   // V2.53.2 : sans la maison du joueur (sa porte est hors de l'aire d'avant)
        File.Delete(Path.Combine(data, "world", "exploration.json"));   // V3.19 : sans l'exploration (ses découvertes sont hors de l'aire d'avant)
        File.Delete(Path.Combine(data, "world", "moon.json"));   // V3.24.7 : sans la lune (ses reflets et ses failles sont hors de l'aire d'avant)
        // Chefs et événements du monde restent liés à leur session jusqu'au V2.28b (2c) : ils sont retirés de la zone, et de l'histoire et de la
        // Guilde, des marchands et des métiers ce qui en parle (l'élément de liste le plus proche qui les mentionne, la propriété qui porte leur nom).
        // Ce qui en découle (faits que plus rien n'apprend, références devenues inconnues) est retiré de proche en proche, d'après le
        // diagnostic du validateur.
        var removed = new HashSet<string>(Removed, StringComparer.Ordinal);
        for (int round = 0; ; round++)
        {
            foreach (string file in new[] { "story.json", "guild.json", "merchants.json", "crafting.json" })
            {
                string path = Path.Combine(data, "world", file);
                JsonNode node = JsonNode.Parse(File.ReadAllText(path))!;
                Scrub(node, removed);
                File.WriteAllText(path, node.ToJsonString());
            }
            string probe = Path.Combine(_folder, "essai", "sonde.json");
            try
            {
                AdventureSession.Load(data, scenarios, probe);
                break;
            }
            catch (InvalidDataException e) when (round < 30
                && System.Text.RegularExpressions.Regex.Match(e.Message, "« ([^»]+) » (jamais appris|inconnu)") is { Success: true } m && removed.Add(m.Groups[1].Value))
            {
            }
        }
        return (data, scenarios);
    }

    private static readonly HashSet<string> Removed = new(StringComparer.Ordinal)
    {
        "attaque_hameau", "faille_du_seuil", "chasse_de_l_aube", "gardien_du_seuil", "gardien_eveille", "fact.chef.vaincu", "chef_des_bandits", "croc_gris",
    };

    private static bool Mentions(JsonNode? node, HashSet<string> ids) => node switch
    {
        JsonValue v => v.TryGetValue(out string? text) && ids.Any(id => text.Contains(id, StringComparison.Ordinal)),
        JsonObject o => o.Any(p => ids.Contains(p.Key) || Mentions(p.Value, ids)),
        JsonArray a => a.Any(x => Mentions(x, ids)),
        _ => false,
    };

    /// <summary>Une liste sous <paramref name="node"/> (lui exclu) a-t-elle un élément qui mentionne l'un des <paramref name="ids"/> ?</summary>
    private static bool NestedListMentions(JsonNode? node, HashSet<string> ids) => node switch
    {
        JsonObject o => o.Any(p => p.Value is JsonArray a ? a.Any(x => Mentions(x, ids)) : NestedListMentions(p.Value, ids)),
        JsonArray a => a.Any(x => Mentions(x, ids)),
        _ => false,
    };

    private static void Scrub(JsonNode? node, HashSet<string> ids)
    {
        if (node is JsonObject o)
        {
            foreach (string key in o.Select(p => p.Key).ToList())
                if (ids.Contains(key)) o.Remove(key);
                else Scrub(o[key], ids);
        }
        else if (node is JsonArray a)
        {
            for (int i = a.Count - 1; i >= 0; i--)
                if (Mentions(a[i], ids) && !NestedListMentions(a[i], ids)) a.RemoveAt(i);
                else Scrub(a[i], ids);
        }
    }

    /// <summary>Partie relancée au point sûr « seuil_est » (point de reprise de la sauvegarde).</summary>
    internal AdventureSession AtEastThreshold(string data, string scenarios)
    {
        Adventure(SavePath, data, scenarios).Save();
        JsonObject root = JsonNode.Parse(File.ReadAllText(SavePath))!.AsObject();
        root["data"]!["resume"] = new JsonObject { ["safePoint"] = "seuil_est", ["sector"] = "s07_06" };
        File.WriteAllText(SavePath, root.ToJsonString());
        AdventureSession a = Adventure(SavePath, data, scenarios);
        Assert.True(a.World.OnSectors, $"{a.World.Definition?.Bosses.Count} {a.World.Definition?.Events.Count} {a.World.Definition?.Region is null} {(a.World.Definition is null ? "" : SectorMap.For(a.World.Definition).HomeHoldsArea.ToString())}");
        Assert.Equal("s07_06", a.World.Sector);
        return a;
    }

    private static double AdventureX(AdventureSession a) => a.Combat.Player().View.Position!.Value.X.Raw / 1e4;

    private static void Walk(AdventureSession a, double x, double z, Func<bool> until, int max = 4000)
    {
        for (int i = 0; i < max && !until(); i++)
        {
            if (a.Combat.Player().View.Position is GroundVector p) a.Combat.SetMove(x - p.X.Raw / 1e4, z - p.Z.Raw / 1e4);
            a.Advance(0.05);
            Assert.False(a.MustContinue);
        }
        Assert.True(until(), $"arrêté en x = {AdventureX(a)}");
    }

    [Fact]
    public void Aventure_suit_le_personnage_a_l_est_puis_de_retour_halte_possible()
    {
        (string data, string scenarios) = TwoSectorVallons();
        AdventureSession a = AtEastThreshold(data, scenarios);
        AdventureMap westMap = a.Map;
        Walk(a, 175, 0, () => a.World.Passages == 1);
        Assert.Equal("s08_06", a.World.Sector);
        Assert.Equal((a.World.CombatantId, 1), (a.Combat.PlayerId, a.Combat.Rebinds));
        Assert.Same(westMap, a.Map);   // sous-lot V2.28b (3) : carte de l'aire entière, gardée au passage (avant : celle de la session)
        Walk(a, 175, 0, () => AdventureX(a) > 170);
        Assert.False(a.CanRest);   // aucun point sûr ici
        // Retour au point sûr du bord, dans la session de l'ouest où son identité a servi : bastion_p1. La halte y est possible.
        Walk(a, 124, 0, () => a.World.Passages == 2 && AdventureX(a) < 125);
        Assert.True(a.CanRest, $"{a.World.CombatantId} {a.Combat.PlayerId} {AdventureX(a)} {a.Combat.Player().View.Position}");
        Assert.Equal("bastion_p1", a.World.CombatantId);
        Assert.Equal("bastion_p1", a.Combat.PlayerId);
        Assert.Equal(1, a.Opened);
        Assert.True(a.Rest());
        Assert.Equal(2, a.Opened);
    }

    [Fact]
    public void Aire_plus_large_que_deux_fenetres_carte_et_decor_de_la_fenetre_du_secteur()
    {
        // Sous-lot V2.28c : Vallons agrandis jusqu'à x = 1 000 (1 100 m de large, plus de deux fenêtres de 384 m) : la carte (petite carte,
        // décor) est la fenêtre du secteur du personnage (son carré et 64 m autour, coupés à l'aire) ; elle change au passage ; la grande
        // carte reste l'aire entière ; le relief se calcule sur l'aire entière. Images bornées : au plus 2 048 pixels de côté.
        (string data, string scenarios) = TwoSectorVallons(maxX: 1000);
        AdventureSession a = AtEastThreshold(data, scenarios);
        AdventureMap west = a.Map, region = a.RegionMap;
        Assert.Equal((-100.0, -70.0, 204.0, 100.0), (west.MinX, west.MinZ, west.MaxX, west.MaxZ));   // s07_06 : x de −116 à 140, 64 m autour, coupés à l'aire
        Assert.Equal((-100.0, 1000.0), (region.MinX, region.MaxX));
        Assert.Same(region, west.Whole);
        Assert.Same(region, region.Whole);
        Assert.Same(west, a.Map);   // gardée tant que le secteur ne change pas
        Assert.All(west.Obstacles, o => Assert.True(o.Points.Max(p => p.X.Raw) >= -100 * 10_000 && o.Points.Min(p => p.X.Raw) <= 204 * 10_000));
        Assert.True(region.Obstacles.Count >= west.Obstacles.Count);
        Walk(a, 175, 0, () => a.World.Passages == 1);
        Assert.Equal("s08_06", a.World.Sector);
        AdventureMap east = a.Map;
        Assert.NotSame(west, east);
        Assert.NotEqual(west.Signature, east.Signature);   // image repeinte, décor refait au passage
        Assert.Equal((76.0, 460.0), (east.MinX, east.MaxX));   // s08_06 : x de 140 à 396, 64 m autour
        Assert.Same(region, a.RegionMap);
        Assert.Same(region, east.Whole);
        // Revue Codex de la PR #166 (2e tour) : les champs sont placés une fois pour l'aire entière (mêmes champs dans chaque fenêtre) ; une
        // fenêtre ne construit que ceux qui la touchent (les champs, à l'ouest, ne touchent pas la fenêtre de l'est).
        IReadOnlyList<StyleField> all = region.AreaFields(region.Roads);
        Assert.NotEmpty(all);
        Assert.Same(all, east.AreaFields(east.Roads));
        Assert.Same(all, west.AreaFields(west.Roads));
        Assert.Empty(east.WindowFields(east.Roads));
        Assert.All(west.WindowFields(west.Roads), f => Assert.Contains(f, all));
        Assert.NotEmpty(west.WindowFields(west.Roads));
        // Coût borné : la fenêtre d'un secteur tient en 2 048 pixels à plus de 5 pixels par mètre ; l'aire entière, en 2 048 aussi.
        (int w, int h) = MapPainter.Size(east);
        Assert.True(w <= 2048 && h <= 2048 && w >= (east.Width + 2 * MapPainter.Margin) * 5, $"{w} × {h}");
        Assert.True(MapPainter.Size(region).Width <= 2048);
        Assert.Equal(w * h * 4, MapPainter.Paint(east, w, h).Length);
    }

    [Fact]
    public void Fenetre_voisine_preparee_en_marchant_celle_du_passage()
    {
        // V3.05 (6e partie) (essai du 6 décembre 2026 : 5 s d'une seule image en marchant d'un secteur à l'autre) : la fenêtre du secteur
        // voisin est faite d'avance sans rien changer (carte en cours gardée), et c'est celle que la carte prend une fois le personnage passé
        // (même signature : le sol et l'herbe préparés sont repris).
        (string data, string scenarios) = TwoSectorVallons(maxX: 1000);
        AdventureSession a = AtEastThreshold(data, scenarios);
        AdventureMap west = a.Map;
        int changes = a.MapChanges;
        Assert.Equal("s07_06", a.MapSector);
        Assert.Equal("s08_06", a.WindowSectorAt(240, 0));
        Assert.Equal("s07_06", a.WindowSectorAt(0, 0));
        AdventureMap next = a.WindowMap("s08_06")!;
        Assert.Same(west, a.Map);   // rien ne change
        Assert.Equal(changes, a.MapChanges);
        Assert.Same(west.Whole, next.Whole);
        Assert.Equal((76.0, 460.0), (next.MinX, next.MaxX));
        Walk(a, 230, 0, () => AdventureX(a) > 185);
        Assert.Equal("s08_06", a.MapSector);
        Assert.Equal(next.Signature, a.Map.Signature);
        Assert.NotSame(next, a.Map);
        Assert.Throws<ArgumentException>(() => a.WindowMap("s99_99"));   // secteur inconnu
        Assert.Throws<ArgumentNullException>(() => a.WindowMap(null!));
    }

    [Fact]
    public void Fenetre_hysteresis_au_passage_puis_voyage_halte_reprise_et_personnage_sans_combattant()
    {
        // Relecture indépendante de la PR #166 : passé à l'est, la fenêtre de l'ouest reste tant que le personnage est à moins de 40 m de son
        // secteur (x < 180) ; plus loin, celle de l'est. Après un voyage, une halte ou une reprise, la fenêtre est celle du secteur d'arrivée
        // (aucun secteur périmé d'une session précédente). Sans secteur (reprise d'un passage), la fenêtre en cours reste.
        (string data, string scenarios) = TwoSectorVallons(maxX: 1000);
        AdventureSession a = AtEastThreshold(data, scenarios);
        AdventureMap west = a.Map;
        int signs = a.ShopSigns().Count, chimneys = a.Chimneys().Count + a.KitchenChimneys().Count;
        Assert.True(signs > 0);
        Walk(a, 175, 0, () => a.World.Passages == 1 && AdventureX(a) > 160);
        Assert.Equal("s08_06", a.World.Sector);
        Assert.Same(west, a.Map);   // passé, mais à moins de 40 m de l'ouest : même fenêtre
        int changes = a.MapChanges, rebinds = a.Combat.Rebinds;
        Walk(a, 230, 0, () => AdventureX(a) > 185);
        AdventureMap east = a.Map;
        // Revue Codex de la PR #166 (1er tour) : la fenêtre change sans rebranchement du moteur ; le compte des cartes le dit à l'affichage
        // (EdsGame.FollowRebind refait alors le décor).
        Assert.Equal(rebinds, a.Combat.Rebinds);
        Assert.Equal(changes + 1, a.MapChanges);
        Assert.Equal(76.0, east.MinX);
        // Enseignes et cheminées des boutiques (le bourg, à l'ouest) : lues sur l'aire entière, pas sur la fenêtre de l'est.
        Assert.DoesNotContain(east.Obstacles, ob => ob.Id == "auberge");
        Assert.Equal(signs, a.ShopSigns().Count);
        Assert.Equal(chimneys, a.Chimneys().Count + a.KitchenChimneys().Count);
        // Voyage vers la place du village (le cœur) : fenêtre de l'ouest.
        TravelDestination? village = a.TravelDestinations().FirstOrDefault(d => d.SafePoint == "place_du_village");
        Assert.True(village != null, string.Join(", ", a.TravelDestinations().Select(d => d.SafePoint)));
        Assert.Equal(TravelRefusal.None, a.Travel(village!.Zone, village.SafePoint));
        Assert.Equal("s07_06", a.World.Sector);
        Assert.Equal(-100.0, a.Map.MinX);
        Assert.Equal(204.0, a.Map.MaxX);
        // Halte au village, puis reprise de la partie : toujours la fenêtre du cœur.
        for (int i = 0; i < 20 && !a.CanRest; i++) a.Advance(0.05);
        Assert.True(a.CanRest, $"{a.Combat.Player().View.Position} {a.Dialogue is null}");
        Assert.True(a.Rest());
        Assert.Equal(204.0, a.Map.MaxX);
        a.Save();
        AdventureSession again = Adventure(SavePath, data, scenarios);
        Assert.Equal("s07_06", again.World.Sector);
        Assert.Equal((-100.0, 204.0), (again.Map.MinX, again.Map.MaxX));
        Assert.Same(again.RegionMap, again.Map.Whole);
        // Sans combattant (reprise d'un passage, pour l'essai : aucune position, secteur en attente) : la fenêtre en cours reste, rien ne lève.
        AdventureMap kept = again.Map;
        again.World.Host!.ResumeForTest(again.World.CombatantId);
        Assert.Same(kept, again.Map);
        again.Advance(0.05);
        Assert.Same(kept, again.Map);
    }

    [Fact]
    public void Aire_qui_tient_dans_deux_fenetres_grande_carte_egale_a_la_carte()
    {
        // Une aire d'au plus 768 m (ici 400 m) : carte et grande carte sont la même, l'aire entière, gardée au passage.
        (string data, string scenarios) = TwoSectorVallons();
        AdventureSession a = AtEastThreshold(data, scenarios);
        Assert.Same(a.Map, a.RegionMap);
        Assert.Same(a.Map, a.Map.Whole);
        Assert.Equal((-100.0, 300.0), (a.Map.MinX, a.Map.MaxX));
    }

    [Fact]
    public void Fenetre_d_une_aire_de_toute_la_region_bornee()
    {
        // Sous-lot V2.28c : l'aire de toute la région des Vallons (4 096 × 3 072 m) : fenêtre d'un secteur au plus 384 m de côté, image au
        // plus 2 048 pixels de côté (16 Mo en RVBA), obstacles de la fenêtre seulement.
        var obstacles = Enumerable.Range(0, 32).Select(i => new SpaceObstacle($"o{i}", new[] { V228b2PassageTests.At(-1900 + 128 * i, 0), V228b2PassageTests.At(-1898 + 128 * i, 0), V228b2PassageTests.At(-1898 + 128 * i, 2) }));
        var area = new CombatSpace(V228b2PassageTests.At(-1908, -1614), V228b2PassageTests.At(2188, 1458), obstacles);
        Assert.True(AdventureMap.Wide(area));
        RegionGrid grid = RegionGrid.Vallons();
        long M(int m) => m * 10_000L;
        var rect = (M(grid.OriginX + 7 * 256), M(grid.OriginZ + 6 * 256), M(grid.OriginX + 8 * 256), M(grid.OriginZ + 7 * 256));   // s07_06
        CombatSpace window = AdventureMap.WindowOf(area, rect);
        Assert.Equal(384L * 10_000, window.Max.X.Raw - window.Min.X.Raw);
        Assert.Equal(384L * 10_000, window.Max.Z.Raw - window.Min.Z.Raw);
        Assert.InRange(window.Obstacles.Count, 2, 4);   // ceux dont la boîte touche la fenêtre seulement
        var map = new AdventureMap(window, Array.Empty<MapPlace>());
        (int w, int h) = MapPainter.Size(map);
        Assert.True(w <= 2048 && h <= 2048);
        var whole = new AdventureMap(area, Array.Empty<MapPlace>());
        Assert.Equal(2048, MapPainter.Size(whole).Width);
        Assert.True(MapPainter.Size(whole).Height <= 2048);
        // Une aire d'au plus deux fenêtres garde la carte de l'aire entière (V2.28b (3)) ; un mètre de plus, ou une aire étroite mais longue,
        // a ses fenêtres.
        Assert.False(AdventureMap.Wide(new CombatSpace(V228b2PassageTests.At(0, 0), V228b2PassageTests.At(768, 768))));
        Assert.True(AdventureMap.Wide(new CombatSpace(V228b2PassageTests.At(0, 0), V228b2PassageTests.At(769, 100))));
        var narrow = new CombatSpace(V228b2PassageTests.At(0, 0), V228b2PassageTests.At(200, 900));
        Assert.True(AdventureMap.Wide(narrow));
        CombatSpace cut = AdventureMap.WindowOf(narrow, (0, 256 * 10_000L, 256 * 10_000L, 512 * 10_000L));
        Assert.Equal((0L, 192L, 200L, 576L), (cut.Min.X.Raw / 10_000, cut.Min.Z.Raw / 10_000, cut.Max.X.Raw / 10_000, cut.Max.Z.Raw / 10_000));   // coupée à l'aire en x
    }

    [Fact]
    public void Aventure_session_terminee_renouvelee_sans_coupure()
    {
        (string data, string scenarios) = TwoSectorVallons(3_000);
        AdventureSession a = AtEastThreshold(data, scenarios);
        Assert.True(a.World.RenewsSessions);
        a.DrainMessages();
        AdventureMap map = a.Map;
        WalkPaths paths = a.Paths;
        for (int i = 0; i < 150; i++)
        {
            a.Advance(0.05);
            Assert.False(a.MustContinue);
        }
        Assert.Equal(2, a.World.Renewals);
        Assert.Equal((1, 2), (a.Opened, a.Combat.Rebinds));
        // Relecture indépendante de la PR #158 : même espace après un renouvellement : carte et trajets (grille de navigation) gardés.
        Assert.Same(map, a.Map);
        Assert.Same(paths, a.Paths);
        Assert.DoesNotContain(a.DrainMessages(), m => m.Contains("Tu reprends", StringComparison.Ordinal));
        Assert.True(a.CanRest);
        a.Save();
        Assert.Equal(a.World.Zone.WorldTick, SaveStore.Read(SavePath).Save!.WorldTick);
    }

    [Fact]
    public void Aventure_passage_refuse_pour_de_bon_reprise_au_dernier_point_sur()
    {
        (string data, string scenarios) = TwoSectorVallons();
        AdventureSession a = AtEastThreshold(data, scenarios);
        a.World.Host!.RefuseForTest("bastion", "essai");
        a.Advance(0.05);
        Assert.True(a.Stranded);
        Assert.True(a.MustContinue);
        Assert.Contains(a.Text("text.ui.sector_refused"), a.DrainMessages());
        Assert.True(a.Continue());
        Assert.False(a.MustContinue);
        Assert.Equal(2, a.Opened);
        a.Advance(0.05);
        Assert.Null(a.World.SectorRefusal);
        Assert.True(a.CanRest);   // de retour au point sûr de reprise
    }
}
