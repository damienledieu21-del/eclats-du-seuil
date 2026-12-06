using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (3e partie) (revue Codex de la PR #324) : le cycle de la zone préparée en approchant d'une porte (<see cref="DoorApproach"/>,
/// suivi par l'affichage) : une préparation unique par porte et par session, une à la fois, rien pendant un changement de zone ou un combat,
/// la préparation en cours continue à travers un changement de zone, l'aventure quittée l'abandonne.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305ApprocheDesPortesTests
{
    [Fact]
    public void Une_porte_proche_lance_une_seule_preparation_par_session()
    {
        var d = new DoorApproach();
        Assert.Equal("porte_a", d.Choose("zone.vallons", 1, "porte_a", false));
        Assert.True(d.Pending);
        Assert.Null(d.Choose("zone.vallons", 1, "porte_a", false));   // en cours
        d.End();
        Assert.False(d.Pending);
        Assert.True(d.Finished);
        Assert.Null(d.Choose("zone.vallons", 1, "porte_a", false));   // déjà préparée dans cette session
        Assert.Equal("porte_a", d.Door);
    }

    [Fact]
    public void Une_fenetre_deja_preparee_laisse_sa_place_a_la_suivante()
    {
        // Revue Codex de la PR #327 : en longeant un bord, la fenêtre de côté (déjà préparée) ne cache pas celle vers laquelle on marche.
        var d = new DoorApproach();
        Assert.Equal("fenêtre s03_06", d.Choose("zone.vallons", 1, "fenêtre s03_06", false));
        d.End();
        Assert.Null(d.Choose("zone.vallons", 1, "fenêtre s03_06", false));
        Assert.Equal("fenêtre s02_07", d.Choose("zone.vallons", 1, "fenêtre s02_07", false));
    }

    [Fact]
    public void Une_preparation_a_la_fois()
    {
        var d = new DoorApproach();
        Assert.Equal("porte_a", d.Choose("zone.vallons", 1, "porte_a", false));
        Assert.Null(d.Choose("zone.vallons", 1, "porte_b", false));   // la porte A n'est pas finie
        d.End();
        Assert.Equal("porte_b", d.Choose("zone.vallons", 1, "porte_b", false));
        Assert.Equal("porte_b", d.Door);
    }

    [Fact]
    public void Rien_pendant_un_changement_de_zone_ou_un_combat_ni_sans_porte_proche()
    {
        var d = new DoorApproach();
        Assert.Null(d.Choose("zone.vallons", 1, "porte_a", true));
        Assert.Null(d.Choose("zone.vallons", 1, null, false));
        Assert.Null(d.Door);
        Assert.Equal("porte_a", d.Choose("zone.vallons", 1, "porte_a", false));   // pas marquée tant qu'elle n'a pas commencé
    }

    [Fact]
    public void La_preparation_continue_a_travers_un_changement_de_zone_puis_les_portes_se_preparent_de_nouveau()
    {
        var d = new DoorApproach();
        Assert.Equal("porte_a", d.Choose("zone.vallons", 1, "porte_a", false));
        // La porte passée pendant la préparation : elle continue (le décor la reprend), rien d'autre ne commence.
        Assert.Null(d.Choose("zone.moulin", 2, "sortie", false));
        Assert.True(d.Pending);
        Assert.Equal(("porte_a", "zone.vallons", 1), (d.Door, d.StartZone, d.StartSession));
        d.End();
        Assert.Equal("sortie", d.Choose("zone.moulin", 2, "sortie", false));
        d.End();
        // De retour dans les Vallons (nouvelle session) : la porte A se prépare de nouveau.
        Assert.Equal("porte_a", d.Choose("zone.vallons", 3, "porte_a", false));
    }

    [Fact]
    public void L_aventure_quittee_abandonne_la_preparation()
    {
        var d = new DoorApproach();
        Assert.False(d.Forget());
        d.Choose("zone.vallons", 1, "porte_a", false);
        Assert.True(d.Forget());
        Assert.Null(d.Door);
        Assert.False(d.Pending);
        Assert.False(d.Finished);
        d.End();   // une fin tardive d'une préparation abandonnée ne marque rien
        Assert.False(d.Finished);
        Assert.Equal("porte_a", d.Choose("zone.vallons", 1, "porte_a", false));
    }

    [Fact]
    public void L_essai_des_portes_recommence_une_autre_porte_ou_une_autre_session()
    {
        var d = new DoorApproach();
        Assert.True(d.Require("zone.vallons", 1, "porte_a"));
        Assert.False(d.Require("zone.vallons", 1, "porte_a"));
        d.End();
        Assert.False(d.Require("zone.vallons", 1, "porte_a"));
        Assert.True(d.Finished);
        Assert.True(d.Require("zone.vallons", 3, "porte_a"));   // même porte, autre session
        Assert.False(d.Finished);
        Assert.True(d.Require("zone.vallons", 3, "porte_b"));   // autre porte : la précédente est abandonnée
        Assert.Null(d.Choose("zone.vallons", 3, "porte_b", false));   // marquée comme préparée
        Assert.Throws<ArgumentNullException>(() => d.Require("zone.vallons", 3, null!));
        Assert.Throws<ArgumentNullException>(() => d.Choose(null!, 3, "porte_b", false));
    }

    [Theory]
    [InlineData(29.9, "porte_a")]
    [InlineData(30.0, "porte_a")]   // bornes comprises
    [InlineData(30.1, null)]
    public void Porte_la_plus_proche_a_moins_de_trente_metres(double distance, string? expected)
    {
        var doors = new[] { ("porte_a", distance, 0.0), ("porte_b", 0.0, 50.0) };
        Assert.Equal(expected, DoorApproach.Nearest(doors, 0, 0, DoorApproach.ApproachMeters));
    }

    [Fact]
    public void La_plus_proche_l_emporte_et_a_egalite_la_premiere()
    {
        Assert.Equal("b", DoorApproach.Nearest(new[] { ("a", 10.0, 0.0), ("b", 5.0, 0.0), ("c", 0.0, 7.0) }, 0, 0, 30));
        Assert.Equal("a", DoorApproach.Nearest(new[] { ("a", 5.0, 0.0), ("b", 0.0, 5.0) }, 0, 0, 30));
        Assert.Null(DoorApproach.Nearest(Array.Empty<(string, double, double)>(), 0, 0, 30));
        Assert.Throws<ArgumentNullException>(() => DoorApproach.Nearest(null!, 0, 0, 30));
    }
}
