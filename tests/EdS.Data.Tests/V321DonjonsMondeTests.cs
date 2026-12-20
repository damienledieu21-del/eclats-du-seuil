using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Dungeons;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.GrandeCarteLieux;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.21 (donjons au max) dans une session du monde : pièges (entrée, attention, coup annoncé, désarmement, marée), portes fermées, réveil
/// renforcé (sceau, rang, force, récompenses en entier ou pas du tout), avec leurs refus atomiques et le déterminisme.
/// </summary>
[Trait("Category", "World")]
public sealed class V321DonjonsMondeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v321m_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static DungeonBook Book => V321DonjonsTests.Book;

    internal static ZoneDefinition Load(string id)
    {
        ZoneLoadResult r = ZoneJsonReader.Read(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)), ScenariosDirectory, ShippedData, ItemsCatalog);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }

    /// <summary>La zone sans ses créatures (copie des scénarios), pour essayer les pièges sans combat.</summary>
    private ZoneDefinition Bare(string id)
    {
        string dir = Path.Combine(_folder, "nu_" + id);
        Directory.CreateDirectory(Path.Combine(dir, "zones"));
        foreach (string f in Directory.GetFiles(Path.Combine(ScenariosDirectory, "zones"))) File.Copy(f, Path.Combine(dir, "zones", Path.GetFileName(f)), true);
        string path = Path.Combine(dir, "zones", id.Substring("zone.".Length) + ".json");
        JsonObject s = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        s["data"]!["combatants"] = new JsonArray();
        File.WriteAllText(path, s.ToJsonString());
        JsonObject root = JsonNode.Parse(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)))!.AsObject();
        root["data"]!["populations"] = new JsonArray();
        ZoneLoadResult r = ZoneJsonReader.Read(root.ToJsonString(), dir, ShippedData, ItemsCatalog);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }

    internal static SavedCharacter HeroAt(int level, params ItemStack[] bag)
    {
        long xp = Enumerable.Range(0, 200_000).Select(i => (long)i * 10).First(x => Progression.LevelFor(x) >= level);
        SavedCharacter outfit = Inventory.Outfit(PlayerCharacters.Create("bastion", "class.bastion", Progression).WithXp(xp), ItemsCatalog);
        return outfit.WithItems(bag, outfit.Equipment);
    }

    internal static WorldSession Open(ZoneDefinition zone, SavedCharacter hero, IEnumerable<string>? consumed = null, ISet<string>? disarmed = null, int percent = 100, long worldTick = 0)
    {
        var w = new WorldSession(new WorldSave(zone.Id, worldTick, 0, new[] { PlayerCharacters.PlacesKey }.Concat(consumed ?? Array.Empty<string>()), hero),
            DungeonValidator.Trapped(percent > 100 ? zone.Awakened(percent) : zone, Book), ShippedData, Progression, ItemsCatalog);
        w.UseDungeons(Book, disarmed, percent);
        w.Step();   // le personnage et les pièges arrivent au premier tick
        return w;
    }

    private static (double X, double Z) Me(WorldSession w) => P(w.Zone.Engine.View(w.CombatantId).Position!.Value);

    /// <summary>Marche jusqu'à <paramref name="goal"/> (à 0,6 m), par le plus court chemin entre les obstacles ; rend les annonces vues.</summary>
    internal static List<DungeonNotice> Walk(WorldSession w, ZoneDefinition zone, (double X, double Z) goal, int maxSteps = 2_000)
    {
        var seen = new List<DungeonNotice>();
        (int[,] field, int fw, int fh) = V318ParcoursTests.FieldTo(zone, goal, false);
        (double X, double Z) min = P(zone.Setup.Space!.Min);
        for (int step = 0; step < maxSteps; step++)
        {
            (double x, double z) = Me(w);
            long at = w.Zone.Engine.CurrentTick * 50;
            if (Math.Sqrt((goal.X - x) * (goal.X - x) + (goal.Z - z) * (goal.Z - z)) <= 0.6)
            {
                w.Zone.Engine.Submit(new CombatCommand(at, w.CombatantId, CombatAction.Stop));
                seen.AddRange(Tick(w));
                return seen;
            }
            int i = Math.Clamp((int)Math.Round((x - min.X) / 0.5), 0, fw - 1), j = Math.Clamp((int)Math.Round((z - min.Z) / 0.5), 0, fh - 1);
            (int bi, int bj, int best) = (i, j, field[i, j]);
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= fw || b >= fh || field[a, b] >= best) continue;
                    (bi, bj, best) = (a, b, field[a, b]);
                }
            (double tx, double tz) = best <= 2 || (bi == i && bj == j) ? goal : (min.X + bi * 0.5, min.Z + bj * 0.5);
            w.Zone.Engine.Submit(new CombatCommand(at, w.CombatantId, V318ParcoursTests.Toward(tx - x, tz - z)));
            seen.AddRange(Tick(w));
        }
        throw new InvalidOperationException($"{goal} pas atteint, héros en {Me(w)}");
    }

    internal static IReadOnlyList<DungeonNotice> Tick(WorldSession w)
    {
        w.Step();
        return w.DungeonNotices;
    }

    [Fact]
    public void Pieges_entrent_dans_la_session_immortels_hors_des_creatures_montrees_et_du_combat()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, HeroAt(7));
        IReadOnlyList<TrapState> traps = w.Traps;
        Assert.Equal(new[] { "dalles_des_humbles", "flechettes_du_caveau", "voute_des_bedeaux" }, traps.Select(t => t.Trap.Id));
        Assert.All(traps, t =>
        {
            Assert.True(t.Armed && !t.Disarmed && !t.Noticed);
            CombatantView v = w.Zone.Engine.View(t.Combatant!);
            Assert.Equal((DungeonValidator.TrapTeam, (long?)null), (v.Team, v.MaxHealth));
            Assert.True(w.IsTrap(t.Combatant!));
        });
        Assert.DoesNotContain(CombatDisplay.Others(w.Zone.Engine, w.CombatantId), o => o.Id.StartsWith(DungeonValidator.TrapPrefix, StringComparison.Ordinal));
        Assert.False(w.InCombat);
        // Porté au niveau du lieu (l'ossuaire des humbles, 6, pour un héros de niveau 7 : 7 − 2) : 14 × (100 + 30 × 5) %.
        Assert.Equal(14 * 250 / 100, w.Zone.Engine.View("piege_dalles_des_humbles").NextAttack!.RawDamage);
    }

    /// <summary>
    /// Relecture indépendante de la PR #368 : l'état des pièges est construit une fois par tick (le même objet tout le tick, un nouveau
    /// après un tick ou un désarmement) ; une zone sans piège n'alloue rien.
    /// </summary>
    [Fact]
    public void Etat_des_pieges_une_fois_par_tick_et_rien_sans_piege()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, HeroAt(7));
        IReadOnlyList<TrapState> shown = w.Traps;
        Assert.Same(shown, w.Traps);
        Assert.Throws<NotSupportedException>(() => ((IList<TrapState>)shown)[0] = shown[1]);   // lecture seule
        w.Step();
        Assert.NotSame(shown, w.Traps);
        Assert.Equal(shown.Select(t => (t.Trap.Id, t.Combatant, t.Armed)), w.Traps.Select(t => (t.Trap.Id, t.Combatant, t.Armed)));
        Assert.Same(Book.TrapsIn("zone.crypte_chapelle"), Book.TrapsIn("zone.crypte_chapelle"));
        Assert.Empty(Book.TrapsIn("zone.vallons"));
        Assert.Same(Book.TrapsIn("zone.vallons"), Book.TrapsIn("zone.auberge"));
        Assert.Null(Book.DungeonOfZone("zone.vallons"));
        Assert.Equal("abbaye", Book.DungeonOfZone("zone.crypte_reliquaire")?.Id);
    }

    [Fact]
    public void Dalles_remarquees_puis_annoncees_evitables_blessent_qui_reste_dessus_et_se_desarment()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, HeroAt(7));
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        (double X, double Z) center = P(dalles.Position);
        // De loin, refusé sans rien changer.
        Assert.Equal(DungeonRefusal.OutOfReach, w.Disarm(dalles.Id));
        Assert.True(w.Traps.Single(t => t.Trap.Id == dalles.Id).Armed);
        // On approche : remarqué (son indice), à sa distance d'attention.
        List<DungeonNotice> seen = Walk(w, zone, (center.X, center.Z - 2.2));
        Assert.Contains(seen, n => n.Kind == DungeonNoticeKind.TrapNoticed && n.Id == dalles.Id && n.Text == dalles.Clue);
        long full = w.Zone.Engine.View(w.CombatantId).Health!.Value;
        // Dessus (au bord de la dalle centrale) : la dalle s'arme, annonce sa zone, frappe et fait saigner.
        Walk(w, zone, (center.X, center.Z - 1.2));
        AnnouncedAttack? announced = null;
        for (int i = 0; i < 80 && announced is null; i++)
        {
            Tick(w);
            announced = w.Zone.Engine.Announced().FirstOrDefault(a => a.Actor == "piege_dalles_des_humbles");
        }
        Assert.NotNull(announced);
        for (int i = 0; i < 40; i++) Tick(w);
        CombatantView me = w.Zone.Engine.View(w.CombatantId);
        Assert.True(me.Health < full, "les pointes ont frappé");
        Assert.False(w.InCombat);   // un piège n'est pas un combat
        // Le mécanisme, à portée : désarmé ; il quitte la session ; un second essai est refusé.
        Walk(w, zone, P(dalles.Disarm.Position));
        Assert.Equal(DungeonRefusal.None, w.CanDisarm(dalles.Id));
        Assert.Equal(DungeonRefusal.None, w.Disarm(dalles.Id));
        Assert.Contains(Tick(w), n => n.Kind == DungeonNoticeKind.TrapDisarmed && n.Id == dalles.Id);
        TrapState after = w.Traps.Single(t => t.Trap.Id == dalles.Id);
        Assert.True(after.Disarmed && !after.Armed);
        Assert.Equal(DungeonRefusal.NotArmed, w.Disarm(dalles.Id));
    }

    /// <summary>
    /// V3.23 (relecture indépendante de la PR #370) : un compagnon de la troupe dans un donjon à pièges : il entre derrière le personnage, ne
    /// prend jamais un piège pour cible (ni lui, ni le personnage n'ouvrent de combat contre eux) et ne déclenche pas les pièges qu'il ne foule
    /// pas ; à la halte (repos), un compagnon tombé se relève.
    /// </summary>
    [Fact]
    public void Compagnon_dans_un_donjon_a_pieges_sans_declenchement_abusif()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        EdS.Data.Allies.CompanionCatalog catalog = EdS.Data.Json.CompanionJsonReader.ReadFile(EdS.Data.Json.CompanionJsonReader.PathIn(DataDirectory)).Catalog!;
        EdS.Data.Allies.RosterResult hired = EdS.Data.Allies.CompanionRules.Recruit(catalog, SavedCompanions.Empty, "companion.aveline",
            new EdS.Data.Allies.RecruitContext(false, "g", 1000, _ => 0));
        WorldSession w = Open(zone, HeroAt(7).WithCompanions(hired.Roster));
        w.UseCompanions(catalog);
        for (int i = 0; i < 200; i++)
        {
            Tick(w);
            CombatantView c = w.Zone.Engine.View("aveline");
            if (!c.IsPresent) continue;
            Assert.False(c.SelectedTarget != null && w.IsTrap(c.SelectedTarget), "le compagnon vise un piège");
            Assert.False(c.CompanionOrderTarget != null && w.IsTrap(c.CompanionOrderTarget));
        }
        Assert.Contains("aveline", w.CompanionsHere);
        Assert.False(w.InCombat);
        Assert.DoesNotContain(w.Zone.Engine.Announced(), a => w.IsTrap(a.Actor));   // personne sur un piège : aucun ne frappe
        Assert.All(w.Traps, t => Assert.True(t.Armed));
        // Halte : un compagnon tombé se relève (les règles des compagnons, comme au feu de camp).
        w.SetCompanionsForTest(EdS.Data.Allies.CompanionRules.AfterCombat(w.Character.Companions, new[] { ("companion.aveline", 0, true) }));
        Assert.True(w.Character.Companions.Find("companion.aveline")!.Down);
        w.CampCompanions();
        Assert.False(w.Character.Companions.Find("companion.aveline")!.Down);
    }

    [Fact]
    public void Qui_sort_de_l_annonce_a_temps_n_est_pas_touche()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, HeroAt(7));
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        (double X, double Z) center = P(dalles.Position);
        Walk(w, zone, (center.X, center.Z - 1.2));
        long before = w.Zone.Engine.View(w.CombatantId).Health!.Value;
        AnnouncedAttack? announced = null;
        for (int i = 0; i < 80 && announced is null; i++)
        {
            Tick(w);
            announced = w.Zone.Engine.Announced().FirstOrDefault(a => a.Actor == "piege_dalles_des_humbles");
        }
        Assert.NotNull(announced);
        // Dès l'annonce, on sort du cercle (à pied, vers le sud) : l'impact ne trouve personne.
        before = w.Zone.Engine.View(w.CombatantId).Health!.Value;
        if (Environment.GetEnvironmentVariable("EDS_V321_TRACE") is string trace)
            File.AppendAllText(trace, $"annonce {announced!.ImpactTick} au tick {w.Zone.Engine.CurrentTick}, héros {Me(w)} vie {before}\n");
        for (int i = 0; i < 30; i++)
        {
            if (Environment.GetEnvironmentVariable("EDS_V321_TRACE") is string t2)
                File.AppendAllText(t2, $"tick {w.Zone.Engine.CurrentTick} héros {Me(w)} vie {w.Zone.Engine.View(w.CombatantId).Health}\n");
            w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, GroundVector.Parse("0", "-1")));
            Tick(w);
        }
        Assert.Equal(before, w.Zone.Engine.View(w.CombatantId).Health!.Value);
    }

    [Fact]
    public void Meme_partie_meme_deroulement_au_pas_pres()
    {
        string Run()
        {
            ZoneDefinition zone = Bare("zone.crypte_chapelle");
            WorldSession w = Open(zone, HeroAt(7));
            DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
            (double X, double Z) center = P(dalles.Position);
            Walk(w, zone, (center.X, center.Z - 1.2));
            var trace = new List<string>();
            for (int i = 0; i < 200; i++)
            {
                Tick(w);
                CombatantView me = w.Zone.Engine.View(w.CombatantId);
                trace.Add($"{w.Zone.Engine.CurrentTick}:{me.Health}");
            }
            return string.Join(",", trace);
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Un_piege_desarme_le_reste_d_une_session_a_l_autre_tant_que_l_aventure_est_ouverte()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        var disarmed = new HashSet<string>(StringComparer.Ordinal) { "voute_des_bedeaux" };
        WorldSession w = Open(zone, HeroAt(7), disarmed: disarmed);
        TrapState voute = w.Traps.Single(t => t.Trap.Id == "voute_des_bedeaux");
        Assert.True(voute.Disarmed && !voute.Armed);
        Assert.False(w.Zone.Engine.HasCombatant("piege_voute_des_bedeaux"));
    }

    [Fact]
    public void La_maree_n_est_la_qu_a_maree_haute()
    {
        ZoneDefinition zone = Bare("zone.grottes_noyees_bassins");
        var clock = new WorldClock(50);
        long minute = clock.TicksPerDay / WorldClock.MinutesPerDay;
        long low = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => Tides.At(clock.At(t), false) == TideLevel.Low && Tides.At(clock.At(t + 10 * minute), false) == TideLevel.Low);
        long high = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => Tides.At(clock.At(t), false) == TideLevel.High && Tides.At(clock.At(t + 10 * minute), false) == TideLevel.High);
        WorldSession atLow = Open(zone, HeroAt(12), worldTick: low);
        Assert.Equal(TideLevel.Low, atLow.Tide);
        Assert.False(atLow.Traps.Single(t => t.Trap.Id == "maree_des_roseaux").Armed);
        WorldSession atHigh = Open(zone, HeroAt(12), worldTick: high);
        Assert.Equal(TideLevel.High, atHigh.Tide);
        Assert.True(atHigh.Traps.Single(t => t.Trap.Id == "maree_des_roseaux").Armed);
        // La marée tourne pendant la session : la marée sort, l'annonce le dit.
        long toLow = Enumerable.Range(1, 400).Select(m => m * minute).First(t => Tides.At(clock.At(high + t), false) == TideLevel.Low);
        var notices = new List<DungeonNotice>();
        for (long i = 0; i <= toLow + 2; i++) notices.AddRange(Tick(atHigh));
        Assert.False(atHigh.Traps.Single(t => t.Trap.Id == "maree_des_roseaux").Armed);
        Assert.Contains(notices, n => n.Kind == DungeonNoticeKind.TideFell);
    }

    // --- Réveil renforcé : l'Érance ---------------------------------------------------------------------------------------------

    private const string SacristainVaincu = "zone.crypte_chapelle/boss/sacristain";

    private WorldSession AtSeal(IEnumerable<string>? consumed = null, SavedCharacter? hero = null, long worldTick = 0)
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, hero ?? HeroAt(7), consumed, worldTick: worldTick);
        Walk(w, zone, P(Book.DungeonOf("chapelle")!.Seal));
        return w;
    }

    [Fact]
    public void Sceau_dort_tant_que_le_dernier_chef_n_a_jamais_ete_vaincu()
    {
        WorldSession far = Open(Bare("zone.crypte_chapelle"), HeroAt(7), new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.OutOfReach, far.Awaken());
        Assert.True(far.Character.Erance.IsEmpty);
        WorldSession w = AtSeal();
        Assert.Equal(DungeonRefusal.ChiefStanding, w.Awaken());
        Assert.True(w.Character.Erance.IsEmpty);
    }

    [Fact]
    public void Eveil_rang_un_sauvegarde_v37_puis_apaise_sans_recompense()
    {
        WorldSession w = AtSeal(new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.None, w.Awaken());
        Assert.Equal((0, (long?)null, (int?)1), (w.Character.Erance.Of("chapelle")!.Wins, w.Character.Erance.Of("chapelle")!.Day, w.Character.Erance.Of("chapelle")!.Active));
        Assert.Equal(DungeonRefusal.AlreadyAwake, w.Awaken());
        Assert.Equal(140, AdventureSession.ErancePercent(Book, "zone.crypte_chapelle", w.Character));
        // Sauvegarde v37 : écrite, relue telle quelle.
        string text = SaveJsonReader.Write(w.Save());
        Assert.Contains(SaveVersion.Current, text, StringComparison.Ordinal);   // V3.22 : 38 (arène du camp), l'Érance gardée
        Assert.Contains("\"erance\": {\"chapelle\": {\"active\": 1}}", text, StringComparison.Ordinal);
        SaveLoadResult back = SaveJsonReader.Read(text);
        Assert.True(back.IsValid, back.Report.ToString());
        Assert.Equal(1, back.Save!.Character!.Erance.Of("chapelle")!.Active);
        // Apaisé au sceau : plus de réveil en cours, rien de gagné ; on peut l'éveiller de nouveau.
        Assert.Equal(DungeonRefusal.None, w.Calm());
        Assert.True(w.Character.Erance.IsEmpty);
        Assert.Equal(DungeonRefusal.AlreadyAwake, w.Calm());
        Assert.Equal(DungeonRefusal.None, w.Awaken());
    }

    [Fact]
    public void Erance_vaincue_recompenses_une_fois_puis_rang_suivant_le_lendemain()
    {
        WorldSession w = AtSeal(new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.None, w.Awaken());
        long money = w.Character.Money, xp = w.Character.Xp;
        w.ChiefDown("sacristain");
        var notices = Tick(w).ToList();
        Dungeon chapelle = Book.DungeonOf("chapelle")!;
        Assert.Contains(notices, n => n.Kind == DungeonNoticeKind.EranceWon && n.Rank == 1);
        SavedEranceEntry e = w.Character.Erance.Of("chapelle")!;
        Assert.Equal((1, (long?)w.WorldDay, (int?)null), (e.Wins, e.Day, e.Active));
        Assert.Equal(1, w.Inventory.Count("item.eclat_d_erance"));
        Assert.Equal((money + chapelle.First.Money, xp + chapelle.First.Xp), (w.Character.Money, w.Character.Xp));
        Assert.Contains(chapelle.EranceFact, w.Save().Character!.Story.Facts);
        // Un autre chef vaincu (ou sans réveil en cours) ne donne rien de plus.
        w.ChiefDown("sacristain");
        Tick(w);
        Assert.Equal(1, w.Inventory.Count("item.eclat_d_erance"));
        // Le sceau se recharge : pas avant le jour suivant du monde.
        Assert.Equal(DungeonRefusal.TooSoon, w.Awaken());
        long tomorrow = new WorldClock(50).TicksPerDay;
        WorldSession next = AtSeal(new[] { SacristainVaincu }, w.Save().Character, tomorrow);
        Assert.Equal(DungeonRefusal.None, next.Awaken());
        Assert.Equal(2, next.Character.Erance.Of("chapelle")!.Active);
        Assert.Equal(175, AdventureSession.ErancePercent(Book, "zone.crypte_chapelle", next.Character));
        next.ChiefDown("sacristain");
        Tick(next);
        Assert.Equal(2, next.Character.Erance.Of("chapelle")!.Wins);
        Assert.Equal(2, next.Inventory.Count("item.eclat_d_erance"));   // les récompenses des suivants (« again »)
    }

    [Fact]
    public void Erance_vaincue_sac_plein_recompense_en_attente_sans_rien_changer()
    {
        SavedCharacter hero = HeroAt(7);
        int places = ItemsCatalog.InventorySize;
        hero = hero.WithItems(Enumerable.Range(0, places).Select(_ => new ItemStack("item.potion_de_soin", 5)), hero.Equipment);
        WorldSession w = AtSeal(new[] { SacristainVaincu }, hero);
        Assert.Equal(DungeonRefusal.None, w.Awaken());
        long money = w.Character.Money;
        w.ChiefDown("sacristain");
        Assert.Contains(Tick(w), n => n.Kind == DungeonNoticeKind.EranceRewardBlocked);
        Assert.Equal((money, 0, (int?)1), (w.Character.Money, w.Character.Erance.Of("chapelle")!.Wins, w.Character.Erance.Of("chapelle")!.Active));
        Assert.DoesNotContain(Tick(w), n => n.Kind == DungeonNoticeKind.EranceRewardBlocked);   // annoncé une fois
        // Rien ne change (sac, bourse, registre) : toujours en attente, au-delà du filet de réessai aussi.
        for (int i = 0; i < WorldSession.EranceRetryTicks + 5; i++) Assert.DoesNotContain(Tick(w), n => n.Kind == DungeonNoticeKind.EranceWon);
        Assert.Equal((money, 0), (w.Character.Money, w.Character.Erance.Of("chapelle")!.Wins));
        // Deux places libérées (l'éclat, les trois potions) : la récompense tombe au tick suivant.
        Assert.Equal(InventoryRefusal.None, w.Inventory.Remove("item.potion_de_soin", 10));
        Assert.Contains(Tick(w), n => n.Kind == DungeonNoticeKind.EranceWon);
        Assert.Equal(1, w.Character.Erance.Of("chapelle")!.Wins);
    }

    [Fact]
    public void Zone_reveillee_creatures_chefs_et_pieges_plus_forts()
    {
        ZoneDefinition zone = Load("zone.crypte_chapelle");
        ZoneDefinition awake = zone.Awakened(175);
        AssailantSetup rat = (AssailantSetup)zone.Setup.Combatants.First(c => c.Id == "rat_crypte4");
        AssailantSetup strongRat = (AssailantSetup)awake.Setup.Combatants.First(c => c.Id == "rat_crypte4");
        Assert.Equal(rat.Health * 175 / 100, strongRat.Health);
        Assert.Equal(rat.Attacks[0].RawDamage * 175 / 100, strongRat.Attacks[0].RawDamage);
        Assert.Equal(zone.Chiefs[0].Forms[0].Health * 175 / 100, awake.Chiefs[0].Forms[0].Health);
        Assert.Same(zone, zone.Awakened(100));
        WorldSession w = Open(Bare("zone.crypte_chapelle"), HeroAt(7), percent: 175);
        Assert.Equal(14 * 250 / 100 * 175 / 100, w.Zone.Engine.View("piege_dalles_des_humbles").NextAttack!.RawDamage);
    }

    [Fact]
    public void Porte_du_reliquaire_fermee_et_cachee_tant_que_les_gisants_ne_sont_pas_resolus()
    {
        ZoneDefinition zone = Load("zone.crypte_abbaye");
        WorldSession w = Open(zone, HeroAt(21));
        DoorLock l = Assert.IsType<DoorLock>(w.LockedDoor("secret_reliquaire"));
        Assert.Equal("puzzle.gisants_de_la_galerie", l.Requires);
        Assert.Null(w.LockedDoor("escalier_du_tombeau"));
        SavedCharacter solved = HeroAt(21).WithExploration(SavedExploration.Empty.WithDone("puzzle.gisants_de_la_galerie"));
        Assert.Null(Open(zone, solved).LockedDoor("secret_reliquaire"));
    }

    // --- Le fantôme de nuit de la crypte de l'abbaye ------------------------------------------------------------------------------

    [Fact]
    public void Fantome_du_frere_gaucelin_la_nuit_seulement_et_sa_chasse()
    {
        ZoneDefinition zone = Load("zone.crypte_abbaye");
        Population ghost = zone.Populations.Single(p => p.Creature == "moine_echo_fantome1");
        Assert.NotNull(ghost.Hours);
        var clock = new WorldClock(50);
        long minute = clock.TicksPerDay / WorldClock.MinutesPerDay;
        long night = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => clock.At(t).Phase == DayPhase.Night && clock.At(t + 30 * minute).Phase == DayPhase.Night);
        long day = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => clock.At(t).Phase == DayPhase.Day);
        WorldSession atNight = Open(zone, HeroAt(21), worldTick: night);
        for (int i = 0; i < 40; i++) atNight.Step();
        Assert.True(atNight.Zone.Engine.View("moine_echo_fantome1").IsPresent);
        WorldSession atDay = Open(zone, HeroAt(21), worldTick: day);
        for (int i = 0; i < 40; i++) atDay.Step();
        Assert.False(atDay.Zone.Engine.HasCombatant("moine_echo_fantome1") && atDay.Zone.Engine.View("moine_echo_fantome1").IsPresent);
        // La chasse : de nuit, à ses traces ; sa bête est le fantôme ; sa niche donne le livre du frère.
        EdS.Data.Exploration.Hunt hunt = V321DonjonsTests.Exploration.HuntOf("fantome_du_frere_gaucelin")!;
        Assert.Equal(("moine_echo_fantome1", "zone.crypte_abbaye"), (hunt.Beast, hunt.Zone));
        Assert.Equal(new[] { "night" }, hunt.Conditions.Phases);
        Assert.Contains(hunt.Rewards.Items, i => i.Item == "item.livre_heures_du_frere_gaucelin");
    }

    /// <summary>
    /// Revue Codex de la PR #368 : la tanière du frère Gaucelin trouvée (sa chasse réclame sa bête), le fantôme reste un fantôme de nuit :
    /// trouvé la nuit, il part à l'aube et ne revient que la nuit suivante ; une partie rechargée en plein jour ne le voit pas.
    /// </summary>
    [Fact]
    public void Fantome_chasse_a_la_taniere_seulement_la_nuit()
    {
        ZoneDefinition zone = Load("zone.crypte_abbaye");
        EdS.Data.Exploration.Hunt hunt = V321DonjonsTests.Exploration.HuntOf("fantome_du_frere_gaucelin")!;
        Population ghost = zone.Populations.Single(p => p.Creature == "moine_echo_fantome1");
        SavedCharacter tracker = HeroAt(21).WithExploration(new SavedExploration(Array.Empty<string>(),
            new[] { new KeyValuePair<string, int>(hunt.Id, hunt.DenFound) }));
        var clock = new WorldClock(50);
        long minute = clock.TicksPerDay / WorldClock.MinutesPerDay;
        // La dernière minute de la nuit (la suivante est l'aube) et une minute en plein jour.
        long lastNight = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => clock.At(t).Phase == DayPhase.Night && clock.At(t + minute).Phase == DayPhase.Dawn);
        long day = Enumerable.Range(0, 1440).Select(m => m * minute).First(t => clock.At(t).Phase == DayPhase.Day);
        WorldSession Hunting(long worldTick)
        {
            WorldSession s = Open(zone, tracker, worldTick: worldTick);
            s.UseExploration(V321DonjonsTests.Exploration);
            return s;
        }
        bool Here(WorldSession s) => s.Zone.Engine.HasCombatant("moine_echo_fantome1") && s.Zone.Engine.View("moine_echo_fantome1").IsPresent;

        // Trouvée la nuit : il est là (sa chasse le réclame) ; l'aube venue, il s'en va et n'est plus attendu.
        WorldSession w = Hunting(lastNight - 3 * minute);
        for (int i = 0; i < 40; i++) w.Step();
        Assert.True(w.IsAvailable(ghost));
        Assert.True(Here(w));
        while (w.Zone.Time.Phase == DayPhase.Night) w.Step();
        for (int i = 0; i < 400 && Here(w); i++) w.Step();
        Assert.Equal(DayPhase.Dawn, w.Zone.Time.Phase);
        Assert.False(w.IsAvailable(ghost));
        Assert.False(Here(w));
        Assert.Equal(hunt.DenFound, w.HuntStage(hunt));   // la chasse attend toujours sa bête

        // Rechargée en plein jour, tanière trouvée : il n'est pas là, ni attendu.
        WorldSession atDay = Hunting(day);
        for (int i = 0; i < 40; i++) atDay.Step();
        Assert.False(atDay.IsAvailable(ghost));
        Assert.False(Here(atDay));
        // La nuit suivante, il revient (sa chasse le réclame toujours).
        WorldSession next = Hunting(lastNight - 3 * minute + clock.TicksPerDay);
        for (int i = 0; i < 40; i++) next.Step();
        Assert.True(Here(next));
    }

    [Fact]
    public void Marques_a_dessiner_piege_discret_puis_remarque_sceau_selon_son_etat()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, HeroAt(7));
        IReadOnlyList<DungeonMark> marks = DungeonLooks.Marks(w.Traps, new SealView("chapelle", "Crypte", 3.5, 2.5, SealState.Ready, 1), 0, 0);
        DungeonMark dalles = marks.Single(m => m.Key == "trap/dalles_des_humbles");
        Assert.Equal((DungeonMarkKind.Trap, "pointes", true, false), (dalles.Kind, dalles.Look, dalles.Armed, dalles.Noticed));
        Assert.Contains(marks, m => m.Key == "lever/flechettes_du_caveau" && m.Kind == DungeonMarkKind.Lever);
        Assert.Contains(marks, m => m.Key == "mechanism/dalles_des_humbles" && m.Kind == DungeonMarkKind.Mechanism);
        DungeonMark seal = marks.Single(m => m.Kind == DungeonMarkKind.Seal);
        Assert.Equal(("ready", true, 1), (seal.Look, seal.Armed, seal.Rank));
        Assert.NotEqual(DungeonLooks.Color(DungeonMarkKind.Trap, "pointes", true), DungeonLooks.Color(DungeonMarkKind.Trap, "pointes", false));
        Assert.NotEqual(DungeonLooks.Color(DungeonMarkKind.Seal, "ready", true), DungeonLooks.Color(DungeonMarkKind.Seal, "awake", true));
        Assert.Empty(DungeonLooks.Marks(w.Traps, null, 500, 500));   // trop loin : rien à dessiner
        Assert.All(new[] { "pointes", "flechettes", "pierres", "gaz", "lames", "maree" }, k => Assert.True(DungeonLooks.Size(DungeonMarkKind.Trap, k).Length > 0));
    }
}
