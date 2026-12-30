using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : la surface d'une eau des dessous : points (m) et profondeur (0 au bord, 1 au large), triangles vus d'en haut.</summary>
    public sealed class WaterSheet
    {
        internal WaterSheet(IReadOnlyList<(double X, double Y, double Z, double Depth)> points, IReadOnlyList<int> triangles)
        {
            Points = points;
            Triangles = triangles;
        }

        public IReadOnlyList<(double X, double Y, double Z, double Depth)> Points { get; }
        public IReadOnlyList<int> Triangles { get; }
    }

    /// <summary>
    /// V3.28.1 (photos du 29 décembre 2026 : « un carré bleu vif qui déborde de la margelle ») : l'eau des dessous. L'ancienne eau était l'emprise de l'obstacle,
    /// posée au ras du sol, au shader de la rivière (reflet d'un ciel de jour) : le modèle du bassin, plus petit ou rond, la laissait dépasser. Ici, elle suit le
    /// contour intérieur de sa margelle, à son niveau ; la rivière et les passages, qui n'en ont pas, s'éteignent sur leur bord. Avec l'enveloppe (V3.28.0), qui creuse
    /// le sol, elle remplit ce creux jusqu'à la rive (<see cref="Bed"/>), sans la margelle du kit. Couleurs par thème. Affichage seulement : l'obstacle ne change pas.
    /// </summary>
    public static class DungeonWaters
    {
        /// <summary>Niveau de l'eau dans le modèle (part de sa hauteur) et contour intérieur, relevés sur les modèles par scripts/atelier/dessous_objets/bassins.py.</summary>
        private static readonly Dictionary<string, (double Level, double[] Inside)> Basins = new Dictionary<string, (double, double[])>(StringComparer.Ordinal)
        {
            ["bassin_grotte"] = (0.45, new[] { 0.59, 0.60, 0.59, 0.57, 0.58, 0.60, 0.63, 0.64, 0.63, 0.64, 0.65, 0.70, 0.66, 0.64, 0.70, 0.70, 0.71, 0.70, 0.70, 0.68, 0.69, 0.65, 0.65, 0.66, 0.61, 0.58, 0.59, 0.55, 0.55, 0.57, 0.59, 0.60 }),
            ["bassin_egout"] = (0.56, new[] { 0.71, 0.75, 0.77, 0.87, 1.04, 1.00, 0.88, 0.85, 0.82, 0.83, 0.90, 1.00, 1.02, 0.87, 0.79, 0.75, 0.71, 0.75, 0.79, 0.85, 1.01, 0.97, 0.88, 0.83, 0.82, 0.83, 0.90, 1.00, 1.02, 0.87, 0.81, 0.72 }),
            ["bassin_noyee"] = (0.58, new[] { 0.77, 0.77, 0.75, 0.77, 0.78, 0.76, 0.77, 0.79, 0.79, 0.77, 0.77, 0.77, 0.78, 0.75, 0.77, 0.77, 0.77, 0.77, 0.75, 0.77, 0.78, 0.76, 0.79, 0.81, 0.79, 0.77, 0.77, 0.77, 0.75, 0.77, 0.79, 0.77 }),
        };

        /// <summary>Le canal des égouts : niveau (part de la hauteur) et bande d'eau entre ses deux bords (parts de la largeur).</summary>
        public const double CanalLevel = 0.62, CanalFrom = 0.21, CanalTo = 0.74;

        /// <summary>Hauteur (m) de l'eau sans margelle ni creux : la rivière de la mine sans l'enveloppe, un passage noyé.</summary>
        public const double OpenLevel = 0.045;

        /// <summary>
        /// Hauteur (m) de l'eau dans le creux que l'enveloppe (V3.28.0) fait sous un bassin, un canal ou une rivière : sous le point le plus bas du sol autour
        /// (−6,5 cm), la rive cache donc toujours le bord de la surface, et rien ne dépasse.
        /// </summary>
        public const double BedLevel = -0.09;

        /// <summary>Les modèles de bassin dont le contour est connu.</summary>
        public static IEnumerable<string> Known => Basins.Keys;

        /// <summary>Le modèle <paramref name="model"/> a-t-il un contour ?</summary>
        public static bool Has(string? model) => model != null && Basins.ContainsKey(model);

        /// <summary>
        /// L'eau du bassin <paramref name="model"/> posé dans la boîte [x0, x1] × [z0, z1], de hauteur <paramref name="height"/> au-dessus de
        /// <paramref name="ground"/> ; <paramref name="turned"/> : le modèle a été tourné d'un quart.
        /// </summary>
        public static WaterSheet Basin(string model, double x0, double z0, double x1, double z1, double ground, double height, bool turned)
        {
            (double level, double[] inside) = Basins[model];
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hx = (x1 - x0) / 2, hz = (z1 - z0) / 2;
            int n = inside.Length;
            return Fan(cx, ground + height * level, cz, n * 2, i =>
            {
                double at = i / 2.0, a = at * 2 * Math.PI / n;
                int k = i / 2;
                double r = i % 2 == 0 ? inside[k] : (inside[k] + inside[(k + 1) % n]) / 2, u = r * Math.Sin(a), v = r * Math.Cos(a);
                // Un quart de tour de Unity (Quaternion.Euler(0, 90, 0)) : x du modèle vers −z, z vers +x.
                return turned ? (v * hx, -u * hz) : (u * hx, v * hz);
            });
        }

        /// <summary>L'eau d'un passage noyé : une flaque aux bords ronds et irréguliers dans la boîte donnée.</summary>
        public static WaterSheet Puddle(double x0, double z0, double x1, double z1, double y)
        {
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hx = (x1 - x0) / 2, hz = (z1 - z0) / 2;
            return Fan(cx, y, cz, 40, i =>
            {
                double a = i * 2 * Math.PI / 40, s = Math.Sin(a), c = Math.Cos(a);
                double square = 1 / Math.Pow(Math.Pow(Math.Abs(s), 3.2) + Math.Pow(Math.Abs(c), 3.2), 1 / 3.2);
                double r = Math.Min(1, square * (0.95 + 0.05 * Math.Sin(a * 5 + cx) * Math.Cos(a * 3 + cz)));
                return (r * s * hx, r * c * hz);
            });
        }

        private static WaterSheet Fan(double cx, double y, double cz, int sides, Func<int, (double X, double Z)> edge)
        {
            var points = new List<(double, double, double, double)>();
            var triangles = new List<int>();
            // Quatre anneaux : le bord, 0,3 m et 0,9 m plus loin, puis le milieu.
            double[] back = { 0, 0.3, 0.9 }, depth = { 0, 0.5, 1 };
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < sides; i++)
                {
                    (double x, double z) = edge(i);
                    double r = Math.Sqrt(x * x + z * z), keep = r > 1e-6 ? Math.Max(0.15, 1 - back[k] / r) : 0;
                    points.Add((cx + x * keep, y, cz + z * keep, depth[k]));
                }
            points.Add((cx, y, cz, 1));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                for (int k = 0; k < 2; k++)
                {
                    int a = k * sides + i, b = k * sides + j, c = a + sides, d = b + sides;
                    Up(points, triangles, a, b, d);
                    Up(points, triangles, a, d, c);
                }
                Up(points, triangles, 2 * sides + i, 2 * sides + j, 3 * sides);
            }
            return new WaterSheet(points, triangles);
        }

        /// <summary>
        /// Une eau qui court dans la longueur de sa boîte (canal, rivière) : elle s'éteint sur ses deux rives, pas à ses bouts. <paramref name="from"/> et
        /// <paramref name="to"/> : la bande d'eau, en parts de la largeur.
        /// </summary>
        public static WaterSheet Strip(double x0, double z0, double x1, double z1, double y, double from, double to)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            double length = alongX ? x1 - x0 : z1 - z0, width = alongX ? z1 - z0 : x1 - x0, lo = from * width, hi = to * width;
            int steps = Math.Max(1, (int)Math.Ceiling(length / 2));
            double soft = Math.Min(0.35, (hi - lo) * 0.2), deep = Math.Min(1.0, (hi - lo) * 0.4);
            double[] across = { lo, lo + soft, lo + deep, hi - deep, hi - soft, hi }, depth = { 0, 0.5, 1, 1, 0.5, 0 };
            var points = new List<(double, double, double, double)>();
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
                for (int k = 0; k < 6; k++)
                {
                    double a = length * i / steps;
                    points.Add(alongX ? (x0 + a, y, z0 + across[k], depth[k]) : (x0 + across[k], y, z0 + a, depth[k]));
                }
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < 5; k++)
                {
                    int a = i * 6 + k, b = a + 1, c = a + 6, d = c + 1;
                    Up(points, triangles, a, b, d);
                    Up(points, triangles, a, d, c);
                }
            return new WaterSheet(points, triangles);
        }

        /// <summary>
        /// L'eau qui remplit le creux de l'enveloppe, sur toute l'emprise [x0, x1] × [z0, z1] de l'obstacle, à <see cref="BedLevel"/> : la profondeur suit la pente du
        /// lit (50 cm de large). <paramref name="curbed"/> : une margelle de pierre de 34 cm tient dans l'emprise (égouts), l'eau est déjà profonde à son pied.
        /// </summary>
        public static WaterSheet Bed(double x0, double z0, double x1, double z1, bool curbed)
        {
            double[] back = curbed ? new[] { 0.26, 0.36, 0.7, 1.5 } : new[] { 0, 0.09, 0.32, 0.6, 1.5 }, depth = curbed ? new[] { 0.35, 0.5, 0.85, 1 } : new[] { 0, 0, 0.5, 0.8, 1 };
            List<double> xs = Lines(x0, x1, back), zs = Lines(z0, z1, back);
            var points = new List<(double, double, double, double)>();
            var triangles = new List<int>();
            foreach (double z in zs)
                foreach (double x in xs)
                {
                    double d = Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z));
                    int k = 1;
                    while (k < back.Length - 1 && d > back[k]) k++;
                    double t = Math.Max(0, Math.Min(1, (d - back[k - 1]) / (back[k] - back[k - 1])));
                    points.Add((x, BedLevel, z, depth[k - 1] + (depth[k] - depth[k - 1]) * t));
                }
            for (int j = 0; j + 1 < zs.Count; j++)
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    int a = j * xs.Count + i, b = a + 1, c = a + xs.Count, d = c + 1;
                    // La diagonale suit le coin : la pente y reste régulière.
                    if ((i < xs.Count / 2) == (j < zs.Count / 2))
                    {
                        Up(points, triangles, a, b, d);
                        Up(points, triangles, a, d, c);
                    }
                    else
                    {
                        Up(points, triangles, a, b, c);
                        Up(points, triangles, b, d, c);
                    }
                }
            return new WaterSheet(points, triangles);
        }

        /// <summary>Les lignes d'une grille entre deux rives : serrées au bord (<paramref name="back"/>), puis tous les deux mètres au plus.</summary>
        private static List<double> Lines(double a, double b, double[] back)
        {
            var lines = new List<double>();
            double half = (b - a) / 2;
            foreach (double d in back) if (d < half - 0.05) lines.Add(d);
            double from = lines[lines.Count - 1], width = b - a - 2 * from;
            int inner = Math.Max(2, (int)Math.Ceiling(width / 2)), n = lines.Count;
            for (int i = 0; i < n; i++) lines[i] += a;
            for (int i = 1; i < inner; i++) lines.Add(a + from + width * i / inner);
            for (int i = n - 1; i >= 0; i--) lines.Add(b - (lines[i] - a));
            return lines;
        }

        /// <summary>Un triangle tourné vers le haut (repère de Unity).</summary>
        private static void Up(List<(double X, double Y, double Z, double Depth)> p, List<int> triangles, int a, int b, int c)
        {
            double y = (p[b].Z - p[a].Z) * (p[c].X - p[a].X) - (p[b].X - p[a].X) * (p[c].Z - p[a].Z);
            if (Math.Abs(y) < 1e-9) return;
            triangles.Add(a);
            triangles.Add(y > 0 ? b : c);
            triangles.Add(y > 0 ? c : b);
        }

        /// <summary>Couleurs linéaires de l'eau d'un thème (au bord, au large), part d'écume ou de crasse qui flotte, et force du courant (m/s).</summary>
        public static ((double R, double G, double B) Edge, (double R, double G, double B) Deep, (double R, double G, double B) Scum, double ScumShare, double Flow) Of(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Sewer => ((0.060, 0.066, 0.026), (0.010, 0.014, 0.006), (0.075, 0.085, 0.035), 0.55, 0.10),
            DungeonTheme.Drowned => ((0.026, 0.084, 0.080), (0.003, 0.017, 0.019), (0.10, 0.17, 0.15), 0.18, 0.02),
            DungeonTheme.Crypt => ((0.045, 0.045, 0.040), (0.006, 0.007, 0.008), (0.07, 0.07, 0.06), 0.15, 0.0),
            DungeonTheme.Mine => ((0.048, 0.050, 0.046), (0.005, 0.009, 0.012), (0.08, 0.08, 0.075), 0.15, 0.35),
            _ => ((0.034, 0.045, 0.040), (0.004, 0.008, 0.009), (0.11, 0.13, 0.12), 0.12, 0.25),
        };
    }
}
