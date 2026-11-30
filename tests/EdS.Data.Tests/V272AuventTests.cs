using System;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V2.72 (revue Codex de la PR #286) : transitions et hystérésis de l'effacement du toit de la forge, testées sur les règles.</summary>
public class V272AuventTests
{
    [Theory]
    [InlineData(false, 6.9, null, true)]    // le joueur approche
    [InlineData(false, 7.0, null, false)]   // pile au seuil : pas encore caché
    [InlineData(false, 20.0, 0.9, true)]    // la caméra seule entre dans l'emprise agrandie
    [InlineData(false, 20.0, 1.0, false)]
    [InlineData(false, 20.0, null, false)]  // sans caméra
    [InlineData(true, 8.4, null, true)]     // caché : reste caché jusqu'à 8,5 m
    [InlineData(true, 8.5, null, false)]    // il revient
    [InlineData(true, 20.0, 1.4, true)]     // la caméra tient le toit caché jusqu'à 1,5 m
    [InlineData(true, 20.0, 1.5, false)]
    public void Decision_du_toit(bool hidden, double player, double? camera, bool expected) => Assert.Equal(expected, AwningRules.ShouldHide(hidden, player, camera));

    [Fact]
    public void Entre_7_et_8_5_m_le_toit_garde_son_etat()
    {
        Assert.False(AwningRules.ShouldHide(false, 7.5, null));
        Assert.True(AwningRules.ShouldHide(true, 7.5, null));
    }

    [Fact]
    public void Un_va_et_vient_dans_la_zone_d_hysteresis_ne_clignote_pas()
    {
        bool hidden = false;
        int changes = 0;
        foreach (double d in new[] { 10.0, 8.0, 6.5, 7.5, 8.0, 7.2, 8.6, 7.8 })
        {
            bool next = AwningRules.ShouldHide(hidden, d, null);
            if (next != hidden) changes++;
            hidden = next;
        }
        Assert.Equal(2, changes);   // caché à 6,5 m, revenu à 8,6 m ; les allers-retours entre 7 et 8,5 m n'y changent rien
    }

    [Theory]
    [InlineData(0, 4, 0, 4, 2, 2, 0.0)]       // dedans
    [InlineData(0, 4, 0, 4, 7, 2, 3.0)]       // à l'est
    [InlineData(0, 4, 0, 4, 7, 8, 5.0)]       // en diagonale : 3-4-5
    [InlineData(0, 4, 0, 4, -1, -1, 1.4142135623730951)]
    public void Distance_a_l_emprise(double minX, double maxX, double minZ, double maxZ, double x, double z, double expected) =>
        Assert.Equal(expected, AwningRules.Distance(minX, maxX, minZ, maxZ, x, z), 9);

    [Fact]
    public void Valeurs_invalides_refusees()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AwningRules.Distance(0, 1, 0, 1, double.NaN, 0));
        Assert.Throws<ArgumentException>(() => AwningRules.Distance(2, 1, 0, 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AwningRules.ShouldHide(false, -1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => AwningRules.ShouldHide(false, 1, double.NaN));
    }
}
