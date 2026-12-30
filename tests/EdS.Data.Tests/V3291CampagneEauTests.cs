using System.Text.Json;
using EdS.Data.Zones;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>V3.29.1 : les rives et les chemins de la campagne (docs/CAMPAGNE_EAU.md) : leur écart au vrai bord et aux points des données, les ouvrages, les budgets.</summary>
[Trait("Category", "Runtime")]
public sealed class V3291CampagneEauTests
{
    private static readonly Lazy<AdventureMap> Whole = new(() => AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"),
        Path.Combine(Path.GetTempPath(), "eds_v3291_" + Guid.NewGuid().ToString("N"), "sauvegarde.json")).Map.Whole);

    private static readonly Lazy<ShoreLooks> Shore = new(() => ShoreLooks.Of(Whole.Value));
    private static readonly Lazy<PathLooks> Paths = new(() => PathLooks.Of(Whole.Value));
    private static readonly Lazy<GroundRelief> Relief = new(() => GroundRelief.For(Whole.Value));
    private static readonly double Hero = ZoneValidator.CharacterRadius.Raw / 10000.0;

    private static double M(EdS.Domain.Numerics.Fixed v) => v.Raw / 10000.0;

    private static IReadOnlyList<(double X, double Z)> Water(string id) => Whole.Value.Obstacles.Single(o => o.Id == id).Points.Select(p => (M(p.X), M(p.Z))).ToList();

    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    /// <summary>Des points du vrai bord de toutes les eaux, un tous les <paramref name="step"/> m : place, sens de l'eau.</summary>
    private static IEnumerable<(double X, double Z, double Nx, double Nz)> Edge(double step)
    {
        var waters = ShoreLooks.WatersOf(Whole.Value.Obstacles);
        foreach (var b in StyleRules.UnionBoundary(waters))
        {
            double ex = b.X1 - b.X0, ez = b.Z1 - b.Z0, l = Math.Sqrt(ex * ex + ez * ez);
            if (l < 1) continue;
            double nx = -ez / l, nz = ex / l;
            if (!waters.Any(w => StyleRules.InsideDistance((b.X0 + b.X1) / 2 + nx * 0.05, (b.Z0 + b.Z1) / 2 + nz * 0.05, w) > 0)) (nx, nz) = (-nx, -nz);
            for (double t = step / 2; t < l; t += step) yield return (b.X0 + ex * t / l, b.Z0 + ez * t / l, nx, nz);
        }
    }

    /// <summary>Hauteur de la rive dessinée (le maillage, pas la formule) : sa pente entre ses sommets, d'un demi-mètre en un demi-mètre.</summary>
    private sealed class Drawn
    {
        private readonly Dictionary<(int, int), (double Y, double A)> _at = new();

        public Drawn(ShoreMesh mesh)
        {
            for (int i = 0; i < mesh.Vertices.Count; i++)
                _at[((int)Math.Round(mesh.Vertices[i].X / ShoreLooks.Cell), (int)Math.Round(mesh.Vertices[i].Z / ShoreLooks.Cell))] = (mesh.Vertices[i].Y, mesh.Colors[i].A);
        }

        public (double Y, double A)? At(double x, double z)
        {
            int c = (int)Math.Floor(x / ShoreLooks.Cell), r = (int)Math.Floor(z / ShoreLooks.Cell);
            double u = x / ShoreLooks.Cell - c, v = z / ShoreLooks.Cell - r;
            if (!_at.TryGetValue((c, r), out var a) || !_at.TryGetValue((c + 1, r), out var b) || !_at.TryGetValue((c, r + 1), out var d) || !_at.TryGetValue((c + 1, r + 1), out var e)) return null;
            double Mix(double p, double q, double s, double t) => (p + (q - p) * u) * (1 - v) + (s + (t - s) * u) * v;
            return (Mix(a.Y, b.Y, d.Y, e.Y), Mix(a.A, b.A, d.A, e.A));
        }
    }

    // --- 1. L'écart au vrai bord --------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_ligne_d_eau_affichee_reste_a_moins_d_un_metre_soixante_du_vrai_bord_et_jamais_du_cote_de_la_terre()
    {
        var gaps = new List<double>();
        int closed = 0;
        foreach (var e in Edge(1.0))
        {
            // Du pré vers l'eau : le premier point sous le niveau de l'eau.
            double line = double.NaN;
            for (double d = -3; d <= 4 && double.IsNaN(line); d += 0.02)
            {
                ShorePoint p = Shore.Value.At(e.X + e.Nx * d, e.Z + e.Nz * d);
                if (p.Lift < StyleRules.WaterLevel) line = p.Inside;
            }
            if (double.IsNaN(line)) closed++;   // au bout d'un bras de 3 m, contre son coin : le bout est arrondi
            else gaps.Add(line);
        }
        Assert.True(gaps.Count > 4000, $"{gaps.Count} points");
        Assert.True(closed < 40, $"{closed} points sans eau");
        // Et partout, pas seulement en face : au-delà de l'écart, de l'eau (ou un banc du lac, qu'un bras d'eau sépare de la rive) ; dehors, de la terre.
        foreach (var e in Edge(3.0))
            foreach (double d in new[] { -2.0, -0.6, -0.1, 0.05, ShoreLooks.Most + 0.03, 2.2, 3 })
            {
                ShorePoint p = Shore.Value.At(e.X + e.Nx * d, e.Z + e.Nz * d);
                if (p.Inside < 0.08) Assert.True(p.Lift > StyleRules.WaterLevel, $"de l'eau sur la terre en {e.X:0.0}, {e.Z:0.0}");
                else if (p.Inside > ShoreLooks.Most + 0.02 && (p.Kind != ShoreKind.Lake || p.Inside < p.Line + ShoreLooks.BarFrom)) Assert.True(p.Lift < StyleRules.WaterLevel, $"de la terre à {p.Inside:0.00} m dans l'eau");
            }
        Assert.InRange(gaps.Min(), 0.1, 0.4);
        Assert.InRange(gaps.Max(), 1.2, ShoreLooks.Most + 0.03);
        Assert.True(gaps.Average() < 0.9, $"{gaps.Average():0.00} m en moyenne");
        // Elle serpente : de la berge abrupte à la plage, sans jamais suivre le polygone.
        double middle = gaps.Average();
        Assert.True(Math.Sqrt(gaps.Average(g => (g - middle) * (g - middle))) > 0.22);
    }

    [Fact]
    public void Le_heros_ne_marche_ni_sur_l_eau_ni_au_dessus_d_un_trou()
    {
        Assert.Equal(0.5, Hero);
        // Au plus près où le moteur le laisse aller (son disque touche le vrai bord), et partout en deçà, le sol dessiné est celui où il se tient.
        foreach (var e in Edge(2.0))
            foreach (double d in new[] { Hero, Hero + 0.15, Hero + 0.5, Hero + 1, Hero + 3 })
            {
                ShorePoint p = Shore.Value.At(e.X - e.Nx * d, e.Z - e.Nz * d);
                if (p.Inside > -Hero + 1e-6) continue;   // un coin : on est déjà contre l'autre rive
                Assert.InRange(p.Lift, 0, 0.05);
            }
    }

    [Fact]
    public void Le_maillage_cache_le_bord_droit_de_l_eau_et_le_lit_du_terrain_reste_dessous()
    {
        ShoreMesh mesh = Shore.Value.Bank((-100, -200, 200, 100), (x, z) => 0);
        var drawn = new Drawn(mesh);
        int seen = 0;
        foreach (var e in Edge(0.35))
        {
            if (e.X < -95 || e.X > 195 || e.Z < -195 || e.Z > 95) continue;
            seen++;
            // Au vrai bord, où la nappe d'eau s'arrête net : la terre est opaque et au-dessus de l'eau.
            var at = drawn.At(e.X, e.Z);
            Assert.NotNull(at);
            Assert.True(at!.Value.Y > StyleRules.WaterLevel + 0.02, $"le bord de la nappe se voit en {e.X:0.0}, {e.Z:0.0} : {at.Value.Y:0.00}");
            Assert.True(at.Value.A > 0.8);
            // Le terrain (mailles d'un mètre sur un PC modeste) passe sous la rive à son pied, où qu'en tombent les points.
            for (int k = 0; k < 6; k++)
            {
                double from = 0.15 - k * 0.95 / 6, y = -(ShoreLooks.Dig(from) + (ShoreLooks.Dig(from + 0.95) - ShoreLooks.Dig(from)) * (0.15 - from) / 0.95);
                Assert.True(y < at.Value.Y, $"le terrain perce la rive : {y:0.00}");
            }
        }
        Assert.True(seen > 800);
        Assert.Equal(StyleRules.RiverBed, ShoreLooks.Dig(1), 9);
        Assert.Equal(0, ShoreLooks.Dig(-0.3), 9);
        Assert.Equal(0, ShoreLooks.Wet(0));   // la terre du bord est celle de la rive : plus de bande peinte dans le pré
        Assert.Equal(0, ShoreLooks.Dig(double.NegativeInfinity));
        Assert.Equal(0, ShoreLooks.Wet(double.NegativeInfinity));
    }

    [Fact]
    public void La_riviere_ne_se_ferme_jamais_et_va_d_une_rive_a_l_autre()
    {
        // Village et vallée : la largeur d'eau en travers du lit de 3 m, tous les demi-mètres.
        foreach ((double x0, double z0, double dx, double dz, double length) in new[] { (5.5, 25.0, 0.0, 1.0, 70.0), (338.0, 655.0, 0.493, 0.87, 140.0) })
        {
            var widths = new List<double>();
            var middles = new List<double>();
            for (double t = 0; t < length; t += 0.5)
            {
                double open = 0, sum = 0;
                for (double a = -1.5; a <= 1.5; a += 0.05)
                    if (Shore.Value.At(x0 + dx * t + dz * a, z0 + dz * t - dx * a).Lift < StyleRules.WaterLevel)
                    {
                        open += 0.05;
                        sum += a * 0.05;
                    }
                widths.Add(open);
                middles.Add(sum / Math.Max(open, 0.01));
            }
            Assert.True(widths.Min() > 0.7, $"l'eau se ferme : {widths.Min():0.00} m");
            Assert.InRange(widths.Average(), 1.2, 2.4);
            Assert.True(middles.Max() - middles.Min() > 0.5, $"{middles.Min():0.00} à {middles.Max():0.00} m");
        }
    }

    [Fact]
    public void L_etang_n_a_plus_ses_huit_coins()
    {
        // Le tournant de la ligne d'eau de l'étang entre deux directions voisines : sur l'octogone, tout est aux coins (jusqu'à 57 degrés d'un coup).
        var pond = Water("riviere_lac");
        (double cx, double cz) = (pond.Average(p => p.X), pond.Average(p => p.Z));
        (double X, double Z) Ray(double degrees, Func<double, double, bool> dry)
        {
            double a = degrees * Math.PI / 180, r = 3;
            while (!dry(cx + r * Math.Cos(a), cz + r * Math.Sin(a)) && r < 20) r += 0.02;
            return (cx + r * Math.Cos(a), cz + r * Math.Sin(a));
        }
        double Worst(Func<double, double, bool> dry)
        {
            // Hors des deux bouches de la rivière (au nord et au sud).
            var line = Enumerable.Range(0, 36).Select(i => -45 + i * 2.5).Select(d => Ray(d, dry)).ToList();
            double worst = 0;
            for (int i = 2; i + 2 < line.Count; i++)
            {
                double a = Math.Atan2(line[i].Z - line[i - 2].Z, line[i].X - line[i - 2].X), b = Math.Atan2(line[i + 2].Z - line[i].Z, line[i + 2].X - line[i].X), turn = Math.Abs(b - a);
                worst = Math.Max(worst, Math.Min(turn, 2 * Math.PI - turn) * 180 / Math.PI);
            }
            return worst;
        }
        double straight = Worst((x, z) => StyleRules.InsideDistance(x, z, pond) < 0), drawn = Worst((x, z) => Shore.Value.At(x, z).Lift > StyleRules.WaterLevel);
        Assert.True(straight > 50, $"{straight:0} degrés");
        Assert.True(drawn < straight - 5, $"{drawn:0} degrés, contre {straight:0}");
    }

    // --- 2. Le grand lac ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_grand_lac_a_des_plages_des_roselieres_et_des_bancs_separes_de_la_rive()
    {
        int beach = 0, reeds = 0, bars = 0, all = 0;
        for (double x = -80; x < 1000; x += 2)
        {
            if (x > 95 && x < 185) continue;   // la bande de glace et ses abords
            double z = x < 100 ? -930 + (x + 200) * 80 / 300 : -850;   // la rive nord
            all++;
            ShorePoint back = Shore.Value.At(x, z + 3);
            Assert.Equal(ShoreKind.Lake, back.Kind);
            if (back.Alpha > 0.5) beach++;
            bool bed = false, bar = false;
            double line = Shore.Value.At(x, z - 0.5).Line, first = double.NaN;
            for (double d = 0; d < 13; d += 0.1)
            {
                ShorePoint p = Shore.Value.At(x, z - d);
                bed |= d > 3 && p.Reeds > 0.5;
                if (p.Lift < StyleRules.WaterLevel) first = double.IsNaN(first) ? d : first;
                else if (!double.IsNaN(first))
                {
                    // Un banc qui affleure : de l'eau, et de la profonde, entre la rive et lui.
                    bar = true;
                    Assert.True(p.Inside > ShoreLooks.Most + 0.5, $"un banc à {p.Inside:0.0} m du bord en {x}");
                    Assert.True(p.Lift < StyleRules.WaterLevel + 0.2);
                }
            }
            if (bed) reeds++;
            if (bar) bars++;
        }
        Assert.InRange(beach / (double)all, 0.1, 0.6);
        Assert.InRange(reeds / (double)all, 0.12, 0.7);
        Assert.InRange(bars / (double)all, 0.02, 0.35);
    }

    [Fact]
    public void La_glace_du_lac_reste_libre_et_nette()
    {
        var strip = Water("riviere_glace_du_lac_marais");
        var mine = Shore.Value;
        bool On(double x, double z) => StyleRules.InsideDistance(x, z, strip) > -1.5;
        Assert.DoesNotContain(mine.Stones(Whole.Value), s => On(s.X, s.Z));
        Assert.DoesNotContain(mine.Reeds(Whole.Value), s => On(s.X, s.Z));
        Assert.DoesNotContain(mine.Roots(Whole.Value), s => On(s.X, s.Z));
        // Le voile des hauts-fonds ferait une tache brune sur la glace : il s'arrête avant.
        for (double z = -851; z > -870; z -= 0.5)
            for (double x = 149; x <= 171; x += 0.5)
            {
                ShorePoint p = mine.At(x, z);
                Assert.True(p.Shallow <= 0 && p.Reeds <= 0, $"voile sur la glace en {x}, {z}");
                Assert.True(z > -852 || p.Lift < StyleRules.WaterLevel);
            }
    }

    // --- 5. Les ouvrages ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Pont_moulin_murets_pontons_et_pecheurs_gardent_l_eau_a_leur_pied()
    {
        ShoreLooks mine = Shore.Value;
        // Le pont du village (axe z = -0,25), le moulin (sa roue sur la rive ouest), les murets de la haie qui finissent dans la rivière.
        foreach ((double x, double z, double toward) in new[] { (4.0, -0.25, 1.0), (7.0, -0.25, -1.0), (4.0, 7.0, 1.0), (4.0, 9.0, 1.0), (4.0, 11.0, 1.0), (4.0, 19.5, 1.0), (7.0, 19.5, -1.0) })
        {
            ShorePoint p = mine.At(x + toward * 0.05, z);
            Assert.InRange(p.Line, 0.2, 0.62);
            Assert.True(mine.At(x - toward * 0.02, z).Lift > -0.06, "le pied de l'ouvrage est sur la terre");
        }
        // Les pontons partent de la rive et arrivent dans l'eau ; les barques flottent ; ni roseaux, ni rochers sur eux.
        var props = LakeLooks.Layout(Whole.Value.Obstacles, Whole.Value.Roads);
        var stones = mine.Stones(Whole.Value);
        var reeds = mine.Reeds(Whole.Value);
        foreach (LakePlacement p in props)
        {
            if (p.Prop == LakeProp.Boat || p.Prop == LakeProp.JettyEnd) Assert.True(mine.At(p.X, p.Z).Lift < StyleRules.WaterLevel - 0.25, $"{p.Id} : échoué");
            if (p.Prop == LakeProp.Reeds) continue;
            Assert.DoesNotContain(stones, s => Math.Abs(s.X - p.X) + Math.Abs(s.Z - p.Z) < 1.4 && s.Top > 0);
            if (p.Prop == LakeProp.Boat || p.Prop == LakeProp.JettyEnd) Assert.DoesNotContain(reeds, s => Math.Abs(s.X - p.X) + Math.Abs(s.Z - p.Z) < 1.6);
            if (p.Id.EndsWith("/troncon1", StringComparison.Ordinal)) Assert.InRange(mine.At(p.X, p.Z).Line, 0, 0.65);
        }
        // Les postes de pêche sont ceux des données.
        using JsonDocument fishing = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "fishing.json")));
        var posts = fishing.RootElement.GetProperty("data").GetProperty("spots").EnumerateArray().ToDictionary(s => s.GetProperty("id").GetString()!,
            s => (s.GetProperty("position")[0].GetDouble(), s.GetProperty("position")[1].GetDouble()));
        Assert.Equal(new[] { posts["ponton_ouest"], posts["rive_est"], posts["gue_du_moulin"] }, ShoreCalm.FishingPosts);
    }

    [Fact]
    public void Pierres_roseaux_et_racines_ne_genent_personne_et_ne_flottent_pas()
    {
        ShoreLooks mine = Shore.Value;
        var stones = mine.Stones(Whole.Value);
        var reeds = mine.Reeds(Whole.Value);
        var tufts = mine.Tufts(Whole.Value);
        var roots = mine.Roots(Whole.Value);
        Assert.InRange(stones.Count, 500, 6000);
        Assert.InRange(reeds.Count, 2000, 30000);
        Assert.InRange(tufts.Count, 3000, 20000);
        Assert.InRange(roots.Count, 100, 2500);
        foreach (RiverStone s in stones)
        {
            ShorePoint p = mine.At(s.X, s.Z);
            Assert.True(TownRules.RoadAt(s.X, s.Z, Whole.Value.Roads).Edge > 0.5, "une pierre sur un chemin");
            Assert.True(p.Inside > 0 || s.Top < 0.3, $"une pierre de {s.Top:0.00} m sur la berge");
            // Assez enfoncée : son pied est sous le sol ou sous l'eau.
            Assert.True(s.Top - 2 * Math.Max(0.12, s.Radius * 0.85) < Math.Max(p.Lift, StyleRules.WaterLevel), $"une pierre flotte en {s.X:0.0}, {s.Z:0.0}");
        }
        foreach (var r in reeds.Where((_, i) => i % 7 == 0))
        {
            double foot = mine.Foot(r.X, r.Z);
            Assert.True(foot <= Math.Max(mine.At(r.X, r.Z).Lift, StyleRules.WaterLevel) + 1e-6, "un roseau flotte");
            Assert.True(foot > -0.7);
        }
        Assert.Equal(0f, mine.Foot(-40, -400));   // en plein pré
        foreach (ShoreRoot r in roots.Where((_, i) => i % 5 == 0))
        {
            StyleMesh shape = mine.RootShape(r);
            Assert.True(shape.Vertices.Max(v => v.Y) < 0.2);
            Assert.True(shape.Vertices.Min(v => v.Y) < StyleRules.WaterLevel, "elle finit dans l'eau");
            Assert.Equal(50, shape.Triangles.Count / 3);
        }
        // Toujours les mêmes.
        Assert.Equal(stones.Select(s => (s.X, s.Z)), ShoreLooks.Of(Whole.Value).Stones(Whole.Value).Select(s => (s.X, s.Z)));
    }

    [Fact]
    public void Un_gue_ouvert_est_un_lit_de_galets_ou_l_on_marche()
    {
        var fords = Whole.Value.Obstacles.Where(o => ShoreLooks.IsFord(o.Id)).ToList();
        Assert.Equal(new[] { "riviere_vallee_gue_nord", "riviere_vallee_gue_sud" }, fords.Select(o => o.Id).OrderBy(i => i, StringComparer.Ordinal));
        Assert.False(ShoreLooks.IsFord("riviere_nord"));
        Assert.False(ShoreLooks.IsFord("epave_gue_sud"));
        var mesh = new ShoreMesh();
        ShoreLooks.Fords(fords.Select(o => Water(o.Id)), (x, z) => Relief.Value.Height(x, z), mesh);
        Assert.InRange(mesh.Triangles.Count / 3, 300, 1500);
        foreach (var ford in fords.Select(o => Water(o.Id)))
        {
            (double cx, double cz) = (ford.Average(p => p.X), ford.Average(p => p.Z));
            int middle = Enumerable.Range(0, mesh.Vertices.Count).OrderBy(i => Math.Abs(mesh.Vertices[i].X - cx) + Math.Abs(mesh.Vertices[i].Z - cz)).First();
            Assert.True(mesh.Colors[middle].A > 0.9);
        }
        for (int i = 0; i < mesh.Vertices.Count; i++)   // à fleur du sol où l'on se tient, et perdu dans l'herbe autour
        {
            var v = mesh.Vertices[i];
            Assert.Equal(Relief.Value.Height(v.X, v.Z) + 0.05, v.Y, 9);
            if (fords.All(o => StyleRules.InsideDistance(v.X, v.Z, Water(o.Id)) < -0.95)) Assert.Equal(0, mesh.Colors[i].A);
        }
    }

    // --- 3 et budgets -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Budgets_des_maillages_de_pres_et_de_loin()
    {
        // Les fenêtres du jeu (474 m avec la marge) sur l'étang, le grand lac et la vallée.
        foreach ((double x, double z) in new[] { (5.5, -54.0), (40.0, -880.0), (340.0, 650.0) })
        {
            var rect = (x - 237, z - 237, x + 237, z + 237);
            ShoreMesh bank = Shore.Value.Bank(rect, (a, b) => Relief.Value.Height(a, b)), shoals = Shore.Value.Shoals(rect);
            Assert.InRange(bank.Triangles.Count / 3, 5000, 45000);
            Assert.True(shoals.Triangles.Count / 3 < 5000);
            Assert.All(bank.Colors, c => Assert.InRange(c.R + c.G + c.B, 0.02, 1.2));
            for (int t = 0; t < bank.Triangles.Count; t += 3)
            {
                var (ax, _, az) = bank.Vertices[bank.Triangles[t]];
                var (bx, _, bz) = bank.Vertices[bank.Triangles[t + 1]];
                var (cx, _, cz) = bank.Vertices[bank.Triangles[t + 2]];
                Assert.True((bz - az) * (cx - ax) - (bx - ax) * (cz - az) > 0, "face vers le bas");
            }
        }
        // Une case lointaine : la rive et les chemins, quelques centaines de triangles ; rien sous la fenêtre.
        RegionGrid grid = Whole.Value.Region!;
        double bx0 = grid.OriginX, bz0 = grid.OriginZ;
        int most = 0;
        for (int c = 0; c < grid.Columns; c++)
            for (int r = 0; r < grid.Rows; r++)
            {
                double x0 = bx0 + c * 128.0, z0 = bz0 + r * 128.0;
                ShoreMesh far = Shore.Value.Far((x0, z0, x0 + 128, z0 + 128), (-200, -200, 200, 200), WaterfallLooks.CellWater);
                most = Math.Max(most, far.Triangles.Count / 3);
                Assert.DoesNotContain(far.Vertices, v => v.X > -190 && v.X < 190 && v.Z > -190 && v.Z < 190);
            }
        Assert.InRange(most, 200, 1500);
    }

    // --- 4. Les chemins -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_chemins_dessines_restent_pres_des_points_des_donnees_qui_restent_sur_leur_terre()
    {
        double worst = 0;
        foreach (StyleRoad road in Whole.Value.Roads)
        {
            var axis = Paths.Value.Axis(road.Id);
            if (road.Paved)
            {
                Assert.Empty(axis);
                continue;
            }
            Assert.Equal(road.Points[0], (axis[0].X, axis[0].Z));
            Assert.Equal(road.Points[^1], (axis[^1].X, axis[^1].Z));
            foreach (var p in axis) worst = Math.Max(worst, TownRules.RoadAt(p.X, p.Z, new[] { road }).Edge + road.Width / 2);
            // La ligne des données, celle des PNJ et de la monture, tous les mètres : toujours sur la terre du chemin.
            for (int i = 0; i + 1 < road.Points.Count; i++)
            {
                (double X, double Z) a = road.Points[i], b = road.Points[i + 1];
                double l = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                for (double t = 0; t <= l; t += 1)
                {
                    double edge = Paths.Value.Nearest(a.X + (b.X - a.X) * t / l, a.Z + (b.Z - a.Z) * t / l).Edge;
                    Assert.True(edge <= -PathLooks.Kept, $"{road.Id} : la ligne des données à {-edge:0.00} m du bord");
                }
            }
        }
        Assert.InRange(worst, 0.6, PathLooks.Most);
    }

    [Fact]
    public void Les_virages_sont_arrondis_et_la_largeur_varie()
    {
        foreach (StyleRoad road in Whole.Value.Roads.Where(r => !r.Paved && r.Points.Count > 2))
        {
            var axis = Paths.Value.Axis(road.Id);
            for (int i = 1; i + 1 < axis.Count; i++)
            {
                (double ux, double uz) = (axis[i].X - axis[i - 1].X, axis[i].Z - axis[i - 1].Z);
                (double vx, double vz) = (axis[i + 1].X - axis[i].X, axis[i + 1].Z - axis[i].Z);
                double turn = Math.Abs(Math.Atan2(ux * vz - uz * vx, ux * vx + uz * vz)) * 180 / Math.PI;
                Assert.True(turn < 38, $"{road.Id} : {turn:0} degrés d'un coup");   // les données : jusqu'à 90
            }
            if (axis.Count > 30) Assert.True(axis.Max(p => p.Half) / axis.Min(p => p.Half) > 1.15, road.Id);
        }
        // Le virage de la mine (min_haut) : le dedans est usé bien au-delà de l'ancien bord, le dehors ne l'est plus jusqu'à la pointe.
        StyleRoad east = Whole.Value.Roads.Single(r => r.Id == "route_d_ambre_est");
        Assert.Contains((1000.0, 145.0), east.Points);
        double wide = Paths.Value.Axis("route_d_ambre_est").Where(p => Math.Abs(p.X - 1000) < 6 && Math.Abs(p.Z - 145) < 6).Max(p => p.Half);
        Assert.InRange(wide, 1.8, 4);
        Assert.Equal(new[] { 1, 0.8, 0.45, 0.25 }, new[] { "grand_rue", "route_d_ambre_est", "chemin_des_pontons", "sentier_de_l_arbre" }.Select(id => PathLooks.UseOf(Whole.Value.Roads.Single(r => r.Id == id))));
    }

    [Fact]
    public void La_terre_des_chemins_se_fond_et_garde_l_herbe_au_milieu_des_sentiers()
    {
        PathLooks paths = Paths.Value;
        // Le chemin des pontons, de 100 en 100 m : nu dans les ornières, plus vert au milieu, rien à trois mètres du bord.
        var axis = paths.Axis("chemin_des_pontons").Where(p => p.Z < -120 && p.Z > -840).ToList();
        double middle = axis.Average(p => paths.Weight(p.X, p.Z)), rut = axis.Average(p => paths.Weight(p.X + 0.8, p.Z));
        Assert.True(middle < rut - 0.08, $"milieu {middle:0.00}, ornière {rut:0.00}");
        Assert.All(axis, p => Assert.Equal(0, paths.Weight(p.X + p.Half + 3, p.Z)));
        // Une maille grossière ne peint pas le milieu : des perles.
        Assert.True(axis.Average(p => paths.Weight(p.X, p.Z, 0.93)) > middle + 0.05);
        // Le bord : ni une ligne droite, ni une marche.
        var soft = Enumerable.Range(0, 400).Select(i => paths.Weight(axis[i % axis.Count].X + 1.4, axis[i % axis.Count].Z)).ToList();
        Assert.Contains(soft, w => w > 0.8);
        Assert.Contains(soft, w => w < 0.2);
        // La place pavée ne change pas.
        foreach ((double x, double z) in new[] { (-1090.0, -35.0), (-1090.0, -29.3), (-1085.0, -41.2) })
            Assert.Equal(TownRules.RoadWeight(x, z, TownRules.RoadAt(x, z, Whole.Value.Roads.Where(r => r.Paved).ToList())), new PathLooks(Whole.Value.Roads.Where(r => r.Paved).ToList(), Array.Empty<(double, double)>()).Weight(x, z), 12);
        // Touffes et cailloux : au bord et au milieu, jamais gênants ; une seule fois par carte, partagés avec ses fenêtres.
        Assert.InRange(paths.Tufts().Count, 5000, 40000);
        Assert.InRange(paths.Stones().Count, 500, 5000);
        Assert.All(paths.Stones(), s => Assert.True(s.Top <= 0.125));
        Assert.Same(paths, PathLooks.Of(Whole.Value.Roads));
    }

    [Fact]
    public void Le_ruban_lointain_suit_l_axe_dessine()
    {
        RegionGrid grid = Whole.Value.Region!;
        CellDecorSet set = CellDecor.For(Whole.Value, grid, new RegionCell((int)((1000 - grid.OriginX) / 128), (int)((145 - grid.OriginZ) / 128)));
        CellRoad piece = Assert.Single(set.Roads, r => r.Id == "route_d_ambre_est");
        var axis = Paths.Value.Axis(piece.Id);
        Assert.All(piece.Points, p => Assert.True(Paths.Value.Nearest(p.X, p.Z).Across < 0.3));
        ShoreMesh ribbon = Paths.Value.Ribbon(piece.Points, (x, z) => Relief.Value.Height(x, z));
        Assert.Equal(0, ribbon.Vertices.Count % 7);
        Assert.InRange(ribbon.Triangles.Count / 3, 300, 1500);
        for (int i = 0; i < ribbon.Vertices.Count; i += 7)
        {
            Assert.Equal(0, ribbon.Colors[i].A);
            Assert.Equal(0, ribbon.Colors[i + 6].A);
            Assert.True(ribbon.Colors[i + 2].A > 0.99);
            Assert.Equal(Relief.Value.Height(ribbon.Vertices[i + 3].X, ribbon.Vertices[i + 3].Z) + 0.06, ribbon.Vertices[i + 3].Y, 6);
        }
        Assert.NotEmpty(axis);
    }

    // --- Branchements -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Branchements_dans_unity()
    {
        string view = Script("Game", "SpaceView.cs"), shores = Script("Game", "SpaceView.Rives.cs"), world = Script("Game", "StyleWorld.cs"), cells = Script("Game", "CellStreamView.cs"), berge = Script("Game", "Berge.shader");
        // La rive se calcule avant le sol, sur un fil ; le sol se creuse sous elle et reprend les chemins dessinés ; les anciens sols gardés sont refaits.
        Assert.True(view.IndexOf("ShoreBegin(map,", StringComparison.Ordinal) < view.IndexOf("StyleWorld.GroundDeferred(", StringComparison.Ordinal));
        Assert.Contains("_shore = Task.Run(", shores, StringComparison.Ordinal);
        Assert.Contains("soft ? ShoreLooks.Dig(inside) : StyleRules.ChannelDepth(inside)", world, StringComparison.Ordinal);
        Assert.Contains("paths.Weight(x, z, cell)", world, StringComparison.Ordinal);
        Assert.Contains("/{SoftBank}/{GroundVersion}", world, StringComparison.Ordinal);
        // Le voile se dessine après l'eau (3000) et avant la crue (3020), qui le couvre.
        Assert.Contains("renderQueue = 3005", world, StringComparison.Ordinal);
        Assert.Contains("\"Queue\" = \"Transparent+20\"", Script("Game", "Crue.shader"), StringComparison.Ordinal);
        Assert.Contains("_shore.Far(", cells, StringComparison.Ordinal);
        Assert.Contains("#include \"Berge.hlsl\"", berge, StringComparison.Ordinal);
        Assert.Contains("input.color.rgb * input.color.rgb", berge, StringComparison.Ordinal);
        Assert.Contains("Mathf.Sqrt((float)r)", shores, StringComparison.Ordinal);
    }
}
