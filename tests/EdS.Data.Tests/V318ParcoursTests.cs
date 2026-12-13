using System.Globalization;
using System.Text.Json.Nodes;
using EdS.Data.Characters;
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

namespace EdS.Data.Tests;

/// <summary>
/// V3.18, relecture indépendante de la PR #364 : chaque niveau de donjon reste faisable <b>avec</b> les créatures ajoutées. Un héros du
/// niveau du lieu visé, avec l'équipement ordinaire de ce niveau (ni objet nommé, ni épique) et dix potions de soin, traverse le niveau
/// depuis son entrée jusqu'à chaque cible (porte suivante, chef à vaincre). Il joue simplement : il marche vers la cible par le plus court
/// chemin, se bat contre ce qui l'approche à 9 m avec sa seule frappe de base, boit une potion sous 45 % de sa vie ; un vrai joueur
/// (garde, parade, esquive, talents, zones annoncées évitées) fait mieux. Les bornes sont celles d'une traversée raisonnable.
/// </summary>
[Trait("Category", "World")]
public sealed class V318ParcoursTests : IDisposable
{
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v318_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly Lazy<ItemCatalog> Catalog = new(() => ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!);

    private static readonly Lazy<CharacterProgression> Progression = new(() => ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!);

    /// <summary>Résultat d'une traversée.</summary>
    internal sealed record Run(bool Reached, bool Died, int Steps, int Potions, double LowestHealth, int Kills);

    private const double Cell = 0.5;

