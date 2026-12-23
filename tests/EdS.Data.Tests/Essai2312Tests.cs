using System.Text;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>Essai en jeu du 23 décembre 2026 : la neige, les étals, les images, la brume, la crue, l'orage, la Nuit Rouge (docs/ESSAI_JOUE_2026-12-23.md).</summary>
[Trait("Category", "Runtime")]
public sealed class Essai2312Tests
{
    private static readonly Lazy<AdventureSession> Session = new(() => AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"),
        Path.Combine(Path.GetTempPath(), "eds_essai2312_" + Guid.NewGuid().ToString("N"), "sauvegarde.json")));

    private static readonly Lazy<GroundRelief> Relief = new(() => GroundRelief.For(Session.Value.Map.Whole));

    private static string Script(string file, string folder = "Game") =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, file)).Replace("\r\n", "\n");

    // --- 1. La neige de la place -------------------------------------------------------------------------------------------------------

    /// <summary>Hauteur de la nappe en (x, z), prise triangle par triangle (la plus haute ; moins l'infini hors d'elle).</summary>
    private static double[,] Raster(IEnumerable<SnowMesh> meshes, int points, double step)
    {
        var top = new double[points, points];
        for (int r = 0; r < points; r++)
            for (int c = 0; c < points; c++) top[r, c] = double.NegativeInfinity;
        foreach (SnowMesh s in meshes)
        for (int t = 0; t < s.Triangles.Length; t += 3)
        {
            (double X, double Y, double Z) P(int k) => (s.Positions[3 * s.Triangles[t + k]], s.Positions[3 * s.Triangles[t + k] + 1], s.Positions[3 * s.Triangles[t + k] + 2]);
            var (a, b, c) = (P(0), P(1), P(2));
            double area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
            Assert.True(area < 0, "face vers le haut (triangle dans le sens des aiguilles d'une montre vu d'en haut)");
            int c0 = (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) / step - 1e-6), c1 = (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / step + 1e-6);
            int r0 = (int)Math.Ceiling(Math.Min(a.Z, Math.Min(b.Z, c.Z)) / step - 1e-6), r1 = (int)Math.Floor(Math.Max(a.Z, Math.Max(b.Z, c.Z)) / step + 1e-6);
            for (int r = r0; r <= r1; r++)
                for (int q = c0; q <= c1; q++)
                {
                    double x = q * step, z = r * step;
                    double u = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area, v = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area;
                    if (u < -1e-4 || v < -1e-4 || u + v > 1 + 1e-4) continue;
                    top[r, q] = Math.Max(top[r, q], a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y));
                }
        }
        return top;
    }

    /// <summary>La place du Bourg, au pas (0,93 m) et aux arrondis de la carte des hauteurs d'un PC modeste.</summary>
    private static float[,] Bourg(int points)
    {
        var heights = new float[points, points];
        for (int r = 0; r < points; r++)
            for (int c = 0; c < points; c++)
                heights[r, c] = (float)(Math.Round((Relief.Value.Height(-1150 + c * Cell, -80 + r * Cell) + 3) / Range * 32766) / 32766);
        return heights;
    }

    private const double Cell = 474.0 / 512, Range = 420;

    [Theory]
    [InlineData(DeviceTier.Modest)]
    [InlineData(DeviceTier.Phone)]
    public void La_neige_du_Bourg_couvre_tout_le_sol_sans_trou(DeviceTier tier)
    {
        const int Points = 129;
        SnowDetail detail = SnowDetail.For(tier);
        float[,] heights = Bourg(Points);
        SnowSheet sheet = SnowSheet.Build(heights, Cell * (Points - 1), Cell * (Points - 1), Range, detail);
        Assert.Equal(SnowSheet.TilesPerSide * SnowSheet.TilesPerSide, sheet.Tiles.Count);
        // Chaque finesse seule, puis toutes mêlées d'une tuile à l'autre : jamais une fente, jamais le sol au-dessus de la neige à la distance où elle sert.
        for (int mix = 0; mix <= detail.From.Count; mix++)
        {
            int Level(int tile) => mix < detail.From.Count ? mix : (tile * 7 + tile / 8) % detail.From.Count;
            double[,] top = Raster(sheet.Tiles.Select((t, i) => t.Levels[Level(i)]), 4 * (Points - 1) + 1, Cell / 4);
            double lowest = double.MaxValue;
            for (int r = 0; r < top.GetLength(0); r++)
                for (int c = 0; c < top.GetLength(1); c++)
                {
                    // Le sol de Unity, quelle que soit la diagonale de sa maille : la plus haute des deux.
                    int i = Math.Min(Points - 2, r / 4), j = Math.Min(Points - 2, c / 4);
                    double v = r / 4.0 - i, u = c / 4.0 - j, a = heights[i, j], b = heights[i, j + 1], d = heights[i + 1, j], e = heights[i + 1, j + 1];
                    double main = u >= v ? a + (b - a) * u + (e - b) * v : a + (d - a) * v + (e - d) * u;
                    double other = u + v <= 1 ? a + (b - a) * u + (d - a) * v : e + (d - e) * (1 - u) + (b - e) * (1 - v);
                    Assert.False(double.IsNegativeInfinity(top[r, c]), $"fente en {r}, {c}, mélange {mix}");
                    lowest = Math.Min(lowest, top[r, c] - Math.Max(main, other) * Range);
                }
            double lift = SnowSheet.LiftAt(detail.Lift, mix < detail.From.Count ? detail.From[mix] : detail.From[^1]);
            Assert.True(-lowest < lift, $"finesse {mix} : le sol perce de {-lowest:0.000} m une neige à {lift:0.000} m");
        }
        int Triangles(int level) => sheet.Tiles.Sum(t => t.Levels[level].Triangles.Length / 3);
        Assert.True(Triangles(0) > Triangles(1) && Triangles(1) > Triangles(2) && Triangles(0) < 2 * (Points - 1) * (Points - 1));
    }

    [Theory]
    [InlineData(DeviceTier.Full)]
    [InlineData(DeviceTier.Modest)]
    [InlineData(DeviceTier.Phone)]
    public void La_neige_reste_pres_du_sol_et_ne_monte_qu_au_loin(DeviceTier tier)
    {
        SnowDetail detail = SnowDetail.For(tier);
        Assert.Equal(0, detail.From[0]);
        Assert.InRange(detail.Lift, 0.02, 0.05);
        foreach (double d in new[] { 0.0, 14, SnowSheet.FarFrom }) Assert.Equal(detail.Lift, SnowSheet.LiftAt(detail.Lift, d), 9);
        Assert.InRange(SnowSheet.LiftAt(detail.Lift, 1000), 0.3, 0.36);
        // À la distance où chaque finesse commence à servir, sa hauteur couvre son écart au sol et l'arrondi de la carte des hauteurs.
        for (int i = 0; i < detail.From.Count; i++) Assert.True(SnowSheet.LiftAt(detail.Lift, detail.From[i]) >= detail.Tolerances[i] + SnowSheet.HeightStep - 0.0005, $"finesse {i}");
        // Une tuile ne change pas de finesse à chaque pas autour d'une limite.
        Assert.Equal((0, 0, 1, 1, 0), (detail.LevelAt(44, 0), detail.LevelAt(46, 0), detail.LevelAt(49, 0), detail.LevelAt(46, 1), detail.LevelAt(44, 1)));
        // Le shader fait le même calcul, et ne lève rien au-dessus de l'eau mince (-0,3 m).
        string shader = Script("NeigeSol.hlsl");
        Assert.Contains("max(0.0, distance - 28.0) * max(0.0035, pixels * pixel)", shader, StringComparison.Ordinal);
        Assert.Contains("smoothstep(-0.3, -0.12, sol)", shader, StringComparison.Ordinal);
        Assert.Equal((28, 0.0035, -0.3), (SnowSheet.FarFrom, SnowSheet.FarSlope, StyleRules.WaterLevel));
    }

    [Fact]
    public void Un_sol_plat_a_de_grandes_mailles_et_une_bosse_des_petites_sans_fente()
    {
        SnowDetail detail = SnowDetail.For(DeviceTier.Modest);
        var flat = new float[17, 17];
        IReadOnlyList<SnowMesh> Meshes() => SnowSheet.Build(flat, 16, 16, 10, detail).Tiles.Select(t => t.Levels[0]).ToList();
        Assert.Equal(32, Meshes().Sum(m => m.Triangles.Length / 3));
        flat[6, 6] = 0.1f;   // un mètre, au milieu d'une grande maille
        IReadOnlyList<SnowMesh> bump = Meshes();
        double[,] top = Raster(bump, 17, 1);
        Assert.Equal(1, top[6, 6], 3);
        Assert.All(top.Cast<double>(), y => Assert.False(double.IsNegativeInfinity(y)));
        // Chaque arête intérieure appartient à deux triangles, d'une tuile à l'autre aussi : aucune fente entre une grande maille et sa voisine fine.
        var edges = new Dictionary<((float, float), (float, float)), int>();
        foreach (SnowMesh m in bump)
        {
            (float X, float Z) At(int v) => (m.Positions[3 * v], m.Positions[3 * v + 2]);
            for (int t = 0; t < m.Triangles.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    var (a, b) = (At(m.Triangles[t + k]), At(m.Triangles[t + (k + 1) % 3]));
                    var key = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                    edges[key] = edges.GetValueOrDefault(key) + 1;
                }
            Assert.All(Enumerable.Range(0, m.VertexCount), i => Assert.True(m.Normals[3 * i + 1] > 0));
        }
        bool Rim((float X, float Z) p) => p.X is 0 or 16 || p.Z is 0 or 16;
        Assert.All(edges, e => Assert.True(e.Value == 2 || (e.Value == 1 && Rim(e.Key.Item1) && Rim(e.Key.Item2)), $"{e.Key} : {e.Value}"));
        Assert.Throws<ArgumentNullException>(() => SnowSheet.Build(null!, 1, 1, 1, detail));
        Assert.Throws<ArgumentNullException>(() => SnowSheet.Build(flat, 1, 1, 1, null!));
        // Un nombre de mailles qui n'est pas un multiple de quatre : la dernière est plus petite, le bord est atteint.
        SnowSheet odd = SnowSheet.Build(new float[7, 6], 5, 6, 10, detail);
        Assert.Equal((5f, 6f), (odd.Tiles.Max(t => t.MaxX), odd.Tiles.Max(t => t.MaxZ)));
        Assert.Equal(0, odd.Tiles[0].Distance(1, 0, 1));
        Assert.Equal(5, odd.Tiles[0].Distance(-3, 4, 1), 6);
    }

    [Fact]
    public void La_neige_du_sol_est_branchee()
    {
        string cover = Script("SnowCover.cs"), shader = Script("Neige.shader");
        Assert.Contains("SnowSheet.Build(heights, size.x, size.z, size.y, detail)", cover, StringComparison.Ordinal);
        Assert.Contains("mesh.UploadMeshData(true);", cover, StringComparison.Ordinal);
        Assert.Contains("while (_laying.Elapsed.TotalMilliseconds < LayBudgetMs)", cover, StringComparison.Ordinal);   // posée sur plusieurs images
        Assert.Contains("failures >= MostFailures) return;", cover, StringComparison.Ordinal);   // pas de relance sans fin
        Assert.Contains("!StyleWorld.GroundReady(data)) return;", cover, StringComparison.Ordinal);   // jamais la neige d'un sol encore plat
        Assert.Contains("_Sol.x, _Sol.y", shader, StringComparison.Ordinal);
        Assert.Contains("NeigeTassee(p, ", shader, StringComparison.Ordinal);
        Assert.Contains("DrapedShape(\"" + WinterLook.PavingName + "\" + road.Id", Script("SpaceView.cs"), StringComparison.Ordinal);
    }

    // --- 2. Les images nettes ----------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Assets/EdS/Interface/Resources/EdsInterface/Logo/1024/logo_06.png", SharpImage.Mips)]
    [InlineData("Assets\\EdS\\Interface\\Resources\\EdsEtals\\etals.png", SharpImage.Mips)]
    [InlineData("Assets/EdS/Interface/Resources/EdsInterface/Icones/x.png", SharpImage.Mips)]
    [InlineData("Assets/EdS/Interface/Resources/EdsInterface/Titre/1280/titre_01.jpg", SharpImage.Plain)]
    [InlineData("Assets/EdS/Interface/Resources/EdsInterface/Peintes/x.png", SharpImage.None)]   // déjà sans versions réduites
    [InlineData("Assets/EdS/Modeles/Decor/bourg_kit/x.png", SharpImage.None)]
    [InlineData(null, SharpImage.None)]
    public void Les_images_de_l_interface_echappent_a_la_reduction(string? path, SharpImage expected) => Assert.Equal(expected, MachineTier.SharpOf(path!));

    [Fact]
    public void Aucun_nouveau_reimport_general()
    {
        // Un AssetPostprocessor ajouté, ou sa version changée, fait réimporter toutes les images du projet (une heure chez Damien) : docs/UNITY.md.
        string editor = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor");
        var found = Directory.EnumerateFiles(editor, "*.cs").SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f),
            @"class (\w+) : AssetPostprocessor[\s\S]*?GetVersion\(\) => (\d+)").Select(m => m.Groups[1].Value + " " + m.Groups[2].Value)).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(PostprocessorsKnown, found);
        Assert.Equal(PostprocessorsKnown.Length, Directory.EnumerateFiles(editor, "*.cs").Sum(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"class \w+ : AssetPostprocessor").Count));
        Assert.Contains("EdsSharpTextures.Sort();", Script("EdsStyle.Construction.cs", "Editor"), StringComparison.Ordinal);
    }

    private static readonly string[] PostprocessorsKnown =
        { "EdsBourgKitTextures 1", "EdsCardTextures 1", "EdsHorizonTextures 1", "EdsInterfaceTextures 1", "EdsLoadingTextures 1", "EdsStallTextures 1" };

    // --- 3. L'écran titre --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_interface_se_cache_avant_tout_le_reste_sous_l_ecran_titre()
    {
        string game = Script("EdsGame.cs"), late = game.Substring(game.IndexOf("private void LateUpdate()", StringComparison.Ordinal));
        int hide = late.IndexOf("if (!shown) _hud.Hide();", StringComparison.Ordinal);
        Assert.True(hide > 0 && hide < late.IndexOf("_photo.Draw(", StringComparison.Ordinal) && hide < late.IndexOf("UpdateBook(", StringComparison.Ordinal));
        string quit = game.Substring(game.IndexOf("LeaveAdventure();   // la partie est sauvegardée", StringComparison.Ordinal), 1200);
        Assert.Contains("_hud?.Hide();", quit, StringComparison.Ordinal);
    }

    // --- 4. Les étals ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_etal_est_sur_un_sol_plat_avec_son_decor()
    {
        AdventureSession a = Session.Value;
        Assert.Equal(7, a.StallsBook!.Stalls.Count);
        foreach (EdS.Data.Stalls.ArtisanStall s in a.StallsBook.Stalls)
        {
            double x = s.At.X.Raw / 10000.0, z = s.At.Z.Raw / 10000.0, fx = s.Facing.X.Raw / 10000.0, fz = s.Facing.Z.Raw / 10000.0, ground = Relief.Value.Height(x, z);
            double Under(double right, double front) => Relief.Value.Height(x + right * fz + front * fx, z - right * fx + front * fz);
            foreach ((double r, double f) in new[] { (-1.35, 0.7), (1.35, 0.7), (-1.35, -0.7), (1.35, -0.7) })   // les quatre poteaux
                Assert.True(Math.Abs(Under(r, f) - ground) < 0.03, $"{s.Id} : poteau à {Under(r, f) - ground:0.00} m");
            foreach (StallPiece p in StallLooks.Props(s.Profession, false).Where(p => p.Y == 0))   // paniers, sacs, billots posés à côté
                Assert.True(Math.Abs(Under(p.X, p.Z) - ground) < 0.05, $"{s.Id} : {p.Shape} à {Under(p.X, p.Z) - ground:0.00} m");
        }
    }

    // --- 5 et 6. L'échoppe et l'auberge ------------------------------------------------------------------------------------------------

    [Fact]
    public void La_fenetre_de_l_echoppe_dit_une_fois_de_ta_main_et_garde_le_prix_a_part()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_essai2312_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, V3242TestData.Scenarios, EssaiSave.StallPlace).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, V3242TestData.Scenarios, path);
        a.Advance(0.1);
        Assert.True(a.Interact());
        StallBagLine tart = a.StallBag().Single(l => l.Item == "item.tarte_renversee_aux_pommes");
        Assert.Equal(1, tart.Text.Split("de ta main").Length - 1);
        Assert.True(a.PlaceOnStall(tart.Place, 1));
        StallSlotLine slot = a.StallSlots().Single(l => l.Item == tart.Item);
        Assert.Equal(1, slot.Name.Split("de ta main").Length - 1);
        Assert.EndsWith(" ×1", slot.Name, StringComparison.Ordinal);
        Assert.Matches(@"^\d+ cuivre$", slot.Price);
        Assert.DoesNotContain("cuivre", slot.Name, StringComparison.Ordinal);
        string view = Script("StallView.cs");
        Assert.Contains("Hud.Plain(slots[i].Name), 1)", view, StringComparison.Ordinal);
        Assert.Contains("slots[i].Price, 1)", view, StringComparison.Ordinal);
    }

    [Fact]
    public void L_auberge_du_Bourg_n_a_qu_un_nom()
    {
        Assert.Equal("Auberge de l'Aube", Session.Value.Text("text.v214.enseigne.auberge"));
        Assert.DoesNotContain("Auberge du Seuil", File.ReadAllText(Path.Combine(DataDirectory, "world", "texts", "fr.json")), StringComparison.Ordinal);
    }

    // --- 7. La brume du matin ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_brume_declaree_par_le_monde_se_voit()
    {
        // La capture : jour 18 affiché (17 du monde), 4 h 50 : le monde déclare bien la brume, à 507 pour mille ; elle finissait à 526 m.
        WeatherState mist = WorldWeather.At("zone.vallons", 17, 290);
        Assert.Equal(WeatherKind.Mist, mist.Kind);
        WeatherLook look = WeatherCycle.Look(mist, DayCycle.At(290));
        (double, double End) before = FogRules.Range(315, 900, look.FogStart, look.FogEnd, 1, 0);
        Assert.InRange(before.End, 500, 550);
        (double start, double end) = AirLooks.WithMist(before, look.Mist);
        Assert.InRange(end, 180, 260);   // légère : on voit le lac, plus l'horizon
        Assert.InRange(start, 1, 60);
        // La même brume sur téléphone (vue de 600 m).
        Assert.InRange(AirLooks.WithMist(FogRules.Range(210, 600, look.FogStart, look.FogEnd, 1, 0), look.Mist).End, 140, 220);
        // Plus forte, plus proche ; jamais plus loin que la pluie ou une cicatrice ; sans brume, rien ne change.
        Assert.InRange(AirLooks.WithMist((315, 900), 1).End, 79, 81);
        Assert.Equal((5, 40), AirLooks.WithMist((5, 40), 0.9));
        Assert.Equal((315, 900), AirLooks.WithMist((315, 900), 0));
        Assert.True(AirLooks.WithMist((0, 900), 1).Start < AirLooks.WithMist((0, 900), 1).End);
        // Les nappes basses : autour de la caméra, jamais sur elle, moins sur une petite machine.
        for (int i = 0; i < 200; i++)
        {
            (double x, double z) = AirLooks.BankPlace(i);
            Assert.InRange(Math.Sqrt(x * x + z * z), AirLooks.BankNear, AirLooks.BankFar);
        }
        Assert.True(AirLooks.Banks(DeviceTier.Phone) < AirLooks.Banks(DeviceTier.Modest) && AirLooks.Banks(DeviceTier.Modest) < AirLooks.Banks(DeviceTier.Full));
        Assert.Equal(0, AirLooks.BankAlpha(0));
        // Une nappe couchée ne se pose que sur un sol presque plat, au-dessus de son point le plus haut (un bord droit la trahirait sur une pente).
        Assert.Equal(1.2, AirLooks.BankGround(1, 1.1, 1.2, 1, 1.05));
        Assert.Null(AirLooks.BankGround(1, 1, 2, 1, 1));
        Assert.Throws<ArgumentNullException>(() => AirLooks.BankGround(null!));
        Assert.Contains("AirLooks.WithMist((start, end), weather.Mist)", Script("StyleWorld.cs"), StringComparison.Ordinal);
        Assert.Contains("_mist.Update((float)look.Mist, camera, deltaTime)", Script("StyleWeather.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(900)]   // PC modeste
    [InlineData(6000)]  // PC complet
    [InlineData(600)]   // téléphone
    public void La_brume_se_leve_et_se_dissipe_sans_saut(double view)
    {
        // De 3 h 50 à 9 h 40, au plus fort de ce que le monde déclare, quart de minute par quart de minute.
        foreach (int peak in new[] { 550, 1000 })
        {
            (double Start, double End)? before = null;
            for (double minute = 230; minute <= 580; minute += 0.25)
            {
                int whole = (int)minute;
                double mist = (WorldWeather.MistAt(peak, whole) + (WorldWeather.MistAt(peak, whole + 1) - WorldWeather.MistAt(peak, whole)) * (minute - whole)) / 1000.0;
                (double Start, double End) at = AirLooks.WithMist(FogRules.Range(view * 0.35, view, 1 - mist, 1 - 0.82 * mist, 1, 0), mist);
                Assert.True(at.Start >= 0 && at.Start < at.End);
                if (mist == 0) Assert.Equal((view * 0.35, view), at);
                if (before is { } b) Assert.True(Math.Abs(at.End - b.End) < view * 0.02 && Math.Abs(at.Start - b.Start) < view * 0.02, $"{minute} : {b} puis {at}");
                before = at;
            }
        }
        // Au seuil même : la plus petite brume ne change presque rien.
        (double s, double e) = AirLooks.WithMist((view * 0.35, view), 0.001);
        Assert.InRange(e, view * 0.99, view);
        Assert.InRange(s, view * 0.345, view * 0.35);
        for (double m = 0; m < 0.99; m += 0.01) Assert.True(AirLooks.WithMist((view * 0.35, view), m + 0.01).End < AirLooks.WithMist((view * 0.35, view), m).End);
    }

    // --- 8. La crue --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_crue_noie_l_herbe_du_lit_et_laisse_celle_de_la_rive()
    {
        AdventureMap map = Session.Value.Map.Whole;
        IReadOnlyList<(double X, double Z)> Strip(string id) => map.Obstacles.Single(o => o.Id == id).Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();
        FloodCourse course = Assert.Single(FloodCourse.Build(FloodCourse.Waters(map.Obstacles), new[] { Strip("riviere_vallee_gue_sud"), Strip("riviere_vallee_gue_nord") }));
        FloodSheet sheet = course.Sheet((x, z) => Relief.Value.Height(x, z));
        var cover = new FloodCover(sheet);
        foreach (double ford in course.Fords)
        {
            (double x, double z, double fx, double fz) = course.At(ford);
            foreach (double across in new[] { -2.5, 0, 2.5 }) Assert.True(cover.Drowns(x - fz * across, z + fx * across), $"gué {ford:0}, {across} m");
            foreach (double across in new[] { -FloodCourse.HalfWidth, FloodCourse.HalfWidth }) Assert.False(cover.Drowns(x - fz * across, z + fx * across));
            Assert.True(cover.Touches(x, z, 4));
        }
        // Aucune case noyée hors d'une eau assez profonde pour la cacher.
        for (int i = 0; i < sheet.X.Length; i++)
            if (sheet.Depth[i] < -0.3) Assert.False(cover.Drowns(sheet.X[i], sheet.Z[i]), $"sommet {i}");
        Assert.False(cover.Drowns(-1e6, 0) || cover.Drowns(1e6, 1e6) || cover.Drowns(double.NaN, 0));
        Assert.False(cover.Touches(-5000, -5000, 4));
        Assert.Throws<ArgumentNullException>(() => new FloodCover(null!));
        // Les roseaux et les touffes du lit sont noyés, pas toute la rive.
        int under = RiverDecor.Reeds(map).Count(r => cover.Drowns(r.X, r.Z));
        Assert.InRange(under, 1, RiverDecor.Reeds(map).Count - 1);
        Assert.Contains("FieldMask.Flood(f.Cover, risen > 0.5f)", Script("MeteoView.Flood.cs"), StringComparison.Ordinal);
        Assert.Contains("DrownPlants();", Script("SpaceView.cs"), StringComparison.Ordinal);
        string water = Script("Crue.hlsl");
        Assert.DoesNotContain("filets", water, StringComparison.Ordinal);   // plus de rubans d'écume dans le sens du courant
        Assert.DoesNotContain("couture", water, StringComparison.Ordinal);
    }

    // --- 9. L'orage --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_brume_prend_le_gris_de_l_orage()
    {
        DayLight day = DayCycle.At(10 * 60);
        StyleTint Shown(WeatherKind kind)
        {
            WeatherLook look = WeatherCycle.Look(WeatherCycle.Typical(kind), day);
            StyleTint t = look.FogTint;
            return AirLooks.Fog(new StyleTint(0.76 * t.R, 0.83 * t.G, 0.91 * t.B), look, day.Night);
        }
        double Light(StyleTint c) => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;
        StyleTint clear = Shown(WeatherKind.Clear), shower = Shown(WeatherKind.Shower), storm = Shown(WeatherKind.Storm);
        Assert.Equal((0.76, 0.83, 0.91), (clear.R, clear.G, clear.B));
        Assert.True(Light(storm) < Light(shower) && Light(shower) < Light(clear));
        Assert.InRange(Light(storm), 0.3, 0.5);   // un gris d'orage lisible, ni bleu clair ni noir
        Assert.True(storm.B / storm.R < clear.B / clear.R, "plus gris que bleu");
        // Le jour, l'orage reste le plus sombre des temps, mais se lit ; la nuit ne change pas.
        WeatherLook s = WeatherCycle.Look(WeatherCycle.Typical(WeatherKind.Storm), day), r = WeatherCycle.Look(WeatherCycle.Typical(WeatherKind.Shower), day);
        Assert.True(s.Sun < r.Sun && s.Ambient < r.Ambient);
        Assert.True(s.Ambient >= 0.75 && s.Exposure >= -0.1);
        WeatherLook night = WeatherCycle.Look(WeatherCycle.Typical(WeatherKind.Storm), DayCycle.At(0));
        Assert.Equal((0.1, 0.81, -0.32), (Math.Round(night.Sun, 6), Math.Round(night.Ambient, 6), Math.Round(night.Exposure, 6)));
        Assert.Equal(0.18, AirLooks.HorizonVeil(WeatherLook.Clear), 6);
        Assert.True(AirLooks.HorizonVeil(s) > 0.8);
        // Le ciel part de cette brume : au ras des collines, exactement sa couleur.
        string sky = Script("CielOrage.hlsl");
        Assert.Contains("couleur = lerp(couleur, horizon, bande);", sky, StringComparison.Ordinal);
        Assert.Contains("StyleWorld.HorizonVeil", Script("HorizonView.cs"), StringComparison.Ordinal);
    }

    // --- 10 et 11. La neige la nuit ----------------------------------------------------------------------------------------------------

    [Fact]
    public void La_lune_a_sa_couleur_des_son_lever()
    {
        DayLight moon = DayCycle.At(0);
        for (int minute = 21 * 60 + 30; minute < 24 * 60; minute++)
        {
            DayLight light = DayCycle.At(minute);
            Assert.True(light.Moon);
            Assert.Equal(moon.SunTint, light.SunTint);   // plus d'orangé du couchant dans la lune : la neige restait mauve jusqu'à 22 h 30
        }
        Assert.Equal(0, DayCycle.At(21 * 60 + 30).SunLevel, 6);   // la couleur change lumière éteinte
        Assert.True(DayCycle.At(21 * 60 + 29).SunTint.R > DayCycle.At(21 * 60 + 29).SunTint.B);   // le couchant, lui, reste orangé
    }

    [Fact]
    public void La_veille_de_la_Nuit_Rouge_la_neige_reste_bleue()
    {
        Assert.Equal(0, MoonLooks.SnowShareOf(0));
        Assert.Equal(0, MoonLooks.SnowShareOf(MoonLooks.OmenRed));
        Assert.Equal(MoonLooks.SnowShare, MoonLooks.SnowShareOf(MoonLooks.RedNightRed), 9);
        Assert.InRange(MoonLooks.SnowShareOf(0.6), 0.4, 0.7);
        var blue = new StyleTint(0.08, 0.1, 0.27);
        StyleTint omen = MoonLooks.RedSnow(blue, 1, MoonLooks.OmenRed);
        Assert.Equal((blue.R, blue.G, blue.B), (omen.R, omen.G, omen.B));
        Assert.Contains("MoonLooks.SnowShareOf(redMoon)", Script("StyleWorld.cs"), StringComparison.Ordinal);
    }
}
