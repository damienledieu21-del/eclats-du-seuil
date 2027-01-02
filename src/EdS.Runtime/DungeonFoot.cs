using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.1 : le pied des murs d'un dessous tel que l'enveloppe (<see cref="DungeonShell"/>) les dessine vraiment : la roche recule derrière le bord de l'aire,
    /// avec ses gravats, ses poteaux et ses pilastres. Des rayons lancés sur ses triangles disent de combien, et où est le sol : un détail se pose contre le
    /// mur qu'on voit, pas devant lui. Calculé une fois, sur un fil de calcul.
    /// </summary>
    public sealed class DungeonFoot
    {
        /// <summary>Jusqu'où (m) on cherche le mur derrière le bord de l'aire.</summary>
        public const double Farthest = 3.0;

        private const double Cell = 1, Top = 2.2, Before = 0.3;
        private static readonly double[] Heights = { 0.08, 0.2, 0.35, 0.55, 0.8, 1.1, 1.5, 1.9 };

        private readonly List<double> _t = new List<double>();
        private readonly Dictionary<(int, int), List<int>> _bins = new Dictionary<(int, int), List<int>>();

        public DungeonFoot(DungeonShell shell)
        {
            if (shell == null) throw new ArgumentNullException(nameof(shell));
            foreach (ShellPiece piece in shell.Pieces)
            {
                float[] p = piece.Positions;
                for (int i = 0; i < piece.Triangles.Length; i += 3)
                {
                    int a = piece.Triangles[i] * 3, b = piece.Triangles[i + 1] * 3, c = piece.Triangles[i + 2] * 3;
                    if (Math.Min(p[a + 1], Math.Min(p[b + 1], p[c + 1])) > Top) continue;
                    int at = _t.Count;
                    foreach (int v in new[] { a, b, c })
                        for (int k = 0; k < 3; k++) _t.Add(p[v + k]);
                    int x0 = Bin(Math.Min(p[a], Math.Min(p[b], p[c]))), x1 = Bin(Math.Max(p[a], Math.Max(p[b], p[c])));
                    int z0 = Bin(Math.Min(p[a + 2], Math.Min(p[b + 2], p[c + 2]))), z1 = Bin(Math.Max(p[a + 2], Math.Max(p[b + 2], p[c + 2])));
                    for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                        {
                            if (!_bins.TryGetValue((x, z), out List<int>? bin)) _bins[(x, z)] = bin = new List<int>();
                            bin.Add(at);
                        }
                }
            }
        }

        private static int Bin(double v) => (int)Math.Floor(v / Cell);

        /// <summary>
        /// Ce que le mur recule (m) derrière le point (<paramref name="x"/>, <paramref name="z"/>) du bord, sur ±<paramref name="half"/> m de large, entre
        /// <paramref name="low"/> et <paramref name="high"/> m de haut : le moins et le plus. (<paramref name="nx"/>, <paramref name="nz"/>) : vers l'aire, le long d'un axe.
        /// </summary>
        public (double Least, double Most) Behind(double x, double z, double nx, double nz, double half, double low, double high)
        {
            double least = Farthest, most = -Before;
            for (int i = -2; i <= 2; i++)
            {
                double ox = x + nx * Before + Math.Abs(nz) * half * i / 2, oz = z + nz * Before + Math.Abs(nx) * half * i / 2;
                foreach (double y in Heights)
                {
                    if (y < low || y > high) continue;
                    double d = Cast(ox, y, oz, -nx, 0, -nz, Farthest + Before) - Before;
                    least = Math.Min(least, d);
                    most = Math.Max(most, d);
                }
            }
            return (least, Math.Max(least, most));
        }

        /// <summary>Hauteur (m) de ce qu'on voit en premier d'en haut, sous un mètre : le sol, ou la pierre posée dessus ; NaN sans rien.</summary>
        public double Floor(double x, double z)
        {
            double d = Cast(x, 1, z, 0, -1, 0, 3);
            return d >= 3 ? double.NaN : 1 - d;
        }

        private double Cast(double ox, double oy, double oz, double dx, double dy, double dz, double most)
        {
            double best = most;
            int x0 = Bin(Math.Min(ox, ox + dx * most)), x1 = Bin(Math.Max(ox, ox + dx * most)), z0 = Bin(Math.Min(oz, oz + dz * most)), z1 = Bin(Math.Max(oz, oz + dz * most));
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    if (_bins.TryGetValue((x, z), out List<int>? bin))
                        foreach (int t in bin) best = Math.Min(best, Hit(t, ox, oy, oz, dx, dy, dz, best));
            return best;
        }

        private double Hit(int t, double ox, double oy, double oz, double dx, double dy, double dz, double most)
        {
            double ax = _t[t], ay = _t[t + 1], az = _t[t + 2], ux = _t[t + 3] - ax, uy = _t[t + 4] - ay, uz = _t[t + 5] - az, vx = _t[t + 6] - ax, vy = _t[t + 7] - ay, vz = _t[t + 8] - az;
            double px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz;
            if (Math.Abs(det) < 1e-12) return most;
            double sx = ox - ax, sy = oy - ay, sz = oz - az, u = (sx * px + sy * py + sz * pz) / det;
            if (u < 0 || u > 1) return most;
            double qx = sy * uz - sz * uy, qy = sz * ux - sx * uz, qz = sx * uy - sy * ux, v = (dx * qx + dy * qy + dz * qz) / det;
            if (v < 0 || u + v > 1) return most;
            double d = (vx * qx + vy * qy + vz * qz) / det;
            return d >= 0 && d < most ? d : most;
        }
    }
}
