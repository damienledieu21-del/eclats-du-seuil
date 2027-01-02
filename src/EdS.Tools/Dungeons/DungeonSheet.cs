using System.Globalization;
using System.Text;
using EdS.Data;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Runtime;

namespace EdS.Tools.Dungeons
{
    /// <summary>
    /// V3.28.1 : outil <c>eds dessous-objets</c>. Écrit les maillages des objets des dessous tels que le jeu les montre (<see cref="DungeonShapes"/>,
    /// <see cref="DungeonDetails"/>), pour la planche de contrôle hors de Unity (<c>scripts/atelier/dessous_objets/apercu.py</c>). Sortie déterministe.
    /// </summary>
    public static class DungeonSheet
    {
        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            if (args.Count == 2 && !args[0].StartsWith('-')) return Place(args[0], args[1], output, error);
            if (args.Count != 1 || args[0].StartsWith('-'))
            {
                error.WriteLine("Usage : eds dessous-objets <sortie.json> [dessous, par exemple zone.crypte_tombeau]");
                return 1;
            }
            string json = Json(out int objects, out int triangles);
            File.WriteAllText(args[0], json);
            output.WriteLine(objects + " objets, " + triangles + " triangles : " + args[0]);
            return 0;
        }

        /// <summary>Le dessous <paramref name="zone"/> tel que l'ambiance le pose : détails, eaux, lueurs, lampes, et la boîte de chaque modèle du kit.</summary>
        private static int Place(string path, string zone, TextWriter output, TextWriter error)
        {
            string data = System.IO.Path.Combine("data", "v0");
            GameData game = GameDataLoader.Load(data).Data!;
            IReadOnlyList<ZoneDefinition> zones = ZoneJsonReader.ReadLinked(data, AdventureSession.ZoneId, "scenarios", game, ItemJsonReader.ReadFile(ItemJsonReader.PathIn(data), game).Catalog!).Zones;
            ZoneDefinition? found = zones.FirstOrDefault(z => z.Id == zone);
            DungeonPlan? plan = found is null ? null : DungeonPlan.Of(found, zones);
            if (plan is null)
            {
                error.WriteLine("Pas un dessous : " + zone);
                return 1;
            }
            IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
            DungeonShell shell = DungeonShell.Build(plan);
            var foot = new DungeonFoot(shell);
            IReadOnlyList<PlacedDetail> details = DungeonDetails.Place(plan, Array.Empty<(double, double)>(), 0.75, foot);
            IReadOnlyList<(double X, double Z, double Radius)> shore = DungeonDetails.Shore(plan, 0.75);
            IReadOnlyList<(int X, int Z, StallMesh Mesh)> batches = DungeonDetails.Batches(details, 24, shore);
            List<GlintQuad> glints = DungeonGlow.Quads(plan, lamps, 0.6).ToList();
            // V3.28.2 : le rideau d'eau des portes de la grotte de la cascade (SpaceView.Cave), à 0,8 m dehors.
            if (plan.Theme == DungeonTheme.Cave && plan.Boxes.All(b => MineLooks.PieceFor(b.Id) == MinePiece.None))
                foreach (DungeonDoor d in plan.Doors.Where(d => d.Door.Outside))
                    glints.AddRange(DungeonGlow.Curtain(4.6, 4.4, -d.OutX, -d.OutZ).Select(q => new GlintQuad(q.Kind, q.X + d.X + d.OutX * 0.8, q.Y, q.Z + d.Z + d.OutZ * 0.8, q.Seed, q.Width, q.Height, q.Rise, q.Color, q.Axis)));
            var sb = new StringBuilder("{\"aire\":[").Append(string.Join(",", new[] { plan.X0, plan.Z0, plan.X1, plan.Z1 }.Select(N))).Append("],\"theme\":\"").Append(plan.Theme).Append("\",\"murs\":[");
            sb.Append(string.Join(",", plan.Walls.Concat(plan.Pillars).Select(b => "[" + N(b.X0) + "," + N(b.Z0) + "," + N(b.X1) + "," + N(b.Z1) + "]"))).Append("],\"lampes\":[");
            sb.Append(string.Join(",", lamps.Select(l => "{\"ou\":[" + N(l.X) + "," + N(l.Height) + "," + N(l.Z) + "],\"couleur\":[" + N(l.Color.R) + "," + N(l.Color.G) + "," + N(l.Color.B) + "],\"force\":" + N(l.Power) + ",\"portee\":" + N(l.Range) + "}")));
            sb.Append("],\"lueurs\":[").Append(string.Join(",", glints.Select(q => "[" + string.Join(",", new[] { (double)(int)q.Kind, q.X, q.Y, q.Z, q.Seed, q.Width, q.Height, q.Rise, q.Axis.X, q.Axis.Y, q.Axis.Z, q.Color.R, q.Color.G, q.Color.B }.Select(N)) + "]")));
            sb.Append("],\"kit\":[").Append(string.Join(",", plan.Boxes.Where(b => !shell.Draws(b.Id) && b.Kind != DungeonSolid.Water).Select(b => (Box: b, Model: ModelOf(b.Id))).Where(b => b.Model != null).Select(b => "{\"modele\":\"" + b.Model + "\",\"boite\":[" + N(b.Box.X0) + "," + N(b.Box.Z0) + "," + N(b.Box.X1) + "," + N(b.Box.Z1) + "],\"hauteur\":" + N(CaveLooks.PieceFor(b.Box.Id) == CavePiece.None ? DungeonPlan.HeightOf(b.Box.Id) : 0) + "}")));
            int wide = (int)(plan.X1 - plan.X0) + 1, deep = (int)(plan.Z1 - plan.Z0) + 1;
            sb.Append("],\"fond\":{\"large\":").Append(wide).Append(",\"v\":[").Append(string.Join(",", Enumerable.Range(0, wide * deep).Select(i => "[" + Rgb(DungeonGlow.Ambience(plan, lamps, plan.X0 + i % wide, plan.Z0 + i / wide, 1)) + "]")))
                .Append("],\"sens\":[").Append(string.Join(",", Enumerable.Range(0, wide * deep).Select(i => "[" + Rgb(DungeonGlow.Side(plan, lamps, plan.X0 + i % wide, plan.Z0 + i / wide, 1)) + "]"))).Append("]}");
            var look = DungeonWaters.Of(plan.Theme);
            sb.Append(",\"eau\":{\"bord\":[").Append(Rgb(look.Edge)).Append("],\"large\":[").Append(Rgb(look.Deep)).Append("],\"ecume\":[").Append(Rgb(look.Scum)).Append(',').Append(N(look.ScumShare)).Append("],\"courant\":").Append(N(look.Flow)).Append("},\"eaux\":[");
            sb.Append(string.Join(",", plan.Waters.Select(b =>
            {
                WaterSheet w = DungeonWaters.Bed(b.X0, b.Z0, b.X1, b.Z1, plan.Theme == DungeonTheme.Sewer);
                return "{\"p\":[" + string.Join(",", w.Points.Select(q => N(q.X) + "," + N(q.Y) + "," + N(q.Z) + "," + N(q.Depth))) + "],\"t\":[" + string.Join(",", w.Triangles) + "]}";
            })));
            sb.Append("],\"details\":[").Append(string.Join(",", batches.Select(b => MeshJson(b.Mesh)))).Append("]}\n");
            File.WriteAllText(path, sb.ToString());
            output.WriteLine(zone + " : " + details.Count + " détails et " + shore.Count + " pierres de rive en " + batches.Count + " maillages (" + batches.Sum(b => b.Mesh.TriangleCount) + " triangles), " + glints.Count + " lueurs, " + lamps.Count + " lampes");
            return 0;
        }

