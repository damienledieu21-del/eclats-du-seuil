using EdS.Data.Zones;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V3.28.0 : l'enveloppe des quatorze dessous (plan, lumières, maillages, matières, caméra). Affichage seulement.</summary>
public class V3280DessousTests
{
    private static readonly IReadOnlyDictionary<string, DungeonTheme> Themes = new Dictionary<string, DungeonTheme>
    {
        ["zone.mine_galeries"] = DungeonTheme.Mine, ["zone.mine_filons"] = DungeonTheme.Mine, ["zone.mine_cristaux"] = DungeonTheme.Cave, ["zone.grotte_cascade"] = DungeonTheme.Cave,
        ["zone.crypte_abbaye"] = DungeonTheme.Crypt, ["zone.crypte_tombeau"] = DungeonTheme.Crypt, ["zone.crypte_reliquaire"] = DungeonTheme.Crypt, ["zone.crypte_chapelle"] = DungeonTheme.Crypt,
        ["zone.egouts_collecteur"] = DungeonTheme.Sewer, ["zone.egouts_citerne"] = DungeonTheme.Sewer, ["zone.galeries_seuil"] = DungeonTheme.Gallery, ["zone.galeries_eclats"] = DungeonTheme.Gallery,
        ["zone.grottes_noyees_bassins"] = DungeonTheme.Drowned, ["zone.grottes_noyees_epaves"] = DungeonTheme.Drowned,
    };

    private static readonly Lazy<IReadOnlyDictionary<string, DungeonPlan>> Plans = new(() => Themes.Keys.ToDictionary(id => id,
        id => DungeonPlan.Of(V16TestData.Interiors.Single(z => z.Id == id), V16TestData.Interiors)!));

    public static IEnumerable<object[]> Zones => Themes.Keys.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Zones))]
    public void Le_plan_reconnait_le_theme_les_murs_et_les_portes(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        Assert.Equal(Themes[id], plan.Theme);
        ZoneDefinition zone = V16TestData.Interiors.Single(z => z.Id == id);
        Assert.Equal(zone.Setup.Space!.Obstacles.Count, plan.Boxes.Count);
        Assert.Equal(zone.Doors.Count, plan.Doors.Count);
        // Tous les obstacles des dessous sont des rectangles droits : leur boîte est leur emprise exacte.
        Assert.All(zone.Setup.Space.Obstacles, o => Assert.Equal(4, o.Points.Count));
        foreach (DungeonEdge e in plan.Edges)
        {
            (double x, double z) = e.At(e.Length / 2);
            Assert.True(plan.Rock(x + e.Nx * 0.05, z + e.Nz * 0.05) < 0, "un pan regarde la roche");
            Assert.True(plan.Rock(x - e.Nx * 0.05, z - e.Nz * 0.05) > 0, "un pan n'a pas de roche derrière lui");
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Les_lumieres_sont_stables_bornees_et_hors_des_murs(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
        Assert.Equal(lamps, DungeonLamps.For(plan));
        Assert.InRange(lamps.Count, 5, 40);
        Assert.Equal(lamps.Count, lamps.Select(l => l.Id).Distinct().Count());
        Assert.All(lamps, l =>
        {
            Assert.InRange(l.Range, 3, 24);
            Assert.InRange(l.Power, 1, 30);
            if (l.Kind != DungeonLampKind.Day) Assert.True(plan.Rock(l.X, l.Z) < 0, l.Id + " est dans la roche");
            if (l.Mounted) Assert.Equal(1, l.Nx * l.Nx + l.Nz * l.Nz, 6);
        });
        Assert.Equal(plan.Doors.Count(d => d.Door.Outside), lamps.Count(l => l.Kind == DungeonLampKind.Day));
    }
}
