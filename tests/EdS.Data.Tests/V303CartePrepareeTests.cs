using System;
using System.IO;
using System.Linq;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.03 (9/n) : carte, Bourg, champs et relief de la zone calculés d'avance sur le fil qui lit la partie (<see cref="MapWarmup"/>) ;
/// le fil du jeu reprend la même carte (gardée par la session) et un relief identique à celui qu'il aurait calculé.
/// </summary>
[Trait("Category", "World")]
public sealed class V303CartePrepareeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v303c_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession Session() =>
        AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));

    private static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);

    private static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    [Fact]
    public void La_carte_preparee_est_celle_du_jeu_et_le_relief_est_identique()
    {
        AdventureSession session = Session();
        MapWarmup.Prepared prepared = MapWarmup.Prepare(session);
        AdventureMap map = session.Map;
        Assert.Same(map.Whole, prepared.Whole);   // carte gardée : le fil du jeu reprend la même
        Assert.True(prepared.Fits(map));
        Assert.Same(map.Whole.Bourg, map.Whole.Bourg);
        GroundRelief fresh = GroundRelief.For(map.Whole);
        Assert.Equal(fresh.IsFlat, prepared.Relief.IsFlat);
        var random = new Random(3031204);
        for (int k = 0; k < 4000; k++)
        {
            double x = map.Whole.MinX - 100 + random.NextDouble() * (map.Whole.MaxX - map.Whole.MinX + 200);
            double z = map.Whole.MinZ - 100 + random.NextDouble() * (map.Whole.MaxZ - map.Whole.MinZ + 200);
            Assert.True(Same(fresh.Height(x, z), prepared.Relief.Height(x, z)), FormattableString.Invariant($"hauteur en ({x}, {z})"));
        }
    }

    [Fact]
    public void Une_zone_revisitee_reprend_relief_Bourg_et_champs_d_une_visite_precedente()
    {
        // V3.05 (2e partie) : même signature : le relief est repris tel quel, le Bourg et les champs aussi ; même résultat qu'un calcul neuf.
        AdventureSession first = Session();
        MapWarmup.Prepared earlier = MapWarmup.Prepare(first);
        AdventureSession second = Session();
        MapWarmup.Prepared again = MapWarmup.Prepare(second, new[] { earlier });
        AdventureMap map = second.Map;
        Assert.NotSame(earlier.Whole, again.Whole);
        Assert.Equal(earlier.Whole.Signature, again.Whole.Signature);
        Assert.Same(earlier.Relief, again.Relief);
        Assert.True(again.Fits(map));
        Assert.Same(earlier.Whole.Bourg, map.Whole.Bourg);
        Assert.Same(earlier.Whole.AreaFields(earlier.Whole.Roads), map.Whole.AreaFields(map.Roads));
        Assert.Equal(GroundRelief.For(map.Whole).Height(10, 10), again.Relief.Height(10, 10));
        // Rien de repris d'une carte d'une autre signature, ni deux fois.
        Assert.False(map.Whole.Adopt(earlier.Whole));
        Assert.False(map.Whole.Adopt(null));
        Assert.True(map.Whole.SameContent(earlier.Whole));
        Assert.False(map.Whole.SameContent(null));
    }

    [Fact]
    public void Un_relief_prepare_ne_vaut_pas_pour_une_autre_carte()
    {
        MapWarmup.Prepared prepared = MapWarmup.Prepare(Session());
        AdventureSession other = Session();
        Assert.False(prepared.Fits(other.Map));
        Assert.False(prepared.Fits(null));
        Assert.Throws<ArgumentNullException>(() => MapWarmup.Prepare(null!));
    }

    [Fact]
    public void Le_jeu_prepare_la_carte_avec_la_partie_et_la_reprend_seulement_si_elle_vaut()
    {
        string game = Game("EdsGame.cs");
        Assert.Contains("prepared = MapWarmup.Prepare(session);", game);
        Assert.Contains("StyleWorld.UseRelief(_adventure.Map, _prepared != null && _prepared.Fits(_adventure.Map) ? _prepared.Relief : null);", game);
        Assert.Contains("SetRelief(prepared ?? GroundRelief.For(map));", Game("StyleWorld.cs"));
    }
}
