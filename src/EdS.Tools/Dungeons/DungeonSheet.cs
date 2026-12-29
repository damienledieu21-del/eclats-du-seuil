using System.Globalization;
using System.Text;
using EdS.Runtime;

namespace EdS.Tools.Dungeons
{
    /// <summary>
    /// V3.28.1 : outil <c>eds dessous-objets</c>. Écrit les maillages des objets des dessous tels que le jeu les montre (<see cref="DungeonShapes"/>,
    /// <see cref="DungeonDetails"/>), pour la planche de contrôle hors de Unity (<c>scripts/atelier/dessous/apercu.py</c>). Sortie déterministe.
    /// </summary>
    public static class DungeonSheet
    {
        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            if (args.Count != 1 || args[0].StartsWith('-'))
            {
                error.WriteLine("Usage : eds dessous-objets <sortie.json>");
                return 1;
            }
            string json = Json(out int objects, out int triangles);
            File.WriteAllText(args[0], json);
            output.WriteLine(objects + " objets, " + triangles + " triangles : " + args[0]);
            return 0;
        }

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
                        .Append(N(p.Z)).Append("],\"p\":[").Append(string.Join(",", p.Mesh.Points.Select(q => N(q.X) + "," + N(q.Y) + "," + N(q.Z)))).Append("],\"n\":[")
                        .Append(string.Join(",", p.Mesh.Normals.Select(q => N(q.X) + "," + N(q.Y) + "," + N(q.Z)))).Append("],\"uv\":[").Append(string.Join(",", p.Mesh.Uvs.Select(q => N(q.U) + "," + N(q.V))))
                        .Append("],\"m\":[").Append(string.Join(",", Enumerable.Range(0, p.Mesh.Points.Count).Select(k => { (double wood, double metal, double relief) = DungeonMatter.At(p.Mesh.Uvs[k].U, p.Mesh.Uvs[k].V); return N(wood) + "," + N(metal) + "," + N(p.Mesh.Shines[k]) + "," + N(relief); })))
                        .Append("],\"t\":[").Append(string.Join(",", p.Mesh.Triangles)).Append("]}");
                }
                sb.Append("]}");
            }
            return sb.Append("\n]}\n").ToString();
        }

        private static string N(double v) => Math.Round(v, 5).ToString(CultureInfo.InvariantCulture);
    }
}
