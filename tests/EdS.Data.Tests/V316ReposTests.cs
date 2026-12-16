using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.16 (décision de Damien du 11 décembre 2026 : « les points de vie remontent lentement hors combat », défaut 18 de l'essai complet du
/// 10 décembre) : moteur 0.37.0 (commandes <c>rest</c> et <c>restEnd</c>), journal au format 31, scénarios en schéma 25, instantané au
/// format 12, règles au schéma 18 (bloc <c>combat.rest</c>, contenu 0.19.0 : 6 s sans combat, puis 2 % des PV maximaux par seconde,
/// valeurs provisoires). Scénario de référence <c>scenarios/espace_repos.json</c>, figé dans
/// <c>Fixtures/reference-0.40.0-contenu-0.6.0-regles-0.19.0</c> (les autres journaux y ont le même corps qu'en 0.36.0).
/// </summary>
[Trait("Category", "Regression")]
[Trait("Category", "Scenario")]
public class V316ReposReferenceTests
{
    private const string Repos = "espace_repos";
    private const string Latest = "reference-0.40.0-contenu-0.6.0-regles-0.19.0", Previous = "reference-0.36.0-contenu-0.6.0-regles-0.18.0";

    /// <summary>Empreinte du journal figé du scénario du repos (format 31), documentée dans MOTEUR.md.</summary>
    public const string ReposFingerprint = "432567643d2e5d49190482617e528c35353cd8053fb46894293695e818301589";   // V3.23.9 : en-tête du moteur 0.40.0 (ancienne empreinte b634d1e5…) ; V3.23.5 : en-tête du moteur 0.39.0 (ancienne empreinte 29f209dc…) ; V3.23 : en-tête du moteur 0.38.0 (ancienne empreinte 8140ada7…)

    private static string Fixture(string dir, string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", dir, name + ".jsonl");

    internal static JsonObject Json() => JsonNode.Parse(File.ReadAllText(ScenarioPath(Repos)))!.AsObject();

    private static ScenarioLoadResult Read(JsonObject root) => ScenarioJsonReader.Read(root.ToJsonString(), ShippedData);

    internal static CombatSetup Load(JsonObject? root = null)
    {
        ScenarioLoadResult result = Read(root ?? Json());
        Assert.True(result.IsValid, result.Report.ToString());
        return result.Setup!;
    }

    private static string[] Simulate(CombatSetup setup)
    {
        var log = new MemoryCombatLog();
        CombatEngine.Run(setup, log);
        return log.Lines.ToArray();
    }

    private static string Kind(JsonElement e) => e.GetProperty("event").GetString()!;

    private static JsonElement[] Events(IEnumerable<string> lines) => lines.Skip(1).Select(l => JsonDocument.Parse(l).RootElement).ToArray();

    private static (long Tick, long Amount, long Health)[] Heals(JsonElement[] events) => events.Where(e => Kind(e) == "healthRegenerated")
        .Select(e => (e.GetProperty("tick").GetInt64(), e.GetProperty("amount").GetInt64(), e.GetProperty("health").GetInt64())).ToArray();

    [Fact]
    public void Versions_et_regles_du_repos()
    {
        Assert.Equal(("0.40.0", 33, 27, 13), (CombatEngine.Version, CombatEngine.LogFormatVersion, ScenarioValidator.CurrentSchemaVersion, CombatSnapshot.FormatVersion));
        Assert.Equal((18, "0.19.0-provisoire"), (DataFormat.RulesSchemaVersion, ShippedData.Rules.ContentVersion));
        Assert.Equal((6000L, 20L), (ShippedData.Rules.Combat.RestDelayMs, ShippedData.Rules.Combat.RestHealthPerMille));
        Assert.Equal(("rest", "restEnd"), (CombatActionIds.Of(CombatAction.Rest), CombatActionIds.Of(CombatAction.RestEnd)));
        Assert.True(CombatActionIds.TryParseNamed("rest", out CombatAction rest) && rest == CombatAction.Rest);
    }

    [Fact]
    public void Reference_figee_identique_rejouee_et_empreinte()
    {
        string path = Fixture(Latest, Repos);
        string[] frozen = File.ReadAllLines(path);
        Assert.Equal(frozen, Simulate(Load()));
        Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(frozen, ShippedData).Status);
        Assert.Equal(ReposFingerprint, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant());
        JsonElement[] events = Events(frozen);
        Assert.Equal(new[] { 60L, 140L }, events.Where(e => Kind(e) == "rested").Select(e => e.GetProperty("tick").GetInt64()));
        Assert.All(events.Where(e => Kind(e) == "rested"), e => Assert.Equal(20, e.GetProperty("perMille").GetInt64()));
        Assert.Equal(120, Assert.Single(events, e => Kind(e) == "restEnded").GetProperty("tick").GetInt64());
        Assert.Equal(new[] { ("restEnd", "notRested"), ("rest", "alreadyRested") },
            events.Where(e => Kind(e) == "commandRejected").Select(e => (e.GetProperty("action").GetString()!, e.GetProperty("reason").GetString()!)));
        // Trois morsures de 111 PV (440 → 107) ; au repos dès le tick 60 : 8 PV (⌊440 × 20 / 1000⌋) au tick qui termine chaque seconde
        // pleine (79, 99, 119), rien entre restEnd (120) et le nouveau repos (140), puis 159, 179…
        Assert.Equal(new (long, long, long)[] { (79, 8, 115), (99, 8, 123), (119, 8, 131), (159, 8, 139), (179, 8, 147), (199, 8, 155), (219, 8, 163), (239, 8, 171) },
            Heals(events));
    }

    [Fact]
    public void Autres_journaux_de_la_reference_0_36_0_meme_corps()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Fixtures", Previous);
        string[] names = Directory.GetFiles(dir, "*.jsonl").Select(f => Path.GetFileNameWithoutExtension(f)!).ToArray();
        Assert.True(names.Length >= 13);
        foreach (string name in names)
        {
            string[] before = File.ReadAllLines(Fixture(Previous, name)), after = File.ReadAllLines(Fixture(Latest, name));
            Assert.Equal(before.Skip(1), after.Skip(1));
            Assert.Contains("\"formatVersion\":33", after[0]);
            Assert.Contains("\"engineVersion\":\"0.40.0\"", after[0]);
            Assert.Contains("\"contentVersion\":\"0.19.0-provisoire\"", after[0]);
            Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(after, ShippedData).Status);
            Assert.Equal(ReplayStatus.Refused, CombatLogReplayer.Replay(before, ShippedData).Status);   // journal historique : autre moteur
        }
        Assert.Contains("\"formatVersion\":33", File.ReadAllLines(Fixture("evenements-0.40.0-regles-0.19.0", "evenement_hameau"))[0]);
    }

    [Fact]
    public void Plafonne_aux_PV_maximaux_puis_plus_rien()
    {
        // Une seule morsure (111 PV), le loup part, repos dès 1 s : 13 fois 8 PV, puis les 7 qui manquent, puis plus aucune ligne.
        JsonObject root = Json();
        root["data"]!["durationMs"] = 20000;
        root["data"]!["commands"] = new JsonArray(
            new JsonObject { ["atMs"] = 600, ["actor"] = "loup", ["action"] = "leave" },
            new JsonObject { ["atMs"] = 1000, ["actor"] = "bastion", ["action"] = "rest" });
        var heals = Heals(Events(Simulate(Load(root))));
        Assert.Equal(14, heals.Length);
        Assert.All(heals.Take(13), h => Assert.Equal(8, h.Amount));
        Assert.Equal((7L, 440L), (heals[13].Amount, heals[13].Health));
        Assert.Equal(20L * 13 + 39, heals[13].Tick);   // 1re seconde pleine au tick 39 (repos au tick 20)
    }

    [Fact]
    public void Repos_pendant_les_coups_puis_mort_le_repos_tombe_avec_lui()
    {
        // Le moteur soigne tant que le monde dit « repos » (le monde l'arrête dès un coup) ; la mort l'efface, et un mort ne se repose pas.
        JsonObject root = Json();
        root["data"]!["combatants"]![1]!["attacks"]![0]!["rawDamage"] = 200;
        // Un allié immobile au loin : le combat continue après la mort du Bastion.
        root["data"]!["combatants"]!.AsArray().Add(new JsonObject { ["id"] = "allie", ["type"] = "dummy", ["team"] = "joueurs", ["initiative"] = 0,
            ["armor"] = 0, ["magicResistance"] = 0, ["position"] = new JsonArray(-15, 0), ["facing"] = new JsonArray(1, 0), ["radius"] = 0.5 });
        root["data"]!["commands"] = new JsonArray(
            new JsonObject { ["atMs"] = 600, ["actor"] = "bastion", ["action"] = "rest" },
            new JsonObject { ["atMs"] = 8000, ["actor"] = "bastion", ["action"] = "rest" });
        var log = new MemoryCombatLog();
        var engine = new CombatEngine(Load(root), log);
        long? restedWhileAlive = null;
        while (engine.Step())
            if (engine.View("bastion").Rested && !engine.View("bastion").IsDead) restedWhileAlive ??= engine.CurrentTick;
        Assert.NotNull(restedWhileAlive);
        JsonElement[] events = Events(log.Lines);
        Assert.Contains(events, e => Kind(e) == "healthRegenerated");
        Assert.Contains(events, e => Kind(e) == "died");
        Assert.False(engine.View("bastion").Rested);
        Assert.Contains(events, e => Kind(e) == "commandRejected" && e.GetProperty("action").GetString() == "rest" && e.GetProperty("reason").GetString() == "actorDead");
    }

    /// <summary>
    /// Revue Codex de la PR #362 : un coup (ou un dégât périodique) qui met le personnage à 0 PV au tick qui termine une seconde de repos ne
    /// se soigne pas : la régénération précède le relevé des morts, et le soin l'y faisait échapper, vivant avec une cause mortelle (instantané
    /// refusé). Premier passage sans repos pour trouver le tick de la mort ; puis au repos de sorte que sa première seconde pleine finisse à
    /// ce tick-là : mort constatée au même tick, aucun soin, instantané restaurable et suite identique.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Coup_fatal_au_tick_d_un_soin_de_repos_la_mort_est_constatee_sans_soin(bool periodic)
    {
        JsonObject Scenario(long? restTick)
        {
            JsonObject root = Json();
            root["data"]!["durationMs"] = 8000;
            JsonObject wolf = root["data"]!["combatants"]![1]!.AsObject();
            JsonObject bite = wolf["attacks"]![0]!.AsObject();
            if (periodic) bite["applies"] = new JsonArray(new JsonObject { ["status"] = "bleed", ["coefficient"] = 10 });   // une morsure, puis le saignement
            else
            {
                wolf["firstAttackMs"] = 1500;
                bite["rawDamage"] = 5000;
            }
            // Un allié immobile au loin : le combat continue après la mort du Bastion (instantané pris ensuite).
            root["data"]!["combatants"]!.AsArray().Add(new JsonObject { ["id"] = "allie", ["type"] = "dummy", ["team"] = "joueurs", ["initiative"] = 0,
                ["armor"] = 0, ["magicResistance"] = 0, ["position"] = new JsonArray(-15, 0), ["facing"] = new JsonArray(1, 0), ["radius"] = 0.5 });
            var commands = new JsonArray();
            if (periodic) commands.Add(new JsonObject { ["atMs"] = 600, ["actor"] = "loup", ["action"] = "leave" });
            if (restTick is long r) commands.Add(new JsonObject { ["atMs"] = r * 50, ["actor"] = "bastion", ["action"] = "rest" });
            root["data"]!["commands"] = commands;
            return root;
        }
        static long DeathTick(IEnumerable<JsonElement> events) => events.Single(e => Kind(e) == "died" && e.GetProperty("combatant").GetString() == "bastion")
            .GetProperty("tick").GetInt64();
        JsonElement[] plain = Events(Simulate(Load(Scenario(null))));
        long death = DeathTick(plain);
        Assert.True(death >= 30, $"mort au tick {death}");
        if (periodic) Assert.Contains(plain, e => e.GetProperty("tick").GetInt64() == death && Kind(e) != "died" && e.GetRawText().Contains("bleed"));
        var log = new MemoryCombatLog();
        var engine = new CombatEngine(Load(Scenario(death - 19)), log);
        while (engine.CurrentTick <= death) engine.Step();
        Assert.True(engine.View("bastion").IsDead);
        JsonElement[] events = Events(log.Lines);
        Assert.Equal(death - 19, Assert.Single(events, e => Kind(e) == "rested").GetProperty("tick").GetInt64());
        Assert.Equal(death, DeathTick(events));
        Assert.DoesNotContain(events, e => Kind(e) == "healthRegenerated");
        CombatSnapshot snapshot = engine.Snapshot();
        var resumedLog = new MemoryCombatLog();
        CombatEngine resumed = CombatEngine.RestoreVerified(engine.CompletedSetup(), snapshot, resumedLog);
        int from = log.Lines.Count;
        while (!engine.IsFinished)
        {
            engine.Step();
            resumed.Step();
        }
        Assert.Equal(log.Lines.Skip(from), resumedLog.Lines);
    }

    [Fact]
    public void Validation_des_commandes_de_repos()
    {
        JsonObject old = Json();
        old["schemaVersion"] = 24;
        Assert.False(Read(old).IsValid);   // schéma 24 refusé (réservé à la neige)
        JsonObject onWolf = Json();
        onWolf["data"]!["commands"]![2]!["actor"] = "loup";
        Assert.Contains(Read(onWolf).Report.Errors, e => e.Path.EndsWith(".actor", StringComparison.Ordinal));
        JsonObject direction = Json();
        direction["data"]!["commands"]![2]!["direction"] = new JsonArray(1, 0);
        Assert.False(Read(direction).IsValid);
        JsonObject flat = Json();
        flat["data"]!.AsObject().Remove("space");
        foreach (JsonNode? c in flat["data"]!["combatants"]!.AsArray())
        {
            c!.AsObject().Remove("position");
            c.AsObject().Remove("facing");
            c.AsObject().Remove("radius");
        }
        flat["data"]!["commands"] = new JsonArray(new JsonObject { ["atMs"] = 0, ["actor"] = "bastion", ["action"] = "rest" });
        Assert.Contains(Read(flat).Report.Errors, e => e.Path.EndsWith(".action", StringComparison.Ordinal));
        // Règles : bloc combat.rest obligatoire et borné.
        string rules = File.ReadAllText(Path.Combine(DataDirectory, "rules.json"));
        Assert.False(RulesJsonReader.Read(rules.Replace("\"schemaVersion\": 18", "\"schemaVersion\": 17")).IsValid);
        JsonObject noRest = JsonNode.Parse(rules)!.AsObject();
        noRest["data"]!["combat"]!.AsObject().Remove("rest");
        Assert.False(RulesJsonReader.Read(noRest.ToJsonString()).IsValid);
        foreach ((string field, long value) in new[] { ("delayMs", 999L), ("delayMs", 6010L), ("delayMs", 600_050L), ("healthPerMille", 0L), ("healthPerMille", 1001L) })
        {
            JsonObject bad = JsonNode.Parse(rules)!.AsObject();
            bad["data"]!["combat"]!["rest"]![field] = value;
            Assert.False(RulesJsonReader.Read(bad.ToJsonString()).IsValid, $"{field} = {value}");
        }
    }

    [Fact]
    public void Instantane_au_repos_repris_a_l_identique_et_retouche_refusee()
    {
        CombatSetup setup = Load();
        var log = new MemoryCombatLog();
        var engine = new CombatEngine(setup, log);
        while (engine.CurrentTick < 90) engine.Step();
        CombatSnapshot snapshot = engine.Snapshot();
        Assert.StartsWith("{\"snapshot\":13,", snapshot.Text);
        Assert.Contains("\"restedTick\":60", snapshot.Text);
        Assert.Equal(60, engine.View("bastion").RestedTick);
        var resumedLog = new MemoryCombatLog();
        CombatEngine resumed = CombatEngine.RestoreVerified(engine.CompletedSetup(), snapshot, resumedLog);
        int from = log.Lines.Count;
        while (!engine.IsFinished)
        {
            engine.Step();
            resumed.Step();
        }
        Assert.Equal(log.Lines.Skip(from), resumedLog.Lines);
        // Au repos à un autre tick que celui de sa commande rest : refusé.
        var again = new CombatEngine(Load(), new MemoryCombatLog());
        while (again.CurrentTick < 90) again.Step();
        string tampered = again.Snapshot().Text.Replace("\"restedTick\":60", "\"restedTick\":62");
        Assert.NotEqual(again.Snapshot().Text, tampered);
        Assert.Throws<FormatException>(() => CombatEngine.Restore(again.CompletedSetup(), CombatSnapshot.Parse(tampered), new MemoryCombatLog()));
        // Au repos sans aucune commande rest : refusé.
        JsonObject root = Json();
        root["data"]!["commands"] = new JsonArray();
        var plain = new CombatEngine(Load(root), new MemoryCombatLog());
        while (plain.CurrentTick < 5) plain.Step();
        string forged = plain.Snapshot().Text.Replace("\"restedTick\":null", "\"restedTick\":2");
        Assert.NotEqual(plain.Snapshot().Text, forged);
        Assert.Throws<FormatException>(() => CombatEngine.Restore(plain.CompletedSetup(), CombatSnapshot.Parse(forged), new MemoryCombatLog()));
    }

    private static long[] RestTicks(CombatEngine engine) =>
        engine.SubmittedCommands.Where(c => c.Action == CombatAction.Rest).Select(c => c.AtMs / 50).ToArray();

    /// <summary>
    /// Relecture indépendante de la PR #362 : un rest qui ne prend pas (refusé par le moteur) n'est pas renvoyé à chaque tick, avec une ligne
    /// de refus par tick. Le moteur ne peut pas le refuser au pont aujourd'hui (départs et morts se font en fin de tick : la vue les montre
    /// avant le tick suivant) : le pas de la session y joint un restEnd au même tick, ce qui laisse le personnage hors repos comme un refus.
    /// </summary>
    [Fact]
    public void Pont_un_repos_qui_ne_prend_pas_n_est_pas_renvoye_tant_que_la_cause_dure()
    {
        JsonObject root = Json();
        root["data"]!["commands"] = new JsonArray();
        CombatSetup setup = Load(root);
        var engine = new CombatEngine(setup, NullCombatLog.Instance);
        bool undo = true, wanted = true;
        var combat = new RealtimeCombat(setup, engine, "bastion", () =>
        {
            long now = engine.CurrentTick * 50;
            if (undo && engine.SubmittedCommands.Any(c => c.Action == CombatAction.Rest && c.AtMs == now))
                engine.SubmitAll(new[] { new CombatCommand(now, "bastion", CombatAction.RestEnd) });
            engine.Step();
        }, null) { RestSource = () => wanted };
        for (int i = 0; i < 30; i++) combat.StepOnce();
        Assert.Equal(new[] { 0L }, RestTicks(engine));   // une fois, pas trente
        Assert.True(combat.RestHeld);
        Assert.False(engine.View("bastion").Rested);
        // Le monde cesse de le vouloir puis le veut de nouveau : un nouvel essai, qui prend cette fois.
        wanted = false;
        combat.StepOnce();
        Assert.False(combat.RestHeld);
        wanted = true;
        undo = false;
        for (int i = 0; i < 5; i++) combat.StepOnce();
        Assert.Equal(new[] { 0L, 31L }, RestTicks(engine));
        Assert.True(engine.View("bastion").Rested);
        Assert.False(combat.RestHeld);
    }

    /// <summary>Relecture indépendante de la PR #362 : le plafond de commandes du tick n'est pas un refus : rest part au tick suivant, sans retour.</summary>
    [Fact]
    public void Pont_tick_plein_le_repos_attend_le_tick_suivant_sans_refus()
    {
        JsonObject root = Json();
        var full = new JsonArray();
        foreach (string action in new[] { "snow", "snowEnd", "snow", "snowEnd" })
            full.Add(new JsonObject { ["atMs"] = 100, ["actor"] = "bastion", ["action"] = action });
        root["data"]!["commands"] = full;
        CombatSetup setup = Load(root);
        Assert.Equal(4, setup.Combat.MaxCommandsPerActorPerTick);
        int reads = 0;
        var combat = new RealtimeCombat(setup, "bastion") { RestSource = () => reads++ >= 2 };   // voulu dès le tick 2
        var feedback = new List<CombatFeedback>();
        for (int i = 0; i < 2; i++)
        {
            combat.StepOnce();
            feedback.AddRange(combat.DrainFeedback());
        }
        int rejected = feedback.Count(f => f.Kind == FeedbackKind.Rejected);
        combat.StepOnce();   // tick 2 : quatre commandes du scénario, le tick est plein
        Assert.DoesNotContain(combat.SubmittedCommands, c => c.Action == CombatAction.Rest && c.AtMs == 100);
        combat.StepOnce();
        Assert.Single(combat.SubmittedCommands, c => c.Action == CombatAction.Rest);
        Assert.Contains(combat.SubmittedCommands, c => c.Action == CombatAction.Rest && c.AtMs == 150);
        feedback.AddRange(combat.DrainFeedback());
        Assert.Equal(rejected, feedback.Count(f => f.Kind == FeedbackKind.Rejected));
        Assert.False(combat.RestHeld);
        Assert.True(combat.Rested);
    }
}

