using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>V3.29.0, campagne des Vallons, les défauts des photos : fumée des pillages, pierres taillées, lignes de rochers des crêtes, fin des ombres.</summary>
public sealed class V3290DefautsTests : IClassFixture<V3290DefautsTests.Valley>
{
    /// <summary>L'aire des Vallons, chargée une fois pour la classe.</summary>
    public sealed class Valley : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3290_" + Guid.NewGuid().ToString("N"));

        public Valley()
        {
            Directory.CreateDirectory(_folder);
            AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
            a.Advance(0.05);
            Whole = a.Map.Whole;
            Relief = GroundRelief.For(Whole);
        }

        public AdventureMap Whole { get; }
        public GroundRelief Relief { get; }
        public void Dispose() => Directory.Delete(_folder, true);
    }

    private readonly Valley _valley;

    public V3290DefautsTests(Valley valley) => _valley = valley;

    private static List<(double X, double Z)> Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();

    private static string Source(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    private static void Sound(StyleMesh mesh, string name)
    {
        Assert.NotEmpty(mesh.Triangles);
        Assert.Equal(mesh.Vertices.Count, mesh.Uvs.Count);
        Assert.Equal(0, mesh.Triangles.Count % 3);
        Assert.All(mesh.Triangles, t => Assert.InRange(t, 0, mesh.Vertices.Count - 1));
        Assert.All(mesh.Vertices, v => Assert.True(double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z), name));
        Assert.All(mesh.Uvs, uv => Assert.True(double.IsFinite(uv.Item1) && double.IsFinite(uv.Item2), name));
    }

    // --- Pierres taillées ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_pierre_taillee_garde_son_emprise_et_sa_hauteur()
    {
        var stones = _valley.Whole.Obstacles.Where(o => CutStones.KindOf(o.Id) != CutStoneKind.None).ToList();
        Assert.Equal(21, stones.Count);   // 6 blocs, le front, 2 murs, 6 pierres de la mine, 2 piles de pont, 4 blocs d'ancrage
        foreach (SpaceObstacle o in stones)
        {
            var p = Points(o);
            double x0 = p.Min(q => q.X), x1 = p.Max(q => q.X), z0 = p.Min(q => q.Z), z1 = p.Max(q => q.Z), high = CutStones.HeightOf(o.Id);
            foreach ((int, int) facing in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                StyleMesh mesh = CutStones.Shape(o.Id, x0, z0, x1, z1, facing);
                Sound(mesh, o.Id);
                Assert.InRange(mesh.Vertices.Max(v => v.Y), high - 0.15, high + 0.15);
                Assert.True(mesh.Vertices.Min(v => v.Y) < -0.1, o.Id + " : posé sur le sol, pas enfoncé");
                // Rien ne sort de l'emprise, sauf des éclats de taille que l'on enjambe.
                foreach (StyleVector v in mesh.Vertices)
                {
                    double outside = Math.Max(Math.Max(x0 - v.X, v.X - x1), Math.Max(z0 - v.Z, v.Z - z1));
                    Assert.True(outside < 0.06 || (v.Y <= CutStones.ChipHeight + 0.01 && outside <= CutStones.ChipReach + 0.15), FormattableString.Invariant($"{o.Id} : {outside:0.00} m dehors à {v.Y:0.00} m de haut"));
                }
            }
            // La même pierre à chaque appel.
            Assert.Equal(CutStones.Shape(o.Id, x0, z0, x1, z1, (0, 1)).Vertices, CutStones.Shape(o.Id, x0, z0, x1, z1, (0, 1)).Vertices);
        }
    }

    [Fact]
    public void Les_blocs_de_la_carriere_ne_se_ressemblent_pas()
    {
        var shapes = Enumerable.Range(1, 6).Select(i => CutStones.Shape("bloc" + i, 0, 0, 4, 3, (0, 1))).ToList();
        Assert.Equal(6, shapes.Select(s => string.Join(";", s.Vertices.Take(40).Select(v => FormattableString.Invariant($"{v.X:0.000},{v.Y:0.000},{v.Z:0.000}")))).Distinct().Count());
        // Plus une boîte : chacun est fait de plusieurs pierres (une boîte a 12 triangles).
        Assert.All(shapes, s => Assert.InRange(s.Triangles.Count / 3, 300, 4000));
        Assert.True(Enumerable.Range(1, 6).Select(i => CutStones.HeightOf("bloc" + i)).Distinct().Count() >= 4);
    }

    [Theory]
    [InlineData(null, CutStoneKind.None)]
    [InlineData("", CutStoneKind.None)]
    [InlineData("bloc7", CutStoneKind.Pile)]   // un bloc ajouté plus tard à la carrière en est un
    [InlineData("bloc_rocher_chute", CutStoneKind.None)]
    [InlineData("bloc_autel_corrompu", CutStoneKind.None)]
    [InlineData("front_de_taille", CutStoneKind.Face)]
    [InlineData("front_de_taille_mine", CutStoneKind.None)]
    [InlineData("eboulement_nord", CutStoneKind.None)]
    [InlineData("maison10", CutStoneKind.None)]
    public void Pierre_taillee_par_identifiant(string? id, CutStoneKind kind) => Assert.Equal(kind, CutStones.KindOf(id));

    [Fact]
    public void Cout_des_pierres_taillees()
    {
        int triangles = _valley.Whole.Obstacles.Where(o => CutStones.KindOf(o.Id) != CutStoneKind.None).Sum(o =>
        {
            var p = Points(o);
            return CutStones.Shape(o.Id, p.Min(q => q.X), p.Min(q => q.Z), p.Max(q => q.X), p.Max(q => q.Z), (0, 1)).Triangles.Count / 3;
        });
        Assert.InRange(triangles, 20_000, 45_000);   // toute la vallée réunie ; un dessin par obstacle, comme avant
        Sound(CutStones.Spoil("tas_eclats", 1.5), "tas d'éclats");
        Assert.True(CutStones.Spoil("tas_eclats", 1.5).Vertices.Max(v => v.Y) < 1.2);
    }

    // --- Crêtes -------------------------------------------------------------------------------------------------------------------------------------------

    private IEnumerable<(string Id, List<(double X, double Z)> Points)> Ridges() => _valley.Whole.Obstacles.Where(o => CragLooks.Covers(o.Id, Points(o))).Select(o => (o.Id, Points(o)));

    private GroundRelief Relief => _valley.Relief;

    private double At(double x, double z) => _valley.Relief.Height(x, z);

    /// <summary>
    /// Relecture indépendante de la PR #451 : mesuré sur les vraies formes, sur le vrai relief. Chaque triangle des rochers et chaque point des pans posés tombent dans
    /// une case d'un demi-mètre ; de chaque côté de la bande, tous les demi-mètres, la moitié de bande de ce côté montre de la roche au-dessus du sol où l'on s'arrête.
    /// </summary>
    [Theory]
    [InlineData(DeviceTier.Full)]
    [InlineData(DeviceTier.Modest)]
    [InlineData(DeviceTier.Phone)]
    public void La_roche_se_voit_partout_ou_la_falaise_arrete(DeviceTier tier)
    {
        Assert.Equal(new[] { "falaise_collines", "falaise_crete" }, Ridges().Select(r => r.Id).OrderBy(i => i, StringComparer.Ordinal));
        foreach ((string id, var points) in Ridges())
        {
            var f = ValleyLooks.FrameOf(points);
            int count = (int)(f.Length / 0.5) + 1, lanes = 12;
            var rock = new double[count, lanes];
            for (int i = 0; i < count; i++) for (int k = 0; k < lanes; k++) rock[i, k] = double.MinValue;
            void Put(double x, double y, double z)
            {
                double u = x * f.DirX + z * f.DirZ - f.A0, v = x * f.NormalX + z * f.NormalZ - f.Mid + f.Depth / 2;
                int i = (int)Math.Floor(u / 0.5), k = (int)Math.Floor(v / f.Depth * lanes);
                if (i >= 0 && i < count && k >= 0 && k < lanes) rock[i, k] = Math.Max(rock[i, k], y);
            }
            foreach (ValleyProp p in CragLooks.Pans(id, points, tier))
            {
                (double ground, double slant, double stretch) = CragLooks.Pose(p, At);
                (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
                double sin = Math.Sin(slant * Math.PI / 180), cos = Math.Cos(slant * Math.PI / 180);
                for (double a = -0.495; a < 0.5; a += 0.01)
                    for (double b = -0.49; b < 0.5; b += 0.07)
                    {
                        double h = p.Height * stretch * CragLooks.Profile(p.Model, a, b), s = a * p.Along * cos - h * sin, t = b * p.Across;
                        if (h > 0) Put(p.X + ax * s - az * t, ground - p.Sink + a * p.Along * sin + h * cos, p.Z + az * s + ax * t);
                    }
            }
            StyleMesh mesh = CragLooks.Shape(CragLooks.Stones(id, points, tier, At), At);
            for (int n = 0; n < mesh.Triangles.Count; n += 3)
            {
                StyleVector a = mesh.Vertices[mesh.Triangles[n]], b = mesh.Vertices[mesh.Triangles[n + 1]], c = mesh.Vertices[mesh.Triangles[n + 2]];
                for (int i = 0; i <= 4; i++)
                    for (int j = 0; j <= 4 - i; j++)
                    {
                        StyleVector q = a * (i / 4.0) + b * (j / 4.0) + c * ((4 - i - j) / 4.0);
                        Put(q.X, q.Y, q.Z);
                    }
            }
            for (int i = 0; i < count; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    double Ground(double u, double v) => Relief.Height((f.A0 + u) * f.DirX + (f.Mid + v) * f.NormalX, (f.A0 + u) * f.DirZ + (f.Mid + v) * f.NormalZ);
                    double stop = Ground(i * 0.5, side * f.Depth / 2), best = 0;
                    for (int n = Math.Max(0, i - 2); n <= Math.Min(count - 1, i + 1); n++)
                        for (int k = 0; k <= lanes / 2; k++)
                        {
                            int lane = side < 0 ? k : lanes - 1 - k;
                            if (rock[n, lane] > stop) best = Math.Max(best, rock[n, lane] - Math.Max(stop, Ground(n * 0.5 + 0.25, ((lane + 0.5) / lanes - 0.5) * f.Depth)));
                        }
                    Assert.True(best >= CragLooks.LowestStop - 0.15, FormattableString.Invariant($"{id} ({tier}) à {i * 0.5:0.0} m, côté {side} : {best:0.00} m de roche"));
                }
        }
    }

    [Fact]
    public void Les_deux_trous_de_la_relecture_sont_combles()
    {
        // (324, 1146) sur 3 m et (344, 1141) sur 2,5 m : la roche restait sous le terrain ; le pan 32 y était jusqu'à 2,2 m dessous.
        var (id, points) = Ridges().Single(r => r.Id == "falaise_crete");
        var f = ValleyLooks.FrameOf(points);
        var pans = CragLooks.Pans(id, points);
        var bare = CragLooks.Stops(points, pans, CragLooks.Stones(id, points), At);
        var stops = CragLooks.Stops(points, pans, CragLooks.Stones(id, points, DeviceTier.Full, At), At);
        foreach ((double x, double z) in new[] { (324.0, 1146.0), (344.0, 1141.0) })
        {
            double u = x * f.DirX + z * f.DirZ - f.A0;
            Assert.All(stops.Where(s => Math.Abs(s.U - u) < 4), s => Assert.True(s.High >= CragLooks.LowestStop));
        }
        Assert.True(bare.Count(s => s.High < 0.5) > 50, "sans le relief, la crête a des trous : la mesure les voit");
        // Aucun pan ne flotte, aucun ne disparaît sous le terrain.
        foreach ((string ridge, var band) in Ridges())
            foreach (ValleyProp p in CragLooks.Pans(ridge, band))
            {
                (double ground, double slant, double stretch) = CragLooks.Pose(p, At);
                (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
                double sin = Math.Sin(slant * Math.PI / 180), cos = Math.Cos(slant * Math.PI / 180), shown = -9;
                Assert.InRange(stretch, 1, CragLooks.StretchMost);
                for (int i = 0; i <= 20; i++)
                    for (int j = -2; j <= 2; j++)
                    {
                        double a = (i / 20.0 - 0.5) * p.Along, b = j / 4.0 * p.Across, foot = ground - p.Sink + a * sin, soil = Relief.Height(p.X + ax * a * cos - az * b, p.Z + az * a * cos + ax * b);
                        Assert.True(foot < soil, FormattableString.Invariant($"{p.Id} flotte de {foot - soil:0.00} m"));
                        shown = Math.Max(shown, foot + p.Height * stretch * CragLooks.Profile(p.Model, a / p.Along * 0.99, b / p.Across * 0.99) * cos - soil);
                    }
                Assert.True(shown >= 1.5, FormattableString.Invariant($"{p.Id} : {shown:0.00} m au-dessus du sol au mieux"));
            }
    }

    [Fact]
    public void Ce_qui_arrete_reste_dans_la_bande()
    {
        foreach ((string id, var points) in Ridges())
        {
            var f = ValleyLooks.FrameOf(points);
            foreach (ValleyProp p in CragLooks.Pans(id, points))
            {
                (double ax, double az) = ValleyLooks.AxisOf(p.Yaw);
                double v = p.X * f.NormalX + p.Z * f.NormalZ - f.Mid, reach = p.Along / 2 * Math.Abs(ax * f.NormalX + az * f.NormalZ) + p.Across / 2 * Math.Abs(ax * f.DirX + az * f.DirZ);
                Assert.True(Math.Abs(v) + reach <= f.Depth / 2 + 1e-6, $"{p.Id} sort de la bande");
                Assert.True(p.Height - p.Sink >= CragLooks.RidgeLow - 1e-9 && p.Sink > 0.4, p.Id);
            }
            foreach (CragStone s in CragLooks.Stones(id, points, DeviceTier.Full, At))
            {
                double v = Math.Abs(s.X * f.NormalX + s.Z * f.NormalZ - f.Mid), over = v + Math.Max(s.Rx, s.Rz) - f.Depth / 2;
                Assert.True(s.Height <= CragLooks.StepOver + 1e-9 ? over <= CragLooks.Spill + 0.31 : over <= 1e-6, FormattableString.Invariant($"{s.Id} : {over:0.00} m dehors, haut de {s.Height:0.00} m"));
                Assert.True(s.Sink > 0, s.Id);
            }
        }
    }

    [Fact]
    public void La_crete_n_a_plus_de_creneaux()
    {
        foreach ((string id, var points) in Ridges())
        {
            var f = ValleyLooks.FrameOf(points);
            var pans = CragLooks.Pans(id, points);
            var at = pans.Select(p => p.X * f.DirX + p.Z * f.DirZ).ToList();
            var steps = at.Zip(at.Skip(1), (a, b) => b - a).ToList();
            Assert.All(steps, s => Assert.True(s > 0));
            static double Spread(IReadOnlyCollection<double> v) => Math.Sqrt(v.Average(x => (x - v.Average()) * (x - v.Average()))) / v.Average();
            Assert.True(Spread(steps) > 0.25, "pas réguliers");              // avant : 0
            Assert.True(Spread(pans.Select(p => p.Height - p.Sink).ToList()) > 0.25, "hauteurs pareilles");   // avant : moins de 0,06
            Assert.True(Spread(pans.Select(p => p.Along).ToList()) > 0.2, "longueurs pareilles");            // avant : 0
            Assert.Equal(2, pans.Select(p => p.Model).Distinct().Count());
            Assert.True(pans.Select(p => Math.Round(p.Yaw)).Distinct().Count() > pans.Count / 6, "tous dans le même sens");
            // Des trouées : là où deux pans ne se touchent pas.
            int gaps = Enumerable.Range(1, pans.Count - 1).Count(i => at[i] - pans[i].Along * 0.46 > at[i - 1] + pans[i - 1].Along * 0.46 + 2);
            Assert.True(gaps >= pans.Count / 6, $"{id} : {gaps} trouées");
        }
    }

    [Fact]
    public void La_zone_et_les_cases_se_partagent_les_eboulis()
    {
        var all = CragLooks.Layout(_valley.Whole, DeviceTier.Full, Relief);
        Assert.Equal(all.Count, all.Select(s => s.Id).Distinct().Count());
        Assert.Equal(all.Select(s => (s.Id, s.X, s.Z, s.Height)), CragLooks.Layout(_valley.Whole, DeviceTier.Full, Relief).Select(s => (s.Id, s.X, s.Z, s.Height)));
        Assert.InRange(all.Count, 3000, 4500);
        (double, double, double, double) window = (-256 - 110, 1024 - 110, 110, 1280 + 110);
        var seen = CragLooks.ForZone(all, window).Select(s => s.Id).ToList();
        Assert.NotEmpty(seen);
        for (double x = -1908; x < 1700; x += 128)
            for (double z = -1614; z < 1700; z += 128)
                seen.AddRange(CragLooks.ForCell(all, x, z, x + 128, z + 128, window).Select(s => s.Id));
        Assert.Equal(all.Select(s => s.Id).OrderBy(i => i, StringComparer.Ordinal), seen.OrderBy(i => i, StringComparer.Ordinal));
        Assert.Throws<ArgumentNullException>(() => CragLooks.Layout(null!));
        // Un rocher part du point le plus bas de son sol : sur une pente, rien ne flotte.
        CragStone stone = all.First(s => s.Height > 1.5);
        StyleMesh mesh = CragLooks.Shape(new[] { stone }, (x, z) => 0.5 * x);
        Sound(mesh, stone.Id);
        Assert.True(mesh.Vertices.Min(v => v.Y) < 0.5 * (stone.X - Math.Min(stone.Rx, stone.Rz) * 0.7));
        // Le coût d'une case : la plus chargée reste sous 25 000 triangles, en un dessin.
        double most = 0;
        for (double x = -1908; x < 1700; x += 128)
            for (double z = -1614; z < 1700; z += 128)
                most = Math.Max(most, CragLooks.Shape(CragLooks.ForCell(all, x, z, x + 128, z + 128, null), null).Triangles.Count / 3.0);
        Assert.InRange(most, 1000, 25_000);
    }

    [Fact]
    public void Frontieres_des_cretes_et_penchant()
    {
        static List<(double X, double Z)> Band(double length, double depth) => new() { (0, 0), (length, 0), (length, depth), (0, depth) };
        Assert.False(CragLooks.Covers("falaise_x", Band(CragLooks.Shortest - 1, 6)));
        Assert.True(CragLooks.Covers("falaise_x", Band(CragLooks.Shortest, 6)));
        Assert.False(CragLooks.Covers("falaise_x", Band(CragLooks.Longest + 1, 6)));
        Assert.False(CragLooks.Covers("falaise_x", Band(200, ValleyLooks.GreatCliffDepth)));
        Assert.False(CragLooks.Covers("eboulement_nord", Band(200, 6)));
        Assert.False(CragLooks.Covers(null, Band(200, 6)));
        Assert.False(CragLooks.Covers("falaise_x", null));
        Assert.Empty(CragLooks.Pans("falaise_x", Band(10, 6)));
        Assert.Empty(CragLooks.Stones("falaise_x", Band(10, 6)));
        // La plus courte, la plus fine : des pans quand même, dans la bande.
        Assert.All(CragLooks.Pans("falaise_x", Band(CragLooks.Shortest, 1.2)), p => Assert.True(p.Along > 0 && p.Across > 0 && p.Across <= 1.2 + 1e-9));
        Assert.Equal(0.0, CragLooks.Slant(0, 10, 0), 9);
        Assert.Equal(-CragLooks.Slant(3, 10, 0), CragLooks.Slant(-3, 10, 0), 9);
        foreach (double along in new[] { 0.0, 5, 12, 28 })
            foreach (double rise in new[] { -1000.0, -20, -3, 0, 3, 20, 1000 })
            {
                // Jamais plus loin de la pente que SlantGap d'un bout à l'autre, penché en plus ou non.
                double slope = Math.Atan2(rise, Math.Max(0.1, along)) * 180 / Math.PI, free = Math.Atan2(CragLooks.SlantGap, Math.Max(0.1, along)) * 180 / Math.PI;
                Assert.All(new[] { -5.0, 0, 5 }, lean => Assert.InRange(CragLooks.Slant(rise, along, lean), slope - free - 1e-9, slope + free + 1e-9));
            }
        Assert.True(CragLooks.Slant(1, 10, 0) > 0 && CragLooks.Slant(1, 10, 0) < 5.8);
    }

    [Fact]
    public void Les_grands_rochers_s_effacent_par_troncons()
    {
        // Relecture : un rocher de 2 à 7 m cachait le héros. Les grands sont groupés par tronçon, chaque groupe est un occulteur ; les pierrailles, non.
        var all = CragLooks.Layout(_valley.Whole, DeviceTier.Full, Relief);
        var groups = CragLooks.Groups(all);
        Assert.Equal(all.Select(s => s.Id).OrderBy(i => i, StringComparer.Ordinal), groups.SelectMany(g => g.Stones).Select(s => s.Id).OrderBy(i => i, StringComparer.Ordinal));
        Assert.Single(groups, g => !g.Tall);
        Assert.InRange(groups.Count, 100, 160);   // 2 088 m de bandes en tronçons de 16 m
        foreach ((bool tall, var stones) in groups)
        {
            Assert.All(stones, s => Assert.Equal(tall, s.Height >= CragLooks.TallStone));
            if (tall) Assert.True(stones.Max(s => s.X + s.Rx) - stones.Min(s => s.X - s.Rx) < CragLooks.StretchMeters + 6.5, stones[0].Id);
        }
        Assert.Empty(CragLooks.Groups(Array.Empty<CragStone>()));
        Assert.Throws<ArgumentNullException>(() => CragLooks.Groups(null!));
        string view = Source("SpaceView.Campagne.cs");
        Assert.Contains("if (tall) AddModelOccluders(go);", view);
        // Ombres : aucune sans ombres de décor, pas celles des pierrailles sur une machine modeste, dans la zone comme dans les cases.
        Assert.Contains("StreamingProfile.For(tier).DetailShadows && (tall || !PerfRules.Reduced(tier))", view);
        Assert.Contains("if (!CragShadow(tall)) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;", view);
        Assert.Contains("AddMesh(root, \"Éboulis\", vertices, triangles, material, shadows, uvs)", Source("CellStreamView.cs"));
        // Tirés une fois, sur un fil de calcul, et refaits seulement si le sol des crêtes change.
        Assert.Contains("Task.Run(() => CragLooks.Layout(whole, tier, relief))", view);
        string key = CragLooks.GroundKey(_valley.Whole, Relief);
        Assert.Equal(key, CragLooks.GroundKey(_valley.Whole, GroundRelief.For(_valley.Whole)));
        Assert.NotEqual(key, CragLooks.GroundKey(_valley.Whole, null));
        Assert.Throws<ArgumentNullException>(() => CragLooks.GroundKey(null!, Relief));
    }

    // --- Hameau pillé -------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_hameau_pille_fume_hors_des_maisons()
    {
        Place hamlet = Zone().Places.Single(p => p.Id == "hameau");
        var walls = _valley.Whole.Obstacles.Select(o => (IReadOnlyList<(double X, double Z)>)Points(o)).ToList();
        // Avant : une fumée sortait d'une maison.
        Assert.Contains(EventLooks.Aftermath(hamlet), s => s.Kind == "fumee" && walls.Any(w => StyleRules.InsideDistance(s.X, s.Z, w) > 0));
        var spots = PillageLooks.Spots(hamlet, walls);
        Assert.Equal((3, 6), (spots.Count(s => s.Kind == "fumee"), spots.Count(s => s.Kind == "debris")));
        Assert.All(spots, s => Assert.All(walls, w => Assert.True(StyleRules.InsideDistance(s.X, s.Z, w) <= -(s.Kind == "fumee" ? PillageLooks.HearthGap : PillageLooks.CrateGap) + 1e-6, $"{s.Kind} {s.X:0.0} {s.Z:0.0}")));
        Assert.Equal(spots, PillageLooks.Spots(hamlet, walls));
        Assert.Equal(9, PillageLooks.Spots(hamlet, null).Count);
        Assert.Throws<ArgumentNullException>(() => PillageLooks.Spots(null!, walls));
        for (int i = 0; i < 6; i++)
        {
            StyleMesh hearth = PillageLooks.Hearth("f" + i), crate = PillageLooks.Crate("c" + i);
            Sound(hearth, "foyer");
            Sound(crate, "caisse");
            Assert.InRange(hearth.Vertices.Max(v => v.Y), 0.3, 1.4);
            Assert.InRange(crate.Vertices.Max(v => v.Y), 0.4, 0.8);
            Assert.All(hearth.Vertices.Concat(crate.Vertices), v => Assert.True(v.X * v.X + v.Z * v.Z < 1.9 * 1.9));
        }
    }

    [Fact]
    public void Aucune_fumee_en_boule_pleine()
    {
        string events = Source("WorldEventsView.cs"), scars = Source("ScarsView.cs"), dungeon = Source("DungeonView.cs"), smoke = Source("SoftSmoke.cs");
        Assert.DoesNotContain("AnimateSmoke", events);
        Assert.Contains("SoftSmoke.Pillage(", events);
        Assert.Contains("SoftSmoke.Mist(", scars);
        Assert.Contains("DungeonMood.Puff(\"vapeur\"", dungeon);   // V3.28.1 : la vapeur d'un piège à gaz a ses propres bouffées
        Assert.DoesNotContain("PrimitiveType", dungeon);
        Assert.Contains("Effects.SmokeMaterial", smoke);
        Assert.DoesNotContain("PrimitiveType", smoke);
        Assert.Contains("OnDestroy", smoke);   // ses maillages et matières sont rendus
        Assert.Contains("wood = ArenaView.MakeMaterial(new Color(0.36f, 0.25f, 0.16f));   // sans le catalogue : une matière à soi, rendue avec le reste\n                keeper._materials.Add(wood);",
            smoke.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_fumees_suivent_la_nuit_et_le_brouillard()
    {
        string smoke = Source("SoftSmoke.cs"), shader = Source("Particule.shader");
        // La brume des cicatrices, dehors, s'assombrit la nuit comme la fumée du pillage.
        Assert.Contains("if (outside) system.gameObject.AddComponent<SoftSmoke>().Follow(new[] { system }, color, thin);", smoke);
        Assert.Contains("StyleWorld.NightShare", smoke);
        Assert.Matches(@"SoftSmoke\.Mist\([^;]*0\.16f, true\)", Source("ScarsView.cs"));
        // Le brouillard les efface au loin ; neutre pour tout autre usage du même shader (étincelles, pluie, embruns, nappes à la couleur du brouillard).
        Assert.Contains("_Brume (\"Effacée par le brouillard\", Range(0, 1)) = 0", shader);
        Assert.Contains("#pragma multi_compile_fog", shader);
        Assert.Contains("lerp(1.0, saturate(clair), _Brume)", shader);
        Assert.Contains("_fogged.SetFloat(\"_Brume\", 1f);", smoke);
        Assert.Equal(new[] { "SoftSmoke.cs" }, Directory.GetFiles(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS"), "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("\"_Brume\"", StringComparison.Ordinal)).Select(Path.GetFileName));
    }

    // --- Fin des ombres -----------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_soleil_de_nos_matieres_s_eteint_avec_les_ombres()
    {
        // Au-delà des ombres portées, URP donne la coordonnée (0, 0, z du monde) : sans le fondu de fin d'ombre, une bande du monde entre z = 0 et
        // z = 1 m se lisait dans l'ombre (le fil bleu-noir des collines). Aucun shader du jeu ne demande l'ombre du soleil (GetMainLight avec une place, ou la
        // carte d'ombre elle-même) autrement que par EdsSoleil ; UniversalFragmentPBR d'URP a son propre fondu.
        string assets = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS");
        var shadowed = new Regex(@"GetMainLight\s*\(\s*[^)\s]|MainLightRealtimeShadow\s*\(|MainLightShadow\s*\(|SampleShadowmap\s*\(");
        var files = new[] { "*.shader", "*.hlsl", "*.cginc" }.SelectMany(p => Directory.GetFiles(assets, p, SearchOption.AllDirectories)).ToList();
        Assert.True(files.Count > 20);
        var readers = new List<string>();
        foreach (string file in files)
        {
            string name = Path.GetFileName(file), text = Regex.Replace(File.ReadAllText(file), @"//[^\n]*", "");
            if (name == "SoleilOmbre.hlsl")
            {
                Assert.Single(shadowed.Matches(text));
                Assert.Contains("lerp(soleil.shadowAttenuation, half(1.0), GetMainLightShadowFade(positionWS))", text);
                continue;
            }
            Assert.False(shadowed.IsMatch(text), name + " lit l'ombre du soleil sans la fin des ombres");
            if (!text.Contains("EdsSoleil(", StringComparison.Ordinal)) continue;
            readers.Add(Path.GetFileNameWithoutExtension(file));
            Assert.True(text.IndexOf("Lighting.hlsl", StringComparison.Ordinal) is int light and >= 0 && light < text.IndexOf("#include \"SoleilOmbre.hlsl\"", StringComparison.Ordinal), name);
        }
        Assert.Equal(new[] { "Berge", "Campagne", "Crue", "Dessous", "Feuillage", "Herbe", "Neige", "Objet", "Sol" }, readers.OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal(2, Regex.Matches(Source("Feuillage.shader"), @"EdsSoleil\(").Count);   // V3.29.2 : l'ombre, et l'ombre un peu plus près du soleil
    }

    [Fact]
    public void Les_vues_appellent_la_campagne_une_fois()
    {
        string zone = Source("SpaceView.cs"), cells = Source("CellStreamView.cs"), envers = Source("SpaceView.Envers.cs");
        Assert.Single(Regex.Matches(zone, @"CampagneObstacle\("));
        Assert.Single(Regex.Matches(zone, @"CragDecor\("));
        Assert.Single(Regex.Matches(zone, @"QuarrySpoil\("));
        Assert.Single(Regex.Matches(cells, @"SpaceView\.CragCell\("));
        Assert.Contains("RiftFoot(door);", envers);
        // La lumière d'une faille est dans sa fente (à 7 cm du voile, 25 cm d'ouverture), avec le shader des déchirures : plus une lame posée devant le rocher.
        string campaign = Source("SpaceView.Campagne.cs");
        Assert.Contains("RiftSlant = 5.4f, RiftTip = 3.8f, RiftShift = 0.03f, RiftOff = 0.07f;", campaign);
        Assert.Contains("quad.localScale = new Vector3(1.5f, 4.9f, 1f);", campaign);
        Assert.Contains("WorldEventsView.NewTear(", campaign);
    }
}
