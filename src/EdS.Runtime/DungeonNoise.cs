using System;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : bruits des dessous, calculés (aucun hasard) : la même place donne toujours le même nombre.</summary>
    internal static class DungeonNoise
    {
        internal static double Hash(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u + (uint)salt * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                h *= 2654435769u;
                h ^= h >> 15;
                return h / 4294967296.0;
            }
        }

        /// <summary>Bruit lisse de −1 à 1, une bosse par unité.</summary>
        internal static double Value(double x, double y, double z, int salt)
        {
            int ix = Floor(x), iy = Floor(y), iz = Floor(z);
            double fx = Ease(x - ix), fy = Ease(y - iy), fz = Ease(z - iz);
            double a = Mix(Mix(Hash(ix, iy, iz, salt), Hash(ix + 1, iy, iz, salt), fx), Mix(Hash(ix, iy + 1, iz, salt), Hash(ix + 1, iy + 1, iz, salt), fx), fy);
            double b = Mix(Mix(Hash(ix, iy, iz + 1, salt), Hash(ix + 1, iy, iz + 1, salt), fx), Mix(Hash(ix, iy + 1, iz + 1, salt), Hash(ix + 1, iy + 1, iz + 1, salt), fx), fy);
            return Mix(a, b, fz) * 2 - 1;
        }

        internal static double Value(double x, double z, int salt)
        {
            int ix = Floor(x), iz = Floor(z);
            double fx = Ease(x - ix), fz = Ease(z - iz);
            return Mix(Mix(Hash(ix, iz, 0, salt), Hash(ix + 1, iz, 0, salt), fx), Mix(Hash(ix, iz + 1, 0, salt), Hash(ix + 1, iz + 1, 0, salt), fx), fz) * 2 - 1;
        }

        /// <summary>Somme d'octaves (−1 à 1 environ).</summary>
        internal static double Cloud(double x, double z, int octaves, int salt)
        {
            double sum = 0, force = 0.6;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(x, z, salt + o) * force;
                x = x * 2.03 + 11.7;
                z = z * 2.03 - 5.3;
                force *= 0.5;
            }
            return sum;
        }

        /// <summary>Roche en facettes : chaque éclat de roche (une cellule) a son plan ; −1 à 1 environ.</summary>
        internal static double Facets(double x, double y, double z, int salt)
        {
            int ix = Floor(x), iy = Floor(y), iz = Floor(z);
            double d1 = 9, d2 = 9, h1 = 0, h2 = 0;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        int cx = ix + i, cy = iy + j, cz = iz + k;
                        double px = x - cx - Hash(cx, cy, cz, salt), py = y - cy - Hash(cx, cy, cz, salt + 1), pz = z - cz - Hash(cx, cy, cz, salt + 2);
                        double d = px * px + py * py + pz * pz;
                        if (d >= d2) continue;
                        double h = (Hash(cx, cy, cz, salt + 3) - 0.5) + (Hash(cx, cy, cz, salt + 4) - 0.5) * px * 1.6 + (Hash(cx, cy, cz, salt + 5) - 0.5) * py * 1.6
                            + (Hash(cx, cy, cz, salt + 6) - 0.5) * pz * 1.6;
                        if (d < d1)
                        {
                            d2 = d1;
                            h2 = h1;
                            d1 = d;
                            h1 = h;
                        }
                        else
                        {
                            d2 = d;
                            h2 = h;
                        }
                    }
            double t = Math.Min(1, (Math.Sqrt(d2) - Math.Sqrt(d1)) * 6);   // arête adoucie sur quelques centimètres
            return Mix((h1 + h2) / 2, h1, t);
        }

        internal static int Floor(double v)
        {
            int i = (int)v;
            return v < i ? i - 1 : i;
        }

        internal static double Ease(double t) => t * t * (3 - 2 * t);
        internal static double Mix(double a, double b, double t) => a + (b - a) * t;
        internal static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        internal static double Step(double from, double to, double v)
        {
            double t = Clamp01((v - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Le plus grand des deux, l'angle adouci sur <paramref name="k"/> m.</summary>
        internal static double Max(double a, double b, double k)
        {
            double h = Clamp01(0.5 + 0.5 * (a - b) / k);
            return Mix(b, a, h) + k * h * (1 - h);
        }
    }

    /// <summary>V3.28.0 : une suite de nombres de 0 à 1 qui ne dépend que de sa graine.</summary>
    internal struct DungeonDice
    {
        private uint _state;
        internal DungeonDice(int seed) => _state = unchecked((uint)seed * 2654435769u + 12345u);
        internal double Next()
        {
            unchecked
            {
                _state = _state * 1664525u + 1013904223u;
                uint h = _state;
                h = (h ^ (h >> 16)) * 2246822519u;
                h ^= h >> 13;
                return h / 4294967296.0;
            }
        }
        internal double Between(double a, double b) => a + (b - a) * Next();
    }
}
