using EdS.Data.Zones;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V3.28.0 : l'enveloppe des quatorze dessous (plan, lumières, maillages, matières, caméra). Affichage seulement.</summary>
public class V3280DessousTests
{
    private static readonly IReadOnlyDictionary<string, DungeonTheme> Themes = new Dictionary<string, DungeonTheme>
    {
        ["zone.mine_galeries"] = DungeonTheme.Mine, ["zone.mine_filons"] = DungeonTheme.Mine, ["zone.mine_cristaux"] = DungeonTheme.Cave, ["zone.grotte_cascade"] = DungeonTheme.Cave,
        ["zone.crypte_abbaye"] = DungeonTheme.Crypt, ["zone.crypte_tombeau"] = DungeonTheme.Crypt, ["zone.crypte_reliquaire"] = DungeonTheme.Crypt, ["zone.crypte_chapelle"] = DungeonTheme.Crypt,
        ["zone.egouts_collecteur"] = DungeonTheme.Sewer, ["zone.egouts_citerne"] = DungeonTheme.Sewer, ["zone.galeries_seuil"] = DungeonTheme.Gallery, ["zone.galeries_eclats"] = DungeonTheme.Gallery,
        ["zone.grottes_noyees_bassins"] = DungeonTheme.Drowned, ["zone.grottes_noyees_epaves"] = DungeonTheme.Drowned,
    };

    private static readonly Lazy<IReadOnlyDictionary<string, DungeonPlan>> Plans = new(() => Themes.Keys.ToDictionary(id => id,
        id => DungeonPlan.Of(V16TestData.Interiors.Single(z => z.Id == id), V16TestData.Interiors)!));

