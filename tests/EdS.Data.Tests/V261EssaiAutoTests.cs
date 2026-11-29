using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.61 (essai automatique du 29 novembre 2026) : parcours de l'essai automatique des Vallons (<see cref="EssaiRoutes"/>), suivis
/// porte par porte contre les zones livrées, mesures d'un arrêt, et branchement de l'outil de l'éditeur (<c>EdsAutoTrial</c>).
/// </summary>
public class V261EssaiAutoTests
{
    private static readonly Lazy<IReadOnlyList<ZoneDefinition>> Zones = new(() =>
    {
        ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;
        WorldZonesLoadResult zones = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Path.Combine(AppContext.BaseDirectory, "scenarios"), ShippedData, items);
        Assert.True(zones.IsValid, zones.Report.ToString());
        return zones.Zones;
    });

    [Theory]
    [InlineData(EssaiRoutes.Full)]
    [InlineData(EssaiRoutes.Underground)]
    public void Parcours_jouable_porte_par_porte_et_retour_aux_Vallons(string name)
    {
        IReadOnlyList<EssaiStep> route = EssaiRoutes.Route(name);
        Assert.Empty(EssaiRoutes.Check(route, Zones.Value));
        Assert.All(route, s => Assert.True((s.Door is null) != (s.Measure is null)));
        Assert.Equal(route.Where(s => s.Measure != null).Select(s => s.Measure).Distinct().Count(), route.Count(s => s.Measure != null));
    }

    [Fact]
    public void Parcours_complet_couvre_les_lieux_du_guide_et_le_court_les_dessous()
    {
        string[] full = EssaiRoutes.Route(EssaiRoutes.Full).Where(s => s.Measure != null).Select(s => s.Measure!).ToArray();
        foreach (string place in new[] { "Bourg", "Campagne", "Forêt", "Égouts", "Galeries", "Grottes noyées", "Marais", "Envers" })
            Assert.Contains(full, m => m.StartsWith(place, StringComparison.Ordinal));
        string[] under = EssaiRoutes.Route(EssaiRoutes.Underground).Where(s => s.Measure != null).Select(s => s.Measure!).ToArray();
        Assert.All(under.Take(under.Length - 1), m => Assert.True(m.StartsWith("Égouts") || m.StartsWith("Galeries") || m.StartsWith("Grottes")));
        Assert.Same(EssaiRoutes.Route(EssaiRoutes.Full), EssaiRoutes.Route("inconnu"));
        Assert.Same(EssaiRoutes.Route(EssaiRoutes.Underground), EssaiRoutes.Route("  DESSOUS "));
    }

    [Fact]
    public void Verification_signale_une_porte_absente_et_un_parcours_qui_ne_revient_pas()
    {
        var wrong = new[] { EssaiStep.Pass("porte_qui_n_existe_pas"), EssaiStep.At("x") };
        Assert.Contains("absente", Assert.Single(EssaiRoutes.Check(wrong, Zones.Value)));
        var stays = new[] { EssaiStep.Pass("porte_egouts_marche"), EssaiStep.At("x") };
        Assert.Contains("finit dans zone.egouts_collecteur", Assert.Single(EssaiRoutes.Check(stays, Zones.Value)));
    }

    [Fact]
    public void Mesures_d_un_arret()
    {
        // 99 images de 50 ms et une de 2 s : 100 images en 6,95 s.
        double[] frames = Enumerable.Repeat(0.05, 99).Append(2.0).ToArray();
        EssaiMeasure m = EssaiRoutes.Measure(frames);
        Assert.Equal(100, m.Frames);
        Assert.Equal(100 / 6.95, m.Average, 6);
        Assert.Equal(0.5, m.Low, 6);         // le 1 % le plus lent : une image de 2 s
        Assert.Equal(50, m.MedianMs, 6);
        Assert.Equal(2000, m.WorstMs, 6);
        Assert.Equal(1, m.Hitches);
        EssaiMeasure empty = EssaiRoutes.Measure(new[] { double.NaN, -1, double.PositiveInfinity });
        Assert.Equal(0, empty.Frames);
        Assert.Contains("aucune image", EssaiRoutes.ReportLine("Bourg", empty, 0, "00.png"));
        Assert.Equal("Bourg\t14,4\t0,5\t50\t2000\t1\t0\t02.png", EssaiRoutes.ReportLine("Bourg", m, 0, "02.png"));
        Assert.Equal(8, EssaiRoutes.ReportHeader.Split('\t').Length);
    }

    [Fact]
    public void Outil_de_l_editeur_branche()
    {
        string tool = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsAutoTrial.cs"));
        Assert.Contains("[MenuItem(\"Éclats du Seuil/Essai automatique : parcours complet\")]", tool);
        Assert.Contains("[MenuItem(\"Éclats du Seuil/Essai automatique : dessous\")]", tool);
        Assert.Contains("_plan = EssaiRoutes.Route(route);", tool);
        Assert.Contains("EssaiRoutes.ReportLine(place, EssaiRoutes.Measure(_frames)", tool);
        Assert.Contains("File.Copy(save, Path.Combine(_folder, \"vallons.avant-essai.json\"), false);", tool);   // sauvegarde gardée avant
        Assert.Contains("\"Logs\", \"EssaiAuto\"", tool);                                                       // dossier ignoré par git
        Assert.Contains("unity/[Ll]ogs/", File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, ".gitignore")));
    }
}
