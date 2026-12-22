using System.Globalization;
using System.Text;
using System.Text.Json;
using EdS.Data.Saves;
using EdS.Runtime;

namespace EdS.Tools.Stalls
{
    /// <summary>
    /// Essai du 22 décembre 2026 : outil <c>eds etals</c>. Écrit les maillages des étals d'artisan tels que <c>StallView</c> les montre (mêmes
    /// fonctions de <see cref="StallBuild"/> et <see cref="StallLooks"/>) et la place des modèles du lot C, pour la planche de contrôle hors Unity
    /// (<c>scripts/atelier/etals/planche_etals.py</c>). Lecture seule des données ; sortie déterministe.
    /// </summary>
    public static class StallSheet
    {
        /// <summary>Une échoppe du catalogue, réduite à ce que montre son étal.</summary>
        public sealed record Shop(string Id, string Profession, IReadOnlyList<string> Goods);

        public static IReadOnlyList<Shop> Shops(string dataDirectory)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(EdS.Data.Json.StallsJsonReader.PathIn(dataDirectory)));
            return doc.RootElement.GetProperty("data").GetProperty("stalls").EnumerateArray().Select(s => new Shop(s.GetProperty("id").GetString()!,
                s.GetProperty("profession").GetString()!, s.GetProperty("goods").EnumerateArray().Select(g => g.GetProperty("item").GetString()!).ToList())).ToList();
        }

        /// <summary>Un étal garni : jusqu'à douze cases, des quantités variées (une pièce seule, quelques-unes, une case pleine).</summary>
        public static IReadOnlyList<SavedStallSlot> Stock(Shop shop, int slots)
        {
            int[] counts = { 8, 3, 5, 2, 9, 1, 4 };
            return Enumerable.Range(0, Math.Min(slots, shop.Goods.Count))
                .Select(i => new SavedStallSlot(shop.Goods[i], ItemQuality.Normal, false, counts[i % counts.Length])).ToList();
        }

        public static string Json(string dataDirectory, DeviceTier tier)
        {
            IReadOnlyList<Shop> shops = Shops(dataDirectory);
            StallBudget budget = StallBudget.For(tier);
            var sb = new StringBuilder("{\"scenes\":[\n");
            bool first = true;
            void Add(string name, Shop shop, bool rented, bool master, IReadOnlyList<SavedStallSlot> stock)
            {
                sb.Append(first ? "" : ",\n");
                first = false;
                var pieces = new List<StallPiece>();
                if (rented)
                {
                    // Comme la vue : les outils prennent leurs modèles d'abord, ce qui reste du budget va aux pièces.
                    pieces.AddRange(StallLooks.Afford(StallLooks.Props(shop.Profession, stock.Count == 0), budget.Models, out int left));
                    pieces.AddRange(StallLooks.Pieces(stock, budget, left));
                }
                sb.Append("{\"name\":\"").Append(name).Append("\",\"stall\":\"").Append(shop.Id).Append("\",\"meshes\":{");
                Mesh(sb, "bois", StallBuild.Frame(shop.Profession, rented, master)).Append(',');
                Mesh(sb, "bache", StallBuild.Roof(shop.Profession, rented)).Append(',');
                if (rented) Mesh(sb, "vitres", StallBuild.Glass()).Append(',');
                Mesh(sb, "dehors", StallBuild.Shapes(pieces.Where(p => p.Outside && p.Model == null))).Append(',');
                Mesh(sb, "pieces", StallBuild.Shapes(pieces.Where(p => !p.Outside && p.Model == null))).Append("},\"models\":[");
                sb.Append(string.Join(",", pieces.Where(p => p.Model != null).Select(Model))).Append("]}");
            }
            foreach (Shop s in shops) Add("garni", s, true, false, Stock(s, 12));
            Shop bakery = shops[0], forge = shops[1];
            Add("a_louer", bakery, false, false, Array.Empty<SavedStallSlot>());
            Add("vide", bakery, true, false, Array.Empty<SavedStallSlot>());
            Add("entame", bakery, true, false, Stock(bakery, 6).Where((_, i) => i % 2 == 0).Select(x => x.WithCount(1)).ToList());
            Add("maitre", forge, true, true, Stock(forge, 12));
            // Chaque pièce vendable en forme du code, seule, puis avec son modèle : la planche des soixante-six pièces.
            foreach (Shop s in shops)
                foreach (string item in s.Goods)
                {
                    sb.Append(",\n{\"name\":\"piece\",\"stall\":\"").Append(s.Id).Append("\",\"item\":\"").Append(item).Append("\",\"meshes\":{");
                    StallGoodLook look = StallLooks.Of(item);
                    double w = Math.Max(look.Width, look.Depth);
                    Mesh(sb, "pieces", StallBuild.Shapes(new[] { new StallPiece(0, item, look.Shape, null, 0, 0, 0, 0, w) })).Append("},\"models\":[");
                    if (look.Model != null) sb.Append(Model(new StallPiece(0, item, look.Shape, look.Model, 0, 0, 0, 0, w, 0, look.ModelYaw, look.Lying, look.Tint)));
                    sb.Append("]}");
                }
            return sb.Append("\n]}\n").ToString();
        }

        private static string N(double v) => Math.Round(v, 5).ToString(CultureInfo.InvariantCulture);

        private static string Model(StallPiece p) => "{\"code\":\"" + p.Model + "\",\"at\":[" + N(p.X) + "," + N(p.Y) + "," + N(p.Z) + "],\"yaw\":" + N(p.Yaw + p.ModelYaw) + ",\"model_yaw\":" + N(p.ModelYaw) + ",\"width\":"
            + N(p.Width) + ",\"lying\":" + (p.Lying ? "true" : "false") + ",\"tint\":[" + N(p.Tint.R) + "," + N(p.Tint.G) + "," + N(p.Tint.B) + "]}";

        private static StringBuilder Mesh(StringBuilder sb, string name, StallMesh m)
        {
            sb.Append('"').Append(name).Append("\":{\"p\":[").Append(string.Join(",", m.Points.Select(p => N(p.X) + "," + N(p.Y) + "," + N(p.Z))));
            sb.Append("],\"n\":[").Append(string.Join(",", m.Normals.Select(p => N(p.X) + "," + N(p.Y) + "," + N(p.Z))));
            sb.Append("],\"uv\":[").Append(string.Join(",", m.Uvs.Select(p => N(p.U) + "," + N(p.V))));
            return sb.Append("],\"t\":[").Append(string.Join(",", m.Triangles)).Append("]}");
        }

        /// <summary><c>eds etals sortie.json [--data D] [--classe complet|modeste|telephone]</c>.</summary>
        public static int Run(string[] args, TextWriter output, TextWriter error)
        {
            string? path = null;
            string data = Path.Combine("data", "v0");
            DeviceTier tier = DeviceTier.Full;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--data" && i + 1 < args.Length) data = args[++i];
                else if (args[i] == "--classe" && i + 1 < args.Length)
                {
                    switch (args[++i])
                    {
                        case "complet": tier = DeviceTier.Full; break;
                        case "modeste": tier = DeviceTier.Modest; break;
                        case "telephone": tier = DeviceTier.Phone; break;
                        default: error.WriteLine("Classe inconnue : complet, modeste ou telephone."); return 1;
                    }
                }
                else if (path == null && !args[i].StartsWith("--", StringComparison.Ordinal)) path = args[i];
                else { error.WriteLine("Usage : eds etals sortie.json [--data D] [--classe complet|modeste|telephone]"); return 1; }
            }
            if (path == null) { error.WriteLine("Usage : eds etals sortie.json [--data D] [--classe complet|modeste|telephone]"); return 1; }
            File.WriteAllText(path, Json(data, tier));
            output.WriteLine("Étals écrits : " + path);
            return 0;
        }
    }
}
