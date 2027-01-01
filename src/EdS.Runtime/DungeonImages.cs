using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : les images des dessous.</summary>
    public enum DungeonPicture
    {
        /// <summary>Roche taillée au pic.</summary>
        PickedRock = 0,
        /// <summary>Terre battue, cailloux, éclats de charbon.</summary>
        Earth = 1,
        Limestone = 2,
        /// <summary>Sol de concrétions : petits gours et graviers pris dans la calcite.</summary>
        Flowstone = 3,
        /// <summary>Pierre de taille.</summary>
        Ashlar = 4,
        /// <summary>Dallage usé.</summary>
        Slabs = 5,
        Brick = 6,
        /// <summary>Pavés d'égout.</summary>
        Setts = 7,
        Basalt = 8,
        /// <summary>Calcaire rongé, plein de trous, coquilles prises dedans.</summary>
        WornLimestone = 9,
        /// <summary>Sable humide, rides du courant.</summary>
        Sand = 10,
        Wood = 11,
    }

    /// <summary>
    /// V3.28.0 : les images des matières des dessous (« EdS/Dessous »), calculées au chargement sur un fil de calcul, comme celles du sol du dehors
    /// (<see cref="GroundImages"/>) : rien à importer, rien à préparer, rien de réduit par le réglage des textures. Des nombres, quatre octets par point :
    /// ton (0 à 1), marque (joint, veine, coquille), pente en u, pente en v. Elles se répètent sans couture et sont toujours les mêmes.
    /// </summary>
    public static class DungeonImages
    {
        /// <summary>Pente (hauteur sur longueur) écrite aux bouts de l'échelle (Dessous.hlsl : DESSOUS_PENTE).</summary>
        public const double SlopeMost = 1.5;

        public static int SideOf(DungeonPicture picture) => picture == DungeonPicture.Basalt ? 512 : 1024;

        /// <summary>Mètres couverts, les mêmes que <see cref="DungeonMatter.Meters"/> : la pente en dépend.</summary>
        private static double MetersOf(DungeonPicture p) => p switch
        {
            DungeonPicture.Limestone => 4.0, DungeonPicture.WornLimestone => 4.0, DungeonPicture.Flowstone => 3.4, DungeonPicture.Ashlar => 3.2, DungeonPicture.Slabs => 3.2, DungeonPicture.Brick => 2.0,
            DungeonPicture.Setts => 2.6, DungeonPicture.Basalt => 2.4, DungeonPicture.Wood => 1.4, _ => 3.0,
        };

        public static byte[] Pixels(DungeonPicture picture)
        {
            int n = SideOf(picture);
            double meters = MetersOf(picture);
            var height = new float[n * n];
            var tone = new float[n * n];
            var mark = new float[n * n];
            Courses? courses = picture switch
            {
                DungeonPicture.Ashlar => new Courses(8, 4, 6, 0.25, 31),
                DungeonPicture.Slabs => new Courses(4, 3, 5, 0.3, 57),
                DungeonPicture.Brick => new Courses(26, 9, 9, 0, 73),
                DungeonPicture.Setts => new Courses(10, 7, 10, 0.15, 91),
                _ => null,
            };
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    (double h, double t, double m) = Sample(picture, (x + 0.5) / n, (y + 0.5) / n, meters, courses);
                    height[y * n + x] = (float)h;
                    tone[y * n + x] = (float)t;
                    mark[y * n + x] = (float)m;
                }
            });
            var pixels = new byte[n * n * 4];
            double step = 2 * meters / n;
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    int at = y * n + x;
                    double du = (height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n]) / step, dv = (height[(y + 1) % n * n + x] - height[(y + n - 1) % n * n + x]) / step;
                    pixels[at * 4] = Byte(tone[at]);
                    pixels[at * 4 + 1] = Byte(mark[at]);
                    pixels[at * 4 + 2] = Byte(0.5 + du / SlopeMost / 2);
                    pixels[at * 4 + 3] = Byte(0.5 + dv / SlopeMost / 2);
                }
            });
            return pixels;
        }

        private static byte Byte(double v) => (byte)Math.Round(255 * Clamp01(v));

        // --- Bruits qui se répètent ---------------------------------------------------------------------------------------------------------------------

        private static double Per(double u, double v, int pu, int pv, int salt)
        {
            double x = u * pu, y = v * pv;
            int ix = Floor(x), iy = Floor(y);
            double fx = Ease(x - ix), fy = Ease(y - iy);
            double H(int a, int b) => Hash(((a % pu) + pu) % pu, ((b % pv) + pv) % pv, 0, salt);
            return Mix(Mix(H(ix, iy), H(ix + 1, iy), fx), Mix(H(ix, iy + 1), H(ix + 1, iy + 1), fx), fy) * 2 - 1;
        }

        private static double Cloud(double u, double v, int pu, int pv, int octaves, int salt)
        {
            double sum = 0, force = 0.55;
            for (int o = 0; o < octaves; o++)
            {
                sum += force * Per(u, v, pu, pv, salt + o);
                pu *= 2;
                pv *= 2;
                force *= 0.55;
            }
            return sum;
        }

        /// <summary>Cellule la plus proche : écart à son centre (en cellules), distance au bord, et son numéro.</summary>
        private static (double Dx, double Dy, double D, double Edge, int Id) Cell(double u, double v, int n, int salt)
        {
            double x = u * n, y = v * n, d1 = 9, d2 = 9, bx = 0, by = 0;
            int ix = Floor(x), iy = Floor(y), id = 0;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    int cx = ix + a, cy = iy + b, wx = ((cx % n) + n) % n, wy = ((cy % n) + n) % n;
                    double dx = x - cx - 0.1 - 0.8 * Hash(wx, wy, 0, salt), dy = y - cy - 0.1 - 0.8 * Hash(wx, wy, 0, salt + 1), d = dx * dx + dy * dy;
                    if (d < d1)
                    {
                        d2 = d1;
                        d1 = d;
                        bx = dx;
                        by = dy;
                        id = wy * n + wx;
                    }
                    else if (d < d2) d2 = d;
                }
            return (bx, by, Math.Sqrt(d1), Math.Sqrt(d2) - Math.Sqrt(d1), id);
        }

        /// <summary>Assises d'un appareil : rangs, puis pierres de longueurs inégales, qui se répètent.</summary>
        private sealed class Courses
        {
            private readonly double[] _rows;
            private readonly double[][] _joints;

            internal Courses(int rows, int least, int most, double uneven, int salt)
            {
                _rows = new double[rows + 1];
                for (int r = 1; r <= rows; r++) _rows[r] = _rows[r - 1] + 1 + uneven * 2 * (Hash(r, 0, 0, salt) - 0.5);
                for (int r = 1; r <= rows; r++) _rows[r] /= _rows[rows] > 0 && r < rows ? _rows[rows] : 1;
                _rows[rows] = 1;
                _joints = new double[rows][];
                for (int r = 0; r < rows; r++)
                {
                    int n = least + (int)(Hash(r, 1, 0, salt) * (most - least + 0.999));
                    bool even = least == most;
                    double shift = even ? (r % 2 * 0.5 + 0.06 * Hash(r, 2, 0, salt)) / n : Hash(r, 2, 0, salt);
                    var at = new double[n];
                    double sum = 0;
                    var wide = new double[n];
                    for (int i = 0; i < n; i++) sum += wide[i] = 1 + (even ? 0.06 : 0.7) * (Hash(r, i, 1, salt) - 0.5) * 2;
                    double x = shift;
                    for (int i = 0; i < n; i++)
                    {
                        at[i] = x - Math.Floor(x);
                        x += wide[i] / sum;
                    }
                    Array.Sort(at);
                    _joints[r] = at;
                }
            }

            /// <summary>Distance (m) au joint, coins arrondis de <paramref name="round"/> m ; place dans la pierre (−1 à 1) ; numéro de la pierre.</summary>
            internal (double Edge, double Px, double Py, int Id) At(double u, double v, double meters, double round)
            {
                v -= Math.Floor(v);
                u -= Math.Floor(u);
                int r = 0;
                while (r + 1 < _joints.Length && v >= _rows[r + 1]) r++;
                double[] j = _joints[r];
                int i = 0;
                while (i < j.Length && u >= j[i]) i++;
                double right = i < j.Length ? j[i] : j[0] + 1, left = i > 0 ? j[i - 1] : j[j.Length - 1] - 1;
                double hw = (right - left) / 2 * meters, hh = (_rows[r + 1] - _rows[r]) / 2 * meters, px = u * meters - (left + right) / 2 * meters, py = v * meters - (_rows[r] + _rows[r + 1]) / 2 * meters;
                double qx = Math.Abs(px) - hw + round, qy = Math.Abs(py) - hh + round;
                double d = Math.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - round;
                return (-d, px / hw, py / hh, r * 64 + i % j.Length);
            }
        }

        // --- Matières -----------------------------------------------------------------------------------------------------------------------------------

        private static (double H, double Tone, double Mark) Sample(DungeonPicture picture, double u, double v, double meters, Courses? courses)
        {
            switch (picture)
            {
                case DungeonPicture.PickedRock:
                {
                    // V3.28.2 : une roche cassée, pas du verre brisé. Les pans se fondent les uns dans les autres (leur relief s'annule au bord) ; les arêtes franches
                    // viennent de fentes irrégulières et de ressauts du litage ; la matière fine domine de près.
                    double wu = u + 0.034 * Cloud(u, v, 5, 5, 5, 1), wv = v + 0.034 * Cloud(u, v, 5, 5, 5, 9), n = Cloud(u, v, 6, 6, 6, 26), rough = Cloud(u, v, 40, 40, 4, 36), grit = Per(u, v, 210, 210, 37);
                    double h = 0.046 * n + 0.0065 * rough + 0.0008 * grit, tone = 0.50 + 0.17 * n + 0.15 * rough + 0.06 * grit, ragged = 0.010 * Cloud(u, v, 26, 26, 4, 38), torn = 0.010 * Cloud(u, v, 26, 26, 4, 39);
                    foreach ((int cells, double high, double skew, int salt) in new[] { (5, 0.048, 0.60, 21), (10, 0.024, 0.66, 28), (21, 0.010, 0.62, 40) })
                    {
                        var c = Cell(wu + ragged, wv + torn, cells, salt);
                        double k = meters / cells, tilt = (Hash(c.Id, 3, 0, salt) - 0.5) * c.Dx + (Hash(c.Id, 4, 0, salt) - 0.35) * c.Dy * 1.5;
                        double part = Step(-0.45, 0.3, Per(u, v, 7, 7, salt + 3)) * Step(-0.02, 0.13, c.Edge);
                        h += part * (high * (Hash(c.Id, 2, 0, salt) - 0.5) + skew * k * 0.50 * tilt);
                        tone += part * (0.07 * (Hash(c.Id, 5, 0, salt) - 0.5) + 0.20 * tilt);
                    }
                    // Ressauts du litage : des marches de travers, de hauteurs inégales, mangées par endroits.
                    double bed = 7 * wv + 1.3 * Cloud(u, v, 3, 4, 4, 41), step = bed - Math.Floor(bed), ledge = Step(0.0, 0.16, step) * (1 - step) * Step(-0.2, 0.45, Cloud(u, v, 5, 7, 3, 43));
                    h += 0.018 * ledge;
                    tone += 0.14 * (ledge - 0.3);
                    // Fentes : rares, de largeur changeante.
                    double crack = Step(0.90, 1.0, 1 - Math.Abs(Cloud(wu, wv, 4, 6, 6, 44)) * 3.4) * Step(0.05, 0.5, Cloud(u, v, 6, 6, 3, 46));
                    h -= 0.010 * crack;
                    tone -= 0.22 * crack;
                    // Par plages, les coups de pic en rangs.
                    var zone = Cell(wu, wv, 4, 34);
                    double a = (Hash(zone.Id, 0, 0, 22) < 0.5 ? -1 : 1) * (0.55 + 0.5 * Hash(zone.Id, 1, 0, 22)), cs = Math.Cos(a), sn = Math.Sin(a), m4 = meters / 4;
                    double p = (zone.Dx * cs + zone.Dy * sn) * m4, q = (-zone.Dx * sn + zone.Dy * cs) * m4, row = q / 0.058 + 0.5 * Cloud(u, v, 20, 20, 2, 23);
                    int ri = Floor(row);
                    double f = row - ri, along = p / 0.24 + 7 * Hash(zone.Id, ri, 0, 24);
                    int stroke = Floor(along);
                    double g = along - stroke, deep = Step(0.35, 0.8, Hash(zone.Id, ri, stroke, 25)) * Step(0.0, 0.45, Per(u, v, 6, 6, 35)) * Step(0, 0.2, zone.Edge);
                    double scoop = (1 - (2 * f - 1) * (2 * f - 1)) * deep * Step(0, 0.10, g) * (1 - 0.8 * Step(0.7, 1, g));
                    // Minerai : des filets qui se croisent, et des grains autour ; jamais des taches.
                    double thread = Step(0.80, 0.98, 1 - Math.Abs(Cloud(wu, wv, 9, 9, 4, 27)) * 3.0) * Step(-0.15, 0.35, Cloud(u, v, 11, 11, 3, 47)), speck = Step(0.52, 0.72, Cloud(u, v, 70, 70, 2, 48)) * Step(0.0, 0.5, Cloud(u, v, 8, 8, 3, 49));
                    return (h - 0.008 * scoop, tone + 0.08 * (0.3 - scoop) * deep, Math.Max(0.95 * thread, 0.75 * speck));
                }
                case DungeonPicture.Earth:
                {
                    double n = Cloud(u, v, 5, 5, 6, 31), wu = u + 0.006 * Cloud(u, v, 30, 30, 2, 36), wv = v + 0.006 * Cloud(u, v, 30, 30, 2, 38), h = 0.026 * n, tone = 0.42 + 0.34 * n + 0.10 * Per(u, v, 120, 120, 39), mark = 0;
                    double where = Step(-0.35, 0.45, Cloud(u, v, 6, 6, 2, 37));
                    foreach ((int cells, double part, double high, int salt) in new[] { (15, 0.16, 0.020, 41), (37, 0.30, 0.009, 45), (74, 0.42, 0.005, 53) })
                    {
                        var c = Cell(wu, wv, cells, salt);
                        double r = 0.14 + 0.30 * Hash(c.Id, 1, 0, salt), flat = 0.6 + 0.4 * Hash(c.Id, 4, 0, salt), d = Math.Sqrt(c.Dx * c.Dx + c.Dy * c.Dy / (flat * flat));
                        if (Hash(c.Id, 0, 0, salt) > part * (0.4 + where) || d > r) continue;
                        double t = 1 - d * d / (r * r);
                        h += high * Math.Sqrt(t);
                        tone = Mix(tone, 0.32 + 0.42 * Hash(c.Id, 2, 0, salt), 0.8 * Step(0, 0.25, t));
                        if (Hash(c.Id, 3, 0, salt) < 0.22) mark = Step(0, 0.3, t);
                    }
                    return (h, tone, Math.Max(mark, 0.75 * Step(0.30, 0.62, Cloud(u, v, 14, 14, 4, 49))));
                }
                case DungeonPicture.Limestone:
                {
                    double wu = u + 0.025 * Cloud(u, v, 4, 4, 4, 51), n = Cloud(wu, v, 4, 4, 6, 52), folds = Per(wu, v, 21, 2, 55) + 0.5 * Per(wu, v, 46, 4, 56), ridge = 1 - Math.Abs(Cloud(wu, v, 5, 3, 5, 59)) * 4.2;
                    // V3.28.2 : des fissures rares, fines, du ton de la roche, qui se perdent ; noires et partout, elles avaient l'air dessinées.
                    double crack = Step(0.90 + 0.06 * Per(u, v, 13, 13, 53), 1.0, ridge) * Step(0.15, 0.6, Cloud(u, v, 4, 4, 3, 60)), pit = Math.Max(0, Cloud(u, v, 34, 34, 2, 57) - 0.28) * Step(0.0, 0.4, Per(u, v, 6, 6, 50));
                    return (0.060 * n + 0.010 * folds - 0.004 * crack - 0.040 * pit, 0.52 + 0.36 * n + 0.09 * folds - 0.09 * crack - 0.6 * pit, 0.75 * Step(-0.1, 0.9, Per(wu, v, 9, 2, 58) + 0.8 * n));
                }
                case DungeonPicture.Flowstone:
                {
                    double n = Cloud(u, v, 5, 5, 6, 61), g = 3.2 * Cloud(u + 0.03 * Cloud(u, v, 12, 12, 3, 66), v, 3, 3, 2, 62), f = g - Math.Floor(g);
                    double rim = Math.Exp(-(f - 0.5) * (f - 0.5) / 0.004) * Step(-0.05, 0.5, Cloud(u, v, 6, 6, 2, 67)), h = 0.012 * rim + 0.034 * n, tone = 0.44 + 0.38 * n + 0.12 * rim + 0.06 * Per(u, v, 90, 90, 68);
                    foreach ((int cells, double part, double high, int salt) in new[] { (19, 0.16, 0.016, 63), (46, 0.26, 0.007, 69) })
                    {
                        var c = Cell(u + 0.004 * Cloud(u, v, 40, 40, 2, 65), v, cells, salt);
                        double r = 0.12 + 0.30 * Hash(c.Id, 1, 0, salt);
                        if (Hash(c.Id, 0, 0, salt) > part || c.D > r) continue;
                        double t = 1 - c.D * c.D / (r * r);
                        h += high * Math.Sqrt(t);
                        tone = Mix(tone, 0.36 + 0.42 * Hash(c.Id, 2, 0, salt), 0.75 * Step(0, 0.3, t));
                    }
                    return (h, tone, 0.45 * Step(0.05, 0.65, Cloud(u, v, 4, 4, 4, 64)));
                }
                case DungeonPicture.Ashlar:
                {
                    // V3.28.2 : plus de matière, moins de trait. Les pierres se ressemblent, une sur huit est plus sombre ; le mortier affleure ici, s'est vidé là ; la taille
                    // ne se devine que de près.
                    var c = courses!.At(u + 0.0022 * Cloud(u, v, 30, 30, 4, 71), v + 0.0022 * Cloud(u, v, 30, 30, 4, 72), meters, 0.022);
                    double n = Cloud(u, v, 9, 9, 5, 73), grain = Cloud(u, v, 58, 58, 4, 77), grit = Per(u, v, 300, 300, 79), worn = 0.013 * Math.Max(0, Cloud(u, v, 24, 24, 4, 74) - 0.05), e = c.Edge - worn;
                    double body = Step(0.0015, 0.020, e), empty = Step(-0.25, 0.45, Cloud(u, v, 8, 8, 4, 78)), joint = 1 - Step(0.002, 0.0085, e);
                    double first = Hash(c.Id, 3, 0, 75), block = (first < 0.12 ? -0.13 : 0) + 0.15 * (Hash(c.Id, 6, 0, 75) - 0.5);
                    // Lits de la pierre, à peine de travers, et petits trous de coquilles.
                    double layers = Per(u + 0.37 * first, v + 0.02 * n, 3, 74, 80) * Step(0.35, 0.8, Hash(c.Id, 7, 0, 75));
                    var hole = Cell(u, v, 64, 86);
                    double pit = Hash(hole.Id, 0, 0, 86) < 0.16 ? Step(0.30, 0.10, hole.D) * Step(-0.1, 0.4, Cloud(u, v, 7, 7, 2, 87)) : 0;
                    double way = Hash(c.Id, 5, 0, 75) < 0.5 ? 1 : -1, tool = Math.Sin((u + way * v + 0.004 * Per(u, v, 20, 20, 88)) * 2 * Math.PI * 150) * Step(0.1, 0.6, Per(u, v, 9, 9, 76));
                    double h = (0.006 + 0.009 * empty) * body + 0.007 * (Hash(c.Id, 0, 0, 75) - 0.5) * body + 0.005 * (Hash(c.Id, 1, 0, 75) - 0.5) * c.Px + 0.005 * (Hash(c.Id, 2, 0, 75) - 0.5) * c.Py
                        + 0.006 * n + 0.0024 * grain + 0.0004 * grit + 0.0002 * tool - 0.004 * pit;
                    double tone = 0.50 + block + 0.11 * n + 0.11 * grain + 0.06 * grit + 0.06 * layers + 0.012 * tool - 0.22 * pit - 0.10 * (1 - body) * empty;
                    return (h, tone, joint * (0.35 + 0.65 * empty));
                }
                case DungeonPicture.Slabs:
                {
                    var c = courses!.At(u + 0.0026 * Cloud(u, v, 22, 22, 4, 81), v + 0.0026 * Cloud(u, v, 22, 22, 4, 82), meters, 0.035);
                    double n = Cloud(u, v, 7, 7, 5, 83), grain = Cloud(u, v, 54, 54, 4, 89), grit = Per(u, v, 300, 300, 79), e = c.Edge - 0.014 * Math.Max(0, Cloud(u, v, 20, 20, 4, 90) - 0.05);
                    // V3.28.2 : deux dalles par image sont fendues, d'un bord à l'autre ou d'un coin seulement, d'un trait fin qui se perd ; ailleurs, rien que l'usure.
                    double crack = 0;
                    if (Hash(c.Id, 4, 0, 84) < 0.15)
                    {
                        double a = Hash(c.Id, 5, 0, 84) * 3.1, along = -c.Px * Math.Sin(a) + c.Py * Math.Cos(a);
                        double d = Math.Abs(c.Px * Math.Cos(a) + c.Py * Math.Sin(a) - 0.7 * (Hash(c.Id, 6, 0, 84) - 0.5) + 0.10 * Cloud(u, v, 9, 9, 5, 85 + c.Id % 7));
                        crack = Step(0.013 + 0.010 * Cloud(u, v, 16, 16, 2, 98), 0.002, d) * Step(-0.75, 0.1, along + 0.5 * Cloud(u, v, 10, 10, 2, 99));
                    }
                    double body = Step(0.001, 0.030, e), dust = Step(-0.3, 0.4, Cloud(u, v, 6, 6, 4, 91)), joint = 1 - Step(0.003, 0.012, e), first = Hash(c.Id, 3, 0, 84);
                    double scratch = Step(0.90, 1.0, 1 - Math.Abs(Cloud(u, v, 5, 31, 3, 92)) * 2.6) * Step(0.1, 0.5, Cloud(u, v, 9, 9, 2, 93));
                    double h = (0.006 + 0.010 * (1 - dust)) * body + 0.008 * (Hash(c.Id, 0, 0, 84) - 0.5) * body + 0.008 * (Hash(c.Id, 1, 0, 84) - 0.5) * c.Px + 0.008 * (Hash(c.Id, 2, 0, 84) - 0.5) * c.Py
                        + 0.006 * n + 0.0020 * grain + 0.0004 * grit - 0.006 * crack - 0.0008 * scratch;
                    double tone = 0.49 + (first < 0.10 ? -0.11 : 0) + 0.16 * (Hash(c.Id, 7, 0, 84) - 0.5) + 0.14 * n + 0.13 * grain + 0.06 * grit + 0.05 * (body - 0.5) - 0.14 * crack + 0.05 * scratch;
                    return (h, tone, Math.Max(0.45 * crack, joint * (1 - 0.6 * dust)));
                }
                case DungeonPicture.Brick:
                {
                    var c = courses!.At(u + 0.0014 * Cloud(u, v, 34, 34, 2, 91), v + 0.0014 * Cloud(u, v, 34, 34, 2, 92), meters, 0.008);
                    double n = Cloud(u, v, 20, 20, 5, 93), gone = Hash(c.Id, 4, 0, 94) < 0.05 ? 1 : 0, e = c.Edge - 0.006 * Math.Max(0, Cloud(u, v, 30, 30, 2, 95));
                    double body = Step(0.003, 0.011, e);
                    double h = (0.010 - 0.014 * gone) * body + 0.006 * (Hash(c.Id, 0, 0, 94) - 0.5) * body + 0.004 * (Hash(c.Id, 1, 0, 94) - 0.5) * c.Px + 0.004 * n;
                    return (h, 0.46 + 0.55 * (Hash(c.Id, 3, 0, 94) - 0.5) + 0.22 * n - 0.2 * gone, 1 - Step(0.003, 0.009, e));
                }
                case DungeonPicture.Setts:
                {
                    var c = courses!.At(u + 0.003 * Cloud(u, v, 20, 20, 3, 101), v + 0.003 * Cloud(u, v, 20, 20, 3, 102), meters, 0.05);
                    double n = Cloud(u, v, 14, 14, 5, 103), body = Step(0.0, 0.055, c.Edge), dome = Math.Sqrt(Math.Max(0, body));
                    double h = 0.022 * dome + 0.012 * (Hash(c.Id, 0, 0, 104) - 0.5) * body + 0.006 * n;
                    return (h, 0.44 + 0.42 * (Hash(c.Id, 3, 0, 104) - 0.5) + 0.26 * n + 0.12 * (body - 0.5), 1 - Step(0.003, 0.018, c.Edge));
                }
                case DungeonPicture.Basalt:
                {
                    double n = Cloud(u, v, 5, 5, 6, 111), fine = Cloud(u, v, 38, 38, 3, 112);
                    var c = Cell(u + 0.03 * Cloud(u, v, 6, 6, 3, 113), v + 0.03 * Cloud(u, v, 6, 6, 3, 114), 4, 115);
                    var p = Cell(u, v, 44, 117);
                    double crack = Math.Exp(-c.Edge / 0.018), hole = Hash(p.Id, 0, 0, 117) < 0.26 ? Step(0.36, 0.08, p.D) : 0;
                    return (0.030 * n + 0.006 * fine - 0.010 * crack - 0.004 * hole, 0.50 + 0.30 * n + 0.16 * fine - 0.14 * hole - 0.2 * crack, Math.Max(crack, 0.35 * Step(0.2, 0.6, Per(u, v, 7, 7, 118))));
                }
                case DungeonPicture.WornLimestone:
                {
                    double wu = u + 0.028 * Cloud(u, v, 6, 6, 4, 121), wv = v + 0.022 * Cloud(u, v, 6, 6, 4, 122), n = Cloud(u, v, 4, 5, 6, 123), pits = 0, where = Step(-0.25, 0.45, Cloud(u, v, 4, 5, 2, 126));
                    foreach ((int cells, double part, double force, int salt) in new[] { (7, 0.42, 1.0, 124), (15, 0.48, 0.6, 128), (33, 0.55, 0.34, 132) })
                    {
                        var c = Cell(wu, wv, cells, salt);
                        double r = 0.12 + 0.44 * Hash(c.Id, 1, 0, salt) * Hash(c.Id, 2, 0, salt) + 0.06, wide = 0.55 + 0.45 * Hash(c.Id, 3, 0, salt), d = Math.Sqrt(c.Dx * c.Dx + c.Dy * c.Dy / (wide * wide));
                        if (Hash(c.Id, 0, 0, salt) < part * (0.25 + where) && d < r) pits = Math.Max(pits, force * Step(0, 0.9, 1 - d / r));
                    }
                    double layers = Per(wu, wv, 3, 19, 136) + 0.7 * Per(wu, wv, 5, 43, 137) + 0.4 * Per(wu, wv, 9, 91, 138);
                    var s = Cell(u, v, 34, 139);
                    double shell = Hash(s.Id, 0, 0, 139) < 0.05 && s.D < 0.22 ? Step(0.22, 0.10, s.D) : 0;
                    return (0.036 * n + 0.012 * layers - 0.050 * pits + 0.006 * shell, 0.52 + 0.30 * n + 0.13 * layers - 0.26 * pits, 0.8 * shell);
                }
                case DungeonPicture.Sand:
                {
                    double n = Cloud(u, v, 5, 5, 5, 141), force = Step(-0.35, 0.35, Cloud(u, v, 3, 3, 2, 142)), t = v * 21 + 1.5 * Cloud(u, v, 3, 5, 3, 143), f = t - Math.Floor(t);
                    double wave = f < 0.68 ? Ease(f / 0.68) : 1 - Ease((f - 0.68) / 0.32), grain = Per(u, v, 210, 210, 146);
                    double h = 0.013 * wave * force + 0.016 * n + 0.0012 * grain, tone = 0.40 + 0.24 * wave * force + 0.22 * n + 0.07 * grain, mark = 0;
                    var s = Cell(u, v, 30, 147);
                    double r = 0.10 + 0.16 * Hash(s.Id, 1, 0, 147);
                    if (Hash(s.Id, 0, 0, 147) < 0.08 && s.D < r)
                    {
                        h += 0.008 * Math.Sqrt(1 - s.D * s.D / (r * r));
                        if (Hash(s.Id, 2, 0, 147) < 0.4) mark = 0.7;
                        else tone = 0.25 + 0.3 * Hash(s.Id, 3, 0, 147);
                    }
                    return (h, tone, mark);
                }
                default:
                {
                    // V3.28.2 : un fil serré (fibres de 3 mm à 2 cm), des cernes étroits qui contournent les nœuds, des fentes de séchage longues et fines.
                    double wv = v + 0.010 * Cloud(u, v, 2, 4, 3, 151), knot = 0;
                    var k = Cell(u, v, 3, 161);
                    if (Hash(k.Id, 0, 0, 161) < 0.45)
                    {
                        double d = Math.Sqrt(k.Dx * k.Dx * 0.55 + k.Dy * k.Dy * 5);
                        knot = Step(0.13, 0.05, d);
                        wv += 0.020 * Math.Sign(k.Dy) * Math.Exp(-d * d / 0.05);
                    }
                    double fibre = Cloud(u, wv, 4, 60, 4, 152), hair = Per(u, wv, 14, 420, 155), turn = wv * 34 + 0.8 * Cloud(u, v, 1, 3, 3, 156), ring = turn - Math.Floor(turn), late = Step(0.45, 0.95, ring) * Step(1.0, 0.95, ring);
                    double wear = Cloud(u, v, 5, 9, 4, 157), split = Step(0.955, 1.0, 1 - Math.Abs(Per(u, wv, 2, 17, 158))) * Step(0.05, 0.4, Per(u, v, 3, 7, 159));
                    return (0.0022 * fibre + 0.0005 * hair + 0.0009 * late - 0.006 * split + 0.002 * knot, 0.52 + 0.24 * fibre + 0.07 * hair - 0.14 * late + 0.13 * wear - 0.30 * split - 0.26 * knot, Math.Max(split, 0.35 * knot));
                }
            }
        }
    }
}
