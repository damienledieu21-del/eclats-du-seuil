using EdS.Data.Allies;
using EdS.Data.Story;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23 (2e PR) : le Grand Solitaire complété dans la partie : combat pendant l'assaut (la forme suit sa route d'assaut, moteur 0.38.0),
/// points faibles, dégâts laissés au village et leur réparation, occurrence en cours gardée dans la sauvegarde v38 ; et la troupe des
/// compagnons dans les sessions de la partie (chantier 29 du plan alpha).
/// </summary>
[Trait("Category", "World")]
public class V323SolitaireMondeTests
{
    internal static readonly Lazy<CompanionCatalog> Companions = new(() =>
        CompanionJsonReader.ReadFile(CompanionJsonReader.PathIn(DataDirectory), Book(Zone())).Catalog!);

    private static IEnumerable<WorldBossNoticeKind> Kinds(WorldSession w) => w.WorldBossNotices.Select(n => n.Kind);

    [Fact]
    public void Donnees_schema_3_points_faibles_noms_et_reparations()
    {
        WorldBossDefinition b = GrandSolitaireMondeTests.Boss;
        Assert.Equal(new[] { "sutures", "plaque", "joint_de_la_crete" }, b.WeakPoints.Select(w => w.Id));
        Assert.Equal(new[] { WeakPointArc.Flank, WeakPointArc.Rear, WeakPointArc.Front }, b.WeakPoints.Select(w => w.Arc));
        foreach (WorldBossTarget t in b.Targets)
            foreach (WorldBossObjective o in t.Objectives)
            {
                Assert.Equal("text.worldboss.objective." + o.Id, o.Name);
                Assert.NotNull(o.Repair);
                Assert.NotEmpty(o.Repair!.Items);
            }
    }

    [Fact]
    public void Cote_de_frappe_face_flanc_dos()
    {
        var at = new GroundVector(Fixed.Zero, Fixed.Zero);
        var east = new GroundVector(Fixed.One, Fixed.Zero);
        Assert.Equal(WeakPointArc.Front, WorldSession.SideOf(at, east, new GroundVector(Fixed.FromInt(5), Fixed.FromInt(1))));
        Assert.Equal(WeakPointArc.Rear, WorldSession.SideOf(at, east, new GroundVector(Fixed.FromInt(-5), Fixed.FromInt(-1))));
        Assert.Equal(WeakPointArc.Flank, WorldSession.SideOf(at, east, new GroundVector(Fixed.Zero, Fixed.FromInt(5))));
        Assert.Equal(WeakPointArc.Flank, WorldSession.SideOf(at, east, new GroundVector(Fixed.FromInt(1), Fixed.FromInt(-5))));
    }

    [Fact]
    public void Assaut_la_forme_engagee_suit_sa_route_d_assaut_sans_se_degager()
    {
        (WorldBossOccurrence occ, string safePoint) = OnHisWayForTest();
        WorldSession w = GrandSolitaireMondeTests.Open(safePoint: safePoint);
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        long t = e.AppearMs;
        while (w.WorldBossForm("grand_solitaire") is null && t < e.LimitAtMs) GrandSolitaireMondeTests.At(w, t += 1000);
        string before = w.WorldBossForm("grand_solitaire")!;
        Assert.NotNull(before);
        GrandSolitaireMondeTests.At(w, e.LimitAtMs + 1000);
        Assert.Equal(WorldBossStage.Assault, e.Stage);
        Assert.DoesNotContain(WorldBossNoticeKind.Disengaged, Kinds(w));
        w.Step();   // l'ancienne forme part, celle de l'assaut entre à sa place
        string assault = w.WorldBossForm("grand_solitaire")!;
        Assert.NotEqual(before, assault);
        Assert.True(e.Engaged);
        Assert.DoesNotContain(WorldBossNoticeKind.Disengaged, Kinds(w));
        IReadOnlyList<(GroundVector At, bool Objective)> ahead = e.AssaultAhead();
        Assert.NotEmpty(ahead);
        Assert.True(ahead[^1].Objective);
        w.Step();
        GroundVector start = w.Zone.Engine.View(assault).Position!.Value;
        GroundVector goal = ahead[0].At;
        long Dist(GroundVector p) => IntMath.Sqrt(Planar.LengthSquared(goal.X.Raw - p.X.Raw, goal.Z.Raw - p.Z.Raw));
        for (int k = 0; k < 60; k++) w.Step();
        CombatantView v = w.Zone.Engine.View(assault);
        if (v.IsPresent && v.Position is GroundVector now) Assert.True(Dist(now) < Dist(start), "la forme de l'assaut ne marche pas vers sa route");
        Assert.Equal(WorldBossStage.Assault, e.Stage);
    }

