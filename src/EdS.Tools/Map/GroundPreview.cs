using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Domain.Space;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// V3.26.5 : outil <c>eds apercu-sol</c>. Écrit ce que le shader « EdS/Sol » lit sur la place du Bourg (images du sol, plan, hauteurs et mélange des couches
    /// d'un PC modeste), les bâtiments et les touffes, pour que <c>scripts/atelier/sol/apercu.py</c> le dessine hors de Unity avec les formules mêmes du shader.
    /// Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class GroundPreview
    {
        private const double WindowSide = AdventureMap.WindowMeters + 90;
        private const int Points = 513, Mix = 512;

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
                    folder = null;
                    break;
                }
            }
            if (folder is null)
            {
                error.WriteLine("Usage : eds apercu-sol <dossier> [--data D] [--scenarios S]");
                return 1;
            }
            Directory.CreateDirectory(folder);
            string save = Path.Combine(Path.GetTempPath(), "eds_apercu_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
            AdventureMap map = AdventureSession.Load(data, scenarios, save).Map.Whole;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            GroundPlan? plan = GroundPlan.For(map);
            if (plan is null)
            {
                error.WriteLine("Aucune rue pavée dans cette zone.");
                return 1;
            }
            long planMs = clock.ElapsedMilliseconds;
            void Bytes(string name, byte[] bytes) => File.WriteAllBytes(Path.Combine(folder, name), bytes);
            void Floats(string name, float[] values) => Bytes(name, MemoryMarshal.AsBytes<float>(values).ToArray());
            clock.Restart();
            Bytes("bruit.rgba", GroundImages.Noise());
            Bytes("paves.rgba", GroundImages.Cobbles());
            Bytes("traces.rgba", GroundImages.Tracks());
            long imagesMs = clock.ElapsedMilliseconds;
            Bytes("plan.rgba", plan.Pixels);
            GroundRelief relief = GroundRelief.For(map);
            double cx = plan.X0 + plan.Size / 2, cz = plan.Z0 + plan.Size / 2, x0 = cx - WindowSide / 2, z0 = cz - WindowSide / 2;
            var heights = new float[Points * Points];
            Parallel.For(0, Points, r =>
            {
                for (int c = 0; c < Points; c++) heights[r * Points + c] = (float)relief.Height(x0 + c * WindowSide / (Points - 1), z0 + r * WindowSide / (Points - 1));
            });
            Floats("hauteurs.f32", heights);
            double M(EdS.Domain.Numerics.Fixed v) => v.Raw / 10000.0;
            var grid = new SpotGrid(TownRules.GroundSpots(map.Obstacles.Select(o => (o.Id, o.Points.Min(p => M(p.X)), o.Points.Min(p => M(p.Z)), o.Points.Max(p => M(p.X)), o.Points.Max(p => M(p.Z))))));
            var layers = new byte[Mix * Mix * 4];
            Parallel.For(0, Mix, r =>
            {
                for (int c = 0; c < Mix; c++)
                {
                    double x = x0 + (c + 0.5) / Mix * WindowSide, z = z0 + (r + 0.5) / Mix * WindowSide;
                    StyleLayers parts = StyleRules.GroundLayers(grid.Mix(x, z), TownRules.RoadWeight(x, z, TownRules.RoadAt(x, z, map.Roads)), 0, 0);
                    int at = (r * Mix + c) * 4;
                    layers[at] = (byte)Math.Round(parts.Soil * 255);
                    layers[at + 1] = (byte)Math.Round(parts.Rock * 255);
                    layers[at + 2] = (byte)Math.Round(parts.Grass * 255);
                    layers[at + 3] = (byte)Math.Round(parts.Road * 255);
                }
            });
            Bytes("melange.rgba", layers);
            var near = map.Obstacles.Where(o => o.Points.Any(p => M(p.X) > x0 && M(p.X) < x0 + WindowSide && M(p.Z) > z0 && M(p.Z) < z0 + WindowSide)).ToList();
            var tufts = new List<float>();
            foreach (StyleRules.GrassSpot s in StyleRules.GrassSpots(cx - 60, cz - 60, cx + 60, cz + 60, 2))
            {
                if (near.Any(o => StyleRules.InsideDistance(s.X, s.Z, o.Points.Select(p => (M(p.X), M(p.Z))).ToList()) > -0.4)) continue;
                if (TownRules.RoadMix(grid.Mix(s.X, s.Z), s.X, s.Z, TownRules.RoadAt(s.X, s.Z, map.Roads)).Grass < 0.5) continue;
                tufts.AddRange(new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z, (float)s.Yaw, (float)s.Scale, 0f });
            }
            foreach (GroundSpot s in plan.Spots)
                tufts.AddRange(new[] { (float)s.X, (float)relief.Height(s.X, s.Z), (float)s.Z, (float)s.Yaw, (float)s.Scale, s.Stones ? 2f : 1f });
            Floats("touffes.f32", tufts.ToArray());
            File.WriteAllText(Path.Combine(folder, "scene.json"), JsonSerializer.Serialize(new
            {
                fenetre = new[] { x0, z0, WindowSide }, plan = new[] { plan.X0, plan.Z0, plan.Size }, points = Points, melange = Mix, touffes = tufts.Count / 6,
                batiments = near.Select(o => new { id = o.Id, genre = TownRules.BuildingFor(o.Id).ToString(), mur = TownRules.WallHeight(TownRules.BuildingFor(o.Id)),
                    pied = o.Points.Average(p => relief.Height(M(p.X), M(p.Z))), points = o.Points.Select(p => new[] { M(p.X), M(p.Z) }) }),
                routes = map.Roads.Where(r => r.MaxX > x0 && r.MinX < x0 + WindowSide && r.MaxZ > z0 && r.MinZ < z0 + WindowSide).Select(r => new { id = r.Id, pave = r.Paved }),
            }));
            output.WriteLine($"Sol : plan en {planMs} ms, images en {imagesMs} ms, {plan.Spots.Count} touffes et cailloux de bord. Écrit dans {folder}.");
            return 0;
        }
    }
}
