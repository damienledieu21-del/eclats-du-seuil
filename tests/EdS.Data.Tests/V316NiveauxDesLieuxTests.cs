using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using EdS.Data.Json;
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
        // Relecture indépendante de la PR #362 : la carte suit la même règle (les vergers du sud, tout entiers dans la plaine de l'est).
        Assert.Equal(9, a.RegionMap.Places.Single(p => p.Id == "vergers_du_sud").Level);
    }

    /// <summary>Zones livrées qui ont un réglage de niveau (les Vallons, l'Envers, les dessous).</summary>
    private static readonly Lazy<List<ZoneDefinition>> Scaled = new Lazy<List<ZoneDefinition>>(() =>
    {
        var zones = new List<ZoneDefinition> { Vallons };
        foreach (string file in Directory.GetFiles(Path.Combine(DataDirectory, "world", "zones"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            JsonNode data = JsonNode.Parse(File.ReadAllText(file))!["data"]!;
            string id = (string)data["id"]!;
            if (id == Vallons.Id || data["scaling"] is null) continue;
            zones.Add(ZoneJsonReader.ReadFile(file, ScenariosDirectory, ShippedData, ItemsCatalog).Zone!);
        }
        return zones;
    });

    /// <summary>Milieux des cases que découpent dans <paramref name="place"/> les bords de tous les lieux de la zone (calcul indépendant).</summary>
    private static IEnumerable<GroundVector> Cells(ZoneDefinition zone, Place place)
    {
        long[] Cut(Func<GroundVector, long> axis) => zone.Places.SelectMany(q => new[] { axis(q.Min), axis(q.Max) })
            .Where(v => v >= axis(place.Min) && v <= axis(place.Max)).Distinct().OrderBy(v => v).ToArray();
        long[] xs = Cut(v => v.X.Raw), zs = Cut(v => v.Z.Raw);
        for (int i = 0; i + 1 < xs.Length; i++)
            for (int j = 0; j + 1 < zs.Length; j++)
                yield return new GroundVector(Fixed.FromRaw((xs[i] + xs[i + 1]) / 2), Fixed.FromRaw((zs[j] + zs[j + 1]) / 2));
    }

    /// <summary>
    /// Relecture indépendante de la PR #362 : une seule règle. En un point (bandeau, voyage rapide), le plus haut des lieux qui le contiennent
    /// (celui des créatures) ; pour un lieu entier (carte), le plus bas de ces niveaux sur son aire. Les lieux livrés se chevauchent (37
    /// paires où l'un des deux est plus haut, dans les Vallons) : la carte ne promet jamais, dans aucun lieu, un départ plus haut que ce que
    /// dit le bandeau en un de ses points, et ce départ y est atteint.
    /// </summary>
    [Fact]
    public void Une_seule_regle_le_bandeau_et_la_carte_concordent_dans_tous_les_lieux_livres()
    {
        Assert.True(Scaled.Value.Count >= 10, $"{Scaled.Value.Count} zones");
        int nested = 0;
        foreach (ZoneDefinition zone in Scaled.Value)
            foreach (Place place in zone.Places)
            {
                int start = PlaceLevels.StartOf(zone, place)!.Value;
                Assert.True(start >= Math.Max(1, place.MinLevel), $"{zone.Id}/{place.Id}");
                int lowest = int.MaxValue;
                foreach (GroundVector at in Cells(zone, place).Concat(new[] { place.Min, place.Max }))
                {
                    int here = PlaceLevels.StartAt(zone, at)!.Value;
                    Assert.Equal(zone.MinLevelAt(at), here);
                    Assert.True(here >= start, $"{zone.Id}/{place.Id} : {here} < {start} en ({at.X} ; {at.Z})");
                    lowest = Math.Min(lowest, here);
                }
                Assert.Equal(lowest, start);
                if (start > Math.Max(1, place.MinLevel)) nested++;
            }
        Assert.True(nested >= 1);
        // Les cas de la relecture : un lieu tout entier dans un plus haut prend son niveau ; un lieu mordu en partie garde le sien, et le bandeau
        // dit le niveau plus haut dans la partie mordue.
        Place orchards = Vallons.Places.Single(p => p.Id == "vergers_du_sud"), plain = Vallons.Places.Single(p => p.Id == "plaine_de_l_est");
        Assert.Equal((7, 9), (orchards.MinLevel, plain.MinLevel));
        Assert.Equal(9, PlaceLevels.StartOf(Vallons, orchards));
        Place fold = Vallons.Places.Single(p => p.Id == "bergerie_des_collines"), hills = Vallons.Places.Single(p => p.Id == "hautes_collines");
        Assert.Equal(10, PlaceLevels.StartOf(Vallons, fold));
        GroundVector bitten = Cells(Vallons, fold).First(at => hills.Contains(at));
        Assert.Equal(17, PlaceLevels.StartAt(Vallons, bitten));
    }
}