    [Fact]
    public void Degats_au_village_gardes_reparation_tout_ou_rien_devant_l_objectif()
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open(safePoint: "porte_est_du_bourg");
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + WorldBossSchedule.LongestMs(GrandSolitaireMondeTests.Boss));
        Assert.Equal(WorldBossOutcome.BossWon, e.Outcome);
        string target = e.Target!.Id;
        Assert.Equal(e.Target.Objectives.Select(o => $"grand_solitaire.{target}.{o.Id}").OrderBy(k => k, StringComparer.Ordinal),
            w.Character.WorldBosses.Damages.Select(d => d.Key));
        Assert.Equal(e.Target.Objectives.Count, w.WorldBossDamages().Count);
        WorldBossDamageSite site = w.WorldBossDamages().First();
        // Loin : refusé, rien ne change.
        if (!(w.WorldBossDamageNear() is WorldBossDamageSite))
            Assert.Equal(WorldBossRepairRefusal.NotNear, w.RepairWorldBossDamage(site.Key));
        Assert.Equal(WorldBossRepairRefusal.Unknown, w.RepairWorldBossDamage("grand_solitaire.nulle_part.porte"));
        // Sauvegarde v38 : les dégâts sont relus.
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!;
        Assert.Equal(w.Character.WorldBosses.Damages.Select(d => d.Key), saved.Character!.WorldBosses.Damages.Select(d => d.Key));
        // Devant l'objectif, sans les matériaux : refusé, rien ne change ; avec : réparé, matériaux et argent retirés.
        string near = target == "bourg" ? "porte_est_du_bourg" : "hameau_de_la_carriere";
        WorldSession again = GrandSolitaireMondeTests.Open(saved, safePoint: near);
        GroundVector start = again.Zone.Engine.View(again.CombatantId).Position!.Value;
        WorldBossDamageSite here = again.WorldBossDamages()
            .OrderBy(d => Planar.LengthSquared(d.Position.X.Raw - start.X.Raw, d.Position.Z.Raw - start.Z.Raw)).First();
        WalkTo(again, here.Position);
        Assert.Equal(here.Key, again.WorldBossDamageNear()?.Key);
        Assert.Equal(WorldBossRepairRefusal.Missing, again.RepairWorldBossDamage(here.Key));
        Assert.Contains(here.Key, again.Character.WorldBosses.Damages.Select(d => d.Key));
        foreach (KeyValuePair<string, int> need in here.Repair!.Items) Assert.Equal(EdS.World.InventoryRefusal.None, again.Inventory.Add(need.Key, need.Value));
        again.GiveMoneyForTest(here.Repair.Money + 5);
        long purse = again.Character.Money;
        Assert.Equal(WorldBossRepairRefusal.None, again.RepairWorldBossDamage(here.Key));
        Assert.DoesNotContain(here.Key, again.Character.WorldBosses.Damages.Select(d => d.Key));
        Assert.Equal(purse - here.Repair.Money, again.Character.Money);
        foreach (KeyValuePair<string, int> need in here.Repair.Items) Assert.Equal(0, again.Inventory.Available(need.Key));
    }

    private static void WalkTo(WorldSession w, GroundVector goal)
    {
        for (int k = 0; k < 2000; k++)
        {
            CombatantView me = w.Zone.Engine.View(w.CombatantId);
            GroundVector p = me.Position!.Value;
            long dx = goal.X.Raw - p.X.Raw, dz = goal.Z.Raw - p.Z.Raw;
            long ms = w.Zone.Engine.CurrentTick * w.Zone.Engine.TickMilliseconds;
            if (Planar.LengthSquared(dx, dz) <= 9L * Fixed.One.Raw * Fixed.One.Raw)
            {
                w.Zone.Engine.Submit(new CombatCommand(ms, w.CombatantId, CombatAction.Stop));
                w.Step();
                return;
            }
            if (k % 5 == 0)
            {
                Planar.TryNormalize(dx, dz, out long ax, out long az);
                w.Zone.Engine.Submit(new CombatCommand(ms, w.CombatantId, GroundVector.FromRaw(ax, az)));
            }
            w.Step();
        }
        GroundVector last = w.Zone.Engine.View(w.CombatantId).Position!.Value;
        throw new InvalidOperationException($"objectif hors d'atteinte : {last.X.Raw / 10000.0}, {last.Z.Raw / 10000.0} vers {goal.X.Raw / 10000.0}, {goal.Z.Raw / 10000.0}");
    }

    [Fact]
    public void Sauvegarde_v39_l_occurrence_en_cours_reprend_telle_quelle()
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        GrandSolitaireMondeTests.At(w, e.AnnounceAtMs + 5000);
        e.Damage(w.CombatantId, 300);
        string json = SaveJsonReader.Write(w.Save());
        Assert.Contains("\"worldBosses\"", json);
        Assert.Contains(SaveVersion.Current, json);   // V3.24.3 : la version courante (42)
        WorldSave saved = SaveJsonReader.Read(json).Save!;
        Assert.Equal(json, SaveJsonReader.Write(saved));   // écriture canonique relue à l'identique
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json"))
            .IsValid(System.Text.Json.JsonDocument.Parse(json).RootElement));
        WorldSession again = GrandSolitaireMondeTests.Open(saved);
        WorldBossEvent r = again.WorldBossNow("grand_solitaire")!;
        Assert.Equal((e.Stage, e.Health, e.Target!.Id, e.Position), (r.Stage, r.Health, r.Target!.Id, r.Position));
        Assert.Equal(e.Contributions, r.Contributions);
        // Les deux continuent exactement pareil (mêmes flux tirés, même grille).
        long later = e.LimitAtMs + 30_000;
        e.Advance(later);
        r.Advance(later);
        Assert.Equal((e.Stage, e.Position, e.ObjectivesDestroyed), (r.Stage, r.Position, r.ObjectivesDestroyed));
    }

    [Fact]
    public void Sauvegarde_v39_refusee_avant_39_forme_invalide_et_migrations_depuis_33()
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        string json = SaveJsonReader.Write(w.Save());
        Assert.True(SaveJsonReader.Read(json).IsValid);
        // Avant la version 39 (38 : arène du camp, V3.22 ; 37 : donjons, V3.21), « worldBosses » est un champ inconnu.
        foreach (int before in new[] { 36, 37, 38 })
        {
            SaveLoadResult early = SaveJsonReader.Read(json.Replace(SaveVersion.Current, $"\"schemaVersion\": {before}"));
            Assert.False(early.IsValid);
            Assert.Contains(early.Report.Errors, x => x.Path.EndsWith(".worldBosses", StringComparison.Ordinal));
        }
        string bad = json.Replace("\"stage\": 0", "\"stage\": 9");
        Assert.False(SaveJsonReader.Read(bad).IsValid);
        // Une sauvegarde de version 33 à 38 sans boss du monde est lue et réécrite en 39.
        string plain = SaveJsonReader.Write(GrandSolitaireMondeTests.Open().Save());
        for (int version = 33; version <= 38; version++)
        {
            SaveLoadResult migrated = SaveJsonReader.Read(plain.Replace(SaveVersion.Current, $"\"schemaVersion\": {version}"));
            Assert.True(migrated.IsValid, version + " : " + string.Join("\n", migrated.Report.Errors.Select(x => x.Path + " " + x.Message)));
            Assert.True(migrated.Save!.Migrated);
            Assert.True(migrated.Save.Character!.WorldBosses.IsEmpty);
            Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(migrated.Save));
        }
    }

    [Fact]
    public void Revue_Codex_place_et_chemin_hors_de_l_espace_refuses_au_chemin_exact()
    {
        // Revue Codex de la PR #370 (P2) : une coordonnée hors de ±4 096 m (unités brutes) est refusée à la lecture, au chemin exact, au lieu
        // de déborder au premier pas de la partie reprise ; la limite elle-même est admise.
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        string json = SaveJsonReader.Write(w.Save());
        Assert.True(SaveJsonReader.Read(json).IsValid);
        var at = System.Text.RegularExpressions.Regex.Match(json, "\"at\": \\[(-?[0-9]+), (-?[0-9]+)\\]");
        Assert.True(at.Success);
        var pathField = System.Text.RegularExpressions.Regex.Match(json, "\"path\": \\[[^\"]*\\]");
        Assert.True(pathField.Success);
        const string Occurrence = "$.data.character.worldBosses.occurrences[0]";
        string With(string atText, string pathText) => json.Replace(at.Value, atText).Replace(pathField.Value, pathText);
        string? FirstPath(string text) => SaveJsonReader.Read(text).Report.Errors.Select(e => e.Path).FirstOrDefault();
        Assert.Equal(Occurrence + ".at[0]", FirstPath(With($"\"at\": [{long.MaxValue}, {at.Groups[2].Value}]", pathField.Value)));
        Assert.Equal(Occurrence + ".at[1]", FirstPath(With($"\"at\": [{at.Groups[1].Value}, -40960001]", pathField.Value)));
        Assert.Equal(Occurrence + ".path[1][1]", FirstPath(With(at.Value, "\"path\": [[0, 0], [0, 40960001]]")));
        Assert.Equal(Occurrence + ".path[0][0]", FirstPath(With(at.Value, $"\"path\": [[{long.MinValue}, 0]]")));
        Assert.True(SaveJsonReader.Read(With("\"at\": [40960000, -40960000]", pathField.Value)).IsValid);   // la limite est admise
        // La construction directe refuse aussi.
        SavedWorldBossOccurrence o = WorldBossSaves.ToSaved(w.WorldBossNow("grand_solitaire")!);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedWorldBossOccurrence(o.Boss, o.Window, o.SignsStartMs, o.MemoryWins, o.MemoryLosses,
            o.MemoryLastWindow, o.MemoryOutcome, o.NowMs, o.GridMs, o.Stage, o.Outcome, o.Site, long.MaxValue, o.Z, o.Target, o.Path, o.Destroyed,
            o.ObjectiveSince, o.Health, o.MaxHealth, o.Plate, o.Players, o.Shared, o.Contributions, o.Streams));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedWorldBossOccurrence(o.Boss, o.Window, o.SignsStartMs, o.MemoryWins, o.MemoryLosses,
            o.MemoryLastWindow, o.MemoryOutcome, o.NowMs, o.GridMs, o.Stage, o.Outcome, o.Site, o.X, o.Z, o.Target,
            new[] { new KeyValuePair<long, long>(0, 40_960_001) }, o.Destroyed, o.ObjectiveSince, o.Health, o.MaxHealth, o.Plate, o.Players, o.Shared,
            o.Contributions, o.Streams));
    }

    [Fact]
    public void Revue_Codex_temps_et_nombres_d_une_occurrence_bornes_au_chemin_exact()
    {
        // Revue Codex de la PR #370 (P2) : chaque temps (au plus 2⁵⁰ ms, ordonnés) et chaque nombre de l'occurrence est borné à la lecture, au
        // chemin exact : la limite est admise, la limite + 1 refusée ; une occurrence admise mais hors de sa fenêtre est rejouée, sans débordement.
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        Assert.Equal(WorldBossStage.Signs, e.Stage);
        string json = SaveJsonReader.Write(w.Save());
        Assert.True(SaveJsonReader.Read(json).IsValid);
        string Set(string text, string field, long value) =>
            System.Text.RegularExpressions.Regex.Replace(text, $"\"{field}\": -?[0-9]+", $"\"{field}\": {value}");
        const string O = "$.data.character.worldBosses.occurrences[0]";
        const long T = SavedWorldBossOccurrence.MaxTimeMs;
        string? First(string text) => SaveJsonReader.Read(text).Report.Errors.Select(x => x.Path).FirstOrDefault();
        Assert.Equal(O + ".signsStartMs", First(Set(json, "signsStartMs", long.MaxValue)));   // le cas de la revue
        Assert.Equal(O + ".signsStartMs", First(Set(Set(json, "nowMs", T), "signsStartMs", T + 1)));
        Assert.Equal(O + ".nowMs", First(Set(json, "nowMs", T + 1)));
        Assert.Equal(O + ".gridMs", First(Set(json, "gridMs", T + 1)));
        Assert.Equal(O + ".window", First(Set(json, "window", SavedWorldBossOccurrence.MaxWindow + 1)));
        Assert.Equal(O + ".objectiveSince", First(Set(json, "objectiveSince", T + 1)));
        Assert.Equal(O + ".maxHealth", First(Set(json, "maxHealth", SavedWorldBossOccurrence.MaxBossHealth + 1)));
        Assert.Equal(O + ".signsStartMs", First(Set(json, "signsStartMs", e.NowMs + 1)));   // après « maintenant »
        Assert.Equal(O + ".gridMs", First(Set(json, "gridMs", e.NowMs + 1)));
        Assert.Equal(O + ".health", First(Set(json, "health", e.MaxHealth + 1)));
        // La limite est admise : lue, puis rejouée depuis ses signes (hors de sa fenêtre), sans débordement au pas suivant.
        string edge = Set(Set(Set(json, "nowMs", T), "signsStartMs", T), "gridMs", T - T % 1000);
        WorldSave read = SaveJsonReader.Read(edge).Save!;
        SavedWorldBossOccurrence o = Assert.Single(read.Character!.WorldBosses.Occurrences);
        Assert.Equal((T, T), (o.SignsStartMs, o.NowMs));
        Assert.Null(WorldBossSaves.FromSaved(GrandSolitaireMondeTests.Boss, o));
        WorldSession again = GrandSolitaireMondeTests.Open(read);
        GrandSolitaireMondeTests.At(again, occ.SignsStartMs + 2000);
        // Mémoire et participation bornées aussi.
        SavedWorldBossOccurrence s = WorldBossSaves.ToSaved(e);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedWorldBossOccurrence(s.Boss, s.Window, s.SignsStartMs, SavedWorldBossOccurrence.MaxCount + 1,
            s.MemoryLosses, s.MemoryLastWindow, s.MemoryOutcome, s.NowMs, s.GridMs, s.Stage, s.Outcome, s.Site, s.X, s.Z, s.Target, s.Path, s.Destroyed,
            s.ObjectiveSince, s.Health, s.MaxHealth, s.Plate, s.Players, s.Shared, s.Contributions, s.Streams));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedWorldBossOccurrence(s.Boss, s.Window, s.SignsStartMs, s.MemoryWins, s.MemoryLosses,
            s.MemoryLastWindow, s.MemoryOutcome, s.NowMs, s.GridMs, s.Stage, s.Outcome, s.Site, s.X, s.Z, s.Target, s.Path, s.Destroyed, s.ObjectiveSince,
            s.Health, s.MaxHealth, s.Plate, s.Players, s.Shared,
            new[] { new KeyValuePair<string, long>("bastion", SavedWorldBossOccurrence.MaxContribution + 1) }, s.Streams));
        Assert.Equal(O + ".memory[0]", First(json.Replace($"\"memory\": [{s.MemoryWins}, ", $"\"memory\": [{SavedWorldBossOccurrence.MaxCount + 1}, ")));
    }

    [Fact]
    public void Occurrence_sauvegardee_qui_ne_s_accorde_plus_rejouee_depuis_ses_signes()
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        SavedWorldBossOccurrence o = WorldBossSaves.ToSaved(w.WorldBossNow("grand_solitaire")!);
        var stranger = new SavedWorldBossOccurrence(o.Boss, o.Window, o.SignsStartMs, o.MemoryWins, o.MemoryLosses, o.MemoryLastWindow, o.MemoryOutcome, o.NowMs,
            o.GridMs, o.Stage, o.Outcome, "emplacement_inconnu", o.X, o.Z, o.Target, o.Path, o.Destroyed, o.ObjectiveSince, o.Health, o.MaxHealth, o.Plate, o.Players,
            o.Shared, o.Contributions, o.Streams);
        Assert.Null(WorldBossSaves.FromSaved(GrandSolitaireMondeTests.Boss, stranger));
        Assert.NotNull(WorldBossSaves.FromSaved(GrandSolitaireMondeTests.Boss, o));
    }

    private static CompanionCatalog Catalog => Companions.Value;

    private static WorldSession WithMercenary(string safePoint = "place_du_village")
    {
        RosterResult hired = CompanionRules.Recruit(Catalog, SavedCompanions.Empty, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        Assert.True(hired.Accepted, hired.Reason);
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCompanions(hired.Roster);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), safePoint);
        w.UseCompanions(Catalog);
        return w;
    }

    [Fact]
    public void Compagnon_entre_dans_la_session_suit_le_personnage_et_obeit()
    {
        WorldSession w = WithMercenary();
        for (int k = 0; k < 5; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        CombatantView c = w.Zone.Engine.View("aveline"), me = w.Zone.Engine.View(w.CombatantId);
        Assert.True(c.IsPresent);
        Assert.Equal(me.Team, c.Team);
        Assert.NotNull(c.CompanionOrder);
        long d = IntMath.Sqrt(Planar.LengthSquared(c.Position!.Value.X.Raw - me.Position!.Value.X.Raw, c.Position.Value.Z.Raw - me.Position.Value.Z.Raw));
        Assert.True(d < 8 * Fixed.One.Raw, $"compagnon à {d / 10000.0} m");
        // Il suit : le personnage marche 6 s vers l'est, le compagnon le suit.
        for (int k = 0; k < 120; k++)
        {
            if (k % 5 == 0) w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * w.Zone.Engine.TickMilliseconds, w.CombatantId, new GroundVector(Fixed.One, Fixed.Zero)));
            w.Step();
        }
        c = w.Zone.Engine.View("aveline");
        me = w.Zone.Engine.View(w.CombatantId);
        d = IntMath.Sqrt(Planar.LengthSquared(c.Position!.Value.X.Raw - me.Position!.Value.X.Raw, c.Position.Value.Z.Raw - me.Position.Value.Z.Raw));
        Assert.True(d < 10 * Fixed.One.Raw, $"compagnon resté à {d / 10000.0} m");
        // Ordres : le moteur les reçoit (commande « companion »), comme dans l'arène.
        var client = new EdS.Runtime.RealtimeCombat(w.Zone.Setup, w.Zone.Engine, w.CombatantId, () => w.Step(), Fixed.FromInt(20));
        Assert.Contains(client.Companions(), x => x.Id == "aveline");
        Assert.True(client.Order("aveline", CompanionOrder.Wait));
        // Sauvegarde : la troupe est gardée ; aucune clé de mort au registre pour le compagnon.
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!;
        Assert.Contains(saved.Character!.Companions.Recruited, x => x.Id == "companion.aveline");
    }

    [Fact]
    public void Compagnon_hors_combat_n_entre_pas_avant_la_halte()
    {
        RosterResult hired = CompanionRules.Recruit(Catalog, SavedCompanions.Empty, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        SavedCompanions down = CompanionRules.AfterCombat(hired.Roster, new[] { ("companion.aveline", 10, true) });
        Assert.True(down.Find("companion.aveline")!.Down);
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCompanions(down);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), "place_du_village");
        w.UseCompanions(Catalog);
        for (int k = 0; k < 30; k++) w.Step();
        Assert.Empty(w.CompanionsHere);   // tombé : il ne revient pas avant la halte
        w.CampCompanions();
        Assert.False(w.Character.Companions.Find("companion.aveline")!.Down);
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        // Il part (renvoyé) : il quitte la session et la troupe.
        Assert.Null(w.DismissMercenary("companion.aveline"));
        Assert.Empty(w.CompanionsHere);
        Assert.Empty(w.Character.Companions.Recruited);
    }

    [Fact]
    public void Relecture_compagnon_qui_revient_dans_une_session_deja_visitee_prend_une_identite_nouvelle()
    {
        WorldSession w = WithMercenary();
        for (int k = 0; k < 5; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        // Il quitte la session (comme au départ d'un secteur gardé ouvert) : il revient sous une identité nouvelle, lien gardé.
        w.Zone.Leave("aveline");
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline_v2" }, w.CompanionsHere);
        Assert.Equal("companion.aveline", w.CompanionOfCombatant("aveline_v2"));
        Assert.True(w.Zone.Engine.View("aveline_v2").IsPresent);
        Assert.Equal(w.Character.Companions.Find("companion.aveline")!.Bond, w.Zone.Engine.View("aveline_v2").CompanionBond);
        // Revue Codex de la PR #370 : une troisième entrée dans la même session (la limite de deux compagnons compte ceux qui sont là).
        w.Zone.Leave("aveline_v2");
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline_v3" }, w.CompanionsHere);
        Assert.True(w.Zone.Engine.View("aveline_v3").IsPresent);
        Assert.Equal(EdS.Runtime.StyleSlot.Character, EdS.Runtime.StyleRules.ForCombatant("aveline_v2", false));
        Assert.Equal("cendre", EdS.Runtime.StyleRules.TroopMember("cendre_v3"));
    }

    [Fact]
    public void Revue_Codex_arrivee_refusee_quitte_le_suivi_et_retentee_une_seconde_plus_tard()
    {
        // Revue Codex de la PR #370 (P1 + P2) : une arrivée de compagnon refusée par le moteur (place prise au début du tick) n'est plus
        // suivie ; l'entrée est retentée une seconde plus tard, sous une identité nouvelle.
        RosterResult hired = CompanionRules.Recruit(Catalog, SavedCompanions.Empty, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), "place_du_village");
        w.UseCompanions(Catalog);
        for (int k = 0; k < 3; k++) w.Step();
        CombatEngine engine = w.Zone.Engine;
        CombatantView me = engine.View(w.CombatantId);
        Assert.True(me.IsPresent);
        Assert.True(Catalog.TryGet("companion.aveline", out CompanionSheet sheet));
        GroundVector at = me.Position!.Value, spot = new GroundVector(at.X + Fixed.FromInt(3), at.Z);
        long ms = checked(engine.CurrentTick * engine.TickMilliseconds);
        // Un bloqueur arrive le premier à la place ; l'arrivée du compagnon, au même tick et à la même place, est refusée.
        engine.Join(CompanionCombat.Build(Catalog, sheet, 1, "bloqueur", w.CombatantId, me.Team, 0, new CombatantPlacement(spot, Fixed.FromRatio(2, 5), new GroundVector(Fixed.One, Fixed.Zero)), ms));
        engine.Join(CompanionCombat.Build(Catalog, sheet, 1, "aveline", w.CombatantId, me.Team, 0, new CombatantPlacement(spot, Fixed.FromRatio(2, 5), new GroundVector(Fixed.One, Fixed.Zero)), ms));
        w.Zone.Transient("aveline");
        w.TrackCompanionForTest("aveline", "companion.aveline");
        w.SetCompanionsForTest(hired.Roster);
        w.Step();
        CombatantView refused = engine.View("aveline");
        Assert.False(refused.IsPresent);
        Assert.False(refused.HasLeft);
        Assert.Empty(w.CompanionsHere);   // plus suivie (avant la revue : gardée pour toujours, jamais retentée)
        Assert.Null(w.CompanionOfCombatant("aveline"));
        for (int k = 0; k < WorldSession.CompanionRetryTicks - 1; k++) w.Step();
        Assert.Empty(w.CompanionsHere);   // une seconde d'attente
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline_v2" }, w.CompanionsHere);
        Assert.True(engine.View("aveline_v2").IsPresent);
        // La limite de deux compagnons par Éveillé compte ceux qui sont là (bloqueur, aveline_v2), pas l'arrivée refusée ; un troisième
        // est refusé sans rien changer.
        CombatantView m = engine.View(w.CombatantId);
        int before = engine.CombatantIds.Count;
        var third = CompanionCombat.Build(Catalog, sheet, 1, "troisieme", w.CombatantId, m.Team, 0,
            new CombatantPlacement(new GroundVector(m.Position!.Value.X - Fixed.FromInt(3), m.Position.Value.Z), Fixed.FromRatio(2, 5), new GroundVector(Fixed.One, Fixed.Zero)),
            checked(engine.CurrentTick * engine.TickMilliseconds));
        Assert.Contains("déjà 2 compagnons", Assert.Throws<ArgumentException>(() => engine.Join(third)).Message);
        Assert.Equal(before, engine.CombatantIds.Count);
        Assert.False(engine.HasCombatant("troisieme"));
    }

    [Fact]
    public void Revue_Codex_mercenaire_renvoye_avant_son_arrivee_part_des_qu_il_arrive_sans_double()
    {
        // Revue Codex de la PR #370 (P2) : renvoyé entre la programmation de son entrée et son tick d'arrivée, le mercenaire part dès qu'il
        // arrive (départ différé, nettoyé sans boss du monde) ; réengagé aussitôt, il n'entre qu'une fois l'ancienne entrée partie.
        WorldSession w = WithMercenary();
        CombatEngine engine = w.Zone.Engine;
        for (int k = 0; k < 10 && w.CompanionsHere.Count == 0; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        CombatantView pending = engine.View("aveline");
        Assert.False(pending.IsPresent);   // programmé, pas encore arrivé
        Assert.Equal(engine.CurrentTick, pending.ArrivalTick);
        Assert.Null(w.DismissMercenary("companion.aveline"));
        Assert.Empty(w.CompanionsHere);
        RosterResult again = CompanionRules.Recruit(Catalog, w.Character.Companions, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        Assert.True(again.Accepted, again.Reason);
        w.SetCompanionsForTest(again.Roster);
        int both = 0;
        for (int k = 0; k < 10; k++)
        {
            w.Step();
            bool first = engine.View("aveline").IsPresent, second = engine.HasCombatant("aveline_v2") && engine.View("aveline_v2").IsPresent;
            if (first && second) both++;
        }
        Assert.True(engine.View("aveline").HasLeft);
        Assert.Equal(0, both);
        Assert.Equal(new[] { "aveline_v2" }, w.CompanionsHere);
        Assert.True(engine.View("aveline_v2").IsPresent);
    }

    [Fact]
    public void Revue_Codex_mercenaire_renvoye_n_est_plus_dans_le_panneau_ni_la_selection()
    {
        // Revue Codex de la PR #370 (P2) : un compagnon parti n'est plus exposé aux commandes ni au HUD ; réengagé, il n'y figure qu'une fois,
        // sous sa nouvelle identité, et la sélection par défaut le vise.
        WorldSession w = WithMercenary();
        for (int k = 0; k < 3; k++) w.Step();
        var client = new EdS.Runtime.RealtimeCombat(w.Zone.Setup, w.Zone.Engine, w.CombatantId, () => w.Step(), Fixed.FromInt(20));
        Assert.Equal(new[] { "aveline" }, client.Companions().Select(c => c.Id));
        Assert.Null(w.DismissMercenary("companion.aveline"));
        for (int k = 0; k < 2; k++) w.Step();
        Assert.True(w.Zone.Engine.View("aveline").HasLeft);
        Assert.Empty(client.Companions());
        Assert.False(client.Order("aveline", CompanionOrder.Wait));
        var controls = new EdS.Runtime.CompanionControls();
        Assert.False(controls.Perform(client, EdS.Runtime.CompanionAction.Wait));
        RosterResult again = CompanionRules.Recruit(Catalog, w.Character.Companions, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        Assert.True(again.Accepted, again.Reason);
        w.SetCompanionsForTest(again.Roster);
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline_v2" }, client.Companions().Select(c => c.Id));
        Assert.True(controls.Perform(client, EdS.Runtime.CompanionAction.Wait));   // la sélection par défaut vise la nouvelle entrée
    }

    [Fact]
    public void Revue_Codex_passage_de_session_releve_le_lien_et_la_chute_avant_d_oublier_le_suivi()
    {
        // Revue Codex de la PR #370 (P2) : Follow change de session avant le pas de la troupe ; ce que l'ancienne session a vu à son dernier
        // tick (ici, une jauge de lien qui n'est pas celle de la troupe) est relevé avant d'oublier le suivi.
        WorldSession w = WithMercenary();
        for (int k = 0; k < 5; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        Zone old = w.Zone;
        int bond = old.Engine.View("aveline").CompanionBond;
        WorldSession other = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey },
            PlayerCharacters.Create("bastion", "class.bastion", Progression)), "place_du_village");
        SavedCompanions roster = w.Character.Companions;
        w.SetCompanionsForTest(new SavedCompanions(roster.Slots, roster.Recruited.Select(c => c.With(bond: bond + 5)), roster.Active, roster.Former));
        Assert.NotEqual(bond, w.Character.Companions.Find("companion.aveline")!.Bond);
        w.PassToForTest(other.Zone);
        w.Step();
        Assert.Equal(bond, w.Character.Companions.Find("companion.aveline")!.Bond);   // relevé dans l'ancienne session
        Assert.False(w.Character.Companions.Find("companion.aveline")!.Down);
    }

    [Fact]
    public void Revue_Codex_grand_solitaire_engage_un_seul_compagnon_au_combat_le_second_au_point_de_repli()
    {
        // Revue Codex de la PR #370 (P2) : contre le Grand Solitaire engagé, un seul compagnon au combat (CADRAGE.md) ; le second, déjà entré,
        // part (départ programmé) et attend au point de repli de l'événement ; il revient quand le boss n'est plus engagé ici.
        RosterResult one = CompanionRules.Recruit(Catalog, new SavedCompanions(2, null, null), "companion.aveline", new RecruitContext(false, "g", 10_000, _ => 0));
        Assert.True(one.Accepted, one.Reason);
        RosterResult two = CompanionRules.Recruit(Catalog, one.Roster, "companion.hadrien", new RecruitContext(false, "sss", 10_000, _ => 0));
        Assert.True(two.Accepted, two.Reason);
        Assert.Equal(new[] { "companion.aveline", "companion.hadrien" }, two.Roster.Active);
        (WorldBossOccurrence occ, string safePoint) = OnHisWayForTest();
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCompanions(two.Roster);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), safePoint);
        w.UseCompanions(Catalog);
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        for (int k = 0; k < 6; k++) w.Step();
        Assert.Equal(2, w.CompanionsHere.Count);
        Assert.Empty(w.CompanionsAtFallback);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        long t = e.AppearMs;
        while (w.WorldBossForm("grand_solitaire") is null && t < e.LimitAtMs) GrandSolitaireMondeTests.At(w, t += 1000);
        Assert.NotNull(w.WorldBossForm("grand_solitaire"));
        // V3.23.12 (décision de Damien du 15 décembre 2026) : tant que le héros n'a pas frappé, les deux attendent au repli ; après son
        // premier coup, la première place revient au combat (identité nouvelle : le moteur ne réutilise jamais une identité).
        w.Step();
        Assert.Equal(new[] { "companion.aveline", "companion.hadrien" }, w.CompanionsAtFallback);
        Assert.Empty(w.CompanionsHere);
        w.HeroStrikeForTest("grand_solitaire");
        for (int k = 0; k < 200 && w.CompanionsHere.Count == 0; k++) w.Step();
        for (int k = 0; k < 3; k++) w.Step();
        Assert.StartsWith("aveline", Assert.Single(w.CompanionsHere), StringComparison.Ordinal);   // la première place combat
        Assert.Equal(new[] { "companion.hadrien" }, w.CompanionsAtFallback);
        Assert.Equal(GrandSolitaireMondeTests.Boss.Fallback, w.CompanionFallback);
        Assert.True(w.Zone.Engine.View("hadrien").HasLeft);   // déjà entré : il est parti
        for (int k = 0; k < 20; k++) w.Step();
        Assert.DoesNotContain(w.Zone.Engine.CombatantIds, id => id.StartsWith("hadrien_v", StringComparison.Ordinal));   // il ne revient pas pendant le combat
    }

    [Fact]
    public void Revue_Codex_compagnon_sur_la_forme_ne_consomme_pas_le_point_faible_et_compte_au_personnage()
    {
        // Revue Codex de la PR #370 (P2) : le compagnon frappe la forme pendant qu'un point faible est ouvert ; le personnage ne la frappe pas :
        // aucun bonus, l'ouverture reste ; ses coups comptent dans la participation du personnage (relevé du moteur, source et cible).
        RosterResult hired = CompanionRules.Recruit(Catalog, SavedCompanions.Empty, "companion.aveline", new RecruitContext(false, "g", 10_000, _ => 0));
        (WorldBossOccurrence occ, string safePoint) = OnHisWayForTest();
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCompanions(hired.Roster);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), safePoint);
        w.UseCompanions(Catalog);
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        long t = e.AppearMs;
        while (w.WorldBossForm("grand_solitaire") is null && t < e.LimitAtMs) GrandSolitaireMondeTests.At(w, t += 1000);
        string form = w.WorldBossForm("grand_solitaire")!;
        w.HeroStrikeForTest("grand_solitaire");   // V3.23.12 : les compagnons ne combattent qu'après le premier coup du héros
        for (int k = 0; k < 200 && w.CompanionsHere.Count == 0; k++) w.Step();
        for (int k = 0; k < 4; k++) w.Step();
        string aveline = Assert.Single(w.CompanionsHere);
        Assert.StartsWith("aveline", aveline, StringComparison.Ordinal);
        var client = new EdS.Runtime.RealtimeCombat(w.Zone.Setup, w.Zone.Engine, w.CombatantId, () => w.Step(), Fixed.FromInt(60));
        client.SelectTarget(form);
        Assert.True(client.Order(aveline, CompanionOrder.Target));
        w.OpenWeakPointsForTest("grand_solitaire", 100_000);
        long before = e.Contributions.Where(c => c.Key == w.CombatantId).Sum(c => c.Value);
        long companionHits = 0;
        for (int k = 0; k < 400 && companionHits == 0; k++)
        {
            client.StepOnce();   // soumet l'ordre, puis le pas de la partie
            companionHits += w.Zone.Engine.DealtLastTick.Where(d => d.Source == aveline && d.Target == form).Sum(d => d.Amount);
            Assert.DoesNotContain(w.WorldBossNotices, n => n.Kind == WorldBossNoticeKind.WeakPointHit);
        }
        Assert.True(companionHits > 0, "le compagnon n'a pas frappé la forme");
        Assert.Equal(new[] { "joint_de_la_crete", "plaque", "sutures" }, w.OpenWeakPointsForTest("grand_solitaire"));   // ouvertures gardées
        Assert.True(e.Contributions.Where(c => c.Key == w.CombatantId).Sum(c => c.Value) > before);   // le compagnon compte pour son Éveillé
        // Le personnage frappe lui-même la forme (de n'importe quel côté : les trois points sont ouverts) : bonus, une ouverture consommée.
        bool bonus = false;
        for (int k = 0; k < 600 && !bonus && w.WorldBossForm("grand_solitaire") == form; k++)
        {
            CombatantView me = w.Zone.Engine.View(w.CombatantId), boss = w.Zone.Engine.View(form);
            long dx = boss.Position!.Value.X.Raw - me.Position!.Value.X.Raw, dz = boss.Position.Value.Z.Raw - me.Position.Value.Z.Raw;
            if (IntMath.Sqrt(Planar.LengthSquared(dx, dz)) > 4 * Fixed.One.Raw)
            {
                Planar.TryNormalize(dx, dz, out long ux, out long uz);
                w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * w.Zone.Engine.TickMilliseconds, w.CombatantId, GroundVector.FromRaw(ux, uz)));
            }
            else
            {
                if (client.TargetId != form) client.SelectTarget(form);
                client.UseSlot(0);
            }
            client.StepOnce();
            bonus = w.WorldBossNotices.Any(n => n.Kind == WorldBossNoticeKind.WeakPointHit);
        }
        Assert.True(bonus, "aucun bonus quand le personnage frappe la forme");
        Assert.Equal(2, w.OpenWeakPointsForTest("grand_solitaire").Count);
    }

    [Fact]
    public void Relecture_mercenaire_renvoye_puis_reengage_dans_la_meme_session()
    {
        WorldSession w = WithMercenary();
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline" }, w.CompanionsHere);
        Assert.Null(w.DismissMercenary("companion.aveline"));
        Assert.Empty(w.CompanionsHere);
        Assert.NotNull(w.Character.Companions.FindFormer("companion.aveline"));
        // Réengagée (règles du recrutement, comme à la Guilde : estime et trait gardés) dans la même session.
        RosterResult again = CompanionRules.Recruit(Catalog, w.Character.Companions, "companion.aveline", new RecruitContext(false, "g", 1000, _ => 0));
        Assert.True(again.Accepted, again.Reason);
        w.SetCompanionsForTest(again.Roster);
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "aveline_v2" }, w.CompanionsHere);
        Assert.True(w.Zone.Engine.View("aveline_v2").IsPresent);
    }

    [Fact]
    public void Mercenaires_de_la_guilde_refus_sans_rang_atomique()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
        w.UseCompanions(Catalog);
        IReadOnlyList<(CompanionSheet Sheet, string? Refusal)> offers = w.GuildMercenaries();
        Assert.Equal(6, offers.Count);
        Assert.All(offers, o => Assert.Equal("guildRankTooLow", o.Refusal));
        Assert.Equal("guildRankTooLow", w.HireMercenary("companion.aveline"));
        Assert.Empty(w.Character.Companions.Recruited);
        Assert.Equal("unknownCompanion", w.HireMercenary("companion.nyx"));
    }

    [Fact]
    public void Affichage_aurochs_anneau_au_sol_betes_de_la_troupe_et_textes_des_refus()
    {
        Assert.Equal(EdS.Runtime.WildlifeKind.Aurochs, EdS.Runtime.Wildlife.KindOf("grand_solitaire_enrage_v2"));
        Assert.Equal(3.4, EdS.Runtime.Wildlife.Height(EdS.Runtime.WildlifeKind.Aurochs));
        IReadOnlyList<EdS.Runtime.WildlifePart> parts = EdS.Runtime.Wildlife.Parts(EdS.Runtime.WildlifeKind.Aurochs);
        Assert.Equal(4, parts.Count(p => p.Leg > 0));
        Assert.Contains(parts, p => p.Name == "corne_g" && EdS.Runtime.Wildlife.IsHead(p.Name));
        Assert.All(parts, p => Assert.InRange(p.Y, 0, 4.0));
        (double bob, double[] legs) = EdS.Runtime.Wildlife.Gait(EdS.Runtime.WildlifeKind.Aurochs, 1.4, 0.3);
        Assert.InRange(bob, 0, 0.25);
        Assert.All(legs, l => Assert.InRange(l, -40, 40));
        // L'anneau au sol : tous ses sommets entre le rayon intérieur et le rayon extérieur.
        EdS.Runtime.TelegraphMesh ring = EdS.Runtime.TelegraphShapes.Ring(10, -5, 9, 26);
        Assert.All(ring.Vertices, v => Assert.InRange(Math.Sqrt((v.X - 10) * (v.X - 10) + (v.Z + 5) * (v.Z + 5)), 8.999, 26.001));
        // Les bêtes de la troupe ne sont pas des corps humains.
        Assert.Equal(EdS.Runtime.StyleSlot.Wolf, EdS.Runtime.StyleRules.ForCombatant("cendre", false));
        Assert.Equal(EdS.Runtime.StyleSlot.Bear, EdS.Runtime.StyleRules.ForCombatant("ronce", false));
        // Chaque motif de refus des règles des compagnons a son texte.
        TextCatalog texts = EdS.Data.Json.StoryJsonReader.ReadTextsFile(EdS.Data.Json.StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;
        foreach (string reason in new[] { "alreadyRecruited", "rosterFull", "guildRankTooLow", "notEnoughMoney", "notAvailable", "unknownCompanion", "notMercenary", "notRecruited" })
            Assert.True(texts.Has(EdS.Runtime.AdventureSession.RefusalKey(reason)), reason);
        Assert.True(texts.Has("text.worldboss.target.bourg") && texts.Has("text.worldboss.target.hameau"));
    }

    internal static (WorldBossOccurrence, string) OnHisWayForTest()
    {
        ZoneDefinition zone = Zone();
        long near = 25L * Fixed.One.Raw;
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        for (int tries = 0; tries < 40; tries++, occ = GrandSolitaireMondeTests.FirstOccurrence(occ.Window + 1))
            foreach (SafePoint sp in zone.SafePoints)
            {
                var e = new WorldBossEvent(GrandSolitaireMondeTests.Boss, WorldBossMemory.None, occ, new[] { sp.Position }, shared: false);
                for (long t = e.AppearMs + 1000; t < e.LimitAtMs; t += 1000)
                {
                    e.Advance(t, new[] { sp.Position });
                    if (Planar.LengthSquared(e.Position.X.Raw - sp.Position.X.Raw, e.Position.Z.Raw - sp.Position.Z.Raw) <= near * near) return (occ, sp.Id);
                }
            }
        throw new InvalidOperationException("aucun point sûr sur son chemin");
    }
}
