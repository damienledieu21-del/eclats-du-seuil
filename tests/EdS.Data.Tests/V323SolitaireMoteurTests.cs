using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Scenarios;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23 (le Grand Solitaire à l'écran) : moteur 0.38.0, journal au format 32, scénarios en schéma 26, instantané au format 13 :
/// l'<b>anneau</b> (<c>shape: "ring"</c>, <c>innerRadius</c> : le centre est sûr), le <b>cercle en disques</b> (<c>discs</c> : décalage en
/// avant et sur le côté, délai propre ; un impact et une ligne <c>attackLanded</c> par disque, avec son rang) et la <b>route</b> d'un ennemi
/// (<c>behavior.route</c> : il la suit point après point, attend où on le lui dit, ne la quitte pas pour poursuivre). Scénario de référence
/// <c>scenarios/espace_solitaire.json</c>, figé dans <c>Fixtures/reference-0.40.0-contenu-0.6.0-regles-0.19.0</c> ; les autres journaux de
/// la référence 0.37.0 gardent leurs corps.
/// </summary>
[Trait("Category", "Regression")]
[Trait("Category", "Scenario")]
public class V323SolitaireMoteurTests
{
    private const string Name = "espace_solitaire";
    private const string Latest = "reference-0.40.0-contenu-0.6.0-regles-0.19.0", Previous = "reference-0.37.0-contenu-0.6.0-regles-0.19.0";

    /// <summary>
    /// Empreinte du journal figé du scénario du Grand Solitaire, documentée dans MOTEUR.md : format 33 (moteur 0.40.0, V3.23.9 : seul
    /// l'en-tête change ; moteur 0.39.0 : bc337807… ; format 32 : 7e182ce1…).
    /// </summary>
    public const string Fingerprint = "15ba869ddcda390f11dc4ded6de2df1c4e5d849156cf573a0fdb402f1c83d850";

    private static string Fixture(string dir, string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", dir, name + ".jsonl");

    private static JsonObject Json() => JsonNode.Parse(File.ReadAllText(ScenarioPath(Name)))!.AsObject();

    private static ScenarioLoadResult Read(JsonObject root) => ScenarioJsonReader.Read(root.ToJsonString(), ShippedData);

    private static CombatSetup Load(JsonObject? root = null)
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

    private static JsonElement[] Events(IEnumerable<string> lines) => lines.Skip(1).Select(l => JsonDocument.Parse(l).RootElement).ToArray();

    private static string Kind(JsonElement e) => e.GetProperty("event").GetString()!;

    private static JsonObject Aurochs(JsonObject root) => root["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "aurochs")!.AsObject();

    private static JsonObject Attack(JsonObject root, string id) => Aurochs(root)["attacks"]!.AsArray().Single(a => (string)a!["id"]! == id)!.AsObject();

    private static string FirstError(JsonObject root)
    {
        ScenarioLoadResult r = Read(root);
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    [Fact]
    public void Versions_du_moteur_du_journal_des_scenarios_et_de_l_instantane()
    {
        Assert.Equal(("0.40.0", 33, 27, 13), (CombatEngine.Version, CombatEngine.LogFormatVersion, ScenarioValidator.CurrentSchemaVersion, CombatSnapshot.FormatVersion));
        Assert.Equal("ring", AttackShapeIds.Of(AttackShape.Ring));
        Assert.True(AttackShapeIds.Shapes.TryGetValue("ring", out AttackShape ring) && ring == AttackShape.Ring);
    }

    [Fact]
    public void Reference_figee_identique_rejouee_et_empreinte()
    {
        string path = Fixture(Latest, Name);
        string[] frozen = File.ReadAllLines(path);
        Assert.Equal(frozen, Simulate(Load()));
        Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(frozen, ShippedData).Status);
        Assert.Equal(Fingerprint, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant());
        JsonElement[] events = Events(frozen);
        // (Les instantanés de ce scénario, relus et continués à l'identique à chaque tick, sont vérifiés par Lot114dSnapshotDataTests.)
        // Le piétinement : deux disques, le second 0,8 s (16 ticks) après le premier.
        JsonElement trample = events.First(e => Kind(e) == "attackStarted" && e.GetProperty("attack").GetString() == "pietinement");
        long[] ticks = trample.GetProperty("discs").EnumerateArray().Select(d => d.GetProperty("impactTick").GetInt64()).ToArray();
        Assert.Equal(new[] { trample.GetProperty("impactTick").GetInt64(), trample.GetProperty("impactTick").GetInt64() + 16 }, ticks);
        var landed = events.Where(e => Kind(e) == "attackLanded" && e.GetProperty("attack").GetString() == "pietinement").Take(2).ToArray();
        Assert.Equal(new[] { 0, 1 }, landed.Select(e => e.GetProperty("disc").GetInt32()));
        Assert.Equal(ticks, landed.Select(e => e.GetProperty("tick").GetInt64()));
        // L'anneau : le pantin au centre n'est jamais touché, celui de l'anneau l'est à chaque fois.
        var rings = events.Where(e => Kind(e) == "attackLanded" && e.GetProperty("attack").GetString() == "anneau").ToArray();
        Assert.NotEmpty(rings);
        Assert.All(rings, r =>
        {
            string[] t = r.GetProperty("targets").EnumerateArray().Select(x => x.GetString()!).ToArray();
            Assert.Contains("pantin_anneau", t);
            Assert.DoesNotContain("pantin_centre", t);
            Assert.False(r.TryGetProperty("disc", out _));
        });
        JsonElement ringStart = events.First(e => Kind(e) == "attackStarted" && e.GetProperty("attack").GetString() == "anneau");
        Assert.Equal((26m, 9m), (ringStart.GetProperty("radius").GetDecimal(), ringStart.GetProperty("innerRadius").GetDecimal()));
        // Les éclats : trois disques, sur la cible puis décalés, 0,3 s d'écart.
        JsonElement shards = events.First(e => Kind(e) == "attackStarted" && e.GetProperty("attack").GetString() == "eclats");
        Assert.Equal(3, shards.GetProperty("discs").GetArrayLength());
        // La route : il atteint (16 ; 0), y attend, puis gagne (16 ; 10), sans jamais poursuivre le Bastion.
        var moves = events.Where(e => Kind(e) == "moved").SelectMany(e => e.GetProperty("combatants").EnumerateArray())
            .Where(c => c.GetProperty("combatant").GetString() == "aurochs")
            .Select(c => (X: c.GetProperty("position")[0].GetDecimal(), Z: c.GetProperty("position")[1].GetDecimal())).ToList();
        Assert.All(moves, m => Assert.True(m.X >= 8m && m.X <= 16.1m && m.Z >= -0.1m && m.Z <= 10.1m, m.ToString()));
        Assert.True(Math.Abs(moves[^1].X - 16m) < 0.31m && Math.Abs(moves[^1].Z - 10m) < 0.31m, moves[^1].ToString());
    }

    [Fact]
    public void Autres_journaux_de_la_reference_0_37_0_meme_corps()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Fixtures", Previous);
        string[] names = Directory.GetFiles(dir, "*.jsonl").Select(f => Path.GetFileNameWithoutExtension(f)!).ToArray();
        Assert.True(names.Length >= 14);
        foreach (string name in names)
        {
            string[] before = File.ReadAllLines(Fixture(Previous, name)), after = File.ReadAllLines(Fixture(Latest, name));
            Assert.Equal(before.Skip(1), after.Skip(1));
            Assert.Contains("\"formatVersion\":33", after[0]);
            Assert.Contains("\"engineVersion\":\"0.40.0\"", after[0]);
            Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(after, ShippedData).Status);
            Assert.Equal(ReplayStatus.Refused, CombatLogReplayer.Replay(before, ShippedData).Status);   // journal historique : autre moteur
        }
    }

    [Fact]
    public void Formes_invalides_refusees_au_chemin_precis()
    {
        const string A = "$.data.combatants[1]";
        Assert.Equal(A + ".attacks[1].innerRadius", FirstError(Modify(r => Attack(r, "anneau")["innerRadius"] = 30)));
        Assert.Equal(A + ".attacks[1].innerRadius", FirstError(Modify(r => Attack(r, "anneau").Remove("innerRadius"))));
        Assert.Equal(A + ".attacks[0].innerRadius", FirstError(Modify(r => Attack(r, "pietinement")["innerRadius"] = 2)));
        Assert.Equal(A + ".attacks[1].discs", FirstError(Modify(r => Attack(r, "anneau")["discs"] = new JsonArray(new JsonObject { ["offset"] = new JsonArray(1, 1) }))));
        Assert.Equal(A + ".attacks[0].discs[1].delayMs", FirstError(Modify(r => Attack(r, "pietinement")["discs"]![1]!["delayMs"] = 810)));
        Assert.Equal(A + ".attacks[0].discs[0].offset", FirstError(Modify(r => Attack(r, "pietinement")["discs"]![0]!.AsObject().Remove("offset"))));
        Assert.Equal(A + ".behavior.route[0].waitMs", FirstError(Modify(r => Aurochs(r)["behavior"]!["route"]![0]!["waitMs"] = 2010)));
        Assert.Equal(A + ".behavior.route[1].at", FirstError(Modify(r => Aurochs(r)["behavior"]!["route"]![1]!["at"] = new JsonArray(90, 0))));
        Assert.Equal(A + ".behavior.route", FirstError(Modify(r => { Aurochs(r)["behavior"]!["flee"] = true; Aurochs(r)["behavior"]!["minRange"] = 1; })));
        var many = new JsonArray();
        for (int i = 0; i < 9; i++) many.Add(new JsonObject { ["offset"] = new JsonArray(0, i) });
        Assert.Contains(Read(Modify(r => Attack(r, "pietinement")["discs"] = many)).Report.Errors, e => e.Path.Contains("discs", StringComparison.Ordinal));
    }

    /// <summary>Une attaque sans forme (historique) : sans annonce, ni dimensions, ni centre, ni maintien.</summary>
    private static void Shapeless(JsonObject attack)
    {
        foreach (string f in new[] { "shape", "telegraphMs", "radius", "center", "holdPosition" }) attack.Remove(f);
    }

    private static IEnumerable<string> Paths(JsonObject root) => Read(root).Report.Errors.Select(e => e.Path);

    [Fact]
    public void Revue_Codex_combinaisons_incoherentes_des_champs_du_moteur_0_38_refusees_avant_le_premier_tick()
    {
        // Revue Codex de la PR #370 (P2) : chaque champ ajouté par le moteur 0.38.0 (anneau, disques, route) dans une combinaison incohérente
        // est refusé par le validateur unique, au chemin du champ, avant le premier tick (le scénario n'est jamais simulé).
        const string A = "$.data.combatants[1]";
        // Sans forme : ni disques (le cas de la revue : le moteur lisait un rayon absent), ni rayon intérieur.
        Assert.Equal(A + ".attacks[2].discs", FirstError(Modify(r => Shapeless(Attack(r, "eclats")))));
        Assert.Equal(A + ".attacks[2].discs", FirstError(Modify(r => { Shapeless(Attack(r, "eclats")); Attack(r, "eclats")["discs"] = new JsonArray(new JsonObject { ["offset"] = new JsonArray(0, 0) }); })));
        Assert.Equal(A + ".attacks[1].innerRadius", FirstError(Modify(r => Shapeless(Attack(r, "anneau")))));
        // Disques sur une autre forme qu'un cercle (anneau : test plus haut ; cône ici).
        Assert.Equal(A + ".attacks[2].discs", FirstError(Modify(r =>
        {
            JsonObject e = Attack(r, "eclats");
            e["shape"] = "cone";
            e.Remove("radius");
            e["range"] = 6;
            e["angle"] = 90;
        })));
        // Disques hors bornes : décalage, délai.
        Assert.Equal(A + ".attacks[2].discs[1].offset", FirstError(Modify(r => Attack(r, "eclats")["discs"]![1]!["offset"] = new JsonArray(400, 0))));
        Assert.Equal(A + ".attacks[2].discs[2].delayMs", FirstError(Modify(r => Attack(r, "eclats")["discs"]![2]!["delayMs"] = 10_050)));
        // Rayon intérieur hors des bornes techniques.
        Assert.Contains(A + ".attacks[1].innerRadius", Paths(Modify(r => Attack(r, "anneau")["innerRadius"] = 0)));
        // Route : avec une errance, une fuite (test plus haut), le cercle autour de la cible, un compagnon ; trop de points.
        Assert.Contains(A + ".behavior.encircle", Paths(Modify(r => Aurochs(r)["behavior"]!["encircle"] = true)));
        Assert.Contains(A + ".behavior.route", Paths(Modify(r =>
        {
            JsonObject b = Aurochs(r)["behavior"]!.AsObject();
            b["aggroRange"] = 4;
            b["wander"] = new JsonObject { ["style"] = "graze", ["radius"] = 3, ["pace"] = 0.25, ["legMs"] = 10000, ["pauseMs"] = new JsonArray(4000, 8000), ["group"] = "aurochs" };
        })));
        Assert.Contains(A + ".behavior.route", Paths(Modify(r =>
        {
            JsonObject aurochs = Aurochs(r);
            aurochs["team"] = "joueurs";
            aurochs.Remove("target");
            aurochs["companion"] = new JsonObject { ["owner"] = "bastion", ["bond"] = 0, ["followDistance"] = 1.5, ["leash"] = 10, ["bondWindowMs"] = 3000,
                ["coordinatedGain"] = 10, ["protectGain"] = 5 };
        })));
        var points = new JsonArray();
        for (int i = 0; i < 33; i++) points.Add(new JsonObject { ["at"] = new JsonArray(10, 0) });
        Assert.Contains(A + ".behavior.route", Paths(Modify(r => Aurochs(r)["behavior"]!["route"] = points)));
        // Aucune de ces formes ne passe : le scénario n'a jamais de mise en place.
        Assert.Null(Read(Modify(r => Shapeless(Attack(r, "eclats")))).Setup);
    }

    private static JsonObject Modify(Action<JsonObject> change)
    {
        JsonObject root = Json();
        change(root);
        return root;
    }

    [Fact]
    public void Anneau_touche_la_bande_jamais_le_centre()
    {
        var ring = new AttackZone(AttackShape.Ring, 0, 0, 0, 0, Fixed.FromInt(26).Raw, innerReach: Fixed.FromInt(9).Raw);
        long r = Fixed.FromRatio(1, 2).Raw;
        Assert.False(ring.Touches(0, 0, r));
        Assert.False(ring.Touches(Fixed.FromInt(8).Raw, 0, r));                          // entièrement dans le disque intérieur
        Assert.True(ring.Touches(Fixed.FromRatio(17, 2).Raw + 2, 0, r));                // l'emprise mord sur l'anneau
        Assert.True(ring.Touches(Fixed.FromInt(20).Raw, 0, r));
        Assert.True(ring.Touches(Fixed.FromRatio(53, 2).Raw, 0, r));                     // au bord extérieur
        Assert.False(ring.Touches(Fixed.FromInt(27).Raw, 0, r));
        // Une emprise trop grande pour le centre sûr est toujours touchée à l'intérieur du rayon.
        Assert.True(ring.Touches(0, 0, Fixed.FromInt(10).Raw));
        Assert.InRange(AttackZone.EscapeDistance(AttackShape.Ring, Fixed.FromInt(26).Raw, 0, 0, r, Fixed.FromInt(9).Raw), Fixed.FromRatio(17, 2).Raw + r, Fixed.FromRatio(17, 2).Raw + r + 1);
    }

    [Fact]
    public void Revue_Codex_plan_des_routes_sans_effet_avant_la_reservation()
    {
        // Revue Codex de la PR #370 (P1) : le plan des routes ne modifie rien (l'état n'avance qu'après la réservation du coût de la phase,
        // dans RunMovement : un budget épuisé laisse la route telle quelle). L'instantané (rang, début d'attente) est le même avant et après
        // le plan ; le plan, quand il avance, est ce que le tick applique.
        var engine = new CombatEngine(Load(), new MemoryCombatLog());
        bool waited = false, last = false;
        while (!engine.IsFinished && engine.CurrentTick < 600)
        {
            string before = engine.Snapshot().Text;
            Assert.NotNull(engine.PlanRoutes(engine.CurrentTick));
            Assert.Equal(before, engine.Snapshot().Text);
            waited |= System.Text.RegularExpressions.Regex.IsMatch(before, "\"routeIndex\":0,\"routeArrivedTick\":[0-9]");
            last |= before.Contains("\"routeIndex\":2", StringComparison.Ordinal);
            engine.Step();
        }
        Assert.True(waited && last, "la route n'a pas été suivie jusqu'au bout");
    }

    /// <summary>L'aurochs immobile (ni route ni vitesse), avec l'anneau seul, centré sur lui ou sur sa cible.</summary>
    private static JsonObject RingOnly(string center)
    {
        JsonObject root = Json();
        JsonObject aurochs = Aurochs(root);
        aurochs.Remove("behavior");
        aurochs.Remove("speed");
        JsonObject ring = Attack(root, "anneau");
        ring["center"] = center;
        aurochs["attacks"] = new JsonArray(ring.DeepClone());
        return root;
    }

    [Theory]
    [InlineData("self")]
    [InlineData("target")]
    public void Revue_Codex_instantane_restaure_pendant_l_annonce_d_un_anneau(string center)
    {
        // Revue Codex de la PR #370 (P2) : l'anneau est rond ; un instantané pris pendant son annonce (assaillant immobile, anneau sur lui ou
        // sur une cible distante de 8 m) est relu et réécrit à l'identique, à chaque tick.
        CombatSetup setup = Load(RingOnly(center));
        var engine = new CombatEngine(setup, new MemoryCombatLog());
        int announcing = 0;
        while (!engine.IsFinished && engine.CurrentTick < 300)
        {
            string text = engine.Snapshot().Text;
            if (text.Contains("\"attack\":\"anneau\"", StringComparison.Ordinal)) announcing++;
            Assert.Equal(text, CombatEngine.Restore(engine.CompletedSetup(), CombatSnapshot.Parse(text), NullCombatLog.Instance).Snapshot().Text);
            engine.Step();
        }
        Assert.True(announcing > 0, "aucun instantané pendant l'annonce de l'anneau");
    }

    [Fact]
    public void Revue_Codex_ennemi_parti_pendant_son_attente_instantane_relu_apres_l_echeance()
    {
        // Revue Codex de la PR #370 (P2) : parti pendant son attente à un point de route, l'aurochs garde son début d'attente (PlanRoutes
        // ne le fait plus avancer) ; l'instantané reste relu et réécrit à l'identique bien après la fin de l'attente (40 ticks).
        var probe = new CombatEngine(Load(), new MemoryCombatLog());
        long arrived = -1;
        while (!probe.IsFinished && arrived < 0)
        {
            var m = System.Text.RegularExpressions.Regex.Match(probe.Snapshot().Text, "\"routeIndex\":0,\"routeArrivedTick\":([0-9]+)");
            if (m.Success) arrived = long.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            else probe.Step();
        }
        Assert.True(arrived > 0, "l'aurochs n'attend jamais");
        JsonObject root = Json();
        root["data"]!["commands"]!.AsArray().Add(new JsonObject { ["atMs"] = checked((arrived + 5) * 50), ["actor"] = "aurochs", ["action"] = "leave" });
        // Une borne des bêtes, immobile et sans PV comptés, garde le combat ouvert après le départ de l'aurochs.
        root["data"]!["combatants"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "borne", ["type"] = "dummy", ["team"] = "betes", ["initiative"] = 0, ["armor"] = 0, ["magicResistance"] = 0,
            ["position"] = new JsonArray(-20, -20), ["facing"] = new JsonArray(1, 0), ["radius"] = 0.5,
        });
        CombatSetup setup = Load(root);
        var engine = new CombatEngine(setup, new MemoryCombatLog());
        int afterDeadline = 0;
        while (!engine.IsFinished && engine.CurrentTick < arrived + 80)
        {
            string text = engine.Snapshot().Text;
            if (engine.CurrentTick > arrived + 41)
            {
                Assert.True(engine.View("aurochs").HasLeft);
                Assert.Contains($"\"routeArrivedTick\":{arrived}", text);
                afterDeadline++;
            }
            Assert.Equal(text, CombatEngine.Restore(engine.CompletedSetup(), CombatSnapshot.Parse(text), NullCombatLog.Instance).Snapshot().Text);
            engine.Step();
        }
        Assert.True(afterDeadline > 0, "aucun instantané après l'échéance de l'attente");
    }

    [Fact]
    public void Revue_Codex_route_d_un_seul_point_a_sa_place_l_ennemi_reste_arrete()
    {
        // Revue Codex de la PR #370 (P2) : une route d'assaut coupée dès son premier point devient un seul point, la place de la forme :
        // route finie, elle reste arrêtée (tournée vers sa cible) au lieu de poursuivre ; le moteur ne change pas.
        JsonObject root = Json();
        Aurochs(root)["behavior"]!["route"] = new JsonArray(new JsonObject { ["at"] = new JsonArray(8, 0) });
        var events = Events(Simulate(Load(root)));
        var moves = events.Where(e => Kind(e) == "moved").SelectMany(e => e.GetProperty("combatants").EnumerateArray())
            .Where(c => c.GetProperty("combatant").GetString() == "aurochs").ToList();
        Assert.Empty(moves);   // le Bastion est à 8 m, au-delà de sa portée (1 m) : sans route, il le poursuivrait
        JsonObject chase = Json();
        Aurochs(chase).Remove("behavior");
        Aurochs(chase)["behavior"] = new JsonObject { ["maxRange"] = 1 };
        Assert.Contains(Events(Simulate(Load(chase))).Where(e => Kind(e) == "moved").SelectMany(e => e.GetProperty("combatants").EnumerateArray()),
            c => c.GetProperty("combatant").GetString() == "aurochs");
        // La route d'assaut : coupée au premier point hors de l'aire, elle tient en la place de la forme.
        var space = new EdS.Domain.Space.CombatSpace(new GroundVector(Fixed.FromInt(-10), Fixed.FromInt(-10)), new GroundVector(Fixed.FromInt(10), Fixed.FromInt(10)));
        var stop = new GroundVector(Fixed.FromInt(3), Fixed.FromInt(4));
        var cut = EdS.World.WorldSession.AssaultRoute(new[] { (new GroundVector(Fixed.FromInt(50), Fixed.Zero), false), (new GroundVector(Fixed.Zero, Fixed.Zero), true) }, space, 30_000, stop);
        Assert.Equal(stop, Assert.Single(cut).Position);
        Assert.Equal(0, cut[0].WaitMs);
        var kept = EdS.World.WorldSession.AssaultRoute(new[] { (new GroundVector(Fixed.FromInt(5), Fixed.Zero), true), (new GroundVector(Fixed.FromInt(50), Fixed.Zero), false) }, space, 30_000, stop);
        Assert.Equal((Fixed.FromInt(5), 30_000L), (Assert.Single(kept).Position.X, kept[0].WaitMs));
    }

    [Fact]
    public void Revue_Codex_zone_deux_compagnons_par_Join_un_meurt_un_troisieme_entre_relu_et_rejoue()
    {
        // Revue Codex de la PR #370 (P2) : dans une zone, deux compagnons entrent par Join, l'un meurt, un troisième entre : le combat complété
        // (en-tête sans champ nouveau) se valide, se simule et se rejoue à l'identique ; la limite est contrôlée à l'arrivée (RunArrivals, Join).
        CombatSetup scenario = ScenarioJsonReader.ReadFile(ScenarioPath("espace_compagnon"), ShippedData).Setup!;
        AssailantSetup nyx = scenario.Combatants.OfType<AssailantSetup>().Single(c => c.Id == "nyx");
        var zone = new CombatSetup(scenario.Seed, scenario.DurationMs, scenario.Stats, scenario.Damage, scenario.Progression, scenario.Combat,
            scenario.Combatants.Where(c => c.Id != "nyx"), scenario.Commands.Where(c => c.Actor != "nyx" && c.Companion != "nyx"), scenario.Data, scenario.Space,
            zone: true, scenario.Truces);
        Assert.Empty(zone.Validate());
        AssailantSetup As(string id, string x, string z, long health, long arrivalMs) => new(id, nyx.Team, nyx.Armor, nyx.MagicResistance, null, nyx.FirstAttackMs,
            nyx.IntervalMs, nyx.Attacks, nyx.Initiative, nyx.StatusResistance, nyx.Triggers, health,
            new CombatantPlacement(new GroundVector(Fixed.Parse(x), Fixed.Parse(z)), nyx.Placement!.Radius, nyx.Placement.Facing, nyx.Placement.Speed),
            arrivalMs, nyx.Behavior, null, nyx.Companion);
        var engine = new CombatEngine(zone, new MemoryCombatLog());
        engine.Join(As("a", "0.5", "0.5", 1, 0));   // près du loup, un seul PV
        engine.Join(As("b", "-5", "1.5", 800, 0));
        CombatantSetup third = As("c", "-5", "-1.5", 800, 0);
        Assert.Contains("déjà 2 compagnons", Assert.Throws<ArgumentException>(() => engine.Join(third)).Message);   // trois en même temps : refusé
        while (!engine.IsFinished && !engine.View("a").IsDead) engine.Step();
        Assert.True(engine.View("a").IsDead, "« a » n'est pas tombé");
        engine.Join(As("c", "-5", "-1.5", 800, engine.CurrentTick * engine.TickMilliseconds));
        engine.Step();
        Assert.True(engine.View("c").IsPresent);
        CombatSetup completed = engine.CompletedSetup();
        Assert.Empty(completed.Validate());
        var log = new MemoryCombatLog();
        CombatEngine.Run(completed, log);
        Assert.DoesNotContain(log.Lines, l => l.Contains("\"reason\":\"companions\"", StringComparison.Ordinal));
        Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(log.Lines.ToArray(), ShippedData).Status);
    }

    [Fact]
    public void Revue_Codex_ennemi_sur_route_pas_encore_engage_instantane_relu_a_chaque_tick()
    {
        // Revue Codex de la PR #370 (P2) : un ennemi avec route et distance d'engagement, loin de ses adversaires, marche sur sa route sans
        // être engagé : ses pas et son orientation sont admis par les contrôles de l'instantané (relu et réécrit à l'identique à chaque tick).
        JsonObject root = Json();
        Aurochs(root)["behavior"]!["aggroRange"] = 2;
        CombatSetup setup = Load(root);
        var engine = new CombatEngine(setup, new MemoryCombatLog());
        GroundVector start = engine.View("aurochs").Position!.Value;
        bool walkedUnengaged = false;
        while (!engine.IsFinished && engine.CurrentTick < 400)
        {
            string text = engine.Snapshot().Text;
            Assert.Equal(text, CombatEngine.Restore(engine.CompletedSetup(), CombatSnapshot.Parse(text), NullCombatLog.Instance).Snapshot().Text);
            engine.Step();
            CombatantView v = engine.View("aurochs");
            if (!v.Engaged && v.Position != start) walkedUnengaged = true;
        }
        Assert.True(walkedUnengaged, "l'aurochs n'a pas marché sur sa route avant d'être engagé");
    }

    [Fact]
    public void Revue_Codex_releve_des_degats_par_source_et_cible_du_tick()
    {
        // Revue Codex de la PR #370 (P2) : le relevé du moteur (DealtLastTick) attribue chaque coup à sa source et à sa cible ; par source, il
        // somme exactement la hausse de ses dégâts infligés au tick ; chaque entrée a son événement de dégâts au journal (même tick, même
        // source, même cible). Il n'entre ni dans le journal ni dans l'instantané : les journaux figés ne changent pas.
        CombatSetup setup = ScenarioJsonReader.ReadFile(ScenarioPath("espace_compagnon"), ShippedData).Setup!;
        var log = new MemoryCombatLog();
        var engine = new CombatEngine(setup, log);
        var seen = new HashSet<(string, string)>();
        var before = setup.Combatants.ToDictionary(c => c.Id, c => 0L);
        while (!engine.IsFinished)
        {
            long tick = engine.CurrentTick;
            int lines = log.Lines.Count;
            engine.Step();
            var events = log.Lines.Skip(lines).Select(l => JsonDocument.Parse(l).RootElement)
                .Where(e => e.TryGetProperty("event", out JsonElement k) && (k.GetString() == "damage" || k.GetString() == "dotDamage") && e.GetProperty("tick").GetInt64() == tick)
                .Select(e => (e.GetProperty("source").GetString(), e.GetProperty("target").GetString())).ToHashSet();
            foreach (DealtDamage d in engine.DealtLastTick)
            {
                Assert.True(d.Amount > 0);
                Assert.Contains((d.Source, d.Target), events);
                seen.Add((d.Source, d.Target));
            }
            if (engine.IsFinished) break;
            foreach (string id in engine.CombatantIds)
            {
                long now = engine.View(id).Counters.DamageDealt;
                Assert.Equal(now - before[id], engine.DealtLastTick.Where(d => d.Source == id).Sum(d => d.Amount));
                before[id] = now;
            }
            // Le relevé n'entre pas dans l'instantané : une reprise donne le même texte, relevé vide.
            Assert.Equal(engine.Snapshot().Text, CombatEngine.Restore(engine.CompletedSetup(), engine.Snapshot(), NullCombatLog.Instance).Snapshot().Text);
        }
        Assert.Contains(seen, x => x.Item1 == "bastion");
        Assert.Contains(seen, x => x.Item1 == "nyx");   // le compagnon, attribué à lui-même
        Assert.Equal(File.ReadAllLines(Fixture(Latest, "espace_compagnon")), log.Lines);   // journal inchangé
        // Attribution d'une forme : le personnage seul (point faible), ou avec ses compagnons (participation).
        var dealt = new[] { new DealtDamage("bastion", "loup_a", 40), new DealtDamage("nyx", "forme", 30), new DealtDamage("bastion", "forme", 12),
            new DealtDamage("autre", "forme", 7) };
        Func<string, string?> owner = id => id == "nyx" ? "bastion" : null;
        Assert.Equal(12, EdS.World.WorldSession.DealtTo(dealt, "forme", "bastion", null));
        Assert.Equal(42, EdS.World.WorldSession.DealtTo(dealt, "forme", "bastion", owner));
        Assert.Equal(0, EdS.World.WorldSession.DealtTo(dealt.Where(d => d.Source != "bastion" || d.Target != "forme"), "forme", "bastion", null));   // coup ailleurs + compagnon sur la forme : pas de bonus
    }
}
