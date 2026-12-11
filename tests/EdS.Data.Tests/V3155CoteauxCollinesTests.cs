using System.Globalization;
using System.Text.Json;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.5 (décision de Damien du 10 décembre 2026 : « modèles Tripo… des coteaux, des collines… et de l'autel de l'Aube ») : le kit des
/// coteaux, des hautes collines et de l'autel de l'Aube, règles pures (<see cref="CoteauxLooks"/>) sur les vraies données des Vallons et
/// de l'Envers : chaque obstacle concerné a sa pièce, les bâtiments tiennent leur emprise la porte du bon côté, les pans couvrent chaque
/// mur de l'enclos sans trou ni débord, cuves, charrettes et bêtes ne gênent ni chemin, ni obstacle, ni place où l'on s'arrête, la zone et
/// les cases se partagent les pièces sans double ni manque, les modèles sont dans <c>Resources/Coteaux</c> à la taille de leur fiche, et
/// le repli garde l'habit d'avant.
/// </summary>
[Trait("Category", "World")]
public sealed class V3155CoteauxCollinesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3155_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureMap Whole()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        return a.Map.Whole;
    }

    private AdventureMap Envers()
    {
        string save = Path.Combine(_folder, "envers", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new EdS.Data.Saves.WorldSave("zone.envers_vallons", 0, 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = V11TestData.Adventure(save);
        Assert.True(a.Map.Envers);
        return a.Map.Whole;
    }

    private static (double X0, double Z0, double X1, double Z1) Box(SpaceObstacle o) =>
        (o.Points.Min(p => p.X.Raw) / 10000.0, o.Points.Min(p => p.Z.Raw) / 10000.0, o.Points.Max(p => p.X.Raw) / 10000.0, o.Points.Max(p => p.Z.Raw) / 10000.0);

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    /// <summary>La boîte au sol, alignée sur les axes, d'une pièce posée à un quart de tour près (son rectangle tourné de son lacet).</summary>
    private static (double X0, double Z0, double X1, double Z1) Ground(CoteauxProp p)
    {
        (double ax, double az) = CoteauxLooks.AxisOf(p.Yaw);
        double hx = (Math.Abs(ax) * p.Along + Math.Abs(az) * p.Across) / 2, hz = (Math.Abs(az) * p.Along + Math.Abs(ax) * p.Across) / 2;
        return (p.X - hx, p.Z - hz, p.X + hx, p.Z + hz);
    }

    private static readonly DeviceTier[] Tiers = { DeviceTier.Full, DeviceTier.Modest, DeviceTier.Phone };

    [Fact]
    public void Chaque_obstacle_des_coteaux_et_des_collines_recoit_sa_piece()
    {
        AdventureMap whole = Whole();
        var pieces = whole.Obstacles.Select(o => (o.Id, Piece: CoteauxLooks.PieceFor(o.Id))).Where(p => p.Piece != CoteauxPiece.None).ToList();
        Assert.Equal(new[] { "maison_chateau_vignes" }, pieces.Where(p => p.Piece == CoteauxPiece.Chateau).Select(p => p.Id));
        Assert.Equal(new[] { "tour_chateau_vignes_ouest", "tour_chateau_vignes_est" }, pieces.Where(p => p.Piece == CoteauxPiece.Tower).Select(p => p.Id));
        Assert.Equal(new[] { "grange_pressoir_vignes" }, pieces.Where(p => p.Piece == CoteauxPiece.Press).Select(p => p.Id));
        Assert.Equal(new[] { "grange_chai_vignes" }, pieces.Where(p => p.Piece == CoteauxPiece.Cellar).Select(p => p.Id));
        Assert.Equal(new[] { "grange_bergerie_bergers" }, pieces.Where(p => p.Piece == CoteauxPiece.Sheepfold).Select(p => p.Id));
        Assert.Equal(new[] { "mur_enclos_bergers_ouest", "mur_enclos_bergers_nord", "mur_enclos_bergers_sud", "mur_enclos_bergers_est_nord", "mur_enclos_bergers_est_sud" },
            pieces.Where(p => p.Piece == CoteauxPiece.PenWall).Select(p => p.Id));
        Assert.Equal(Enumerable.Range(1, 5).Select(i => "bloc_cairn_bergers_" + i), pieces.Where(p => p.Piece == CoteauxPiece.Cairn).Select(p => p.Id));
        Assert.Equal(16, pieces.Count);
        // Un seul enclos : ses murs sont groupés par leur étiquette seule (deux enclos de même étiquette seraient pris pour un seul).
        Assert.Equal(new[] { "mur_enclos_bergers" },
            pieces.Where(p => p.Piece == CoteauxPiece.PenWall).Select(p => CoteauxLooks.GroupOf(p.Id, CoteauxLooks.ShepherdLabel)).Distinct());
        // Le reste des deux lieux garde son habit : haies du domaine et du jardin, rangs de vigne, maison du berger, tour de signal.
        var kept = whole.Obstacles.Select(o => o.Id).Where(id => (id.Contains("_vignes") || id.Contains("_bergers")) && CoteauxLooks.PieceFor(id) == CoteauxPiece.None).ToList();
        Assert.Equal(5 + 4 + 24 + 2, kept.Count(id => !id.Contains("sanglier") && !id.Contains("loup")));
        Assert.Contains("maison_du_berger_bergers", kept);
        Assert.Contains("tour_de_signal_bergers", kept);
        // Chaque pièce d'obstacle de la mise en place est celle de son obstacle, avec le modèle de la pièce.
        var layout = CoteauxLooks.Layout(whole);
        Assert.Equal(pieces.Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal),
            layout.Where(p => p.Obstacle != null).Select(p => p.Obstacle!).Distinct().OrderBy(i => i, StringComparer.Ordinal));
        Assert.All(layout, p => Assert.Equal(CoteauxLooks.ModelFor(p.Piece), p.Model));
        Assert.All(layout.Where(p => p.Obstacle != null), p => Assert.Equal(CoteauxLooks.PieceFor(p.Obstacle), p.Piece));
        // Les douze pièces ont chacune leur modèle, les douze modèles chacun leur pièce.
        var all = Enum.GetValues<CoteauxPiece>().Where(p => p != CoteauxPiece.None).ToList();
        Assert.Equal(CoteauxLooks.Models, all.Select(CoteauxLooks.ModelFor));
        Assert.Null(CoteauxLooks.ModelFor(CoteauxPiece.None));
    }

    [Theory]
    [InlineData("maison_chateau_vignes", CoteauxPiece.Chateau)]
    [InlineData("tour_chateau_vignes_ouest", CoteauxPiece.Tower)]
    [InlineData("grange_pressoir_vignes", CoteauxPiece.Press)]
    [InlineData("grange_chai_vignes", CoteauxPiece.Cellar)]
    [InlineData("grange_bergerie_bergers", CoteauxPiece.Sheepfold)]
    [InlineData("mur_enclos_bergers_est_nord", CoteauxPiece.PenWall)]
    [InlineData("bloc_cairn_bergers_3", CoteauxPiece.Cairn)]
    [InlineData("maison_du_berger_bergers", CoteauxPiece.None)]
    [InlineData("tour_de_signal_bergers", CoteauxPiece.None)]
    [InlineData("haie_vigne_vignes_7", CoteauxPiece.None)]
    [InlineData("haie_enceinte_sud_vignes", CoteauxPiece.None)]
    [InlineData("grange_pressoir", CoteauxPiece.None)]              // sans l'étiquette de son lieu
    [InlineData("grange_pressoir_vignesx", CoteauxPiece.None)]      // l'étiquette est un mot entier
    [InlineData("grange_bergerie_vignes", CoteauxPiece.None)]       // une bergerie est des collines
    [InlineData("tour_porterie_abbaye_ouest", CoteauxPiece.None)]   // les tours d'ailleurs
    [InlineData("bloc_cairn_abbaye_1", CoteauxPiece.None)]
    [InlineData("envers_autel_de_l_aube", CoteauxPiece.None)]       // l'autel vient d'EnversLook, pas d'un identifiant de la surface
    [InlineData("", CoteauxPiece.None)]
    [InlineData(null, CoteauxPiece.None)]
    public void Piece_par_identifiant(string? id, CoteauxPiece piece) => Assert.Equal(piece, CoteauxLooks.PieceFor(id));

    [Fact]
    public void Batiments_dans_leur_emprise_la_porte_du_bon_cote()
    {
        AdventureMap whole = Whole();
        var layout = CoteauxLooks.Layout(whole);
        CoteauxProp Of(string id) => layout.Single(p => p.Id == id);
        var keep = Box(whole.Obstacles.Single(o => o.Id == "maison_chateau_vignes"));
        // Le logis : sa porte vers le nord, où arrive l'allée du château ; il tient dans son emprise, sans étirement de plus d'un quart.
        CoteauxProp chateau = Of("maison_chateau_vignes");
        Assert.Equal((0, 1), CoteauxLooks.DoorSide(chateau));
        Assert.Equal(0.0, chateau.Yaw);
        // Le pressoir et le chai : à égale distance de l'allée par leurs deux grands côtés, ils regardent la cour, vers le château (au sud).
        foreach (string id in new[] { "grange_pressoir_vignes", "grange_chai_vignes" })
        {
            Assert.Equal((0, -1), CoteauxLooks.DoorSide(Of(id)));
            Assert.Equal(180.0, Of(id).Yaw);
        }
        foreach (string id in new[] { "maison_chateau_vignes", "grange_pressoir_vignes", "grange_chai_vignes" })
        {
            CoteauxProp p = Of(id);
            var box = Box(whole.Obstacles.Single(o => o.Id == id));
            var g = Ground(p);
            Assert.True(g.X0 >= box.X0 - 1e-6 && g.X1 <= box.X1 + 1e-6 && g.Z0 >= box.Z0 - 1e-6 && g.Z1 <= box.Z1 + 1e-6, id + " dépasse son emprise");
            Assert.Equal((box.X0 + box.X1) / 2, p.X, 6);
            Assert.Equal((box.Z0 + box.Z1) / 2, p.Z, 6);
            var sheet = CoteauxLooks.SizeOf(p.Model);
            double k = p.Height / sheet.Height;
            Assert.InRange(p.Along / (sheet.Long * k), 1.0 - 1e-9, CoteauxLooks.BuildingStretch + 1e-9);
            Assert.InRange(p.Across / (sheet.Short * k), 1.0 - 1e-9, CoteauxLooks.BuildingStretch + 1e-9);
            // Il remplit au moins les neuf dixièmes du grand côté de son emprise et se voit de loin.
            Assert.True(p.Along >= (box.X1 - box.X0) * 0.9, id + " trop court");
            Assert.True(CoteauxLooks.Occludes(p));
            Assert.Equal(CoteauxLooks.BuildingSink, p.Sink);
        }
        Assert.InRange(chateau.Height, 13.0, 16.0);
        // Les tours : une à chaque bout du logis, tournée vers le dehors, plus haute que lui, sur toute son emprise.
        CoteauxProp west = Of("tour_chateau_vignes_ouest"), east = Of("tour_chateau_vignes_est");
        Assert.Equal(270.0, west.Yaw);
        Assert.Equal(90.0, east.Yaw);
        foreach (CoteauxProp t in new[] { west, east })
        {
            var box = Box(whole.Obstacles.Single(o => o.Id == t.Id));
            var g = Ground(t);
            Assert.Equal(box.X0, g.X0, 6);
            Assert.Equal(box.X1, g.X1, 6);
            Assert.Equal(box.Z0, g.Z0, 6);
            Assert.Equal(box.Z1, g.Z1, 6);
            Assert.True(t.Height > chateau.Height + 3, "la tour dépasse le logis");
            Assert.InRange(t.Height / CoteauxLooks.SizeOf(CoteauxLooks.TowerModel).Height, CoteauxLooks.TowerMinRise, CoteauxLooks.TowerMaxRise);
        }
        Assert.True(west.X < (keep.X0 + keep.X1) / 2 && east.X > (keep.X0 + keep.X1) / 2);
        // Emprise vide (largeur ou profondeur nulle) : refusée, jamais une pièce d'échelle nulle.
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.Building("b", CoteauxPiece.Press, CoteauxLooks.PressModel, 0, 0, 0, 8, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.Building("b", CoteauxPiece.Press, CoteauxLooks.PressModel, 0, 0, 10, 0, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.Tower("t", 0, 0, 6, 0, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.Cairn("c", 2, 0, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.Sheepfold("s", 0, 0, 16, 0, null, null));
        // Sans logis : un quart de tour tiré de l'identifiant.
        Assert.Equal(0.0, CoteauxLooks.Tower("tour_chateau_vignes_seule", 0, 0, 6, 6, null).Yaw % 90.0);
        // La bergerie : son faîte le long de l'emprise, son pignon à la porte vers l'enclos (à l'ouest) ; son toit déborde un peu en travers.
        CoteauxProp fold = Of("grange_bergerie_bergers");
        var foldBox = Box(whole.Obstacles.Single(o => o.Id == "grange_bergerie_bergers"));
        Assert.Equal((-1, 0), CoteauxLooks.DoorSide(fold));
        Assert.Equal(180.0, fold.Yaw);
        Assert.True(whole.Obstacles.Where(o => CoteauxLooks.PieceFor(o.Id) == CoteauxPiece.PenWall).All(o => Box(o).X1 < foldBox.X0), "l'enclos est à l'ouest de la bergerie");
        var fg = Ground(fold);
        Assert.True(fg.X0 >= foldBox.X0 - 1e-6 && fg.X1 <= foldBox.X1 + 1e-6, "la bergerie dépasse son emprise en long");
        Assert.Equal((foldBox.Z1 - foldBox.Z0) * CoteauxLooks.SheepfoldOverhang, fold.Across, 6);
        Assert.True(fold.Along >= (foldBox.X1 - foldBox.X0) * 0.85, "la bergerie trop courte");
        var foldSheet = CoteauxLooks.SizeOf(CoteauxLooks.SheepfoldModel);
        Assert.InRange(fold.Along / (foldSheet.Long * fold.Height / foldSheet.Height), 1.0, CoteauxLooks.SheepfoldStretch + 1e-9);
        Assert.InRange(fold.Height, 4.5, 6.5);
        // Sans enclos : le pignon le plus près d'une route ; sans route non plus : l'ouest, ou le sud en long sur z.
        var road = new[] { new StyleRoad("chemin", new[] { (30.0, -50.0), (30.0, 50.0) }, 3.0, false) };
        Assert.Equal((1, 0), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 16, 7, road, null)));
        Assert.Equal((-1, 0), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 16, 7, null, null)));
        Assert.Equal((0, -1), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 7, 16, null, null)));
        Assert.Equal((0, 1), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 7, 16, null, (3.0, 40.0))));
        Assert.Equal((1, 0), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 16, 7, road, (40.0, 3.0))));
        Assert.Equal((-1, 0), CoteauxLooks.DoorSide(CoteauxLooks.Sheepfold("b", 0, 0, 16, 7, road, (-40.0, 3.0))));   // l'enclos passe avant la route
    }

    [Fact]
    public void Le_cote_de_la_porte_suit_la_route_puis_la_cour()
    {
        var east = new[] { new StyleRoad("chemin", new[] { (-50.0, 20.0), (50.0, 20.0) }, 3.0, false) };
        // Une route au nord : la porte au nord ; au sud : au sud ; emprise en long sur z : est ou ouest.
        Assert.Equal((0, 1), CoteauxLooks.Facing(0, 0, 12, 8, east, null));
        Assert.Equal((0, -1), CoteauxLooks.Facing(0, 30, 12, 38, east, null));
        var side = new[] { new StyleRoad("chemin", new[] { (20.0, -50.0), (20.0, 50.0) }, 3.0, false) };
        Assert.Equal((1, 0), CoteauxLooks.Facing(0, 0, 8, 12, side, null));
        Assert.Equal((-1, 0), CoteauxLooks.Facing(30, 0, 38, 12, side, null));
        // À égalité (la route passe au bout de l'emprise, à la même distance des deux grands côtés) : la cour décide ; sans cour, le sud ou l'ouest.
        Assert.Equal((0, 1), CoteauxLooks.Facing(0, 0, 12, 8, side, (6.0, 30.0)));
        Assert.Equal((0, -1), CoteauxLooks.Facing(0, 0, 12, 8, side, (6.0, -30.0)));
        Assert.Equal((0, -1), CoteauxLooks.Facing(0, 0, 12, 8, side, null));
        Assert.Equal((0, -1), CoteauxLooks.Facing(0, 0, 12, 8, null, null));
        Assert.Equal((-1, 0), CoteauxLooks.Facing(0, 0, 8, 12, Array.Empty<StyleRoad>(), null));
        Assert.Equal((1, 0), CoteauxLooks.Facing(0, 0, 8, 12, null, (30.0, 6.0)));
        // Une route nettement plus proche passe avant la cour.
        Assert.Equal((0, 1), CoteauxLooks.Facing(0, 0, 12, 8, east, (6.0, -30.0)));
    }

    [Fact]
    public void Les_pans_couvrent_chaque_mur_de_l_enclos_sans_trou_ni_debord()
    {
        AdventureMap whole = Whole();
        var sheet = CoteauxLooks.SizeOf(CoteauxLooks.PenWallModel);
        int full = 0, phone = 0;
        foreach (SpaceObstacle o in whole.Obstacles.Where(o => CoteauxLooks.PieceFor(o.Id) == CoteauxPiece.PenWall))
        {
            var box = Box(o);
            bool alongX = box.X1 - box.X0 >= box.Z1 - box.Z0;
            double length = alongX ? box.X1 - box.X0 : box.Z1 - box.Z0;
            foreach (DeviceTier tier in Tiers)
            {
                var modules = CoteauxLooks.WallModules(o.Id, box.X0, box.Z0, box.X1, box.Z1, tier);
                Assert.NotEmpty(modules);
                Assert.Equal(Enumerable.Range(0, modules.Count).Select(i => o.Id + "/" + i), modules.Select(m => m.Id));
                double at = alongX ? box.X0 : box.Z0, start = at;
                foreach (CoteauxProp m in modules)
                {
                    // Sans trou : chaque pan commence au plus tard où finit le précédent (il le pénètre un peu), le premier au ras du mur,
                    // et jamais avant le début du précédent ; le dernier finit au bout du mur.
                    double from = (alongX ? m.X : m.Z) - m.Along / 2;
                    Assert.True(from <= at + 1e-6 && from >= start - 1e-6, m.Id + " laisse un trou ou recule");
                    if (m.Id.EndsWith("/0", StringComparison.Ordinal)) Assert.Equal(at, from, 6);
                    Assert.True(at - from <= m.Along * 0.25, m.Id + " pénètre trop son voisin");   // un quart de pan au plus (deux pans : 14 % du mur)
                    start = from;
                    at = from + m.Along;
                    Assert.Equal(alongX ? (box.Z0 + box.Z1) / 2 : (box.X0 + box.X1) / 2, alongX ? m.Z : m.X, 6);
                    Assert.Equal(alongX ? 0.0 : 90.0, m.Yaw % 180.0);
                    Assert.InRange(m.Height, sheet.Height * (1 - CoteauxLooks.WallJitter) - 1e-9, sheet.Height * (1 + CoteauxLooks.WallJitter) + 1e-9);
                    // Jamais étiré ni tassé de plus de la moitié le long du mur ; un muret bas, que l'on voit par-dessus.
                    Assert.InRange(m.Along / (sheet.Long * CoteauxLooks.Pitch(tier)), 0.66, 1.5);
                    Assert.False(CoteauxLooks.Occludes(m));
                    Assert.Equal(sheet.Short, m.Across, 6);
                    Assert.Equal(o.Id, m.Obstacle);
                }
                Assert.Equal(alongX ? box.X1 : box.Z1, at, 6);
                Assert.InRange(modules.Sum(m => m.Along), length - 1e-6, length * CoteauxLooks.WallOverlap + 1e-6);
                if (tier == DeviceTier.Full) full += modules.Count;
                if (tier == DeviceTier.Phone) phone += modules.Count;
                Assert.Equal(modules.Select(m => (m.Yaw, m.Height)), CoteauxLooks.WallModules(o.Id, box.X0, box.Z0, box.X1, box.Z1, tier).Select(m => (m.Yaw, m.Height)));
            }
        }
        // 24 m, 32 m, 32 m, 8 m et 8 m de mur : 6 + 8 + 8 + 2 + 2 pans de 4 m ; moins sur un téléphone.
        Assert.Equal(26, full);
        Assert.Equal(18, phone);
        // Frontières : emprise vide ou plate, mur très long (plafond), mur très court (un seul pan).
        Assert.Empty(CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 0, 5));
        Assert.Empty(CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 5, 0));
        Assert.Equal(CoteauxLooks.MaxWallModules, CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 5000, 0.8).Count);
        Assert.Single(CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 0.9, 0.8));
        Assert.Single(CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 0.8, 5.0));
        Assert.Equal(90.0, CoteauxLooks.WallModules("mur_enclos_bergers_x", 0, 0, 0.8, 5.0)[0].Yaw % 180.0);
    }

    [Fact]
    public void Cairns_de_la_crete_sur_leur_emprise()
    {
        AdventureMap whole = Whole();
        var layout = CoteauxLooks.Layout(whole);
        var sheet = CoteauxLooks.SizeOf(CoteauxLooks.CairnModel);
        var cairns = layout.Where(p => p.Piece == CoteauxPiece.Cairn).ToList();
        Assert.Equal(5, cairns.Count);
        foreach (CoteauxProp c in cairns)
        {
            var box = Box(whole.Obstacles.Single(o => o.Id == c.Id));
            Assert.Equal((box.X0 + box.X1) / 2, c.X, 6);
            Assert.Equal((box.Z0 + box.Z1) / 2, c.Z, 6);
            // Son pied tient dans le cercle inscrit de son emprise, quel que soit son lacet.
            Assert.Equal(Math.Min(box.X1 - box.X0, box.Z1 - box.Z0), c.Along, 6);
            Assert.True(c.Across <= c.Along);
            Assert.Equal(0.0, c.Yaw % 45.0);
            Assert.InRange(c.Height, sheet.Height * CoteauxLooks.CairnRise * (1 - CoteauxLooks.CairnJitter) - 1e-9, sheet.Height * CoteauxLooks.CairnRise * (1 + CoteauxLooks.CairnJitter) + 1e-9);
            // Un repère plus haut que le héros, élargi plus que grandi (la flèche reçue est étroite).
            Assert.True(c.Height > 2.5);
            Assert.True(c.Along / sheet.Long > c.Height / sheet.Height);
        }
        Assert.True(cairns.Select(c => c.Height).Distinct().Count() > 1, "les cairns ont tous la même hauteur");
    }

    [Fact]
    public void Mise_en_place_deterministe_noms_uniques_rien_dans_l_Envers()
    {
        AdventureMap whole = Whole();
        foreach (DeviceTier tier in Tiers)
        {
            var a = CoteauxLooks.Layout(whole, tier);
            var b = CoteauxLooks.Layout(whole, tier);
            Assert.Equal(a.Select(p => (p.Id, p.Obstacle, p.Piece, p.Model, p.X, p.Z, p.Along, p.Across, p.Height, p.Yaw, p.Sink)),
                b.Select(p => (p.Id, p.Obstacle, p.Piece, p.Model, p.X, p.Z, p.Along, p.Across, p.Height, p.Yaw, p.Sink)));
            Assert.Equal(a.Count, a.Select(p => p.Id).Distinct().Count());
            Assert.All(a, p => Assert.True(p.Along > 0 && p.Across > 0 && p.Height > 0 && p.Sink >= 0 && p.Yaw >= 0 && p.Yaw < 360));
            Assert.DoesNotContain(a, p => p.Piece == CoteauxPiece.Altar || p.Piece == CoteauxPiece.None);
        }
        // Un PC modeste et un PC fort ont les mêmes pièces d'obstacle ; le téléphone a moins de pans d'enclos.
        Assert.Equal(CoteauxLooks.Layout(whole, DeviceTier.Full).Where(p => p.Obstacle != null).Select(p => p.Id),
            CoteauxLooks.Layout(whole, DeviceTier.Modest).Where(p => p.Obstacle != null).Select(p => p.Id));
        Assert.True(CoteauxLooks.Layout(whole, DeviceTier.Phone).Count < CoteauxLooks.Layout(whole, DeviceTier.Full).Count);
        // Sur un PC fort : 11 pièces de bâtiments et de cairns, 26 pans d'enclos, 3 cuves, 4 charrettes, 16 bêtes.
        Assert.Equal(60, CoteauxLooks.Layout(whole, DeviceTier.Full).Count);
        // L'Envers reflète les obstacles des Vallons : aucune pièce du kit n'y est mise en place (son reflet garde ses propres pièces).
        AdventureMap envers = Envers();
        Assert.True(envers.Envers);
        Assert.Contains(envers.Obstacles, o => o.Id == "maison_chateau_vignes" || o.Id.Contains("chateau"));
        Assert.Empty(CoteauxLooks.Layout(envers));
        Assert.Throws<ArgumentNullException>(() => CoteauxLooks.Layout(null!));
    }

    [Fact]
    public void Cuves_charrettes_et_betes_a_leur_place_selon_la_machine()
    {
        AdventureMap whole = Whole();
        var layout = CoteauxLooks.Layout(whole);
        var decor = layout.Where(p => p.Obstacle == null).ToList();
        int Count(CoteauxPiece piece, IEnumerable<CoteauxProp> among) => among.Count(p => p.Piece == piece);
        // Cour du pressoir : deux cuves et une charrette ; cour du chai : une cuve et une charrette ; une charrette au bout de chaque bloc de vigne.
        Assert.Equal(3, Count(CoteauxPiece.Vat, decor));
        Assert.Equal(4, Count(CoteauxPiece.Cart, decor));
        Assert.Equal(2, decor.Count(p => p.Id.StartsWith("grange_pressoir_vignes/cuve/", StringComparison.Ordinal)));
        Assert.Single(decor, p => p.Id.StartsWith("grange_pressoir_vignes/charrette/", StringComparison.Ordinal));
        Assert.Single(decor, p => p.Id.StartsWith("grange_chai_vignes/cuve/", StringComparison.Ordinal));
        Assert.Single(decor, p => p.Id.StartsWith("grange_chai_vignes/charrette/", StringComparison.Ordinal));
        var vineCarts = decor.Where(p => p.Id.StartsWith("charrette_vignes/", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, vineCarts.Count);
        var keep = Box(whole.Obstacles.Single(o => o.Id == "maison_chateau_vignes"));
        var rows = whole.Obstacles.Where(o => VineLook.IsRow(o.Id)).Select(Box).ToList();
        Assert.Equal(24, rows.Count);
        foreach (CoteauxProp cart in vineCarts)
        {
            // Au bout des rangs, du côté du château, à mi-hauteur du bloc ; en travers des rangs (son timon vers le nord ou le sud).
            var block = rows.Where(r => Math.Abs((r.X0 + r.X1) / 2 - cart.X) < 60).ToList();
            Assert.Equal(12, block.Count);
            bool west = block[0].X1 < keep.X0;
            Assert.True(west ? cart.X > block.Max(r => r.X1) + 3 && cart.X < block.Max(r => r.X1) + 12 : cart.X < block.Min(r => r.X0) - 3 && cart.X > block.Min(r => r.X0) - 12, cart.Id);
            Assert.InRange(cart.Z, block.Min(r => r.Z0), block.Max(r => r.Z1));
            Assert.InRange(Math.Abs(cart.Yaw - 90.0), 0.0, 28.0);
        }
        // Le troupeau : dans l'enclos, à l'écart de ses murs ; des moutons surtout, quelques chèvres ; d'autres bêtes le long de la bergerie.
        var pen = whole.Obstacles.Where(o => CoteauxLooks.PieceFor(o.Id) == CoteauxPiece.PenWall).Select(Box).ToList();
        (double X0, double Z0, double X1, double Z1) inner = (pen.Min(b => b.X0), pen.Min(b => b.Z0), pen.Max(b => b.X1), pen.Max(b => b.Z1));
        var beasts = decor.Where(p => p.Piece == CoteauxPiece.Sheep || p.Piece == CoteauxPiece.Goat).ToList();
        var flock = beasts.Where(p => p.Id.StartsWith("mouton/", StringComparison.Ordinal) || p.Id.StartsWith("chevre/", StringComparison.Ordinal)).ToList();
        Assert.All(flock, p => Assert.True(p.X > inner.X0 + CoteauxLooks.FlockMargin - 1e-9 && p.X < inner.X1 - CoteauxLooks.FlockMargin + 1e-9
            && p.Z > inner.Z0 + CoteauxLooks.FlockMargin - 1e-9 && p.Z < inner.Z1 - CoteauxLooks.FlockMargin + 1e-9, p.Id + " hors de l'enclos"));
        Assert.Equal(12, flock.Count);
        Assert.True(Count(CoteauxPiece.Sheep, flock) > Count(CoteauxPiece.Goat, flock) && Count(CoteauxPiece.Goat, flock) >= 1, "un troupeau de moutons, avec quelques chèvres");
        var yard = beasts.Except(flock).ToList();
        Assert.Equal(4, yard.Count);
        Assert.All(yard, p => Assert.StartsWith("grange_bergerie_bergers/", p.Id));
        Assert.True(flock.Select(p => p.Yaw).Distinct().Count() > 5 && flock.Select(p => p.Height).Distinct().Count() > 5, "les bêtes se ressemblent trop");
        Assert.All(beasts, p => Assert.InRange(p.Height, 0.8, 1.3));
        // Selon la machine : tout sur un PC fort, les trois quarts du troupeau sur un PC modeste, la moitié sur un téléphone ; les cours restent.
        var modest = CoteauxLooks.Layout(whole, DeviceTier.Modest).Where(p => p.Obstacle == null).ToList();
        var phone = CoteauxLooks.Layout(whole, DeviceTier.Phone).Where(p => p.Obstacle == null).ToList();
        int Flock(List<CoteauxProp> among) => among.Count(p => p.Id.StartsWith("mouton/", StringComparison.Ordinal) || p.Id.StartsWith("chevre/", StringComparison.Ordinal));
        Assert.True(Flock(phone) < Flock(modest) && Flock(modest) <= flock.Count && Flock(phone) >= 3, $"{flock.Count}, {Flock(modest)} et {Flock(phone)} bêtes dans l'enclos");
        // Une bête gardée sur une petite machine est à la même place que sur un PC fort.
        Assert.All(phone, p => Assert.Contains(decor, q => q.Id == p.Id && q.X == p.X && q.Z == p.Z && q.Yaw == p.Yaw));
        Assert.Equal(decor.Count - flock.Count, phone.Count - Flock(phone));
        // Modèles répétés : matière instanciée ; pièces uniques : non.
        foreach (string model in CoteauxLooks.Models)
            Assert.Equal(model == CoteauxLooks.PenWallModel || model == CoteauxLooks.CairnModel || model == CoteauxLooks.VatModel || model == CoteauxLooks.CartModel
                || model == CoteauxLooks.SheepModel || model == CoteauxLooks.GoatModel, CoteauxLooks.Instanced(model));
        Assert.False(CoteauxLooks.Instanced(null));
    }

    [Fact]
    public void Le_decor_sans_collision_laisse_degages_chemins_obstacles_et_places_ou_l_on_s_arrete()
    {
        AdventureMap whole = Whole();
        var clear = CoteauxLooks.KeepClear(whole);
        Assert.True(whole.ReliefClearings.Count > 50, $"{whole.ReliefClearings.Count} places dégagées");
        Assert.True(whole.Doors.Count > 10, $"{whole.Doors.Count} portes");
        Assert.Equal(whole.ReliefClearings.Count + whole.Doors.Count + whole.Secrets.Count, clear.Count);
        Assert.All(whole.Doors, d => Assert.Contains((d.X, d.Z), clear));
        // Les points sûrs du château (−1 326 ; −715) et de la bergerie (−130 ; 1 074) sont de ces places.
        Assert.Contains(clear, c => Math.Abs(c.X + 1326) < 0.01 && Math.Abs(c.Z + 715) < 0.01);
        Assert.Contains(clear, c => Math.Abs(c.X + 130) < 0.01 && Math.Abs(c.Z - 1074) < 0.01);
        var fields = whole.AreaFields(whole.Roads);
        Assert.True(fields.Count > 0, "aucun champ cultivé dans l'aire");
        var shapes = whole.Obstacles.Select(o => o.Points.Select(q => (X: q.X.Raw / 10000.0, Z: q.Z.Raw / 10000.0)).ToList()).ToList();
        foreach (DeviceTier tier in Tiers)
        {
            var decor = CoteauxLooks.Layout(whole, tier).Where(p => p.Obstacle == null).ToList();
            Assert.NotEmpty(decor);
            foreach (CoteauxProp p in decor)
            {
                double radius = CoteauxLooks.Radius(p.Along, p.Across);
                // À 2,5 m au moins, bord à bord, des portes, places de PNJ, points sûrs, ateliers, nœuds de récolte et secrets.
                foreach ((double x, double z) in clear)
                    Assert.True(Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) >= CoteauxLooks.DecorClearGap + radius - 1e-9, $"{p.Id} trop près de ({x:0.0} ; {z:0.0})");
                // À 2,5 m au moins du bord d'un chemin.
                Assert.True(TownRules.RoadAt(p.X, p.Z, whole.Roads).Edge >= CoteauxLooks.DecorRoadGap + radius - 1e-9, p.Id + " trop près d'un chemin");
                // Hors de toute emprise d'obstacle (murs, bâtiments, rangs de vigne, haies), écart compris.
                foreach (var shape in shapes)
                    Assert.True(StyleRules.InsideDistance(p.X, p.Z, shape) <= -(radius + CoteauxLooks.DecorObstacleGap) + 1e-9, p.Id + " dans un obstacle");
                // Hors de tout champ cultivé.
                foreach (StyleField f in fields)
                    Assert.False(p.X > f.MinX - radius + 1e-9 && p.X < f.MaxX + radius - 1e-9 && p.Z > f.MinZ - radius + 1e-9 && p.Z < f.MaxZ + radius - 1e-9, p.Id + " dans un champ");
                // Deux pièces du décor ne se touchent pas.
                foreach (CoteauxProp q in decor)
                    if (q.Id != p.Id)
                        Assert.True(Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z)) >= radius + CoteauxLooks.Radius(q.Along, q.Across) - 1e-9, p.Id + " touche " + q.Id);
                Assert.False(CoteauxLooks.Occludes(p));
            }
        }
        Assert.Equal(2.5, CoteauxLooks.Radius(3, 4));
        Assert.Throws<ArgumentNullException>(() => CoteauxLooks.KeepClear(null!));
    }

    /// <summary>
    /// La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge (<see cref="AdventureMap.WindowOf"/>), la vue pose sous sa
    /// fenêtre peinte (45 m de marge) et les cases le reste : sur les vraies données, pour des fenêtres au château, dans les vignes, à la
    /// bergerie et sur la crête, chaque pièce est posée une fois et une seule.
    /// </summary>
    [Fact]
    public void La_zone_et_les_cases_se_partagent_les_pieces_sans_double_ni_manque()
    {
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Phone })
        {
            var layout = CoteauxLooks.Layout(whole, tier);
            var all = layout.Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal).ToList();
            IEnumerable<CoteauxProp> Cells((double, double, double, double)? hole) => grid.Cells.SelectMany(c =>
            {
                double x0 = grid.OriginX + c.Column * (double)RegionGrid.CellMeters, z0 = grid.OriginZ + c.Row * (double)RegionGrid.CellMeters;
                return CoteauxLooks.ForCell(layout, x0, z0, x0 + RegionGrid.CellMeters, z0 + RegionGrid.CellMeters, hole);
            });
            // Sans fenêtre : les cases posent tout, chaque pièce dans la case de son centre ; la zone seule aussi (aire d'un bloc).
            Assert.Equal(all, Cells(null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            Assert.Equal(all, CoteauxLooks.ForZone(layout, null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            int beyondObstacles = 0, withSession = 0, inCells = 0;
            foreach ((double sx, double sz) in new[] { (-1408.0, -768.0), (-1280.0, -768.0), (-1536.0, -768.0), (-1280.0, -640.0), (-1152.0, -640.0), (-1500.0, -820.0),
                (-256.0, 1024.0), (-128.0, 1024.0), (-256.0, 1152.0), (-120.0, 960.0), (-60.0, 1060.0), (256.0, 1152.0), (384.0, 1280.0), (130.0, 1130.0), (0.0, 0.0) })
            {
                const double margin = 45;
                CombatSpace session = AdventureMap.WindowOf(whole.Space, ((long)(sx * 10_000), (long)(sz * 10_000), (long)((sx + 128) * 10_000), (long)((sz + 128) * 10_000)));
                (double, double, double, double) covered = (session.Min.X.Raw / 10000.0 - margin, session.Min.Z.Raw / 10000.0 - margin,
                    session.Max.X.Raw / 10000.0 + margin, session.Max.Z.Raw / 10000.0 + margin);
                // Avec leur obstacle de la session (SpaceView.CoteauxObstacle), puis le reste de la fenêtre (CoteauxDecor), puis les cases.
                var present = session.Obstacles.Select(o => o.Id).ToHashSet();
                var zone = layout.Where(p => p.Obstacle != null && present.Contains(p.Obstacle) && CoteauxLooks.Inside(p, covered)).ToList();
                var beyond = CoteauxLooks.Beyond(layout, session.Obstacles, covered).ToList();
                var cells = Cells(covered).ToList();
                Assert.Equal(all, zone.Concat(beyond).Concat(cells).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.Equal(zone.Concat(beyond).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal),
                    CoteauxLooks.ForZone(layout, covered).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.All(beyond, p => Assert.True(p.Obstacle == null || !present.Contains(p.Obstacle)));
                Assert.All(cells, p => Assert.False(CoteauxLooks.Inside(p, covered)));
                beyondObstacles += beyond.Count(p => p.Obstacle != null);
                withSession += zone.Count;
                inCells += cells.Count;
            }
            Assert.True(withSession > 30, $"{withSession} pièces posées avec leur obstacle");
            Assert.True(beyondObstacles > 0, "aucune fenêtre ne laisse de pièce entre la session et la fenêtre peinte");
            Assert.True(inCells > 100, $"{inCells} pièces posées par les cases");
        }
        // Bords : une pièce au bord de la fenêtre est à la zone ; au bord ouest ou sud d'une case, à cette case ; au bord est ou nord, à la voisine.
        var one = new[] { new CoteauxProp("p", null, CoteauxPiece.Vat, CoteauxLooks.VatModel, 128, 256, 2, 1.5, 2, 0, 0) };
        Assert.Single(CoteauxLooks.ForZone(one, (0, 0, 128, 256)));
        Assert.Empty(CoteauxLooks.ForCell(one, 128, 256, 256, 384, (0, 0, 128, 256)));
        Assert.Single(CoteauxLooks.ForCell(one, 128, 256, 256, 384, null));
        Assert.Empty(CoteauxLooks.ForCell(one, 0, 128, 128, 256, null));
        Assert.Empty(CoteauxLooks.ForCell(one, 128, 128, 256, 256, null));
        Assert.Single(CoteauxLooks.Beyond(one, Array.Empty<SpaceObstacle>(), null));
        Assert.Throws<ArgumentNullException>(() => { CoteauxLooks.ForZone(null!, null); });
        Assert.Throws<ArgumentNullException>(() => { CoteauxLooks.ForCell(null!, 0, 0, 1, 1, null); });
        Assert.Throws<ArgumentNullException>(() => { CoteauxLooks.Beyond(Array.Empty<CoteauxProp>(), null!, null); });
    }

    [Fact]
    public void Autel_de_l_Aube_sur_son_emprise_tourne_vers_son_point_sur()
    {
        AdventureMap envers = Envers();
        SpaceObstacle altar = envers.Obstacles.Single(o => EnversLook.PieceFor(o.Id) == EnversPiece.DawnAltar);
        Assert.Equal("envers_autel_de_l_aube", altar.Id);
        var box = Box(altar);
        // Le point sûr « Autel de l'Aube » (1 656 ; −470) est au nord de l'autel, parmi les places dégagées de l'Envers.
        Assert.Contains(envers.ReliefClearings, c => Math.Abs(c.X - 1656) < 0.01 && Math.Abs(c.Z + 470) < 0.01);
        // L'autel regarde la place dégagée la plus proche : dans les données, c'est ce point sûr (7 m), et de loin (la suivante est à plus
        // de trois fois cette distance).
        double ax = (box.X0 + box.X1) / 2, az = (box.Z0 + box.Z1) / 2;
        var near = envers.ReliefClearings.Select(c => (c.X, c.Z, D: Math.Sqrt((c.X - ax) * (c.X - ax) + (c.Z - az) * (c.Z - az)))).OrderBy(c => c.D).ToList();
        Assert.True(Math.Abs(near[0].X - 1656) < 0.01 && Math.Abs(near[0].Z + 470) < 0.01, $"la place la plus proche de l'autel est ({near[0].X:0.0} ; {near[0].Z:0.0})");
        Assert.InRange(near[0].D, 6.5, 7.5);
        Assert.True(near[1].D > 3 * near[0].D, $"une autre place est à {near[1].D:0.0} m de l'autel");
        CoteauxProp p = CoteauxLooks.AltarFor(altar.Id, box.X0, box.Z0, box.X1, box.Z1, envers.ReliefClearings);
        Assert.Equal((CoteauxPiece.Altar, CoteauxLooks.AltarModel, altar.Id), (p.Piece, p.Model, p.Obstacle));
        Assert.Equal(0.0, p.Yaw);
        Assert.Equal((0, 1), CoteauxLooks.DoorSide(p));
        var g = Ground(p);
        Assert.True(g.X0 >= box.X0 - 1e-6 && g.X1 <= box.X1 + 1e-6 && g.Z0 >= box.Z0 - 1e-6 && g.Z1 <= box.Z1 + 1e-6, "l'autel dépasse son emprise");
        var sheet = CoteauxLooks.SizeOf(CoteauxLooks.AltarModel);
        // Sans étirement : une seule échelle.
        Assert.Equal(p.Along / sheet.Long, p.Across / sheet.Short, 9);
        Assert.Equal(p.Along / sheet.Long, p.Height / sheet.Height, 9);
        Assert.InRange(p.Height, 1.3, 1.9);
        Assert.False(CoteauxLooks.Occludes(p));
        // Il regarde la place la plus proche, au quart de tour près, à 30 m au plus ; sinon le nord. Il tient dans l'emprise dans les deux sens.
        Assert.Equal(90.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, new[] { (9.0, 1.0) }).Yaw);
        Assert.Equal(270.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, new[] { (-9.0, 1.0) }).Yaw);
        Assert.Equal(180.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, new[] { (1.0, -9.0), (25.0, 1.0) }).Yaw);
        Assert.Equal(0.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, new[] { (1.0, -40.0) }).Yaw);
        Assert.Equal(0.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, null).Yaw);
        Assert.Equal(0.0, CoteauxLooks.AltarFor("a", 0, 0, 2, 2, new[] { (1.0, 1.0) }).Yaw);   // une place sur l'autel ne dit aucun côté
        foreach (var place in new[] { (9.0, 1.0), (1.0, 9.0) })
        {
            var side = Ground(CoteauxLooks.AltarFor("a", 0, 0, 2, 3, new[] { place }));
            Assert.True(side.X0 >= -1e-9 && side.X1 <= 2 + 1e-9 && side.Z0 >= -1e-9 && side.Z1 <= 3 + 1e-9);
        }
        // Emprise vide : refusée (une échelle nulle).
        Assert.Throws<ArgumentOutOfRangeException>(() => CoteauxLooks.AltarFor("a", 0, 0, 0, 2, null));
    }

    [Fact]
    public void Modeles_presents_dans_Resources_a_la_taille_des_fiches()
    {
        Assert.Equal(12, CoteauxLooks.Models.Distinct().Count());
        Assert.EndsWith("Resources/" + CoteauxLooks.Folder.TrimEnd('/'), CoteauxLooks.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(CoteauxLooks.AssetFolder.Split('/')).ToArray());
        foreach (string model in CoteauxLooks.Models)
        {
            Assert.True(new FileInfo(Path.Combine(folder, model + ".fbx")).Length > 10_000, model + ".fbx");
            // Couleur : JPEG ; relief : PNG de 1 024 × 1 024 (largeur et hauteur aux octets 16 à 23 de l'en-tête).
            byte[] jpg = File.ReadAllBytes(Path.Combine(folder, model + "_couleur.jpg"));
            Assert.True(jpg.Length > 10_000 && jpg[0] == 0xFF && jpg[1] == 0xD8, model + "_couleur.jpg");
            byte[] png = File.ReadAllBytes(Path.Combine(folder, model + "_normale.png"));
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
            Assert.Equal(1024, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
            Assert.Equal(1024, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
        }
        // Rien d'autre dans le dossier que les trois fichiers de chaque modèle (les .meta sont faits par Unity).
        var expected = CoteauxLooks.Models.SelectMany(m => new[] { m + ".fbx", m + "_couleur.jpg", m + "_normale.png" }).OrderBy(f => f, StringComparer.Ordinal);
        Assert.Equal(expected, Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        // Fiches de l'atelier (dans l'ordre des règles) et mesures des modèles finis : les tailles des règles sont les mesures.
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "coteaux", "modeles.json")));
        using JsonDocument measures = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "coteaux", "mesures.json")));
        var list = sheets.RootElement.GetProperty("modeles").EnumerateArray().ToList();
        Assert.Equal(CoteauxLooks.Models, list.Select(m => m.GetProperty("nom").GetString()));
        Assert.Equal(new[] { "C01", "C02", "C03", "C04", "C05", "C06", "H07", "H08", "H09", "H10", "H11", "A12" }, list.Select(m => m.GetProperty("code").GetString()));
        Assert.Equal(CoteauxLooks.Models, measures.RootElement.EnumerateObject().Select(p => p.Name));
        string style = sheets.RootElement.GetProperty("style").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(sheets.RootElement.GetProperty("negatif").GetString()));
        foreach (JsonElement sheet in list)
        {
            string name = sheet.GetProperty("nom").GetString()!;
            string own = sheet.TryGetProperty("style", out JsonElement s) ? s.GetString()! : style;
            Assert.True(sheet.GetProperty("description").GetString()!.Length + 1 + own.Length <= 1024, name + " : description trop longue pour Tripo");
            JsonElement m = measures.RootElement.GetProperty(name);
            var size = CoteauxLooks.SizeOf(name);
            var taille = m.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            Assert.Equal(taille, new[] { size.Long, size.Short, size.Height });
            Assert.True(size.Long >= size.Short, name + " : le grand côté d'abord");
            // Allégé au nombre de triangles de la fiche ; relief présent.
            Assert.InRange(m.GetProperty("triangles").GetInt32(), 500, sheet.GetProperty("alleger").GetInt32());
            Assert.True(m.GetProperty("relief").GetBoolean());
            // La fiche suit le modèle reçu (Tripo respecte mal les proportions) : ses trois mesures sont celles du modèle fini, à 5 % près.
            double[] asked = sheet.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            for (int i = 0; i < 3; i++) Assert.InRange(taille[i] / asked[i], 0.95, 1.05);
        }
        // Les bêtes ont leur propre style (le style commun interdit les animaux) ; aucune autre fiche.
        Assert.Equal(new[] { CoteauxLooks.SheepModel, CoteauxLooks.GoatModel }, list.Where(m => m.TryGetProperty("style", out _)).Select(m => m.GetProperty("nom").GetString()));
        Assert.Contains("no animals", style);
        // Budget de Damien : 240 crédits au plus pour ce kit ; le relevé des tâches (une par modèle, toutes réussies) fait foi.
        using JsonDocument spent = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "coteaux", "depenses.json")));
        var tasks = spent.RootElement.GetProperty("taches").EnumerateArray().ToList();
        Assert.Equal(CoteauxLooks.Models, tasks.Select(t => t.GetProperty("nom").GetString()));
        Assert.All(tasks, t => Assert.Equal("success", t.GetProperty("etat").GetString()));
        Assert.Equal(tasks.Count, tasks.Select(t => t.GetProperty("tache").GetString()).Distinct().Count());
        Assert.Equal(spent.RootElement.GetProperty("total").GetInt32(), tasks.Sum(t => t.GetProperty("credits").GetInt32()));
        Assert.True(tasks.Sum(t => t.GetProperty("credits").GetInt32()) <= 240, "budget du kit dépassé");
        Assert.InRange(measures.RootElement.EnumerateObject().Sum(p => p.Value.GetProperty("triangles").GetInt32()), 50_000, 90_000);
        Assert.Equal((0.0, 0.0, 0.0), CoteauxLooks.SizeOf("inconnu"));
        Assert.Equal((0.0, 0.0, 0.0), CoteauxLooks.SizeOf(null));
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Coteaux/chateau_viticole_coteaux.fbx", "chateau_viticole_coteaux")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Coteaux\\mouton_collines.FBX", "mouton_collines")]
    [InlineData("Assets/EdS/Modeles/Resources/Coteaux/autel_aube.fbx", "autel_aube")]
    [InlineData("Assets/EdS/Modeles/Resources/Coteaux/chateau_viticole_coteaux_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Coteaux/inconnu.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Coteaux/sous/cairn_collines.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Envers/autel_aube.fbx", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Nom_du_modele_d_un_fichier(string? path, string? name) => Assert.Equal(name, CoteauxLooks.NameOf(path));

    private static readonly (string Nom, double X0, double Z0, double X1, double Z1)[] Scenes =
    {
        ("chateau", -1352, -738, -1308, -718),
        ("domaine", -1372, -738, -1288, -686),
        ("pressoir", -1370, -712, -1342, -692),
        ("chai", -1316, -712, -1288, -692),
        ("vignes", -1436, -704, -1396, -658),
        ("enclos", -186, 1084, -146, 1116),
        ("bergerie", -148, 1088, -112, 1112),
        ("cairn", 335, 1269, 349, 1282),
    };

    [Fact]
    public void Les_rendus_de_controle_posent_ce_que_posent_les_regles()
    {
        // scripts/atelier/coteaux/poses.json (lu par apercu_coteaux.py pour docs/cartes/kit_coteaux_*.jpg) : chaque pièce d'un lieu est celle
        // des règles, et aucune pièce des règles dans le rectangle du lieu n'y manque ; l'autel de l'Aube est celui de l'Envers.
        // Pour refaire le fichier après un changement des règles : EDS_COTEAUX_POSES=<chemin> dotnet test --filter Les_rendus_de_controle (il
        // est alors écrit là, puis comparé comme d'habitude à celui du dépôt, que l'on remplace à la main).
        AdventureMap whole = Whole(), envers = Envers();
        var all = CoteauxLooks.Layout(whole).ToList();
        SpaceObstacle altar = envers.Obstacles.Single(o => EnversLook.PieceFor(o.Id) == EnversPiece.DawnAltar);
        var altarBox = Box(altar);
        CoteauxProp dawn = CoteauxLooks.AltarFor(altar.Id, altarBox.X0, altarBox.Z0, altarBox.X1, altarBox.Z1, envers.ReliefClearings);
        if (Environment.GetEnvironmentVariable("EDS_COTEAUX_POSES") is string target && target.Length > 0) File.WriteAllText(target, PosesJson(all, dawn));
        using JsonDocument poses = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "coteaux", "poses.json")));
        var scenes = poses.RootElement.GetProperty("scenes").EnumerateArray().ToList();
        Assert.Equal(Scenes.Select(s => s.Nom).Append("autel_de_l_aube"), scenes.Select(s => s.GetProperty("nom").GetString()));
        var seen = new HashSet<string>();
        foreach (JsonElement scene in scenes)
        {
            string nom = scene.GetProperty("nom").GetString()!;
            double[] r = scene.GetProperty("rect").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            var inside = nom == "autel_de_l_aube" ? new List<CoteauxProp> { dawn } : all.Where(p => p.X >= r[0] && p.X <= r[2] && p.Z >= r[1] && p.Z <= r[3]).ToList();
            var pieces = scene.GetProperty("pieces").EnumerateArray().ToList();
            Assert.Equal(inside.Select(p => p.Id), pieces.Select(p => p.GetProperty("id").GetString()));
            Assert.NotEmpty(pieces);
            for (int i = 0; i < pieces.Count; i++)
            {
                seen.Add(inside[i].Model);
                Assert.Equal(inside[i].Model, pieces[i].GetProperty("modele").GetString());
                Assert.InRange(pieces[i].GetProperty("x").GetDouble(), inside[i].X - 0.002, inside[i].X + 0.002);
                Assert.InRange(pieces[i].GetProperty("z").GetDouble(), inside[i].Z - 0.002, inside[i].Z + 0.002);
                Assert.InRange(pieces[i].GetProperty("long").GetDouble(), inside[i].Along - 0.002, inside[i].Along + 0.002);
                Assert.InRange(pieces[i].GetProperty("travers").GetDouble(), inside[i].Across - 0.002, inside[i].Across + 0.002);
                Assert.InRange(pieces[i].GetProperty("haut").GetDouble(), inside[i].Height - 0.002, inside[i].Height + 0.002);
                Assert.InRange(pieces[i].GetProperty("lacet").GetDouble(), inside[i].Yaw - 0.002, inside[i].Yaw + 0.002);
                Assert.InRange(pieces[i].GetProperty("enfonce").GetDouble(), inside[i].Sink - 0.002, inside[i].Sink + 0.002);
            }
            Assert.True(File.Exists(Root("docs", "cartes", "kit_coteaux_" + nom + ".jpg")), nom);
        }
        // Les douze modèles se voient sur les rendus des lieux, et sur la planche.
        Assert.Equal(CoteauxLooks.Models.OrderBy(m => m, StringComparer.Ordinal), seen.OrderBy(m => m, StringComparer.Ordinal));
        Assert.True(File.Exists(Root("docs", "cartes", "kit_coteaux_modeles.jpg")));
    }

    private static string PosesJson(List<CoteauxProp> all, CoteauxProp dawn)
    {
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var json = new System.Text.StringBuilder("{\n \"scenes\": [\n");
        void Scene(string nom, double x0, double z0, double x1, double z1, List<CoteauxProp> inside, bool envers, bool last)
        {
            json.Append("  {\"nom\": \"" + nom + "\", \"rect\": [" + F(x0) + ", " + F(z0) + ", " + F(x1) + ", " + F(z1) + "]," + (envers ? " \"envers\": true," : "") + " \"pieces\": [\n");
            for (int k = 0; k < inside.Count; k++)
            {
                CoteauxProp p = inside[k];
                json.Append("   {\"id\": \"" + p.Id + "\", \"modele\": \"" + p.Model + "\", \"x\": " + F(p.X) + ", \"z\": " + F(p.Z) + ", \"long\": " + F(p.Along)
                    + ", \"travers\": " + F(p.Across) + ", \"haut\": " + F(p.Height) + ", \"lacet\": " + F(p.Yaw) + ", \"enfonce\": " + F(p.Sink) + "}" + (k + 1 < inside.Count ? "," : "") + "\n");
            }
            json.Append("  ]}" + (last ? "" : ",") + "\n");
        }
        foreach (var sc in Scenes)
            Scene(sc.Nom, sc.X0, sc.Z0, sc.X1, sc.Z1, all.Where(p => p.X >= sc.X0 && p.X <= sc.X1 && p.Z >= sc.Z0 && p.Z <= sc.Z1).ToList(), false, false);
        Scene("autel_de_l_aube", dawn.X - 9, dawn.Z - 6, dawn.X + 9, dawn.Z + 10, new List<CoteauxProp> { dawn }, true, true);
        json.Append(" ]\n}\n");
        return json.ToString();
    }

    [Fact]
    public void Geometrie_des_lacets_et_des_groupes()
    {
        // L'avant d'un modèle (+z) et son bout +x, tournés vers chacun des quatre côtés, puis relus.
        foreach ((int x, int z) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
        {
            Assert.Equal((x, z), CoteauxLooks.FacingOf(CoteauxLooks.FacingYaw(x, z)));
            (double ax, double az) = CoteauxLooks.AxisOf(CoteauxLooks.AxisYaw(x, z));
            Assert.Equal(x, ax, 9);
            Assert.Equal(z, az, 9);
            // Le bout +x est à droite de l'avant (vu de dessus, le lacet de Unity tourne dans le sens des aiguilles d'une montre).
            (double rx, double rz) = CoteauxLooks.AxisOf(CoteauxLooks.FacingYaw(x, z));
            Assert.Equal(z, rx, 9);
            Assert.Equal(-x, rz, 9);
        }
        Assert.Equal((0, 1), CoteauxLooks.FacingOf(360));
        Assert.Equal((-1, 0), CoteauxLooks.FacingOf(-90));
        Assert.Equal(350.0, CoteauxLooks.Turn(-10), 9);
        Assert.Equal(10.0, CoteauxLooks.Turn(370), 9);
        Assert.Equal(0.0, CoteauxLooks.Turn(360), 9);
        Assert.Equal("mur_enclos_bergers", CoteauxLooks.GroupOf("mur_enclos_bergers_est_nord", CoteauxLooks.ShepherdLabel));
        Assert.Equal("mur_enclos_bergers", CoteauxLooks.GroupOf("mur_enclos_bergers", CoteauxLooks.ShepherdLabel));
        Assert.Equal("haie_vigne_vignes", CoteauxLooks.GroupOf("haie_vigne_vignes_12", CoteauxLooks.VineLabel));
        Assert.Equal("mur_enclos_ailleurs", CoteauxLooks.GroupOf("mur_enclos_ailleurs", CoteauxLooks.ShepherdLabel));
        Assert.Throws<ArgumentNullException>(() => CoteauxLooks.GroupOf(null!, CoteauxLooks.ShepherdLabel));
    }

    [Fact]
    public void Unity_kit_branche_avec_son_repli()
    {
        string Unity(params string[] path) => File.ReadAllText(Root(new[] { "unity" }.Concat(path).ToArray()));
        string view = Unity("Assets", "EdS", "Game", "SpaceView.cs"), kit = Unity("Assets", "EdS", "Game", "SpaceView.Coteaux.cs");
        string cells = Unity("Assets", "EdS", "Game", "CellStreamView.cs"), style = Unity("Assets", "EdS", "Editor", "EdsStyle.cs");
        string styleKit = Unity("Assets", "EdS", "Editor", "EdsStyle.Coteaux.cs"), envers = Unity("Assets", "EdS", "Game", "SpaceView.Envers.cs");
        string cave = Unity("Assets", "EdS", "Game", "SpaceView.Cave.cs");
        // Après les pièces de l'Envers et l'eau, avant tout habit d'avant (modèle de l'atelier, muret, maison, tour, rocher).
        int at = view.IndexOf("if (CoteauxObstacle(obstacle, points)) return;", StringComparison.Ordinal);
        Assert.True(at > view.IndexOf("if (_envers && EnversObstacle(obstacle)) return;", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("OwnPiece(id, points)) return;", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("DryStoneWall(id, points);", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("Building(building, id, points);", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("StyleRules.RockFace(id) && QuarryFace(", StringComparison.Ordinal));
        // Jamais dans l'Envers ni dans un dessous ; repli par pièce ; partage avec les cases.
        Assert.Contains("if (_envers || _cave || _treeMap == null) return false;", kit);
        Assert.Contains("if (piece == CoteauxPiece.None || !CoteauxReady(piece)) return false;", kit);
        Assert.Contains("!CoteauxLooks.Inside(prop, window.Value)) continue;", kit);
        Assert.Contains("ready = model != null && CoteauxModel(model) != null;", kit);
        Assert.Contains("CoteauxLooks.Layout(whole, tier)", kit);
        Assert.Contains("if (CoteauxLooks.Occludes(prop)) AddModelOccluders(look);", kit);
        Assert.Contains("CoteauxLooks.DoorSide(prop));", kit);
        // Après les obstacles de la session : le reste de la fenêtre peinte (décor sans obstacle, obstacles absents de la session).
        Assert.Contains("CoteauxDecor(space, map);", view);
        Assert.Contains("if (_envers || _cave || map == null) return;", kit);
        Assert.Contains("CoteauxLooks.Beyond(layout, space.Obstacles, CoteauxWindow())", kit);
        Assert.Contains("if (CoteauxReady(prop.Piece)) CoteauxPlace(prop);", kit);
        // Les cases : pièces hors de la fenêtre, même repli, rien dans l'Envers ; une case peut n'avoir qu'elles.
        Assert.Contains("CoteauxLooks.ForCell(SpaceView.CoteauxLayout(_whole),", cells);
        Assert.Contains("if (SpaceView.CoteauxReady(prop.Piece)) result.Add(prop);", cells);
        Assert.Contains("coteaux.Count == 0", cells);   // une case peut n'avoir que les pièces des coteaux (avec celles des autres kits)
        Assert.Contains("SpaceView.CoteauxPose(null, prop, ground);", cells);
        Assert.Contains("if (_envers) return result;   // rien du kit dans l'Envers", cells);
        // L'autel de l'Aube : la seule pièce de l'Envers, avant l'ancien modèle et le bloc clair, qui restent le repli.
        int altar = envers.IndexOf("if (piece == EnversPiece.DawnAltar && CoteauxAltar(o, x0, z0, x1, z1)) return true;", StringComparison.Ordinal);
        Assert.True(altar > 0 && altar < envers.IndexOf("GameObject model = CryptModel(EnversLook.Folder, EnversLook.ModelFor(piece));", StringComparison.Ordinal));
        Assert.True(altar > envers.IndexOf("CaveGlow(o.Id, cx, cz,", StringComparison.Ordinal), "la lueur de l'autel reste");
        Assert.Contains("if (!CoteauxReady(CoteauxPiece.Altar) || !(x1 > x0) || !(z1 > z0)) return false;", kit);
        Assert.Contains("CoteauxLooks.AltarFor(o.Id, x0, z0, x1, z1, places)", kit);
        Assert.Contains("default:   // l'autel de l'Aube", envers);
        // Bornes d'un modèle mesurées une fois ; pas de recherche de collision pour un modèle qui n'en a pas ; aucune pose par image.
        Assert.Contains("if (!CoteauxShapes.TryGetValue(prop.Model, out shape))", kit);
        Assert.Contains("shape.Known = StyleLook.VisibleBounds(look, out b) && b.size.x > 0.01f", kit);
        Assert.Contains("if (shape.Colliders)", kit);
        // Une mise en place par carte : la zone courante et la zone préchargée ne se la disputent pas.
        Assert.Contains("if (CoteauxPlans.TryGetValue(whole, out plan) && plan.Tier == tier) return plan;", kit);
        Assert.Contains("CoteauxPlans[whole] = plan;", kit);
        // Changement de zone : ce qui dépend des modèles du kit est oublié avec eux.
        Assert.Contains("ForgetCoteaux();", cave);
        foreach (string cache in new[] { "CoteauxPieces.Clear();", "CoteauxShapes.Clear();", "CoteauxPlans.Clear();" }) Assert.Contains(cache, kit);
        Assert.DoesNotContain("Dictionary<string, GameObject>", kit);
        // L'éditeur pose les matières du kit, instanciées pour les modèles répétés.
        Assert.Contains("CoteauxPieces(notes);", style);
        Assert.Contains("OwnMaterial(path, notes);", styleKit);
        Assert.Contains("CoteauxLooks.Instanced(name)) material.enableInstancing = true;", styleKit);
    }
}
