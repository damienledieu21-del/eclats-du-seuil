using System.Globalization;
using System.Text.Json;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.4 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la vallée, de la forêt ») : le kit de la vallée, de la cascade et
/// de la forêt des Loups, règles pures (<see cref="ValleyLooks"/>) sur les vraies données des Vallons : chaque obstacle concerné a sa
/// pièce, les pans couvrent chaque falaise sans trou ni débord, cabanes, tanière et pierres des druides tiennent dans leur emprise, souches
/// et troncs couchés ne gênent ni sentier, ni obstacle, ni arbre, le pont ne se pose que sur un passage ouvert, la zone et les cases se
/// partagent les pièces sans double ni manque, les modèles sont dans <c>Resources/Vallee</c> à la taille de leur fiche, et le repli garde
/// l'habit d'avant.
/// </summary>
[Trait("Category", "World")]
public sealed class V3154ValleeForetTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3154_" + Guid.NewGuid().ToString("N"));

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

    private static List<(double X, double Z)> Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();

    private static (double X0, double Z0, double X1, double Z1) Box(SpaceObstacle o)
    {
        var p = Points(o);
        return (p.Min(q => q.X), p.Min(q => q.Z), p.Max(q => q.X), p.Max(q => q.Z));
    }

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    /// <summary>Les quatre coins au sol d'une pièce posée (son rectangle tourné de son lacet).</summary>
    private static List<(double X, double Z)> Corners(ValleyProp p)
    {
        (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
        double nx = -az, nz = ax;
        return new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }
            .Select(s => (p.X + s.Item1 * ax * p.Along / 2 + s.Item2 * nx * p.Across / 2, p.Z + s.Item1 * az * p.Along / 2 + s.Item2 * nz * p.Across / 2)).ToList();
    }

    private static bool Scattered(ValleyProp p) => p.Id.StartsWith("souche_foret/", StringComparison.Ordinal) || p.Id.StartsWith("tronc_foret/", StringComparison.Ordinal);

    [Fact]
    public void Chaque_obstacle_de_la_vallee_et_de_la_foret_recoit_sa_piece()
    {
        AdventureMap whole = Whole();
        var count = whole.Obstacles.GroupBy(o => ValleyLooks.PieceFor(o.Id)).ToDictionary(g => g.Key, g => g.Select(o => o.Id).ToList());
        Assert.Equal(new[] { "falaise_cascade", "falaise_collines", "falaise_crete" }, count[ValleyPiece.Cliff].OrderBy(i => i, StringComparer.Ordinal));
        Assert.Equal(new[] { "maison_cabane_du_pecheur_chute" }, count[ValleyPiece.FisherHut]);
        Assert.Equal(new[] { "maison_cabane_du_bucheron_foret" }, count[ValleyPiece.WoodcutterHut]);
        Assert.Equal(new[] { "riviere_vallee_pont_suspendu_chute" }, count[ValleyPiece.Bridge]);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => "bloc_taniere_foret_" + i), count[ValleyPiece.Den]);
        Assert.Equal(Enumerable.Range(1, 9).Select(i => "bloc_cercle_des_druides_foret_" + i), count[ValleyPiece.DruidStone]);
        Assert.False(count.ContainsKey(ValleyPiece.Stump));
        Assert.False(count.ContainsKey(ValleyPiece.Log));
        // Chaque pièce garde aussi son habit d'avant (le repli) : paroi de rochers, maison du catalogue, rocher, eau.
        Assert.All(count[ValleyPiece.Cliff], id => Assert.True(StyleRules.RockFace(id)));
        Assert.All(count[ValleyPiece.FisherHut].Concat(count[ValleyPiece.WoodcutterHut]), id => Assert.NotEqual(StyleBuilding.None, TownRules.BuildingFor(id)));
        Assert.All(count[ValleyPiece.Den].Concat(count[ValleyPiece.DruidStone]), id => Assert.Equal(StyleSlot.Rock, StyleRules.ForObstacle(id)));
        // Les modèles de chaque pièce sont du kit ; les onze servent.
        var used = new HashSet<string>();
        foreach (ValleyPiece piece in Enum.GetValues<ValleyPiece>())
        {
            var models = ValleyLooks.ModelsOf(piece);
            Assert.Equal(piece == ValleyPiece.None, models.Count == 0);
            Assert.All(models, m => Assert.Contains(m, ValleyLooks.Models));
            used.UnionWith(models);
        }
        Assert.Equal(ValleyLooks.Models.OrderBy(m => m, StringComparer.Ordinal), used.OrderBy(m => m, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("falaise_cascade", ValleyPiece.Cliff)]
    [InlineData("falaise", ValleyPiece.Cliff)]
    [InlineData("falaises_du_sud", ValleyPiece.None)]
    [InlineData("eboulement_nord", ValleyPiece.None)]
    [InlineData("frontdetaille", ValleyPiece.None)]
    [InlineData("maison_cabane_du_pecheur_chute", ValleyPiece.FisherHut)]
    [InlineData("maison_cabane_du_bucheron_foret", ValleyPiece.WoodcutterHut)]
    [InlineData("maison_pilotis_marais_1", ValleyPiece.None)]
    [InlineData("riviere_vallee_pont_suspendu_chute", ValleyPiece.Bridge)]
    [InlineData("riviere_vallee_amont_chute", ValleyPiece.None)]
    [InlineData("bloc_ancrage_pont_suspendu_chute_1", ValleyPiece.None)]
    [InlineData("bloc_rocher_chute_3", ValleyPiece.None)]
    [InlineData("bloc_taniere_foret_3", ValleyPiece.Den)]
    [InlineData("bloc_cercle_des_druides_foret_9", ValleyPiece.DruidStone)]
    [InlineData("bloc_statue_abbaye_1", ValleyPiece.None)]
    [InlineData("arbre_millenaire_foret", ValleyPiece.None)]
    [InlineData("", ValleyPiece.None)]
    [InlineData(null, ValleyPiece.None)]
    public void Piece_par_identifiant(string? id, ValleyPiece piece) => Assert.Equal(piece, ValleyLooks.PieceFor(id));

    [Fact]
    public void Les_pans_couvrent_chaque_falaise_sans_trou_ni_debord()
    {
        AdventureMap whole = Whole();
        GroundRelief relief = GroundRelief.For(whole);
        var counts = new Dictionary<string, int>();
        foreach (SpaceObstacle o in whole.Obstacles.Where(o => ValleyLooks.PieceFor(o.Id) == ValleyPiece.Cliff))
        {
            var points = Points(o);
            var f = ValleyLooks.FrameOf(points);
            var modules = ValleyLooks.CliffModules(o.Id, points);
            counts[o.Id] = modules.Count;
            Assert.Equal(Enumerable.Range(0, modules.Count).Select(i => o.Id + "/" + i), modules.Select(m => m.Id));
            Assert.All(modules, m => Assert.Equal(o.Id, m.Obstacle));
            Assert.All(modules, m => Assert.True(ValleyLooks.Occludes(m)));
            if (CragLooks.Covers(o.Id, points))
            {
                // V3.29.0 : une longue bande est une ligne de rochers (CragLooks) : pans et rochers ensemble, sur le relief, la couvrent d'un bout à l'autre et
                // de chaque côté, sans débord, sur chaque machine (V3290DefautsTests mesure en plus les vraies formes).
                foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Modest, DeviceTier.Phone })
                {
                    var pans = ValleyLooks.CliffModules(o.Id, points, tier);
                    (double From, double To) Span(ValleyProp m)
                    {
                        (double ax, double az) = ValleyLooks.AxisOf(m.Yaw);
                        double middle = m.X * f.DirX + m.Z * f.DirZ, half = (m.Along * Math.Abs(ax * f.DirX + az * f.DirZ) + m.Across * Math.Abs(ax * f.NormalX + az * f.NormalZ)) / 2;
                        return (middle - half - f.A0, middle + half - f.A0);
                    }
                    Assert.InRange(pans.Min(m => Span(m).From), -1e-3, 0.1);
                    Assert.InRange(pans.Max(m => Span(m).To), f.Length - 0.1, f.Length + 1e-3);
                    Assert.All(pans, m => Assert.All(Corners(m), c => Assert.InRange(c.X * f.NormalX + c.Z * f.NormalZ - f.Mid, -f.Depth / 2 - 1e-3, f.Depth / 2 + 1e-3)));
                    var stops = CragLooks.Stops(points, pans, CragLooks.Stones(o.Id, points, tier, (x, z) => relief.Height(x, z)), (x, z) => relief.Height(x, z));
                    Assert.Equal((int)(f.Length / 0.5) * 2 + 2, stops.Count);
                    Assert.All(stops, q => Assert.True(q.High >= CragLooks.LowestStop, FormattableString.Invariant($"{o.Id} ({tier}) à {q.U:0.0} m, côté {q.Side} : {q.High:0.00} m de roche")));
                }
                continue;
            }
            // Le long de la falaise : le premier pan part du bout de l'emprise, le dernier finit à l'autre bout, chacun pénètre le suivant.
            var along = modules.Select(m => m.X * f.DirX + m.Z * f.DirZ).ToList();
            Assert.Equal(f.A0, along[0] - modules[0].Along / 2, 6);
            Assert.Equal(f.A0 + f.Length, along[^1] + modules[^1].Along / 2, 6);
            for (int i = 1; i < modules.Count; i++)
            {
                Assert.True(along[i] > along[i - 1]);
                Assert.True(along[i] - along[i - 1] < modules[i].Along * 0.8, $"{o.Id} : trou entre les pans {i - 1} et {i}");
            }
            foreach (ValleyProp m in modules)
            {
                // En travers : toute l'épaisseur, centré ; les quatre coins dans l'emprise (une bande en biais reste en biais).
                Assert.Equal(f.Depth, m.Across, 6);
                Assert.Equal(f.Mid, m.X * f.NormalX + m.Z * f.NormalZ, 6);
                // (La crête est un parallélogramme aux bouts taillés en biais : ses deux pans de bout dépassent d'un coin de 1,5 m au plus.)
                bool end = m.Id == modules[0].Id || m.Id == modules[^1].Id;
                Assert.All(Corners(m), c => Assert.True(StyleRules.InsideDistance(c.X, c.Z, points) > (end && o.Id == "falaise_crete" ? -1.6 : -1e-6), $"{m.Id} déborde"));
                Assert.Contains(m.Model, new[] { ValleyLooks.CliffModel, ValleyLooks.ScreeCliffModel });
                double great = f.Depth >= ValleyLooks.GreatCliffDepth ? ValleyLooks.GreatCliffScale : 1.0;
                Assert.InRange(m.Height, ValleyLooks.CliffMinHeight * great * (1 - ValleyLooks.CliffJitter) - 1e-9, ValleyLooks.CliffMaxHeight * great * (1 + ValleyLooks.CliffJitter) + 1e-9);
                Assert.True(ValleyLooks.Occludes(m));
                // Le grand côté du pan suit la falaise (à un demi-tour près).
                (double ax, double az) = ValleyLooks.AxisOf(m.Yaw);
                Assert.Equal(1.0, Math.Abs(ax * f.DirX + az * f.DirZ), 9);
            }
            // Les deux variantes se voient partout : jamais trois pans pareils de suite.
            if (modules.Count >= 3)
            {
                Assert.Equal(2, modules.Select(m => m.Model).Distinct().Count());
                for (int i = 2; i < modules.Count; i++)
                    Assert.False(modules[i].Model == modules[i - 1].Model && modules[i].Model == modules[i - 2].Model, $"{o.Id} : trois pans pareils en {i}");
            }
            Assert.Contains(modules, m => m.Yaw != modules[0].Yaw);
        }
        // 1 302 m de collines, 786 m de crête en biais (V3.29.0 : pans inégaux et trouées, au lieu de 108 et 65 dalles), 60 m de grande paroi à la
        // cascade (pans plus longs et plus hauts).
        Assert.Equal(79, counts["falaise_collines"]);
        Assert.Equal(46, counts["falaise_crete"]);
        Assert.Equal(3, counts["falaise_cascade"]);
        var cascade = ValleyLooks.CliffModules("falaise_cascade", Points(whole.Obstacles.First(o => o.Id == "falaise_cascade")));
        var hills = ValleyLooks.CliffModules("falaise_collines", Points(whole.Obstacles.First(o => o.Id == "falaise_collines")));
        Assert.True(cascade.Min(m => m.Height) > hills.Max(m => m.Height), "la paroi de la cascade domine les autres falaises");
        // Sur un téléphone, moins de pans (la bande reste couverte : plus haut).
        Assert.Equal(58, ValleyLooks.CliffModules("falaise_collines", Points(whole.Obstacles.First(o => o.Id == "falaise_collines")), DeviceTier.Phone).Count);
    }

    [Fact]
    public void Frontieres_des_falaises()
    {
        var square = new List<(double X, double Z)> { (0, 0), (30, 0), (30, 6), (0, 6) };
        Assert.Empty(ValleyLooks.CliffModules("eboulement_nord", square));   // pas une falaise
        Assert.Empty(ValleyLooks.CliffModules("falaise_x", new List<(double X, double Z)>()));
        Assert.Empty(ValleyLooks.CliffModules("falaise_x", new List<(double X, double Z)> { (0, 0), (1, 0) }));
        Assert.Empty(ValleyLooks.CliffModules("falaise_x", new List<(double X, double Z)> { (0, 0), (5, 0), (10, 0) }));   // sans épaisseur
        // Une falaise plus courte qu'un pan : un seul, de toute sa longueur.
        var one = ValleyLooks.CliffModules("falaise_x", new List<(double X, double Z)> { (0, 0), (4, 0), (4, 6), (0, 6) });
        Assert.Single(one);
        Assert.Equal(6.0, one[0].Along, 9);   // le grand côté de l'emprise (6 m, suivant z)
        Assert.Equal(4.0, one[0].Across, 9);
        // Plafond du nombre de pans.
        var huge = ValleyLooks.CliffModules("falaise_x", new List<(double X, double Z)> { (0, 0), (100000, 0), (100000, 6), (0, 6) });
        Assert.Equal(ValleyLooks.MaxCliffModules, huge.Count);
        Assert.Equal(100000.0, huge[^1].X + huge[^1].Along / 2, 6);
        // Variante : la même à chaque appel, tirée de l'identifiant ; rang négatif refusé.
        Assert.Equal(Enumerable.Range(0, 40).Select(i => ValleyLooks.CliffVariant("falaise_x", i)), Enumerable.Range(0, 40).Select(i => ValleyLooks.CliffVariant("falaise_x", i)));
        Assert.NotEqual(Enumerable.Range(0, 40).Select(i => ValleyLooks.CliffVariant("falaise_x", i)), Enumerable.Range(0, 40).Select(i => ValleyLooks.CliffVariant("falaise_y", i)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ValleyLooks.CliffVariant("falaise_x", -1));
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.FrameOf(null!));
        // Rochers des cases : ceux d'une falaise sont remplacés, pas ceux de l'éboulement ni du front de taille.
        Assert.True(ValleyLooks.CliffRock("falaise_crete/12"));
        Assert.False(ValleyLooks.CliffRock("eboulement_nord/3"));
        Assert.False(ValleyLooks.CliffRock("frontdetaille/0"));
        Assert.False(ValleyLooks.CliffRock(null));
        Assert.False(ValleyLooks.CliffRock(""));
    }

    [Fact]
    public void Mise_en_place_deterministe_et_noms_uniques()
    {
        AdventureMap whole = Whole();
        var a = ValleyLooks.Layout(whole);
        var b = ValleyLooks.Layout(whole);
        Assert.Equal(a.Select(Text), b.Select(Text));
        Assert.Equal(a.Count, a.Select(p => p.Id).Distinct().Count());
        Assert.All(a, p => Assert.Contains(p.Model, ValleyLooks.ModelsOf(p.Piece)));
        Assert.All(a, p => Assert.True(p.Along > 0 && p.Across > 0 && p.Height > 0 && p.Sink >= 0 && p.Yaw >= 0 && p.Yaw < 360, p.Id));
        Assert.DoesNotContain(a, p => p.Piece == ValleyPiece.Bridge);   // le pont dépend de son passage
        var count = a.GroupBy(p => p.Model).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(128, count[ValleyLooks.CliffModel] + count[ValleyLooks.ScreeCliffModel]);
        Assert.Equal(1, count[ValleyLooks.FisherHutModel]);
        Assert.Equal(1, count[ValleyLooks.WoodcutterHutModel]);
        Assert.Equal(1, count[ValleyLooks.DenModel]);
        Assert.Equal(4, count[ValleyLooks.DenRockModel]);
        Assert.Equal(6, count[ValleyLooks.StoneModel]);
        Assert.Equal(3, count[ValleyLooks.BrokenStoneModel]);
        Assert.True(count[ValleyLooks.StumpModel] > 100 && count[ValleyLooks.LogModel] > 50, $"{count[ValleyLooks.StumpModel]} souches, {count[ValleyLooks.LogModel]} troncs");
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.Layout(null!));
    }

    private static string Text(ValleyProp p) => FormattableString.Invariant(
        $"{p.Id}|{p.Obstacle}|{p.Piece}|{p.Model}|{p.X:R}|{p.Z:R}|{p.Along:R}|{p.Across:R}|{p.Height:R}|{p.Yaw:R}|{p.Sink:R}|{p.Lean:R}");

    [Fact]
    public void Cabanes_dans_leur_emprise_la_porte_vers_le_sentier()
    {
        AdventureMap whole = Whole();
        var layout = ValleyLooks.Layout(whole);
        foreach ((string id, string model) in new[] { ("maison_cabane_du_pecheur_chute", ValleyLooks.FisherHutModel), ("maison_cabane_du_bucheron_foret", ValleyLooks.WoodcutterHutModel) })
        {
            SpaceObstacle o = whole.Obstacles.First(x => x.Id == id);
            var box = Box(o);
            ValleyProp hut = Assert.Single(layout, p => p.Obstacle == id);
            Assert.Equal(model, hut.Model);
            Assert.Equal((box.X0 + box.X1) / 2, hut.X, 9);
            Assert.Equal((box.Z0 + box.Z1) / 2, hut.Z, 9);
            // Les deux emprises sont en long sur x : la porte regarde le nord ou le sud, le modèle tient dans l'emprise.
            Assert.True(box.X1 - box.X0 > box.Z1 - box.Z0);
            Assert.Contains(hut.Yaw, new[] { 0.0, 180.0 });
            Assert.True(hut.Along <= box.X1 - box.X0 + 1e-9 && hut.Across <= box.Z1 - box.Z0 + 1e-9);
            Assert.All(Corners(hut), c => Assert.True(StyleRules.InsideDistance(c.X, c.Z, Points(o)) > -1e-6));
            // Proportions : au plus HutStretch d'écart entre les trois échelles (pas de cabane écrasée).
            var sheet = ValleyLooks.SizeOf(model);
            double[] k = { hut.Along / sheet.Long, hut.Across / sheet.Short, hut.Height / sheet.Height };
            Assert.True(k.Max() / k.Min() <= ValleyLooks.HutStretch + 1e-9, $"{id} : {k.Max() / k.Min():0.00}");
            Assert.InRange(k.Min(), 0.9, 1.1);   // la fiche est à la taille de l'emprise
            // La porte est du côté le plus proche d'un chemin.
            (int fx, int fz) = ValleyLooks.FacingOf(hut.Yaw);
            double cx = (box.X0 + box.X1) / 2, front = TownRules.RoadAt(cx, fz > 0 ? box.Z1 + 1 : box.Z0 - 1, whole.Roads).Edge;
            double back = TownRules.RoadAt(cx, fz > 0 ? box.Z0 - 1 : box.Z1 + 1, whole.Roads).Edge;
            Assert.Equal(0, fx);
            Assert.True(front <= back + 1e-9, $"{id} : porte à {front:0.0} m du chemin, dos à {back:0.0} m");
        }
        // Sans route : la porte au sud (ou à l'ouest pour une emprise en long sur z).
        Assert.Equal(180.0, ValleyLooks.Hut("a", ValleyPiece.FisherHut, ValleyLooks.FisherHutModel, 0, 0, 5, 4, null).Yaw);
        Assert.Equal(270.0, ValleyLooks.Hut("a", ValleyPiece.FisherHut, ValleyLooks.FisherHutModel, 0, 0, 4, 5, Array.Empty<StyleRoad>()).Yaw);
        Assert.Equal((0, 1), ValleyLooks.FacingOf(0));
        Assert.Equal((1, 0), ValleyLooks.FacingOf(90));
        Assert.Equal((0, -1), ValleyLooks.FacingOf(180));
        Assert.Equal((-1, 0), ValleyLooks.FacingOf(270));
        Assert.Equal((0, 1), ValleyLooks.FacingOf(360));
        // Une emprise bien plus grande que la fiche : la cabane grandit sans se déformer au-delà de HutStretch, et reste au centre.
        ValleyProp big = ValleyLooks.Hut("a", ValleyPiece.WoodcutterHut, ValleyLooks.WoodcutterHutModel, 0, 0, 12, 30, null);
        Assert.True(big.Along <= 30 && big.Across <= 12);
        Assert.Equal(6.0, big.X, 9);
        Assert.Equal(15.0, big.Z, 9);
    }

    [Fact]
    public void Taniere_la_gueule_au_fond_tournee_vers_l_ouverture()
    {
        AdventureMap whole = Whole();
        var den = ValleyLooks.Layout(whole).Where(p => p.Piece == ValleyPiece.Den).ToList();
        Assert.Equal(5, den.Count);
        ValleyProp mouth = Assert.Single(den, p => p.Model == ValleyLooks.DenModel);
        Assert.Equal("bloc_taniere_foret_3", mouth.Obstacle);   // le bloc du milieu du fer à cheval
        Assert.Equal(180.0, mouth.Yaw);   // ouvert au sud (docs/MONDE.md)
        foreach (ValleyProp p in den)
        {
            SpaceObstacle o = whole.Obstacles.First(x => x.Id == p.Obstacle);
            var box = Box(o);
            // Chaque rocher remplit son emprise exactement (aucun rocher là où l'on marche, aucun vide dans le fer à cheval).
            var corners = Corners(p);
            Assert.Equal(box.X0, corners.Min(c => c.X), 6);
            Assert.Equal(box.X1, corners.Max(c => c.X), 6);
            Assert.Equal(box.Z0, corners.Min(c => c.Z), 6);
            Assert.Equal(box.Z1, corners.Max(c => c.Z), 6);
            Assert.InRange(p.Height, 2.8, ValleyLooks.SizeOf(p.Model).Height * ValleyLooks.DenMaxRise * 1.06 + 1e-9);
            Assert.True(p.Along >= p.Across || p.Model == ValleyLooks.DenModel);
        }
        Assert.Equal(3, ValleyLooks.NumberOf("bloc_taniere_foret_3"));
        Assert.Null(ValleyLooks.NumberOf("bloc_taniere_foret"));
        Assert.Null(ValleyLooks.NumberOf("bloc_taniere_foret_"));
        Assert.Null(ValleyLooks.NumberOf("bloc_3a"));
        Assert.Null(ValleyLooks.NumberOf(null));
        Assert.Null(ValleyLooks.NumberOf("bloc_12345678901"));
        Assert.Equal("bloc_taniere_foret", ValleyLooks.GroupOf("bloc_taniere_foret_3"));
        Assert.Equal("bloc_taniere", ValleyLooks.GroupOf("bloc_taniere"));
    }

    [Fact]
    public void Pierres_des_druides_tournees_vers_l_arbre_levees_ou_brisees()
    {
        AdventureMap whole = Whole();
        var stones = ValleyLooks.Layout(whole).Where(p => p.Piece == ValleyPiece.DruidStone).ToList();
        Assert.Equal(9, stones.Count);
        var tree = Box(whole.Obstacles.First(o => o.Id == "arbre_millenaire_foret"));
        double tx = (tree.X0 + tree.X1) / 2, tz = (tree.Z0 + tree.Z1) / 2;
        foreach (ValleyProp p in stones)
        {
            var box = Box(whole.Obstacles.First(o => o.Id == p.Obstacle));
            bool broken = ValleyLooks.NumberOf(p.Obstacle)!.Value % 3 == 0;
            Assert.Equal(broken, ValleyLooks.BrokenStone(p.Obstacle!));
            Assert.Equal(broken ? ValleyLooks.BrokenStoneModel : ValleyLooks.StoneModel, p.Model);
            // Dans son emprise quel que soit son lacet : pas plus large que le petit côté.
            double side = Math.Min(box.X1 - box.X0, box.Z1 - box.Z0);
            Assert.True(p.Along <= side + 1e-9 && p.Across <= side + 1e-9);
            Assert.Equal((box.X0 + box.X1) / 2, p.X, 9);
            if (broken) Assert.InRange(p.Height, 2.0, 2.8);
            else Assert.InRange(p.Height, ValleyLooks.StoneHeight * (1 - ValleyLooks.StoneJitter) - 1e-9, ValleyLooks.StoneHeight * (1 + ValleyLooks.StoneJitter) + 1e-9);
            Assert.Equal(!broken, ValleyLooks.Occludes(p));
            // L'avant de la pierre regarde l'arbre millénaire, au centre du cercle (à 12 degrés près : le centre des neuf pierres).
            double yaw = p.Yaw * Math.PI / 180, fx = Math.Sin(yaw), fz = Math.Cos(yaw), d = Math.Sqrt((tx - p.X) * (tx - p.X) + (tz - p.Z) * (tz - p.Z));
            Assert.True((fx * (tx - p.X) + fz * (tz - p.Z)) / d > Math.Cos(12 * Math.PI / 180), p.Id);
        }
        Assert.Equal(3, stones.Count(p => p.Model == ValleyLooks.BrokenStoneModel));
        Assert.True(stones.Where(p => p.Model == ValleyLooks.StoneModel).Select(p => Math.Round(p.Height, 3)).Distinct().Count() >= 4, "les pierres levées n'ont pas toutes la même hauteur");
        // Sans numéro : le tirage de l'identifiant, toujours le même.
        Assert.Equal(ValleyLooks.BrokenStone("bloc_cercle_des_druides"), ValleyLooks.BrokenStone("bloc_cercle_des_druides"));
    }

    [Fact]
    public void Souches_et_troncs_couches_hors_des_sentiers_des_obstacles_et_des_arbres()
    {
        AdventureMap whole = Whole();
        var layout = ValleyLooks.Layout(whole);
        var decor = layout.Where(p => p.Obstacle == null).ToList();
        Assert.All(decor, p => Assert.True(p.Piece == ValleyPiece.Stump || p.Piece == ValleyPiece.Log));
        Assert.All(layout.Where(p => p.Obstacle != null), p => Assert.False(p.Piece == ValleyPiece.Stump || p.Piece == ValleyPiece.Log));
        var forests = whole.Places.Where(p => StyleRules.Key(p.Id).Contains("foret")).ToList();
        Assert.Contains(forests, p => p.Id == "foret_des_loups_profonde");
        var boxes = whole.Obstacles.Select(Box).ToList();
        foreach (ValleyProp p in decor)
        {
            // Ni sur un sentier, ni dans un obstacle (le moteur ne connaît pas ces pièces : on ne bute sur rien d'invisible, et rien de
            // visible ne se traverse là où un chemin passe).
            Assert.True(TownRules.RoadAt(p.X, p.Z, whole.Roads).Edge >= ValleyLooks.ScatterRoadGap, $"{p.Id} sur un chemin");
            double gap = Scattered(p) ? ValleyLooks.ScatterObstacleGap : ValleyLooks.YardGap;
            Assert.All(boxes, b => Assert.False(p.X > b.X0 - gap && p.X < b.X1 + gap && p.Z > b.Z0 - gap && p.Z < b.Z1 + gap, $"{p.Id} contre un obstacle"));
            // Proportions de la fiche (échelle unique), tailles raisonnables.
            var sheet = ValleyLooks.SizeOf(p.Model);
            Assert.Equal(p.Along / sheet.Long, p.Across / sheet.Short, 9);
            Assert.Equal(p.Along / sheet.Long, p.Height / sheet.Height, 9);
            Assert.InRange(p.Along / sheet.Long, 0.8, 1.25);
            Assert.False(ValleyLooks.Occludes(p));
            if (!forests.Any(f => p.X >= f.MinX && p.X <= f.MaxX && p.Z >= f.MinZ && p.Z <= f.MaxZ)) continue;
            // Dans un sous-bois : aucun arbre des nappes sur la pièce (le long de l'axe d'un tronc couché).
            (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
            double half = p.Piece == ValleyPiece.Log ? p.Along / 2 : 0;
            long c0 = (long)Math.Floor((p.X - 8) / CellDecor.ForestSpacing), r0 = (long)Math.Floor((p.Z - 8) / CellDecor.ForestSpacing);
            for (long r = r0; r <= r0 + 3; r++)
                for (long c = c0; c <= c0 + 3; c++)
                {
                    if (!(CellDecor.ForestSpot(c, r) is (double tx, double tz))) continue;
                    double t = Math.Max(-half, Math.Min(half, (tx - p.X) * ax + (tz - p.Z) * az));
                    double d = Math.Sqrt(Math.Pow(tx - p.X - ax * t, 2) + Math.Pow(tz - p.Z - az * t, 2));
                    Assert.True(d >= ValleyLooks.ScatterTreeGap, $"{p.Id} : un arbre à {d:0.00} m");
                }
        }
        // Le semis reste dans les lieux de forêt ; la cour du bûcheron et les abords de la tanière ont leurs pièces.
        Assert.All(decor.Where(Scattered), p => Assert.Contains(forests, f => p.X >= f.MinX && p.X <= f.MaxX && p.Z >= f.MinZ && p.Z <= f.MaxZ));
        var yard = decor.Where(p => p.Id.StartsWith("maison_cabane_du_bucheron_foret/", StringComparison.Ordinal)).ToList();
        Assert.Equal(5, yard.Count);
        Assert.Equal(3, yard.Count(p => p.Piece == ValleyPiece.Stump));
        var hut = Box(whole.Obstacles.First(o => o.Id == "maison_cabane_du_bucheron_foret"));
        Assert.All(yard, p => Assert.InRange(Math.Max(Math.Abs(p.X - (hut.X0 + hut.X1) / 2), Math.Abs(p.Z - (hut.Z0 + hut.Z1) / 2)), 3.0, 11.0));
        // Rien devant la porte : aucune pièce de la cour dans le couloir de 3 m devant la façade.
        (int _, int fz) = ValleyLooks.FacingOf(layout.First(p => p.Obstacle == "maison_cabane_du_bucheron_foret").Yaw);
        Assert.DoesNotContain(yard, p => Math.Abs(p.X - (hut.X0 + hut.X1) / 2) < 1.5 && (p.Z - (hut.Z0 + hut.Z1) / 2) * fz > 0);
        var around = decor.Where(p => p.Id.StartsWith("bloc_taniere_foret/", StringComparison.Ordinal)).ToList();
        Assert.Equal(4, around.Count);
        // Dehors : aucune pièce dans le fer à cheval (là où se tient la meute).
        var den = whole.Obstacles.Where(o => ValleyLooks.PieceFor(o.Id) == ValleyPiece.Den).Select(Box).ToList();
        Assert.DoesNotContain(around, p => p.X > den.Min(b => b.X0) && p.X < den.Max(b => b.X1) && p.Z > den.Min(b => b.Z0) - 6 && p.Z < den.Max(b => b.Z1));
        // Machines : rien du semis sur un téléphone (les cours restent), la moitié sur un PC modeste, toutes prises dans celles du PC fort.
        var phone = ValleyLooks.Layout(whole, DeviceTier.Phone);
        var modest = ValleyLooks.Layout(whole, DeviceTier.Modest);
        Assert.DoesNotContain(phone, Scattered);
        Assert.Equal(9, phone.Count(p => p.Obstacle == null));
        int full = decor.Count(Scattered), half2 = modest.Count(Scattered);
        Assert.InRange(half2, full * 35 / 100, full * 65 / 100);
        Assert.Subset(decor.Where(Scattered).Select(Text).ToHashSet(), modest.Where(Scattered).Select(Text).ToHashSet());
        Assert.Equal(0, ValleyLooks.ScatterShare(DeviceTier.Phone));
        Assert.Equal(100, ValleyLooks.ScatterShare(DeviceTier.Full));
    }

    [Fact]
    public void Le_pied_des_arbres_des_nappes_est_celui_des_cases()
    {
        // ForestSpot dit où les cases plantent les arbres des nappes : tous les arbres d'une case de la forêt profonde en viennent.
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        var spots = new HashSet<(long, long)>();
        for (long r = -400; r <= 400; r++)
            for (long c = -400; c <= 400; c++)
                if (CellDecor.ForestSpot(c, r) is (double x, double z)) spots.Add(((long)Math.Round(x * 1000), (long)Math.Round(z * 1000)));
        int clearings = Enumerable.Range(0, 600).Count(i => CellDecor.ForestSpot(i, 7 * i) is null);
        Assert.InRange(clearings, 60, 140);   // une maille sur six
        int trees = 0;
        foreach (RegionCell cell in grid.Cells)
        {
            double x0 = grid.OriginX + cell.Column * (double)RegionGrid.CellMeters, z0 = grid.OriginZ + cell.Row * (double)RegionGrid.CellMeters;
            if (x0 < -1400 || x0 > -700 || z0 < 500 || z0 > 900) continue;   // au cœur de la forêt profonde, sans bois (leurs arbres ont une autre grille)
            CellDecorSet set = CellDecor.For(whole, grid, cell);
            if (whole.Obstacles.Any(o => o.Id.StartsWith("bois", StringComparison.Ordinal) && Box(o).X1 > x0 && Box(o).X0 < x0 + 128 && Box(o).Z1 > z0 && Box(o).Z0 < z0 + 128)) continue;
            Assert.All(set.Trees, t => Assert.Contains(((long)Math.Round(t.X * 1000), (long)Math.Round(t.Z * 1000)), spots));
            trees += set.Trees.Count;
        }
        Assert.True(trees > 500, $"{trees} arbres comparés");
    }

    [Fact]
    public void Pont_suspendu_en_travers_du_passage_seulement_s_il_est_ouvert()
    {
        AdventureMap whole = Whole();
        SpaceObstacle passage = whole.Obstacles.First(o => o.Id == "riviere_vallee_pont_suspendu_chute");
        var points = Points(passage);
        var f = ValleyLooks.FrameOf(points);
        Assert.InRange(f.Depth, 2.9, 3.2);   // largeur de l'eau
        Assert.InRange(f.Length, 5.9, 6.2);   // largeur du passage, le long du courant
        ValleyProp bridge = ValleyLooks.BridgeFor(passage.Id, points);
        Assert.Equal(ValleyLooks.BridgeModel, bridge.Model);
        Assert.InRange(bridge.X - points.Average(p => p.X), -0.05, 0.05);
        Assert.InRange(bridge.Z - points.Average(p => p.Z), -0.05, 0.05);
        // En travers du courant, d'une rive à l'autre ; ses poteaux sur les berges, entre les quatre ancrages de pierre.
        (double ax, double az) = ValleyLooks.AxisOf(bridge.Yaw);
        Assert.Equal(0.0, ax * f.DirX + az * f.DirZ, 9);
        Assert.Equal(f.Depth + 2 * ValleyLooks.BridgeBank, bridge.Along, 9);
        var anchors = whole.Obstacles.Where(o => o.Id.StartsWith("bloc_ancrage_pont_suspendu", StringComparison.Ordinal)).Select(Box).ToList();
        Assert.Equal(4, anchors.Count);
        double reach = anchors.Max(b => Math.Abs(((b.X0 + b.X1) / 2 - bridge.X) * ax + ((b.Z0 + b.Z1) / 2 - bridge.Z) * az));
        Assert.InRange(bridge.Along / 2, reach - 1.0, reach + 1.0);
        // Aussi large que le passage (on marche sur toute sa largeur, au-dessus de l'eau) ; hauteur de la fiche ; planches au niveau des berges.
        var sheet = ValleyLooks.SizeOf(ValleyLooks.BridgeModel);
        double k = bridge.Along / sheet.Long;
        Assert.Equal(f.Length, bridge.Across, 9);
        Assert.All(points, p => Assert.True(Math.Abs((p.X - bridge.X) * f.DirX + (p.Z - bridge.Z) * f.DirZ) <= bridge.Across / 2 + 1e-6));
        Assert.Equal(sheet.Height * k, bridge.Height, 9);
        Assert.Equal(ValleyLooks.BridgeDeck * k - ValleyLooks.BridgeDeckRise, bridge.Sink, 9);
        Assert.InRange(ValleyLooks.BridgeDeckRise, 0.0, 0.05);
        Assert.False(ValleyLooks.Occludes(bridge) && bridge.Height - bridge.Sink >= ValleyLooks.OccluderHeight);
        // Fermé (l'obstacle est dans la session) : pas de pont. Ouvert et dans la fenêtre : le pont. Hors de la fenêtre : état inconnu, rien.
        (double, double, double, double) around = (500, 950, 600, 1050), far = (-300, -300, -100, -100);
        Assert.Empty(ValleyLooks.OpenBridges(whole.Obstacles, whole.Obstacles, around));
        var open = ValleyLooks.OpenBridges(whole.Obstacles, whole.Obstacles.Where(o => o.Id != passage.Id), around);
        Assert.Equal(Text(bridge), Text(Assert.Single(open)));
        Assert.Empty(ValleyLooks.OpenBridges(whole.Obstacles, whole.Obstacles.Where(o => o.Id != passage.Id), far));
        // Les gués ouverts ne font pas de pont.
        Assert.Empty(ValleyLooks.OpenBridges(whole.Obstacles.Where(o => o.Id != passage.Id), Array.Empty<SpaceObstacle>(), (-5000, -5000, 5000, 5000)));
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.OpenBridges(null!, whole.Obstacles, around));
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.OpenBridges(whole.Obstacles, null!, around));
        // Le lit creusé sous le pont est celui du passage ouvert, et de lui seul.
        Assert.Equal(new[] { passage.Id }, ValleyLooks.OpenPassages(whole.Obstacles, whole.Obstacles.Where(o => o.Id != passage.Id), around).Select(o => o.Id));
        Assert.Empty(ValleyLooks.OpenPassages(whole.Obstacles, whole.Obstacles, around));
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.OpenPassages(null!, whole.Obstacles, around));
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.OpenPassages(whole.Obstacles, null!, around));
    }

    /// <summary>
    /// La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge (<see cref="AdventureMap.WindowOf"/>), la vue pose sous sa
    /// fenêtre peinte (45 m de marge) et les cases le reste : sur les vraies données, pour des fenêtres à la cascade, sur la crête, à la
    /// tanière, au cercle des druides et chez le bûcheron, chaque pièce est posée une fois et une seule.
    /// </summary>
    [Fact]
    public void La_zone_et_les_cases_se_partagent_les_pieces_sans_double_ni_manque()
    {
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Phone })
        {
            var layout = ValleyLooks.Layout(whole, tier);
            var all = layout.Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal).ToList();
            IEnumerable<ValleyProp> Cells((double, double, double, double)? hole) => grid.Cells.SelectMany(c =>
            {
                double x0 = grid.OriginX + c.Column * (double)RegionGrid.CellMeters, z0 = grid.OriginZ + c.Row * (double)RegionGrid.CellMeters;
                return ValleyLooks.ForCell(layout, x0, z0, x0 + RegionGrid.CellMeters, z0 + RegionGrid.CellMeters, hole);
            });
            // Sans fenêtre : les cases posent tout, chaque pièce dans la case de son centre ; la zone seule aussi (aire d'un bloc).
            Assert.Equal(all, Cells(null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            Assert.Equal(all, ValleyLooks.ForZone(layout, null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            int beyondObstacles = 0, withSession = 0;
            foreach ((double sx, double sz) in new[] { (512.0, 960.0), (512.0, 1088.0), (-256.0, 1152.0), (-1280.0, 960.0), (-896.0, 704.0), (-640.0, 384.0), (384.0, 640.0), (-1024.0, 1100.0), (-1072.0, 704.0), (0.0, 0.0) })
            {
                const double margin = 45;
                CombatSpace session = AdventureMap.WindowOf(whole.Space, ((long)(sx * 10_000), (long)(sz * 10_000), (long)((sx + 128) * 10_000), (long)((sz + 128) * 10_000)));
                (double, double, double, double) covered = (session.Min.X.Raw / 10000.0 - margin, session.Min.Z.Raw / 10000.0 - margin,
                    session.Max.X.Raw / 10000.0 + margin, session.Max.Z.Raw / 10000.0 + margin);
                // Avec leur obstacle de la session (SpaceView.ValleyObstacle), puis le reste de la fenêtre (ValleyDecor), puis les cases.
                var present = session.Obstacles.Select(o => o.Id).ToHashSet();
                var zone = layout.Where(p => p.Obstacle != null && present.Contains(p.Obstacle) && ValleyLooks.Inside(p, covered)).ToList();
                var beyond = ValleyLooks.Beyond(layout, session.Obstacles, covered).ToList();
                var cells = Cells(covered).ToList();
                Assert.Equal(all, zone.Concat(beyond).Concat(cells).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.Equal(zone.Concat(beyond).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal),
                    ValleyLooks.ForZone(layout, covered).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.All(beyond, p => Assert.True(p.Obstacle == null || !present.Contains(p.Obstacle)));
                Assert.All(cells, p => Assert.False(ValleyLooks.Inside(p, covered)));
                beyondObstacles += beyond.Count(p => p.Obstacle != null);
                withSession += zone.Count;
            }
            Assert.True(withSession > 30, $"{withSession} pièces posées avec leur obstacle");
            Assert.True(beyondObstacles > 0, "aucune fenêtre ne laisse de pièce entre la session et la fenêtre peinte");
        }
        // Les rochers des parois que les cases posaient sur les falaises sont ceux que le kit remplace ; les autres parois gardent les leurs.
        var rocks = grid.Cells.SelectMany(c => CellDecor.For(whole, grid, c).Rocks).ToList();
        Assert.True(rocks.Count(r => ValleyLooks.CliffRock(r.Id)) > 500);
        Assert.Contains(rocks, r => !ValleyLooks.CliffRock(r.Id));
        Assert.All(rocks.Where(r => r.Id.StartsWith("falaise", StringComparison.Ordinal)), r => Assert.True(ValleyLooks.CliffRock(r.Id)));
        Assert.All(rocks.Where(r => !r.Id.StartsWith("falaise", StringComparison.Ordinal)), r => Assert.False(ValleyLooks.CliffRock(r.Id)));
        Assert.Throws<ArgumentNullException>(() => { ValleyLooks.ForZone(null!, null); });
        Assert.Throws<ArgumentNullException>(() => { ValleyLooks.ForCell(null!, 0, 0, 1, 1, null); });
        Assert.Throws<ArgumentNullException>(() => { ValleyLooks.Beyond(Array.Empty<ValleyProp>(), null!, null); });
    }

    [Fact]
    public void Modeles_presents_dans_Resources_a_la_taille_des_fiches()
    {
        Assert.Equal(11, ValleyLooks.Models.Count);
        Assert.Equal(11, ValleyLooks.Models.Distinct().Count());
        Assert.Equal("Vallee/", ValleyLooks.Folder);
        Assert.EndsWith("Resources/" + ValleyLooks.Folder.TrimEnd('/'), ValleyLooks.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(ValleyLooks.AssetFolder.Split('/')).ToArray());
        foreach (string model in ValleyLooks.Models)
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
        var expected = ValleyLooks.Models.SelectMany(m => new[] { m + ".fbx", m + "_couleur.jpg", m + "_normale.png" }).OrderBy(f => f, StringComparer.Ordinal);
        Assert.Equal(expected, Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        // Fiches de l'atelier (V01 à V11, dans l'ordre des règles) et mesures des modèles finis : les tailles des règles sont les mesures.
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "vallee", "modeles.json")));
        using JsonDocument measures = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "vallee", "mesures.json")));
        var list = sheets.RootElement.GetProperty("modeles").EnumerateArray().ToList();
        Assert.Equal(ValleyLooks.Models, list.Select(m => m.GetProperty("nom").GetString()));
        Assert.Equal(Enumerable.Range(1, 11).Select(i => "V" + i.ToString("00", CultureInfo.InvariantCulture)), list.Select(m => m.GetProperty("code").GetString()));
        Assert.Equal(ValleyLooks.Models, measures.RootElement.EnumerateObject().Select(p => p.Name));
        string style = sheets.RootElement.GetProperty("style").GetString()!;
        foreach (JsonElement sheet in list)
        {
            string name = sheet.GetProperty("nom").GetString()!;
            Assert.True(sheet.GetProperty("description").GetString()!.Length + 1 + style.Length <= 1024, name + " : description trop longue pour Tripo");
            JsonElement m = measures.RootElement.GetProperty(name);
            var size = ValleyLooks.SizeOf(name);
            var taille = m.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            Assert.Equal(taille, new[] { size.Long, size.Short, size.Height });
            Assert.True(size.Long >= size.Short, name + " : le grand côté d'abord");
            // Allégé au nombre de triangles de la fiche ; relief présent.
            Assert.InRange(m.GetProperty("triangles").GetInt32(), 500, sheet.GetProperty("alleger").GetInt32());
            Assert.True(m.GetProperty("relief").GetBoolean());
            // Le côté qui fixe l'échelle est celui de la fiche (le long côté, ou la hauteur d'une pierre levée) : aucun étirement.
            double asked = sheet.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ElementAt(sheet.TryGetProperty("echelle", out _) ? 2 : 0);
            Assert.InRange((sheet.TryGetProperty("echelle", out _) ? size.Height : size.Long) / asked, 0.97, 1.03);
        }
        Assert.Equal(ValleyLooks.BridgeDeck, measures.RootElement.GetProperty(ValleyLooks.BridgeModel).GetProperty("tablier").GetDouble());
        Assert.Equal((0.0, 0.0, 0.0), ValleyLooks.SizeOf("inconnu"));
        Assert.Equal((0.0, 0.0, 0.0), ValleyLooks.SizeOf(null));
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Vallee/falaise_vallee.fbx", "falaise_vallee")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Vallee\\souche_foret.FBX", "souche_foret")]
    [InlineData("Assets/EdS/Modeles/Resources/Vallee/falaise_vallee_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Vallee/inconnu.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Vallee/sous/falaise_vallee.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/falaise_vallee.fbx", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Nom_du_modele_d_un_fichier(string? path, string? name) => Assert.Equal(name, ValleyLooks.NameOf(path));

    [Fact]
    public void Les_rendus_de_controle_posent_ce_que_posent_les_regles()
    {
        // scripts/atelier/vallee/poses.json (lu par apercu_vallee.py pour docs/cartes/kit_vallee_*.jpg) : chaque pièce d'un lieu est celle
        // des règles, et aucune pièce des règles dans le rectangle du lieu n'y manque.
        // Pour refaire le fichier après un changement des règles : EDS_VALLEE_POSES=<chemin> dotnet test --filter Les_rendus_de_controle (il
        // est alors écrit là, puis comparé comme d'habitude à celui du dépôt, que l'on remplace à la main).
        AdventureMap whole = Whole();
        var all = ValleyLooks.Layout(whole).Concat(ValleyLooks.OpenBridges(whole.Obstacles, Array.Empty<SpaceObstacle>(), (-5000, -5000, 5000, 5000))).ToList();
        if (Environment.GetEnvironmentVariable("EDS_VALLEE_POSES") is string target && target.Length > 0) File.WriteAllText(target, PosesJson(whole, all));
        using JsonDocument poses = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "vallee", "poses.json")));
        var scenes = poses.RootElement.GetProperty("scenes").EnumerateArray().ToList();
        Assert.Equal(new[] { "cascade", "cabane_du_pecheur", "pont_suspendu", "taniere_de_la_meute", "cabane_du_bucheron", "cercle_des_druides", "falaise_des_collines" },
            scenes.Select(s => s.GetProperty("nom").GetString()));
        foreach (JsonElement scene in scenes)
        {
            double[] r = scene.GetProperty("rect").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            var inside = all.Where(p => p.X >= r[0] && p.X <= r[2] && p.Z >= r[1] && p.Z <= r[3]).ToList();
            var pieces = scene.GetProperty("pieces").EnumerateArray().ToList();
            Assert.Equal(inside.Select(p => p.Id), pieces.Select(p => p.GetProperty("id").GetString()));
            Assert.NotEmpty(pieces);
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.Equal(inside[i].Model, pieces[i].GetProperty("modele").GetString());
                Assert.InRange(pieces[i].GetProperty("x").GetDouble(), inside[i].X - 0.002, inside[i].X + 0.002);
                Assert.InRange(pieces[i].GetProperty("z").GetDouble(), inside[i].Z - 0.002, inside[i].Z + 0.002);
                Assert.InRange(pieces[i].GetProperty("long").GetDouble(), inside[i].Along - 0.002, inside[i].Along + 0.002);
                Assert.InRange(pieces[i].GetProperty("travers").GetDouble(), inside[i].Across - 0.002, inside[i].Across + 0.002);
                Assert.InRange(pieces[i].GetProperty("haut").GetDouble(), inside[i].Height - 0.002, inside[i].Height + 0.002);
                Assert.InRange(pieces[i].GetProperty("lacet").GetDouble(), inside[i].Yaw - 0.002, inside[i].Yaw + 0.002);
                Assert.InRange(pieces[i].GetProperty("enfonce").GetDouble(), inside[i].Sink - 0.002, inside[i].Sink + 0.002);
            }
            // Les éboulis des crêtes du lieu, s'il en a.
            var scree = Scree(whole, r[0], r[1], r[2], r[3]);
            Assert.Equal(scree.Count > 0, scene.TryGetProperty("eboulis", out JsonElement eboulis));
            if (scree.Count > 0)
            {
                var rows = eboulis.EnumerateArray().Select(v => v.EnumerateArray().Select(c => c.GetDouble()).ToArray()).ToList();
                Assert.Equal(scree.Count, rows.Count);
                for (int i = 0; i < rows.Count; i++)
                    for (int c = 0; c < 7; c++) Assert.InRange(rows[i][c], scree[i][c] - 0.002, scree[i][c] + 0.002);
            }
            // La nappe de la chute d'eau du lieu (sommets x, y, z), s'il en a une.
            var falls = WaterfallLooks.Falls(whole.Obstacles, all).Where(f => f.FootX >= r[0] && f.FootX <= r[2] && f.FootZ >= r[1] && f.FootZ <= r[3]).ToList();
            Assert.Equal(falls.Count > 0, scene.TryGetProperty("nappe", out JsonElement nappe));
            if (falls.Count > 0)
            {
                var sheet = WaterfallLooks.Sheet(Assert.Single(falls), WaterfallLooks.Segments(DeviceTier.Full));
                var rows = nappe.EnumerateArray().Select(v => v.EnumerateArray().Select(c => c.GetDouble()).ToArray()).ToList();
                Assert.Equal(sheet.Count, rows.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    Assert.InRange(rows[i][0], sheet[i].X - 0.002, sheet[i].X + 0.002);
                    Assert.InRange(rows[i][1], sheet[i].Y - 0.002, sheet[i].Y + 0.002);
                    Assert.InRange(rows[i][2], sheet[i].Z - 0.002, sheet[i].Z + 0.002);
                }
            }
            Assert.True(File.Exists(Root("docs", "cartes", "kit_vallee_" + scene.GetProperty("nom").GetString() + ".jpg")));
        }
        Assert.True(File.Exists(Root("docs", "cartes", "kit_vallee_modeles.jpg")));
    }

    [Fact]
    public void Chute_d_eau_de_la_cascade_tiree_des_donnees()
    {
        AdventureMap whole = Whole();
        var layout = ValleyLooks.Layout(whole);
        Waterfall fall = Assert.Single(WaterfallLooks.Falls(whole.Obstacles, layout));
        // Une seule chute dans les Vallons : la rivière de la vallée contre la grande paroi de la cascade.
        Assert.Equal("falaise_cascade", fall.Cliff);
        Assert.Equal("riviere_vallee_amont_chute", fall.Water);
        var cliff = Box(whole.Obstacles.First(o => o.Id == "falaise_cascade"));
        var basin = Box(whole.Obstacles.First(o => o.Id == "riviere_vallee_bassin_chute"));
        // Sur la face sud de la falaise (celle du bassin), là où la rivière la touche ; elle tombe vers le sud.
        Assert.Equal(cliff.Z0, fall.Z, 6);
        Assert.Equal((0.0, -1.0), (fall.OutX, fall.OutZ));
        Assert.Equal((590.1 + 587.5) / 2, fall.X, 6);
        Assert.InRange(fall.X, basin.X0, basin.X1);   // au-dessus du bassin
        Assert.InRange(fall.Width, WaterfallLooks.MinWidth, WaterfallLooks.MaxWidth);
        Assert.Equal((590.1 - 587.5) * WaterfallLooks.Spread, fall.Width, 6);
        // Hauteur : celle du pan de falaise au-dessus, sous sa crête ; la lèvre dans la roche, le pied dans l'eau entre la paroi et le bassin.
        ValleyProp above = layout.Where(p => p.Obstacle == "falaise_cascade").OrderBy(p => Math.Abs(p.X - fall.X)).First();
        Assert.Equal((above.Height - above.Sink) * WaterfallLooks.LipShare, fall.Lip, 9);
        Assert.InRange(fall.Lip, 13.0, 19.0);
        Assert.Equal((cliff.Z1 - cliff.Z0) * WaterfallLooks.InsetShare, fall.Inset, 9);
        Assert.True(fall.Inset < (cliff.Z1 - cliff.Z0) / 2, "la lèvre reste du côté de la face");
        Assert.InRange(fall.FootZ, basin.Z1, cliff.Z0);
        var river = Points(whole.Obstacles.First(o => o.Id == fall.Water));
        Assert.True(StyleRules.InsideDistance(fall.FootX, fall.FootZ, river) > -2.5, "le pied de la chute est dans l'eau, ou à son bord");
        // Sans les pans du kit dans la mise en place, ou sans eau contre une falaise : aucune chute.
        Assert.Empty(WaterfallLooks.Falls(whole.Obstacles, Array.Empty<ValleyProp>()));
        Assert.Empty(WaterfallLooks.Falls(whole.Obstacles.Where(o => o.Id != fall.Water), layout));
        Assert.Throws<ArgumentNullException>(() => WaterfallLooks.Falls(null!, layout));
        Assert.Throws<ArgumentNullException>(() => WaterfallLooks.Falls(whole.Obstacles, null!));
        // Sur un téléphone (pans plus longs), la chute est à la même place.
        Waterfall phone = Assert.Single(WaterfallLooks.Falls(whole.Obstacles, ValleyLooks.Layout(whole, DeviceTier.Phone)));
        Assert.Equal((fall.X, fall.Z, fall.Width), (phone.X, phone.Z, phone.Width));
        // Zone ou case : une seule des deux la pose.
        RegionGrid grid = whole.Region!;
        foreach ((double, double, double, double)? hole in new (double, double, double, double)?[] { null, (500, 1000, 700, 1200), (0, 0, 100, 100), (500, 1000, 700, fall.FootZ) })
        {
            int cells = grid.Cells.Count(c =>
            {
                double x0 = grid.OriginX + c.Column * (double)RegionGrid.CellMeters, z0 = grid.OriginZ + c.Row * (double)RegionGrid.CellMeters;
                return WaterfallLooks.InCell(fall, x0, z0, x0 + RegionGrid.CellMeters, z0 + RegionGrid.CellMeters, hole);
            });
            Assert.Equal(1, cells + (hole.HasValue && WaterfallLooks.Inside(fall, hole.Value) ? 1 : 0));
        }
    }

    [Fact]
    public void Nappe_de_la_chute_en_arc_de_la_levre_au_pied()
    {
        var fall = new Waterfall("falaise_x", "riviere_x", 100, 50, 0, -1, 4, 16, 5, 1.2);
        foreach (int segments in new[] { 6, 10, 16 })
        {
            var sheet = WaterfallLooks.Sheet(fall, segments);
            var triangles = WaterfallLooks.Triangles(segments);
            Assert.Equal(3 * (segments + 1), sheet.Count);
            Assert.Equal(12 * segments, triangles.Count);
            Assert.All(triangles, i => Assert.InRange(i, 0, sheet.Count - 1));
            // La lèvre : à sa hauteur, en retrait dans la roche, transparente (l'eau sort de la falaise).
            Assert.All(sheet.Take(3), v => Assert.Equal(16.0, v.Y, 9));
            Assert.All(sheet.Take(3), v => Assert.Equal(55.0, v.Z, 9));
            Assert.All(sheet.Take(3), v => Assert.Equal(0.0, v.Alpha, 9));
            Assert.Equal(new[] { 98.0, 100.0, 102.0 }, sheet.Take(3).Select(v => v.X).OrderBy(x => x));
            // Le pied : au sol, devant la face, élargi, blanc d'écume.
            var foot = sheet.Skip(3 * segments).ToList();
            Assert.All(foot, v => Assert.Equal(0.0, v.Y, 9));
            Assert.Equal(new[] { 48.8, 48.5, 48.8 }, foot.Select(v => Math.Round(v.Z, 6)));   // le milieu bombé vers le large
            Assert.Equal(4 * (1 + WaterfallLooks.Widen), foot.Max(v => v.X) - foot.Min(v => v.X), 9);
            Assert.All(foot, v => Assert.Equal(1.0, v.White, 9));
            for (int i = 1; i <= segments; i++)
            {
                // Elle descend et s'éloigne de la falaise à chaque rang, de plus en plus raide ; la texture avance avec la longueur de l'arc.
                Assert.True(sheet[3 * i + 1].Y < sheet[3 * i - 2].Y);
                Assert.True(sheet[3 * i + 1].Z < sheet[3 * i - 2].Z);
                Assert.True(sheet[3 * i + 1].V > sheet[3 * i - 2].V);
                Assert.Equal(sheet[3 * i].V, sheet[3 * i + 2].V, 9);
                Assert.True(sheet[3 * i].Alpha < sheet[3 * i + 1].Alpha, "bords plus transparents que le milieu");
                Assert.InRange(sheet[3 * i + 1].Alpha, 0.0, 1.0);
                if (i > 1) Assert.True(sheet[3 * i - 2].Y - sheet[3 * i + 1].Y > sheet[3 * i - 5].Y - sheet[3 * i - 2].Y, "la chute s'accélère");
            }
            // Longueur de l'arc : plus que la hauteur, moins que hauteur + avancée ; en tours de texture.
            Assert.InRange(sheet[^1].V * WaterfallLooks.StreakMeters, 16.0, 16.0 + 6.2);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterfallLooks.Sheet(fall, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterfallLooks.Sheet(fall, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterfallLooks.Triangles(0));
        // Machines : version réduite sur téléphone (moins de rangs, brume légère, pas d'écume).
        Assert.True(WaterfallLooks.Segments(DeviceTier.Phone) < WaterfallLooks.Segments(DeviceTier.Modest) && WaterfallLooks.Segments(DeviceTier.Modest) < WaterfallLooks.Segments(DeviceTier.Full));
        Assert.True(WaterfallLooks.Mist(DeviceTier.Phone, fall).Max <= 8 && WaterfallLooks.Mist(DeviceTier.Full, fall).Max <= 30);
        Assert.True(WaterfallLooks.Mist(DeviceTier.Phone, fall).PerSecond < WaterfallLooks.Mist(DeviceTier.Modest, fall).PerSecond);
        Assert.Equal((0.0, 0), WaterfallLooks.Foam(DeviceTier.Phone));
        Assert.True(WaterfallLooks.Foam(DeviceTier.Full).Max > WaterfallLooks.Foam(DeviceTier.Modest).Max && WaterfallLooks.Foam(DeviceTier.Full).Max <= 48);
    }

    [Fact]
    public void Texture_de_la_chute_qui_defile_sans_couture()
    {
        const int w = 64, h = 128;
        var pixels = Enumerable.Range(0, w * h).Select(i => WaterfallLooks.Streak(i % w, i / w, w, h)).ToArray();
        Assert.Equal(pixels, Enumerable.Range(0, w * h).Select(i => WaterfallLooks.Streak(i % w, i / w, w, h)));   // toujours la même
        // Elle se répète de haut en bas (et de gauche à droite) : le défilement n'a pas de couture.
        for (int x = 0; x < w; x++)
        {
            Assert.Equal(WaterfallLooks.Streak(x, 0, w, h), WaterfallLooks.Streak(x, h, w, h));
            Assert.Equal(WaterfallLooks.Streak(x, 5, w, h), WaterfallLooks.Streak(x + w, 5 - h, w, h));
            Assert.True(Math.Abs(WaterfallLooks.Streak(x, 0, w, h) - WaterfallLooks.Streak(x, h - 1, w, h)) <= 40, "saut au raccord de la colonne " + x);
        }
        // Des filets : des colonnes claires et d'autres presque vides, chacune variant le long de sa course.
        Assert.True(pixels.Max() > 200 && pixels.Min() < 40);
        Assert.InRange(pixels.Average(p => (double)p), 60, 170);
        Assert.True(Enumerable.Range(0, w).Count(x => Enumerable.Range(0, h).Max(y => (int)pixels[y * w + x]) - Enumerable.Range(0, h).Min(y => (int)pixels[y * w + x]) > 30) > w / 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterfallLooks.Streak(0, 0, 0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaterfallLooks.Streak(0, 0, 8, 0));
        // Défilement : dans [0, 1[, périodique, vers le bas (le décalage décroît), sans saut hors du tour.
        Assert.Equal(0.0, WaterfallLooks.Scroll(0));
        double period = 1 / WaterfallLooks.ScrollPerSecond;
        for (double t = 0.01; t < 5; t += 0.037)
        {
            Assert.InRange(WaterfallLooks.Scroll(t), 0.0, 1.0);
            Assert.True(WaterfallLooks.Scroll(t) < 1.0);
            Assert.Equal(WaterfallLooks.Scroll(t), WaterfallLooks.Scroll(t + period), 6);
        }
        Assert.True(WaterfallLooks.Scroll(0.2) < WaterfallLooks.Scroll(0.1));
    }

    [Fact]
    public void Rochers_du_bassin_et_ancrages_du_pont_gardent_les_rochers_du_jeu()
    {
        // Autour du bassin de la cascade et aux quatre coins du pont : des obstacles « bloc… », habillés par un rocher du catalogue
        // (StyleSlot.Rock, comme les blocs de la carrière), pas par ce kit. (Les rendus de contrôle Blender les montrent en blocs gris.)
        AdventureMap whole = Whole();
        var blocks = whole.Obstacles.Where(o => o.Id.StartsWith("bloc_rocher_chute", StringComparison.Ordinal) || o.Id.StartsWith("bloc_ancrage_pont_suspendu", StringComparison.Ordinal)).ToList();
        Assert.Equal(10, blocks.Count);
        Assert.All(blocks, o => Assert.Equal(StyleSlot.Rock, StyleRules.ForObstacle(o.Id)));
        Assert.All(blocks, o => Assert.Equal(ValleyPiece.None, ValleyLooks.PieceFor(o.Id)));
    }

    private static readonly (string Nom, double X0, double Z0, double X1, double Z1)[] Scenes =
    {
        ("cascade", 545, 1040, 635, 1095), ("cabane_du_pecheur", 372, 680, 402, 706), ("pont_suspendu", 522, 980, 556, 1012),
        ("taniere_de_la_meute", -1200, 1045, -1160, 1080), ("cabane_du_bucheron", -538, 455, -502, 485), ("cercle_des_druides", -872, 758, -828, 802),
        ("falaise_des_collines", -700, 1262, -600, 1290),
    };

    /// <summary>V3.29.0 : les rochers d'éboulis des crêtes (<see cref="CragLooks"/>) dans le rectangle d'un lieu : x, z, demi-tailles, hauteur, lacet, enfoncement.</summary>
    private static List<double[]> Scree(AdventureMap whole, double x0, double z0, double x1, double z1) =>
        CragLooks.ForZone(CragLooks.Layout(whole), (x0, z0, x1, z1)).Select(s => new[] { s.X, s.Z, s.Rx, s.Rz, s.Height, s.Yaw, s.Sink }).ToList();

    private static string PosesJson(AdventureMap whole, List<ValleyProp> all)
    {
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var json = new System.Text.StringBuilder("{\n \"scenes\": [\n");
        for (int i = 0; i < Scenes.Length; i++)
        {
            var sc = Scenes[i];
            json.Append("  {\"nom\": \"" + sc.Nom + "\", \"rect\": [" + F(sc.X0) + ", " + F(sc.Z0) + ", " + F(sc.X1) + ", " + F(sc.Z1) + "],");
            foreach (Waterfall f in WaterfallLooks.Falls(whole.Obstacles, all).Where(f => f.FootX >= sc.X0 && f.FootX <= sc.X1 && f.FootZ >= sc.Z0 && f.FootZ <= sc.Z1))
                json.Append(" \"nappe\": [" + string.Join(", ", WaterfallLooks.Sheet(f, WaterfallLooks.Segments(DeviceTier.Full)).Select(v => "[" + F(v.X) + ", " + F(v.Y) + ", " + F(v.Z) + "]")) + "],");
            var scree = Scree(whole, sc.X0, sc.Z0, sc.X1, sc.Z1);
            if (scree.Count > 0) json.Append(" \"eboulis\": [" + string.Join(", ", scree.Select(r => "[" + string.Join(", ", r.Select(F)) + "]")) + "],");
            json.Append(" \"pieces\": [\n");
            var inside = all.Where(p => p.X >= sc.X0 && p.X <= sc.X1 && p.Z >= sc.Z0 && p.Z <= sc.Z1).ToList();
            for (int k = 0; k < inside.Count; k++)
            {
                ValleyProp p = inside[k];
                json.Append("   {\"id\": \"" + p.Id + "\", \"modele\": \"" + p.Model + "\", \"x\": " + F(p.X) + ", \"z\": " + F(p.Z) + ", \"long\": " + F(p.Along)
                    + ", \"travers\": " + F(p.Across) + ", \"haut\": " + F(p.Height) + ", \"lacet\": " + F(p.Yaw) + ", \"enfonce\": " + F(p.Sink) + "}" + (k + 1 < inside.Count ? "," : "") + "\n");
            }
            json.Append("  ]}" + (i + 1 < Scenes.Length ? "," : "") + "\n");
        }
        json.Append(" ]\n}\n");
        return json.ToString();
    }

    [Fact]
    public void Geometrie_des_lacets()
    {
        // À 0, le grand côté suit x et l'avant regarde +z ; le lacet tourne dans le sens de Unity (de +z vers +x).
        Assert.Equal(0.0, ValleyLooks.YawOf(1, 0), 9);
        Assert.Equal(270.0, ValleyLooks.YawOf(0, 1), 9);
        Assert.Equal(90.0, ValleyLooks.YawOf(0, -1), 9);
        foreach (double yaw in new[] { 0.0, 30.8, 90, 194.4, 270, 359 })
        {
            (double ax, double az) = ValleyLooks.AxisOf(yaw);
            Assert.Equal(1.0, ax * ax + az * az, 9);
            Assert.Equal(yaw, ValleyLooks.YawOf(ax, az), 6);
        }
        Assert.Equal(0.0, ValleyLooks.FacingYaw(0, 1));
        Assert.Equal(90.0, ValleyLooks.FacingYaw(1, 0));
        Assert.Equal(180.0, ValleyLooks.FacingYaw(0, -1));
        Assert.Equal(270.0, ValleyLooks.FacingYaw(-1, 0));
        Assert.Equal(350.0, ValleyLooks.Turn(-10), 9);
        Assert.Equal(10.0, ValleyLooks.Turn(730), 9);
        // Repère d'une bande en biais : la crête garde son sens et son épaisseur.
        var f = ValleyLooks.FrameOf(new List<(double X, double Z)> { (-200.6, 1277.2), (560.4, 1082.0), (561.9, 1087.8), (-199.1, 1283.0) });
        Assert.Equal(785.6, f.Length, 0);
        Assert.Equal(6.0, f.Depth, 1);
        Assert.True(f.DirX > 0 && f.DirZ < 0);
        Assert.Equal((1.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0), ValleyLooks.FrameOf(new List<(double X, double Z)>()));
    }

    // --- Relecture indépendante de la PR #355 -------------------------------------------------------------------------------------

    [Fact]
    public void Souches_et_troncs_laissent_degages_les_portes_les_points_surs_les_noeuds_et_les_secrets()
    {
        AdventureMap whole = Whole();
        var clear = ValleyLooks.KeepClear(whole);
        // Les vraies données en ont des centaines : places de jour des PNJ, points sûrs, ateliers, nœuds de récolte, portes, coffres et stèles.
        Assert.True(whole.ReliefClearings.Count > 50, $"{whole.ReliefClearings.Count} places dégagées");
        // (La carte de l'aire entière ne porte ni PNJ du moment ni secret à la surface : `Speakers` et `Secrets` y sont vides ; les places
        // de jour des PNJ sont dans les places dégagées.)
        Assert.True(whole.Doors.Count > 10, $"{whole.Doors.Count} portes");
        Assert.Empty(whole.Speakers);
        Assert.Equal(whole.ReliefClearings.Count + whole.Doors.Count + whole.Secrets.Count, clear.Count);
        Assert.All(whole.Doors, d => Assert.Contains((d.X, d.Z), clear));
        Assert.All(whole.Secrets, c => Assert.Contains((c.X, c.Z), clear));
        var forests = whole.Places.Where(p => StyleRules.Key(p.Id).Contains("foret")).ToList();
        int inForest = clear.Count(c => forests.Any(f => c.X >= f.MinX && c.X <= f.MaxX && c.Z >= f.MinZ && c.Z <= f.MaxZ));
        Assert.True(inForest > 5, $"{inForest} places à garder dégagées dans les forêts");
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Modest, DeviceTier.Phone })
        {
            var decor = ValleyLooks.Layout(whole, tier).Where(p => p.Obstacle == null).ToList();
            Assert.NotEmpty(decor);
            foreach (ValleyProp p in decor)
                foreach ((double x, double z) in clear)
                    Assert.True(Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) >= ValleyLooks.ScatterClearGap, $"{p.Id} à moins de 2,5 m de ({x:0.0} ; {z:0.0})");
        }
        // Les points sûrs de l'arbre millénaire (−843,5 ; 788) et du pied de la cascade (608,5 ; 1 071) sont de ces places.
        Assert.Contains(clear, c => Math.Abs(c.X + 843.5) < 0.01 && Math.Abs(c.Z - 788) < 0.01);
        Assert.Contains(clear, c => Math.Abs(c.X - 608.5) < 0.01 && Math.Abs(c.Z - 1071) < 0.01);
        Assert.Throws<ArgumentNullException>(() => ValleyLooks.KeepClear(null!));
    }

    [Fact]
    public void Les_arbres_de_la_zone_sous_sa_fenetre_sont_ceux_des_cases_et_aucune_piece_ne_les_touche()
    {
        // Sous la fenêtre de la zone, les grandes forêts sont dessinées par la vue de la zone (SpaceView.RegionForest) : ce sont les places
        // des cases (CellDecor.HoleTrees), donc des pieds de ForestSpot, dont souches et troncs s'écartent déjà.
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        var decor = ValleyLooks.Layout(whole).Where(p => p.Obstacle == null).ToList();
        int compared = 0;
        foreach ((double, double, double, double) hole in new[] { (-1100.0, 500.0, -750.0, 850.0), (-700.0, 300.0, -350.0, 650.0), (-1350.0, 900.0, -1000.0, 1250.0) })
        {
            List<CellTree> trees = CellDecor.HoleTrees(whole, grid, hole);
            Assert.NotEmpty(trees);
            foreach (CellTree t in trees)
            {
                long c = (long)Math.Floor(t.X / CellDecor.ForestSpacing), r = (long)Math.Floor(t.Z / CellDecor.ForestSpacing);
                bool nappe = CellDecor.ForestSpot(c, r) is (double sx, double sz) && Math.Abs(sx - t.X) < 1e-6 && Math.Abs(sz - t.Z) < 1e-6;
                if (!nappe) continue;   // un arbre d'un bois (obstacle « bois… ») : les pièces restent à 2 m de son emprise
                foreach (ValleyProp p in decor)
                {
                    if (Math.Abs(p.X - t.X) > 6 || Math.Abs(p.Z - t.Z) > 6) continue;
                    (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
                    double half = p.Piece == ValleyPiece.Log ? p.Along / 2 : 0, k = Math.Max(-half, Math.Min(half, (t.X - p.X) * ax + (t.Z - p.Z) * az));
                    double d = Math.Sqrt(Math.Pow(t.X - p.X - ax * k, 2) + Math.Pow(t.Z - p.Z - az * k, 2));
                    Assert.True(d >= ValleyLooks.ScatterTreeGap, $"{p.Id} : un arbre de la zone à {d:0.00} m");
                    compared++;
                }
            }
        }
        Assert.True(compared > 100, $"{compared} couples comparés");
    }

    [Fact]
    public void Cout_des_pans_de_falaise_en_occulteurs_sous_une_fenetre()
    {
        // Chaque pan (un seul maillage, un seul rendu) est un occulteur. Sous la fenêtre peinte la plus chargée (fenêtre de la session de
        // 256 m et 45 m de marge), il y en a au plus quelques dizaines : bien moins que les rochers de paroi d'avant (un tous les 3,2 m,
        // chacun avec son rocher de pied : deux occulteurs au moins par place).
        AdventureMap whole = Whole();
        var cliffs = ValleyLooks.Layout(whole).Where(p => p.Piece == ValleyPiece.Cliff).ToList();
        var rocks = whole.Obstacles.Where(o => ValleyLooks.PieceFor(o.Id) == ValleyPiece.Cliff)
            .SelectMany(o => StyleRules.RockFaceSpots(Points(o), -1e9, -1e9, 1e9, 1e9, 0)).Select(s => (s.X, s.Z)).ToList();
        int worst = 0, worstRocks = 0;
        for (double x = -1908; x < 2188; x += 64)
            for (double z = 800; z < 1458; z += 64)
            {
                (double, double, double, double) covered = (x - 64 - 45, z - 64 - 45, x + 128 + 64 + 45, z + 128 + 64 + 45);
                int n = cliffs.Count(p => ValleyLooks.Inside(p, covered));
                if (n <= worst) continue;
                worst = n;
                worstRocks = rocks.Count(r => r.X >= covered.Item1 && r.X <= covered.Item3 && r.Z >= covered.Item2 && r.Z <= covered.Item4);
            }
        Assert.InRange(worst, 20, 48);
        Assert.True(2 * worstRocks > 4 * worst, $"{worst} pans contre {2 * worstRocks} rochers d'avant");
        Assert.True(worst * 5000 <= 250_000, "triangles des falaises sous une fenêtre");
        // Modèles répétés : matière instanciée (comme les pièces du Bourg) ; pièces uniques non.
        Assert.Equal(new[] { ValleyLooks.CliffModel, ValleyLooks.ScreeCliffModel, ValleyLooks.DenRockModel, ValleyLooks.StoneModel, ValleyLooks.BrokenStoneModel,
            ValleyLooks.StumpModel, ValleyLooks.LogModel }, ValleyLooks.Models.Where(ValleyLooks.Instanced));
        Assert.False(ValleyLooks.Instanced(null));
    }

    [Fact]
    public void Un_passage_ouvert_du_pont_donne_un_lit_de_riviere_a_creuser()
    {
        AdventureMap whole = Whole();
        const string id = "riviere_vallee_pont_suspendu_chute";
        CombatSpace closed = AdventureMap.WindowOf(whole.Space, (5_120_000, 9_600_000, 6_400_000, 10_880_000));
        Assert.Contains(closed.Obstacles, o => o.Id == id);
        var open = new CombatSpace(closed.Min, closed.Max, closed.Obstacles.Where(o => o.Id != id));
        // Fermé : l'obstacle est de l'eau comme les autres, aucun lit de plus. Ouvert : son emprise est un lit à creuser, et un seul.
        Assert.Empty(ValleyLooks.PassageBeds(whole, closed, true));
        var bed = Assert.Single(ValleyLooks.PassageBeds(whole, open, true));
        Assert.Equal(id, bed.Id);
        Assert.Equal(Points(whole.Obstacles.First(o => o.Id == id)), bed.Points);
        // Le pont posé dessus couvre tout le lit creusé : on ne marche jamais au-dessus de l'eau à côté de lui.
        ValleyProp bridge = ValleyLooks.BridgeFor(bed.Id, bed.Points);
        var deck = Corners(bridge);
        Assert.All(bed.Points, p => Assert.True(StyleRules.InsideDistance(p.X, p.Z, deck) > -0.06, "un coin du lit dépasse du tablier"));
        // Sans le modèle du pont, pas de lit (la bande de terre d'avant reste : on ne marche pas au-dessus d'un trou).
        Assert.Empty(ValleyLooks.PassageBeds(whole, open, false));
        // Une fenêtre loin du pont ne sait rien de son passage : aucun lit. Sans carte ou sans session : aucun.
        CombatSpace far = AdventureMap.WindowOf(whole.Space, (0, 0, 1_280_000, 1_280_000));
        Assert.DoesNotContain(far.Obstacles, o => o.Id == id);
        Assert.Empty(ValleyLooks.PassageBeds(whole, far, true));
        Assert.Empty(ValleyLooks.PassageBeds(null, open, true));
        Assert.Empty(ValleyLooks.PassageBeds(whole, null, true));
    }

    [Fact]
    public void La_chute_finit_a_la_surface_de_l_eau_dessinee_et_gronde_a_son_pied()
    {
        // Zone, vraie eau : dans le lit creusé, sous le sol. Zone sans vraie eau : dessus du prisme. Case : nappe posée sur le relief.
        Assert.Equal(StyleRules.WaterLevel, WaterfallLooks.WaterSurface(false, true));
        Assert.True(StyleRules.WaterLevel < 0);
        Assert.Equal(0.12, WaterfallLooks.WaterSurface(false, false));
        Assert.Equal(0.03, WaterfallLooks.WaterSurface(true, false));
        Assert.Equal(0.03, WaterfallLooks.WaterSurface(true, true));
        AdventureMap whole = Whole();
        Waterfall fall = Assert.Single(WaterfallLooks.Falls(whole.Obstacles, ValleyLooks.Layout(whole)));
        var sound = WaterfallLooks.Sound(fall);
        Assert.InRange(sound.Near, 4.0, 8.0);
        Assert.InRange(sound.Far, 40.0, 70.0);   // on l'entend du point sûr du pied de la cascade (à 20 m), plus du pont suspendu (à 95 m)
        Assert.True(sound.Gain > 1 && sound.Pitch < 1);
        var small = WaterfallLooks.Sound(new Waterfall("falaise_x", "riviere_x", 0, 0, 0, -1, 3, 3, 2, 1.2));
        Assert.True(small.Far < sound.Far && small.Far >= 20);
    }

    [Fact]
    public void Unity_kit_branche_avec_son_repli()
    {
        string Unity(params string[] path) => File.ReadAllText(Root(new[] { "unity" }.Concat(path).ToArray()));
        string view = Unity("Assets", "EdS", "Game", "SpaceView.cs"), valley = Unity("Assets", "EdS", "Game", "SpaceView.Vallee.cs");
        string cells = Unity("Assets", "EdS", "Game", "CellStreamView.cs"), style = Unity("Assets", "EdS", "Editor", "EdsStyle.cs");
        string styleValley = Unity("Assets", "EdS", "Editor", "EdsStyle.Vallee.cs");
        string fallView = Unity("Assets", "EdS", "Game", "SpaceView.Cascade.cs"), flow = Unity("Assets", "EdS", "Game", "WaterfallFlow.cs");
        // Avant tout habit d'avant (eau, paroi de rochers, maison, rocher), après ceux de l'Envers.
        int at = view.IndexOf("if (ValleyObstacle(obstacle, points)) return;", StringComparison.Ordinal);
        Assert.True(at > view.IndexOf("if (_envers && EnversObstacle(obstacle)) return;", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("if (id.StartsWith(\"riviere\"))", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("StyleRules.RockFace(id) && QuarryFace(", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("Building(building, id, points);", StringComparison.Ordinal));
        // Jamais dans l'Envers ni dans un dessous ; repli par pièce ; le passage du pont reste de l'eau tant qu'il est fermé.
        Assert.Contains("if (_envers || _cave || _treeMap == null) return false;", valley);
        Assert.Contains("piece == ValleyPiece.Bridge || !ValleyReady(piece)) return false;", valley);
        Assert.Contains("!ValleyLooks.Inside(prop, window.Value)) continue;", valley);
        Assert.Contains("ready &= ValleyModel(models[i]) != null;", valley);
        Assert.Contains("ValleyLooks.Layout(whole, tier)", valley);
        Assert.Contains("if (ValleyLooks.Occludes(prop)) AddModelOccluders(look);", valley);
        // Après les obstacles de la session : le reste de la fenêtre peinte, les ponts des passages ouverts, la chute d'eau.
        Assert.Contains("ValleyDecor(space, map);", view);
        Assert.Contains("ValleyLooks.Beyond(layout, space.Obstacles, ValleyWindow())", valley);
        // Les lits à creuser et les ponts viennent de la même règle pure (ValleyLooks.PassageBeds), dans Rivers comme dans le décor.
        const string beds = "ValleyLooks.PassageBeds(map, space, ValleyReady(ValleyPiece.Bridge))";
        Assert.Contains(beds, view);
        Assert.Contains(beds, valley);
        Assert.True(view.IndexOf(beds, StringComparison.Ordinal) > view.IndexOf("List<List<Vector3>> Rivers(", StringComparison.Ordinal));
        Assert.Contains("ValleyPlace(ValleyLooks.BridgeFor(bed.Id, bed.Points));", valley);
        // Les cases : pièces hors de la fenêtre, même repli ; plus de rochers sur les falaises habillées ; la chute si son pied est chez elles.
        Assert.Contains("ValleyLooks.ForCell(SpaceView.ValleyLayout(_whole),", cells);
        Assert.Contains("valley.Count == 0", cells);   // une case peut n'avoir que les pièces de la vallée (avec celles des autres kits)
        Assert.Contains("if (cliffs && ValleyLooks.CliffRock(rock.Id)) continue;", cells);
        Assert.Contains("WaterfallLooks.InCell(fall,", cells);
        Assert.Contains("WaterfallLooks.WaterSurface(true, false)", cells);
        Assert.Contains("WaterfallLooks.WaterSurface(false, _rivers.Count > 0)", valley);
        Assert.Contains("WaterfallLooks.Inside(fall, window.Value)", valley);
        Assert.Contains("whole.Envers || !ValleyReady(ValleyPiece.Cliff)", fallView);
        Assert.Contains("WaterfallLooks.Sheet(fall, segments)", fallView);
        Assert.Contains("WaterfallLooks.Sound(fall)", fallView);
        // Bornes d'un modèle mesurées une fois ; pas de recherche de collision pour un modèle qui n'en a pas.
        Assert.Contains("if (!ValleyShapes.TryGetValue(prop.Model, out shape))", valley);
        Assert.Equal(1, valley.Split("StyleLook.VisibleBounds(").Length - 1);
        // Aucune pose dans une boucle d'image ; le défilement de la chute n'alloue rien et ses identifiants de propriété sont gardés.
        Assert.DoesNotContain("Update(", valley);
        Assert.DoesNotContain("Update(", fallView);
        Assert.Contains("Shader.PropertyToID(\"_MainTex\")", flow);
        string update = flow.Substring(flow.IndexOf("private void Update()", StringComparison.Ordinal));
        update = update.Substring(0, update.IndexOf("private void OnDestroy()", StringComparison.Ordinal));
        Assert.Contains("Water.SetTextureOffset(MainTex,", update);
        foreach (string banned in new[] { "new List", "new[]", "new Mesh", "GetComponent", "PropertyToID", "\"" })
            Assert.DoesNotContain(banned, update);
        // L'éditeur pose les matières du kit, instanciées pour les modèles répétés.
        Assert.Contains("ValleyPieces(notes);", style);
        Assert.Contains("OwnMaterial(path, notes);", styleValley);
        Assert.Contains("ValleyLooks.Instanced(name)) material.enableInstancing = true;", styleValley);
    }

    [Fact]
    public void Chute_gelee_regles_pures_bornees()
    {
        // Le taux de gel : la glace montrée bornée à [0, 1] ; absente (NaN) : la chute coule.
        Assert.Equal(0.0, WaterfallLooks.Freeze(double.NaN));
        Assert.Equal(0.0, WaterfallLooks.Freeze(-0.5));
        Assert.Equal(0.0, WaterfallLooks.Freeze(double.NegativeInfinity));
        Assert.Equal(0.4, WaterfallLooks.Freeze(0.4));
        Assert.Equal(1.0, WaterfallLooks.Freeze(1.0));
        Assert.Equal(1.0, WaterfallLooks.Freeze(7.0));
        Assert.Equal(1.0, WaterfallLooks.Freeze(double.PositiveInfinity));
        double previous = double.MaxValue, previousSpray = double.MaxValue, previousMix = -1, previousOpacity = 0;
        for (int i = 0; i <= 100; i++)
        {
            double f = i / 100.0;
            double speed = WaterfallLooks.FlowSpeed(f), spray = WaterfallLooks.Spray(f), rumble = WaterfallLooks.Rumble(f);
            var tint = WaterfallLooks.Tint(f);
            Assert.InRange(speed, 0.0, 1.0);
            Assert.InRange(spray, 0.0, 1.0);
            Assert.Equal(spray, rumble);
            Assert.True(speed <= previous && spray <= previousSpray, "décroissant : " + f);   // le gel ne fait que ralentir et éteindre
            Assert.True(spray <= speed + 1e-12, "la brume tombe avant la nappe : " + f);
            Assert.True(tint.Mix >= previousMix && tint.Opacity >= previousOpacity, "croissant : " + f);
            Assert.InRange(tint.Mix, 0.0, WaterfallLooks.IceMix);
            Assert.InRange(tint.Opacity, 1.0, WaterfallLooks.IceOpacity);
            (previous, previousSpray, previousMix, previousOpacity) = (speed, spray, tint.Mix, tint.Opacity);
        }
        // Qui coule : tout comme avant (vitesse et débit pleins, teinte sans effet). Gelée : figée, muette, glace bleu pâle plus opaque.
        Assert.Equal((1.0, 1.0, 1.0), (WaterfallLooks.FlowSpeed(0), WaterfallLooks.Spray(0), WaterfallLooks.Rumble(0)));
        var water = WaterfallLooks.Tint(0);
        Assert.Equal((0.0, 1.0), (water.Mix, water.Opacity));
        Assert.Equal((0.0, 0.0, 0.0), (WaterfallLooks.FlowSpeed(1), WaterfallLooks.Spray(1), WaterfallLooks.Rumble(1)));
        var ice = WaterfallLooks.Tint(1);
        Assert.True(ice.B >= ice.G && ice.G > ice.R && ice.R > 0.5, "bleu pâle");
        Assert.Equal((WaterfallLooks.IceMix, WaterfallLooks.IceOpacity), (ice.Mix, ice.Opacity));
        Assert.True(ice.Opacity > 1.0);
        // Valeur absente ou hors bornes : jamais de NaN, comme l'eau libre ou la glace pleine.
        Assert.Equal(1.0, WaterfallLooks.FlowSpeed(double.NaN));
        Assert.Equal(1.0, WaterfallLooks.Spray(double.NaN));
        Assert.Equal(0.0, WaterfallLooks.Tint(double.NaN).Mix);
        Assert.Equal(0.0, WaterfallLooks.Spray(2.5));
        Assert.Equal(WaterfallLooks.IceMix, WaterfallLooks.Tint(9).Mix);
        // Les débits de la brume et de l'écume, mis à l'échelle, sont nuls une fois gelée et entiers avant.
        var fall = new Waterfall("falaise_x", "riviere_x", 100, 50, 0, -1, 4, 16, 5, 1.2);
        Assert.Equal(WaterfallLooks.Mist(DeviceTier.Full, fall).PerSecond, WaterfallLooks.Mist(DeviceTier.Full, fall).PerSecond * WaterfallLooks.Spray(0));
        Assert.Equal(0.0, WaterfallLooks.Foam(DeviceTier.Full).PerSecond * WaterfallLooks.Spray(1));
    }

    [Fact]
    public void Chute_gelee_branchee_dans_unity_sans_allocation_ni_saut()
    {
        string Unity(params string[] path) => File.ReadAllText(Root(new[] { "unity" }.Concat(path).ToArray()));
        string flow = Unity("Assets", "EdS", "Game", "WaterfallFlow.cs"), fallView = Unity("Assets", "EdS", "Game", "SpaceView.Cascade.cs");
        string shader = Unity("Assets", "EdS", "Game", "Particule.shader"), mixer = Unity("Assets", "EdS", "Game", "SoundMixer.cs");
        string stubs = File.ReadAllText(Root("tests", "EdS.Unity.CompileCheck", "UnityApiStubs.cs"));
        // La glace montrée de la saison (0 sans saison montrée), passée par la règle pure ; identifiants gardés une fois.
        Assert.Contains("SeasonView.HasLook ? (float)WaterfallLooks.Freeze(SeasonView.Shown.Ice) : 0f", flow);
        Assert.Contains("Shader.PropertyToID(\"_Tint\")", flow);
        Assert.Contains("Shader.PropertyToID(\"_Opacity\")", flow);
        string update = flow.Substring(flow.IndexOf("private void Update()", StringComparison.Ordinal));
        update = update.Substring(0, update.IndexOf("private void OnDestroy()", StringComparison.Ordinal));
        // Le défilement suit un temps de flot accumulé (pas Time.time : aucun saut quand le gel change).
        Assert.Contains("_flowTime += Time.deltaTime * WaterfallLooks.FlowSpeed(freeze);", update);
        Assert.Contains("WaterfallLooks.Scroll(_flowTime)", update);
        Assert.DoesNotContain("Time.time", update);
        // Teinte écrite seulement à un changement ; particules et son seulement à un changement du gel.
        Assert.Contains("if (_tinted != freeze)", update);
        Assert.Contains("if (_frozen == freeze) return;", update);
        Assert.True(update.IndexOf("if (_tinted != freeze)", StringComparison.Ordinal) < update.IndexOf("Water.SetColor(Tint,", StringComparison.Ordinal));
        Assert.True(update.IndexOf("if (_frozen == freeze) return;", StringComparison.Ordinal) < update.IndexOf("Mist.emission", StringComparison.Ordinal));
        Assert.True(update.IndexOf("if (_frozen == freeze) return;", StringComparison.Ordinal) < update.IndexOf("SoundMixer.Retrack(", StringComparison.Ordinal));
        foreach (string banned in new[] { "new List", "new[]", "new Mesh", "GetComponent", "PropertyToID", "\"", "Find(" })
            Assert.DoesNotContain(banned, update);
        // La pose garde les systèmes de particules et la source du son, avec leur débit et leur volume de plein été.
        Assert.Contains("flow.Mist = FallPuffs(", fallView);
        Assert.Contains("flow.Foam = FallPuffs(", fallView);
        Assert.Contains("flow.Rumble = FallSound(", fallView);
        Assert.Contains("SoundMixer.Retrack(", flow);
        Assert.Contains("public static void Retrack(AudioSource source, float baseVolume)", mixer);
        // Le shader : propriétés neutres par défaut (les fumées ne changent pas), dans les deux rendus.
        Assert.Contains("_Tint (\"Teinte de remplacement (a : part)\", Color) = (1, 1, 1, 0)", shader);
        Assert.Contains("_Opacity (\"Multiple d'opacité\", Float) = 1", shader);
        Assert.Equal(2, shader.Split("lerp(rgb * input.color.rgb, _Tint.rgb, _Tint.a)").Length - 1);
        Assert.Equal(2, shader.Split("saturate(t.a * input.color.a * _Opacity)").Length - 1);
        Assert.Equal(2, shader.Split("float4 _Tint;").Length - 1);
        Assert.Equal(2, shader.Split("float _Opacity;").Length - 1);
        Assert.Contains("float _Opacity;\n            CBUFFER_END", shader.Replace("\r\n", "\n"));   // dans le tampon par matériau (lot SRP)
        // Les autres matériaux de ce shader ne reçoivent ni teinte ni opacité.
        foreach (string other in new[] { "Effects.cs", "StyleWeather.cs", "WorldMarkers.Campfire.cs" })
        {
            string text = Unity("Assets", "EdS", "Game", other);
            Assert.DoesNotContain("_Tint", text);
            Assert.DoesNotContain("_Opacity", text);
        }
        Assert.Contains("public void SetColor(int id, Color c)", stubs);
    }
}
