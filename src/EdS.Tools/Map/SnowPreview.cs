using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// Essai du 23 décembre 2026 : outil <c>eds apercu-neige</c>. Écrit le sol affiché de la place du Bourg (la carte des hauteurs du jeu, au pas et aux
    /// arrondis d'un PC modeste), ses chemins, la nappe de neige du jeu (<see cref="SnowSheet"/>) et l'ancienne (une hauteur tous les 2,4 m), pour
    /// que <c>scripts/apercu_rendu.py</c> les dessine hors de Unity. Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class SnowPreview
    {
        /// <summary>Fenêtre du décor autour du Bourg avec sa marge (m), et points par côté de la carte des hauteurs d'un PC modeste.</summary>
        private const double Side = AdventureMap.WindowMeters + 90;

        private const int Points = 513;

        /// <summary>Hauteur (m) que décrit la carte des hauteurs, en 16 bits (<c>StyleWorld.TerrainHeight</c>), et son sol zéro.</summary>
        private const double Range = 420, Base = 3;

        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            string? folder = null;
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Count) data = args[++i];
                else if (args[i] == "--scenarios" && i + 1 < args.Count) scenarios = args[++i];
                else if (folder is null && !args[i].StartsWith('-')) folder = args[i];
                else folder = null;
            }
            if (folder is null)
            {
                error.WriteLine("Usage : eds apercu-neige <dossier> [--data D] [--scenarios S]");
                return 1;
            }
            Directory.CreateDirectory(folder);
            string save = Path.Combine(Path.GetTempPath(), "eds_apercu_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
            AdventureSession session = AdventureSession.Load(data, scenarios, save);
            AdventureMap map = session.Map.Whole;
            GroundRelief relief = GroundRelief.For(map);
            var stalls = session.StallsBook!.Stalls.Select(s => (X: s.At.X.Raw / 10000.0, Z: s.At.Z.Raw / 10000.0)).ToList();
            double x0 = stalls.Average(s => s.X) - Side / 2, z0 = stalls.Average(s => s.Z) - Side / 2, cell = Side / (Points - 1);
            float[,] heights = Heights(relief, x0, z0);
            SnowSheet sheet = SnowSheet.Build(heights, Side, Side, Range);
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
            var ground = new float[Points * Points * 2];
            Parallel.For(0, Points, r =>
            {
                for (int c = 0; c < Points; c++)
                {
                    double x = x0 + c * cell, z = z0 + r * cell;
                    ground[(r * Points + c) * 2] = (float)(heights[r, c] * Range - Base);
                    ground[(r * Points + c) * 2 + 1] = (float)TownRules.RoadWeight(x, z, TownRules.RoadAt(x, z, map.Roads));
                }
            });
            Floats("sol", ground, 2);
            Floats("sol_place", new[] { (float)x0, (float)z0, (float)cell, Points }, 4);
            var now = new float[sheet.VertexCount * 6];
            for (int i = 0; i < sheet.VertexCount; i++)
            {
                now[6 * i] = (float)(sheet.Positions[3 * i] + x0);
                now[6 * i + 1] = (float)(sheet.Positions[3 * i + 1] - Base);
                now[6 * i + 2] = (float)(sheet.Positions[3 * i + 2] + z0);
                for (int k = 0; k < 3; k++) now[6 * i + 3 + k] = sheet.Normals[3 * i + k];
            }
            Floats("neige", now, 6);
            Ints("neige_triangles", sheet.Triangles);
            // L'ancienne nappe : au plus 200 mailles par côté, 3 cm au-dessus du sol.
            const int Old = 200;
            var before = new List<float>();
            var beforeTriangles = new List<int>();
            for (int r = 0; r <= Old; r++)
                for (int c = 0; c <= Old; c++)
                {
                    double u = c * (Points - 1) / (double)Old, v = r * (Points - 1) / (double)Old;
                    before.AddRange(new[] { (float)(x0 + u * cell), (float)(Sample(heights, u, v) * Range - Base + 0.03), (float)(z0 + v * cell), 0f, 1f, 0f });
                    if (r == Old || c == Old) continue;
                    int a = r * (Old + 1) + c, b = a + 1, d = a + Old + 1, e = d + 1;
                    beforeTriangles.AddRange(new[] { a, d, b, b, d, e });
                }
            Floats("neige_avant", before, 6);
            Ints("neige_avant_triangles", beforeTriangles);
            Floats("etals", stalls.SelectMany(s => new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z }).ToList(), 3);
            File.WriteAllText(Path.Combine(folder, "scene.json"), JsonSerializer.Serialize(parts));
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "Neige : {0} sommets, {1} triangles, {2} grandes mailles fines sur {3}. Écrit dans {4}.",
                sheet.VertexCount, sheet.Triangles.Length / 3, sheet.FineBlocks, sheet.Blocks, folder));
            return 0;
        }

        /// <summary>La carte des hauteurs (0 à 1) d'un sol de <see cref="Side"/> m dont le coin est en (<paramref name="x0"/>, <paramref name="z0"/>), arrondie comme Unity (16 bits).</summary>
        private static float[,] Heights(GroundRelief relief, double x0, double z0)
        {
            var heights = new float[Points, Points];
            Parallel.For(0, Points, r =>
            {
                for (int c = 0; c < Points; c++)
                    heights[r, c] = (float)(Math.Round((relief.Height(x0 + c * Side / (Points - 1), z0 + r * Side / (Points - 1)) + Base) / Range * 32766) / 32766);
            });
            return heights;
        }

        private static double Sample(float[,] h, double u, double v)
        {
            int c = Math.Min(Points - 2, (int)u), r = Math.Min(Points - 2, (int)v);
            double x = u - c, z = v - r;
            return (h[r, c] * (1 - x) + h[r, c + 1] * x) * (1 - z) + (h[r + 1, c] * (1 - x) + h[r + 1, c + 1] * x) * z;
        }
    }
}
