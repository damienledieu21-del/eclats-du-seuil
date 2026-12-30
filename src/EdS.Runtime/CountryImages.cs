using System;
using System.Threading.Tasks;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.2 : l'image des feuillages de la campagne (« EdS/Campagne »), calculée au lancement sur un fil de calcul, comme celles du sol (<see cref="GroundImages"/>) :
    /// rien à importer, rien de téléchargé, toujours la même. Seize rameaux (<see cref="Tiles"/> × <see cref="Tiles"/>) : rouge, la clarté de la feuille (0,5 : la moyenne) ;
    /// vert, sa teinte (0,5 : celle de l'essence ; plus haut, plus jaune) ; bleu, l'épaisseur (ce que le soleil traverse) ; alpha, la découpe. Les petites images
    /// gardent la part couverte de la grande : au loin, un arbre ne maigrit pas.
    /// </summary>
    public static class CountryImages
    {
        /// <summary>Côté (points) de l'image, rameaux par côté, réductions gardées (au-delà, les rameaux voisins se mêleraient).</summary>
        public const int Side = 1024, Tiles = 4, Levels = 6;

        /// <summary>Découpe : une feuille là où l'alpha passe ce seuil.</summary>
        public const double Cutoff = 0.5;

        /// <summary>Les rameaux, par rang dans l'image.</summary>
        public const int Broad = 0, Rounded = 1, Small = 2, Strands = 3, Spray = 4, Tuft = 5, Stems = 6, Reeds = 7, FarBroad = 8, FarNeedles = 9, FarTwigs = 10, FarSmall = 11,
            Twigs = 12, Thicket = 13, BareStrands = 14, Snag = 15;

        private const int Tile = Side / Tiles, Over = 2, Size = Tile * Over;

        /// <summary>Les réductions de l'image, de la plus grande (<see cref="Side"/>) à la plus petite : quatre octets par point, rang par rang vers le haut.</summary>
        public static byte[][] Leaves()
        {
            var levels = new byte[Levels][];
            for (int l = 0; l < Levels; l++) levels[l] = new byte[(Side >> l) * (Side >> l) * 4];
            Parallel.For(0, Tiles * Tiles, t =>
            {
                var brush = new Brush(t);
                Draw(brush, t);
                Reduce(brush, t, levels);
            });
            return levels;
        }

        private static void Draw(Brush b, int tile)
        {
            switch (tile)
            {
                case Broad: Cluster(b, 230, 54, 0.48, 0.44, 0.41, true); break;
                case Rounded: Cluster(b, 230, 46, 0.70, 0.45, 0.39, true); break;
                case Small: Cluster(b, 420, 36, 0.56, 0.45, 0.42, true); break;
                case FarBroad: Cluster(b, 560, 38, 0.60, 0.47, 0.46, false); break;
                case FarSmall: Cluster(b, 700, 32, 0.58, 0.48, 0.47, false); break;
                case Strands: Hanging(b, true); break;
                case BareStrands: Hanging(b, false); break;
                case Spray: Needles(b); break;
                case FarNeedles: Conifer(b); break;
                case Tuft: Pine(b); break;
                case Stems: Sprigs(b, 120, 0.96, 0.66); break;
                case Reeds: Blades(b); break;
                case Twigs: Branch(b, 0.5, 0.0, Math.PI / 2, 0.42, 5.0, 5, 0.62); break;
                case Thicket:
                    for (int k = 0; k < 5; k++) Branch(b, 0.2 + 0.15 * k, 0.0, Math.PI / 2 + (b.Next() - 0.5) * 0.7, 0.34, 4.0, 5, 0.8);
                    break;
                case FarTwigs:
                    for (int k = 0; k < 6; k++) Branch(b, 0.5 + 0.1 * (b.Next() - 0.5), 0.05, Math.PI * (0.2 + 0.12 * k), 0.36, 6.0, 5, 0.85);
                    break;
                default: Branch(b, 0.5, 0.0, Math.PI / 2, 0.46, 11.0, 4, 0.72); break;
            }
        }

        /// <summary>Un bouquet de feuilles : les plus profondes d'abord, sombres ; les dernières, au bout, claires.</summary>
        private static void Cluster(Brush b, int leaves, double length, double plump, double wide, double tall, bool stem)
        {
            if (stem)
                for (int k = 0; k < 7; k++)
                {
                    double a = Math.PI * (0.18 + 0.64 * k / 6);
                    b.Stroke(0.5, 0.02, 0.5 + Math.Cos(a) * wide * 0.7, 0.42 + Math.Sin(a) * tall * 0.6, 4.5, 1.5, 0.30, 0.9);
                }
            for (int k = 0; k < leaves; k++)
            {
                double depth = (k + 1.0) / leaves, a = b.Next() * Math.PI * 2, r = Math.Sqrt(b.Next());
                // Un contour bosselé, jamais un disque.
                double rim = 0.80 + 0.20 * Math.Sin(a * 3 + 1.1) * Math.Sin(a * 5 + 0.4) + 0.10 * b.Next();
                double x = 0.5 + Math.Cos(a) * r * wide * rim, y = 0.5 + Math.Sin(a) * r * tall * rim;
                double angle = Math.Atan2(y - 0.18, x - 0.5) + (b.Next() - 0.5) * 1.7;
                double size = length * (0.75 + 0.5 * b.Next());
                bool back = b.Next() < 0.13;   // un revers, plus pâle
                b.Leaf(x, y, angle, size, size * plump, 0.17 + 0.46 * depth + 0.20 * (b.Next() - 0.5) + (back ? 0.10 : 0), 0.38 + 0.26 * b.Next() + (back ? 0.12 : 0), 0.5 + 0.4 * depth);
            }
        }

        private static void Hanging(Brush b, bool leafy)
        {
            for (int k = 0; k < 9; k++)
            {
                double x = 0.10 + 0.80 * (k + 0.5) / 9 + 0.03 * (b.Next() - 0.5), end = 0.02 + 0.20 * b.Next(), bend = 0.05 * (b.Next() - 0.5), px = x, py = 0.99;
                for (int s = 1; s <= 24; s++)
                {
                    double t = s / 24.0, nx = x + bend * Math.Sin(t * 3), ny = 0.99 + (end - 0.99) * t;
                    b.Stroke(px, py, nx, ny, 3.0, 2.4, leafy ? 0.42 : 0.55, 0.75);
                    if (leafy && s > 1)
                        for (int side = -1; side <= 1; side += 2)
                            b.Leaf(nx + side * 0.004, ny, -Math.PI / 2 + side * (0.35 + 0.4 * b.Next()), 38 * (1 - 0.35 * t), 8.5, 0.36 + 0.26 * b.Next(), 0.40 + 0.25 * b.Next(), 0.75);
                    px = nx;
                    py = ny;
                }
            }
        }

        private static void Needles(Brush b)
        {
            // Une branche d'épicéa : un axe, des ramilles serrées en arête, les aiguilles en brosse, plus claires au bout.
            for (int k = 0; k < 24; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    double y = 0.02 + 0.90 * (k + 0.6 * b.Next()) / 24, reach = (0.47 - 0.40 * y * y) * (0.80 + 0.28 * b.Next()), a = 0.55 + 0.30 * b.Next();
                    double ex = 0.5 + side * reach * Math.Cos(a - 0.3), ey = Math.Min(0.985, y + reach * Math.Sin(a) * 0.8), shade = 0.26 + 0.22 * b.Next();
                    b.Stroke(0.5, y, ex, ey, 11, 5, shade, 0.42);
                    for (int n = 0; n < 15; n++)
                    {
                        double t = n / 14.0, x = 0.5 + (ex - 0.5) * t, z = y + (ey - y) * t;
                        for (int up = -1; up <= 1; up += 2)
                            b.Stroke(x, z, x + side * (0.018 + 0.010 * t), z + up * 0.030, 4.6, 2.4, shade + 0.10 + 0.32 * t * b.Next(), 0.38 + 0.24 * b.Next());
                    }
                }
            b.Stroke(0.5, 0.0, 0.5, 0.95, 7, 3, 0.24, 0.9);
        }

        /// <summary>Un épicéa entier, vu de loin : des étages de branches qui retombent, plus larges au pied.</summary>
        private static void Conifer(Brush b)
        {
            b.Stroke(0.5, 0.0, 0.5, 0.9, 9, 3, 0.20, 0.9);
            for (int k = 0; k < 19; k++)
            {
                double v = k / 18.0, y = 0.10 + 0.84 * v, reach = (0.45 * Math.Pow(1 - v, 0.85) + 0.025) * (0.82 + 0.30 * b.Next());
                for (int n = 0; n < 34; n++)
                {
                    double t = b.Next() * 2 - 1, x = 0.5 + t * reach, z = y - Math.Abs(t) * reach * (0.34 + 0.12 * b.Next()) + 0.02 * b.Next();
                    b.Leaf(x, z, -Math.PI / 2 + t * 0.9 + (b.Next() - 0.5) * 0.7, 34 + 16 * (1 - v), 11, 0.18 + 0.30 * v + 0.24 * b.Next() + 0.10 * Math.Abs(t), 0.36 + 0.24 * b.Next(), 0.3);
                }
            }
        }

        private static void Pine(Brush b)
        {
            for (int k = 0; k < 24; k++)
            {
                double a = Math.PI * (0.02 + 0.96 * b.Next()), r = 0.10 + 0.30 * b.Next(), x = 0.5 + Math.Cos(a) * r * 1.1, y = 0.34 + Math.Sin(a) * r * 1.4 - 0.10 * b.Next(), shade = 0.12 + 0.24 * k / 23;
                b.Stroke(0.5, 0.04, x, y, 5, 3, 0.30, 0.95);
                for (int n = 0; n < 52; n++)
                {
                    double q = b.Next() * Math.PI * 2, l = 0.060 + 0.050 * b.Next();
                    b.Stroke(x, y, x + Math.Cos(q) * l, y + Math.Sin(q) * l * 0.85 + 0.02, 4.4, 2.2, shade + 0.34 * (n / 52.0), 0.38 + 0.24 * b.Next());
                }
            }
        }

        private static void Sprigs(Brush b, int count, double tall, double spread)
        {
            for (int k = 0; k < count; k++)
            {
                double a = Math.PI / 2 + (b.Next() - 0.5) * 1.5, l = tall * (0.30 + 0.70 * b.Next() * b.Next()), x = 0.5 + (b.Next() - 0.5) * spread, ex = x + Math.Cos(a) * l * 0.5, ey = Math.Min(0.97, Math.Sin(a) * l);
                b.Stroke(x, 0.0, ex, ey, 3.2, 2.2, 0.36 + 0.2 * b.Next(), 0.35);
                // Les fleurs et les petites feuilles, au bout des brins : la teinte haute porte la floraison.
                for (int n = 0; n < 11; n++)
                {
                    double t = 0.08 + 0.92 * n / 10.0;
                    b.Leaf(x + (ex - x) * t, ey * t, a + (b.Next() - 0.5) * 2.4, 22 - 6 * t, 11 - 2.5 * t, 0.30 + 0.4 * b.Next(), 0.20 + 0.72 * t * (0.6 + 0.4 * b.Next()), 0.6);
                }
            }
        }

        private static void Blades(Brush b)
        {
            for (int k = 0; k < 44; k++)
            {
                double x = 0.12 + 0.76 * b.Next(), h = 0.55 + 0.42 * b.Next(), bend = (b.Next() - 0.5) * 0.30, px = x, py = 0, shade = 0.32 + 0.34 * b.Next(), hue = 0.35 + 0.3 * b.Next();
                for (int s = 1; s <= 8; s++)
                {
                    double t = s / 8.0, nx = x + bend * t * t, ny = h * t;
                    b.Stroke(px, py, nx, ny, 6.5 * (1 - 0.75 * t) + 1.2, 6.5 * (1 - 0.75 * t) + 0.8, shade, hue);
                    px = nx;
                    py = ny;
                }
                if (k % 5 == 0) b.Stroke(px, py - 0.10, px, Math.Min(0.99, py + 0.01), 9, 8, 0.26, 0.95);   // un épi
            }
        }

        private static void Branch(Brush b, double x, double y, double angle, double length, double width, int left, double spread)
        {
            double ex = x + Math.Cos(angle) * length, ey = y + Math.Sin(angle) * length;
            b.Stroke(x, y, ex, ey, width, width * 0.6, 0.42 + 0.2 * b.Next(), 0.5);
            if (left == 0) return;
            int forks = 2 + (b.Next() < 0.6 ? 1 : 0);
            for (int k = 0; k < forks; k++)
            {
                double t = 0.35 + 0.65 * (k + b.Next()) / forks;
                Branch(b, x + (ex - x) * t, y + (ey - y) * t, angle + (b.Next() - 0.5) * 2 * spread, length * (0.55 + 0.2 * b.Next()), Math.Max(2.2, width * 0.58), left - 1, spread);
            }
        }

        /// <summary>Une vignette au double de sa taille : clarté, teinte, épaisseur, découpe.</summary>
        private sealed class Brush
        {
            public readonly float[] Light = new float[Size * Size], Hue = new float[Size * Size], Thin = new float[Size * Size], Cover = new float[Size * Size];
            private uint _state;

            public Brush(int seed) => _state = Countryside.Hash(seed, 7, 9001) | 1u;

            public double Next()
            {
                unchecked
                {
                    _state ^= _state << 13;
                    _state ^= _state >> 17;
                    _state ^= _state << 5;
                    return (_state >> 8) / 16777216.0;
                }
            }

            private void Put(int x, int y, double light, double hue, double thin)
            {
                // Une marge vide autour de chaque rameau : le voisin ne déborde pas dans les petites images.
                if (x < 4 || y < 1 || x >= Size - 4 || y >= Size - 4) return;
                int at = y * Size + x;
                Light[at] = (float)Math.Max(0.02, Math.Min(0.98, light));
                Hue[at] = (float)Math.Max(0.02, Math.Min(0.98, hue));
                Thin[at] = (float)thin;
                Cover[at] = 1;
            }

            /// <summary>Une feuille en amande, son pied en (x, y) (parts de la vignette), longue et large en points de la grande vignette ; une moitié plus claire, la nervure sombre.</summary>
            public void Leaf(double x, double y, double angle, double length, double width, double light, double hue, double thin)
            {
                double c = Math.Cos(angle), s = Math.Sin(angle), px = x * Size, py = y * Size;
                double mx = px + c * length / 2, my = py + s * length / 2, reach = length * 0.55 + width * 0.5 + 1;
                double tilt = Next() < 0.5 ? 0.075 : -0.075;
                for (int j = (int)(my - reach); j <= (int)(my + reach); j++)
                    for (int i = (int)(mx - reach); i <= (int)(mx + reach); i++)
                    {
                        double dx = i + 0.5 - px, dy = j + 0.5 - py, t = (dx * c + dy * s) / length, q = (dy * c - dx * s) / (width * 0.5);
                        if (t < 0 || t > 1) continue;
                        double w = Math.Pow(Math.Sin(Math.PI * Math.Pow(t, 0.75)), 0.8);
                        if (Math.Abs(q) > w) continue;
                        double vein = Math.Abs(q) < 0.10 ? -0.05 : 0;
                        Put(i, j, light + (q > 0 ? tilt : -tilt) + vein + 0.05 * (t - 0.5), hue, thin);
                    }
            }

            public void Stroke(double x0, double y0, double x1, double y1, double w0, double w1, double light, double hue)
            {
                double ax = x0 * Size, ay = y0 * Size, dx = x1 * Size - ax, dy = y1 * Size - ay, l = dx * dx + dy * dy, m = Math.Max(w0, w1) / 2 + 1;
                for (int j = (int)(Math.Min(ay, ay + dy) - m); j <= (int)(Math.Max(ay, ay + dy) + m); j++)
                    for (int i = (int)(Math.Min(ax, ax + dx) - m); i <= (int)(Math.Max(ax, ax + dx) + m); i++)
                    {
                        double ex = i + 0.5 - ax, ey = j + 0.5 - ay, t = l <= 0 ? 0 : Math.Max(0, Math.Min(1, (ex * dx + ey * dy) / l));
                        ex -= dx * t;
                        ey -= dy * t;
                        double w = (w0 + (w1 - w0) * t) / 2, d = Math.Sqrt(ex * ex + ey * ey);
                        if (d <= w) Put(i, j, light * (1.1 - 0.35 * d / Math.Max(0.5, w)), hue, 0.1);
                    }
            }
        }

        /// <summary>
        /// Les réductions d'une vignette : la couleur des feuilles seules (jamais celle du vide) et une découpe dont la part couverte reste celle de la grande image.
        /// </summary>
        private static void Reduce(Brush b, int tile, byte[][] levels)
        {
            double covered = 0;
            foreach (float a in b.Cover) covered += a;
            covered /= Size * Size;
            double ml = 0, mh = 0, mt = 0;
            for (int i = 0; i < Size * Size; i++)
                if (b.Cover[i] > 0)
                {
                    ml += b.Light[i];
                    mh += b.Hue[i];
                    mt += b.Thin[i];
                }
            double all = Math.Max(1, covered * Size * Size);
            ml /= all;
            mh /= all;
            mt /= all;
            for (int l = 0; l < Levels; l++)
            {
                int n = Tile >> l, step = Size / n, side = Side >> l, ox = tile % Tiles * n, oy = tile / Tiles * n;
                var cover = new double[n * n];
                var color = new double[n * n * 3];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        double a = 0, r = 0, g = 0, t = 0;
                        for (int j = 0; j < step; j++)
                            for (int i = 0; i < step; i++)
                            {
                                int at = (y * step + j) * Size + x * step + i;
                                float c = b.Cover[at];
                                a += c;
                                r += c * b.Light[at];
                                g += c * b.Hue[at];
                                t += c * b.Thin[at];
                            }
                        int k = y * n + x;
                        cover[k] = a / (step * step);
                        color[k * 3] = a > 0 ? r / a : ml;
                        color[k * 3 + 1] = a > 0 ? g / a : mh;
                        color[k * 3 + 2] = a > 0 ? t / a : mt;
                    }
                // Le seuil qui garde la part couverte devient l'alpha 0,5.
                var sorted = (double[])cover.Clone();
                Array.Sort(sorted);
                double cut = Math.Max(1.0 / 512, Math.Min(0.98, sorted[Math.Max(0, Math.Min(n * n - 1, (int)((1 - covered) * n * n)))]));
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int k = y * n + x, at = ((oy + y) * side + ox + x) * 4;
                        double a = cover[k] >= cut ? 0.5 + 0.5 * (cover[k] - cut) / Math.Max(1e-6, 1 - cut) : 0.5 * cover[k] / cut;
                        levels[l][at] = Byte(color[k * 3]);
                        levels[l][at + 1] = Byte(color[k * 3 + 1]);
                        levels[l][at + 2] = Byte(color[k * 3 + 2]);
                        levels[l][at + 3] = Byte(cover[k] >= cut ? Math.Max(a, 0.505) : Math.Min(a, 0.495));
                    }
            }
        }

        private static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255)));
    }
}
