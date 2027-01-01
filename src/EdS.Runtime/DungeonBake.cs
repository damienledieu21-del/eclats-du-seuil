using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : la lumière cuite dans les sommets : chaque lampe (portée, couleur, visibilité par rayons sur le plan), un rebond approché (la lumière reçue
    /// par le sol, étalée de proche en proche sans traverser les murs), et l'ombre de contact (la place libre devant le point). Aucune lumière temps réel.
    /// </summary>
    internal sealed class DungeonBake
    {
        private readonly DungeonPlan _plan;
        private readonly DungeonForm _form;
        private readonly DungeonStyle _style;
        private readonly (DungeonLamp Lamp, double R, double G, double B)[] _lamps;
        private readonly int _nx, _nz;
        private readonly double _x0, _z0;
        private readonly double[,] _bounce;   // case, canal (R, G, B, jour)

        internal DungeonBake(DungeonPlan plan, DungeonForm form, IReadOnlyList<DungeonLamp> lamps, DungeonStyle style)
        {
            _plan = plan;
            _form = form;
            _style = style;
            // La lueur d'un passage de marée s'éteint avec l'eau qui se retire : elle reste une lumière du jeu, jamais cuite (relecture indépendante de la PR #448).
            List<DungeonLamp> still = lamps.Where(l => !l.Tide).ToList();
            _lamps = new (DungeonLamp, double, double, double)[still.Count];
            for (int i = 0; i < still.Count; i++)
            {
                DungeonLamp l = still[i];
                bool day = l.Kind == DungeonLampKind.Day;
                _lamps[i] = (l, day ? 1 : LinearColor.ToLinear(l.Color.R), day ? 1 : LinearColor.ToLinear(l.Color.G), day ? 1 : LinearColor.ToLinear(l.Color.B));
            }
            _x0 = plan.X0 - DungeonForm.Reach;
            _z0 = plan.Z0 - DungeonForm.Reach;
            _nx = (int)Math.Ceiling(plan.X1 - plan.X0 + 2 * DungeonForm.Reach) + 1;
            _nz = (int)Math.Ceiling(plan.Z1 - plan.Z0 + 2 * DungeonForm.Reach) + 1;
            _bounce = Bounce();
        }

        private double[,] Bounce()
        {
            int n = _nx * _nz;
            var free = new bool[n];
            var got = new double[n, 4];
            Parallel.For(0, n, c =>
            {
                double x = _x0 + c % _nx, z = _z0 + c / _nx;
                free[c] = _form.Wall(x, z) < 0.2;
                if (!free[c]) return;
                for (int l = 0; l < _lamps.Length; l++)
                {
                    (DungeonLamp lamp, double r, double g, double b) = _lamps[l];
                    double e = Fall(lamp, x, 0.05, z, out _, out _, out _, out double up) * Clamp01(0.35 + 0.65 * up) * See(lamp, x, z);
                    if (e <= 0) continue;
                    if (lamp.Kind == DungeonLampKind.Day) got[c, 3] += e;
                    else
                    {
                        got[c, 0] += e * r;
                        got[c, 1] += e * g;
                        got[c, 2] += e * b;
                    }
                }
            });
            // Étalée : chaque case rend une part de ce que ses voisines libres ont.
            double[,] now = got;
            for (int pass = 0; pass < 26; pass++)
            {
                var next = new double[n, 4];
                double[,] read = now;
                Parallel.For(0, n, c =>
                {
                    if (!free[c]) return;
                    int i = c % _nx, k = c / _nx;
                    for (int q = 0; q < 4; q++)
                    {
                        double sum = 0;
                        int around = 0;
                        if (i > 0 && free[c - 1]) { sum += read[c - 1, q]; around++; }
                        if (i + 1 < _nx && free[c + 1]) { sum += read[c + 1, q]; around++; }
                        if (k > 0 && free[c - _nx]) { sum += read[c - _nx, q]; around++; }
                        if (k + 1 < _nz && free[c + _nx]) { sum += read[c + _nx, q]; around++; }
                        double here = read[c, q];
                        next[c, q] = 0.965 * (0.28 * here + 0.72 * (around > 0 ? sum / around : here)) + 0.035 * got[c, q];
                    }
                });
                now = next;
            }
            // Les cases de roche prennent la moyenne de leurs voisines libres : un sommet de mur tombe souvent dans l'une d'elles.
            for (int turn = 0; turn < 2; turn++)
            {
                var copy = (double[,])now.Clone();
                var was = (bool[])free.Clone();
                for (int c = 0; c < n; c++)
                {
                    if (was[c]) continue;
                    int i = c % _nx, k = c / _nx, around = 0;
                    var sum = new double[4];
                    for (int a = -1; a <= 1; a++)
                        for (int d = -1; d <= 1; d++)
                        {
                            if (i + a < 0 || i + a >= _nx || k + d < 0 || k + d >= _nz || !was[(k + d) * _nx + i + a]) continue;
                            around++;
                            for (int q = 0; q < 4; q++) sum[q] += now[(k + d) * _nx + i + a, q];
                        }
                    if (around == 0) continue;
                    free[c] = true;
                    for (int q = 0; q < 4; q++) copy[c, q] = sum[q] / around;
                }
                now = copy;
            }
            return now;
        }

        /// <summary>Lumière d'une lampe en un point, sans angle ni ombre (loi d'URP), et le sens d'où elle vient.</summary>
        private static double Fall(in DungeonLamp lamp, double x, double y, double z, out double dx, out double dy, out double dz, out double up)
        {
            dx = lamp.X - x;
            dy = lamp.Height - y;
            dz = lamp.Z - z;
            up = 0;
            double d2 = dx * dx + dy * dy + dz * dz, most = lamp.Range * lamp.Range;
            if (d2 >= most) return 0;
            double d = Math.Sqrt(d2);
            dx /= d;
            dy /= d;
            dz /= d;
            up = dy;
            double edge = 1 - d2 / most * (d2 / most);
            return lamp.Power / (d2 + 0.9) * edge * edge;   // 0,9 : la flamme a une taille, pas de tache brûlée au ras du mur
        }

        /// <summary>Part de la lampe vue depuis un point du plan : trois rayons, pour une ombre douce ; les piliers minces comptent.</summary>
        private double See(in DungeonLamp lamp, double x, double z)
        {
            double dx = x - lamp.X, dz = z - lamp.Z, l = Math.Sqrt(dx * dx + dz * dz);
            if (l < 0.6) return 1;
            double px = -dz / l * 0.32, pz = dx / l * 0.32, seen = 0;
            for (int s = -1; s <= 1; s++)
            {
                double ax = lamp.X + px * s, az = lamp.Z + pz * s;
                bool free = _plan.Sees(ax, az, x, z, 0.42);
                for (int p = 0; free && p < _plan.Pillars.Count; p++) free = !DungeonPlan.Crosses(_plan.Pillars[p], ax, az, x, z, 0.08);
                if (free) seen += s == 0 ? 0.4 : 0.3;
            }
            return seen;
        }

        internal void Light(ShellBuilder b)
        {
            ShellVertex[] v = b.Vertices.ToArray();
            Parallel.For(0, v.Length, i => Light(ref v[i]));
            b.Vertices.Clear();
            b.Vertices.AddRange(v);
        }

        private void Light(ref ShellVertex v)
        {
            double x = v.X, y = v.Y, z = v.Z, nx = v.Nx, ny = v.Ny, nz = v.Nz;
            // Ombre de contact : la place libre devant le point, à quatre distances.
            double shade = 1, force = 0.52;
            foreach (double d in Steps)
            {
                double open = _form.Open(x + nx * d, y + ny * d, z + nz * d);
                shade -= force * Clamp01((d - open) / d);
                force *= 0.62;
            }
            if (ny > 0.5 && y < 0.3)
                foreach (DungeonBox p in _plan.Boxes)
                {
                    // Le pied des objets posés au sol.
                    if (p.Kind != DungeonSolid.Prop && p.Kind != DungeonSolid.Pillar) continue;
                    double d = p.Distance(x, z);
                    if (d < 1.2) shade *= 1 - 0.55 * Math.Exp(-Math.Max(0, d) / 0.35);
                }
            shade = Math.Max(0.12, shade);

            double sx = x + nx * 0.22, sz = z + nz * 0.22, r = 0, g = 0, bl = 0, day = 0, wx = 0, wy = 0, wz = 0, weight = 1e-6;
            for (int l = 0; l < _lamps.Length; l++)
            {
                (DungeonLamp lamp, double lr, double lg, double lb) = _lamps[l];
                double e = Fall(lamp, x, y, z, out double dx, out double dy, out double dz, out _);
                if (e < 0.002) continue;
                double face = nx * dx + ny * dy + nz * dz;
                face = lamp.Kind == DungeonLampKind.Glow && lamp.Height < 0 ? Clamp01(0.25 + 0.75 * face) : Clamp01((face + 0.12) / 1.12);   // un peu d'enveloppement
                if (face <= 0) continue;
                e *= face;
                e *= See(lamp, sx, sz);
                if (e <= 0) continue;
                if (lamp.Kind == DungeonLampKind.Day) day += e;
                else
                {
                    r += e * lr;
                    g += e * lg;
                    bl += e * lb;
                }
                wx += dx * e;
                wy += dy * e;
                wz += dz * e;
                weight += e;
            }
            double gx = Math.Max(0, Math.Min(_nx - 1.001, x + nx * 0.6 - _x0)), gz = Math.Max(0, Math.Min(_nz - 1.001, z + nz * 0.6 - _z0));
            int i = (int)gx, k = (int)gz;
            double fx = gx - i, fz = gz - k, open2 = _style.Bounce * (0.55 + 0.45 * shade) * (ny < -0.3 ? 1.15 : ny > 0.5 ? 0.6 : 0.95) * Math.Exp(-Math.Max(0, y - 3) / 5);
            double Read(int q) => Mix(Mix(_bounce[k * _nx + i, q], _bounce[k * _nx + i + 1, q], fx), Mix(_bounce[(k + 1) * _nx + i, q], _bounce[(k + 1) * _nx + i + 1, q], fx), fz) * open2;
            double br = Read(0), bg = Read(1), bb = Read(2), bd = Read(3), soft = br + bg + bb + bd, grey = 0.30 * br + 0.45 * bg + 0.25 * bb;
            br = Mix(br, grey, _style.Plain);
            bg = Mix(bg, grey, _style.Plain);
            bb = Mix(bb, grey, _style.Plain);
            weight += soft;
            wy += soft * (ny > 0.3 ? 0.6 : 0);
            double contact = 0.35 + 0.65 * shade;
            v.R = (float)((r * contact + br * shade) + _style.Dark.R * shade);
            v.G = (float)((g * contact + bg * shade) + _style.Dark.G * shade);
            v.B = (float)((bl * contact + bb * shade) + _style.Dark.B * shade);
            v.Day = (float)(day * contact + bd * shade);
            v.Dx = (float)(wx / weight);
            v.Dy = (float)(wy / weight);
            v.Dz = (float)(wz / weight);
            v.Shade = (float)shade;
        }

        private static readonly double[] Steps = { 0.25, 0.7, 1.5, 2.8 };
    }
}
