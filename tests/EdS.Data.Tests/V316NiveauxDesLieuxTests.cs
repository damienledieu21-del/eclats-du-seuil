using System;
using System.IO;
using System.Linq;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.16 (décision de Damien du 11 décembre 2026, défaut 19 de l'essai complet du 10 décembre : avec un héros de niveau 25, tous les lieux
/// affichaient « niveau 23 », le village compris) : le nom d'un lieu montre son niveau de départ (« Village · niveau 1+ ») au bandeau, au
/// voyage rapide et sur la carte ; les créatures s'ajustent toujours au joueur.
/// </summary>
[Trait("Category", "World")]
public class V316NiveauxDesLieuxTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v316n_" + Guid.NewGuid().ToString("N"));

    private static readonly ZoneDefinition Vallons = Zone();

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void Texte_et_regle()
    {
        Assert.Equal("Village · niveau 1+", PlaceLevels.Label("{0} · niveau {1}+", "Village", 1));
        Assert.Equal("Village", PlaceLevels.Label("{0} · niveau {1}+", "Village", null));
        Assert.Equal("{0} · niveau {1}+", Texts.Get("text.ui.place_level"));
        Assert.Equal("{0} · {1}+", Texts.Get("text.ui.place_level_short"));
        ZoneDefinition vallons = Vallons;
        Place ruines = vallons.Places.Single(p => p.Id == "ruines");
        Assert.Equal(6, PlaceLevels.StartOf(vallons, ruines));
        Assert.Equal(1, PlaceLevels.StartAt(vallons, new GroundVector(Fixed.FromInt(-18), Fixed.FromInt(-12))));   // place du village
    }

    [Fact]
    public void Heros_de_haut_niveau_le_bandeau_dit_le_niveau_de_depart_et_les_creatures_restent_a_son_niveau()
    {
        // Fin du chapitre 1 (niveau 6 au moins) au camp de la carrière (lieu de niveau 6) : le bandeau dit « niveau 6+ », et au village
        // « niveau 1+ », alors que les créatures du village sont à son niveau moins le réglage de facilité.
        AdventureSession a = V3143EssaiChapitre2Tests.Load(V3143EssaiChapitre2Tests.ChapterTwoSave(_folder, 22010, "camp_de_la_carriere"));
        int level = a.World.Level;
        Assert.True(level >= 8, $"niveau {level}");
        Assert.NotNull(a.PlaceLevel);
        (int min, int creatures) = a.PlaceLevel!.Value;
        Assert.True(creatures > min, $"{min} / {creatures}");   // les créatures s'ajustent au joueur
        Assert.EndsWith("· niveau " + min + "+", a.PlaceLabel);
        Assert.DoesNotContain("niveau " + creatures, a.PlaceLabel);
        // Le voyage rapide : chaque destination porte le niveau de départ de son lieu.
        TravelDestination camp = a.TravelDestinations().Single(d => d.SafePoint == "camp_de_la_carriere");
        Assert.Equal(PlaceLevels.StartAt(Vallons, Vallons.SafePoints.Single(s => s.Id == "camp_de_la_carriere").Position), camp.Level);
        Assert.Equal(camp.Name + " · niveau " + camp.Level + "+", a.TravelLabel(camp));
        TravelDestination village = a.TravelDestinations().Single(d => d.SafePoint == "place_du_village");
        Assert.Equal(1, village.Level);
        Assert.EndsWith("· niveau 1+", a.TravelLabel(village));
        // La carte : chaque lieu porte son niveau de départ.
        Assert.Equal(6, a.RegionMap.Places.Single(p => p.Id == "ruines").Level);
        Assert.Equal(1, a.RegionMap.Places.Single(p => p.Id == "village").Level);
    }
}
