using System.Text.Json;
using System.Text.RegularExpressions;
using EdS.Data.Json;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.27.0 (« les coups qui font mal », chantier 3 validé par Damien le 29 décembre 2026) : les coups relevés dans le moteur sans rien y changer,
/// et les règles de leur ressenti (pause, penché, recul, éclair, caméra, bords, sons, traînée). Unity n'est pas lancé ici : ce qui l'applique est
/// lu dans le dépôt.
/// </summary>
[Trait("Category", "World")]
public sealed class V3270CoupsTests
{
    private static readonly ImpactTable Table = new();

    private static string Script(string name, string folder = "Game") =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    private static RealtimeCombat Fight(string scenario) => new(ScenarioJsonReader.ReadFile(ScenarioPath(scenario), ShippedData).Setup!, "bastion");

    /// <summary>Un joueur qui frappe, garde et pare, toujours de la même façon ; <paramref name="tick"/> reçoit les retours et les coups de chaque tick.</summary>
    private static void Play(RealtimeCombat combat, int ticks, Action<IReadOnlyList<CombatFeedback>, List<Impact>>? tick)
    {
        var impacts = new List<Impact>();
        for (int i = 0; i < ticks && !combat.IsFinished; i++)
        {
            combat.SetGuard(i % 120 >= 60);
            if (i % 120 < 60 && i % 9 == 0) combat.Parry();
            if (i % 5 == 0) combat.UseSlot(i / 5 % 6);
            combat.StepOnce();
            if (tick is null) continue;
            combat.DrainImpacts(impacts);
            tick(combat.DrainFeedback(), impacts);
        }
    }

    // --- Relevé ---------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("espace_meute")]
    [InlineData("espace_solitaire")]
    [InlineData("entrainement_garde_parade")]
    [InlineData("meute_a_vaincre")]
    public void Chaque_coup_du_moteur_est_releve_une_fois(string scenario)
    {
        var counted = new Dictionary<FeedbackKind, long>();
        long criticals = 0, blocks = 0, parries = 0, total = 0;
        RealtimeCombat combat = Fight(scenario);
        Play(combat, 1200, (feedback, impacts) =>
        {
            foreach (CombatFeedback f in feedback)
                if (f.Kind is FeedbackKind.Blocked or FeedbackKind.PerfectParry or FeedbackKind.CriticalHit) counted[f.Kind] = counted.GetValueOrDefault(f.Kind) + f.Amount;
            foreach (Impact hit in impacts)
            {
                total++;
                Assert.NotEqual(hit.Source, hit.Target);
                Assert.InRange(hit.Part, 0, 1);
                Assert.True(hit.Habit > 0);
                double length = Math.Sqrt(hit.DirectionX * hit.DirectionX + hit.DirectionZ * hit.DirectionZ);
                Assert.True(length == 0 || Math.Abs(length - 1) < 1e-9);
                if (hit.Critical) criticals++;
                if (hit.Guard == ImpactGuard.Blocked) blocks++;
                if (hit.Guard == ImpactGuard.Parried) parries++;
                if (hit.Behind) Assert.Equal(ImpactGuard.None, hit.Guard);
                // Une perte de vie accompagne tout coup qui passe entier.
                if (hit.Guard == ImpactGuard.None) Assert.Contains(feedback, f => f.CombatantId == hit.Target && f.Kind is FeedbackKind.DamageTaken or FeedbackKind.Absorbed);
                if (hit.Lethal) Assert.Contains(feedback, f => f.CombatantId == hit.Target && f.Kind == FeedbackKind.Died);
            }
            foreach (CombatFeedback dead in feedback.Where(f => f.Kind == FeedbackKind.Died))
                Assert.True(impacts.Count(h => h.Target == dead.CombatantId && h.Lethal) <= 1);   // lequel : le journal le dit, plus bas
        });
        Assert.True(total >= 5, scenario + " : " + total);
        Assert.Equal((counted.GetValueOrDefault(FeedbackKind.CriticalHit), counted.GetValueOrDefault(FeedbackKind.Blocked)), (criticals, blocks));
        Assert.True(parries >= counted.GetValueOrDefault(FeedbackKind.PerfectParry));   // une parade comptée peut en parer plusieurs
    }