        private static string? ModelOf(string id) => MineLooks.ModelFor(MineLooks.PieceFor(id)) ?? CaveLooks.ModelFor(CaveLooks.PieceFor(id)) ?? CryptLooks.ModelFor(CryptLooks.PieceFor(id))
            ?? SewerLooks.ModelFor(SewerLooks.PieceFor(id)) ?? GalleryLooks.ModelFor(GalleryLooks.PieceFor(id)) ?? DrownedLooks.ModelFor(DrownedLooks.PieceFor(id));

        private static string MeshJson(StallMesh m) => "{\"p\":[" + string.Join(",", m.Points.Select(q => N(q.X) + "," + N(q.Y) + "," + N(q.Z))) + "],\"n\":[" + string.Join(",", m.Normals.Select(q => N(q.X) + "," + N(q.Y) + "," + N(q.Z)))
            + "],\"uv\":[" + string.Join(",", m.Uvs.Select(q => N(q.U) + "," + N(q.V))) + "],\"m\":[" + string.Join(",", Enumerable.Range(0, m.Points.Count).Select(k =>
            {
                (double wood, double metal, double relief) = PropMatter.At(m.Uvs[k].U, m.Uvs[k].V);
                return N(wood) + "," + N(metal) + "," + N(m.Shines[k]) + "," + N(relief);
            })) + "],\"t\":[" + string.Join(",", m.Triangles) + "]}";

