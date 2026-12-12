using System;
using System.Linq;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.V316AffichageTests;

namespace EdS.Data.Tests;

/// <summary>
/// V3.16 (défaut 9 de l'essai joué du 10 décembre 2026, soir : 6 à 9 s de voyage rapide, « presque tout pour les créatures ») : seuls les
/// corps proches se construisent sous l'écran de chargement, les autres ensuite, par lots, les plus proches d'abord.
/// </summary>
[Trait("Category", "Runtime")]
public class V316VoyageRapideTests
{
    [Fact]
    public void Corps_proches_sous_l_ecran_les_autres_ensuite_les_plus_proches_d_abord()
    {
        var spots = new (double X, double Z)?[20];
        for (int i = 0; i < 20; i++) spots[i] = (i * 10.0, 0.0);   // 0, 10, …, 190 m
        spots[3] = null;   // pas encore là
        int[] now = BodyBuild.AtLoad(spots, 0, 0, out int[] later);
        // À moins de 50 m (0 à 50, sans le 3), puis jusqu'à 8 en tout : 0, 1, 2, 4, 5, 6, 7, 8.
        Assert.Equal(new[] { 0, 1, 2, 4, 5, 6, 7, 8 }, now);
        Assert.Equal(new[] { 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 3 }, later);
        Assert.Equal(20, now.Length + later.Length);
        // Tous proches : tous sous l'écran.
        var near = Enumerable.Range(0, 30).Select(i => ((double, double)?)(i, i)).ToArray();
        Assert.Equal(30, BodyBuild.AtLoad(near, 0, 0, out int[] none).Length);
        Assert.Empty(none);
        Assert.True(BodyBuild.Continue(0, 1000));   // au moins un par image
        Assert.True(BodyBuild.Continue(3, 3.9));
        Assert.False(BodyBuild.Continue(1, BodyBuild.FrameBudgetMs));
        Assert.False(BodyBuild.Continue(1, double.NaN));
        string arena = Script("ArenaView.cs");
        Assert.Contains("BodyBuild.AtLoad(spots,", arena);
        Assert.Contains("BodyBuild.Continue(built, _discoverWatch.Elapsed.TotalMilliseconds)", arena);
        Assert.Contains("Apron(grid, profile, relief);", Script("CellStreamView.cs"));
    }
}
