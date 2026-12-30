using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Data.Zones;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// V3.29.2 : outil <c>eds apercu-campagne</c>. Écrit ce que la carte graphique lit de la rase campagne (images, teinte du sol, hauteurs, routes, eaux) et, autour de
    /// chaque point demandé, les maillages de près et de loin des carreaux, pour que <c>scripts/atelier/campagne/apercu.py</c> les dessine hors de Unity avec les
    /// formules mêmes des shaders. Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class CountryPreview
    {
        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            string? folder = null;
            var places = new List<(string Name, double X, double Z)>();
            bool ok = true, tint = true;
            for (int i = 0; i < args.Count && ok; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Count) data = args[++i];
                else if (args[i] == "--scenarios" && i + 1 < args.Count) scenarios = args[++i];
                else if (args[i] == "--sans-teinte") tint = false;
                else if (args[i] == "--lieu" && i + 3 < args.Count && double.TryParse(args[i + 2], out double x) && double.TryParse(args[i + 3], out double z))
                {
                    places.Add((args[i + 1], x, z));
                    i += 3;
                }
                else if (folder is null && !args[i].StartsWith('-')) folder = args[i];
                else ok = false;
            }
            if (folder is null || !ok)
            {
                error.WriteLine("Usage : eds apercu-campagne <dossier> [--lieu <nom> <x> <z>]… [--sans-teinte] [--data D] [--scenarios S]");
                return 1;
            }
            Directory.CreateDirectory(folder);
            string save = Path.Combine(Path.GetTempPath(), "eds_apercu_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
            AdventureMap map = AdventureSession.Load(data, scenarios, save).Map.Whole;
            GroundRelief relief = GroundRelief.For(map);
            var clock = Stopwatch.StartNew();
            Countryside country = Countryside.For(map, relief) ?? throw new InvalidOperationException("Zone sans campagne.");
            long planMs = clock.ElapsedMilliseconds;
            void Bytes(string name, ReadOnlySpan<byte> bytes) => File.WriteAllBytes(Path.Combine(folder, name), bytes.ToArray());
            clock.Restart();
            byte[][] leaves = CountryImages.Leaves();
            long imageMs = clock.ElapsedMilliseconds;
            for (int l = 0; l < leaves.Length; l++) Bytes($"feuilles{l}.rgba", leaves[l]);
            Bytes("bruit.rgba", GroundImages.Noise());
            Bytes("paves.rgba", GroundImages.Cobbles());
            RegionGrid grid = map.Region!;
            var all = new List<CountryItem>[grid.Columns * grid.Rows];
            clock.Restart();
            for (int i = 0; i < all.Length; i++) all[i] = country.Cell(i % grid.Columns, i / grid.Columns);
            long cellsMs = clock.ElapsedMilliseconds;
            for (int i = 0; i < all.Length; i++) all[i].AddRange(country.Forest(i % grid.Columns, i / grid.Columns));
            long forestMs = clock.ElapsedMilliseconds - cellsMs;
            clock.Restart();
            if (tint) Bytes("teinte.rgba", country.Tint(all));
            long tintMs = clock.ElapsedMilliseconds;
            // Hauteurs de toute la région, tous les 8 m, et de près autour de chaque lieu (le script les demande à part).
            const int step = 8;
            int hw = grid.Columns * RegionGrid.CellMeters / step + 1, hh = grid.Rows * RegionGrid.CellMeters / step + 1;
            var heights = new float[hw * hh];
            Parallel.For(0, hh, r =>
            {
                for (int c = 0; c < hw; c++) heights[r * hw + c] = (float)relief.Height(grid.OriginX + c * step, grid.OriginZ + r * step);
            });
            Bytes("hauteurs.f32", MemoryMarshal.AsBytes<float>(heights));
            var lists = new List<object>();
            var mesh = new CountryMesh();
            foreach ((string name, double x, double z) in places)
            {
                int cc = (int)Math.Floor((x - grid.OriginX) / RegionGrid.CellMeters), cr = (int)Math.Floor((z - grid.OriginZ) / RegionGrid.CellMeters);
                var parts = new List<object>();
                foreach (bool far in new[] { false, true })
                {
                    int reach = far ? 6 : 1;
                    for (int r = Math.Max(0, cr - reach); r <= Math.Min(grid.Rows - 1, cr + reach); r++)
                        for (int c = Math.Max(0, cc - reach); c <= Math.Min(grid.Columns - 1, cc + reach); c++)
                        {
                            double ox = grid.OriginX + c * (double)RegionGrid.CellMeters, oz = grid.OriginZ + r * (double)RegionGrid.CellMeters;
                            mesh.Clear(ox, oz);
                            mesh.Add(all[r * grid.Columns + c], relief, far, far ? 1 : 0.7);
                            if (mesh.IndexCount == 0) continue;
                            string file = $"{name}_{(far ? "loin" : "pres")}_{c}_{r}";
                            Bytes(file + ".sommets", MemoryMarshal.AsBytes(mesh.Vertices.AsSpan(0, mesh.VertexCount)));
                            Bytes(file + ".index", MemoryMarshal.AsBytes(mesh.Indices.AsSpan(0, mesh.IndexCount)));
                            parts.Add(new { fichier = file, loin = far, x = ox, z = oz, triangles = mesh.Triangles });
                        }
                }
                // Le sol au mètre autour du lieu.
                const int near = 385;
                var ground = new float[near * near];
                double gx = Math.Floor(x) - near / 2, gz = Math.Floor(z) - near / 2;
                Parallel.For(0, near, r =>
                {
                    for (int c = 0; c < near; c++) ground[r * near + c] = (float)relief.Height(gx + c, gz + r);
                });
                Bytes(name + "_sol.f32", MemoryMarshal.AsBytes<float>(ground));
                lists.Add(new { nom = name, x, z, sol = new[] { gx, gz, near }, pieces = parts });
            }
            File.WriteAllText(Path.Combine(folder, "essences.json"), JsonSerializer.Serialize(Enumerable.Range(0, 4).Select(season =>
            {
                var colors = new float[CountryPalette.Species * 4];
                CountryPalette.Fill(colors, season, 1);
                return colors.Chunk(4);
            })));
            double M(EdS.Domain.Numerics.Fixed v) => v.Raw / 10000.0;
            File.WriteAllText(Path.Combine(folder, "scene.json"), JsonSerializer.Serialize(new
            {
                region = new[] { grid.OriginX, grid.OriginZ, grid.Columns * RegionGrid.CellMeters, grid.Rows * RegionGrid.CellMeters }, hauteurs = new[] { hw, hh, step },
                teinte = new[] { Countryside.TintWidth, Countryside.TintHeight }, feuilles = new[] { CountryImages.Side, CountryImages.Tiles, CountryImages.Levels }, lieux = lists,
                degage = map.KeepClear.Select(k => new[] { k.X, k.Z, k.Radius }),
                routes = map.Roads.Select(r => new { id = r.Id, large = r.Width, points = r.Points.Select(p => new[] { p.X, p.Z }) }),
                obstacles = map.Obstacles.Select(o => new { id = o.Id, bas = o.Low, points = o.Points.Select(p => new[] { M(p.X), M(p.Z) }) }),
                zones = map.Places.Select(p => new { id = p.Id, boite = new[] { p.MinX, p.MinZ, p.MaxX, p.MaxZ } }),
                choses = all.SelectMany(c => c).Select(i => new double[] { (int)i.Kind, (int)i.Species, Math.Round(i.X, 2), Math.Round(i.Z, 2), Math.Round(i.Yaw, 3), Math.Round(i.Height, 2), Math.Round(i.Width, 2), i.Forest ? 1 : 0 }),
            }));
            output.WriteLine($"Campagne : plan {planMs} ms, feuilles {imageMs} ms, {all.Sum(c => c.Count)} choses sur {all.Length} carreaux en {cellsMs} ms, forêts {forestMs} ms, teinte {tintMs} ms (un seul fil). "
                + string.Join(", ", all.SelectMany(c => c).GroupBy(i => i.Forest ? "forêt" : i.Kind.ToString()).Select(g => g.Key + " " + g.Count())) + $". Écrit dans {folder}.");
            return 0;
        }
    }
}
