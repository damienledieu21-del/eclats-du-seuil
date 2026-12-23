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
            SnowDetail detail = SnowDetail.For(DeviceTier.Modest);
            SnowSheet sheet = SnowSheet.Build(heights, Side, Side, Range, detail);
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
            // Les tuiles, chacune dans la finesse que le jeu lui donne vue de l'étal de la boulangerie.
            var now = new List<float>();
            var nowTriangles = new List<int>();
            double eyeX = stalls[0].X + 3 - x0, eyeZ = stalls[0].Z - 13 - z0, eyeY = relief.Height(stalls[0].X, stalls[0].Z) + 6 + Base;
            foreach (SnowTile t in sheet.Tiles)
            {
                SnowMesh m = t.Levels[detail.LevelAt(t.Distance(eyeX, eyeY, eyeZ), 0)];
                int first = now.Count / 6;
                for (int i = 0; i < m.VertexCount; i++)
                    now.AddRange(new[] { (float)(m.Positions[3 * i] + x0), (float)(m.Positions[3 * i + 1] - Base), (float)(m.Positions[3 * i + 2] + z0),
                        m.Normals[3 * i], m.Normals[3 * i + 1], m.Normals[3 * i + 2] });
                nowTriangles.AddRange(m.Triangles.Select(k => k + first));
            }
            Floats("neige", now, 6);
            Ints("neige_triangles", nowTriangles);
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
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "Neige : {0} tuiles, {1} triangles pour cette caméra, dont {2} dans le champ. Écrit dans {3}.",
                sheet.Tiles.Count, nowTriangles.Count / 3, string.Join(", ", Enumerable.Range(0, 8).Select(k => InView(sheet, detail, eyeX, eyeY, eyeZ, k * 45))), folder));
            output.WriteLine("(champ de 50 degrés en hauteur, écran 16:9, penché de 22 degrés, dans huit directions ; l'ancienne nappe : 80 000, toujours tous.)");
            return 0;
        }

        /// <summary>Triangles des tuiles dont la boîte touche le champ de la caméra (le tri de Unity).</summary>
        private static int InView(SnowSheet sheet, SnowDetail detail, double x, double y, double z, double yawDegrees)
        {
            double yaw = yawDegrees * Math.PI / 180, pitch = 22 * Math.PI / 180, up = 25 * Math.PI / 180, side = Math.Atan(Math.Tan(up) * 16 / 9);
            // Les quatre côtés du champ : normales tournées vers le dedans, dans le repère de la caméra, puis dans celui du monde.
            var planes = new List<(double X, double Y, double Z)>();
            foreach ((double nx, double ny, double nz) in new[] { (Math.Cos(side), 0.0, Math.Sin(side)), (-Math.Cos(side), 0.0, Math.Sin(side)), (0.0, Math.Cos(up), Math.Sin(up)), (0.0, -Math.Cos(up), Math.Sin(up)) })
            {
                double py = ny * Math.Cos(pitch) - nz * Math.Sin(pitch), pz = ny * Math.Sin(pitch) + nz * Math.Cos(pitch);
                planes.Add((nx * Math.Cos(yaw) + pz * Math.Sin(yaw), py, -nx * Math.Sin(yaw) + pz * Math.Cos(yaw)));
            }
            int count = 0;
            foreach (SnowTile t in sheet.Tiles)
                if (planes.All(p => p.X * ((p.X > 0 ? t.MaxX : t.MinX) - x) + p.Y * ((p.Y > 0 ? t.MaxY : t.MinY) - y) + p.Z * ((p.Z > 0 ? t.MaxZ : t.MinZ) - z) > 0))
                    count += t.Levels[detail.LevelAt(t.Distance(x, y, z), 0)].Triangles.Length / 3;
            return count;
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