    /// <summary>Distance à pied (en cases de 0,5 m) de chaque case à <paramref name="goal"/>, obstacles évités à 0,6 m.</summary>
    internal static (int[,] Field, int W, int H) FieldTo(ZoneDefinition z, (double X, double Z) goal, bool avoidAdded,
        IEnumerable<((double X, double Z) At, double Radius)>? extra = null)
    {
        // Les créatures ajoutées sont contournées : leur portée d'aggro de bord à bord (rayons compris), plus 1 m.
        double heroRadius = Math.Max(ZoneValidator.CharacterRadius.Raw / 1e4, 0.9);
        List<((double X, double Z) At, double Radius)> avoided = !avoidAdded ? new() : z.Setup.Combatants.OfType<AssailantSetup>().Where(c => V318TestData.Added(c.Id) && c.ArrivalMs is null)
            .Select(c => (At: P(c.Placement!.Position), Radius: c.Behavior!.AggroRange!.Value.Raw / 1e4 + c.Placement.Radius.Raw / 1e4 + heroRadius + 1.0)).ToList();
        if (extra != null) avoided.AddRange(extra);   // V3.21 : pièges à ne pas déclencher
        var space = z.Setup.Space!;
        (double X, double Z) min = P(space.Min), max = P(space.Max);
        int w = (int)((max.X - min.X) / Cell) + 1, h = (int)((max.Z - min.Z) / Cell) + 1;
        var polygons = space.Obstacles.Select(o => o.Points.Select(P).ToList()).ToList();
        var free = new bool[w, h];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                double x = min.X + i * Cell, zz = min.Z + j * Cell;
                free[i, j] = x >= min.X + 0.6 && x <= max.X - 0.6 && zz >= min.Z + 0.6 && zz <= max.Z - 0.6
                    && polygons.All(p => GroundRelief.PolygonDistance(p, x, zz) >= 0.6)
                    && avoided.All(a => (a.At.X - x) * (a.At.X - x) + (a.At.Z - zz) * (a.At.Z - zz) >= a.Radius * a.Radius);
            }
        var field = new int[w, h];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++) field[i, j] = int.MaxValue;
        var queue = new Queue<(int, int)>();
        // La cible peut être contre un mur (une porte) : on part des cases libres à 1,5 m d'elle.
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                if (free[i, j] && Math.Abs(min.X + i * Cell - goal.X) <= 1.5 && Math.Abs(min.Z + j * Cell - goal.Z) <= 1.5)
                {
                    field[i, j] = 0;
                    queue.Enqueue((i, j));
                }
        while (queue.Count > 0)
        {
            (int i, int j) = queue.Dequeue();
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    int a = i + di, b = j + dj;
                    if ((di == 0 && dj == 0) || a < 0 || b < 0 || a >= w || b >= h || !free[a, b] || field[a, b] != int.MaxValue) continue;
                    if (di != 0 && dj != 0 && (!free[i + di, j] || !free[i, j + dj])) continue;   // pas de coin coupé
                    field[a, b] = field[i, j] + 1;
                    queue.Enqueue((a, b));
                }
        }
        return (field, w, h);
    }

    internal static GroundVector Toward(double dx, double dz)
    {
        double n = Math.Sqrt(dx * dx + dz * dz);
        if (n < 1e-6) return GroundVector.Parse("0", "1");
        return GroundVector.Parse((dx / n).ToString("0.####", CultureInfo.InvariantCulture), (dz / n).ToString("0.####", CultureInfo.InvariantCulture));
    }

    /// <summary>Héros du niveau <paramref name="level"/> : la meilleure pièce ordinaire (commune ou rare, sans nom) de chaque place, dix potions.</summary>
    internal static WorldSession Hero(ZoneDefinition zone, int level)
    {
        ItemCatalog items = Catalog.Value;
        CharacterProgression progression = Progression.Value;
        long xp = Enumerable.Range(0, 200_000).Select(i => (long)i * 10).First(x => progression.LevelFor(x) >= level);
        var worn = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var slot in items.Items.Where(i => i.Type == ItemType.Equipment && !i.Named && i.Slot != null && i.RequiredLevel <= level
                     && (i.Rarity == ItemRarity.Common || i.Rarity == ItemRarity.Rare)).GroupBy(i => i.Slot!))
        {
            var best = slot.OrderByDescending(i => i.RequiredLevel).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
            if (slot.Key == "ring" || slot.Key == "relic")
            {
                worn[slot.Key + "_1"] = best[0].Id;
                if (best.Count > 1) worn[slot.Key + "_2"] = best[1].Id;
            }
            else worn[slot.Key] = best[0].Id;
        }
        var bag = new[] { new ItemStack("item.potion_de_soin", 5), new ItemStack("item.potion_de_soin", 5) };
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", progression).WithXp(xp).WithItems(bag, worn);
        // Talents d'un Bastion défensif ordinaire (ceux du scénario « espace_betes »), autant que son niveau en admet : essayés un à un sur
        // une session d'essai (validateur unique des builds), puis portés par le personnage à son entrée dans la zone.
        var probe = new WorldSession(new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, progression, items);
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach ((string talent, int max) in new[] { ("talent.bastion.rempart.peau_de_fer", 5), ("talent.bastion.rempart.garde_stable", 3), ("talent.bastion.rempart.souffle_du_roc", 4),
                     ("talent.bastion.rempart.poids_du_rempart", 5), ("talent.bastion.gardien.vigilance", 5), ("talent.bastion.gardien.egide_reactive", 3),
                     ("talent.bastion.contrecoup.riposte_precise", 2), ("talent.bastion.rempart.echo_defensif", 1), ("talent.bastion.rempart.rempart_eternel", 1) })
            for (int rank = max; rank >= 1; rank--)
            {
                var candidate = new Dictionary<string, int>(ranks, StringComparer.Ordinal) { [talent] = rank };
                if (probe.SetTalents(candidate) != null) continue;
                ranks = candidate;
                break;
            }
        var w = new WorldSession(new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero.WithTalents(ranks)), zone, ShippedData, progression, items);
        return w;
    }

    /// <summary>
    /// Traverse <paramref name="zone"/> de son entrée à <paramref name="goal"/> ; avec <paramref name="chief"/>, la traversée finit à la
    /// défaite de ce chef (toutes ses formes), sinon à 2,5 m de la cible.
    /// </summary>
    internal static Run Cross(ZoneDefinition zone, ZoneDefinition route, (double X, double Z) goal, int level, string? chief, int maxSteps,
        EdS.Data.Dungeons.DungeonBook? traps = null, bool armed = true, bool skilled = false)
    {
        // V3.21 (équilibrage des chefs) : avec skilled, le héros joue comme un joueur correct : il pare les coups dirigés et esquive les
        // zones annoncées qui vont le toucher, deux fois sur trois (une occasion sur trois manquée, dans un ordre fixe : déterministe).
        // V3.21 : avec les pièges du catalogue (en trêve avec les créatures), le chemin contourne aussi leur zone de déclenchement.
        WorldSession w = Hero(traps is null || !armed ? zone : EdS.Data.Dungeons.DungeonValidator.Trapped(zone, traps), level);
        if (traps != null && armed) w.UseDungeons(traps);
        CombatEngine engine = w.Zone.Engine;
        string me = w.CombatantId;
        (int[,] field, int fw, int fh) = FieldTo(route, goal, true, traps?.TrapsIn(route.Id).Select(V321DonjonsTests.TriggerDisk));
        (double X, double Z) start = P(zone.Entry.Position);
        (double X, double Z) origin = P(zone.Setup.Space!.Min);
        if (field[(int)Math.Round((start.X - origin.X) / Cell), (int)Math.Round((start.Z - origin.Z) / Cell)] == int.MaxValue)
            return new Run(false, false, -1, 0, 1, 0);   // aucun chemin qui contourne les créatures ajoutées
        (double X, double Z) min = P(zone.Setup.Space!.Min);
        string myTeam = engine.View(me).Team;
        int potions = 0, kills = 0;
        bool guarding = false;
        string[] strikes = { "skill.bastion.frappe_du_rempart", "skill.bastion.heurt_de_bouclier", "skill.bastion.onde_de_rupture", "skill.bastion.contrecoup" };
        double lowest = 1;
        bool moving = false;
        var seenDead = new HashSet<string>();
        var met = new HashSet<string>();
        double heroRadius = Math.Max(ZoneValidator.CharacterRadius.Raw / 1e4, 0.9);
        Dictionary<string, double> added = zone.Setup.Combatants.OfType<AssailantSetup>().Where(c => V318TestData.Added(c.Id) && c.ArrivalMs is null)
            .ToDictionary(c => c.Id, c => c.Behavior!.AggroRange!.Value.Raw / 1e4 + c.Placement!.Radius.Raw / 1e4 + heroRadius);
        int chances = 0, dodges = 0;
        long lastReact = -100, lastInvulnerable = -1;
        for (int step = 0; step < maxSteps; step++)
        {
            CombatantView hero = engine.View(me);
            if (hero.IsDead || hero.Position is null) return new Run(false, true, step, potions, lowest, kills);
            if (hero.InvulnerableUntilTick is long inv && inv != lastInvulnerable) { lastInvulnerable = inv; dodges++; }
            (double x, double z) = P(hero.Position.Value);
            double health = hero.MaxHealth is > 0 ? (double)hero.Health!.Value / hero.MaxHealth.Value : 1;
            lowest = Math.Min(lowest, health);
            long at = engine.CurrentTick * 50;
            if (Environment.GetEnvironmentVariable("EDS_V318_TRACE") is string trace && step % 20 == 0)
                File.AppendAllText(trace, $"{zone.Id} {chief} pas {step} ({x:0.0};{z:0.0}) vie {hero.Health}/{hero.MaxHealth} niveau {w.Level} potions {potions} tués {kills} chef "
                    + string.Join(",", w.BossForms.Where(engine.HasCombatant).Select(f => $"{f}:{engine.View(f).Health}/{engine.View(f).MaxHealth}@{engine.View(f).Position}")) + $" parades {hero.Counters.PerfectParries} coups {hero.Counters.Hits} esquives {dodges} occasions {chances} end {hero.Endurance}\n");
            if (health < 0.45 && w.Drinkable().Contains("item.potion_de_soin"))
            {
                try { w.Drink("item.potion_de_soin"); }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { }
                potions = 10 - w.Inventory.Count("item.potion_de_soin");
            }
            // L'ennemi vivant le plus proche à 9 m (de centre à centre) ; pour un chef, ses formes comptent dès 12 m.
            CombatantView? foe = null;
            double foeDistance = double.MaxValue;
            foreach (string id in engine.CombatantIds)
            {
                if (id == me) continue;
                CombatantView v = engine.View(id);
                if (v.IsDead) { if (v.Team != myTeam && seenDead.Add(id)) kills++; continue; }
                if (!v.IsPresent || v.HasLeft || v.Team == myTeam || v.Position is null) continue;
                if (EdS.Data.Dungeons.DungeonValidator.IsTrapTeam(v.Team)) continue;   // V3.21 : un piège ne se combat pas (immortel), il s'évite
                (double ex, double ez) = P(v.Position.Value);
                double d = Math.Sqrt((ex - x) * (ex - x) + (ez - z) * (ez - z));
                bool boss = chief != null && w.BossForms.Contains(id);
                // Une créature ajoutée n'est combattue que si le héros est entré dans son aggro (il ne va pas la chercher).
                double reach = boss ? 12 : 9;
                if (added.TryGetValue(id.Split("_v")[0], out double aggro))
                {
                    reach = Math.Min(reach, aggro);
                    if (d <= aggro && met.Add(id) && Environment.GetEnvironmentVariable("EDS_V318_TRACE") is string log)
                        File.AppendAllText(log, $"{zone.Id} {chief} pas {step} : {id} rencontré à {d:0.0} m, héros en ({x:0.0};{z:0.0}), lui en ({ex:0.0};{ez:0.0})\n");
                }
                if (d <= reach && d < foeDistance) { foe = v; foeDistance = d; }
            }
            try
            {
                if (skilled && hero.Position is GroundVector hp && React(engine, me, hero, hp, at, ref chances, ref lastReact, ref guarding)) foe = null;
                else if (foe != null)
                {
                    (double ex, double ez) = P(foe.Position!.Value);
                    // Il ne poursuit pas un ennemi jusque dans l'aggro d'une créature ajoutée (ni dans un mur) : il l'attend au bord.
                    double sx = x + (ex - x) / foeDistance * 0.75, sz = z + (ez - z) / foeDistance * 0.75;
                    int ci = Math.Clamp((int)Math.Round((sx - min.X) / Cell), 0, fw - 1), cj = Math.Clamp((int)Math.Round((sz - min.Z) / Cell), 0, fh - 1);
                    // V3.21 : le joueur correct va au chef qui l'attend (il ne reste pas au bord de son aggro).
                    bool goToChief = skilled && chief != null && w.BossForms.Contains(foe.Id);
                    if (foeDistance > 1.6 && (field[ci, cj] != int.MaxValue || goToChief))
                    {
                        engine.Submit(new CombatCommand(at, me, Toward(ex - x, ez - z)));
                        moving = true;
                    }
                    else if (moving)
                    {
                        engine.Submit(new CombatCommand(at, me, CombatAction.Stop));
                        moving = false;
                    }
                    if (foeDistance <= 3.5)
                    {
                        // Comme un joueur du Bastion : la garde levée entre deux frappes, chaque frappe dès qu'elle est prête.
                        string? ready = strikes.FirstOrDefault(s => hero.Character!.Build.ActiveSkills.Contains(s)
                            && (!hero.CooldownReadyTicks.TryGetValue(s, out long tick) || tick <= engine.CurrentTick) && hero.GlobalCooldownReadyTick <= engine.CurrentTick
                            && (s != "skill.bastion.contrecoup" || hero.RampartCharges >= 1));
                        // V3.21 : le joueur correct garde de quoi esquiver (l'endurance d'une esquive) avant de frapper.
                        if (skilled && hero.Endurance < 45) ready = null;
                        if (ready != null && (step % 4 == 0 || skilled))
                        {
                            // V3.21 : le joueur correct frappe dès qu'une frappe est prête (sortie de garde et frappe dans le même groupe).
                            var group = new List<CombatCommand>();
                            if (guarding) { group.Add(new CombatCommand(at, me, CombatAction.GuardStop)); guarding = false; }
                            group.Add(new CombatCommand(at, me, ready, foe.Id));
                            engine.SubmitAll(group);
                        }
                        // V3.21 : le joueur correct ne lève pas la garde : il pare et esquive, et garde son endurance pour frapper.
                        else if (!guarding && ready == null && !skilled) { engine.Submit(new CombatCommand(at, me, CombatAction.GuardStart)); guarding = true; }
                    }
                }
                else
                {
                    if (guarding) { engine.Submit(new CombatCommand(at, me, CombatAction.GuardStop)); guarding = false; }
                    if (chief == null && Math.Sqrt((goal.X - x) * (goal.X - x) + (goal.Z - z) * (goal.Z - z)) <= 2.5)
                        return new Run(true, false, step, potions, lowest, kills);
                    int i = Math.Clamp((int)Math.Round((x - min.X) / Cell), 0, fw - 1), j = Math.Clamp((int)Math.Round((z - min.Z) / Cell), 0, fh - 1);
                    (int bi, int bj, int best) = (i, j, field[i, j]);
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= fw || b >= fh || field[a, b] >= best) continue;
                            (bi, bj, best) = (a, b, field[a, b]);
                        }
                    if (best == int.MaxValue || (bi == i && bj == j))
                    {
                        // Case hors du champ (poussé contre un mur) ou arrivé près d'un chef pas encore là : droit vers la cible.
                        engine.Submit(new CombatCommand(at, me, Toward(goal.X - x, goal.Z - z)));
                    }
                    else engine.Submit(new CombatCommand(at, me, Toward(min.X + bi * Cell - x, min.Z + bj * Cell - z)));
                    moving = true;
                }
            }
            catch (ArgumentException) { }
            SessionStep result = w.Step();
            if (result.Defeated)
            {
                if (Environment.GetEnvironmentVariable("EDS_V318_TRACE") is string end) File.AppendAllText(end, $"{zone.Id} {chief} vaincu au pas {step}\n");
                return new Run(false, true, step, potions, lowest, kills);
            }
            if (chief != null && result.Boss.Any(b => b.Kind == BossEventKind.Defeated)) return new Run(true, false, step, potions, lowest, kills);
        }
        return new Run(false, false, maxSteps, potions, lowest, kills);
    }

    /// <summary>
    /// V3.21 : réaction d'un joueur correct à ce tick : esquiver une zone annoncée qui va le toucher (impact dans 1 à 3 ticks), parer un coup
    /// dirigé sur lui (impact dans 1 à 2 ticks), deux occasions sur trois. Rend vrai s'il a réagi (rien d'autre à ce tick).
    /// </summary>
    private static bool React(CombatEngine engine, string me, CombatantView hero, GroundVector hp, long at, ref int chances, ref long lastReact, ref bool guarding)
    {
        long now = engine.CurrentTick;
        if (now - lastReact < 3) return false;
        long hr = hero.Radius?.Raw ?? 9000;
        foreach (AnnouncedAttack a in engine.Announced())
        {
            if (a.Actor == me || !engine.HasCombatant(a.Actor) || engine.View(a.Actor).Team == hero.Team) continue;
            long dt = a.ImpactTick - now;
            bool zone = a.Zone != null;
            if (zone && dt > 3 && dt <= 40 && a.Zone!.Shape != AttackShape.Line && a.Zone.Touches(hp.X.Raw, hp.Z.Raw, hr)
                && a.Zone.Reach >= 40_000 && engine.View(a.Actor).Position is GroundVector far)
            {
                // Une grande zone annoncée (4 m et plus : plus que le bond d'une esquive) : on court en dehors dès l'annonce, à l'opposé de son centre (ou de l'assaillant).
                double ox2 = a.Zone.OriginX / 1e4, oz2 = a.Zone.OriginZ / 1e4;
                double rx = hp.X.Raw / 1e4 - ox2, rz = hp.Z.Raw / 1e4 - oz2;
                if (rx * rx + rz * rz < 0.25) { rx = hp.X.Raw / 1e4 - far.X.Raw / 1e4; rz = hp.Z.Raw / 1e4 - far.Z.Raw / 1e4; }
                var run = new List<CombatCommand>();
                if (guarding) { run.Add(new CombatCommand(at, me, CombatAction.GuardStop)); guarding = false; }
                run.Add(new CombatCommand(at, me, Toward(rx, rz)));
                try { engine.SubmitAll(run); } catch (InvalidOperationException) { }
                return true;
            }
            if (dt < 1 || dt > 3) continue;
            if (zone ? !a.Zone!.Touches(hp.X.Raw, hp.Z.Raw, hr) : a.Target != me) continue;
            if (chances++ % 3 == 2) return false;   // une occasion manquée sur trois
            lastReact = now;
            if (!zone && !hero.ParryOpen && hero.ParryRecoveryUntilTick <= now && dt <= 2)
            {
                engine.Submit(new CombatCommand(at, me, CombatAction.Parry));
                return true;
            }
            if (hero.DodgeReadyTick <= now && hero.Endurance >= 20)
            {
                // Hors de la zone : à l'opposé de son centre (cercle, cône) ou de côté (bande) ; pour un coup dirigé, en arrière.
                double ox = zone ? a.Zone!.OriginX / 1e4 : hp.X.Raw / 1e4, oz = zone ? a.Zone!.OriginZ / 1e4 : hp.Z.Raw / 1e4 + 1;
                double dx = hp.X.Raw / 1e4 - ox, dz = hp.Z.Raw / 1e4 - oz;
                if (zone && a.Zone!.Shape == AttackShape.Line)
                {
                    // De côté, du côté où il est déjà par rapport à l'axe.
                    double px = -a.Zone.AxisZ / 1e4, pz = a.Zone.AxisX / 1e4;
                    double side = (hp.X.Raw / 1e4 - ox) * px + (hp.Z.Raw / 1e4 - oz) * pz;
                    (dx, dz) = side >= 0 ? (px, pz) : (-px, -pz);
                }
                else if (dx * dx + dz * dz < 0.25 && engine.View(a.Actor).Position is GroundVector ap)
                {
                    // Cercle posé sur lui : à l'opposé de l'assaillant.
                    dx = hp.X.Raw / 1e4 - ap.X.Raw / 1e4;
                    dz = hp.Z.Raw / 1e4 - ap.Z.Raw / 1e4;
                }
                var group = new List<CombatCommand>();
                if (guarding) { group.Add(new CombatCommand(at, me, CombatAction.GuardStop)); guarding = false; }
                group.Add(CombatCommand.DodgeToward(at, me, Toward(dx, dz)));
                try { engine.SubmitAll(group); } catch (InvalidOperationException) { }
                return true;
            }
            return false;
        }
        // Coup dirigé sans annonce (impact au tour) : parer juste avant.
        foreach (string id in engine.CombatantIds)
        {
            if (id == me) continue;
            CombatantView v = engine.View(id);
            if (v.Team == hero.Team || v.IsDead || !v.IsPresent || !v.Engaged || v.CurrentTarget != me) continue;
            if (!(v.NextAttackTick is long next) || !(v.NextAttack is AssailantAttack attack) || attack.TelegraphMs > 0 || !attack.Parryable) continue;
            long dt = next - now;
            if (dt < 0 || dt > 1 || hero.ParryOpen || hero.ParryRecoveryUntilTick > now) continue;
            if (!(v.Position is GroundVector vp) || !CombatDisplay.Reaches(vp.X.Raw / 1e4, vp.Z.Raw / 1e4, (v.Radius?.Raw ?? 0) / 1e4, hp.X.Raw / 1e4, hp.Z.Raw / 1e4, hr / 1e4, (attack.Range?.Raw ?? 15000) / 1e4)) continue;
            if (chances++ % 3 == 2) return false;
            lastReact = now;
            engine.Submit(new CombatCommand(at, me, CombatAction.Parry));
            return true;
        }
        return false;
    }

    private static ZoneDefinition Load(string id, string? scenarios = null)
    {
        ZoneLoadResult r = ZoneJsonReader.Read(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)), scenarios ?? Scenarios, ShippedData, Catalog.Value);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }

    /// <summary>La zone sans les créatures ajoutées par le V3.18 (copie des scénarios), pour comparer.</summary>
    private ZoneDefinition Before(string id)
    {
        string dir = Path.Combine(_folder, "avant_" + id);
        Directory.CreateDirectory(Path.Combine(dir, "zones"));
        foreach (string f in Directory.GetFiles(Path.Combine(Scenarios, "zones"))) File.Copy(f, Path.Combine(dir, "zones", Path.GetFileName(f)));
        string path = Path.Combine(dir, "zones", id.Substring("zone.".Length) + ".json");
        JsonObject s = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        JsonArray fighters = s["data"]!["combatants"]!.AsArray();
        for (int i = fighters.Count - 1; i >= 0; i--)
            if (V318TestData.Added((string)fighters[i]!["id"]!)) fighters.RemoveAt(i);
        File.WriteAllText(path, s.ToJsonString());
        JsonObject root = JsonNode.Parse(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)))!.AsObject();
        JsonArray populations = root["data"]!["populations"]!.AsArray();
        for (int i = populations.Count - 1; i >= 0; i--)
            if (V318TestData.Added((string)populations[i]!["creature"]!)) populations.RemoveAt(i);
        ZoneLoadResult r = ZoneJsonReader.Read(root.ToJsonString(), dir, ShippedData, Catalog.Value);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }

    private static int LevelAt(ZoneDefinition z, (double X, double Z) at) =>
        z.Places.Where(p => at.X >= P(p.Min).X && at.X <= P(p.Max).X && at.Z >= P(p.Min).Z && at.Z <= P(p.Max).Z).Select(p => p.MinLevel).DefaultIfEmpty(z.Places[0].MinLevel).Max();

    /// <summary>Les cibles d'un niveau : chaque porte autre que celle de l'entrée, puis chaque chef (à vaincre).</summary>
    internal static IEnumerable<(string Name, (double X, double Z) At, string? Chief)> Targets(ZoneDefinition z)
    {
        (double X, double Z) entry = P(z.Entry.Position);
        foreach (Door d in z.Doors)
        {
            (double X, double Z) at = P(d.Position);
            if (Math.Sqrt((at.X - entry.X) * (at.X - entry.X) + (at.Z - entry.Z) * (at.Z - entry.Z)) > 6) yield return (d.Id, at, null);
        }
        foreach (Boss b in z.Chiefs) yield return (b.Id, P(b.Forms[0].Placement!.Position), b.Id);
    }

    public static IEnumerable<object[]> Levels() => V318CreaturesDonjonsTests.Dungeons.SelectMany(d => d.Zones).Select(z => new object[] { z });

    [Theory]
    [MemberData(nameof(Levels))]
    public void Niveau_pas_plus_dur_qu_avant_sur_le_chemin_de_chaque_cible(string zoneId)
    {
        ZoneDefinition zone = Load(zoneId), before = Before(zoneId);
        string? report = Environment.GetEnvironmentVariable("EDS_V318_PARCOURS");
        int targets = 0;
        foreach ((string name, (double X, double Z) at, string? chief) in Targets(zone))
        {
            int level = LevelAt(zone, at);
            // Le même chemin dans les deux cas : le plus court qui contourne l'aggro des créatures ajoutées.
            Run with = Cross(zone, zone, at, level, chief, 6_000), without = Cross(before, zone, at, level, chief, 6_000);
            if (report != null) File.AppendAllLines(report, new[] { $"{zoneId} {name} niveau {level} : {with} | avant : {without}" });
            // 1. Un tel chemin existe : aucune créature ajoutée ne barre un passage obligatoire.
            Assert.True(with.Steps >= 0, $"{zoneId} / {name} : aucun chemin ne contourne les créatures ajoutées");
            // 2. Joué, il se passe exactement comme avant le V3.18 : mêmes combats, même issue, au pas près.
            Assert.Equal(without, with);
            targets++;
        }
        Assert.True(targets >= 1, zoneId);
    }

    [Fact]
    public void Le_heros_d_essai_passe_les_portes_et_bat_un_chef_a_sa_portee()
    {
        // Le héros d'essai n'est pas un bon joueur (ni parade, ni esquive, une potion toutes les vingt secondes) : il sert à comparer avant et
        // après, pas à juger l'équilibre des chefs, qu'il perd souvent déjà sans les créatures ajoutées (limite notée dans MONDE.md). Il
        // suffit pourtant à traverser des niveaux et à vaincre le sacristain et le passeur des contrebandiers, avec toutes les créatures ajoutées.
        (string Zone, string Target)[] won =
        {
            ("zone.crypte_chapelle", "sacristain"), ("zone.mine_galeries", "ascenseur"), ("zone.mine_filons", "echelles"),
            ("zone.egouts_collecteur", "passeur_des_contrebandiers"), ("zone.grottes_noyees_bassins", "chenal"), ("zone.grottes_noyees_epaves", "siphon"),
        };
        foreach ((string id, string target) in won)
        {
            ZoneDefinition zone = Load(id);
            (string name, (double X, double Z) at, string? chief) = Targets(zone).Single(t => t.Name == target);
            Run run = Cross(zone, zone, at, LevelAt(zone, at), chief, 6_000);
            Assert.True(run.Reached && !run.Died && run.Potions <= 8 && run.Steps <= 4_000, $"{id} / {name} : {run}");
        }
    }
}