        /// <summary>Tous les objets à montrer : nom, pièces et couleur de leur lueur d'état.</summary>
        public static IEnumerable<(string Name, IReadOnlyList<DungeonPiece> Pieces, (double R, double G, double B) Glow)> Objects()
        {
            (double, double, double) seal = DungeonLooks.Color(DungeonMarkKind.Seal, "ready", true), none = (0, 0, 0), lit = ExplorationLooks.Color(ExplorationMarkKind.PuzzleElement, "plaques", 1, true),
                dark = ExplorationLooks.Color(ExplorationMarkKind.PuzzleElement, "plaques", 0, true);
            yield return ("levier", DungeonShapes.Mark(DungeonMarkKind.Lever, "pointes", true, true, 0), none);
            yield return ("mecanisme", DungeonShapes.Mark(DungeonMarkKind.Mechanism, "pointes", true, true, 0), none);
            yield return ("sceau", DungeonShapes.Mark(DungeonMarkKind.Seal, "ready", true, true, 1.6), seal);
            yield return ("heroique", DungeonShapes.Mark(DungeonMarkKind.HeroicStone, "ready", true, true, 0.6), HeroicLooks.StoneGlow("ready", "chapelle"));
            foreach (string look in new[] { "pointes", "flechettes", "pierres", "gaz", "lames", "maree" })
            {
                yield return ("indice_" + look, DungeonShapes.Mark(DungeonMarkKind.Trap, look, true, false, 1.6), none);
                yield return ("piege_" + look, DungeonShapes.Mark(DungeonMarkKind.Trap, look, true, true, 1.6), none);
            }
            foreach (string look in new[] { "leviers", "plaques", "pierres", "cloches", "braseros", "symboles" })
                yield return ("enigme_" + look, DungeonShapes.Puzzle(look, true, 2), look == "braseros" || look == "leviers" || look == "cloches" ? none : lit);
            yield return ("enigme_plaque_eteinte", DungeonShapes.Puzzle("plaques", false, 4), dark);
            foreach (string look in new[] { "coffre", "reliquaire", "urne", "sac", "bourse", "cache" })
            {
                yield return ("tresor_" + look, DungeonShapes.Treasure(look, false), none);
                yield return ("tresor_" + look + "_ouvert", DungeonShapes.Treasure(look, true), none);
            }
            foreach (DungeonDetail kind in (DungeonDetail[])Enum.GetValues(typeof(DungeonDetail)))
                for (int variant = 0; variant < 2; variant++)
                {
                    var m = new StallMesh();
                    DungeonDetails.Draw(m, kind, variant * 5 + 1);
                    yield return ("detail_" + kind.ToString().ToLowerInvariant() + (variant == 0 ? "" : "_b"), new[] { new DungeonPiece("detail", m) }, none);
                }
        }

        public static string Json(out int objects, out int triangles)
        {
            var sb = new StringBuilder("{\"objets\":[");
            objects = triangles = 0;
            foreach ((string name, IReadOnlyList<DungeonPiece> pieces, (double R, double G, double B) glow) in Objects())
            {
                sb.Append(objects++ == 0 ? "\n" : ",\n").Append("{\"nom\":\"").Append(name).Append("\",\"lueur\":[").Append(N(glow.R)).Append(',').Append(N(glow.G)).Append(',').Append(N(glow.B)).Append("],\"pieces\":[");
                for (int i = 0; i < pieces.Count; i++)
                {
                    DungeonPiece p = pieces[i];
                    triangles += p.Mesh.TriangleCount;
                    sb.Append(i == 0 ? "" : ",").Append("{\"mouvement\":\"").Append(p.Motion).Append("\",\"luit\":").Append(p.Glow ? "1" : "0").Append(",\"pivot\":[").Append(N(p.X)).Append(',').Append(N(p.Y)).Append(',')
                        .Append(N(p.Z)).Append("],\"forme\":").Append(MeshJson(p.Mesh)).Append('}');
                }
                sb.Append("]}");
            }
            return sb.Append("\n]}\n").ToString();
        }

        private static string Rgb((double R, double G, double B) c) => N(c.R) + "," + N(c.G) + "," + N(c.B);

        private static string N(double v) => Math.Round(v, 5).ToString(CultureInfo.InvariantCulture);
    }
}