    public static IEnumerable<object[]> Zones => Themes.Keys.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Zones))]
    public void Le_plan_reconnait_le_theme_les_murs_et_les_portes(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        Assert.Equal(Themes[id], plan.Theme);
        ZoneDefinition zone = V16TestData.Interiors.Single(z => z.Id == id);
        Assert.Equal(zone.Setup.Space!.Obstacles.Count, plan.Boxes.Count);
        Assert.Equal(zone.Doors.Count, plan.Doors.Count);
        // Tous les obstacles des dessous sont des rectangles droits : leur boîte est leur emprise exacte.
        Assert.All(zone.Setup.Space.Obstacles, o => Assert.Equal(4, o.Points.Count));
        foreach (DungeonEdge e in plan.Edges)
        {
            (double x, double z) = e.At(e.Length / 2);
            Assert.True(plan.Rock(x + e.Nx * 0.05, z + e.Nz * 0.05) < 0, "un pan regarde la roche");
            Assert.True(plan.Rock(x - e.Nx * 0.05, z - e.Nz * 0.05) > 0, "un pan n'a pas de roche derrière lui");
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Les_lumieres_sont_stables_bornees_et_hors_des_murs(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
        Assert.Equal(lamps, DungeonLamps.For(plan));
        Assert.InRange(lamps.Count, 5, 40);
        Assert.Equal(lamps.Count, lamps.Select(l => l.Id).Distinct().Count());
        Assert.All(lamps, l =>
        {
            Assert.InRange(l.Range, 3, 24);
            Assert.InRange(l.Power, 1, 30);
            if (l.Kind != DungeonLampKind.Day) Assert.True(plan.Rock(l.X, l.Z) < 0.13, l.Id + " est dans la roche");
            if (l.Mounted) Assert.Equal(1, l.Nx * l.Nx + l.Nz * l.Nz, 6);
        });
        Assert.Equal(plan.Doors.Count(d => d.Door.Outside), lamps.Count(l => l.Kind == DungeonLampKind.Day));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<DungeonShell>> Shells = new();

    private static DungeonShell Shell(string id) => Shells.GetOrAdd(id, z => new Lazy<DungeonShell>(() => DungeonShell.Build(Plans.Value[z]))).Value;

    [Theory]
    [MemberData(nameof(Zones))]
    public void Les_maillages_sont_sains_et_tiennent_dans_le_budget(string id)
    {
        DungeonShell shell = Shell(id);
        Assert.InRange(shell.Pieces.Count, 1, DungeonShell.MostPieces);
        Assert.InRange(shell.Triangles, 5000, DungeonShell.MostTriangles);
        double lit = 0, dark = 0;
        foreach (ShellPiece p in shell.Pieces)
        {
            int n = p.VertexCount;
            Assert.InRange(n, 3, 65000);
            Assert.Equal((n * 3, n * 4, n * 4, n * 4, n * 4, n * 4), (p.Normals.Length, p.Tangents.Length, p.Colors.Length, p.Uv0.Length, p.Uv1.Length, p.Uv2.Length));
            foreach (float[] values in new[] { p.Positions, p.Normals, p.Tangents, p.Uv0, p.Uv1, p.Uv2 }) Assert.DoesNotContain(values, v => float.IsNaN(v) || float.IsInfinity(v));
            Assert.All(p.Triangles, i => Assert.InRange(i, 0, n - 1));
            for (int t = 0; t < p.Triangles.Length; t += 3)
            {
                (double x, double y, double z) = Cross(P(p, p.Triangles[t]), P(p, p.Triangles[t + 1]), P(p, p.Triangles[t + 2]));
                Assert.True(x * x + y * y + z * z > 0, "triangle sans surface");
            }
            for (int i = 0; i < n; i++)
            {
                double l = Math.Sqrt(p.Normals[i * 3] * p.Normals[i * 3] + p.Normals[i * 3 + 1] * p.Normals[i * 3 + 1] + p.Normals[i * 3 + 2] * p.Normals[i * 3 + 2]);
                Assert.True(l > 0.98 && l < 1.02, $"{p.Name} : normale de longueur {l:0.000}");
                // Lumière bornée : les couleurs ne saturent presque jamais ; le jour reste au même ordre.
                Assert.InRange(p.Uv0[i * 4 + 2], 0, ShellPiece.LightMost * 2);
                double r = p.Colors[i * 4] / 255.0, light = r * r * ShellPiece.LightMost + p.Uv0[i * 4 + 2];
                if (light > 0.25) lit++;
                else if (light < 0.08) dark++;
            }
            Assert.True(p.Colors.Where((c, i) => i % 4 != 3).Count(c => c == 255) <= n / 20, p.Name + " : lumière saturée");
        }
        // Des îlots de lumière et de vrais coins sombres.
        Assert.True(lit / shell.Vertices is > 0.02 and < 0.75 && dark / shell.Vertices is > 0.08 and < 0.90, $"clair {lit / shell.Vertices:0.00}, sombre {dark / shell.Vertices:0.00}");
        // Une pièce par pilier mince, qui s'efface seule.
        Assert.Equal(shell.Plan.Pillars.Select(b => b.Id), shell.Pieces.Where(p => p.Obstacle != null).Select(p => p.Obstacle!));
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void La_roche_ne_mord_jamais_sur_l_aire(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        foreach (ShellPiece p in Shell(id).Pieces)
            for (int i = 0; i < p.VertexCount; i++)
            {
                (double x, double y, double z) = P(p, i);
                if (y > 2.0 || plan.Rock(x, z) > -0.02) continue;
                if (plan.Pillars.Any(b => b.Distance(x, z) < 0.02) || plan.Waters.Any(b => b.Distance(x, z) < 0.02) || plan.Chasms.Any(b => b.Distance(x, z) < 0.02)) continue;
                Assert.True(y <= 0.08, $"{p.Name} : un sommet à {y:0.00} m du sol en ({x:0.00}, {z:0.00}), dans l'aire");
                Assert.True(y >= -0.6);
                // Loin des murs, rien ne couvre les marques des pièges, à 1 cm (relectures de la PR #448) : sols de roche, dallages et prismes.
                if (plan.Rock(x, z) < -0.6 && !plan.Boxes.Any(b => b.Kind != DungeonSolid.Wall && b.Distance(x, z) < 0.6))
                    Assert.True(y <= 0.0065, $"{p.Name} : le sol monte à {y * 1000:0.0} mm en ({x:0.00}, {z:0.00})");
            }
    }

    /// <summary>Places praticables d'un dessous, tous les <paramref name="step"/> m, à 60 cm au moins de tout.</summary>
    private static IEnumerable<(double X, double Z)> Walkable(DungeonPlan plan, double step)
    {
        for (double x = plan.X0 + 0.7; x < plan.X1; x += step)
            for (double z = plan.Z0 + 0.7; z < plan.Z1; z += step)
                if (plan.Rock(x, z) < -0.6 && !plan.Boxes.Any(b => b.Kind != DungeonSolid.Wall && b.Distance(x, z) < 0.6)) yield return (x, z);
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void L_enveloppe_est_fermee_plafond_partout_et_pieds_au_sol(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        var scene = new Rays(Shell(id).Pieces);
        int rays = 0, holes = 0;
        string where = "";
        foreach ((double x, double z) in Walkable(plan, 5.3))
        {
            Assert.InRange(scene.Hit((x, 1.7, z), (1e-6, 1, 1e-6), 30, out _), 1.0, 9.5);    // plafond de 2,7 à 11 m
            Assert.InRange(scene.Hit((x, 1.0, z), (1e-6, -1, 1e-6), 30, out _), 0.993, 1.06);   // pieds posés, et le sol sous les marques des pièges (à 1 cm)
            for (int k = 0; k < 34; k++)
            {
                double a = k * 2.399963, y = -0.85 + 1.8 * k / 33, h = Math.Sqrt(1 - y * y);
                double far = scene.Hit((x, 1.7, z), (Math.Cos(a) * h, y, Math.Sin(a) * h), 120, out bool front);
                rays++;
                Assert.True(far < 120, $"le vide se voit depuis ({x:0.0}, {z:0.0})");
                if (!front) { holes++; where += $" ({x:0.00} 1.7 {z:0.00} vers {Math.Cos(a) * h:0.000} {y:0.000} {Math.Sin(a) * h:0.000} : {far:0.00})"; }
            }
        }
        Assert.True(rays > 300);
        // Un rayon qui touche le dos d'une face rase un raccord de deux voûtes : quelques-uns sur mille au plus.
        Assert.True(holes <= rays / 250, $"{holes} rayons sur {rays} touchent un dos :" + where);
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Les_parois_du_plan_gardent_leur_emprise_et_les_portes_sont_degagees(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        var scene = new Rays(Shell(id).Pieces.Where(p => p.Obstacle == null));
        foreach (DungeonEdge e in plan.Edges.Where(e => !e.Outer && e.Length > 2))
            for (double u = 0.9; u < e.Length - 0.8; u += 2.3)
            {
                (double x, double z) = e.At(u);
                double far = scene.Hit((x + e.Nx * 0.9, 1.3, z + e.Nz * 0.9), (-e.Nx, 0, -e.Nz), 5, out _) - 0.9;
                Assert.True(far > -0.01, "la paroi déborde de son emprise");
                bool niche = far > 0.6;
                Assert.True(!niche || far <= 2.8, $"la paroi manque en ({x:0.0}, {z:0.0}) : {far:0.00} m de vide");
            }
        foreach (DungeonDoor d in plan.Doors)
            // De la porte vers la salle, deux mètres libres, à hauteur de genou, de poitrine et de tête.
            foreach (double y in new[] { 0.3, 1.1, 1.9 }) Assert.True(scene.Hit((d.X, y, d.Z), (-d.OutX, 0, -d.OutZ), 2, out _) >= 2, d.Door.Id + " est bouchée");
    }

    /// <summary>Relecture indépendante de la PR #448 : à marée basse, la lueur du passage s'éteint ; cuite, elle serait restée sur la roche.</summary>
    [Fact]
    public void La_lueur_de_la_maree_n_est_pas_cuite()
    {
        Assert.Contains(Plans.Value.Values, p => DungeonLamps.For(p).Any(l => l.Tide));
        string bake = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "DungeonBake.cs"));
        Assert.Contains("lamps.Where(l => !l.Tide)", bake, StringComparison.Ordinal);
        string drowned = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SpaceView.Drowned.cs"));
        Assert.Contains("light.cullingMask = ~0;", drowned, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_meme_plan_donne_les_memes_maillages()
    {
        foreach (string id in new[] { "zone.grotte_cascade", "zone.crypte_reliquaire", "zone.galeries_eclats" })
        {
            DungeonShell a = Shell(id), b = DungeonShell.Build(Plans.Value[id]);
            Assert.Equal(a.Pieces.Count, b.Pieces.Count);
            for (int i = 0; i < a.Pieces.Count; i++)
            {
                Assert.Equal(a.Pieces[i].Positions, b.Pieces[i].Positions);
                Assert.Equal(a.Pieces[i].Colors, b.Pieces[i].Colors);
                Assert.Equal(a.Pieces[i].Triangles, b.Pieces[i].Triangles);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void La_camera_reste_dans_la_salle(string id)
    {
        DungeonShell shell = Shell(id);
        var scene = new Rays(shell.Pieces.Where(p => p.Obstacle == null));
        double sum = 0, count = 0;
        foreach ((double x, double z) in Walkable(shell.Plan, 4.7))
            for (int yaw = 0; yaw < 360; yaw += 45)
                foreach (double pitch in new[] { 5.0, 22.0, 50.0, 80.0 })
                {
                    (double X, double Y, double Z) way = CameraRules.Offset(yaw, pitch, 1);
                    double arm = shell.Room.Clear((x, 1.6, z), way, CameraRules.DungeonDistance);
                    Assert.InRange(arm, 0, CameraRules.DungeonDistance);
                    Assert.True(scene.Hit((x, 1.6, z), way, 30, out _) > arm, $"la caméra passe la roche en ({x:0.0}, {z:0.0}), lacet {yaw}, inclinaison {pitch}");
                    // Sans à-coup : à trois centimètres de là, le bras a presque la même longueur, sauf à l'angle d'un mur.
                    if (pitch == 22.0) { sum += Math.Abs(shell.Room.Clear((x + 0.03, 1.6, z), way, CameraRules.DungeonDistance) - arm); count++; }
                }
        Assert.True(sum / count < 0.08, $"écart moyen {sum / count:0.000} m");
        // Au milieu d'une salle, la vue de jeu a sa distance entière.
        int whole = 0, places = 0;
        foreach ((double x, double z) in Walkable(shell.Plan, 4.7))
        {
            if (shell.Plan.Rock(x, z) > -5.5) continue;
            places++;
            if (shell.Room.Clear((x, 1.6, z), CameraRules.Offset(0, 22, 1), CameraRules.DungeonDistance) == CameraRules.DungeonDistance) whole++;
        }
        Assert.True(whole >= places * 0.6, $"distance entière en {whole} places sur {places} ; " + string.Join(" ", Walkable(shell.Plan, 9.1).Where(w => shell.Plan.Rock(w.X, w.Z) < -5.5).Take(5).Select(w => $"[{w.X:0.0} {w.Z:0.0} voûte {shell.Room.Roof(w.X, w.Z):0.00} libre {shell.Room.Free(w.X, 1.6, w.Z):0.00} bras {shell.Room.Clear((w.X, 1.6, w.Z), CameraRules.Offset(0, 22, 1), 5.5):0.00}]")));
    }

    [Fact]
    public void Chaque_theme_a_ses_matieres_ses_images_et_se_reconnait()
    {
        var walls = new HashSet<DungeonPicture>();
        foreach (DungeonTheme theme in DungeonStyle.Themes)
        {
            DungeonStyle s = DungeonStyle.Of(theme);
            Assert.True(walls.Add(s.Wall.Picture), "deux thèmes ont le même mur");
            Assert.True(s.FogEnd > s.FogStart + 20 && s.FogStart > CameraRules.DungeonDistance);
            Assert.All(new[] { s.Wall, s.Floor, DungeonStyle.Wood }, m => Assert.True(m.Light.R > m.Dark.R));
        }
        foreach (DungeonPicture p in new[] { DungeonPicture.Basalt, DungeonPicture.Wood, DungeonPicture.Ashlar })
        {
            byte[] a = DungeonImages.Pixels(p);
            int n = DungeonImages.SideOf(p);
            Assert.Equal(n * n * 4, a.Length);
            // Sans couture : le passage d'un bord à l'autre n'est pas plus brusque qu'ailleurs.
            double seam = 0, inside = 0;
            for (int y = 0; y < n; y++)
            {
                seam += Math.Abs(a[(y * n + n - 1) * 4] - a[y * n * 4]);
                inside += Math.Abs(a[(y * n + n / 2) * 4] - a[(y * n + n / 2 - 1) * 4]);
            }
            Assert.True(seam < inside * 3 + n, $"{p} : couture {seam / n:0.0} contre {inside / n:0.0}");
            // Des pentes centrées, un ton qui n'est ni noir ni blanc.
            Assert.InRange(Enumerable.Range(0, n * n).Average(i => (double)a[i * 4 + 2]), 120, 135);
            Assert.InRange(Enumerable.Range(0, n * n).Average(i => (double)a[i * 4]), 90, 165);
        }
        Assert.Equal(DungeonImages.Pixels(DungeonPicture.Wood), DungeonImages.Pixels(DungeonPicture.Wood));
    }

    [Fact]
    public void Les_reglages_en_direct_sont_bornes()
    {
        var s = new DungeonSettings();
        Assert.Equal(DungeonSettings.Names.Count, DungeonSettings.Names.Distinct().Count());
        for (int i = 0; i < DungeonSettings.Names.Count; i++) Assert.Equal(DungeonSettings.Game(i), s.Of(i));
        Assert.True(s.Set("lumiere", 1.5));
        Assert.Equal(1.5, s.Of(0));
        Assert.False(s.Set("lumiere", double.NaN) || s.Set("lumiere", -1) || s.Set("lumiere", 99) || s.Set("autre", 1) || s.Reset("autre"));
        Assert.True(s.Reset("lumiere") && s.Set("relief", 0));
        s.Clear();
        Assert.Equal(DungeonSettings.Game(1), s.Of(1));
    }

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray()));

    [Fact]
    public void Le_shader_lit_ce_que_le_calcul_ecrit_et_part_avec_le_jeu()
    {
        string hlsl = Text("unity", "Assets", "EdS", "Game", "Dessous.hlsl"), shader = Text("unity", "Assets", "EdS", "Game", "Dessous.shader"), skin = Text("unity", "Assets", "EdS", "Game", "DungeonSkin.cs");
        Assert.Contains("#define DESSOUS_PENTE " + DungeonImages.SlopeMost.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), hlsl, StringComparison.Ordinal);
        Assert.Contains("#define DESSOUS_LUMIERE " + ShellPiece.LightMost.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), hlsl, StringComparison.Ordinal);
        foreach (string pass in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals" }) Assert.Contains("\"LightMode\" = \"" + pass + "\"", shader, StringComparison.Ordinal);
        foreach (string word in new[] { "_SCREEN_SPACE_OCCLUSION", "multi_compile_fog", "_ADDITIONAL_LIGHTS", "_BaseColor", "_Surface", "_ZWrite" }) Assert.Contains(word, shader, StringComparison.Ordinal);
        // Aucune dérivée d'une place dans le monde : seulement le pas de lecture des images, pris dans le maillage ; et des lectures sûres dans les branches.
        Assert.DoesNotContain("ddx", shader, StringComparison.Ordinal);
        Assert.Equal(3, hlsl.Split("ddx(").Length);
        Assert.Contains("lieuX = ddx(lieu)", hlsl, StringComparison.Ordinal);
        Assert.Contains("output.lieu = input.positionOS.xyz;", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("SAMPLE_TEXTURE2D(", hlsl, StringComparison.Ordinal);
        // Les numéros des thèmes que le shader connaît : la mine (veines) et les galeries (joints).
        Assert.Equal((1, 5), ((int)DungeonTheme.Mine, (int)DungeonTheme.Gallery));
        Assert.Contains("ShaderName = \"EdS/Dessous\"", skin, StringComparison.Ordinal);
        Assert.Contains("EdS/Dessous", EssaiManifest.GameShaders);
        Assert.True(BuildFog.Carries("EdS/Dessous", "Forward"));
        Assert.Contains("(DessousName, dessous)", Text("unity", "Assets", "EdS", "Editor", "EdsBuildShaders.cs"), StringComparison.Ordinal);
        string game = Text("unity", "Assets", "EdS", "Game", "EdsGame.cs");
        Assert.Equal(game.Split("_camera.Blockers = ").Length, game.Split("_camera.Room = _arena.CameraRoom;").Length);
    }

    // --- Rayons -----------------------------------------------------------------------------------------------------------------------------------------

    private static (double X, double Y, double Z) P(ShellPiece p, int i) => (p.Positions[i * 3], p.Positions[i * 3 + 1], p.Positions[i * 3 + 2]);

    private static (double X, double Y, double Z) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        return (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
    }

    /// <summary>Le premier triangle touché par un rayon, face avant ou non (sens d'Unity) : triangles rangés par mètre carré du plan.</summary>
    private sealed class Rays
    {
        private readonly Dictionary<(int, int), List<int>> _cells = new();
        private readonly List<(double X, double Y, double Z)> _corners = new();

        internal Rays(IEnumerable<ShellPiece> pieces)
        {
            foreach (ShellPiece p in pieces)
                for (int t = 0; t < p.Triangles.Length; t += 3)
                {
                    int at = _corners.Count;
                    for (int k = 0; k < 3; k++) _corners.Add(P(p, p.Triangles[t + k]));
                    double x0 = _corners.Skip(at).Min(c => c.X), x1 = _corners.Skip(at).Max(c => c.X), z0 = _corners.Skip(at).Min(c => c.Z), z1 = _corners.Skip(at).Max(c => c.Z);
                    for (int i = (int)Math.Floor(x0 - 1e-6); i <= (int)Math.Floor(x1 + 1e-6); i++)
                        for (int k = (int)Math.Floor(z0 - 1e-6); k <= (int)Math.Floor(z1 + 1e-6); k++)
                        {
                            if (!_cells.TryGetValue((i, k), out List<int>? list)) _cells[(i, k)] = list = new List<int>();
                            list.Add(at);
                        }
                }
        }

        internal double Hit((double X, double Y, double Z) from, (double X, double Y, double Z) way, double most, out bool front)
        {
            double best = most;
            front = true;
            int i = (int)Math.Floor(from.X), k = (int)Math.Floor(from.Z);
            double flat = Math.Sqrt(way.X * way.X + way.Z * way.Z), t = 0;
            while (t <= best)
            {
                if (_cells.TryGetValue((i, k), out List<int>? list))
                    foreach (int at in list)
                    {
                        (double X, double Y, double Z) a = _corners[at], b = _corners[at + 1], c = _corners[at + 2], n = Cross(a, b, c);
                        double d = n.X * way.X + n.Y * way.Y + n.Z * way.Z;
                        if (Math.Abs(d) < 1e-14) continue;
                        double s = ((a.X - from.X) * n.X + (a.Y - from.Y) * n.Y + (a.Z - from.Z) * n.Z) / d;
                        if (s <= 1e-9 || s >= best) continue;
                        (double X, double Y, double Z) p = (from.X + way.X * s, from.Y + way.Y * s, from.Z + way.Z * s);
                        double Side((double X, double Y, double Z) u, (double X, double Y, double Z) v)
                        {
                            (double X, double Y, double Z) m = Cross(u, v, p);
                            return m.X * n.X + m.Y * n.Y + m.Z * n.Z;
                        }
                        double e = -1e-9 * (n.X * n.X + n.Y * n.Y + n.Z * n.Z);
                        if (Side(a, b) < e || Side(b, c) < e || Side(c, a) < e) continue;
                        best = s;
                        front = d < 0;
                    }
                if (flat < 1e-5) break;
                double tx = way.X > 0 ? (i + 1 - from.X) / way.X : way.X < 0 ? (i - from.X) / way.X : double.MaxValue, tz = way.Z > 0 ? (k + 1 - from.Z) / way.Z : way.Z < 0 ? (k - from.Z) / way.Z : double.MaxValue;
                t = Math.Min(tx, tz);
                if (tx < tz) i += Math.Sign(way.X);
                else k += Math.Sign(way.Z);
            }
            return best;
        }
    }
}