/// <summary>
/// V3.16 : le repos dans le monde (<see cref="WorldSession.RestWanted"/>, pont <see cref="RealtimeCombat.RestSource"/>) : un combat contre une
/// créature affaiblie posée à quelques mètres du départ (données copiées), puis l'attente. Dans les Vallons, dans un dessous (la mine) et
/// dans l'Envers : même règle partout. Le combat qui reprend arrête le repos au tick près ; la mort aussi.
/// </summary>
[Trait("Category", "World")]
public class V316ReposMondeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v316_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static (double X, double Z) Pos(AdventureSession a, string? id = null)
    {
        GroundVector p = a.World.Zone.Engine.View(id ?? a.World.CombatantId).Position!.Value;
        return (p.X.Raw / (double)Fixed.One.Raw, p.Z.Raw / (double)Fixed.One.Raw);
    }

    private static double D((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    private static CombatantView Me(AdventureSession a) => a.World.Zone.Engine.View(a.World.CombatantId);

    /// <summary>
    /// Données copiées où <paramref name="creatures"/> (de la zone <paramref name="zone"/>, scénario <paramref name="scenario"/>) sont
    /// posées aux places données, affaiblies (40 PV avant le niveau), aux coups de <c>Damage</c> dégâts bruts, de retour après
    /// <c>RespawnMs</c> ; partie neuve dans cette zone avec <paramref name="xp"/> points d'expérience. Rend l'aventure, premier tick joué.
    /// </summary>
    private AdventureSession Open(string zone, string scenario, long xp, params (string Id, double X, double Z, int Damage, int RespawnMs)[] creatures) =>
        Open(zone, scenario, V11TestData.Hero().WithXp(xp), creatures);

    private AdventureSession Open(string zone, string scenario, SavedCharacter hero, params (string Id, double X, double Z, int Damage, int RespawnMs)[] creatures)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (V11TestData.ScenariosDirectory, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string sp = Path.Combine(scenarios, "zones", scenario + ".json");
        JsonObject s = JsonNode.Parse(File.ReadAllText(sp))!.AsObject();
        string zp = ZoneJsonReader.PathIn(data, zone);
        JsonObject z = JsonNode.Parse(File.ReadAllText(zp))!.AsObject();
        foreach ((string id, double x, double zz, int damage, int respawn) in creatures)
        {
            JsonObject c = s["data"]!["combatants"]!.AsArray().Single(n => (string)n!["id"]! == id)!.AsObject();
            c["position"] = new JsonArray(x, zz);
            c["health"] = 40;
            foreach (JsonNode? attack in c["attacks"]!.AsArray()) attack!["rawDamage"] = damage;
            JsonObject p = z["data"]!["populations"]!.AsArray().Single(n => (string)n!["creature"]! == id)!.AsObject();
            p["respawnMs"] = respawn;
        }
        File.WriteAllText(sp, s.ToJsonString());
        File.WriteAllText(zp, z.ToJsonString());
        string save = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave(zone, 0, 0, Array.Empty<string>(), hero));
        AdventureSession a = V11TestData.Adventure(save, data, scenarios);
        a.DrainMessages();
        return a;
    }

    /// <summary>Le Bastion va au contact de <paramref name="id"/> et frappe jusqu'à sa mort (au plus 60 s) ; faux s'il tombe.</summary>
    private static bool Kill(AdventureSession a, string id)
    {
        for (double t = 0; t < 60; t += 0.05)
        {
            if (a.World.Zone.Engine.View(id).IsDead) return true;
            if (a.MustContinue) return false;
            (double x, double z) = Pos(a);
            (double cx, double cz) = Pos(a, id);
            try { a.Combat.SelectTarget(id); } catch (ArgumentException) { }
            if (D((x, z), (cx, cz)) > 1.8) a.Combat.SetMove(cx - x, cz - z);
            else
            {
                a.Combat.SetMove(0, 0);
                if (!a.Combat.UseSlot(0)) a.Combat.UseSlot(1);
            }
            a.Advance(0.05);
        }
        return a.World.Zone.Engine.View(id).IsDead;
    }

    /// <summary>Après le combat : attend le repos tick par tick ; vérifie le délai, la seconde pleine et les 2 % ; rend le tick de mise au repos.</summary>
    private static void Rests(AdventureSession a)
    {
        a.Combat.SetMove(0, 0);
        CombatantView me = Me(a);
        Assert.True(me.Health < me.MaxHealth, $"{me.Health}/{me.MaxHealth} : le combat n'a rien coûté");
        long delay = a.World.RestDelayTicks;
        Assert.Equal(120, delay);
        int waited = 0;
        while (!a.Combat.Rested)
        {
            Assert.False(a.World.RestWanted && a.World.QuietTicks < delay, "repos voulu avant le délai");
            long before = Me(a).Health!.Value;
            a.Advance(0.05);
            if (!a.Combat.Rested) Assert.Equal(before, Me(a).Health);   // hors repos, rien ne remonte
            Assert.True(++waited < 20 * 30, "pas de repos en 30 s");
        }
        // Mis au repos au tick où le délai est atteint (le tick de la commande compte : 120 ticks calmes avant lui).
        Assert.Equal(delay + 1, a.World.QuietTicks);
        long start = Me(a).Health!.Value, max = Me(a).MaxHealth!.Value, step = Math.Max(1, max * 20 / 1000);
        for (int i = 0; i < 18; i++)
        {
            a.Advance(0.05);
            Assert.Equal(start, Me(a).Health);   // rien avant la seconde pleine
        }
        a.Advance(0.05);
        Assert.Equal(Math.Min(max, start + step), Me(a).Health);
        // Jusqu'au plein, puis le monde arrête le repos.
        for (int i = 0; i < 20 * 60 && Me(a).Health < max; i++) a.Advance(0.05);
        Assert.Equal(max, Me(a).Health);
        a.Advance(0.05);
        a.Advance(0.05);
        Assert.False(a.Combat.Rested);
        Assert.False(a.World.RestWanted);
    }

    private const int Never = 600000;

    /// <summary>
    /// Le sanglier est posé à 5 m au sud du départ (place du village, −18 ; −12). V3.23.13 : il était à 5 m à l'est ; en reculant (il garde
    /// 3 à 6 m), il buttait 6 m plus loin contre la cage de la garde, où le Bastion le tuait (40 PV) avant sa première charge (2 s) : le
    /// combat ne coûtait plus rien. Au sud, rien ne gêne son recul sur 12 m.
    /// </summary>
    private const double Boar = 5;

    /// <summary>Départ de la partie neuve dans les Vallons (place du village), sans rien changer.</summary>
    private (double X, double Z) Start()
    {
        AdventureSession probe = Open("zone.vallons", "vallons", 0);
        return Pos(probe);
    }

    [Fact]
    public void Vallons_les_PV_remontent_apres_six_secondes_au_rythme_de_deux_pour_cent()
    {
        (double x, double z) = Start();
        AdventureSession a = Open("zone.vallons", "vallons", 0, ("sanglier5", x, z - Boar, 30, Never));
        Assert.True(Kill(a, "sanglier5"), "le Bastion est tombé");
        Rests(a);
    }

    [Fact]
    public void Le_combat_qui_reprend_arrete_le_repos_au_tick_pres()
    {
        // Le sanglier revient 9 s après sa mort à sa place : le Bastion, au repos et encore blessé, va vers lui.
        (double x, double z) = Start();
        AdventureSession a = Open("zone.vallons", "vallons", 0, ("sanglier5", x, z - Boar, 60, 9000));
        Assert.True(Kill(a, "sanglier5"), "le Bastion est tombé");
        a.Combat.SetMove(0, 0);
        for (int i = 0; i < 20 * 10 && !a.Combat.Rested; i++) a.Advance(0.05);
        Assert.True(a.Combat.Rested);
        string back = a.World.CurrentCreature("sanglier5");
        bool engagedSeen = false;
        for (int i = 0; i < 20 * 30 && !engagedSeen; i++)
        {
            back = a.World.CurrentCreature("sanglier5");
            bool here = a.World.Zone.Engine.CombatantIds.Contains(back) && a.World.Zone.Engine.View(back) is { IsPresent: true, IsDead: false };
            (double px, double pz) = Pos(a);
            (double tx, double tz) = here ? Pos(a, back) : (x, z - Boar);
            if (D((px, pz), (tx, tz)) > 2) a.Combat.SetMove(tx - px, tz - pz);
            else a.Combat.SetMove(0, 0);
            bool engaged = here && a.World.Zone.Engine.View(back).Engaged;
            bool restedBefore = a.Combat.Rested;
            a.Advance(0.05);
            if (engaged)
            {
                engagedSeen = true;
                Assert.True(restedBefore || Me(a).Health == Me(a).MaxHealth, "plus au repos avant l'engagement");
                Assert.False(a.World.RestWanted);
                a.Advance(0.05);   // le pont envoie restEnd avant le tick suivant
                Assert.False(a.Combat.Rested);
            }
        }
        Assert.True(engagedSeen, "le sanglier n'est pas revenu");
        Assert.InRange(a.World.QuietTicks, 0, 2);
    }

    [Fact]
    public void Dans_un_dessous_la_mine()
    {
        AdventureSession a = Open("zone.mine_galeries", "mine_galeries", 22010, ("bandit_mine_galerie1", 0, 10, 3, Never));
        Assert.True(a.World.Definition!.Underground);
        Assert.True(Kill(a, "bandit_mine_galerie1"), "le Bastion est tombé");
        Rests(a);
    }

    [Fact]
    public void Dans_l_Envers()
    {
        AdventureSession a = Open("zone.envers_vallons", "envers_vallons", 22010, ("loup_echo_envers1", 1656, -462, 3, Never));
        Assert.True(a.Map.Envers);
        Assert.True(Kill(a, "loup_echo_envers1"), "le Bastion est tombé");
        Rests(a);
    }

    [Fact]
    public void Pas_de_repos_a_l_etape_boire_du_reveil()
    {
        // Le joueur doit pouvoir boire sa potion (le moteur la refuse à PV pleins) : pas de repos tant que le réveil attend ce geste.
        (double x, double z) = Start();
        SavedCharacter hero = V11TestData.Hero(0, new ItemStack("item.potion_de_soin", 2))
            .WithStory(new SavedStory(quests: new Dictionary<string, QuestProgress>(StringComparer.Ordinal) { ["quest.reveil"] = new QuestProgress("boire") }));
        AdventureSession a = Open("zone.vallons", "vallons", hero, ("sanglier5", x, z - Boar, 30, Never));
        Assert.True(Kill(a, "sanglier5"), "le Bastion est tombé");
        a.Combat.SetMove(0, 0);
        long hurt = Me(a).Health!.Value;
        Assert.True(hurt < Me(a).MaxHealth);
        for (int i = 0; i < 20 * 10; i++) a.Advance(0.05);
        Assert.True(a.World.QuietTicks > a.World.RestDelayTicks);
        Assert.False(a.World.RestWanted);
        Assert.False(a.Combat.Rested);
        Assert.Equal(hurt, Me(a).Health);
        // Il boit : l'étape passe, et le repos reprend son compte (le soin n'est pas un coup).
        Assert.True(a.Drink());
        for (int i = 0; i < 4; i++) a.Advance(0.05);
        Assert.True(Me(a).Health > hurt);
        if (Me(a).Health < Me(a).MaxHealth)
        {
            Assert.True(a.World.RestWanted);
            a.Advance(0.05);
            Assert.True(a.Combat.Rested);
        }
    }

    [Fact]
    public void Potion_bue_avant_la_chute_elle_est_partie_refusee_elle_reste_et_le_motif_s_affiche()
    {
        // Défaut 10 de l'essai joué du 10 décembre 2026 (soir) : « P appuyée à 65 PV juste avant la seconde chute : le sac montrait encore
        // 2 potions après la reprise. Bue trop tard, ou rendue avec la chute ? » Vérifié : une potion que le moteur a bue quitte le sac pour
        // de bon (la chute ne la rend pas) ; une potion refusée (recharge partagée de 20 s après la précédente) n'est pas bue et reste au sac
        // — avant la V3.16, sans un mot.
        (double x, double z) = Start();
        SavedCharacter hero = V11TestData.Hero(0, new ItemStack("item.potion_de_soin", 3));
        AdventureSession a = Open("zone.vallons", "vallons", hero, ("sanglier5", x + 3, z, 200, Never));
        Assert.Equal(3, a.World.Inventory.Count("item.potion_de_soin"));
        bool drunk = false, refused = false;
        for (int i = 0; i < 20 * 60 && !a.World.IsDefeated; i++)
        {
            CombatantView me = Me(a);
            if (!drunk && me.Health < me.MaxHealth)
            {
                Assert.True(a.Drink());
                drunk = true;
                a.DrainMessages();
                a.Advance(0.05);
                Assert.Equal(2, a.World.Inventory.Count("item.potion_de_soin"));   // bue : partie du sac au tick même
                continue;
            }
            if (drunk && !refused && me.Health < me.MaxHealth)
            {
                // Blessé de nouveau avant la fin de la recharge partagée (20 s) : refusée, avec son motif ; rien ne change.
                a.DrainMessages();
                Assert.False(a.Drink());
                Assert.Contains(a.DrainMessages(), m => m.StartsWith("Trop tôt pour boire encore", StringComparison.Ordinal));
                Assert.Equal(2, a.World.Inventory.Count("item.potion_de_soin"));
                refused = true;
            }
            a.Advance(0.05);
        }
        Assert.True(drunk && refused);
        Assert.True(a.World.IsDefeated);
        Assert.True(a.Continue());
        a.Advance(0.05);
        Assert.Equal(2, a.World.Inventory.Count("item.potion_de_soin"));   // la chute ne rend pas la potion bue, et ne prend pas les autres
    }

    [Fact]
    public void Mort_pas_de_repos_et_la_reprise_rend_les_PV()
    {
        (double x, double z) = Start();
        AdventureSession a = Open("zone.vallons", "vallons", 0, ("sanglier5", x, z - Boar, 60, Never));
        // Le Bastion ne se défend pas : il tombe.
        for (int i = 0; i < 20 * 120 && !a.World.IsDefeated; i++) a.Advance(0.05);
        Assert.True(a.World.IsDefeated);
        Assert.False(a.World.RestWanted);
        Assert.Equal(0, a.World.QuietTicks);
        Assert.True(a.Continue());
        a.Advance(0.05);
        Assert.Equal(Me(a).MaxHealth, Me(a).Health);
        Assert.False(a.World.RestWanted);   // PV pleins : rien à reposer
    }
}
