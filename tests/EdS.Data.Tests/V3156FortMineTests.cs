using System.Globalization;
using System.Text.Json;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.6 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la mine, du fort, des terres corrompues, des passages ») : le
/// kit de la mine en surface, du fort des bandits, des terres corrompues et des passages, règles pures (<see cref="FortMineLooks"/>) sur
/// les vraies données des Vallons : chaque obstacle concerné a sa pièce, les bâtiments tiennent dans leur emprise la porte vers la route,
/// les tours sont bornées en hauteur, les pierres levées regardent le centre du cercle, les tronçons couvrent chaque faille, l'arche
/// pose ses piliers sur ses deux obstacles, le pont s'avance au-dessus de la gorge, rails et wagonnets ne gênent ni place, ni porte, ni
/// obstacle, ni route, la zone et les cases se partagent les pièces sans double ni manque, les modèles sont dans
/// <c>Resources/FortMine</c> à la taille de leurs mesures, et le repli garde l'habit d'avant.
/// </summary>
[Trait("Category", "World")]
public sealed class V3156FortMineTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3156_" + Guid.NewGuid().ToString("N"));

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

    /// <summary>
    /// Fusion des kits de décembre 2026 (abbaye, lac, vallée, fort et mine, coteaux et collines) : aucun obstacle des Vallons n'est habillé par deux kits (chaque
    /// pièce n'est posée qu'une fois, par le premier kit qui la prend dans <c>SpaceView.ObstacleShape</c>).
    /// </summary>
    [Fact]
    public void Aucun_obstacle_n_est_habille_par_deux_kits()
    {
        AdventureMap whole = Whole();
        var twice = whole.Obstacles.Select(o => (o.Id, Kits: new[]
            {
                AbbeyLooks.HasModels(AbbeyLooks.PieceFor(o.Id)) ? "abbaye" : null,
                LakeLooks.PieceFor(o.Id) != LakePiece.None ? "lac" : null,
                ValleyLooks.PieceFor(o.Id) != ValleyPiece.None ? "vallée" : null,
                FortMineLooks.PieceFor(o.Id) != FortMinePiece.None ? "fort et mine" : null,
                CoteauxLooks.PieceFor(o.Id) != CoteauxPiece.None ? "coteaux et collines" : null,   // V3.15.5
            }.Where(k => k != null).ToList()))
            .Where(o => o.Kits.Count > 1).Select(o => o.Id + " : " + string.Join(", ", o.Kits)).ToList();
        Assert.Empty(twice);
        Assert.Contains(whole.Obstacles, o => FortMineLooks.PieceFor(o.Id) != FortMinePiece.None);
        Assert.Contains(whole.Obstacles, o => ValleyLooks.PieceFor(o.Id) != ValleyPiece.None);
    }

    private static List<(double X, double Z)> Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();

    private static (double X0, double Z0, double X1, double Z1) Box(SpaceObstacle o)
    {
        var p = Points(o);
        return (p.Min(q => q.X), p.Min(q => q.Z), p.Max(q => q.X), p.Max(q => q.Z));
    }

    /// <summary>Une carte d'essai : des obstacles carrés (identifiant, centre, côté) et des routes, sur une aire de 400 m.</summary>
    private static AdventureMap Map(IEnumerable<(string Id, double X, double Z, double Side)> blocks, params StyleRoad[] roads)
    {
        static GroundVector V(double x, double z) => new(Fixed.FromRaw((long)Math.Round(x * 10_000)), Fixed.FromRaw((long)Math.Round(z * 10_000)));
        var obstacles = blocks.Select(b => new SpaceObstacle(b.Id, new[] { V(b.X - b.Side / 2, b.Z - b.Side / 2), V(b.X + b.Side / 2, b.Z - b.Side / 2),
            V(b.X + b.Side / 2, b.Z + b.Side / 2), V(b.X - b.Side / 2, b.Z + b.Side / 2) }));
        return new AdventureMap(new CombatSpace(V(-200, -200), V(200, 200), obstacles), Array.Empty<MapPlace>(), roads);
    }

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    /// <summary>Les quatre coins au sol d'une pièce posée (son rectangle tourné de son lacet).</summary>
    private static List<(double X, double Z)> Corners(FortMineProp p)
    {
        (double ax, double az) = FortMineLooks.AxisOf(p.Yaw);
        double nx = -az, nz = ax;
        return new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }
            .Select(s => (p.X + s.Item1 * ax * p.Width / 2 + s.Item2 * nx * p.Depth / 2, p.Z + s.Item1 * az * p.Width / 2 + s.Item2 * nz * p.Depth / 2)).ToList();
    }

    private static readonly (string Nom, double X0, double Z0, double X1, double Z1)[] Scenes =
    {
        ("village_des_mineurs", 895, 85, 1095, 145),
        ("carreau_de_la_mine", 1040, 320, 1210, 372),
        ("fort_des_bandits", 1132, 922, 1268, 1068),
        ("tour_de_guet", 1722, 802, 1758, 838),
        ("cercle_des_pierres_levees", 1532, -660, 1600, -590),
        ("faille_et_eclat", 1805, -715, 1912, -610),
        ("col_des_cretes_de_fer", 2030, 1135, 2120, 1180),
        ("pont_des_murmures", -1545, 450, -1485, 490),
        ("poste_de_peage", -1872, -242, -1828, -202),
    };

    [Fact]
    public void Chaque_obstacle_de_la_mine_du_fort_des_terres_corrompues_et_des_passages_recoit_sa_piece()
    {
        AdventureMap whole = Whole();
        var count = whole.Obstacles.GroupBy(o => FortMineLooks.PieceFor(o.Id)).ToDictionary(g => g.Key, g => g.Select(o => o.Id).ToList());
        Assert.Equal(new[] { "tour_treuil_mine" }, count[FortMinePiece.Winch]);
        Assert.Equal(Enumerable.Range(1, 6).Select(i => "maison_mineur_mine_" + i), count[FortMinePiece.MinerHouse]);
        Assert.Equal(new[] { "chapelle_des_mineurs_mine" }, count[FortMinePiece.MinerChapel]);
        Assert.Equal(new[] { "tour_donjon_fort" }, count[FortMinePiece.Keep]);
        Assert.Equal(new[] { "nord_est", "nord_ouest", "sud_est", "sud_ouest" }.Select(c => "tour_angle_fort_" + c), count[FortMinePiece.CornerTower].OrderBy(i => i, StringComparer.Ordinal));
        Assert.Equal(Enumerable.Range(1, 4).Select(i => "tente_fort_" + i), count[FortMinePiece.Tent]);
        Assert.Equal(new[] { "palissade_cage_fort" }, count[FortMinePiece.Cage]);
        Assert.Equal(new[] { "tour_de_guet_isolee_fort" }, count[FortMinePiece.WatchTower]);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 8, 9, 10, 11, 12 }.Select(i => "bloc_pierre_levee_corrompu_" + i), count[FortMinePiece.StandingStone]);
        Assert.Equal(Enumerable.Range(1, 8).Select(i => "bloc_eclat_corrompu_" + i), count[FortMinePiece.Shard]);
        Assert.Equal(Enumerable.Range(1, 4).Select(i => "ravin_faille_corrompu_" + i), count[FortMinePiece.Rift]);
        Assert.Equal(new[] { "bloc_arche_col_passage_1", "bloc_arche_col_passage_2" }, count[FortMinePiece.Arch]);
        Assert.Equal(new[] { "maison_refuge_du_col_passage" }, count[FortMinePiece.Refuge]);
        Assert.Equal(new[] { "bloc_culee_pont_des_murmures_passage_1", "bloc_culee_pont_des_murmures_passage_2" }, count[FortMinePiece.Bridge]);
        Assert.Equal(new[] { "maison_poste_de_peage_passage" }, count[FortMinePiece.TollPost]);
        Assert.False(count.ContainsKey(FortMinePiece.Rails));
        Assert.False(count.ContainsKey(FortMinePiece.Cart));
        // Chaque pièce garde aussi son habit d'avant (le repli) : bâtiment du catalogue, rocher, palissade, creux de ravin.
        foreach (FortMinePiece building in new[] { FortMinePiece.Winch, FortMinePiece.MinerHouse, FortMinePiece.MinerChapel, FortMinePiece.Keep, FortMinePiece.CornerTower,
            FortMinePiece.Tent, FortMinePiece.WatchTower, FortMinePiece.Refuge, FortMinePiece.TollPost })
            Assert.All(count[building], id => Assert.NotEqual(StyleBuilding.None, TownRules.BuildingFor(id)));
        Assert.All(count[FortMinePiece.Cage], id => Assert.Equal(StyleFence.Palisade, StyleRules.FenceFor(id)));
        Assert.All(count[FortMinePiece.Rift], id => Assert.True(StyleRules.Ravine(id)));
        foreach (FortMinePiece rock in new[] { FortMinePiece.StandingStone, FortMinePiece.Shard, FortMinePiece.Arch, FortMinePiece.Bridge })
            Assert.All(count[rock], id => Assert.Equal(StyleSlot.Rock, StyleRules.ForObstacle(id)));
        // Les modèles de chaque pièce sont du kit ; les dix-neuf servent.
        var used = new HashSet<string>();
        foreach (FortMinePiece piece in Enum.GetValues<FortMinePiece>())
        {
            var models = FortMineLooks.ModelsOf(piece);
            Assert.Equal(piece == FortMinePiece.None, models.Count == 0);
            Assert.All(models, m => Assert.Contains(m, FortMineLooks.Models));
            used.UnionWith(models);
        }
        Assert.Equal(FortMineLooks.Models.OrderBy(m => m, StringComparer.Ordinal), used.OrderBy(m => m, StringComparer.Ordinal));
        // Ce que la pièce remplace : la faille garde son creux, les culées leurs rochers ; rails et wagonnets n'ont pas d'obstacle.
        Assert.Equal(new[] { FortMinePiece.None, FortMinePiece.Rails, FortMinePiece.Cart, FortMinePiece.Rift, FortMinePiece.Bridge },
            Enum.GetValues<FortMinePiece>().Where(p => !FortMineLooks.Replaces(p)));
        Assert.Equal(new[] { FortMinePiece.Rails, FortMinePiece.Cart, FortMinePiece.Rift, FortMinePiece.Arch, FortMinePiece.Bridge },
            Enum.GetValues<FortMinePiece>().Where(FortMineLooks.Loose));
        Assert.Equal(new[] { FortMinePiece.MinerHouse, FortMinePiece.MinerChapel, FortMinePiece.Refuge, FortMinePiece.TollPost },
            Enum.GetValues<FortMinePiece>().Where(FortMineLooks.House));
    }

    [Theory]
    [InlineData("tour_treuil_mine", FortMinePiece.Winch)]
    [InlineData("maison_mineur_mine_4", FortMinePiece.MinerHouse)]
    [InlineData("maison_mineur_mine", FortMinePiece.MinerHouse)]
    [InlineData("maison_mineur_minerai", FortMinePiece.None)]
    [InlineData("chapelle_des_mineurs_mine", FortMinePiece.MinerChapel)]
    [InlineData("chapelle_ville", FortMinePiece.None)]
    [InlineData("tour_donjon_fort", FortMinePiece.Keep)]
    [InlineData("tour_angle_fort_sud_ouest", FortMinePiece.CornerTower)]
    [InlineData("tour_porterie_abbaye_1", FortMinePiece.None)]
    [InlineData("tente_fort_2", FortMinePiece.Tent)]
    [InlineData("tente_camp_1", FortMinePiece.None)]
    [InlineData("palissade_cage_fort", FortMinePiece.Cage)]
    [InlineData("palissade_nord_fort", FortMinePiece.None)]
    [InlineData("palissade_sud_ouest_fort", FortMinePiece.None)]
    [InlineData("tour_de_guet_isolee_fort", FortMinePiece.WatchTower)]
    [InlineData("bloc_pierre_levee_corrompu_12", FortMinePiece.StandingStone)]
    [InlineData("bloc_autel_corrompu_1", FortMinePiece.None)]
    [InlineData("bloc_eclat_corrompu_3", FortMinePiece.Shard)]
    [InlineData("arbre_mort_corrompu_3", FortMinePiece.None)]
    [InlineData("ravin_faille_corrompu_2", FortMinePiece.Rift)]
    [InlineData("ravin_pont_effondre_passage", FortMinePiece.None)]
    [InlineData("bloc_arche_col_passage_1", FortMinePiece.Arch)]
    [InlineData("eboulement_col_passage", FortMinePiece.None)]
    [InlineData("maison_refuge_du_col_passage", FortMinePiece.Refuge)]
    [InlineData("bloc_culee_pont_des_murmures_passage_2", FortMinePiece.Bridge)]
    [InlineData("porte_pont_des_murmures_passage", FortMinePiece.None)]
    [InlineData("bloc_pile_pont_effondre_passage_1", FortMinePiece.None)]
    [InlineData("maison_poste_de_peage_passage", FortMinePiece.TollPost)]
    [InlineData("porte_peage_passage", FortMinePiece.None)]
    [InlineData("bloc_taille_mine_3", FortMinePiece.None)]
    [InlineData("front_de_taille_bouche_mine", FortMinePiece.None)]
    [InlineData("envers_pierre_levee_fendue_1", FortMinePiece.None)]
    [InlineData("", FortMinePiece.None)]
    [InlineData(null, FortMinePiece.None)]
    public void Piece_par_identifiant(string? id, FortMinePiece piece) => Assert.Equal(piece, FortMineLooks.PieceFor(id));

    [Fact]
    public void Mise_en_place_deterministe_et_noms_uniques()
    {
        AdventureMap whole = Whole();
        var a = FortMineLooks.Layout(whole);
        var b = FortMineLooks.Layout(whole);
        Assert.Equal(a.Select(p => (p.Id, p.Obstacle, p.Piece, p.Model, p.X, p.Z, p.Width, p.Depth, p.Height, p.Yaw, p.Sink)),
            b.Select(p => (p.Id, p.Obstacle, p.Piece, p.Model, p.X, p.Z, p.Width, p.Depth, p.Height, p.Yaw, p.Sink)));
        Assert.Equal(a.Count, a.Select(p => p.Id).Distinct().Count());
        Assert.All(a, p =>
        {
            Assert.Contains(p.Model, FortMineLooks.ModelsOf(p.Piece));
            Assert.Equal(FortMineLooks.Loose(p.Piece), p.Obstacle == null);
            Assert.True(p.Width > 0 && p.Depth > 0 && p.Height > 0, p.Id);
            Assert.InRange(p.Yaw, 0.0, 360.0);
        });
        // Les pièces d'un obstacle portent son identifiant ; celles posées à part, celui de leur groupe, de leur faille ou de leur chemin.
        var ids = whole.Obstacles.Select(o => o.Id).ToHashSet();
        Assert.All(a.Where(p => p.Obstacle != null), p => { Assert.Equal(p.Obstacle, p.Id); Assert.Contains(p.Id, ids); });
        var perPiece = a.GroupBy(p => p.Piece).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(1, perPiece[FortMinePiece.Winch]);
        Assert.Equal(6, perPiece[FortMinePiece.MinerHouse]);
        Assert.Equal(1, perPiece[FortMinePiece.MinerChapel]);
        Assert.Equal(1, perPiece[FortMinePiece.Keep]);
        Assert.Equal(4, perPiece[FortMinePiece.CornerTower]);
        Assert.Equal(4, perPiece[FortMinePiece.Tent]);
        Assert.Equal(1, perPiece[FortMinePiece.Cage]);
        Assert.Equal(1, perPiece[FortMinePiece.WatchTower]);
        Assert.Equal(10, perPiece[FortMinePiece.StandingStone]);
        Assert.Equal(8, perPiece[FortMinePiece.Shard]);
        Assert.Equal(1, perPiece[FortMinePiece.Arch]);
        Assert.Equal(1, perPiece[FortMinePiece.Refuge]);
        Assert.Equal(1, perPiece[FortMinePiece.Bridge]);
        Assert.Equal(1, perPiece[FortMinePiece.TollPost]);
        Assert.Equal(2, perPiece[FortMinePiece.Cart]);
        Assert.InRange(perPiece[FortMinePiece.Rift], 30, 40);
        Assert.InRange(perPiece[FortMinePiece.Rails], 20, 34);
        // Un téléphone pose moins de tronçons (failles, rails) et un seul wagonnet ; les pièces des obstacles sont les mêmes.
        var phone = FortMineLooks.Layout(whole, DeviceTier.Phone);
        Assert.True(phone.Count(p => p.Piece == FortMinePiece.Rift) < perPiece[FortMinePiece.Rift]);
        Assert.True(phone.Count(p => p.Piece == FortMinePiece.Rails) < perPiece[FortMinePiece.Rails]);
        Assert.Equal(1, phone.Count(p => p.Piece == FortMinePiece.Cart));
        Assert.Equal(a.Where(p => p.Obstacle != null).Select(p => (p.Id, p.X, p.Z, p.Width, p.Height)), phone.Where(p => p.Obstacle != null).Select(p => (p.Id, p.X, p.Z, p.Width, p.Height)));
        Assert.Equal(a.Select(p => p.Id), FortMineLooks.Layout(whole, DeviceTier.Modest).Select(p => p.Id));
        Assert.Equal(1.4, FortMineLooks.Pitch(DeviceTier.Phone));
        Assert.Equal(1.0, FortMineLooks.Pitch(DeviceTier.Modest));
        // La surface des Vallons n'est pas l'Envers (qui a ses propres pièces : la mise en place y est vide).
        Assert.False(whole.Envers);
        Assert.Throws<ArgumentNullException>(() => FortMineLooks.Layout(null!));
    }

    [Fact]
    public void Batiments_dans_leur_emprise_la_porte_vers_la_route()
    {
        AdventureMap whole = Whole();
        var layout = FortMineLooks.Layout(whole).ToDictionary(p => p.Id);
        var byId = whole.Obstacles.ToDictionary(o => o.Id);
        foreach (FortMinePiece piece in new[] { FortMinePiece.MinerHouse, FortMinePiece.MinerChapel, FortMinePiece.Refuge, FortMinePiece.TollPost, FortMinePiece.Winch,
            FortMinePiece.Keep, FortMinePiece.CornerTower, FortMinePiece.Cage, FortMinePiece.WatchTower })
            foreach (SpaceObstacle o in whole.Obstacles.Where(o => FortMineLooks.PieceFor(o.Id) == piece))
            {
                FortMineProp p = layout[o.Id];
                var box = Box(o);
                // Au centre de l'emprise, lacet d'un quart de tour, sans débord, au moins les trois quarts de chaque côté.
                Assert.Equal((box.X0 + box.X1) / 2, p.X, 6);
                Assert.Equal((box.Z0 + box.Z1) / 2, p.Z, 6);
                Assert.Equal(0.0, p.Yaw % 90.0);
                (int fx, int fz) = FortMineLooks.FacingOf(p.Yaw);
                double spanW = fx == 0 ? box.X1 - box.X0 : box.Z1 - box.Z0, spanD = fx == 0 ? box.Z1 - box.Z0 : box.X1 - box.X0;
                Assert.InRange(p.Width, spanW * 0.75, spanW + 1e-9);
                Assert.InRange(p.Depth, spanD * 0.75, spanD + 1e-9);
                Assert.All(Corners(p), c => Assert.True(c.X >= box.X0 - 1e-6 && c.X <= box.X1 + 1e-6 && c.Z >= box.Z0 - 1e-6 && c.Z <= box.Z1 + 1e-6, o.Id));
                // Étiré au plus de 15 % par côté par rapport à l'échelle commune.
                var sheet = FortMineLooks.SizeOf(p.Model);
                double k = Math.Min(spanW / sheet.Width, spanD / sheet.Depth);
                Assert.InRange(p.Width / (sheet.Width * k), 1.0 - 1e-9, FortMineLooks.Stretch + 1e-9);
                Assert.InRange(p.Depth / (sheet.Depth * k), 1.0 - 1e-9, FortMineLooks.Stretch + 1e-9);
                Assert.Equal(FortMineLooks.Capped(piece, sheet.Height * k), p.Height, 9);
                Assert.Equal(0.0, p.Sink);
            }
        // Maisons de mineur : pierre et planches en alternance, la porte sur un grand côté (emprise de 6 × 5 : au sud ou au nord), du côté de la route d'Ambre.
        var houses = Enumerable.Range(1, 6).Select(i => layout["maison_mineur_mine_" + i]).ToList();
        Assert.Equal(new[] { FortMineLooks.StoneHouseModel, FortMineLooks.PlankHouseModel, FortMineLooks.StoneHouseModel, FortMineLooks.PlankHouseModel,
            FortMineLooks.StoneHouseModel, FortMineLooks.PlankHouseModel }, houses.Select(h => h.Model));
        Assert.All(houses, h => Assert.Equal(0, FortMineLooks.FacingOf(h.Yaw).X));
        Assert.All(houses, h => Assert.InRange(h.Height, 3.8, 5.5));
        foreach (FortMineProp h in houses)
        {
            var box = Box(byId[h.Id]);
            (int _, int fz) = FortMineLooks.FacingOf(h.Yaw);
            double front = TownRules.RoadAt(h.X, h.Z + fz * ((box.Z1 - box.Z0) / 2 + 1), whole.Roads).Edge, back = TownRules.RoadAt(h.X, h.Z - fz * ((box.Z1 - box.Z0) / 2 + 1), whole.Roads).Edge;
            Assert.True(front <= back + 1e-9, h.Id + " tourne le dos à la route");
        }
        Assert.True(FortMineLooks.PlankHouse("maison_mineur_mine_2"));
        Assert.False(FortMineLooks.PlankHouse("maison_mineur_mine_5"));
        // La chapelle (emprise de 6 × 9) : son pignon et sa porte au bout, sur un petit côté.
        FortMineProp chapel = layout["chapelle_des_mineurs_mine"];
        Assert.Equal(0, FortMineLooks.FacingOf(chapel.Yaw).X);
        Assert.True(chapel.Depth > chapel.Width);
        Assert.InRange(chapel.Height, 8.0, 10.5);
        // Le refuge et le poste de péage : la porte sur un grand côté.
        foreach (string id in new[] { "maison_refuge_du_col_passage", "maison_poste_de_peage_passage" })
        {
            var box = Box(byId[id]);
            Assert.Equal(box.X1 - box.X0 >= box.Z1 - box.Z0, FortMineLooks.FacingOf(layout[id].Yaw).X == 0);
            Assert.InRange(layout[id].Height, 4.0, 5.6);
        }
        // Sans route : le sud (ou l'ouest pour une emprise en long sur z) ; la route la plus proche l'emporte.
        Assert.Equal((0, -1), FortMineLooks.DoorSide(FortMineLooks.StoneHouseModel, 0, 0, 6, 5, null));
        Assert.Equal((-1, 0), FortMineLooks.DoorSide(FortMineLooks.StoneHouseModel, 0, 0, 5, 6, null));
        Assert.Equal((0, -1), FortMineLooks.DoorSide(FortMineLooks.ChapelModel, 0, 0, 6, 9, null));
        Assert.Equal((-1, 0), FortMineLooks.DoorSide(FortMineLooks.ChapelModel, 0, 0, 9, 6, null));
        var north = new[] { new StyleRoad("r", new[] { (-20.0, 12.0), (20.0, 12.0) }, 3, false) };
        Assert.Equal((0, 1), FortMineLooks.DoorSide(FortMineLooks.StoneHouseModel, 0, 0, 6, 5, north));
        Assert.Equal((0, 1), FortMineLooks.DoorSide(FortMineLooks.ChapelModel, 0, 0, 6, 9, north));
        Assert.Equal((-1, 0), FortMineLooks.DoorSide(FortMineLooks.StoneHouseModel, 0, 0, 5, 6, north));
    }

    [Fact]
    public void Tours_bornees_en_hauteur_et_tentes_tournees_vers_la_cour()
    {
        AdventureMap whole = Whole();
        var layout = FortMineLooks.Layout(whole).ToDictionary(p => p.Id);
        // Tripo a fait des tours élancées : le donjon ferait 32 m, les tours d'angle et la tour de guet plus de 15 m.
        Assert.Equal(24.0, FortMineLooks.MaxHeight(FortMinePiece.Keep));
        Assert.Equal(0.0, FortMineLooks.MaxHeight(FortMinePiece.MinerHouse));
        Assert.InRange(layout["tour_donjon_fort"].Height, 24.0, 24.5);
        Assert.All(layout.Values.Where(p => p.Piece == FortMinePiece.CornerTower), p => Assert.InRange(p.Height, 11.5, 12.0));
        Assert.InRange(layout["tour_de_guet_isolee_fort"].Height, 12.0, 12.0 + 1e-9);
        Assert.InRange(layout["tour_treuil_mine"].Height, 7.0, 9.1);
        Assert.InRange(layout["palissade_cage_fort"].Height, 2.5, 3.2);
        // Une tour n'est jamais tassée de plus d'un quart ; une pièce sans borne garde sa hauteur.
        Assert.Equal(30.0, FortMineLooks.Capped(FortMinePiece.Keep, 40.0));
        Assert.Equal(24.0, FortMineLooks.Capped(FortMinePiece.Keep, 30.0));
        Assert.Equal(20.0, FortMineLooks.Capped(FortMinePiece.Keep, 20.0));
        Assert.Equal(40.0, FortMineLooks.Capped(FortMinePiece.Tent, 40.0));
        // Les quatre tentes : dans leur emprise, l'entrée vers le milieu de leur groupe (la cour du fort).
        var tents = Enumerable.Range(1, 4).Select(i => layout["tente_fort_" + i]).ToList();
        double gx = tents.Average(t => t.X), gz = tents.Average(t => t.Z);
        foreach (FortMineProp t in tents)
        {
            var box = Box(whole.Obstacles.First(o => o.Id == t.Id));
            Assert.InRange(Math.Max(t.Width, t.Depth), 4.0, box.X1 - box.X0 + 1e-9);
            double rad = t.Yaw * Math.PI / 180.0, fx = Math.Sin(rad), fz = Math.Cos(rad), dx = gx - t.X, dz = gz - t.Z, d = Math.Sqrt(dx * dx + dz * dz);
            Assert.InRange(fx * dx / d + fz * dz / d, 0.999, 1.0 + 1e-9);
            Assert.InRange(t.Height, 3.4, 4.2);
        }
        Assert.Equal(4, tents.Select(t => Math.Round(t.Yaw)).Distinct().Count());
        // Ce qui cache le héros est un occulteur : tout sauf les rails, les wagonnets, les failles et la cage (basse, à claire-voie).
        Assert.All(layout.Values, p => Assert.Equal(p.Height >= 3.0, FortMineLooks.Occludes(p)));
        Assert.Equal(new[] { FortMinePiece.Rails, FortMinePiece.Cart, FortMinePiece.Shard, FortMinePiece.Rift }.OrderBy(p => p),
            layout.Values.Where(p => !FortMineLooks.Occludes(p)).Select(p => p.Piece).Distinct().OrderBy(p => p));
    }

    [Fact]
    public void Pierres_levees_tournees_vers_le_centre_du_cercle_dressees_ou_fendues_et_eclats()
    {
        AdventureMap whole = Whole();
        var layout = FortMineLooks.Layout(whole);
        var stones = layout.Where(p => p.Piece == FortMinePiece.StandingStone).ToList();
        Assert.Equal(10, stones.Count);
        double gx = stones.Average(s => s.X), gz = stones.Average(s => s.Z);
        foreach (FortMineProp s in stones)
        {
            int n = FortMineLooks.NumberOf(s.Id)!.Value;
            Assert.Equal(n % 3 == 0 ? FortMineLooks.SplitStoneModel : FortMineLooks.StoneModel, s.Model);
            var box = Box(whole.Obstacles.First(o => o.Id == s.Id));
            Assert.Equal((box.X0 + box.X1) / 2, s.X, 6);
            Assert.Equal((box.Z0 + box.Z1) / 2, s.Z, 6);
            // Une face vers le centre du cercle : l'avant du modèle (+z tourné du lacet) pointe vers lui.
            double rad = s.Yaw * Math.PI / 180.0, fx = Math.Sin(rad), fz = Math.Cos(rad), dx = gx - s.X, dz = gz - s.Z, d = Math.Sqrt(dx * dx + dz * dz);
            Assert.InRange(fx * dx / d + fz * dz / d, 0.999, 1.0 + 1e-9);
            // Aucun étirement ; la pierre déborde de son emprise d'un quart au plus.
            var sheet = FortMineLooks.SizeOf(s.Model);
            Assert.Equal(s.Width / sheet.Width, s.Height / sheet.Height, 9);
            Assert.Equal(s.Width / sheet.Width, s.Depth / sheet.Depth, 9);
            double longSide = Math.Max(box.X1 - box.X0, box.Z1 - box.Z0), shortSide = Math.Min(box.X1 - box.X0, box.Z1 - box.Z0);
            Assert.True(s.Width <= longSide * FortMineLooks.StoneOverhang + 1e-9 && s.Depth <= shortSide * FortMineLooks.StoneOverhang + 1e-9, s.Id);
            Assert.InRange(s.Height, s.Model == FortMineLooks.StoneModel ? 4.4 : 3.2, s.Model == FortMineLooks.StoneModel ? 5.6 : 4.7);
        }
        Assert.Equal(new[] { 3, 9, 12 }, stones.Where(s => s.Model == FortMineLooks.SplitStoneModel).Select(s => FortMineLooks.NumberOf(s.Id)!.Value));
        Assert.True(stones.Select(s => Math.Round(s.Height, 2)).Distinct().Count() >= 5, "les pierres n'ont pas toutes la même hauteur");
        Assert.True(FortMineLooks.SplitStone("bloc_pierre_levee_corrompu_6"));
        Assert.False(FortMineLooks.SplitStone("bloc_pierre_levee_corrompu_7"));
        // Éclats : au centre de leur obstacle, à l'échelle de leur emprise (gravats étalés d'une fois et demie), hauts de 1,5 à 3,5 m.
        var shards = layout.Where(p => p.Piece == FortMinePiece.Shard).ToList();
        Assert.Equal(8, shards.Count);
        foreach (FortMineProp s in shards)
        {
            var box = Box(whole.Obstacles.First(o => o.Id == s.Id));
            Assert.Equal((box.X0 + box.X1) / 2, s.X, 6);
            Assert.Equal((box.Z0 + box.Z1) / 2, s.Z, 6);
            Assert.Equal(Math.Min(box.X1 - box.X0, box.Z1 - box.Z0) * FortMineLooks.ShardSpread, Math.Max(s.Width, s.Depth), 6);
            Assert.InRange(s.Height, 1.5, 3.5);
        }
        Assert.True(shards.Select(s => s.Yaw).Distinct().Count() >= 6);
        Assert.Equal(12, FortMineLooks.NumberOf("bloc_pierre_levee_corrompu_12"));
        Assert.Null(FortMineLooks.NumberOf("tour_donjon_fort"));
        Assert.Null(FortMineLooks.NumberOf(null));
        Assert.Equal("tente_fort", FortMineLooks.GroupOf("tente_fort_3"));
        Assert.Equal("tour_donjon_fort", FortMineLooks.GroupOf("tour_donjon_fort"));
    }

    [Fact]
    public void Les_troncons_couvrent_chaque_faille_sans_trou_ni_debord_au_bout()
    {
        AdventureMap whole = Whole();
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Phone })
            foreach (SpaceObstacle o in whole.Obstacles.Where(o => FortMineLooks.PieceFor(o.Id) == FortMinePiece.Rift))
            {
                var points = Points(o);
                var f = FortMineLooks.FrameOf(points);
                var modules = FortMineLooks.RiftModules(o.Id, points, tier);
                Assert.InRange(modules.Count, tier == DeviceTier.Phone ? 4 : 7, tier == DeviceTier.Phone ? 8 : 11);
                Assert.Equal(Enumerable.Range(0, modules.Count).Select(i => o.Id + "/" + i), modules.Select(m => m.Id));
                Assert.All(modules, m => { Assert.Null(m.Obstacle); Assert.Equal(FortMineLooks.RiftModel, m.Model); });
                var along = modules.Select(m => m.X * f.DirX + m.Z * f.DirZ).ToList();
                Assert.Equal(f.A0, along[0] - modules[0].Width / 2, 6);
                Assert.Equal(f.A0 + f.Length, along[^1] + modules[^1].Width / 2, 6);
                for (int i = 1; i < modules.Count; i++)
                    Assert.True(along[i] - modules[i].Width / 2 < along[i - 1] + modules[i - 1].Width / 2, o.Id + " : trou avant le tronçon " + i);
                // Sur l'axe de la bande, dans son sens (à un demi-tour près), larges de 1,4 fois le creux, bas.
                Assert.All(modules, m =>
                {
                    Assert.Equal(f.Mid, m.X * f.NormalX + m.Z * f.NormalZ, 6);
                    (double ax, double az) = FortMineLooks.AxisOf(m.Yaw);
                    Assert.InRange(Math.Abs(ax * f.DirX + az * f.DirZ), 0.999999, 1.000001);
                    Assert.Equal(f.Depth * FortMineLooks.RiftSpread, m.Depth, 6);
                    Assert.InRange(m.Height, 0.7, 1.1);
                    Assert.InRange(m.Width, 8.0, tier == DeviceTier.Phone ? 16.5 : 12.5);
                });
            }
        Assert.Empty(FortMineLooks.RiftModules("ravin_ronces_sud", new[] { (0.0, 0.0), (10.0, 0.0), (10.0, 2.0), (0.0, 2.0) }));
        Assert.Empty(FortMineLooks.RiftModules("ravin_faille_corrompu_1", new[] { (0.0, 0.0), (10.0, 0.0) }));
        Assert.Single(FortMineLooks.RiftModules("ravin_faille_corrompu_9", new[] { (0.0, 0.0), (6.0, 0.0), (6.0, 2.0), (0.0, 2.0) }));
        Assert.Equal(FortMineLooks.MaxRiftModules, FortMineLooks.RiftModules("ravin_faille_corrompu_9", new[] { (0.0, 0.0), (9000.0, 0.0), (9000.0, 2.0), (0.0, 2.0) }).Count);
    }

    [Fact]
    public void Arche_du_col_ses_piliers_sur_ses_deux_obstacles()
    {
        AdventureMap whole = Whole();
        FortMineProp arch = Assert.Single(FortMineLooks.Layout(whole), p => p.Piece == FortMinePiece.Arch);
        Assert.Equal("bloc_arche_col_passage/arche", arch.Id);
        var a = Box(whole.Obstacles.First(o => o.Id == "bloc_arche_col_passage_1"));
        var b = Box(whole.Obstacles.First(o => o.Id == "bloc_arche_col_passage_2"));
        (double ax, double az) = FortMineLooks.AxisOf(arch.Yaw);
        double half = arch.Width / 2 * FortMineLooks.ArchPillarShare;
        var ends = new[] { (X: arch.X - ax * half, Z: arch.Z - az * half), (X: arch.X + ax * half, Z: arch.Z + az * half) };
        // Chaque pilier du modèle tombe au centre d'un des deux obstacles.
        foreach (var box in new[] { a, b })
            Assert.Contains(ends, e => Math.Abs(e.X - (box.X0 + box.X1) / 2) < 1e-6 && Math.Abs(e.Z - (box.Z0 + box.Z1) / 2) < 1e-6);
        // La route d'Ambre passe dessous, près de son milieu, sous une arche d'au moins 8 m.
        Assert.InRange(TownRules.RoadAt(arch.X, arch.Z, whole.Roads).Edge, double.NegativeInfinity, 4.0);
        Assert.InRange(arch.Height, 18.0, 22.0);
        Assert.InRange(arch.Width, 30.0, 36.0);
        var sheet = FortMineLooks.SizeOf(FortMineLooks.ArchModel);
        Assert.Equal(sheet.Height * FortMineLooks.ArchMaxScale, arch.Height, 9);
        Assert.Equal(sheet.Depth * FortMineLooks.ArchMaxScale, arch.Depth, 9);
        // Le sol est pris sous les deux piliers et au milieu.
        var spots = FortMineLooks.GroundSpots(arch);
        Assert.Equal((arch.X, arch.Z), spots.A);
        Assert.Contains(spots.B, ends);
        Assert.Contains(spots.C, ends);
        // Relecture indépendante de la PR #357 : seuls les piliers qu'une arche couvre perdent leur rocher. Ici, les deux.
        Assert.Equal(new[] { "bloc_arche_col_passage_1", "bloc_arche_col_passage_2" }, FortMineLooks.ArchPillars(whole.Obstacles.Select(o => o.Id)).OrderBy(i => i, StringComparer.Ordinal));
        // Des piliers rapprochés : l'arche garde ses proportions.
        FortMineProp small = FortMineLooks.ArchFor("g", 0, 0, 6, 0);
        Assert.Equal(6 / FortMineLooks.ArchPillarShare, small.Width, 9);
        Assert.Equal(small.Width / sheet.Width, small.Height / sheet.Height, 9);
        Assert.Equal(0.0, small.Yaw);
    }

    [Fact]
    public void Un_pilier_isole_n_a_pas_d_arche_et_garde_son_rocher()
    {
        // Relecture indépendante de la PR #357 : un seul pilier dans son groupe : aucune arche n'est posée, il n'est donc pas « couvert ».
        AdventureMap one = Map(new[] { ("bloc_arche_col_passage_1", 0.0, 0.0, 1.6), ("bloc_eclat_corrompu_1", 30.0, 0.0, 1.2) });
        var layout = FortMineLooks.Layout(one);
        Assert.DoesNotContain(layout, p => p.Piece == FortMinePiece.Arch);
        Assert.Single(layout, p => p.Piece == FortMinePiece.Shard);
        Assert.Empty(FortMineLooks.ArchPillars(one.Obstacles.Select(o => o.Id)));
        Assert.Equal(StyleSlot.Rock, StyleRules.ForObstacle("bloc_arche_col_passage_1"));
        // Sans numéro, de même ; d'autres obstacles ne sont jamais des piliers couverts.
        Assert.Empty(FortMineLooks.ArchPillars(new[] { "bloc_arche_col_passage", "bloc_culee_pont_des_murmures_passage_1", "bloc_culee_pont_des_murmures_passage_2", "tente_fort_1", "tente_fort_2" }));
        Assert.Empty(FortMineLooks.ArchPillars(Array.Empty<string>()));
        Assert.Throws<ArgumentNullException>(() => FortMineLooks.ArchPillars(null!));
    }

    [Fact]
    public void Trois_piliers_une_arche_du_premier_au_dernier_celui_du_milieu_garde_son_rocher()
    {
        // Relecture indépendante de la PR #357 : l'arche va du premier au dernier pilier (par leur numéro) ; celui du milieu n'est pas sous
        // ses pieds : il n'est pas couvert et garde son habit d'avant.
        AdventureMap three = Map(new[] { ("bloc_arche_col_passage_2", 9.0, 3.0, 1.6), ("bloc_arche_col_passage_3", 20.0, 0.0, 1.6), ("bloc_arche_col_passage_1", 0.0, 0.0, 1.6) });
        FortMineProp arch = Assert.Single(FortMineLooks.Layout(three), p => p.Piece == FortMinePiece.Arch);
        Assert.Equal(10.0, arch.X, 6);
        Assert.Equal(0.0, arch.Z, 6);
        Assert.Equal(20.0 / FortMineLooks.ArchPillarShare, arch.Width, 6);
        var covered = FortMineLooks.ArchPillars(three.Obstacles.Select(o => o.Id));
        Assert.Equal(new[] { "bloc_arche_col_passage_1", "bloc_arche_col_passage_3" }, covered.OrderBy(i => i, StringComparer.Ordinal));
        Assert.DoesNotContain("bloc_arche_col_passage_2", covered);
        // Deux groupes : une arche chacun, chacune avec ses deux piliers.
        Assert.Equal(4, FortMineLooks.ArchPillars(new[] { "bloc_arche_col_passage_1", "bloc_arche_col_passage_2", "bloc_arche_col_passage_est_1", "bloc_arche_col_passage_est_2" }).Count);
    }

    [Fact]
    public void Pont_des_Murmures_entre_ses_culees_au_dessus_de_la_gorge()
    {
        AdventureMap whole = Whole();
        FortMineProp bridge = Assert.Single(FortMineLooks.Layout(whole), p => p.Piece == FortMinePiece.Bridge);
        Assert.Equal("bloc_culee_pont_des_murmures_passage/pont", bridge.Id);
        var a = Box(whole.Obstacles.First(o => o.Id == "bloc_culee_pont_des_murmures_passage_1"));
        var b = Box(whole.Obstacles.First(o => o.Id == "bloc_culee_pont_des_murmures_passage_2"));
        var gorge = Box(whole.Obstacles.First(o => o.Id == "gorge_ouest"));
        // Vers l'ouest (la gorge), son axe x le long de −x ; il part de la face est des culées et finit au-dessus de la gorge.
        (double ax, double az) = FortMineLooks.AxisOf(bridge.Yaw);
        Assert.Equal(-1.0, ax, 9);
        Assert.Equal(0.0, az, 9);
        Assert.Equal(Math.Max(a.X1, b.X1), bridge.X + bridge.Width / 2, 6);
        double tip = bridge.X - bridge.Width / 2;
        Assert.True(tip < gorge.X1 - 15 && tip > gorge.X0, "le bout rompu est au-dessus de la gorge");
        // Entre les culées, sans les toucher ; aucun étirement.
        double gap = Math.Max(a.Z0, b.Z0) - Math.Min(a.Z1, b.Z1);
        Assert.Equal(15.0, gap, 6);
        Assert.Equal(gap * FortMineLooks.BridgeGapShare, bridge.Depth, 6);
        Assert.Equal((Math.Min(a.Z1, b.Z1) + Math.Max(a.Z0, b.Z0)) / 2, bridge.Z, 6);
        var sheet = FortMineLooks.SizeOf(FortMineLooks.BridgeModel);
        double k = bridge.Depth / sheet.Depth;
        Assert.Equal(sheet.Width * k, bridge.Width, 6);
        // Relecture indépendante de la PR #357 : sa hauteur est bornée comme celle de l'arche (échelle de 1,3 au plus, ici 1,62 demandé).
        Assert.True(k > FortMineLooks.BridgeMaxScale);
        Assert.Equal(sheet.Height * FortMineLooks.BridgeMaxScale, bridge.Height, 6);
        Assert.InRange(bridge.Height, 15.0, 16.0);
        Assert.InRange(bridge.Width, FortMineLooks.BridgeMinLength, FortMineLooks.BridgeMaxLength);
        // Sa chaussée est au niveau de la rive (une marche de 30 cm au-dessus), où le sol est pris : à son bout intact, pas dans la gorge.
        Assert.Equal(FortMineLooks.BridgeDeck * FortMineLooks.BridgeMaxScale - FortMineLooks.BridgeDeckRise, bridge.Sink, 9);
        // Des culées très écartées : la hauteur reste bornée, la chaussée au niveau de la rive ; rapprochées : une seule échelle.
        FortMineProp wide = FortMineLooks.BridgeFor("g", (0, 0, 2, 2), (0, 62, 2, 64), -1, 0);
        Assert.Equal(sheet.Height * FortMineLooks.BridgeMaxScale, wide.Height, 9);
        Assert.Equal(FortMineLooks.BridgeDeck * FortMineLooks.BridgeMaxScale - FortMineLooks.BridgeDeckRise, wide.Sink, 9);
        Assert.Equal(FortMineLooks.BridgeMaxLength, wide.Width);
        FortMineProp narrow = FortMineLooks.BridgeFor("g", (0, 0, 2, 2), (0, 9.4, 2, 11.4), -1, 0);
        Assert.Equal(narrow.Depth / sheet.Depth, narrow.Height / sheet.Height, 9);
        Assert.Equal(FortMineLooks.BridgeDeck * narrow.Depth / sheet.Depth - FortMineLooks.BridgeDeckRise, narrow.Sink, 9);
        var spots = FortMineLooks.GroundSpots(bridge);
        Assert.Equal(spots.A, spots.B);
        Assert.Equal(spots.A, spots.C);
        Assert.True(spots.A.X > gorge.X1, "le sol du pont est pris sur la rive");
        Assert.Equal(bridge.Z, spots.A.Z, 6);
        // Il ne couvre aucune place à garder dégagée, et sa porte fermée reste devant lui.
        var door = Box(whole.Obstacles.First(o => o.Id == "porte_pont_des_murmures_passage"));
        Assert.True(door.X0 >= bridge.X + bridge.Width / 2 - 1e-6);
        // Le côté de la gorge : celui où l'on tombe dans une gorge ; sinon le plus loin d'une route.
        var boxes = new[] { ("gorge_x", -50.0, -50.0, -5.0, 50.0) };
        Assert.Equal((-1, 0), FortMineLooks.GorgeSide(0, 0, true, boxes, null));
        Assert.Equal((1, 0), FortMineLooks.GorgeSide(0, 0, true, new[] { ("ravin_x", 5.0, -50.0, 50.0, 50.0) }, null));
        Assert.Equal((0, -1), FortMineLooks.GorgeSide(0, 0, false, Array.Empty<(string, double, double, double, double)>(), null));
        var road = new[] { new StyleRoad("r", new[] { (0.0, -30.0), (0.0, -2.0) }, 3, false) };
        Assert.Equal((0, 1), FortMineLooks.GorgeSide(0, 0, false, Array.Empty<(string, double, double, double, double)>(), road));
    }

    [Fact]
    public void Rails_et_wagonnets_le_long_du_chemin_de_la_bouche_sans_gener()
    {
        AdventureMap whole = Whole();
        var clear = FortMineLooks.KeepClear(whole);
        Assert.True(whole.ReliefClearings.Count > 50, $"{whole.ReliefClearings.Count} places dégagées");
        Assert.Equal(whole.ReliefClearings.Count + whole.Doors.Count + whole.Secrets.Count, clear.Count);
        // Le point sûr de la bouche de la mine (1 175 ; 348) et la porte des galeries (1 185 ; 360) sont de ces places.
        Assert.Contains(clear, c => Math.Abs(c.X - 1175) < 0.01 && Math.Abs(c.Z - 348) < 0.01);
        Assert.Contains(clear, c => Math.Abs(c.X - 1185) < 0.01 && Math.Abs(c.Z - 360) < 0.01);
        StyleRoad path = Assert.Single(whole.Roads, r => FortMineLooks.RailRoad(r.Id));
        Assert.Equal("chemin_de_la_bouche", path.Id);
        Assert.False(FortMineLooks.RailRoad("chemin_du_fort"));
        Assert.False(FortMineLooks.RailRoad("chemin_de_la_bouchette"));
        Assert.False(FortMineLooks.RailRoad(null));
        var others = whole.Roads.Where(r => r.Id != path.Id).ToList();
        var boxes = whole.Obstacles.Select(Box).ToList();   // ravins et gorges compris (relecture indépendante de la PR #357)
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Modest, DeviceTier.Phone })
        {
            var layout = FortMineLooks.Layout(whole, tier);
            var rails = layout.Where(p => p.Piece == FortMinePiece.Rails).ToList();
            var carts = layout.Where(p => p.Piece == FortMinePiece.Cart).ToList();
            Assert.InRange(rails.Count, tier == DeviceTier.Phone ? 14 : 20, tier == DeviceTier.Phone ? 24 : 34);
            Assert.Equal(FortMineLooks.Carts(tier), carts.Count);
            double pitch = FortMineLooks.SizeOf(FortMineLooks.RailsModel).Width * FortMineLooks.Pitch(tier);
            foreach (FortMineProp r in rails)
            {
                Assert.StartsWith("chemin_de_la_bouche/rail/", r.Id);
                Assert.InRange(r.Width, pitch * 0.9, pitch * 1.1);
                (double ax, double az) = FortMineLooks.AxisOf(r.Yaw);
                // Le long de son chemin, à 3,5 m de son bord, au nord (du côté de la bouche) ; à plat.
                RoadHit hit = TownRules.RoadAt(r.X, r.Z, new[] { path });
                Assert.InRange(hit.Edge, FortMineLooks.RailRoadGap - 0.05, FortMineLooks.RailRoadGap + 0.05);
                Assert.InRange(Math.Abs(ax * hit.DirX + az * hit.DirZ), 0.99, 1.0 + 1e-9);
                Assert.True(r.Z > 350, r.Id + " n'est pas au nord du chemin");
                Assert.Equal(0.0, r.Sink);
                // À 2,5 m au moins (bord du rail) de toute place à garder dégagée et de toute autre route ; hors de tout obstacle, ravins compris.
                foreach ((double x, double z) in clear)
                    Assert.True(FortMineLooks.SegmentDistance(x, z, r.X, r.Z, ax, az, r.Width / 2) >= FortMineLooks.ClearGap + r.Depth / 2 - 1e-9, $"{r.Id} près de ({x:0.0} ; {z:0.0})");
                for (int s = -1; s <= 1; s++)
                {
                    double sx = r.X + ax * r.Width / 2 * s, sz = r.Z + az * r.Width / 2 * s;
                    Assert.True(TownRules.RoadAt(sx, sz, others).Edge >= FortMineLooks.ClearGap + r.Depth / 2 - 1e-9, r.Id + " sur une autre route");
                    Assert.DoesNotContain(boxes, b => sx > b.X0 - r.Depth / 2 && sx < b.X1 + r.Depth / 2 && sz > b.Z0 - r.Depth / 2 && sz < b.Z1 + r.Depth / 2);
                }
            }
            // La voie est d'un seul tenant sur l'essentiel du chemin : chaque tronçon touche le suivant (au coude près), sauf là où une place l'interrompt.
            int joined = 0;
            for (int i = 1; i < rails.Count; i++)
            {
                double d = Math.Sqrt(Math.Pow(rails[i].X - rails[i - 1].X, 2) + Math.Pow(rails[i].Z - rails[i - 1].Z, 2));
                if (d <= (rails[i].Width + rails[i - 1].Width) / 2 + 0.6) joined++;
            }
            Assert.True(joined >= rails.Count - 3, $"{joined} raccords pour {rails.Count} tronçons");
            Assert.True(rails.Sum(r => r.Width) > 80, "moins de 80 m de voie");
            foreach (FortMineProp c in carts)
            {
                // Sur un tronçon posé, dans son sens (ou à rebours), ses roues sur les rails.
                FortMineProp under = Assert.Single(rails, r => r.X == c.X && r.Z == c.Z);
                Assert.InRange(Math.Abs(Math.Cos((c.Yaw - under.Yaw) * Math.PI / 180.0)), 1.0 - 1e-9, 1.0 + 1e-9);
                Assert.Equal(-under.Height * FortMineLooks.RailTop, c.Sink, 9);
                var sheet = FortMineLooks.SizeOf(FortMineLooks.CartModel);
                Assert.Equal((sheet.Width, sheet.Depth, sheet.Height), (c.Width, c.Depth, c.Height));
                // Sans collision : à 2,5 m au moins (son bord) de toute route, son chemin compris, et de toute place à garder dégagée.
                (double ax, double az) = FortMineLooks.AxisOf(c.Yaw);
                for (int s = -1; s <= 1; s++)
                    Assert.True(TownRules.RoadAt(c.X + ax * c.Width / 2 * s, c.Z + az * c.Width / 2 * s, whole.Roads).Edge >= FortMineLooks.ClearGap + c.Depth / 2 - 1e-9, c.Id + " trop près d'un chemin");
                foreach ((double x, double z) in clear)
                    Assert.True(FortMineLooks.SegmentDistance(x, z, c.X, c.Z, ax, az, c.Width / 2) >= FortMineLooks.ClearGap + c.Depth / 2 - 1e-9, $"{c.Id} près de ({x:0.0} ; {z:0.0})");
            }
            if (carts.Count > 1) Assert.True(Math.Abs(carts[0].X - carts[1].X) > 20, "les wagonnets sont espacés");
            // Le premier wagonnet est au bout de la voie, près de la bouche.
            Assert.InRange(carts[0].X, 1150, 1185);
        }
        // Relecture indépendante de la PR #357 : une voie ne franchit ni ravin ni gorge. Un chemin de 80 m, un ravin en travers à son milieu.
        var track = new StyleRoad("chemin_de_la_bouche", new[] { (-40.0, 0.0), (40.0, 0.0) }, 3, false);
        var open = FortMineLooks.Layout(Map(Array.Empty<(string, double, double, double)>(), track)).Where(p => p.Piece == FortMinePiece.Rails).ToList();
        var cut = FortMineLooks.Layout(Map(new[] { ("ravin_essai", 0.0, 5.0, 6.0) }, track));
        var kept = cut.Where(p => p.Piece == FortMinePiece.Rails).ToList();
        Assert.Equal(20, open.Count);
        Assert.InRange(kept.Count, 15, 18);
        Assert.All(kept, r => Assert.True(Math.Abs(r.X) - r.Width / 2 >= 3.0 + FortMineLooks.ObstacleGap, r.Id + " franchit le ravin"));
        Assert.All(cut.Where(p => p.Piece == FortMinePiece.Cart), c => Assert.Contains(kept, r => r.X == c.X && r.Z == c.Z));
        Assert.Equal(1, FortMineLooks.Carts(DeviceTier.Phone));
        Assert.Equal(2, FortMineLooks.Carts(DeviceTier.Full));
        Assert.Equal(5.0, FortMineLooks.SegmentDistance(0, 5, 0, 0, 1, 0, 2), 9);
        Assert.Equal(5.0, FortMineLooks.SegmentDistance(6, 3, 0, 0, 1, 0, 2), 9);
        Assert.Throws<ArgumentNullException>(() => FortMineLooks.KeepClear(null!));
    }

    [Fact]
    public void La_zone_et_les_cases_se_partagent_les_pieces_sans_double_ni_manque()
    {
        AdventureMap whole = Whole();
        RegionGrid grid = whole.Region!;
        foreach (DeviceTier tier in new[] { DeviceTier.Full, DeviceTier.Phone })
        {
            var layout = FortMineLooks.Layout(whole, tier);
            var all = layout.Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal).ToList();
            IEnumerable<FortMineProp> Cells((double, double, double, double)? hole) => grid.Cells.SelectMany(c =>
            {
                double x0 = grid.OriginX + c.Column * (double)RegionGrid.CellMeters, z0 = grid.OriginZ + c.Row * (double)RegionGrid.CellMeters;
                return FortMineLooks.ForCell(layout, x0, z0, x0 + RegionGrid.CellMeters, z0 + RegionGrid.CellMeters, hole);
            });
            // Sans fenêtre : les cases posent tout, chaque pièce dans la case de son centre ; la zone seule aussi (aire d'un bloc).
            Assert.Equal(all, Cells(null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            Assert.Equal(all, FortMineLooks.ForZone(layout, null).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
            int beyondObstacles = 0, withSession = 0, loose = 0;
            // Secteurs de la mine, du fort, de la tour de guet, du cercle, des failles, du col, du pont des Murmures, du péage, et un loin de tout.
            foreach ((double sx, double sz) in new[] { (896.0, 64.0), (1024.0, 256.0), (1152.0, 256.0), (1152.0, 896.0), (1152.0, 1024.0), (1024.0, 896.0), (1664.0, 768.0),
                (1536.0, -704.0), (1408.0, -704.0), (1664.0, -832.0), (1792.0, -704.0), (2048.0, 1088.0), (1920.0, 1088.0), (-1536.0, 384.0), (-1408.0, 448.0),
                (-1920.0, -256.0), (0.0, 0.0) })
            {
                const double margin = 45;
                CombatSpace session = AdventureMap.WindowOf(whole.Space, ((long)(sx * 10_000), (long)(sz * 10_000), (long)((sx + 128) * 10_000), (long)((sz + 128) * 10_000)));
                (double, double, double, double) covered = (session.Min.X.Raw / 10000.0 - margin, session.Min.Z.Raw / 10000.0 - margin,
                    session.Max.X.Raw / 10000.0 + margin, session.Max.Z.Raw / 10000.0 + margin);
                // Avec leur obstacle de la session (SpaceView.FortMineObstacle), puis le reste de la fenêtre (FortMineDecor), puis les cases.
                var present = session.Obstacles.Select(o => o.Id).ToHashSet();
                var zone = layout.Where(p => p.Obstacle != null && present.Contains(p.Obstacle) && FortMineLooks.Inside(p, covered)).ToList();
                var beyond = FortMineLooks.Beyond(layout, session.Obstacles, covered).ToList();
                var cells = Cells(covered).ToList();
                Assert.Equal(all, zone.Concat(beyond).Concat(cells).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.Equal(zone.Concat(beyond).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal),
                    FortMineLooks.ForZone(layout, covered).Select(p => p.Id).OrderBy(i => i, StringComparer.Ordinal));
                Assert.All(beyond, p => Assert.True(p.Obstacle == null || !present.Contains(p.Obstacle)));
                Assert.All(cells, p => Assert.False(FortMineLooks.Inside(p, covered)));
                beyondObstacles += beyond.Count(p => p.Obstacle != null);
                loose += beyond.Count(p => p.Obstacle == null);
                withSession += zone.Count;
            }
            Assert.True(withSession > 40, $"{withSession} pièces posées avec leur obstacle");
            Assert.True(loose > 40, $"{loose} pièces posées à part");
            Assert.True(beyondObstacles > 0, "aucune fenêtre ne laisse de pièce entre la session et la fenêtre peinte");
        }
        Assert.Throws<ArgumentNullException>(() => { FortMineLooks.ForZone(null!, null); });
        Assert.Throws<ArgumentNullException>(() => { FortMineLooks.ForCell(null!, 0, 0, 1, 1, null); });
        Assert.Throws<ArgumentNullException>(() => { FortMineLooks.Beyond(Array.Empty<FortMineProp>(), null!, null); });
    }

    [Fact]
    public void Modeles_presents_dans_Resources_a_la_taille_de_leurs_mesures()
    {
        Assert.Equal(19, FortMineLooks.Models.Count);
        Assert.Equal(19, FortMineLooks.Models.Distinct().Count());
        Assert.Equal("FortMine/", FortMineLooks.Folder);
        Assert.EndsWith("Resources/" + FortMineLooks.Folder.TrimEnd('/'), FortMineLooks.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(FortMineLooks.AssetFolder.Split('/')).ToArray());
        foreach (string model in FortMineLooks.Models)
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
        var expected = FortMineLooks.Models.SelectMany(m => new[] { m + ".fbx", m + "_couleur.jpg", m + "_normale.png" }).OrderBy(f => f, StringComparer.Ordinal);
        Assert.Equal(expected, Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        // Fiches de l'atelier (F01 à F19, dans l'ordre des règles) et mesures des modèles finis : les tailles des règles sont les mesures.
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "fort", "modeles.json")));
        using JsonDocument measures = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "fort", "mesures.json")));
        var list = sheets.RootElement.GetProperty("modeles").EnumerateArray().ToList();
        Assert.Equal(FortMineLooks.Models, list.Select(m => m.GetProperty("nom").GetString()));
        Assert.Equal(Enumerable.Range(1, 19).Select(i => "F" + i.ToString("00", CultureInfo.InvariantCulture)), list.Select(m => m.GetProperty("code").GetString()));
        Assert.Equal(FortMineLooks.Models, measures.RootElement.EnumerateObject().Select(p => p.Name));
        string style = sheets.RootElement.GetProperty("style").GetString()!;
        foreach (JsonElement sheet in list)
        {
            string name = sheet.GetProperty("nom").GetString()!;
            Assert.True(sheet.GetProperty("description").GetString()!.Length + 1 + style.Length <= 1024, name + " : description trop longue pour Tripo");
            JsonElement m = measures.RootElement.GetProperty(name);
            var size = FortMineLooks.SizeOf(name);
            var taille = m.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            Assert.Equal(taille, new[] { size.Width, size.Depth, size.Height });
            // Allégé au nombre de triangles de la fiche ; relief présent.
            Assert.InRange(m.GetProperty("triangles").GetInt32(), 500, sheet.GetProperty("alleger").GetInt32());
            Assert.True(m.GetProperty("relief").GetBoolean());
            // Le côté qui fixe l'échelle est celui de la fiche (le long côté au sol, ou la hauteur) : aucun étirement.
            double asked = sheet.GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ElementAt(sheet.TryGetProperty("echelle", out _) ? 2 : 0);
            Assert.InRange((sheet.TryGetProperty("echelle", out _) ? size.Height : Math.Max(size.Width, size.Depth)) / asked, 0.97, 1.03);
        }
        // Les modèles répétés ont une matière instanciée ; les pièces uniques non.
        Assert.Equal(new[] { FortMineLooks.RailsModel, FortMineLooks.StoneHouseModel, FortMineLooks.PlankHouseModel, FortMineLooks.CornerTowerModel, FortMineLooks.TentModel,
            FortMineLooks.StoneModel, FortMineLooks.SplitStoneModel, FortMineLooks.ShardModel, FortMineLooks.RiftModel }, FortMineLooks.Models.Where(FortMineLooks.Instanced));
        Assert.False(FortMineLooks.Instanced(null));
        Assert.Equal(FortMineLooks.BridgeDeck, measures.RootElement.GetProperty(FortMineLooks.BridgeModel).GetProperty("tablier").GetDouble());
        Assert.Equal((0.0, 0.0, 0.0), FortMineLooks.SizeOf("inconnu"));
        Assert.Equal((0.0, 0.0, 0.0), FortMineLooks.SizeOf(null));
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/FortMine/donjon_fort.fbx", "donjon_fort")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\FortMine\\rails_mine.FBX", "rails_mine")]
    [InlineData("Assets/EdS/Modeles/Resources/FortMine/donjon_fort_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/FortMine/inconnu.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/FortMine/sous/donjon_fort.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Abbaye/donjon_fort.fbx", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Nom_du_modele_d_un_fichier(string? path, string? name) => Assert.Equal(name, FortMineLooks.NameOf(path));

    [Fact]
    public void Geometrie_des_lacets()
    {
        // À 0, l'axe x du modèle suit x et son avant regarde +z ; le lacet tourne dans le sens de Unity (de +z vers +x).
        Assert.Equal(0.0, FortMineLooks.YawOf(1, 0));
        Assert.Equal(270.0, FortMineLooks.YawOf(0, 1), 9);
        Assert.Equal(180.0, FortMineLooks.YawOf(-1, 0), 9);
        Assert.Equal(90.0, FortMineLooks.YawOf(0, -1), 9);
        foreach ((int x, int z) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
        {
            Assert.Equal((x, z), FortMineLooks.FacingOf(FortMineLooks.FacingYaw(x, z)));
            // L'axe x d'un modèle tourné vers ce côté est à sa droite.
            (double ax, double az) = FortMineLooks.AxisOf(FortMineLooks.FacingYaw(x, z));
            Assert.Equal(z, ax, 9);
            Assert.Equal(-x, az, 9);
        }
        foreach (double yaw in new[] { 0.0, 37.5, 90.0, 215.0, 300.0 })
        {
            (double ax, double az) = FortMineLooks.AxisOf(yaw);
            Assert.Equal(yaw, FortMineLooks.YawOf(ax, az), 6);
        }
        Assert.Equal(350.0, FortMineLooks.Turn(-10.0));
        Assert.Equal(10.0, FortMineLooks.Turn(370.0));
        // Repère d'une bande en biais : son grand axe, son milieu, son épaisseur.
        var f = FortMineLooks.FrameOf(new[] { (0.0, 0.0), (30.0, 40.0), (28.4, 41.2), (-1.6, 1.2) });
        Assert.Equal(0.6, f.DirX, 9);
        Assert.Equal(0.8, f.DirZ, 9);
        Assert.Equal(50.0, f.Length, 9);
        Assert.Equal(2.0, f.Depth, 9);
        Assert.Throws<ArgumentNullException>(() => FortMineLooks.FrameOf(null!));
    }

    [Fact]
    public void Les_rendus_de_controle_posent_ce_que_posent_les_regles()
    {
        // scripts/atelier/fort/poses.json (lu par apercu_fort.py pour docs/cartes/kit_fort_*.jpg) : chaque pièce d'un lieu est celle des
        // règles, et aucune pièce des règles dans le rectangle du lieu n'y manque.
        // Pour refaire le fichier après un changement des règles : EDS_FORT_POSES=<chemin> dotnet test --filter Les_rendus_de_controle (il
        // est alors écrit là, puis comparé comme d'habitude à celui du dépôt, que l'on remplace à la main).
        AdventureMap whole = Whole();
        var all = FortMineLooks.Layout(whole).ToList();
        if (Environment.GetEnvironmentVariable("EDS_FORT_POSES") is string target && target.Length > 0) File.WriteAllText(target, PosesJson(all));
        using JsonDocument poses = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "fort", "poses.json")));
        var scenes = poses.RootElement.GetProperty("scenes").EnumerateArray().ToList();
        Assert.Equal(Scenes.Select(s => s.Nom), scenes.Select(s => s.GetProperty("nom").GetString()));
        var shown = new HashSet<string>();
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
                Assert.InRange(pieces[i].GetProperty("long").GetDouble(), inside[i].Width - 0.002, inside[i].Width + 0.002);
                Assert.InRange(pieces[i].GetProperty("travers").GetDouble(), inside[i].Depth - 0.002, inside[i].Depth + 0.002);
                Assert.InRange(pieces[i].GetProperty("haut").GetDouble(), inside[i].Height - 0.002, inside[i].Height + 0.002);
                Assert.InRange(pieces[i].GetProperty("lacet").GetDouble(), inside[i].Yaw - 0.002, inside[i].Yaw + 0.002);
                Assert.InRange(pieces[i].GetProperty("enfonce").GetDouble(), inside[i].Sink - 0.002, inside[i].Sink + 0.002);
                shown.Add(inside[i].Model);
            }
            Assert.True(File.Exists(Root("docs", "cartes", "kit_fort_" + scene.GetProperty("nom").GetString() + ".jpg")));
        }
        // Les neuf lieux montrent les dix-neuf modèles.
        Assert.Equal(FortMineLooks.Models.OrderBy(m => m, StringComparer.Ordinal), shown.OrderBy(m => m, StringComparer.Ordinal));
        Assert.True(File.Exists(Root("docs", "cartes", "kit_fort_modeles.jpg")));
    }

    private static string PosesJson(List<FortMineProp> all)
    {
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var json = new System.Text.StringBuilder("{\n \"scenes\": [\n");
        for (int i = 0; i < Scenes.Length; i++)
        {
            var sc = Scenes[i];
            json.Append("  {\"nom\": \"" + sc.Nom + "\", \"rect\": [" + F(sc.X0) + ", " + F(sc.Z0) + ", " + F(sc.X1) + ", " + F(sc.Z1) + "], \"pieces\": [\n");
            var inside = all.Where(p => p.X >= sc.X0 && p.X <= sc.X1 && p.Z >= sc.Z0 && p.Z <= sc.Z1).ToList();
            for (int k = 0; k < inside.Count; k++)
            {
                FortMineProp p = inside[k];
                json.Append("   {\"id\": \"" + p.Id + "\", \"modele\": \"" + p.Model + "\", \"x\": " + F(p.X) + ", \"z\": " + F(p.Z) + ", \"long\": " + F(p.Width)
                    + ", \"travers\": " + F(p.Depth) + ", \"haut\": " + F(p.Height) + ", \"lacet\": " + F(p.Yaw) + ", \"enfonce\": " + F(p.Sink) + "}" + (k + 1 < inside.Count ? "," : "") + "\n");
            }
            json.Append("  ]}" + (i + 1 < Scenes.Length ? "," : "") + "\n");
        }
        json.Append(" ]\n}\n");
        return json.ToString();
    }

    [Fact]
    public void Unity_kit_branche_avec_son_repli()
    {
        string Unity(params string[] path) => File.ReadAllText(Root(new[] { "unity" }.Concat(path).ToArray()));
        string view = Unity("Assets", "EdS", "Game", "SpaceView.cs"), kit = Unity("Assets", "EdS", "Game", "SpaceView.FortMine.cs");
        string cells = Unity("Assets", "EdS", "Game", "CellStreamView.cs"), style = Unity("Assets", "EdS", "Editor", "EdsStyle.cs");
        string styleKit = Unity("Assets", "EdS", "Editor", "EdsStyle.FortMine.cs"), cave = Unity("Assets", "EdS", "Game", "SpaceView.Cave.cs");
        // Après les pièces de l'Envers, les ravins et l'eau (une faille garde son creux) ; avant tout habit d'avant (palissade, bâtiment, rocher).
        int at = view.IndexOf("if (FortMineObstacle(obstacle, points)) return;", StringComparison.Ordinal);
        Assert.True(at > view.IndexOf("if (_envers && EnversObstacle(obstacle)) return;", StringComparison.Ordinal));
        Assert.True(at > view.IndexOf("if (StyleRules.Ravine(id))", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("if (fence == StyleFence.Palisade)", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("Building(building, id, points);", StringComparison.Ordinal));
        Assert.True(at < view.IndexOf("if (StyleRules.ForObstacle(id) == StyleSlot.Rock)", StringComparison.Ordinal));
        // Jamais dans l'Envers ni dans un dessous ; repli par pièce ; la zone ne pose que ce qui est sous sa fenêtre.
        Assert.Contains("if (_envers || _cave || _treeMap == null) return false;", kit);
        Assert.Contains("if (!FortMineLooks.Replaces(piece) || !FortMineReady(piece)) return false;", kit);
        Assert.Contains("if (piece == FortMinePiece.Arch) return _fortMinePillars != null && _fortMinePillars.Contains(o.Id);", kit);
        Assert.Contains("FortMineLooks.ArchPillars(whole.Obstacles.Select(o => o.Id));", kit);
        Assert.Contains("!FortMineLooks.Inside(prop, window.Value)) continue;", kit);
        Assert.Contains("ready &= FortMineModel(models[i]) != null && FortMineShapeOf(models[i]).Known;", kit);
        Assert.Contains("FortMineLooks.Layout(whole, tier)", kit);
        Assert.Contains("if (FortMineLooks.Occludes(prop)) AddModelOccluders(look);", kit);
        Assert.Contains("FortMineLooks.FacingOf(prop.Yaw));", kit);
        // Après les obstacles de la session : le reste de la fenêtre peinte (pièces posées à part, obstacles absents de la session).
        Assert.Contains("FortMineDecor(space, map);", view);
        Assert.Contains("if (_envers || _cave || map == null) return;", kit);
        Assert.Contains("FortMineLooks.Beyond(layout, space.Obstacles, FortMineWindow())", kit);
        Assert.Contains("if (FortMineReady(prop.Piece)) FortMinePlace(prop);", kit);
        // Les cases : pièces hors de la fenêtre, même repli, rien dans l'Envers ; une case peut n'avoir qu'elles.
        Assert.Contains("FortMineLooks.ForCell(SpaceView.FortMineLayout(_whole),", cells);
        Assert.Contains("List<FortMineProp> fortMine = _envers ? new List<FortMineProp>()", cells);
        Assert.Contains("fortMine.Count == 0", cells);   // une case peut n'avoir que les pièces du fort (avec celles des autres kits)
        Assert.Contains("SpaceView.FortMinePose(null, prop, fortMineGround);", cells);
        // Bornes d'un modèle mesurées une fois, sol pris aux points des règles ; pas de recherche de collision pour un modèle qui n'en a pas.
        Assert.Contains("if (FortMineShapes.TryGetValue(name, out shape)) return shape;", kit);
        // Relecture indépendante de la PR #357 : sans bornes mesurables, jamais de pose à l'échelle d'import : repli, et un avertissement par modèle.
        Assert.Contains("if (!shape.Known) return null;", kit);
        Assert.Contains("if (!shape.Known) Debug.LogWarning(", kit);
        Assert.Contains("Object.Destroy(probe);", kit);
        Assert.DoesNotContain("Vector3.one", kit);
        Assert.Equal(1, kit.Split("StyleLook.VisibleBounds(").Length - 1);
        Assert.Contains("FortMineLooks.GroundSpots(prop);", kit);
        Assert.Contains("if (shape.Colliders)", kit);
        // Aucune pose dans une boucle d'image.
        Assert.DoesNotContain("Update(", kit);
        // Les modèles passent par le cache vidé à chaque changement de zone, avec ce que le kit garde d'une zone à l'autre.
        Assert.Contains("CryptModel(FortMineLooks.Folder, name);", kit);
        Assert.DoesNotContain("Dictionary<string, GameObject>", kit);
        Assert.Contains("ForgetFortMine();", cave);
        foreach (string cleared in new[] { "FortMinePieces.Clear();", "FortMineShapes.Clear();", "_fortMineMap = null;", "_fortMineLayout = null;", "_fortMineByObstacle = null;", "_fortMinePillars = null;" })
            Assert.Contains(cleared, kit);
        // L'éditeur pose les matières du kit, instanciées pour les modèles répétés.
        Assert.Contains("FortMinePieces(notes);", style);
        Assert.Contains("OwnMaterial(path, notes);", styleKit);
        Assert.Contains("FortMineLooks.Instanced(name)) material.enableInstancing = true;", styleKit);
    }
}