    /// <summary>
    /// Revue Codex de la PR #445 : deux coups dans la même fenêtre sont parés tous les deux, même si une seule parade est comptée. Le journal du moteur
    /// dit la défense et le critique de chaque impact, et lequel a tué (la cause de la mort) : le relevé montre les mêmes, dans le même ordre, coups sans dégâts compris.
    /// </summary>
    [Theory]
    [InlineData("espace_meute")]
    [InlineData("espace_solitaire")]
    [InlineData("entrainement_garde_parade")]
    [InlineData("meute_a_vaincre")]
    [InlineData("espace_compagnon")]
    public void Chaque_coup_a_la_defense_que_dit_le_journal(string scenario)
    {
        var shown = new List<string>();
        long counted = 0;
        RealtimeCombat combat = Fight(scenario);
        Play(combat, 20000, (feedback, impacts) =>
        {
            counted += feedback.Where(f => f.Kind == FeedbackKind.PerfectParry).Sum(f => f.Amount);
            shown.AddRange(impacts.Select(h => $"{h.Source}>{h.Target} {h.Amount} {h.Guard} {h.Critical} {h.Lethal} {h.Behind}"));
        });
        var log = new MemoryCombatLog();
        combat.WriteLog(log);
        var written = new List<string>();
        var causes = new HashSet<long>();
        foreach (string line in log.Lines)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            if (json.RootElement.TryGetProperty("event", out JsonElement kind) && kind.GetString() == "died") causes.Add(json.RootElement.GetProperty("cause").GetInt64());
        }
        foreach (string line in log.Lines)
        {
            using JsonDocument json = JsonDocument.Parse(line);
            JsonElement e = json.RootElement;
            if (!e.TryGetProperty("event", out JsonElement kind) || kind.GetString() != "damage" || !e.TryGetProperty("defense", out JsonElement defense)) continue;
            ImpactGuard guard = defense.GetString() switch { "parry" => ImpactGuard.Parried, "guard" => ImpactGuard.Blocked, "guardBroken" => ImpactGuard.Broken, _ => ImpactGuard.None };
            written.Add($"{e.GetProperty("source").GetString()}>{e.GetProperty("target").GetString()} {e.GetProperty("amount").GetInt64()} {guard} {e.GetProperty("critical").GetBoolean()} {causes.Contains(e.GetProperty("eid").GetInt64())} {defense.GetString() == "behind"}");
        }
        Assert.True(written.Count >= 5);
        Assert.Equal(written, shown);
        if (scenario == "meute_a_vaincre") Assert.True(shown.Count(l => l.Contains(" Parried ")) > counted, "aucune fenêtre de parade à plusieurs coups dans ce scénario");
    }

    /// <summary>Relecture indépendante de la PR #445 : le dernier tick n'avance pas l'horloge du moteur ; le coup qui finit le combat se perdait.</summary>
    [Theory]
    [InlineData("espace_meute")]
    [InlineData("meute_a_vaincre")]
    public void Le_coup_qui_finit_le_combat_est_releve(string scenario)
    {
        RealtimeCombat combat = Fight(scenario);
        List<string> dead = new(), struck = new();
        Play(combat, 20000, (feedback, impacts) =>
        {
            if (!combat.IsFinished) return;
            dead.AddRange(feedback.Where(f => f.Kind == FeedbackKind.Died).Select(f => f.CombatantId));
            struck.AddRange(impacts.Where(h => h.Lethal).Select(h => h.Target));
        });
        Assert.True(combat.IsFinished);
        Assert.NotEmpty(dead);
        Assert.Equal(dead, struck);
    }

    [Fact]
    public void Relever_les_coups_ne_change_pas_un_octet_du_journal()
    {
        static string Log(bool read)
        {
            RealtimeCombat combat = Fight("espace_meute");
            Play(combat, 5000, read ? (_, _) => { } : null);
            var log = new MemoryCombatLog();
            combat.WriteLog(log);
            return string.Join("\n", log.Lines);
        }
        string without = Log(false);
        Assert.True(without.Length > 1000);
        Assert.Equal(without, Log(true));
    }

    [Fact]
    public void Un_degat_qui_dure_n_est_pas_un_coup()
    {
        long damaged = 0, struck = 0;
        Play(Fight("entrainement_alterations"), 1200, (feedback, impacts) =>
        {
            foreach (CombatFeedback f in feedback.Where(f => f.Kind == FeedbackKind.DamageTaken))
            {
                damaged++;
                if (impacts.Any(h => h.Target == f.CombatantId)) struck++;
            }
        });
        Assert.True(damaged > struck && struck > 0, damaged + " / " + struck);
    }

    // --- Force, matière, pause ------------------------------------------------------------------------------------------------------

    private static Impact Hit(double part = 0.02, double habit = 1, ImpactGuard guard = ImpactGuard.None, bool critical = false, bool lethal = false, bool behind = false) =>
        new("a", "b", 10, part, habit, guard, critical, lethal, behind, 0, 1);

    [Fact]
    public void Force_d_un_coup_part_de_vie_habitude_critique_et_coup_de_grace()
    {
        Assert.Equal(ImpactForce.Light, ImpactRules.ForceOf(Hit(10 / 370.0), true));      // morsure d'un loup sur le héros
        Assert.Equal(ImpactForce.Heavy, ImpactRules.ForceOf(Hit(25 / 370.0), true));      // charge d'un sanglier
        Assert.Equal(ImpactForce.Light, ImpactRules.ForceOf(Hit(0.2), false));
        Assert.Equal(ImpactForce.Heavy, ImpactRules.ForceOf(Hit(0.001, 1.5), false));     // un boss aux milliers de PV : le coup compte par rapport aux autres
        Assert.Equal(ImpactForce.Critical, ImpactRules.ForceOf(Hit(critical: true), false));
        Assert.Equal(ImpactForce.Lethal, ImpactRules.ForceOf(Hit(critical: true, lethal: true), false));
        // « Dans le dos ! » ne s'écrit que si la garde levée du héros n'a rien pu : le moteur ne donne aucun avantage à frapper une bête de dos.
        Assert.True(ImpactRules.TellsBehind(Hit(behind: true), true, true));
        Assert.False(ImpactRules.TellsBehind(Hit(behind: true), true, false));
        Assert.False(ImpactRules.TellsBehind(Hit(behind: true), false, true));
    }

    [Theory]
    [InlineData("loup1_v3", ImpactMatter.Flesh)]
    [InlineData("bandit_epee2", ImpactMatter.Flesh)]
    [InlineData("ours_gardien_grotte", ImpactMatter.Flesh)]
    [InlineData("gisant_crypte2", ImpactMatter.Stone)]
    [InlineData("gardien_du_seuil", ImpactMatter.Stone)]
    [InlineData("crabe_noyees1", ImpactMatter.Bone)]
    [InlineData("bandit_chef_mine", ImpactMatter.Metal)]
    [InlineData("mannequin", ImpactMatter.Wood)]
    [InlineData("golem_cristal_salle1", ImpactMatter.Crystal)]
    [InlineData("araignee_cristal_galerie2", ImpactMatter.Crystal)]
    [InlineData("feu_follet_mine", ImpactMatter.Echo)]
    [InlineData(null, ImpactMatter.Flesh)]
    public void Matiere_de_chaque_creature(string? id, ImpactMatter matter)
    {
        Assert.Equal(matter, ImpactRules.MatterOf(id));
        Assert.Equal(ImpactMatter.Echo, ImpactRules.MatterOf(id, echo: true));
        Assert.Equal(ImpactMatter.Metal, ImpactRules.Struck(matter, ImpactGuard.Blocked));
        Assert.Equal(matter, ImpactRules.Struck(matter, ImpactGuard.Broken));
    }

    [Fact]
    public void Pauses_de_40_a_120_ms_douces_a_moitie_aucune_a_zero()
    {
        double previous = 0;
        foreach (ImpactForce force in Enum.GetValues<ImpactForce>())
        {
            double ms = ImpactRules.PauseMs(Table, force, ImpactGuard.None, ImpactStrength.Full);
            Assert.InRange(ms, 40, 120);
            Assert.True(ms > previous);
            previous = ms;
        }
        // Une parade parfaite se distingue d'une garde, une garde d'un coup qui passe fort.
        Assert.True(ImpactRules.PauseMs(Table, ImpactForce.Light, ImpactGuard.Parried, ImpactStrength.Full) > 2 * ImpactRules.PauseMs(Table, ImpactForce.Light, ImpactGuard.Blocked, ImpactStrength.Full));
        foreach (ImpactForce force in Enum.GetValues<ImpactForce>())
            foreach (ImpactGuard guard in Enum.GetValues<ImpactGuard>())
            {
                Impact hit = Hit(guard: guard);
                Assert.Equal(ImpactRules.PauseMs(Table, force, guard, ImpactStrength.Full) / 2, ImpactRules.PauseMs(Table, force, guard, ImpactStrength.Soft), 9);
                double none = ImpactRules.PauseMs(Table, force, guard, ImpactStrength.None) + ImpactRules.LeanDegrees(Table, force, guard, 1.8, ImpactStrength.None)
                    + ImpactRules.RecoilMetres(Table, force, guard, 1.8, ImpactStrength.None) + ImpactRules.EdgePower(Table, force, guard, ImpactStrength.None)
                    + ImpactRules.KickMetres(Table, hit, force, true, false, ImpactStrength.None) + ImpactRules.KickMetres(Table, hit, force, false, true, ImpactStrength.None)
                    + ImpactRules.FovDegrees(Table, hit, force, true, false, ImpactStrength.None) + ImpactRules.FovDegrees(Table, hit, force, false, true, ImpactStrength.None);
                Assert.Equal(0, none);
            }
    }

    [Theory]
    [InlineData(0.004)]
    [InlineData(0.0167)]
    [InlineData(0.04)]
    [InlineData(0.1)]
    public void L_animation_figee_rattrape_exactement_sans_saut(double frame)
    {
        var hold = new AnimationHold();
        Assert.Equal(0.07, hold.Strike(0.07, 0.12, 5), 9);
        Assert.Equal(0, hold.Strike(0.04, 0.12, 5));   // plus court que la pause en cours : rien de plus
        double shown = 0, time = 0;
        while (hold.Active)
        {
            double tempo = hold.Advance(frame, 0.35);
            Assert.InRange(tempo, 0, 1.35 + 1e-9);
            shown += tempo * frame;
            time += frame;
            Assert.True(time < 0.6, "rattrapage trop long");
            Assert.InRange(time - shown, -1e-9, 0.07 + 1e-9);   // jamais en avance, jamais plus en retard que la pause
        }
        Assert.Equal(time, shown, 6);
        Assert.Equal(1, hold.Advance(frame, 0.35));
    }

    [Fact]
    public void Une_pluie_de_coups_ne_fige_jamais_plus_d_un_quart_de_seconde_par_seconde()
    {
        var hold = new AnimationHold();
        var frozen = new List<double>();
        const double frame = 0.01;
        for (double now = 0; now < 8; now += frame)
        {
            frozen.Add((int)Math.Round(now / frame) % 5 == 0 ? hold.Strike(0.12, Table[ImpactValue.PauseRefill] / 1000, now) : 0);
            Assert.InRange(hold.Advance(frame, 0.35), 0, 1.35 + 1e-9);
        }
        for (int i = 0; i + 100 <= frozen.Count; i++) Assert.InRange(frozen.Skip(i).Take(100).Sum(), 0, 0.2401);
        Assert.True(frozen.Sum() > 0.5);
    }

    // --- Corps ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Penche_et_recul_reviennent_exactement_a_zero()
    {
        foreach (double seconds in new[] { 0.1, 0.34, 1.0 })
        {
            Assert.Equal(0, ImpactRules.LeanAt(seconds, seconds));
            Assert.Equal(0, ImpactRules.RecoilAt(seconds, seconds));
            Assert.Equal(0, ImpactRules.LeanAt(-0.01, seconds) + ImpactRules.RecoilAt(-0.01, seconds) + ImpactRules.LeanAt(double.NaN, seconds));
            Assert.InRange(ImpactRules.LeanAt(seconds * 0.999, seconds), -0.01, 0.01);
            Assert.InRange(ImpactRules.RecoilAt(seconds * 0.999, seconds), 0, 0.01);
            Assert.True(ImpactRules.LeanAt(0, seconds) > 0.5);   // la pose est déjà là à l'impact : c'est elle que la pause tient
            for (double t = 0; t < seconds; t += 0.005)
            {
                Assert.InRange(ImpactRules.RecoilAt(t, seconds), 0, 1);
                Assert.InRange(ImpactRules.LeanAt(t, seconds), -0.3, 1);
            }
        }
        foreach (double height in new[] { 0.3, 0.9, 1.8, 2.2, 3.4 })
            foreach (ImpactForce force in Enum.GetValues<ImpactForce>())
                foreach (ImpactGuard guard in Enum.GetValues<ImpactGuard>())
                {
                    Assert.InRange(ImpactRules.LeanDegrees(Table, force, guard, height, ImpactStrength.Full), 0.5, ImpactRules.MaxLean);
                    Assert.InRange(ImpactRules.RecoilMetres(Table, force, guard, height, ImpactStrength.Full), 0.01, ImpactRules.MaxRecoil);
                }
        Assert.True(ImpactRules.Give(0.5) > ImpactRules.Give(1.8) && ImpactRules.Give(1.8) > ImpactRules.Give(3.4));
    }

    [Fact]
    public void Un_corps_recule_ne_touche_jamais_un_obstacle()
    {
        static GroundVector P(double x, double z) => new(Fixed.FromRaw((long)(x * 10000)), Fixed.FromRaw((long)(z * 10000)));
        var walls = new[]
        {
            new ConvexPolygon(new[] { P(1, -5), P(1.2, -5), P(1.2, 5), P(1, 5) }),   // un mur mince à l'est
            new ConvexPolygon(new[] { P(-6, 3), P(-4, 3), P(-4, 4), P(-6, 4) }),
        };
        const double radius = 0.5;
        for (double x = -0.3; x < 0.5; x += 0.05)
        {
            double room = ImpactRules.Room(x, 0, 1, 0, 0.4, radius, walls);
            Assert.InRange(room, 0, 0.4);
            Assert.True(x + room + radius <= 1.0001, x + " + " + room);
        }
        Assert.Equal(0, ImpactRules.Room(0.4999, 0, 1, 0, 0.4, radius, walls), 2);   // contre le mur
        Assert.Equal(0.4, ImpactRules.Room(0.4, 0, -1, 0, 0.4, radius, walls));      // dos au large
        Assert.Equal(0.4, ImpactRules.Room(0, 0, 0, 1, 0.4, radius, walls));
        Assert.Equal(0.4, ImpactRules.Room(0, 0, 0, 1, 0.4, radius, null));
        Assert.Equal(0, ImpactRules.Room(0, 0, 1, 0, double.NaN, radius, walls));
    }

    [Fact]
    public void Un_corps_sans_animation_de_mort_s_abat_et_reste_couche()
    {
        const double seconds = 0.34;
        Assert.Equal(0, ImpactRules.FallDegrees(0, seconds));
        double before = 0;
        for (double t = 0; t < seconds; t += 0.01)
        {
            double angle = ImpactRules.FallDegrees(t, seconds);
            Assert.True(angle >= before);
            before = angle;
        }
        Assert.True(ImpactRules.FallDegrees(seconds / 2, seconds) < 25);   // il part lentement
        for (double t = seconds; t < 3; t += 0.01) Assert.InRange(ImpactRules.FallDegrees(t, seconds), 82, 90);
        Assert.Equal(90, ImpactRules.FallDegrees(2 * seconds, seconds));
        Assert.Equal(90, ImpactRules.FallDegrees(1, 0));
    }

    [Fact]
    public void Buste_reconnu_par_son_nom()
    {
        foreach (string bone in new[] { "mixamorig:Spine1", "spine_02", "Armature|Chest", "spine.001" }) Assert.True(ImpactRules.IsChestBone(bone), bone);
        foreach (string? bone in new[] { "mixamorig:Spine", "Spine2", "Head", "chest_plate", "", null }) Assert.False(ImpactRules.IsChestBone(bone), bone);
    }

    // --- Éclairs, caméra, bords -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Jamais_plus_de_trois_eclairs_par_seconde()
    {
        var random = new Random(3270);
        var gate = new FlashGate();
        var instants = new List<double>();
        double now = 0;
        int together = 0;
        for (int i = 0; i < 20000; i++)
        {
            now += random.NextDouble() * (i % 3 == 0 ? 0.2 : 0.02);
            if (!gate.Ask(now)) continue;
            if (instants.Count > 0 && now - instants[^1] <= FlashGate.Instant) Assert.True(++together <= FlashGate.Together);
            else
            {
                instants.Add(now);
                together = 1;
            }
        }
        for (int i = FlashGate.PerSecond; i < instants.Count; i++) Assert.True(instants[i] - instants[i - FlashGate.PerSecond] >= 1);
        Assert.True(instants.Count > 1000);
        // Une onde qui touche trois bêtes à la fois : un seul éclair, trois corps.
        var wave = new FlashGate();
        Assert.True(wave.Ask(1) && wave.Ask(1) && wave.Ask(1));
        Assert.False(wave.Ask(1));
        Assert.True(wave.Ask(1.2) && wave.Ask(1.4));
        Assert.False(wave.Ask(1.6));
        Assert.True(wave.Ask(2.01));
        // Des coups ordinaires laissent toujours sa place à une parade parfaite.
        var busy = new FlashGate();
        Assert.True(busy.Ask(1, false) && busy.Ask(1.2, false));
        Assert.False(busy.Ask(1.4, false));
        Assert.True(busy.Ask(1.5));
        Assert.True(ImpactRules.Vital(ImpactForce.Light, ImpactGuard.Parried) && ImpactRules.Vital(ImpactForce.Lethal, ImpactGuard.None));
        Assert.False(ImpactRules.Vital(ImpactForce.Heavy, ImpactGuard.None) || ImpactRules.Vital(ImpactForce.Light, ImpactGuard.Blocked));
    }

    [Fact]
    public void L_eclair_multiplie_la_lumiere_et_s_eteint()
    {
        Assert.Equal(1, ImpactRules.FlashAt(0, 0.09));
        Assert.Equal(0, ImpactRules.FlashAt(0.09, 0.09));
        Assert.Equal(0.5, ImpactRules.FlashChannel(0.5, 4, 0), 9);
        Assert.Equal(3 * LinearColor.ToLinear(0.5), LinearColor.ToLinear(ImpactRules.FlashChannel(0.5, 3, 1)), 6);
        foreach (ImpactMatter m in Enum.GetValues<ImpactMatter>())
        {
            MatterLook look = ImpactRules.Look(m);
            foreach (double c in new[] { look.Flash.R, look.Flash.G, look.Flash.B })
                Assert.InRange(ImpactRules.FlashChannel(1, c, 1), 0.99, ImpactRules.FlashCeiling);
        }
    }

    [Fact]
    public void La_camera_part_dans_le_sens_du_coup_et_revient_sans_trembler()
    {
        var kick = new CameraKick();
        kick.Push(3, -4, 0.15, 0.26);
        kick.Tighten(4.5);
        int turns = 0;
        double sign = 1, peak = 0, tight = 0;
        for (double t = 0; t < 0.4; t += 0.005)
        {
            kick.Advance(0.005);
            (double x, double z) = kick.Offset();
            double along = x * 0.6 - z * 0.8;
            Assert.Equal(0, x * 0.8 + z * 0.6, 9);   // toujours sur l'axe du coup
            if (Math.Abs(along) > 1e-6 && Math.Sign(along) != sign)
            {
                turns++;
                sign = Math.Sign(along);
            }
            peak = Math.Max(peak, along);
            tight = Math.Max(tight, kick.Fov());
        }
        Assert.InRange(turns, 0, 1);
        Assert.InRange(peak, 0.14, 0.15);
        Assert.InRange(tight, 4.3, 4.5);
        Assert.Equal((0, 0), kick.Offset());
        Assert.Equal(0, kick.Fov());
        kick.Push(1, 0, 99, 0.3);
        kick.Tighten(99);
        kick.Advance(0.04);
        Assert.InRange(kick.Offset().X, 0.1, CameraKick.MaxMetres);
        Assert.InRange(kick.Fov(), 1, CameraKick.MaxDegrees);
        kick.Push(0, 1, 0.01, 0.3);   // un petit coup ne coupe pas le grand
        Assert.Equal(0, kick.Offset().Z);
        kick.Push(0, 0, 1, 1);
        kick.Push(double.NaN, 0, 1, 1);
        Assert.False(double.IsNaN(kick.Offset().X));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(180)]
    [InlineData(-95)]
    public void Le_bord_de_l_ecran_est_celui_d_ou_vient_le_coup(double yaw)
    {
        double a = yaw * Math.PI / 180;
        (double X, double Z) forward = (Math.Sin(a), Math.Cos(a)), right = (Math.Cos(a), -Math.Sin(a));
        double[] Sides(double x, double z)
        {
            (double f, double r, double b, double l) = ImpactRules.Edges(x, z, yaw);
            return new[] { f, r, b, l };
        }
        // Un coup venu de devant va vers la caméra, et ainsi de suite.
        foreach ((double x, double z, int side) in new[] { (-forward.X, -forward.Z, 0), (-right.X, -right.Z, 1), (forward.X, forward.Z, 2), (right.X, right.Z, 3) })
        {
            double[] sides = Sides(x, z);
            for (int i = 0; i < 4; i++) Assert.Equal(i == side ? 1 : 0, sides[i], 9);
        }
        Assert.Equal(new[] { 0.5, 0.5, 0.5, 0.5 }, Sides(0, 0));
    }

    [Fact]
    public void Un_bord_ne_clignote_pas_plus_de_trois_fois_par_seconde()
    {
        var edges = new HurtEdges();
        const double frame = 0.02;
        double last = 0;
        var rises = new List<double>();
        for (double now = 0; now < 5; now += frame)
        {
            edges.Advance(frame);
            double before = edges[1];
            edges.Hit((0, 1, 0, 0), 0.55, 0.45, now);
            if (edges[1] > before + 0.01) rises.Add(now);
            last = edges[1];
            Assert.InRange(edges[1], 0, 0.55);
            Assert.Equal(0, edges[0] + edges[2] + edges[3]);
        }
        Assert.True(last > 0);
        for (int i = 3; i < rises.Count; i++) Assert.True(rises[i] - rises[i - 3] > 0.98);
        edges.Clear();
        Assert.Equal(0, edges[1]);
    }

    [Fact]
    public void Des_coups_de_tous_les_cotes_ne_font_pas_tourner_un_clignotant()
    {
        var edges = new HurtEdges();
        const double frame = 0.02;
        var rises = new List<double>();
        int n = 0;
        for (double now = 0; now < 5; now += frame)
        {
            edges.Advance(frame);
            double[] before = { edges[0], edges[1], edges[2], edges[3] };
            int side = n++ / 3 % 4;
            edges.Hit((side == 0 ? 1 : 0, side == 1 ? 1 : 0, side == 2 ? 1 : 0, side == 3 ? 1 : 0), 0.55, 0.45, now);
            // Deux coups à moins de FlashGate.Instant l'un de l'autre ne font qu'un allumage.
            if (Enumerable.Range(0, 4).Any(i => edges[i] > before[i] + 0.01) && (rises.Count == 0 || now - rises[^1] > FlashGate.Instant + 1e-9)) rises.Add(now);
        }
        Assert.True(rises.Count >= 12, rises.Count.ToString());
        for (int i = 3; i < rises.Count; i++) Assert.True(rises[i] - rises[i - 3] > 0.98);
        // Un coup de biais allume deux bords d'un même geste.
        var slanted = new HurtEdges();
        slanted.Hit((0.7, 0.7, 0, 0), 0.55, 0.45, 10);
        Assert.True(slanted[0] > 0 && slanted[1] > 0);
    }

    /// <summary>
    /// Vu dans Unity le 29 décembre 2026 : l'effet « critique » du pack a une racine sans matière, que Unity peignait en carré rose ; et la neige laissait
    /// dépasser des touffes noires, serrées et toutes pareilles.
    /// </summary>
    [Fact]
    public void Ni_carre_rose_ni_touffes_noires_sur_la_neige()
    {
        Assert.Contains("if (r.renderMode != ParticleSystemRenderMode.None && r.sharedMaterial == null) r.enabled = false;", Script("Effects.Impacts.cs"), StringComparison.Ordinal);
        Assert.Contains("Unpaint(fx);", Script("Effects.cs"), StringComparison.Ordinal);
        string grass = Script("Herbe.shader");
        // La même règle dans les trois passes (Bent) ; le blé, les roseaux et les cailloux n'y sont pas soumis.
        Assert.Contains("float hors = EdsEnfoui(pivot, uv), large", grass, StringComparison.Ordinal);
        Assert.Contains("if (_SolPart < 0.5 || uv.y < -0.5) return 1.0;", grass, StringComparison.Ordinal);
        Assert.Contains("saturate(givre * 1.2h) * _SolPart * (1.0h - caillou)", grass, StringComparison.Ordinal);
    }

    // --- Sons -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Jamais_deux_fois_le_meme_son_d_affilee()
    {
        foreach (int variants in new[] { 1, 2, 4, 7 })
        {
            var picker = new SoundPicker(3, 42);
            (int, double) last = (-1, 0);
            var seen = new HashSet<(int, double)>();
            for (int i = 0; i < 5000; i++)
            {
                (int variant, double pitch) = picker.Pick(1, variants);
                Assert.InRange(variant, 0, variants - 1);
                Assert.InRange(pitch, 0.93, 1.07);
                Assert.NotEqual(last.Item2, pitch);
                if (variants > 1) Assert.NotEqual(last.Item1, variant);
                last = (variant, pitch);
                seen.Add(last);
            }
            Assert.Equal(variants * SoundPicker.Steps, seen.Count);
        }
    }

    [Fact]
    public void Bruitages_des_coups_calcules_courts_et_tous_differents()
    {
        const int rate = 22050;
        var all = new HashSet<string>();
        long samples = 0;
        for (ImpactSound sound = 0; sound < ImpactSound.Count; sound++)
            for (int variant = 0; variant < SoundSynth.StrikeVariants; variant++)
            {
                float[] made = SoundSynth.Strike(sound, rate, variant);
                Assert.Equal(made, SoundSynth.Strike(sound, rate, variant));
                Assert.InRange(made.Length, rate / 20, rate / 2);
                Assert.All(made, v => Assert.InRange(v, -1f, 1f));   // NaN refusé aussi
                Assert.True(made.Max(Math.Abs) > 0.5f);
                Assert.True(Math.Abs(made[^1]) < 0.12f, sound + " finit sur un claquement : " + made[^1]);
                all.Add(string.Join(",", made.Take(400)));
                samples += made.Length;
            }
        Assert.Equal((int)ImpactSound.Count * SoundSynth.StrikeVariants, all.Count);
        Assert.InRange(samples * 4, 1, 1_600_000);   // moins de 1,6 Mo, même gardés en nombres entiers de 32 bits
        Assert.Equal(ImpactSound.Echo, ImpactRules.SoundOf(ImpactMatter.Echo, ImpactGuard.None));
        Assert.Equal(ImpactSound.Metal, ImpactRules.SoundOf(ImpactMatter.Metal, ImpactGuard.None));
        Assert.Equal(ImpactSound.Shield, ImpactRules.SoundOf(ImpactMatter.Metal, ImpactGuard.Blocked));
        Assert.Throws<ArgumentOutOfRangeException>(() => SoundSynth.Strike(ImpactSound.Count, rate, 0));
    }

    [Fact]
    public void Un_coup_lourd_s_entend_plus_grave_qu_un_leger_et_une_garde_sans_grave()
    {
        double Low(ImpactForce f, ImpactGuard g = ImpactGuard.None) => ImpactRules.Layers(Table, f, g).Low;
        Assert.True(Low(ImpactForce.Light) < Low(ImpactForce.Heavy) && Low(ImpactForce.Heavy) < Low(ImpactForce.Critical));
        Assert.Equal(0, Low(ImpactForce.Heavy, ImpactGuard.Blocked));
        Assert.True(ImpactRules.NumberSize(ImpactForce.Light) < ImpactRules.NumberSize(ImpactForce.Heavy));
        Assert.Equal((1, 0), (ImpactRules.Loudness(0), ImpactRules.Loudness(ImpactRules.Far)));
        Assert.True(ImpactRules.Loudness(10) > ImpactRules.Loudness(20));
        Assert.Equal(0.6, ImpactRules.Pan(5, 0, 0), 9);
        Assert.Equal(-0.6, ImpactRules.Pan(5, 0, 180), 9);
        Assert.Equal(0, ImpactRules.Pan(0.1, 0, 0));
    }

    // --- Geste, traînée, particules -------------------------------------------------------------------------------------------------

    [Fact]
    public void L_arme_touche_quand_le_coup_porte()
    {
        double lead = Table[ImpactValue.GestureLead];
        foreach (double length in new[] { 0.5, 0.9, 1.5, 3 })
            Assert.Equal(lead, ImpactRules.Contact(Table, length) - ImpactRules.StrikeStart(Table, length), 9);
        Assert.Equal(0, ImpactRules.StrikeStart(Table, 0.1));
        Assert.Equal(0.45, ImpactRules.Contact(Table, 1.5));   // l'avance que les adversaires prennent déjà (ArenaView.WindUp)
        Assert.Contains("private const double WindUp = 0.45;", Script("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Equal(lead - 0.05, ImpactRules.ContactDelay(Table, 0.05), 9);
        Assert.Equal(0, ImpactRules.ContactDelay(Table, 0.5));
        Assert.Equal(0, ImpactRules.ContactDelay(Table, double.PositiveInfinity));
        Assert.True(ImpactRules.Trail("skill.bastion.frappe_du_rempart", false) > ImpactRules.Trail("skill.bastion.heurt_de_bouclier", false));
    }

    [Fact]
    public void La_trainee_passe_par_les_places_de_la_lame_et_s_efface()
    {
        var ribbon = new TrailRibbon();
        var points = new float[TrailRibbon.MaxVertices * 3];
        var alpha = new float[TrailRibbon.MaxVertices];
        Assert.Equal(0, ribbon.Build(0, 1, points, alpha));
        for (int i = 0; i < 30; i++)   // plus que ses places : les anciennes sont oubliées
        {
            double a = i * 0.1;
            ribbon.Add(i * 0.01, 0, 1, 0, Math.Sin(a), 1, Math.Cos(a));
        }
        int count = ribbon.Build(0.29, 1, points, alpha);
        Assert.Equal(TrailRibbon.MaxVertices, count);
        Assert.Equal((float)Math.Sin(2.9), points[3], 5);   // la pointe, à la dernière place
        Assert.Equal(1f, alpha[0], 5);
        for (int v = 2; v < count; v += 2) Assert.True(alpha[v] < alpha[v - 2]);
        for (int v = 1; v < count; v += 2)
            Assert.InRange(Math.Sqrt(points[v * 3] * points[v * 3] + points[v * 3 + 2] * points[v * 3 + 2]), 0.985, 1.005);   // une courbe, pas des facettes
        int half = ribbon.Build(0.29, 0.05, points, alpha);
        Assert.InRange(half, 4, count - 2);
        Assert.Equal(0, ribbon.Build(5, 0.1, points, alpha));
        ribbon.Clear();
        Assert.Equal(0, ribbon.Build(0.29, 1, points, alpha));
    }

    [Fact]
    public void Particules_bornees_moitie_moins_au_palier_bas()
    {
        foreach (ImpactMatter matter in Enum.GetValues<ImpactMatter>())
            foreach (ImpactForce force in Enum.GetValues<ImpactForce>())
                foreach (ImpactGuard guard in Enum.GetValues<ImpactGuard>())
                {
                    (int sparks, int chips) = ImpactRules.Burst(Table, matter, force, guard, 1);
                    Assert.InRange(sparks + chips, 3, ImpactRules.MaxParticles);
                    (int fewer, int less) = ImpactRules.Burst(Table, matter, force, guard, 0.5);
                    Assert.True(fewer + less <= (sparks + chips) / 2 + 2);
                }
        (int light, _) = ImpactRules.Burst(Table, ImpactMatter.Stone, ImpactForce.Light, ImpactGuard.None, 1);
        (int heavy, _) = ImpactRules.Burst(Table, ImpactMatter.Stone, ImpactForce.Heavy, ImpactGuard.None, 1);
        Assert.True(heavy > light);
        Assert.Equal(1, ImpactRules.ChipAlpha(0.5, 0.5));
        for (double u = 0; u <= 1; u += 0.05)
            Assert.Equal(0, ImpactRules.ChipAlpha(u, 0) + ImpactRules.ChipAlpha(u, 1) + ImpactRules.ChipAlpha(0, u) + ImpactRules.ChipAlpha(1, u));
    }

    [Fact]
    public void Rien_n_est_alloue_a_chaque_image()
    {
        var hold = new AnimationHold();
        var gate = new FlashGate();
        var kick = new CameraKick();
        var edges = new HurtEdges();
        var picker = new SoundPicker(4, 1);
        var ribbon = new TrailRibbon();
        var points = new float[TrailRibbon.MaxVertices * 3];
        var alpha = new float[TrailRibbon.MaxVertices];
        double sum = 0;
        void Frame(int i)
        {
            double now = i * 0.04;
            hold.Strike(0.07, 0.12, now);
            sum += hold.Advance(0.04, 0.35);
            if (gate.Ask(now)) sum++;
            kick.Push(1, 0, 0.1, 0.26);
            kick.Advance(0.04);
            sum += kick.Offset().X + kick.Fov();
            edges.Hit(ImpactRules.Edges(1, 0, 30), 0.5, 0.45, now);
            edges.Advance(0.04);
            sum += picker.Pick(1, 4).Pitch + edges[0];
            ribbon.Add(now, 0, 0, 0, 1, i, 0);
            sum += ribbon.Build(now, 1, points, alpha);
            Impact hit = Hit();
            sum += ImpactRules.KickMetres(Table, hit, ImpactRules.ForceOf(hit, true), true, false, ImpactStrength.Full);
            sum += ImpactRules.LeanAt(0.1, 0.3) + ImpactRules.Look(ImpactMatter.Bone).Sparks + ImpactRules.PauseMs(Table, ImpactForce.Heavy, ImpactGuard.None, ImpactStrength.Full);
        }
        for (int i = 0; i < 200; i++) Frame(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 200; i < 1200; i++) Frame(i);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 1000, allocated + " octets pour 1 000 images");
        Assert.True(sum > 0);
    }

    // --- Réglages, textes, branchement ----------------------------------------------------------------------------------------------

    [Fact]
    public void Table_du_ressenti_un_nom_par_valeur()
    {
        var table = new ImpactTable();
        Assert.Equal((int)ImpactValue.Count, ImpactTable.Names.Count);
        Assert.Equal(ImpactTable.Names.Count, ImpactTable.Names.Distinct().Count());
        Assert.True(table.Set("pause.lourd", 95));
        Assert.Equal(95, table[ImpactValue.PauseHeavy]);
        Assert.False(table.Set("pause.lourd", double.NaN) || table.Set("pause.lourd", -1) || table.Set("inconnu", 1) || table.Reset("inconnu"));
        Assert.Equal(95, table[ImpactValue.PauseHeavy]);
        Assert.True(table.Reset("pause.lourd"));
        Assert.Equal(70, table[ImpactValue.PauseHeavy]);
        table.Set("bord.force", 0.1);
        table.ResetAll();
        for (int i = 0; i < ImpactTable.Names.Count; i++) Assert.Equal(Table[(ImpactValue)i], table[(ImpactValue)i]);
        // Même déréglée dans l'éditeur, une pause reste sous 120 ms.
        table.Set("pause.leger", 5000);
        Assert.Equal(120, ImpactRules.PauseMs(table, ImpactForce.Light, ImpactGuard.None, ImpactStrength.Full));
    }

    [Fact]
    public void Reglage_force_des_impacts_dans_la_pause()
    {
        Assert.Equal(new[] { ImpactStrength.Soft, ImpactStrength.None, ImpactStrength.Full }, Enum.GetValues<ImpactStrength>().Select(ImpactRules.Next));
        Assert.Equal((ImpactStrength.Full, ImpactStrength.Soft, ImpactStrength.None, ImpactStrength.Full), (ImpactRules.StrengthOf(0), ImpactRules.StrengthOf(1), ImpactRules.StrengthOf(2), ImpactRules.StrengthOf(9)));
        Assert.Contains((PausePanelLayout.Impacts, PausePanelLayout.RowHeight), PausePanelLayout.Rows);
        string hud = Script("HudView.cs"), texts = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "v0", "world", "texts", "fr.json"));
        Assert.Contains("PausePanelLayout.Impacts,", hud, StringComparison.Ordinal);
        Assert.Contains("ImpactSetting.Next", hud, StringComparison.Ordinal);
        Assert.Contains("PlayerPrefs.GetInt(Key, 0)", Script("ImpactSetting.cs"), StringComparison.Ordinal);   // pleine par défaut
        foreach ((string key, string text) in new[]
                 {
                     (HudTextsV21.ImpactsFull, "Force des impacts : pleine"), (HudTextsV21.ImpactsSoft, "Force des impacts : douce"),
                     (HudTextsV21.ImpactsNone, "Force des impacts : aucune"), (ImpactRules.BehindText, "Dans le dos !"),
                 })
        {
            Assert.Contains("\"" + key + "\": \"" + text + "\"", texts, StringComparison.Ordinal);
        }
        // Une seule porte pour les secousses : la caméra. Les scènes et le cri du Gardien suivent donc le réglage aussi.
        Assert.Contains("GameFeel.Add(_shock, shock * ImpactRules.Scale(ImpactSetting.Strength))", Script("CameraRig.cs"), StringComparison.Ordinal);
    }

    /// <summary>Le monde ne ralentit jamais : seules les animations des deux corps se figent, et aucun coup ne copie un matériau.</summary>
    [Fact]
    public void Ni_temps_ralenti_ni_copie_de_materiau()
    {
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        foreach (string file in Directory.GetFiles(game, "*.cs"))
            Assert.DoesNotMatch(new Regex(@"Time\.(timeScale|fixedDeltaTime)\s*="), File.ReadAllText(file));
        string bodies = Script("HitReactions.cs");
        Assert.DoesNotMatch(new Regex(@"\.materials?\b"), bodies);
        Assert.DoesNotContain("new Material(", bodies, StringComparison.Ordinal);
        Assert.DoesNotContain("EnableKeyword", bodies, StringComparison.Ordinal);
        Assert.Contains("SetPropertyBlock(null,", bodies, StringComparison.Ordinal);   // rendu au SRP Batcher
        // Les corps ne bougent que par leur modèle : la place du corps, elle, vient du moteur.
        Assert.DoesNotMatch(new Regex(@"parent\.(position|localPosition)\s*="), bodies);
        // Chaque chemin du jeu (aventure, entraînement, réseau) lit les coups avant ses autres retours.
        string main = Script("EdsGame.cs");
        Assert.Equal(3, Regex.Matches(main, @"TakeImpacts\(\);[^\n]*\n\s+foreach \(CombatFeedback feedback in _combat\.DrainFeedback\(\)\) Show\(feedback\);").Count);
        Assert.Equal(3, Regex.Matches(main, @"SettleImpacts\(\);").Count);
        // Les effets des packs resservent : plus de copie ni de destruction à chaque coup.
        Assert.DoesNotContain("Destroy(", Script("PackEffect.cs"), StringComparison.Ordinal);
        Assert.Single(Regex.Matches(Script("Effects.cs") + Script("Effects.Impacts.cs"), @"Object\.Instantiate\(look\.Prefab, _root"));
    }

    /// <summary>L'essai en direct n'existe que dans l'éditeur et ne parle qu'à l'affichage.</summary>
    [Fact]
    public void L_essai_des_coups_ne_touche_ni_au_combat_ni_a_la_sauvegarde()
    {
        string trial = Script("HitTrial.cs"), show = Script("EdsGame.Impacts.cs"), menu = Script("EdsHitTrial.cs", "Editor");
        foreach (string entry in new[] { "Set(string", "AllMatters()", "Material(string", "Ask(string" })
        {
            int at = trial.IndexOf(" static string " + entry, StringComparison.Ordinal);
            Assert.True(at > 0, entry);
            Assert.StartsWith("if (!Application.isEditor) return Reserved;", trial.Substring(trial.IndexOf('{', at) + 1).TrimStart());
        }
        foreach (string word in new[] { "Submit(", "UseSlot(", "Save(", "PlayerPrefs", "SetMove(", "_adventure" }) Assert.DoesNotContain(word, trial + show, StringComparison.Ordinal);
        Assert.True(Regex.Matches(menu, "Éclats du Seuil/Essais/Impacts/").Count >= 11);
    }
}
