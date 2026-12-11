using System.Text.Json;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.1 (essai complet du 10 décembre 2026, défaut 3 : « ni nef, ni murs, ni cloître reconnaissables ») : le kit de l'abbaye en ruine des
/// Vallons, règles pures (<see cref="AbbeyLooks"/>) : chaque obstacle de l'abbaye a sa pièce, ses modules couvrent son emprise exactement,
/// la pose est la même d'une fois à l'autre, les modèles sont dans <c>Resources/Abbaye</c>, la zone et les cases se partagent les modules
/// sans double ni manque, et le repli (kit absent, Envers) garde l'habit d'avant.
/// </summary>
[Trait("Category", "World")]
public sealed class V3151AbbayeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3151_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static ZoneDefinition Zone() => ZoneJsonReader.ReadFile(ZoneJsonReader.PathIn(DataDirectory, "zone.vallons"), Path.Combine(AppContext.BaseDirectory, "scenarios"),
        ShippedData, ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!).Zone!;

    private static List<(string Id, (double X, double Z)[] Points)> Obstacles() =>
        Zone().Setup.Space!.Obstacles.Select(o => (o.Id, o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToArray())).ToList();

    private static List<(string Id, (double X, double Z)[] Points)> Abbey() => Obstacles().Where(o => o.Id.Contains("abbaye", StringComparison.Ordinal)).ToList();

    private static (double X0, double Z0, double X1, double Z1) Box((double X, double Z)[] p) => (p.Min(q => q.X), p.Min(q => q.Z), p.Max(q => q.X), p.Max(q => q.Z));

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    [Fact]
    public void Chaque_obstacle_de_l_abbaye_recoit_sa_piece()
    {
        var abbey = Abbey();
        Assert.Equal(32, abbey.Count);
        var count = abbey.GroupBy(o => AbbeyLooks.PieceFor(o.Id)).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(6, count[AbbeyPiece.Enclosure]);
        Assert.Equal(3, count[AbbeyPiece.NaveWall]);
        Assert.Equal(1, count[AbbeyPiece.Choir]);
        Assert.Equal(2, count[AbbeyPiece.Facade]);
        Assert.Equal(8, count[AbbeyPiece.Cloister]);
        Assert.Equal(3, count[AbbeyPiece.Dormitory]);
        Assert.Equal(4, count[AbbeyPiece.Statue]);
        Assert.Equal(2, count[AbbeyPiece.GateTower]);
        Assert.Equal(3, count[AbbeyPiece.Garden]);
        Assert.False(count.ContainsKey(AbbeyPiece.None));
        foreach (var o in abbey)
        {
            AbbeyPiece piece = AbbeyLooks.PieceFor(o.Id);
            var modules = AbbeyLooks.Modules(o.Id, o.Points);
            if (piece == AbbeyPiece.Garden)
            {
                // Le muret du jardin garde son muret de pierres sèches : pas de modèle du kit, et son habit d'avant.
                Assert.False(AbbeyLooks.HasModels(piece));
                Assert.Null(AbbeyLooks.ModelsFor(piece));
                Assert.Empty(modules);
                Assert.Equal(StyleFence.Hedge, StyleRules.FenceFor(o.Id));
                continue;
            }
            Assert.True(AbbeyLooks.HasModels(piece));
            Assert.NotEmpty(modules);
            var allowed = AbbeyLooks.ModelsFor(piece)!.Value;
            Assert.All(modules, m => Assert.Contains(m.Model, piece == AbbeyPiece.Choir
                ? new[] { AbbeyLooks.ChoirModel, AbbeyLooks.NaveWallModel } : new[] { allowed.Standing, allowed.Fallen }));
            Assert.All(modules, m => Assert.Contains(m.Model, AbbeyLooks.Models));
            Assert.Equal(Enumerable.Range(0, modules.Count), modules.Select(m => m.Index));
        }
        // Rien d'autre dans les Vallons ne prend une pièce de l'abbaye : les autres éboulements, tours, blocs et haies gardent leur habit.
        foreach (var o in Obstacles().Where(o => !o.Id.Contains("abbaye", StringComparison.Ordinal)))
        {
            Assert.Equal(AbbeyPiece.None, AbbeyLooks.PieceFor(o.Id));
            Assert.Empty(AbbeyLooks.Modules(o.Id, o.Points));
        }
    }

    [Theory]
    [InlineData("eboulement_ruine_nef_nord_abbaye", AbbeyPiece.NaveWall)]
    [InlineData("eboulement_ruine_choeur_abbaye", AbbeyPiece.Choir)]
    [InlineData("eboulement_ruine_facade_sud_abbaye", AbbeyPiece.Facade)]
    [InlineData("eboulement_ruine_cloitre_abbaye_8", AbbeyPiece.Cloister)]
    [InlineData("eboulement_ruine_dortoir_ouest_abbaye", AbbeyPiece.Dormitory)]
    [InlineData("eboulement_ruine_enceinte_sud_est_abbaye", AbbeyPiece.Enclosure)]
    [InlineData("tour_porterie_abbaye_est", AbbeyPiece.GateTower)]
    [InlineData("bloc_statue_abbaye_3", AbbeyPiece.Statue)]
    [InlineData("haie_jardin_abbaye_2", AbbeyPiece.Garden)]
    [InlineData("eboulement_ruine_nef_nord", AbbeyPiece.None)]          // pas à l'abbaye
    [InlineData("eboulement_ruine_nef_nord_abbayes", AbbeyPiece.None)]  // « abbaye » doit être un mot entier
    [InlineData("eboulement_nord", AbbeyPiece.None)]
    [InlineData("tour", AbbeyPiece.None)]
    [InlineData("tour_donjon_fort", AbbeyPiece.None)]
    [InlineData("bloc1", AbbeyPiece.None)]
    [InlineData("envers_rosace_brisee_abbaye", AbbeyPiece.None)]         // l'Envers a ses propres pièces
    [InlineData("mur_crypte_abbaye", AbbeyPiece.None)]
    [InlineData("", AbbeyPiece.None)]
    [InlineData(null, AbbeyPiece.None)]
    public void Piece_par_identifiant(string? id, AbbeyPiece piece) => Assert.Equal(piece, AbbeyLooks.PieceFor(id));

    [Fact]
    public void Les_modules_couvrent_l_emprise_sans_trou_ni_debord()
    {
        foreach (DeviceTier tier in Enum.GetValues<DeviceTier>())
            foreach (var o in Abbey())
            {
                AbbeyPiece piece = AbbeyLooks.PieceFor(o.Id);
                if (!AbbeyLooks.HasModels(piece)) continue;
                var box = Box(o.Points);
                var modules = AbbeyLooks.Modules(o.Id, o.Points, tier);
                bool alongX = box.X1 - box.X0 >= box.Z1 - box.Z0;
                // Chaque module est dans l'emprise et la traverse dans toute son épaisseur.
                foreach (AbbeyModule m in modules)
                {
                    Assert.True(m.MinX >= box.X0 - 1e-9 && m.MaxX <= box.X1 + 1e-9 && m.MinZ >= box.Z0 - 1e-9 && m.MaxZ <= box.Z1 + 1e-9, $"{o.Id} #{m.Index} déborde");
                    Assert.True(m.MaxX > m.MinX && m.MaxZ > m.MinZ);
                    if (alongX) Assert.Equal((box.Z0, box.Z1), (m.MinZ, m.MaxZ));
                    else Assert.Equal((box.X0, box.X1), (m.MinX, m.MaxX));
                }
                if (piece == AbbeyPiece.Facade)
                {
                    // D'une seule pièce, du côté du portail, jamais étirée de plus d'un quart.
                    AbbeyModule f = Assert.Single(modules);
                    double length = f.MaxZ - f.MinZ;
                    Assert.InRange(length, 0, AbbeyLooks.SizeOf(AbbeyLooks.FacadeModel).Long * AbbeyLooks.FacadeStretch + 1e-9);
                    if (AbbeyLooks.PortalAtLowEnd(o.Id)) Assert.Equal(box.Z0, f.MinZ, 9); else Assert.Equal(box.Z1, f.MaxZ, 9);
                    continue;
                }
                // Bout à bout le long du grand axe : le premier part du bord, chacun commence où finit le précédent, le dernier finit au bord.
                double at = alongX ? box.X0 : box.Z0;
                foreach (AbbeyModule m in modules)
                {
                    Assert.Equal(at, alongX ? m.MinX : m.MinZ, 9);
                    at = alongX ? m.MaxX : m.MaxZ;
                }
                Assert.Equal(alongX ? box.X1 : box.Z1, at, 9);
                Assert.True(modules.Count <= AbbeyLooks.MaxModules);
                // Aucun module étiré ou tassé de plus de moitié le long du mur (sur un téléphone, le pas allongé compris), sauf le pan
                // effondré de 8 m posé sur les modules de 4,7 à 5 m du dortoir (abaissé d'un quart : Squat).
                foreach (AbbeyModule m in modules)
                {
                    double length = alongX ? m.MaxX - m.MinX : m.MaxZ - m.MinZ, sheet = AbbeyLooks.SizeOf(m.Model).Long;
                    if (piece is AbbeyPiece.Statue or AbbeyPiece.GateTower) Assert.InRange(length / sheet, 0.9, 1.1);
                    else Assert.InRange(length / sheet, piece == AbbeyPiece.Dormitory ? 0.55 : 2.0 / 3.0, 1.5 * AbbeyLooks.Pitch(tier) + 1e-9);
                }
            }
    }

    [Fact]
    public void Pose_deterministe_et_variantes_tirees_de_l_identifiant()
    {
        var abbey = Abbey();
        var used = new HashSet<string>();
        foreach (var o in abbey)
        {
            var a = AbbeyLooks.Modules(o.Id, o.Points);
            var b = AbbeyLooks.Modules(o.Id, o.Points.Reverse().ToArray());   // l'ordre des points de l'emprise ne change rien
            Assert.Equal(a, b);
            foreach (AbbeyModule m in a) used.Add(m.Model);
            AbbeyPiece piece = AbbeyLooks.PieceFor(o.Id);
            if (piece is AbbeyPiece.NaveWall or AbbeyPiece.Cloister or AbbeyPiece.Dormitory or AbbeyPiece.Enclosure)
            {
                var models = AbbeyLooks.ModelsFor(piece)!.Value;
                Assert.Contains(a, m => m.Model == models.Standing);   // jamais un mur tout effondré
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.Contains(a[i].Yaw, new[] { 0.0, 180.0 });
                    Assert.Equal(AbbeyLooks.Flip(o.Id, i) ? 180.0 : 0.0, a[i].Yaw);
                    double sheet = AbbeyLooks.SizeOf(a[i].Model).Height;
                    Assert.InRange(a[i].Height, sheet * 0.75 * (1 - AbbeyLooks.HeightJitter) - 1e-9, sheet * (1 + AbbeyLooks.HeightJitter) + 1e-9);
                    if (a[i].Model == models.Standing) Assert.InRange(a[i].Height, sheet * (1 - AbbeyLooks.HeightJitter) - 1e-9, sheet * (1 + AbbeyLooks.HeightJitter) + 1e-9);
                }
            }
        }
        // Les douze modèles du kit servent tous à l'abbaye.
        Assert.Equal(AbbeyLooks.Models.OrderBy(m => m, StringComparer.Ordinal), used.OrderBy(m => m, StringComparer.Ordinal));
        // La nef se reconnaît : trois pans sur quatre debout au moins, des pans effondrés quand même ; l'enceinte est la plus écroulée.
        int Count(AbbeyPiece piece, string model) => abbey.Where(o => AbbeyLooks.PieceFor(o.Id) == piece).Sum(o => AbbeyLooks.Modules(o.Id, o.Points).Count(m => m.Model == model));
        int nave = Count(AbbeyPiece.NaveWall, AbbeyLooks.NaveWallModel), naveFallen = Count(AbbeyPiece.NaveWall, AbbeyLooks.FallenWallModel);
        Assert.Equal(15, nave + naveFallen);   // 65 m, 30 m et 27 m en modules de 8 m : 8 + 4 + 3
        Assert.InRange(naveFallen, 2, 5);
        int wall = Count(AbbeyPiece.Enclosure, AbbeyLooks.EnclosureModel), wallFallen = Count(AbbeyPiece.Enclosure, AbbeyLooks.FallenEnclosureModel);
        Assert.Equal(64, wall + wallFallen);   // 576 m d'enceinte en modules de 9 m
        Assert.InRange(wallFallen, 20, 36);
        Assert.Equal(11, Count(AbbeyPiece.Cloister, AbbeyLooks.ArcadeModel) + Count(AbbeyPiece.Cloister, AbbeyLooks.FallenArcadeModel));
        Assert.InRange(Count(AbbeyPiece.Cloister, AbbeyLooks.FallenArcadeModel), 2, 6);
        Assert.Equal(18, Count(AbbeyPiece.Dormitory, AbbeyLooks.DormitoryModel) + Count(AbbeyPiece.Dormitory, AbbeyLooks.FallenWallModel));
        // Tirage : même identifiant, même variante ; un autre identifiant ou un autre rang changent le tirage quelque part.
        Assert.Equal(AbbeyLooks.Fallen("eboulement_ruine_nef_nord_abbaye", AbbeyPiece.NaveWall, 3), AbbeyLooks.Fallen("eboulement_ruine_nef_nord_abbaye", AbbeyPiece.NaveWall, 3));
        Assert.Contains(Enumerable.Range(0, 64), i => AbbeyLooks.Fallen("a_abbaye", AbbeyPiece.Enclosure, i) != AbbeyLooks.Fallen("b_abbaye", AbbeyPiece.Enclosure, i));
        Assert.False(AbbeyLooks.Fallen("x_abbaye", AbbeyPiece.Statue, 0));   // part nulle : jamais effondré
    }

    [Fact]
    public void Choeur_facade_statues_et_tours()
    {
        var abbey = Abbey().ToDictionary(o => o.Id, o => o.Points);
        // Le chevet (28 m) : la grande verrière de 12 m au milieu, un pan de nef de 8 m de chaque côté.
        var choir = AbbeyLooks.Modules("eboulement_ruine_choeur_abbaye", abbey["eboulement_ruine_choeur_abbaye"]);
        Assert.Equal(new[] { AbbeyLooks.NaveWallModel, AbbeyLooks.ChoirModel, AbbeyLooks.NaveWallModel }, choir.Select(m => m.Model));
        Assert.Equal((140.0, 152.0), (choir[1].MinZ, choir[1].MaxZ));
        Assert.Equal(15.5, choir[1].Height);
        Assert.Equal(0.0, choir[1].Yaw);
        // Un chevet trop court pour ses côtés est d'une seule pièce.
        var small = AbbeyLooks.Modules("eboulement_ruine_choeur_abbaye", new[] { (0.0, 0.0), (1.4, 0.0), (1.4, 19.0), (0.0, 19.0) });
        Assert.Equal(AbbeyLooks.ChoirModel, Assert.Single(small).Model);
        // Les restes de façade : au nord, du côté sud de son emprise (le portail) ; au sud, du côté nord.
        AbbeyModule north = Assert.Single(AbbeyLooks.Modules("eboulement_ruine_facade_nord_abbaye", abbey["eboulement_ruine_facade_nord_abbaye"]));
        Assert.Equal((156.0, 160.0), (north.MinZ, north.MaxZ));
        AbbeyModule south = Assert.Single(AbbeyLooks.Modules("eboulement_ruine_facade_sud_abbaye", abbey["eboulement_ruine_facade_sud_abbaye"]));
        Assert.Equal((132.75, 138.0), (south.MinZ, south.MaxZ));
        // Les quatre statues : deux debout (1, 3), deux brisées (2, 4), tournées d'un quart de tour tiré de l'identifiant.
        for (int i = 1; i <= 4; i++)
        {
            string id = "bloc_statue_abbaye_" + i;
            AbbeyModule statue = Assert.Single(AbbeyLooks.Modules(id, abbey[id]));
            Assert.Equal(i % 2 == 0 ? AbbeyLooks.FallenStatueModel : AbbeyLooks.StatueModel, statue.Model);
            Assert.Contains(statue.Yaw, new[] { 0.0, 90.0, 180.0, 270.0 });
            Assert.Equal(AbbeyLooks.SizeOf(statue.Model).Height, statue.Height);
            Assert.False(AbbeyLooks.Occludes(statue.Model));
        }
        Assert.Equal(AbbeyLooks.FallenStatue("statue_abbaye"), AbbeyLooks.FallenStatue("statue_abbaye"));   // sans nombre : le tirage de l'identifiant
        Assert.Equal(AbbeyLooks.FallenStatue("bloc_statue_abbaye_12345678901"), AbbeyLooks.FallenStatue("bloc_statue_abbaye_12345678901"));   // nombre trop long : le tirage, sans débordement
        Assert.True(AbbeyLooks.FallenStatue("statue_abbaye_0") && !AbbeyLooks.FallenStatue("statue_abbaye_007"));
        // Les deux tours de la porterie, sur leur emprise de 4,4 m.
        foreach (string id in new[] { "tour_porterie_abbaye_ouest", "tour_porterie_abbaye_est" })
        {
            AbbeyModule tower = Assert.Single(AbbeyLooks.Modules(id, abbey[id]));
            Assert.Equal(AbbeyLooks.GateTowerModel, tower.Model);
            Assert.Equal(4.4, tower.MaxX - tower.MinX, 9);
            Assert.Equal(4.4, tower.MaxZ - tower.MinZ, 9);
            Assert.True(AbbeyLooks.Occludes(tower.Model));
        }
        // Occulteurs : tout ce qui dépasse 3 m (murs, arcades, tours) ; ni l'enceinte, ni les statues.
        Assert.True(AbbeyLooks.Occludes(AbbeyLooks.NaveWallModel) && AbbeyLooks.Occludes(AbbeyLooks.ArcadeModel) && AbbeyLooks.Occludes(AbbeyLooks.FallenWallModel));
        Assert.False(AbbeyLooks.Occludes(AbbeyLooks.EnclosureModel) || AbbeyLooks.Occludes(AbbeyLooks.FallenEnclosureModel) || AbbeyLooks.Occludes(null));
    }

    [Fact]
    public void Frontieres_emprise_vide_et_plafond()
    {
        Assert.Empty(AbbeyLooks.Modules("eboulement_ruine_nef_nord_abbaye", Array.Empty<(double, double)>()));
        Assert.Empty(AbbeyLooks.Modules("eboulement_ruine_nef_nord_abbaye", null!));
        Assert.Empty(AbbeyLooks.Modules("eboulement_ruine_nef_nord_abbaye", new[] { (1.0, 1.0), (1.0, 5.0) }));   // sans épaisseur
        Assert.Empty(AbbeyLooks.Modules(null, new[] { (0.0, 0.0), (8.0, 1.0) }));
        // Un mur très court : un seul module ; un mur immense : au plus MaxModules, toujours bout à bout.
        Assert.Single(AbbeyLooks.Modules("eboulement_ruine_enceinte_x_abbaye", new[] { (0.0, 0.0), (0.5, 0.0), (0.5, 1.2), (0.0, 1.2) }));
        var huge = AbbeyLooks.Modules("eboulement_ruine_enceinte_x_abbaye", new[] { (0.0, 0.0), (5000.0, 0.0), (5000.0, 1.2), (0.0, 1.2) });
        Assert.Equal(AbbeyLooks.MaxModules, huge.Count);
        Assert.Equal(5000.0, huge[^1].MaxX);
        // Un pan effondré plus court que sa fiche est abaissé, au plus d'un quart ; un pan debout jamais.
        Assert.Equal(1.0, AbbeyLooks.Squat(AbbeyLooks.FallenWallModel, 9.0));
        Assert.Equal(0.75, AbbeyLooks.Squat(AbbeyLooks.FallenWallModel, 2.0));
        Assert.Equal(5.0 / 8.0 < 0.75 ? 0.75 : 5.0 / 8.0, AbbeyLooks.Squat(AbbeyLooks.FallenWallModel, 5.0));
        Assert.Equal(7.0 / 8.0, AbbeyLooks.Squat(AbbeyLooks.FallenWallModel, 7.0), 9);
        Assert.Equal(1.0, AbbeyLooks.Squat(AbbeyLooks.NaveWallModel, 2.0));
    }

    [Fact]
    public void Sur_un_telephone_moins_de_modules()
    {
        int Total(DeviceTier tier) => Abbey().Sum(o => AbbeyLooks.Modules(o.Id, o.Points, tier).Count);
        Assert.Equal(Total(DeviceTier.Full), Total(DeviceTier.Modest));   // le PC modeste garde la longueur des fiches
        Assert.True(Total(DeviceTier.Phone) < Total(DeviceTier.Full) * 0.8, $"{Total(DeviceTier.Phone)} / {Total(DeviceTier.Full)}");
        Assert.Equal(119, Total(DeviceTier.Full));
    }

    [Fact]
    public void Modeles_presents_dans_Resources_a_la_taille_des_fiches()
    {
        Assert.Equal(12, AbbeyLooks.Models.Count);
        Assert.Equal(12, AbbeyLooks.Models.Distinct().Count());
        Assert.Equal("Abbaye/", AbbeyLooks.Folder);
        Assert.EndsWith("Resources/" + AbbeyLooks.Folder.TrimEnd('/'), AbbeyLooks.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(AbbeyLooks.AssetFolder.Split('/')).ToArray());
        foreach (string model in AbbeyLooks.Models)
        {
            Assert.True(new FileInfo(Path.Combine(folder, model + ".fbx")).Length > 10_000, model + ".fbx");
            Assert.True(new FileInfo(Path.Combine(folder, model + "_couleur.jpg")).Length > 10_000, model + "_couleur.jpg");
            // Relief : PNG de 1 024 × 1 024 (largeur et hauteur aux octets 16 à 23 de l'en-tête).
            byte[] png = File.ReadAllBytes(Path.Combine(folder, model + "_normale.png"));
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
            Assert.Equal(1024, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
            Assert.Equal(1024, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
        }
        // Rien d'autre dans le dossier que les trois fichiers de chaque modèle (les .meta sont faits par Unity).
        var expected = AbbeyLooks.Models.SelectMany(m => new[] { m + ".fbx", m + "_couleur.jpg", m + "_normale.png" }).OrderBy(f => f, StringComparer.Ordinal);
        Assert.Equal(expected, Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        // Les tailles des règles sont celles des fiches de l'atelier, dans le même ordre (A01 à A12).
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "kit_abbaye_fiches.json")));
        var list = sheets.RootElement.GetProperty("modeles").EnumerateArray().ToList();
        Assert.Equal(AbbeyLooks.Models, list.Select(m => m.GetProperty("nom").GetString()));
        Assert.Equal(Enumerable.Range(1, 12).Select(i => "A" + i.ToString("00")), list.Select(m => m.GetProperty("code").GetString()));
        foreach (JsonElement m in list)
        {
            var size = AbbeyLooks.SizeOf(m.GetProperty("nom").GetString());
            double[] sheet = m.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            Assert.Equal(sheet, new[] { size.Long, size.Short, size.Height });
        }
        Assert.Equal((0.0, 0.0, 0.0), AbbeyLooks.SizeOf("inconnu"));
        Assert.Equal((0.0, 0.0, 0.0), AbbeyLooks.SizeOf(null));
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/mur_nef_abbaye.fbx", "mur_nef_abbaye")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Abbaye\\tour_porterie_abbaye.FBX", "tour_porterie_abbaye")]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/sous/mur_nef_abbaye.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/mur_nef_abbaye.glb", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Crypte/mur_nef_abbaye.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/mur_crypte.fbx", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Nom_du_modele_d_un_fichier(string? path, string? name) => Assert.Equal(name, AbbeyLooks.NameOf(path));

    private AdventureMap Whole()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        return a.Map.Whole;
    }

    /// <summary>
    /// Revue Codex de la PR #353 : la session ne reçoit que les obstacles qui touchent sa fenêtre (<see cref="AdventureMap.WindowOf"/>), la
    /// vue pose sous sa fenêtre peinte (la fenêtre et sa marge de forêt, 45 m) et les cases le reste. Les pièces entre les deux (les tours de la
    /// porterie, z ≈ 80, pour une fenêtre qui commence à z = 114) sont posées par la zone d'après l'aire entière : ni double, ni manque.
    /// </summary>
    [Fact]
    public void Sous_la_fenetre_peinte_la_zone_pose_aussi_les_pieces_absentes_de_sa_session()
    {
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        var all = Abbey().SelectMany(o => AbbeyLooks.Modules(o.Id, o.Points).Select(m => (o.Id, m.Index))).OrderBy(k => k).ToList();
        int beyondTotal = 0;
        foreach ((double sx, double sz) in new[] { (1600.0, 178.0), (1500.0, 178.0), (1700.0, -120.0), (1350.0, 40.0), (1664.0, 64.0) })
        {
            const double margin = 45;
            CombatSpace session = AdventureMap.WindowOf(whole.Space, ((long)(sx * 10_000), (long)(sz * 10_000), (long)((sx + 128) * 10_000), (long)((sz + 128) * 10_000)));
            (double, double, double, double) covered = (session.Min.X.Raw / 10000.0 - margin, session.Min.Z.Raw / 10000.0 - margin,
                session.Max.X.Raw / 10000.0 + margin, session.Max.Z.Raw / 10000.0 + margin);
            (double cx0, double cz0, double cx1, double cz1) = covered;
            var zone = session.Obstacles.Where(o => AbbeyLooks.HasModels(AbbeyLooks.PieceFor(o.Id)))
                .SelectMany(o => AbbeyLooks.Modules(o.Id, o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList())
                    .Where(m => AbbeyLooks.Inside(m, cx0, cz0, cx1, cz1)).Select(m => (o.Id, m.Index))).ToList();
            var beyond = AbbeyLooks.BeyondSession(whole.Obstacles, session.Obstacles, covered).Select(b => (b.Obstacle, b.Module.Index)).ToList();
            var cells = grid.Cells.SelectMany(c => CellDecor.For(whole, grid, c, covered, abbeyKit: true).Ruins).Select(r => (r.Obstacle, r.Module.Index)).ToList();
            Assert.Equal(all, zone.Concat(beyond).Concat(cells).OrderBy(k => k));
            Assert.All(beyond, b => Assert.DoesNotContain(session.Obstacles, o => o.Id == b.Obstacle));
            beyondTotal += beyond.Count;
        }
        Assert.True(beyondTotal > 0, "aucune fenêtre ne laisse de pièce entre la session et la fenêtre peinte");
        // La première fenêtre (z de 114 à 370) : les tours de la porterie, sous la fenêtre peinte, sont posées par la zone.
        CombatSpace first = AdventureMap.WindowOf(whole.Space, (16_000_000, 1_780_000, 17_280_000, 3_060_000));
        Assert.Equal(114.0, first.Min.Z.Raw / 10000.0);
        var towers = AbbeyLooks.BeyondSession(whole.Obstacles, first.Obstacles, (first.Min.X.Raw / 10000.0 - 45, first.Min.Z.Raw / 10000.0 - 45,
            first.Max.X.Raw / 10000.0 + 45, first.Max.Z.Raw / 10000.0 + 45));
        Assert.Contains(towers, t => t.Module.Model == "tour_porterie_abbaye");
        Assert.Throws<ArgumentNullException>(() => { AbbeyLooks.BeyondSession(null!, first.Obstacles, (0, 0, 1, 1)); });
        Assert.Throws<ArgumentNullException>(() => { AbbeyLooks.BeyondSession(whole.Obstacles, null!, (0, 0, 1, 1)); });
    }

    [Fact]
    public void La_zone_et_les_cases_se_partagent_les_modules_sans_double_ni_manque()
    {
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        var all = Abbey().SelectMany(o => AbbeyLooks.Modules(o.Id, o.Points).Select(m => (o.Id, m.Index))).OrderBy(k => k).ToList();
        Assert.Equal(119, all.Count);
        // Sans fenêtre : les cases posent tous les modules, chacun une fois, dans la case de son centre.
        var sets = grid.Cells.Select(c => CellDecor.For(whole, grid, c, abbeyKit: true)).ToList();
        Assert.Equal(all, sets.SelectMany(s => s.Ruins).Select(r => (r.Obstacle, r.Module.Index)).OrderBy(k => k));
        foreach (CellDecorSet s in sets)
            Assert.All(s.Ruins, r => Assert.True(r.Module.X >= s.MinX && r.Module.X < s.MaxX && r.Module.Z >= s.MinZ && r.Module.Z < s.MaxZ));
        Assert.Contains(sets, s => s.Ruins.Count > 0 && !s.IsEmpty);
        // Les murs de l'abbaye ne donnent plus de rochers aux cases ; les autres parois gardent les leurs.
        Assert.DoesNotContain(sets.SelectMany(s => s.Rocks), r => r.Id.Contains("abbaye", StringComparison.Ordinal));
        var before = grid.Cells.Select(c => CellDecor.For(whole, grid, c)).ToList();
        Assert.All(before, s => Assert.Empty(s.Ruins));   // sans le kit (repli) : l'habit d'avant, rochers compris
        Assert.Contains(before.SelectMany(s => s.Rocks), r => r.Id.Contains("abbaye", StringComparison.Ordinal));
        Assert.Equal(before.SelectMany(s => s.Rocks).Where(r => !r.Id.Contains("abbaye", StringComparison.Ordinal)).Select(r => r.Id),
            sets.SelectMany(s => s.Rocks).Select(r => r.Id));
        // Avec une fenêtre qui coupe l'abbaye en deux : la zone pose les modules dont le centre est dedans, les cases les autres.
        (double, double, double, double) hole = (1500.0, 0.0, 1740.5, 140.25);
        var outside = grid.Cells.SelectMany(c => CellDecor.For(whole, grid, c, hole, abbeyKit: true).Ruins).Select(r => (r.Obstacle, r.Module.Index)).ToList();
        var inside = Abbey().SelectMany(o => AbbeyLooks.Modules(o.Id, o.Points).Where(m => AbbeyLooks.Inside(m, 1500.0, 0.0, 1740.5, 140.25)).Select(m => (o.Id, m.Index))).ToList();
        Assert.True(inside.Count > 20 && outside.Count > 20, $"{inside.Count} dedans, {outside.Count} dehors");
        Assert.Equal(all, inside.Concat(outside).OrderBy(k => k));
        // Sur un téléphone, les cases posent les modules du téléphone (les mêmes que la zone).
        int phone = grid.Cells.Sum(c => CellDecor.For(whole, grid, c, abbeyKit: true, tier: DeviceTier.Phone).Ruins.Count);
        Assert.Equal(Abbey().Sum(o => AbbeyLooks.Modules(o.Id, o.Points, DeviceTier.Phone).Count), phone);
    }

    [Fact]
    public void Unity_kit_branche_avec_son_repli()
    {
        string Unity(params string[] path) => File.ReadAllText(Root(new[] { "unity" }.Concat(path).ToArray()));
        string view = Unity("Assets", "EdS", "Game", "SpaceView.cs"), abbey = Unity("Assets", "EdS", "Game", "SpaceView.Abbey.cs");
        string cells = Unity("Assets", "EdS", "Game", "CellStreamView.cs"), style = Unity("Assets", "EdS", "Editor", "EdsStyle.cs");
        // Jamais dans l'Envers ; avant l'habit d'avant (paroi de rochers, tour, rocher) et les modèles de l'atelier.
        Assert.Contains("if (!_envers && AbbeyObstacle(obstacle, points)) return;", view);
        int at = view.IndexOf("AbbeyObstacle(obstacle, points)", StringComparison.Ordinal);
        Assert.True(at < view.IndexOf("StyleRules.RockFace(id) && QuarryFace(", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("Building(building, id, points);", StringComparison.Ordinal));
        Assert.True(at > view.IndexOf("if (_envers && EnversObstacle(obstacle)) return;", StringComparison.Ordinal));
        // Repli : sans le kit complet, rien n'est posé et l'obstacle garde son habit.
        Assert.Contains("if (!AbbeyLooks.HasModels(AbbeyLooks.PieceFor(o.Id)) || !AbbeyReady) return false;", abbey);
        Assert.Contains("AbbeyLooks.Models.All(m => AbbeyModel(m) != null)", abbey);
        Assert.Contains("AbbeyLooks.Modules(o.Id, outline, DeviceQuality.Tier)", abbey);
        Assert.Contains("AbbeyLooks.Inside(module, window.x, window.y, window.x + window.width, window.y + window.height)", abbey);
        Assert.Contains("if (look != null && AbbeyLooks.Occludes(module.Model)) AddModelOccluders(look);", abbey);
        Assert.Contains("_draped = true;", abbey);
        // Revue Codex de la PR #353 : après les obstacles de la session, les pièces de l'aire entière sous la fenêtre peinte.
        Assert.Contains("AbbeyBeyond(space, map);", view);
        Assert.Contains("AbbeyLooks.BeyondSession(map.Whole.Obstacles, space.Obstacles,", abbey);
        // Les cases posent les modules hors de la fenêtre, avec le même repli et la même machine.
        Assert.Contains("CellDecor.For(_whole, _grid, cell, _hole, abbeyKit: SpaceView.AbbeyReady, tier: DeviceQuality.Tier)", cells);
        Assert.Contains("foreach (CellRuin ruin in set.Ruins)", cells);
        // L'éditeur pose les matières du kit.
        Assert.Contains("AbbeyPieces(notes);", style);
        Assert.Contains("AbbeyLooks.NameOf(p) != null", style);
    }
}
