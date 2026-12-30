using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Domain.Space;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// V3.29.1 : outil <c>eds apercu-rives</c>. Écrit un coin de campagne tel que le jeu le calcule sur un PC modeste (sol et mélange des couches, rives,
    /// hauts-fonds, pierres, roseaux, touffes, racines, chemins), ou tel que ses cases lointaines le montrent (<c>--loin</c>), pour que
    /// <c>scripts/atelier/rives/apercu.py</c> le dessine hors de Unity avec les formules des shaders. Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class ShorePreview
    {
        private const double WindowSide = AdventureMap.WindowMeters + 90;
        private const int Points = 513, Mix = 512;

        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            string? folder = null;
            var at = new List<double>();
            bool far = false, usage = false;
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Count) data = args[++i];
                else if (args[i] == "--scenarios" && i + 1 < args.Count) scenarios = args[++i];
                else if (args[i] == "--loin") far = true;
                else if (folder is not null && at.Count < 2 && double.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) at.Add(v);
                else if (folder is null && !args[i].StartsWith('-')) folder = args[i];
                else usage = true;
            }
            if (usage || folder is null || at.Count != 2)
            {
                error.WriteLine("Usage : eds apercu-rives <dossier> <x> <z> [--loin] [--data D] [--scenarios S]");
                return 1;
            }
            Directory.CreateDirectory(folder);
            string save = Path.Combine(Path.GetTempPath(), "eds_apercu_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
            AdventureMap map = AdventureSession.Load(data, scenarios, save).Map.Whole;
            double x0 = at[0] - WindowSide / 2, z0 = at[1] - WindowSide / 2, x1 = x0 + WindowSide, z1 = z0 + WindowSide;
            void Bytes(string name, byte[] bytes) => File.WriteAllBytes(Path.Combine(folder, name), bytes);
            void Floats(string name, IEnumerable<float> values) => Bytes(name, MemoryMarshal.AsBytes<float>(values.ToArray()).ToArray());
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // Comme dans le jeu hors d'une crue : les gués sont ouverts, la rivière s'y interrompt.
            var shown = map.Obstacles.Where(o => !ShoreLooks.IsFord(o.Id)).ToList();
            ShoreLooks whole = ShoreLooks.Of(map), shore = far ? whole : new ShoreLooks(ShoreLooks.WatersOf(shown), ShoreCalm.Of(map));
            long shoreMs = clock.ElapsedMilliseconds;
            clock.Restart();
            PathLooks paths = PathLooks.Of(map);
            long pathMs = clock.ElapsedMilliseconds;
            GroundRelief relief = GroundRelief.For(map);
            Bytes("bruit.rgba", GroundImages.Noise());
            Bytes("paves.rgba", GroundImages.Cobbles());
            Bytes("traces.rgba", GroundImages.Tracks());

            var waters = ShoreLooks.WatersOf(far ? map.Obstacles : shown).Where(w => w.Min(p => p.X) < x1 && w.Max(p => p.X) > x0 && w.Min(p => p.Z) < z1 && w.Max(p => p.Z) > z0).ToList();
            var edges = StyleRules.UnionBoundary(waters);
            var heights = new float[Points * Points];
            Parallel.For(0, Points, r =>
            {
                for (int c = 0; c < Points; c++)
                {
                    double x = x0 + c * WindowSide / (Points - 1), z = z0 + r * WindowSide / (Points - 1);
                    heights[r * Points + c] = (float)(relief.Height(x, z) - (far || waters.Count == 0 ? 0 : ShoreLooks.Dig(StyleRules.UnionDistance(x, z, waters, edges))));
                }
            });
            Floats("hauteurs.f32", heights);
            double M(EdS.Domain.Numerics.Fixed v) => v.Raw / 10000.0;
            var grid = new SpotGrid(TownRules.GroundSpots(map.Obstacles.Select(o => (o.Id, o.Points.Min(p => M(p.X)), o.Points.Min(p => M(p.Z)), o.Points.Max(p => M(p.X)), o.Points.Max(p => M(p.Z))))));
            var layers = new byte[Mix * Mix * 4];
            clock.Restart();
            Parallel.For(0, Mix, r =>
            {
                for (int c = 0; c < Mix; c++)
                {
                    double x = x0 + (c + 0.5) / Mix * WindowSide, z = z0 + (r + 0.5) / Mix * WindowSide;
                    double wet = far || waters.Count == 0 ? 0 : ShoreLooks.Wet(StyleRules.UnionDistance(x, z, waters, edges));
                    StyleLayers parts = StyleRules.GroundLayers(far ? new StyleMix(0, 0, 1) : grid.Mix(x, z), far ? 0 : paths.Weight(x, z, WindowSide / Mix), 0, wet);
                    int k = (r * Mix + c) * 4;
                    layers[k] = (byte)Math.Round(parts.Soil * 255);
                    layers[k + 1] = (byte)Math.Round(parts.Rock * 255);
                    layers[k + 2] = (byte)Math.Round(parts.Grass * 255);
                    layers[k + 3] = (byte)Math.Round(parts.Road * 255);
                }
            });
            long paintMs = clock.ElapsedMilliseconds;
            Bytes("melange.rgba", layers);

            var rect = (x0, z0, x1, z1);
            var counts = new List<string>();
            void Sheet(string name, ShoreMesh mesh)
            {
                Floats(name + ".f32", mesh.Vertices.Zip(mesh.Colors, (v, k) => new[] { (float)v.X, (float)v.Y, (float)v.Z, (float)k.R, (float)k.G, (float)k.B, (float)k.A }).SelectMany(v => v));
                Bytes(name + ".i32", MemoryMarshal.AsBytes<int>(mesh.Triangles.ToArray()).ToArray());
                counts.Add($"{name} {mesh.Vertices.Count} sommets, {mesh.Triangles.Count / 3} triangles");
            }
            bool Here(double x, double z) => x > x0 && x < x1 && z > z0 && z < z1;
            double water = far ? WaterfallLooks.CellWater : StyleRules.WaterLevel;
            clock.Restart();
            var bank = new ShoreMesh();
            var shoals = new ShoreMesh();
            var ribbon = new ShoreMesh();
            var solid = new List<float>();
            var solidTriangles = new List<int>();
            var tufts = new List<float>();
            void Solid(StyleMesh shape, double x, double y, double z, float kind)
            {
                int start = solid.Count / 4;
                foreach (StyleVector v in shape.Vertices) solid.AddRange(new[] { (float)(x + v.X), (float)(y + v.Y), (float)(z + v.Z), kind });
                solidTriangles.AddRange(shape.Triangles.Select(t => t + start));
            }
            long meshMs;
            if (far)
            {
                bank = shore.Far(rect, null, water);
                foreach (StyleRoad road in map.Roads.Where(r => !r.Paved))
                    foreach (var piece in CellDecor.ClipPolyline(paths.Axis(road.Id).Select(p => (p.X, p.Z)).ToList(), rect)) paths.Ribbon(piece, (x, z) => relief.Height(x, z), ribbon);
                meshMs = clock.ElapsedMilliseconds;
            }
            else
            {
                bank = shore.Bank(rect, (x, z) => relief.Height(x, z));
                ShoreLooks.Fords(map.Obstacles.Where(o => ShoreLooks.IsFord(o.Id)).Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => (M(p.X), M(p.Z))).ToList()), (x, z) => relief.Height(x, z), bank);
                shoals = shore.Shoals(rect);
                meshMs = clock.ElapsedMilliseconds;
                void Plants(IEnumerable<(double X, double Z, double Yaw, double Scale)> spots, float kind)
                {
                    foreach (var s in spots.Where(s => Here(s.X, s.Z)))
                        tufts.AddRange(new[] { (float)s.X, (float)relief.Height(s.X, s.Z) + whole.Foot(s.X, s.Z), (float)s.Z, (float)s.Yaw, (float)(2 * s.Scale), kind });
                }
                Plants(RiverDecor.Reeds(map).Concat(whole.Reeds(map)), 1);
                Plants(RiverDecor.Tufts(map).Concat(whole.Tufts(map)), 0);
                Plants(paths.Tufts(), 0);
                foreach (StyleRules.GrassSpot s in StyleRules.GrassSpots(at[0] - 60, at[1] - 60, at[0] + 60, at[1] + 60, 1.2))
                    if (shore.Grass(s.X, s.Z) && paths.Mix(grid.Mix(s.X, s.Z), s.X, s.Z).Grass >= 0.5)
                        tufts.AddRange(new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z, (float)s.Yaw, (float)s.Scale, 0f });
                foreach (RiverStone s in RiverDecor.Stones(map).Concat(whole.Stones(map)).Concat(paths.Stones()).Where(s => Here(s.X, s.Z))) Solid(RiverDecor.Shape(s), s.X, relief.Height(s.X, s.Z), s.Z, 0);
                counts.Add($"pierres {solidTriangles.Count / 3} triangles");
                foreach (ShoreRoot s in whole.Roots(map).Where(s => Here(s.X, s.Z))) Solid(whole.RootShape(s), 0, relief.Height(s.X, s.Z), 0, 1);
                counts.Add($"pierres et racines {solidTriangles.Count / 3} triangles, plantes {tufts.Count / 6}");
            }
            Sheet("rive", bank);
            Sheet("voile", shoals);
            Sheet("rubans", ribbon);
            Floats("solides.f32", solid);
            Bytes("solides.i32", MemoryMarshal.AsBytes<int>(solidTriangles.ToArray()).ToArray());
            Floats("touffes.f32", tufts);
            Floats("eau.f32", waters.SelectMany(p => Enumerable.Range(1, p.Count - 2).SelectMany(i => new[] { p[0], p[i], p[i + 1] })).SelectMany(q => new[] { (float)q.X, (float)water, (float)q.Z }));
            var props = LakeLooks.Layout(map.Obstacles, map.Roads).Where(p => Here(p.X, p.Z)).Select(p => new { x = p.X, z = p.Z, lacet = p.Yaw, y = LakeLooks.BaseHeight(p.Prop, StyleRules.WaterLevel, 0), genre = p.Prop.ToString(),
                taille = new[] { LakeLooks.SizeOf(LakeLooks.ModelFor(p.Prop)).Long, LakeLooks.SizeOf(LakeLooks.ModelFor(p.Prop)).Height, LakeLooks.SizeOf(LakeLooks.ModelFor(p.Prop)).Short } }).ToList();
            var blocks = map.Obstacles.Where(o => !o.Id.StartsWith("riviere", StringComparison.Ordinal) && o.Points.Any(p => Here(M(p.X), M(p.Z))))
                .Select(o => new { id = o.Id, haut = Math.Max(TownRules.WallHeight(TownRules.BuildingFor(o.Id)), o.Low ? 0.8 : 1.6), pied = o.Points.Min(p => relief.Height(M(p.X), M(p.Z))), points = o.Points.Select(p => new[] { M(p.X), M(p.Z) }) }).ToList();
            File.WriteAllText(Path.Combine(folder, "scene.json"), JsonSerializer.Serialize(new { fenetre = new[] { x0, z0, WindowSide }, plan = new[] { x0, z0, WindowSide }, points = Points, melange = Mix, loin = far, objets = props, blocs = blocks, batiments = Array.Empty<int>() }));
            output.WriteLine($"Rives : préparées en {shoreMs} ms, chemins en {pathMs} ms, mélange en {paintMs} ms, maillages en {meshMs} ms ; {string.Join(" ; ", counts)}. Écrit dans {folder}.");
            return 0;
        }
    }
}
