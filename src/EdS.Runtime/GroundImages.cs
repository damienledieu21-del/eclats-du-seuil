using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.26.5 : les trois images du sol (« EdS/Sol »), calculées au lancement sur un fil de calcul : rien à importer ni à préparer dans Unity, rien de
    /// téléchargé. Des nombres (pas des couleurs), quatre octets par point, qui se répètent sans couture ; toujours les mêmes d'un lancement à l'autre.
    /// </summary>
    public static class GroundImages
    {
        /// <summary>Côtés (points) des images.</summary>
        public const int NoiseSide = 256, CobbleSide = 1024, TrackSide = 512;

        /// <summary>Mètres couverts par une répétition des pavés et des traces (Sol.hlsl : SOL_PAVES, SOL_TRACES).</summary>
        public const double CobbleMeters = 3.6, TrackMeters = 4;

        /// <summary>Pente (hauteur sur longueur) écrite aux bouts de l'échelle, dans les pavés et dans les traces (Sol.hlsl : SOL_PENTE).</summary>
        public const double SlopeMost = 1.5;

        /// <summary>Rangs de pavés par répétition.</summary>
        internal const int Courses = 26;

        // --- Bruit ----------------------------------------------------------------------------------------------------------------------------

        /// <summary>Quatre bruits de moyenne 0,5 : deux nuages (4 et 7 bosses par côté), un grain (31), des touffes rondes (13).</summary>
        public static byte[] Noise()
        {
            const int n = NoiseSide;
            var values = new double[4][];
            for (int k = 0; k < 4; k++) values[k] = new double[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    double u = (x + 0.5) / n, v = (y + 0.5) / n;
                    int at = y * n + x;
                    values[0][at] = Cloud(u, v, 4, 5, 11);
                    values[1][at] = Cloud(u, v, 7, 4, 53);
                    values[2][at] = Cloud(u, v, 31, 2, 97);
                    values[3][at] = 1 - Cells(u, v, 13, 131);
                }
            });
            var pixels = new byte[n * n * 4];
            for (int k = 0; k < 4; k++)
            {
                double mean = 0, spread = 0;
                foreach (double v in values[k]) mean += v;
                mean /= n * n;
                foreach (double v in values[k]) spread += (v - mean) * (v - mean);
                spread = Math.Sqrt(spread / (n * n));
                for (int i = 0; i < n * n; i++) pixels[i * 4 + k] = Byte(0.5 + (values[k][i] - mean) / spread * 0.19);
            }
            return pixels;
        }

        /// <summary>Somme d'octaves d'un bruit périodique (<paramref name="cells"/> bosses par côté à la première).</summary>
        private static double Cloud(double u, double v, int cells, int octaves, int seed)
        {
            double sum = 0, force = 1;
            for (int o = 0; o < octaves; o++)
            {
                sum += Smoothed(u * cells, v * cells, cells, seed + o * 17) * force;
                cells *= 2;
                force *= 0.52;
            }
            return sum;
        }

        private static double Smoothed(double x, double y, int period, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = Ease(x - ix), fy = Ease(y - iy);
            double a = Corner(ix, iy, period, seed), b = Corner(ix + 1, iy, period, seed), c = Corner(ix, iy + 1, period, seed), d = Corner(ix + 1, iy + 1, period, seed);
            return a + (b - a) * fx + (c + (d - c) * fx - a - (b - a) * fx) * fy;
        }

        private static double Ease(double t) => t * t * t * (t * (t * 6 - 15) + 10);

        /// <summary>Distance (en cases) au point le plus proche d'un semis périodique.</summary>
        private static double Cells(double u, double v, int cells, int seed)
        {
            double x = u * cells, y = v * cells, best = 9;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    double px = ix + i + Corner(ix + i, iy + j, cells, seed), py = iy + j + Corner(ix + i, iy + j, cells, seed + 1);
                    best = Math.Min(best, (px - x) * (px - x) + (py - y) * (py - y));
                }
            return Math.Sqrt(best);
        }

        /// <summary>Un nombre fixe (0 à 1) par coin de case, le même à une période près.</summary>
        private static double Corner(int x, int y, int period, int seed)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2654435761u;
                return ((h ^ (h >> 15)) >> 8) / 16777216.0;
            }
        }

        // --- Pavés ----------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Des pavés taillés, en rangs un peu ondulés : pente (rouge et vert, 0,5 : à plat), hauteur (bleu : 0 au fond du joint, 1 en haut du pavé), numéro
        /// du pavé (alpha, au hasard) : le shader en tire sa teinte, et ceux qui manquent au bord de la place.
        /// </summary>
        public static byte[] Cobbles()
        {
            const int n = CobbleSide;
            double meter = CobbleMeters / n, course = CobbleMeters / Courses;
            // Les pavés de chaque rang : leurs bords (m), de quoi remplir exactement la répétition.
            var edges = new double[Courses][];
            for (int r = 0; r < Courses; r++)
            {
                var widths = new List<double>();
                double total = 0;
                for (int k = 0; total < CobbleMeters - 0.09; k++)
                {
                    double w = 0.115 + 0.105 * Corner(k, r, 4096, 211);
                    widths.Add(w);
                    total += w;
                }
                double shift = Corner(r, 7, 4096, 223) * CobbleMeters, fit = CobbleMeters / total;
                edges[r] = new double[widths.Count + 1];
                edges[r][0] = shift;
                for (int k = 0; k < widths.Count; k++) edges[r][k + 1] = edges[r][k] + widths[k] * fit;
            }
            var height = new float[n * n];
            var number = new byte[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    double u = (x + 0.5) / n, v = (y + 0.5) / n;
                    // Rangs ondulés et bords taillés à la main.
                    double px = u * CobbleMeters + 0.030 * (Smoothed(u * 6, v * 6, 6, 301) - 0.5) + 0.013 * (Smoothed(u * 40, v * 40, 40, 307) - 0.5);
                    double py = v * CobbleMeters + 0.050 * (Smoothed(u * 5, v * 5, 5, 311) - 0.5) + 0.013 * (Smoothed(u * 40, v * 40, 40, 313) - 0.5);
                    int row = (int)Math.Floor(py / course);
                    double top = -1;
                    int name = 0;
                    for (int j = -1; j <= 1; j++)
                    {
                        int r = ((row + j) % Courses + Courses) % Courses;
                        double cy = (row + j + 0.5) * course, qx = px;
                        double[] e = edges[r];
                        while (qx < e[0]) qx += CobbleMeters;
                        while (qx >= e[e.Length - 1]) qx -= CobbleMeters;
                        int k = 0;
                        while (qx >= e[k + 1]) k++;
                        for (int i = -1; i <= 1; i++)
                        {
                            int s = (k + i + e.Length - 1) % (e.Length - 1);
                            double lap = k + i < 0 ? -CobbleMeters : k + i >= e.Length - 1 ? CobbleMeters : 0;
                            double h = Stone(qx - (e[s] + e[s + 1]) / 2 - lap, py - cy, (e[s + 1] - e[s]) / 2, course / 2, r * 64 + s);
                            if (h <= top) continue;
                            top = h;
                            name = r * 64 + s;
                        }
                    }
                    int at = y * n + x;
                    // Pierre un peu grenue, joint de terre bosselé.
                    double grain = 0.055 * (Smoothed(u * 170, v * 170, 170, 331) - 0.5) + 0.05 * (Smoothed(u * 60, v * 60, 60, 337) - 0.5);
                    height[at] = (float)Math.Max(0, Math.Min(1, Math.Max(top, 0) * 0.9 + 0.05 + grain));
                    number[at] = (byte)(1 + Corner(name, 3, 1 << 20, 401) * 254);
                }
            });
            return Relief(height, number, n, 0.021 / meter);
        }

        /// <summary>Hauteur (0 à 1, -1 dehors) d'un pavé de demi-côtés <paramref name="hx"/>, <paramref name="hy"/> au point (x, y) depuis son centre.</summary>
        private static double Stone(double x, double y, double hx, double hy, int name)
        {
            double A(int k) => Corner(name, k, 1 << 20, 409);
            double turn = (A(0) - 0.5) * 0.10, tx = x + y * turn, ty = y - x * turn;
            double joint = 0.0045 + 0.004 * A(1), round = 0.016 + 0.018 * A(2);
            double ex = hx - joint - 0.006 * A(3), ey = hy - joint - 0.008 * A(4);
            double qx = Math.Abs(tx) - ex + round, qy = Math.Abs(ty) - ey + round;
            double outside = Math.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - round;
            if (outside >= 0) return -1;
            double rim = 1 - Math.Exp(outside / 0.0085);
            double dome = 1 - 0.20 * (tx * tx / (ex * ex) + ty * ty / (ey * ey));
            double tilt = (A(5) - 0.5) * 0.24 * tx / ex + (A(6) - 0.5) * 0.24 * ty / ey;
            return Math.Max(0, rim * (dome + tilt) * (0.74 + 0.26 * A(7)));
        }

        /// <summary>Pente tirée des hauteurs (qui se répètent), hauteur et numéro. <paramref name="scale"/> : hauteur pleine, en points de l'image.</summary>
        private static byte[] Relief(float[] height, byte[] number, int n, double scale)
        {
            var pixels = new byte[n * n * 4];
            Parallel.For(0, n, y =>
            {
                int up = (y + 1) % n * n, down = (y + n - 1) % n * n;
                for (int x = 0; x < n; x++)
                {
                    int at = y * n + x;
                    double sx = (height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n]) * 0.5 * scale, sy = (height[up + x] - height[down + x]) * 0.5 * scale;
                    pixels[at * 4] = Byte(0.5 + sx / SlopeMost * 0.5);
                    pixels[at * 4 + 1] = Byte(0.5 + sy / SlopeMost * 0.5);
                    pixels[at * 4 + 2] = Byte(height[at]);
                    pixels[at * 4 + 3] = number[at];
                }
            });
            return pixels;
        }

        // --- Traces ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Un sol foulé : pas dans la neige ou la terre molle : pente (rouge et vert), hauteur (bleu, la neige intacte à 0,7, le fond d'un pas près de 0) ;
        /// cailloux épars (alpha : 0 sans caillou, sinon son bombé).
        /// </summary>
        public static byte[] Tracks()
        {
            const int n = TrackSide;
            double meter = TrackMeters / n;
            var height = new float[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    double u = (x + 0.5) / n, v = (y + 0.5) / n;
                    height[y * n + x] = (float)(0.7 + 0.16 * (Smoothed(u * 14, v * 14, 14, 503) - 0.5) + 0.10 * (Smoothed(u * 47, v * 47, 47, 509) - 0.5));
                }
            });
            // Des marcheurs qui traversent la répétition et la referment.
            var walks = new (int X, int Y, double At)[] { (1, 0, 0.18), (-1, 0, 0.71), (0, 1, 0.33), (1, 1, 0.52), (-1, 1, 0.12), (2, 1, 0.80), (0, -1, 0.86) };
            for (int w = 0; w < walks.Length; w++)
            {
                (int dx, int dy, double at) = walks[w];
                double length = Math.Sqrt(dx * dx + dy * dy) * TrackMeters, ux = dx * TrackMeters / length, uy = dy * TrackMeters / length;
                int steps = (int)Math.Round(length / 0.66);
                for (int s = 0; s < steps; s++)
                {
                    double along = (s + 0.16 * (Corner(s, w, 4096, 521) - 0.5)) * length / steps, side = (s % 2 == 0 ? 0.10 : -0.10) + 0.05 * (Corner(s, w, 4096, 523) - 0.5);
                    double cx = -uy * at * TrackMeters + ux * along - uy * side, cy = ux * at * TrackMeters + uy * along + ux * side;
                    double turn = (s % 2 == 0 ? 0.13 : -0.13) + 0.2 * (Corner(s, w, 4096, 541) - 0.5);
                    Print(height, n, meter, cx, cy, ux * Math.Cos(turn) - uy * Math.Sin(turn), uy * Math.Cos(turn) + ux * Math.Sin(turn), 0.75 + 0.25 * Corner(s, w, 4096, 547));
                }
            }
            var stones = new byte[n * n];
            for (int k = 0; k < 420; k++)
            {
                double r = 0.007 + 0.022 * Math.Pow(Corner(k, 1, 4096, 557), 3), cx = Corner(k, 2, 4096, 557) * TrackMeters, cy = Corner(k, 3, 4096, 557) * TrackMeters;
                double turn = Corner(k, 4, 4096, 557) * Math.PI, c = Math.Cos(turn), s = Math.Sin(turn), flat = 1.15 + 0.5 * Corner(k, 5, 4096, 557);
                int reach = (int)Math.Ceiling(r * 1.7 / meter) + 1, ix = (int)(cx / meter), iy = (int)(cy / meter);
                for (int j = -reach; j <= reach; j++)
                    for (int i = -reach; i <= reach; i++)
                    {
                        double x = (ix + i + 0.5) * meter - cx, y = (iy + j + 0.5) * meter - cy, a = (x * c + y * s) / (r * flat), b = (y * c - x * s) / r;
                        double h = 1 - a * a - b * b;
                        if (h <= 0) continue;
                        int at = ((iy + j) % n + n) % n * n + ((ix + i) % n + n) % n;
                        stones[at] = Math.Max(stones[at], Byte(0.35 + 0.65 * Math.Sqrt(h)));
                    }
            }
            return Relief(height, stones, n, 0.055 / meter);
        }

        /// <summary>Un pas : semelle et talon enfoncés, bourrelet autour.</summary>
        private static void Print(float[] height, int n, double meter, double cx, double cy, double ux, double uy, double force)
        {
            int reach = (int)Math.Ceiling(0.24 / meter), ix = (int)Math.Floor(cx / meter), iy = (int)Math.Floor(cy / meter);
            for (int j = -reach; j <= reach; j++)
                for (int i = -reach; i <= reach; i++)
                {
                    double x = (ix + i + 0.5) * meter - cx, y = (iy + j + 0.5) * meter - cy, a = x * ux + y * uy, b = y * ux - x * uy;
                    double sole = Math.Sqrt((a - 0.055) * (a - 0.055) / (0.105 * 0.105) + b * b / (0.052 * 0.052)), heel = Math.Sqrt((a + 0.095) * (a + 0.095) / (0.052 * 0.052) + b * b / (0.040 * 0.040));
                    double d = Math.Min(sole, heel);
                    if (d > 1.9) continue;
                    double hole = 1 - Step(0.72, 1.06, d), rim = Step(0.95, 1.18, d) * (1 - Step(1.2, 1.85, d));
                    int at = ((iy + j) % n + n) % n * n + ((ix + i) % n + n) % n;
                    height[at] = (float)Math.Max(0.02, Math.Min(1, height[at] * (1 - hole * force) + 0.10 * hole * force + 0.13 * rim * force));
                }
        }

        private static double Step(double a, double b, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        private static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
    }
}
