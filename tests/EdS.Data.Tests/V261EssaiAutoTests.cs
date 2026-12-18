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
    [InlineData(EssaiRoutes.Dark)]   // V2.98 : village, égouts, galeries, Envers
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
        foreach (string place in new[] { "Bourg", "Village", "Campagne", "Forêt", "Égouts", "Galeries", "Grottes noyées", "Marais", "Envers" })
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

    /// <summary>Relecture indépendante : les noms que l'outil lit par réflexion dans le cœur existent (un renommage casse la CI, pas l'essai du soir).</summary>
    [Fact]
    public void Noms_lus_par_reflexion_dans_le_coeur()
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        Type a = typeof(AdventureSession);
        System.Reflection.MethodInfo pass = Assert.Single(a.GetMethods(Hidden), m => m.Name == "Pass" && m.GetParameters().Length == 1);
        Assert.Equal(typeof(Door), pass.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(bool), pass.ReturnType);
        Assert.Equal(typeof(ZoneDefinition), a.GetField("_zone", Hidden)!.FieldType);
        Assert.Equal(typeof(string), a.GetProperty("CurrentZone")!.PropertyType);
        Assert.NotNull(typeof(ZoneDefinition).GetMethod("DoorOf", new[] { typeof(string) }));
        Assert.True(Enum.IsDefined(typeof(TitleAction), Enum.Parse(typeof(TitleAction), "Continue")));
    }

    [Fact]
    public void Outil_de_l_editeur_branche()
    {
        string tool = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsAutoTrial.cs"));
        Assert.Contains("[MenuItem(\"Éclats du Seuil/Essais/Automatique/Parcours complet\", false, ", tool);   // V3.23.19 : sous-menu des essais
        Assert.Contains("[MenuItem(\"Éclats du Seuil/Essais/Automatique/Dessous\", false, ", tool);
        Assert.Contains(".Concat(EssaiRoutes.Route(route)).ToList();", tool);   // V2.66 : précédé du retour dans les Vallons
        Assert.Contains("EssaiRoutes.ReportLine(place, EssaiRoutes.Measure(_frames)", tool);
        Assert.Contains("if (File.Exists(save)) File.Copy(save, backup, false);", tool);   // sauvegarde gardée avant
        Assert.Contains("\"Logs\", \"EssaiAuto\"", tool);                                                       // dossier ignoré par git
        Assert.Contains("unity/[Ll]ogs/", File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, ".gitignore")));
        // Relecture indépendante : le pilote se désarme en quittant le mode Jeu ; un essai interrompu remet la sauvegarde d'avant ;
        // une nouvelle partie ou un arrêt avant le départ quitte le mode Jeu ; un fichier ESSAI vide ou trop récent attend.
        Assert.Contains("if (change == PlayModeStateChange.ExitingPlayMode) SessionState.SetBool(PilotKey, false);", tool);
        Assert.Contains("if (File.Exists(backup)) SessionState.SetString(RestoreKey, backup);", tool);
        Assert.Contains("if (done && !SessionState.GetBool(PutBackKey, false)) SessionState.SetString(RestoreKey, \"\");", tool);   // V2.94 : « remettre » garde la remise
        Assert.Contains("File.Copy(from, save, true);", tool);
        Assert.Contains("((AdventureSession)adventure).IsNewGame", tool);
        Assert.Contains("if (info.Length == 0 || (DateTime.Now - info.LastWriteTime).TotalSeconds < 2) return;", tool);
        // Les fields lus par réflexion dans le jeu (EdsGame, TitleView) existent.
        string game = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "EdsGame.cs"));
        string title = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "TitleView.cs"));
        Assert.Contains("private AdventureSession _adventure;", game);
        Assert.Contains("private readonly TitleView _title", game);
        Assert.Contains("public bool Pending", title);
        Assert.Matches(@"private void Do\(TitleAction ", title);
    }
}
