using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EdS.Data;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;

namespace EdS.Tools.Map
{
    /// <summary>
    /// V3.28.0 : outil <c>eds apercu-dessous</c>. Écrit l'enveloppe des dessous (maillages, lumière cuite, images des matières, lampes, objets du kit et
    /// leurs places), pour que <c>scripts/atelier/dessous/apercu.py</c> la dessine hors de Unity avec les formules mêmes du shader, et compte ce qu'elle
    /// coûte. Lecture seule : rien n'est écrit dans les données.
    /// </summary>
    public static class DungeonPreview
    {
        private const string Usage = "Usage : eds apercu-dessous <dossier> [zone…] [--data D] [--scenarios S]";

        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            string? folder = null;
            var wanted = new List<string>();
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Count) data = args[++i];
                else if (args[i] == "--scenarios" && i + 1 < args.Count) scenarios = args[++i];
                else if (args[i].StartsWith('-')) return Refuse();
                else if (folder is null) folder = args[i];
                else wanted.Add(args[i]);
            }
            if (folder is null) return Refuse();
            int Refuse()
            {
                error.WriteLine(Usage);
                return 1;
            }
            Directory.CreateDirectory(folder);
            GameDataLoadResult game = GameDataLoader.Load(data);
            if (game.Data is null || ItemJsonReader.ReadFile(ItemJsonReader.PathIn(data), game.Data).Catalog is not ItemCatalog items)
            {
                error.WriteLine(data + " : données refusées.");
                return 1;
            }
            WorldZonesLoadResult linked = ZoneJsonReader.ReadLinked(data, "zone.vallons", scenarios, game.Data, items);
            if (!linked.IsValid)
            {
                error.WriteLine(linked.Report.ToString());
                return 1;
            }
            IReadOnlyList<ZoneDefinition> zones = linked.Zones;
            var pictures = new HashSet<DungeonPicture>();
            output.WriteLine("zone                      thème     morceaux piliers sommets  triangles lampes  calcul");
            foreach (ZoneDefinition zone in zones)
            {
                string name = zone.Id.Replace("zone.", "", StringComparison.Ordinal);
                if (wanted.Count > 0 && !wanted.Contains(name)) continue;
                if (DungeonPlan.Of(zone, zones) is not DungeonPlan plan) continue;
                var clock = Stopwatch.StartNew();
                DungeonShell shell = DungeonShell.Build(plan);
                long ms = clock.ElapsedMilliseconds;
                output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-25} {1,-9} {2,8} {3,7} {4,7} {5,10} {6,6} {7,5} ms", name, plan.Theme, shell.Pieces.Count, plan.Pillars.Count, shell.Vertices,
                    shell.Triangles, shell.Lamps.Count, ms));
                Write(Path.Combine(folder, name), zone, shell);
                pictures.Add(shell.Style.Wall.Picture);
                pictures.Add(shell.Style.Floor.Picture);
            }
            pictures.Add(DungeonStyle.Wood.Picture);
            foreach (DungeonPicture p in pictures)
            {
                string file = Path.Combine(folder, p + ".rgba");
                var clock = Stopwatch.StartNew();
                File.WriteAllBytes(file, DungeonImages.Pixels(p));
                output.WriteLine("image " + p + " : " + DungeonImages.SideOf(p) + " px, " + clock.ElapsedMilliseconds + " ms");
            }
            return 0;
        }

        private static void Write(string path, ZoneDefinition zone, DungeonShell shell)
        {
            var vertices = new List<float>();
            var triangles = new List<int>();
            var pieces = new List<object>();
            int start = 0;
            foreach (ShellPiece p in shell.Pieces)
            {
                pieces.Add(new { nom = p.Name, obstacle = p.Obstacle, de = triangles.Count, triangles = p.Triangles.Length / 3 });
                for (int i = 0; i < p.VertexCount; i++)
                {
                    for (int k = 0; k < 3; k++) vertices.Add(p.Positions[i * 3 + k]);
                    for (int k = 0; k < 3; k++) vertices.Add(p.Normals[i * 3 + k]);
                    for (int k = 0; k < 4; k++) vertices.Add(p.Tangents[i * 4 + k]);
                    for (int k = 0; k < 4; k++) vertices.Add(p.Colors[i * 4 + k] / 255f);
                    for (int k = 0; k < 4; k++) vertices.Add(p.Uv0[i * 4 + k]);
                    for (int k = 0; k < 4; k++) vertices.Add(p.Uv1[i * 4 + k]);
                    for (int k = 0; k < 4; k++) vertices.Add(p.Uv2[i * 4 + k]);
                }
                foreach (int t in p.Triangles) triangles.Add(start + t);
                start += p.VertexCount;
            }
            File.WriteAllBytes(path + ".sommets", MemoryMarshal.AsBytes<float>(vertices.ToArray()).ToArray());
            File.WriteAllBytes(path + ".indices", MemoryMarshal.AsBytes<int>(triangles.ToArray()).ToArray());
            DungeonPlan plan = shell.Plan;
            DungeonStyle style = shell.Style;
            double[] C((double R, double G, double B) c) => new[] { c.R, c.G, c.B };
            object Matter(DungeonMatter m) => new { image = m.Picture.ToString(), cote = DungeonImages.SideOf(m.Picture), metres = m.Meters, creux = C(m.Dark), plein = C(m.Light), marque = C(m.Mark), relief = m.Relief, brillance = m.Shine };
            var objects = new List<object>();
            foreach (SpaceObstacle o in zone.Setup.Space!.Obstacles)
            {
                DungeonBox b = plan.Boxes.First(x => x.Id == o.Id);
                if (shell.Draws(o.Id)) continue;
                (string? folder, string? model, double height, double floor, (double Long, double Short)? tile) = KitOf(o.Id);
                objects.Add(new { id = o.Id, eau = b.Kind == DungeonSolid.Water, dossier = folder, modele = model, hauteur = height, pied = floor, tuile = tile is null ? null : new[] { tile.Value.Long, tile.Value.Short }, x0 = b.X0, z0 = b.Z0, x1 = b.X1, z1 = b.Z1 });
            }
            var scene = new
            {
                zone = zone.Id, theme = plan.Theme.ToString(), aire = new[] { plan.X0, plan.Z0, plan.X1, plan.Z1 }, parois = plan.Walls.Select(w => new[] { w.X0, w.Z0, w.X1, w.Z1 }), morceaux = pieces, paroi = Matter(style.Wall), sol = Matter(style.Floor), bois = Matter(DungeonStyle.Wood),
                salissure = C(style.Dirt), lueur = C(style.Glow), lueurForce = style.GlowPower, brume = C(style.Fog), brumeDe = style.FogStart, brumeA = style.FogEnd, genre = (int)style.Theme,
                lampes = shell.Lamps.Select(l => new { id = l.Id, genre = l.Kind.ToString(), x = l.X, y = l.Height, z = l.Z, couleur = C(l.Color), portee = l.Range, force = l.Power, flamme = l.Flame }),
                lieux = plan.Places.Select(p => new { id = p.Id, x = p.CenterX, z = p.CenterZ, vuX = shell.Lookout(p).X, vuZ = shell.Lookout(p).Z }),
                portes = plan.Doors.Select(d => new { id = d.Door.Id, x = d.X, z = d.Z, ox = d.OutX, oz = d.OutZ, dehors = d.Door.Outside }), objets = objects,
                jeu = plan.Doors.Take(1).Select(d => Behind(shell, d)).First(),
            };
            File.WriteAllText(path + ".json", JsonSerializer.Serialize(scene));
        }

        /// <summary>La vue de jeu à l'arrivée par une porte : place du héros, œil de la caméra (inclinaison 22°, bras de 5,5 m raccourci par la salle).</summary>
        private static object Behind(DungeonShell shell, DungeonDoor d)
        {
            const double pitch = 22 * Math.PI / 180;
            double hx = d.X - d.OutX * 4, hz = d.Z - d.OutZ * 4;
            (double, double, double) target = (hx, 1.6, hz), way = (d.OutX * Math.Cos(pitch), Math.Sin(pitch), d.OutZ * Math.Cos(pitch));
            double arm = shell.Room.Clear(target, way, 5.5);
            return new { x = hx, z = hz, bras = arm, ox = hx + way.Item1 * arm, oy = 1.6 + way.Item2 * arm, oz = hz + way.Item3 * arm };
        }

        private static (string? Folder, string? Model, double Height, double Floor, (double, double)? Tile) KitOf(string id)
        {
            CavePiece cave = CaveLooks.PieceFor(id);
            if (cave != CavePiece.None) return (CaveLooks.Folder, CaveLooks.ModelFor(cave), 0, 0, null);
            MinePiece mine = MineLooks.PieceFor(id);
            if (mine != MinePiece.None) return (MineLooks.Folder, MineLooks.ModelFor(mine), MineLooks.ModelHeightOf(mine), 0, null);
            CryptPiece crypt = CryptLooks.PieceFor(id);
            if (crypt != CryptPiece.None) return (CryptLooks.FolderFor(crypt), CryptLooks.ModelFor(crypt), CryptLooks.HeightOf(crypt), 0, CryptLooks.TileOf(crypt));
            SewerPiece sewer = SewerLooks.PieceFor(id);
            if (sewer != SewerPiece.None) return (SewerLooks.Folder, SewerLooks.ModelFor(sewer), SewerLooks.HeightOf(sewer), 0, SewerLooks.TileOf(sewer));
            GalleryPiece gallery = GalleryLooks.PieceFor(id);
            if (gallery != GalleryPiece.None) return (GalleryLooks.Folder, GalleryLooks.ModelFor(gallery), GalleryLooks.HeightOf(gallery), 0, GalleryLooks.TileOf(gallery));
            DrownedPiece drowned = DrownedLooks.PieceFor(id);
            return drowned == DrownedPiece.None ? (null, null, 1, 0, null) : (DrownedLooks.Folder, DrownedLooks.ModelFor(drowned), DrownedLooks.HeightOf(drowned), 0, null);
        }
    }
}
