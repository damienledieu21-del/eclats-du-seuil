using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V2.97 (essais automatiques du 3 décembre 2026 : village à 15,6 images/s, « monde (Advance) » à 30-70 ms par image lente, mémoire
/// ramassée toutes les 1,3 s) : pendant le combat du loup du moulin, la simulation fabriquait 1,2 Mo par tick. Les questions « qui peut
/// mourir », « un ennemi près de moi », « quels retours afficher » fabriquaient la vue entière (et la cible) de chaque combattant de la zone,
/// et chaque question d'hostilité une chaîne. Les réponses légères doivent dire exactement ce que disait la vue.
/// </summary>
[Trait("Category", "World")]
public sealed class V297VillageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v297_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>Une partie au moulin du village (portes passées comme l'essai automatique).</summary>
    private AdventureSession AtTheMill()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo pass = typeof(AdventureSession).GetMethods(Hidden).Single(m => m.Name == "Pass" && m.GetParameters().Length == 1);
        FieldInfo zone = typeof(AdventureSession).GetField("_zone", Hidden)!;
        foreach (string door in new[] { "porte_moulin_interieur", "sortie" })
        {
            Assert.True((bool)pass.Invoke(a, new object?[] { ((ZoneDefinition)zone.GetValue(a)!).DoorOf(door) })!, door);
            a.Advance(0.05);
        }
        Assert.Equal("zone.vallons", a.CurrentZone);
        return a;
    }

    private static void SameCounters(CombatantCounters expected, CombatantCounters actual, string id)
    {
        Assert.True(expected.DamageDealt == actual.DamageDealt && expected.DamageTaken == actual.DamageTaken && expected.DamageAbsorbed == actual.DamageAbsorbed
            && expected.DamageMitigated == actual.DamageMitigated && expected.Hits == actual.Hits && expected.CriticalHits == actual.CriticalHits
            && expected.SkillsCast == actual.SkillsCast && expected.UltimatesCast == actual.UltimatesCast && expected.CommandsRejected == actual.CommandsRejected
            && expected.Blocks == actual.Blocks && expected.PerfectParries == actual.PerfectParries && expected.FailedParries == actual.FailedParries
            && expected.GuardBreaks == actual.GuardBreaks, id);
    }

    [Fact]
    public void La_presence_et_les_compteurs_disent_comme_la_vue_et_les_ennemis_proches_sont_les_memes()
    {
        AdventureSession a = AtTheMill();
        int combatants = 0, enemyLists = 0;
        for (int frame = 0; frame < 15 * 30; frame++)
        {
            a.Advance(1.0 / 15);
            a.DrainMessages();
            if (frame % 15 != 0) continue;
            CombatEngine engine = a.World.Zone.Engine;
            string me = a.World.CombatantId;
            foreach (string id in engine.CombatantIds)
            {
                CombatantView v = engine.View(id);
                CombatantPresence p = engine.PresenceOf(id);
                Assert.Equal(v.IsPresent, p.IsPresent);
                Assert.Equal(v.HasLeft, p.HasLeft);
                Assert.Equal(v.ArrivalTick, p.ArrivalTick);
                Assert.Equal(v.MaxHealth != null, p.Mortal);
                Assert.Equal(v.IsDead, p.IsDead);
                Assert.Equal(v.Team, p.Team);
                Assert.Equal(v.Engaged, p.Engaged);
                Assert.Equal(v.Position, p.Position);
                Assert.Equal(v.Radius, p.Radius);
                SameCounters(v.Counters, engine.CountersOf(id), id);
                Assert.Equal(CombatDisplay.LivingEnemies(engine, me, null).Any(e => e.Id == id), CombatDisplay.IsLivingEnemy(engine, me, id));
                combatants++;
            }
            Assert.False(CombatDisplay.IsLivingEnemy(engine, me, "personne"));
            // Les ennemis proches : ceux d'avant la V2.97 (tous les vivants en vue, puis la portée, puis la distance), dans le même ordre.
            foreach (IReadOnlyList<ConvexPolygon>? sight in new[] { null, CombatDisplay.SightObstacles(engine.Setup.Space) })
                foreach (Fixed range in new[] { Fixed.FromInt(8), Fixed.FromInt(25), Fixed.FromInt(400) })
                {
                    GroundVector at = engine.View(me).Position!.Value;
                    long limit = range.Raw * range.Raw;
                    OtherState[] before = CombatDisplay.LivingEnemies(engine, me, sight)
                        .Select(o => (o, d: o.View.Position is GroundVector q ? (long?)((q.X.Raw - at.X.Raw) * (q.X.Raw - at.X.Raw) + (q.Z.Raw - at.Z.Raw) * (q.Z.Raw - at.Z.Raw)) : null))
                        .Where(x => x.d is long d && d <= limit).OrderBy(x => x.d!.Value).Select(x => x.o).ToArray();
                    OtherState[] now = CombatDisplay.NearbyEnemies(engine, me, sight, range).ToArray();
                    Assert.Equal(before.Select(o => o.Id), now.Select(o => o.Id));
                    Assert.Equal(before.Select(o => o.NextAttackSeconds), now.Select(o => o.NextAttackSeconds));
                    Assert.All(now, o => Assert.True(o.IsEnemy && o.InSight));
                    enemyLists += now.Length;
                }
        }
        Assert.True(combatants > 1000, $"{combatants} combattants comparés");
        Assert.True(enemyLists > 0, "aucun ennemi proche comparé : le loup du moulin n'est plus là ?");
    }

    [Fact]
    public void Le_combat_du_moulin_fabrique_moins_de_250_Ko_par_tick()
    {
        AdventureSession a = AtTheMill();
        for (int frame = 0; frame < 15 * 5; frame++) a.Advance(1.0 / 15);   // chauffe
        long before = GC.GetAllocatedBytesForCurrentThread();
        int ticks = 0;
        for (int frame = 0; frame < 15 * 30; frame++)
        {
            ticks += a.Advance(1.0 / 15);
            a.DrainMessages();
        }
        long perTick = (GC.GetAllocatedBytesForCurrentThread() - before) / Math.Max(1, ticks);
        // Avant la V2.97 : 1,2 Mo par tick (essai du moulin, partie de Damien) ; après : environ 0,1 Mo.
        Assert.True(perTick < 250 * 1024, $"{perTick / 1024} Ko par tick");
    }

    [Fact]
    public void Les_gravats_des_ruines_sont_des_rochers()
    {
        // Damien, 3 décembre 2026, 9 h 55 : « remplace le » (le tas d'éclats, une galette grise posée dans l'herbe).
        Assert.Equal("ruine:gravats", RebuildDecor.RuinRubble);
        Assert.Equal(3, RebuildDecor.RubbleRocks.Count);
        Assert.All(RebuildDecor.RubbleRocks, r => Assert.True(Math.Abs(r.Side) + r.Size / 2 <= RebuildDecor.RuinLength(RebuildDecor.RuinRubble) / 2 + 0.6 && r.Size >= 0.4));
        Assert.Equal(0.8, RebuildDecor.RuinHeight(RebuildDecor.RuinRubble));
        string view = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SpaceView.Rebuilds.cs"));
        Assert.Contains("if (RubbleRocks(holder.transform, x, z)) return;", view, StringComparison.Ordinal);
        Assert.Contains("name = RebuildDecor.Chips;", view, StringComparison.Ordinal);   // repli sans rochers : le tas de la carrière
        Assert.Contains("GameObject rock = StyleLook.Decor(holder, StyleSlot.Rock, id, at, 0f,", view, StringComparison.Ordinal);
        Assert.Contains("RuinLook(rock);", view, StringComparison.Ordinal);   // la pierre assombrie des ruines
    }

    [Fact]
    public void Les_reponses_legeres_sont_branchees()
    {
        string zone = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "Zone.cs"));
        Assert.Contains("CombatantPresence view = _engine.PresenceOf(combatant);", zone, StringComparison.Ordinal);
        Assert.Contains("if (_dead.Contains(combatant) || !_engine.PresenceOf(combatant).IsDead) continue;", zone, StringComparison.Ordinal);
        string populations = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "ZonePopulations.cs"));
        Assert.Contains("CombatantPresence v = engine.PresenceOf(life.Current);", populations, StringComparison.Ordinal);
        string display = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "CombatDisplay.cs"));
        Assert.Contains("CombatantCounters after = engine.CountersOf(id);", display, StringComparison.Ordinal);
        string setup = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Domain", "Combat", "CombatSetup.cs"));
        Assert.Contains("public bool AtTruce(string a, string b) => _truces.Count > 0 && _truces.Contains(TrucePair(a, b));", setup, StringComparison.Ordinal);
    }
}
