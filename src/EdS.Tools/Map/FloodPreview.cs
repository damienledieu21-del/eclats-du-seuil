using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// Essai du 22 décembre 2026 : outil <c>eds apercu-crue</c>. Écrit la vallée autour du gué sud (sol affiché et lit creusé, eau, berges, pierres,
    /// roseaux, nappe de la crue) telle que les règles du jeu la calculent, pour que <c>scripts/apercu_rendu.py</c> la dessine hors de Unity avec
    /// les formules mêmes du shader (<c>Crue.hlsl</c>). Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class FloodPreview
    {
        private const double MinX = 235, MaxX = 435, MinZ = 520, MaxZ = 800, Cell = 0.5;

        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            string? folder = null;
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Count) data = args[++i];
                else if (args[i] == "--scenarios" && i + 1 < args.Count) scenarios = args[++i];
                else if (folder is null && !args[i].StartsWith('-')) folder = args[i];
                else
                {
                    error.WriteLine("Usage : eds apercu-crue <dossier> [--data D] [--scenarios S]");
                    return 1;
                }
            }
            if (folder is null)
            {
                error.WriteLine("Usage : eds apercu-crue <dossier> [--data D] [--scenarios S]");
                return 1;
            }
            Directory.CreateDirectory(folder);
            string save = Path.Combine(Path.GetTempPath(), "eds_apercu_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
            AdventureMap map = AdventureSession.Load(data, scenarios, save).Map.Whole;
            GroundRelief relief = GroundRelief.For(map);
            var strips = map.Obstacles.Where(o => o.Low && o.Id.StartsWith("riviere", StringComparison.Ordinal))
                .Select(o => (o.Id, Points: (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList())).ToList();
            var near = strips.Where(s => s.Points.Any(p => p.X > MinX - 90 && p.X < MaxX + 90 && p.Z > MinZ - 170 && p.Z < MaxZ + 170)).Select(s => s.Points).ToList();
            var edges = StyleRules.UnionBoundary(near);
            var parts = new Dictionary<string, int[]>();
            void Floats(string name, IReadOnlyList<float> values, int width)
            {
                File.WriteAllBytes(Path.Combine(folder, name + ".f32"), MemoryMarshal.AsBytes<float>(values.ToArray()).ToArray());
                parts[name] = new[] { values.Count / width, width };
            }
            void Ints(string name, IReadOnlyList<int> values)
            {
                File.WriteAllBytes(Path.Combine(folder, name + ".i32"), MemoryMarshal.AsBytes<int>(values.ToArray()).ToArray());
                parts[name] = new[] { values.Count, 1 };
            }

            int columns = (int)((MaxX - MinX) / Cell) + 1, rows = (int)((MaxZ - MinZ) / Cell) + 1;
            var ground = new float[columns * rows * 2];
            Parallel.For(0, rows, r =>
            {
                for (int c = 0; c < columns; c++)
                {
                    double x = MinX + c * Cell, z = MinZ + r * Cell, inside = StyleRules.UnionDistance(x, z, near, edges);
                    double road = TownRules.RoadWeight(x, z, TownRules.RoadAt(x, z, map.Roads));
                    ground[(r * columns + c) * 2] = (float)(relief.Height(x, z) - StyleRules.ChannelDepth(inside));
                    ground[(r * columns + c) * 2 + 1] = (float)Math.Max(road, StyleRules.RiverMix(new StyleMix(0, 0, 1), inside).Soil);
                }
            });
            Floats("sol", ground, 2);
            Ints("sol_grille", new[] { columns, rows });
            Floats("sol_place", new[] { (float)MinX, (float)MinZ, (float)Cell }, 3);

            var water = new List<float>();
            foreach (var p in near)
                for (int i = 1; i + 1 < p.Count; i++)
                    foreach (var q in new[] { p[0], p[i], p[i + 1] }) water.AddRange(new[] { (float)q.X, (float)StyleRules.WaterLevel, (float)q.Z });
            Floats("eau", water, 3);

            var bank = new List<float>();
            var bankTriangles = new List<int>();
            int across = RiverDecor.BankColumns.Count;
            foreach (var strip in StyleRules.RiverBanks(near, RiverDecor.BankWidth, RiverDecor.BankOverlap, 1.0))
            {
                int start = bank.Count / 4;
                foreach (var v in RiverDecor.Bank(strip, relief.Height2(), RiverDecor.SideOf(strip, FloodCourse.Waters(map.Obstacles)))) bank.AddRange(new[] { (float)v.X, (float)v.Y, (float)v.Z, (float)v.Alpha });
                for (int r = 0; r + 1 < strip.Count; r++)
                    for (int c = 0; c + 1 < across; c++)
                    {
                        int a = start + r * across + c, b = a + across;
                        bankTriangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }
            Floats("berge", bank, 4);
            Ints("berge_triangles", bankTriangles);

            var stones = RiverDecor.Stones(map).Where(s => s.X > MinX && s.X < MaxX && s.Z > MinZ && s.Z < MaxZ).ToList();
            var stoneVertices = new List<float>();
            var stoneTriangles = new List<int>();
            foreach (RiverStone s in stones)
            {
                int start = stoneVertices.Count / 3;
                float at = (float)relief.Height(s.X, s.Z);
                StyleMesh shape = RiverDecor.Shape(s);
                foreach (StyleVector v in shape.Vertices) stoneVertices.AddRange(new[] { (float)(s.X + v.X), at + (float)v.Y, (float)(s.Z + v.Z) });
                stoneTriangles.AddRange(shape.Triangles.Select(t => t + start));
            }
            Floats("pierres", stoneVertices, 3);
            Ints("pierres_triangles", stoneTriangles);
            Floats("roseaux", RiverDecor.Reeds(map).Where(s => s.X > MinX && s.X < MaxX && s.Z > MinZ && s.Z < MaxZ)
                .SelectMany(s => new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z, (float)s.Scale }).ToList(), 4);

            Floats("touffes", RiverDecor.Tufts(map).Where(s => s.X > MinX && s.X < MaxX && s.Z > MinZ && s.Z < MaxZ)
                .SelectMany(s => new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z, (float)s.Scale }).ToList(), 4);

            var fords = strips.Where(s => s.Id is "riviere_vallee_gue_sud" or "riviere_vallee_gue_nord").Select(s => s.Points).ToList();
            IReadOnlyList<FloodCourse> courses = FloodCourse.Build(FloodCourse.Waters(map.Obstacles), fords);
            FloodCourse course = courses[0];
            FloodSheet sheet = course.Sheet(relief.Height2());
            var cover = new FloodCover(sheet);   // ce que la crue noie n'est plus dessiné, comme dans le jeu (essai du 23 décembre 2026)
            Floats("noye", Enumerable.Range(0, columns * rows).Select(i => cover.Drowns(MinX + i % columns * Cell, MinZ + i / columns * Cell) ? 1f : 0f).ToList(), 1);
            var flood = new List<float>();
            for (int i = 0; i < sheet.X.Length; i++)
                flood.AddRange(new[] { sheet.X[i], sheet.Y[i], sheet.Z[i], sheet.Along[i], sheet.Across[i], sheet.Depth[i], sheet.Current[i], sheet.Shown[i], sheet.Churn[i], sheet.FlowX[i], sheet.FlowZ[i] });
            Floats("crue", flood, 11);
            Ints("crue_triangles", sheet.Triangles());
            double ford = course.Fords.OrderBy(s => { var p = course.At(s); return Math.Abs(p.X - 335) + Math.Abs(p.Z - 650); }).First();
            Floats("crue_pierres", course.StonesNear(RiverDecor.Stones(map), ford, 12).SelectMany(s => new[] { (float)s.Along, (float)s.Across, (float)s.Radius, 0f }).ToList(), 4);
            File.WriteAllText(Path.Combine(folder, "scene.json"), JsonSerializer.Serialize(parts));
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "Crue : {0} cours, {1:0} m, gués à {2} m ; nappe {3} sommets ; {4} pierres. Écrit dans {5}.",
                courses.Count, course.Length, string.Join(" et ", course.Fords.Select(f => f.ToString("0", CultureInfo.InvariantCulture))), sheet.X.Length, stones.Count, folder));
            return 0;
        }

        private static Func<double, double, double> Height2(this GroundRelief relief) => (x, z) => relief.Height(x, z);
    }
}
