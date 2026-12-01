using System;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V2.76 : le rapport de l'essai automatique donne le rythme des saccades (cause périodique ou non).</summary>
public class V276RythmeTests
{
    [Fact]
    public void Moins_de_deux_saccades_pas_de_rythme()
    {
        Assert.Null(EssaiRoutes.HitchRhythm(Array.Empty<double>()));
        Assert.Null(EssaiRoutes.HitchRhythm(new[] { 3.0 }));
    }

    [Fact]
    public void Intervalles_court_median_long()
    {
        Assert.Equal("   rythme des saccades : intervalle 1.0 s au plus court, 2.0 s médian, 4.0 s au plus long",
            EssaiRoutes.HitchRhythm(new[] { 0.0, 1.0, 3.0, 7.0 }));
    }

    [Theory]
    [InlineData(1.0, 0.5)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(0.0, double.PositiveInfinity)]
    public void Instants_invalides_refuses(double a, double b) => Assert.Throws<ArgumentException>(() => EssaiRoutes.HitchRhythm(new[] { a, b }));

    [Fact]
    public void Liste_nulle_refusee() => Assert.Throws<ArgumentNullException>(() => EssaiRoutes.HitchRhythm(null!));
}
