using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : les dessous creusés dans la roche (mine, grotte, grottes noyées). Murs et voûte sont une seule surface, tirée d'un champ de distances :
    /// ni angle droit ni raccord. La roche ne mord jamais sur l'aire praticable sous 2 m ; au-dessus, elle surplombe.
    /// </summary>
    internal sealed class DungeonRock : DungeonForm
    {
        private const double Cell = 0.5, Low = -0.6, High = 11.4, MouthFree = 2.45;

        private readonly double _ox, _oz;
        private readonly int _nx, _ny, _nz;
        private readonly double[] _wall, _ceiling, _rock;
        private double[] _field = Array.Empty<double>();
        private readonly bool _mine, _drowned;

        internal DungeonRock(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps) : base(plan, lamps)
        {
            _mine = plan.Theme == DungeonTheme.Mine;
            _drowned = plan.Theme == DungeonTheme.Drowned;
            Dig(_mine ? 13 : 15, _mine ? 1.5 : 2.2, _mine ? 4.6 : 4.4, _mine ? 2.9 : 3.6);
            _ox = plan.X0 - Reach - Cell;
            _oz = plan.Z0 - Reach - Cell;
            _nx = (int)Math.Round((plan.X1 - plan.X0 + 2 * (Reach + Cell)) / Cell) + 1;
            _nz = (int)Math.Round((plan.Z1 - plan.Z0 + 2 * (Reach + Cell)) / Cell) + 1;
            _ny = (int)Math.Round((High - Low) / Cell) + 1;
            _wall = new double[_nx * _nz];
            _ceiling = new double[_nx * _nz];
            _rock = new double[_nx * _nz];
            Parallel.For(0, _nz, k =>
            {
                for (int i = 0; i < _nx; i++)
                {
                    double x = _ox + i * Cell, z = _oz + k * Cell;
                    _rock[k * _nx + i] = plan.Rock(x, z);
                    _wall[k * _nx + i] = WallAt(x, z);
                    _ceiling[k * _nx + i] = CeilingAt(x, z);
                }
            });
        }

        /// <summary>Recul de la roche derrière le bord de l'aire (m) : de 0,2 à 2,4, sans compter les galeries.</summary>
        private double Back(double x, double z)
        {
            double n = Cloud(x / 7.5, z / 7.5, 3, 11);
            return 0.55 + 1.35 * Clamp01(0.5 + 0.95 * n) + 0.35 * Value(x / 1.9, z / 1.9, 12);
        }

        /// <summary>Distance signée au mur sur le plan, sans les renfoncements : ils ont leur hauteur propre.</summary>
        private double WallAt(double x, double z)
        {
            double border = Math.Max(Math.Max(Plan.X0 - x, x - Plan.X1), Math.Max(Plan.Z0 - z, z - Plan.Z1));
            if (border > 0) border = Plan.Outside(x, z);
            double d = border - Back(x, z);
            foreach (DungeonBox w in Plan.Walls)
                d = Max(d, -w.Distance(x, z) - 0.16 * (1 + Value(x / 1.7, z / 1.7, 13)), 0.4);
            return d;
        }

        private double CeilingAt(double x, double z)
        {
            double free = Math.Max(0, -Plan.Rock(x, z)), n = Cloud(x / 8, z / 8, 3, 21);
            double c = _mine ? 4.7 + 0.24 * Math.Min(free, 9) + 0.8 * n : _drowned ? 4.9 + 0.34 * Math.Min(free, 9) + 1.1 * n : 5.2 + 0.36 * Math.Min(free, 10) + 1.2 * n;
            c -= 0.32 * Math.Min(5, Plan.Outside(x, z));
            // Une porte haute (l'ascenseur) garde sa hauteur au-dessus d'elle.
            foreach (DungeonNiche m in Niches)
                if (m.Mouth && m.Height > 5) c = Max(c, m.Height + 0.6 - 0.5 * Math.Max(0, Far(m.X, m.Z, x, z) - 3), 0.8);
            return Math.Max(2.7, Math.Min(8.8, c));
        }

        private double Read(double[] grid, double x, double z)
        {
            double gx = Math.Max(0, Math.Min(_nx - 1.001, (x - _ox) / Cell)), gz = Math.Max(0, Math.Min(_nz - 1.001, (z - _oz) / Cell));
            int i = (int)gx, k = (int)gz;
            double fx = gx - i, fz = gz - k;
            return Mix(Mix(grid[k * _nx + i], grid[k * _nx + i + 1], fx), Mix(grid[(k + 1) * _nx + i], grid[(k + 1) * _nx + i + 1], fx), fz);
        }

        internal override double Ceiling(double x, double z) => Read(_ceiling, x, z);

        internal override double Wall(double x, double z)
        {
            double d = Read(_wall, x, z);
            foreach (DungeonNiche n in Niches) d = Math.Min(d, n.Distance(x, 1.0, z));
            return d;
        }

        /// <summary>Le champ : positif dans la roche.</summary>
        private double Solid(int i, int j, int k)
        {
            double x = _ox + i * Cell, y = Low + j * Cell, z = _oz + k * Cell;
            int at = k * _nx + i;
            double rock = _rock[at], wall = _wall[at];
            double lean = Clamp01((y - 2.5) / 3.5);
            wall += lean * lean * (0.7 + 0.6 * Value(x / 3.1, z / 3.1, 31));
            double top = (y - _ceiling[at]) * 0.85;
            double s = Max(wall, top, 1.5);
            foreach (DungeonNiche n in Niches)
            {
                double d = n.Distance(x, y, z);
                if (d < s) s = Mix(s, d, Clamp01((s - d) * 4));
            }
            if (Math.Abs(s) < 1.2) s += Bumps(x, y, z);
            // Un creux derrière chaque lampe de mur.
            foreach (DungeonLamp l in Lamps)
                if (l.Mounted && l.Flame) s = Math.Min(s, 1.6 * (Math.Sqrt((x - l.X) * (x - l.X) + 0.5 * (y - l.Height) * (y - l.Height) + (z - l.Z) * (z - l.Z)) - 0.55));
            // Jamais dans l'aire sous 2 m ; jamais plus de 45 cm en retrait du flanc d'une paroi.
            s = Math.Min(s, rock - 0.03 + 4 * Step(MouthFree + 0.1, MouthFree + 1.6, y));
            double deep = -99;
            foreach (DungeonBox w in Plan.Walls) deep = Math.Max(deep, -w.Distance(x, z) - 0.45);
            if (deep > 0) s = Math.Max(s, deep);
            // Fermé au bout de la grille.
            if (i <= 1 || k <= 1 || i >= _nx - 2 || k >= _nz - 2 || j >= _ny - 2) s = Math.Max(s, 0.6);
            return s;
        }

        private double Bumps(double x, double y, double z)
        {
            if (_mine) return 0.42 * Facets(x / 1.35, y / 1.15, z / 1.35, 41) + 0.10 * Value(x * 1.3, y * 1.3, z * 1.3, 42);
            // Calcaire : bosses molles, et draperies (des plis hauts et étroits) sur les murs.
            double folds = 0.24 * Value(x / 0.95, y / 6, z / 0.95, 43) * Clamp01(y / 1.5), soft = 0.36 * Value(x / 2.4, y / 2.4, z / 2.4, 44);
            if (!_drowned) return soft + folds;
            // Rongé par le lac : une encoche à la ligne de marée, et des trous ronds.
            double notch = -0.34 * Math.Exp(-(y - 0.95) * (y - 0.95) / 0.16), hole = Value(x / 1.25, y / 1.0, z / 1.25, 45);
            return soft * 0.8 + notch - 0.42 * Math.Max(0, hole - 0.25) + 0.10 * Math.Sin(y * 5.2 + 1.2 * Value(x / 3, z / 3, 46));
        }

        internal override double Open(double x, double y, double z)
        {
            double gx = (x - _ox) / Cell, gy = (y - Low) / Cell, gz = (z - _oz) / Cell;
            if (_field.Length == 0) return 1;
            gx = Math.Max(0, Math.Min(_nx - 1.001, gx));
            gy = Math.Max(0, Math.Min(_ny - 1.001, gy));
            gz = Math.Max(0, Math.Min(_nz - 1.001, gz));
            int i = (int)gx, j = (int)gy, k = (int)gz;
            double fx = gx - i, fy = gy - j, fz = gz - k;
            double F(int a, int c, int e) => _field[(e * _ny + c) * _nx + a];
            double low = Mix(Mix(F(i, j, k), F(i + 1, j, k), fx), Mix(F(i, j, k + 1), F(i + 1, j, k + 1), fx), fz);
            double high = Mix(Mix(F(i, j + 1, k), F(i + 1, j + 1, k), fx), Mix(F(i, j + 1, k + 1), F(i + 1, j + 1, k + 1), fx), fz);
            return Math.Min(-Mix(low, high, fy), y);
        }

        internal override void Raise(ShellBuilder b)
        {
            _field = new double[_nx * _ny * _nz];
            Parallel.For(0, _nz, k =>
            {
                for (int j = 0; j < _ny; j++)
                    for (int i = 0; i < _nx; i++) _field[(k * _ny + j) * _nx + i] = Solid(i, j, k);
            });
            Net(b);
            if (_mine) Timber(b);
            else Limestone(b);
            Scree(b);
            foreach (DungeonLamp l in Lamps)
                if (l.Mounted && l.Flame) Support(b, l);
                else if (l.Mounted) Growth(b, l);
        }

        // --- La surface -------------------------------------------------------------------------------------------------------------------------------

        private void Net(ShellBuilder b)
        {
            double S(int i, int j, int k) => _field[(k * _ny + j) * _nx + i];
            var at = new int[_nx * _ny * _nz];
            for (int k = 0; k + 1 < _nz; k++)
                for (int j = 0; j + 1 < _ny; j++)
                    for (int i = 0; i + 1 < _nx; i++)
                    {
                        double sx = 0, sy = 0, sz = 0;
                        int n = 0, inside = 0;
                        for (int c = 0; c < 8; c++) if (S(i + (c & 1), j + (c >> 1 & 1), k + (c >> 2)) > 0) inside++;
                        if (inside == 0 || inside == 8) continue;
                        for (int c = 0; c < 8; c++)
                            for (int axis = 0; axis < 3; axis++)
                            {
                                if ((c >> axis & 1) != 0) continue;
                                int e = c | 1 << axis;
                                double p = S(i + (c & 1), j + (c >> 1 & 1), k + (c >> 2)), q = S(i + (e & 1), j + (e >> 1 & 1), k + (e >> 2));
                                if (p > 0 == q > 0) continue;
                                double t = p / (p - q);
                                sx += (c & 1) + (axis == 0 ? t : 0);
                                sy += (c >> 1 & 1) + (axis == 1 ? t : 0);
                                sz += (c >> 2) + (axis == 2 ? t : 0);
                                n++;
                            }
                        double x = _ox + (i + sx / n) * Cell, y = Low + (j + sy / n) * Cell, z = _oz + (k + sz / n) * Cell;
                        Push(ref x, y, ref z);
                        at[(k * _ny + j) * _nx + i] = 1 + Skin(b, x, y, z);
                    }
            int At(int i, int j, int k) => at[(k * _ny + j) * _nx + i] - 1;
            for (int k = 1; k + 1 < _nz; k++)
                for (int j = 1; j + 1 < _ny; j++)
                    for (int i = 1; i + 1 < _nx; i++)
                    {
                        bool here = S(i, j, k) > 0;
                        if (Low + j * Cell < -0.2) continue;
                        if (here != S(i + 1, j, k) > 0) b.Facing(At(i, j - 1, k - 1), At(i, j, k - 1), At(i, j, k), At(i, j - 1, k), here ? 1 : -1, 0, 0);
                        if (here != S(i, j + 1, k) > 0) b.Facing(At(i - 1, j, k - 1), At(i, j, k - 1), At(i, j, k), At(i - 1, j, k), 0, here ? 1 : -1, 0);
                        if (here != S(i, j, k + 1) > 0) b.Facing(At(i - 1, j - 1, k), At(i, j - 1, k), At(i, j, k), At(i - 1, j, k), 0, 0, here ? 1 : -1);
                    }
        }

        /// <summary>Un sommet tombé dans l'aire sous 2 m recule jusqu'à son bord.</summary>
        private void Push(ref double x, double y, ref double z)
        {
            if (y > MouthFree) return;
            for (int turn = 0; turn < 3; turn++)
            {
                double r = Plan.Rock(x, z);
                if (r >= 0.005) return;
                const double e = 0.05;
                double gx = Plan.Rock(x + e, z) - Plan.Rock(x - e, z), gz = Plan.Rock(x, z + e) - Plan.Rock(x, z - e), l = Math.Sqrt(gx * gx + gz * gz);
                if (l < 1e-6) return;
                x += gx / l * (0.01 - r);
                z += gz / l * (0.01 - r);
            }
        }

        private int Skin(ShellBuilder b, double x, double y, double z)
        {
            const double e = 0.35;
            double gx = Raw(x + e, y, z) - Raw(x - e, y, z), gy = Raw(x, y + e, z) - Raw(x, y - e, z), gz = Raw(x, y, z + e) - Raw(x, y, z - e), l = Math.Sqrt(gx * gx + gy * gy + gz * gz) + 1e-9;
            double ny = -gy / l, n = Cloud(x / 5, z / 5, 2, 61);
            double wet, dirt, glow = 0;
            if (_mine)
            {
                wet = 0.12 + 0.35 * Step(0.35, 0.8, Value(x / 4, y / 9, z / 4, 62));
                dirt = 0.25 + 0.6 * Math.Exp(-Math.Max(0, y) / 0.7) + 0.3 * Clamp01(-ny);
                // Veine de minerai : une bande de travers, d'un cuivre qui accroche la lampe.
                double vein = Math.Abs(0.36 * x + 0.8 * y - 0.42 * z + 2.2 * Value(x / 5, y / 5, z / 5, 63) - 9 * Math.Round((0.36 * x + 0.8 * y - 0.42 * z) / 9));
                glow = 0.9 * Clamp01(1 - vein / 0.55);
                foreach (DungeonBox p in Plan.Boxes)
                    if (MineLooks.PieceFor(p.Id) == MinePiece.Vein) glow = Math.Max(glow, Clamp01(1.4 - p.Distance(x, z) / 1.2) * Clamp01((3.4 - y) / 1.4));
            }
            else if (_drowned)
            {
                double tide = 1.35 + 0.12 * Value(x / 2, z / 2, 64);
                wet = y < tide ? 0.95 : 0.35 + 0.4 * Step(0.1, 0.6, n);
                // Les algues poussent sous la ligne de marée, et pendent un peu au-dessus.
                dirt = Clamp01((tide + 0.25 - y) / 0.35) * Clamp01(0.62 + 0.9 * Value(x / 1.3, y / 1.6, z / 1.3, 65));
                // Algues qui luisent, par plaques, autour de leur lampe.
                foreach (DungeonLamp a in Lamps)
                    if (a.Mounted && !a.Flame) glow = Math.Max(glow, Clamp01(1.25 - Math.Sqrt((x - a.X) * (x - a.X) + 1.4 * (y - 0.9) * (y - 0.9) + (z - a.Z) * (z - a.Z)) / 2.1) * Step(-0.25, 0.35, Value(x / 0.55, y / 0.55, z / 0.55, 67)));
            }
            else
            {
                wet = 0.45 + 0.5 * Step(-0.1, 0.5, Value(x / 2.2, y / 8, z / 2.2, 66));
                dirt = 0.5 * Math.Exp(-Math.Max(0, y) / 0.5) + 0.35 * Step(0.2, 0.7, n);
            }
            return b.Add(new ShellVertex
            {
                X = (float)x, Y = (float)y, Z = (float)z, Nx = (float)(-gx / l), Ny = (float)ny, Nz = (float)(-gz / l), Wet = (float)Clamp01(wet), Dirt = (float)Clamp01(dirt), Tint = (float)n, Glow = (float)glow,
            });
        }

        private double Raw(double x, double y, double z)
        {
            double gx = Math.Max(0, Math.Min(_nx - 1.001, (x - _ox) / Cell)), gy = Math.Max(0, Math.Min(_ny - 1.001, (y - Low) / Cell)), gz = Math.Max(0, Math.Min(_nz - 1.001, (z - _oz) / Cell));
            int i = (int)gx, j = (int)gy, k = (int)gz;
            double fx = gx - i, fy = gy - j, fz = gz - k;
            double F(int a, int c, int e) => _field[(e * _ny + c) * _nx + a];
            return Mix(Mix(Mix(F(i, j, k), F(i + 1, j, k), fx), Mix(F(i, j + 1, k), F(i + 1, j + 1, k), fx), fy),
                Mix(Mix(F(i, j, k + 1), F(i + 1, j, k + 1), fx), Mix(F(i, j + 1, k + 1), F(i + 1, j + 1, k + 1), fx), fy), fz);
        }

        /// <summary>Hauteur de la roche au-dessus du point (m), lue dans le champ.</summary>
        private double Roof(double x, double z, double from = 2.2)
        {
            for (double y = from; y < High; y += 0.2)
                if (Raw(x, y, z) > 0) return y;
            return High;
        }

        // --- Le sol -----------------------------------------------------------------------------------------------------------------------------------

        internal override DungeonGround Ground(double x, double z)
        {
            double outside = Plan.Outside(x, z), rock = Plan.Rock(x, z), wear = Ways.Wear(x, z), n = Cloud(x / 3.4, z / 3.4, 3, 81);
            var g = new DungeonGround { Floor = 1, Tint = n + 0.9 * wear };
            g.Height = Relief(x, z, 0.03, 0.55);
            double foot = Math.Exp(Math.Min(0, rock) / 0.7);   // au pied d'un mur
            g.Floor = 1 - 0.75 * foot * Step(-0.2, 0.5, Value(x / 0.9, z / 0.9, 82));
            if (_mine)
            {
                double puddle = Step(0.42, 0.62, Cloud(x / 4.2, z / 4.2, 2, 83)) * (1 - wear);
                g.Wet = 0.16 + 0.84 * puddle;
                g.Height -= 0.02 * puddle;
                g.Dirt = 0.35 + 0.4 * n + 0.3 * wear;   // charbon écrasé
            }
            else if (_drowned)
            {
                double puddle = Step(0.12, 0.34, Cloud(x / 5.0, z / 5.0, 2, 84) - 0.35 * wear);
                g.Wet = 0.55 + 0.45 * puddle;
                g.Height -= 0.025 * puddle;
                g.Dirt = 0.7 * Step(0.25, 0.6, Cloud(x / 2.2, z / 2.2, 2, 85)) * (1 - wear);
            }
            else
            {
                double puddle = Step(0.24, 0.42, Cloud(x / 4.6, z / 4.6, 2, 86)) * (1 - 0.7 * wear);
                g.Wet = 0.5 + 0.5 * puddle;
                g.Height -= 0.02 * puddle;
                g.Dirt = 0.25 + 0.5 * wear;
            }
            if (outside > 0)
            {
                DungeonNiche? cave = null;
                foreach (DungeonNiche m in Niches)
                    if (m.Distance(x, 1, z) < 0.6) cave = m;
                if (cave is DungeonNiche mouth && mouth.Mouth) return g;
                double along = cave is DungeonNiche c ? c.Local(x, z).Along : 0;
                bool pool = !_mine && Cloud(x / 9, z / 9, 2, 87) > 0.02;
                if (pool)
                {
                    // Un bassin noir derrière un rebord de calcaire.
                    g.Height = outside < 0.55 ? 0.22 * Math.Sin(Math.PI * Math.Min(1, outside / 0.55)) + 0.08 * Hash(Floor(x * 2), Floor(z * 2), 0, 88) * Math.Min(1, outside * 3) : -0.10;
                    g.Wet = outside < 0.5 ? 0.8 : 1;
                    g.Dirt = 0.3;
                    g.Floor = outside < 0.5 ? 0.2 : 1;
                }
                else
                {
                    double rise = 0.55 * (1 - Math.Exp(-outside / 0.9)) * (0.75 + 0.5 * Value(x / 1.4, z / 1.4, 89)) + 0.14 * Math.Min(1, outside * 2) * Value(x * 1.1, z * 1.1, 90);
                    if (along > 1.2) rise += 0.55 * (along - 1.2) * (0.85 + 0.3 * Value(x / 1.2, z / 1.2, 91));
                    g.Height = Math.Max(0, rise);
                    g.Wet = _mine ? 0.12 : 0.5;
                    g.Floor = 0.35;
                    g.Dirt = 0.45;
                }
            }
            return g;
        }

        // --- Mine : cadres, planches, éboulis -----------------------------------------------------------------------------------------------------------

        private void Timber(ShellBuilder b)
        {
            // Les étais du plan portent un chapeau : deux à deux, en travers du passage.
            var props = Plan.Boxes.Where(p => MineLooks.PieceFor(p.Id) == MinePiece.Prop).ToList();
            var capped = new HashSet<string>();
            foreach (DungeonBox p in props)
            {
                DungeonBox? mate = null;
                foreach (DungeonBox q in props)
                {
                    if (q.Id == p.Id || capped.Contains(q.Id) || (Math.Abs(p.X - q.X) > 0.3 && Math.Abs(p.Z - q.Z) > 0.3)) continue;
                    double far = Far(p.X, p.Z, q.X, q.Z);
                    if (far < 11 && Plan.Sees(p.X, p.Z, q.X, q.Z) && (mate is null || far < Far(p.X, p.Z, mate.Value.X, mate.Value.Z))) mate = q;
                }
                if (capped.Contains(p.Id)) continue;
                capped.Add(p.Id);
                if (mate is DungeonBox m)
                {
                    capped.Add(m.Id);
                    Cap(b, p.X, p.Z, m.X, m.Z, 3.32, true);
                }
            }
            // Un cadre entier tous les 5 m environ dans les couloirs : poteaux dans la roche, chapeau, jambes de force, planches au plafond.
            var frames = new List<(double X, double Z)>();
            foreach (bool alongX in new[] { true, false })
            {
                double from = alongX ? Plan.X0 : Plan.Z0, to = alongX ? Plan.X1 : Plan.Z1;
                for (double at = from + 2.2; at < to - 1; at += 4.8)
                {
                    double lo = double.NaN;
                    double a0 = alongX ? Plan.Z0 : Plan.X0, a1 = alongX ? Plan.Z1 : Plan.X1;
                    for (double v = a0 - 0.25; v <= a1 + 0.3; v += 0.25)
                    {
                        bool open = alongX ? Plan.Rock(at, v) < 0 : Plan.Rock(v, at) < 0;
                        if (open && double.IsNaN(lo)) lo = v - 0.25;
                        if (open || double.IsNaN(lo)) continue;
                        double hi = v, wide = hi - lo;
                        (double mx, double mz) = alongX ? (at, (lo + hi) / 2) : ((lo + hi) / 2, at);
                        if (wide > 3 && wide < 12.5 && !props.Any(p => Far(p.X, p.Z, alongX ? at : p.X, alongX ? p.Z : at) < 1.6 && p.Distance(mx, mz) < 9)
                            && !frames.Any(f => Far(f.X, f.Z, mx, mz) < 3.6) && !Niches.Any(m => m.Mouth && Far(m.X, m.Z, mx, mz) < 1.5))
                        {
                            frames.Add((mx, mz));
                            Frame(b, alongX ? at : lo - 0.2, alongX ? lo - 0.2 : at, alongX ? at : hi + 0.2, alongX ? hi + 0.2 : at);
                        }
                        lo = double.NaN;
                    }
                }
            }
            // Le long des grands murs : un demi-cadre tous les 5 m, appuyé dans la roche, le lattis entre deux.
            foreach (DungeonEdge e in Plan.Edges)
            {
                int n = (int)(e.Length / 5.0);
                (double X, double Z, double H)? last = null;
                for (int i = 0; i <= n && n > 0; i++)
                {
                    (double x, double z) = e.At(Math.Min(e.Length - 0.4, 0.4 + i * (e.Length - 0.8) / n));
                    if (frames.Any(f => Far(f.X, f.Z, x, z) < 2.2) || Niches.Any(m => Far(m.X, m.Z, x, z) < m.Half + 0.5) || Lamps.Any(l => l.Mounted && Far(l.X, l.Z, x, z) < 0.6)) { last = null; continue; }
                    double px = x - e.Nx * 0.18, pz = z - e.Nz * 0.18, h = Math.Min(4.6, Roof(x + e.Nx * 0.9, z + e.Nz * 0.9) - 0.15);
                    Beam(b, px, -0.2, pz, px + 0.05 * (Dice.Next() - 0.5), h, pz, 0.27, 0.27);
                    Beam(b, px - e.Nx * 0.4, h + 0.10, pz - e.Nz * 0.4, px + e.Nx * 2.3, h + 0.32, pz + e.Nz * 2.3, 0.25, 0.25);
                    Beam(b, px + e.Nx * 0.05, h - 1.25, pz + e.Nz * 0.05, px + e.Nx * 1.15, h + 0.08, pz + e.Nz * 1.15, 0.16, 0.16);
                    if (last is (double lx, double lz, double lh))
                        for (int p = 0; p < 4; p++)
                        {
                            if (Dice.Next() < 0.22) continue;
                            double y = 1.0 + p * 0.62 + 0.12 * Dice.Next(), back = -0.10 + 0.02 * Dice.Next();
                            Beam(b, lx - e.Nx * back, y, lz - e.Nz * back, px - e.Nx * back, y + 0.14 * (Dice.Next() - 0.5), pz - e.Nz * back, 0.05, 0.24, 1, 0.4f);
                        }
                    last = (px, pz, h);
                }
            }
            // Les galeries condamnées : un cadre à leur entrée, des planches clouées de travers, les gravats derrière.
            foreach (DungeonNiche m in Niches)
            {
                if (m.Mouth && !m.Day) continue;
                double sx = Math.Abs(m.Oz), sz = Math.Abs(m.Ox), h = m.Height - 0.35, w = m.Half - 0.12, bx = m.X + m.Ox * 0.35, bz = m.Z + m.Oz * 0.35;
                Beam(b, bx - sx * w, -0.2, bz - sz * w, bx - sx * (w - 0.12), h, bz - sz * (w - 0.12), 0.28, 0.28);
                Beam(b, bx + sx * w, -0.2, bz + sz * w, bx + sx * (w - 0.12), h, bz + sz * (w - 0.12), 0.28, 0.28);
                Beam(b, bx - sx * (w + 0.35), h + 0.13, bz - sz * (w + 0.35), bx + sx * (w + 0.35), h + 0.13, bz + sz * (w + 0.35), 0.30, 0.28);
                if (m.Day)
                {
                    for (double l = 2.2; l < m.Depth; l += 2.2)
                    {
                        double cx = m.X + m.Ox * l, cz = m.Z + m.Oz * l;
                        Beam(b, cx - sx * (w - 0.1), -0.2, cz - sz * (w - 0.1), cx - sx * (w - 0.2), h - 0.1, cz - sz * (w - 0.2), 0.24, 0.24);
                        Beam(b, cx + sx * (w - 0.1), -0.2, cz + sz * (w - 0.1), cx + sx * (w - 0.2), h - 0.1, cz + sz * (w - 0.2), 0.24, 0.24);
                        Beam(b, cx - sx * w, h, cz - sz * w, cx + sx * w, h, cz + sz * w, 0.26, 0.24);
                    }
                    continue;
                }
                int planks = 2 + (int)(Dice.Next() * 3);
                for (int p = 0; p < planks; p++)
                {
                    double y = 0.7 + p * 0.55 + 0.25 * Dice.Next(), tilt = 0.5 * (Dice.Next() - 0.5);
                    Beam(b, bx - sx * (w + 0.15) - m.Ox * 0.19, y - tilt, bz - sz * (w + 0.15) - m.Oz * 0.19, bx + sx * (w + 0.15) - m.Ox * 0.19, y + tilt, bz + sz * (w + 0.15) - m.Oz * 0.19, 0.05, 0.21, 1, 0.35f);
                }
            }
        }

        /// <summary>Un cadre complet entre deux points pris dans la roche.</summary>
        private void Frame(ShellBuilder b, double ax, double az, double bx, double bz)
        {
            double mx = (ax + bx) / 2, mz = (az + bz) / 2, h = Math.Max(3.0, Math.Min(4.4, Roof(mx, mz) - 0.55));
            Beam(b, ax, -0.2, az, ax, h, az, 0.30, 0.30);
            Beam(b, bx, -0.2, bz, bx, h, bz, 0.30, 0.30);
            Cap(b, ax, az, bx, bz, h + 0.14, false);
        }

        /// <summary>Un chapeau posé sur deux poteaux, ses jambes de force, et le garnissage de planches contre le plafond.</summary>
        private void Cap(ShellBuilder b, double ax, double az, double bx, double bz, double h, bool above)
        {
            double l = Far(ax, az, bx, bz), dx = (bx - ax) / l, dz = (bz - az) / l;
            Beam(b, ax - dx * 0.35, h, az - dz * 0.35, bx + dx * 0.35, h, bz + dz * 0.35, 0.32, 0.30);
            double brace = Math.Min(h - 2.2, l * 0.2);
            Beam(b, ax + dx * 0.08, h - brace, az + dz * 0.08, ax + dx * brace, h - 0.12, az + dz * brace, 0.18, 0.18);
            Beam(b, bx - dx * 0.08, h - brace, bz - dz * 0.08, bx - dx * brace, h - 0.12, bz - dz * brace, 0.18, 0.18);
            int n = (int)(l / 0.62);
            for (int i = 0; i < n; i++)
            {
                if (Dice.Next() < 0.25) continue;
                double t = (i + 0.5) / n * l, x = ax + dx * t, z = az + dz * t, reach = Dice.Between(1.0, 2.0), y = h + 0.18;
                Beam(b, x - dz * reach, y + 0.10 * Dice.Next(), z + dx * reach, x + dz * reach, y + 0.10 * Dice.Next(), z - dx * reach, 0.24, 0.05, 1, 0.35f);
            }
            if (!above) return;
            // Au-dessus d'un étai du plan, des cales jusqu'à la roche.
            foreach (double t in new[] { 0.0, 1.0 })
            {
                double x = ax + (bx - ax) * t, z = az + (bz - az) * t, top = Roof(x, z, 3.4);
                Beam(b, x, h + 0.14, z, x, Math.Min(top + 0.3, h + 3), z, 0.26, 0.26);
            }
        }

        // --- Grottes : concrétions ----------------------------------------------------------------------------------------------------------------------

        private void Limestone(ShellBuilder b)
        {
            double area = (Plan.X1 - Plan.X0) * (Plan.Z1 - Plan.Z0);
            int wanted = (int)(area / (_drowned ? 30 : 17)), done = 0;
            for (int tries = 0; tries < wanted * 4 && done < wanted; tries++)
            {
                double x = Dice.Between(Plan.X0 - 3.5, Plan.X1 + 3.5), z = Dice.Between(Plan.Z0 - 3.5, Plan.Z1 + 3.5);
                if (Wall(x, z) > -0.3 || Value(x / 5, z / 5, 101) < -0.15) continue;
                double roof = Roof(x, z, 1.5);
                if (roof < 3.2 || roof > 10) continue;
                done++;
                int spikes = 2 + (int)(Dice.Next() * 4);
                bool outside = Plan.Rock(x, z) > 0.5;
                for (int s = 0; s < spikes; s++)
                {
                    double px = x + (s == 0 ? 0 : 1.3 * (Dice.Next() - 0.5)), pz = z + (s == 0 ? 0 : 1.3 * (Dice.Next() - 0.5)), top = Roof(px, pz, 1.5);
                    if (top > 10 || top < 2.6) continue;
                    double most = Math.Max(0.4, top - (outside ? 1.2 : 3.0)), length = Math.Min(most, Dice.Between(0.5, 1.4) * (s == 0 ? 1.9 : 1));
                    Spike(b, px, top + 0.15, pz, (0.10 + 0.13 * length) * (_drowned ? 1.15 : 1), length, true, 0.85f, 0.4f);
                }
                if (!outside) continue;
                double floor = Ground(x, z).Height - 0.1;
                if (Dice.Next() < 0.35 && roof < 5.5)
                {
                    // Une colonne, là où les deux se sont rejointes.
                    var rings = new List<(double, double)>();
                    double r = Dice.Between(0.22, 0.42);
                    for (int i = 0; i <= 8; i++)
                    {
                        double t = i / 8.0;
                        rings.Add((Mix(floor, roof + 0.2, t), r * (0.75 + 1.3 * Math.Pow(Math.Abs(2 * t - 1), 2.5))));
                    }
                    if (Plan.Outside(x, z) > r * 2.2 || Plan.Outside(x, z) == 0) Lathe(b, x, z, rings, 9, 0.13, false, new ShellVertex { Wet = 0.8f, Tint = 0.3f, Dirt = 0.15f });
                }
                else if (Plan.Outside(x, z) > 0.5) Spike(b, x, floor, z, 0.2 + 0.1 * Dice.Next(), Dice.Between(0.5, 1.5), false, 0.8f, 0.3f);
            }
        }

        /// <summary>Un bouquet de cristaux sorti de la roche, sous une lampe ajoutée sans flamme (les algues, elles, sont peintes sur la roche).</summary>
        private void Growth(ShellBuilder b, DungeonLamp l)
        {
            if (_drowned) return;
            for (int i = 0; i < 11; i++)
            {
                double side = 1.5 * (Dice.Next() + Dice.Next() - 1), y = 0.1 + 1.7 * Dice.Next() * Dice.Next(), x = l.X - l.Nx * 0.5 - l.Nz * side, z = l.Z - l.Nz * 0.5 + l.Nx * side, back = 0;
                while (back < 3 && Raw(x - l.Nx * back, Math.Max(0.3, y), z - l.Nz * back) < 0) back += 0.1;
                if (back < 0.2) continue;
                double length = Math.Min(Dice.Between(0.35, 1.0) * (1 - 0.3 * Math.Abs(side)), back + 0.2);
                Crystal(b, x - l.Nx * (back + 0.1), y, z - l.Nz * (back + 0.1), l.Nx + (Dice.Next() - 0.5) * 1.1, 0.35 + 0.9 * Dice.Next(), l.Nz + (Dice.Next() - 0.5) * 1.1, Dice.Between(0.05, 0.13), length + 0.1, 1.1f);
            }
        }

        // --- Gravats ----------------------------------------------------------------------------------------------------------------------------------

        private void Scree(ShellBuilder b)
        {
            foreach (DungeonEdge e in Plan.Edges)
            {
                if (!e.Outer) continue;
                int n = (int)(e.Length * (_mine ? 1.5 : 1.1));
                for (int i = 0; i < n; i++)
                {
                    (double x, double z) = e.At(Dice.Next() * e.Length);
                    double r = 0.08 + 0.42 * Math.Pow(Dice.Next(), 2.4), back = r * 1.25 + 0.06 + 1.7 * Dice.Next() * Dice.Next();
                    x -= e.Nx * back;
                    z -= e.Nz * back;
                    if (Wall(x, z) > 0.2 || Niches.Any(m => m.Mouth && m.Distance(x, 1, z) < r)) continue;
                    Boulder(b, x, Ground(x, z).Height + r * 0.15, z, r, 0.72, 0.4f, _mine ? 0.1f : 0.65f);
                }
            }
            foreach (DungeonNiche m in Niches)
            {
                if (m.Mouth) continue;
                for (int i = 0; i < 9; i++)
                {
                    double l = Dice.Between(1.0, m.Depth), a = (Dice.Next() * 2 - 1) * (m.Half - 0.3), r = Dice.Between(0.2, 0.55);
                    double x = m.X + m.Ox * l + Math.Abs(m.Oz) * a, z = m.Z + m.Oz * l + Math.Abs(m.Ox) * a;
                    Boulder(b, x, Ground(x, z).Height + r * 0.1, z, r, 0.75, 0.4f, _mine ? 0.1f : 0.6f);
                }
            }
        }

        /// <summary>Un pilier mince de roche : dans l'emprise de son obstacle jusqu'à 2 m, puis il s'évase vers la voûte.</summary>
        internal override void Pillar(ShellBuilder b, DungeonBox p)
        {
            double r = Math.Min(p.Width, p.Depth) / 2, top = Math.Min(9.5, Roof(p.X, p.Z, 2.6) + 0.4);
            var rings = new List<(double, double)> { (-0.15, r * 0.88), (0.25, r * 0.86), (0.7, r * 0.78), (1.2, r * 0.70), (1.7, r * 0.72), (2.05, r * 0.82) };
            for (int i = 1; i <= 6; i++)
            {
                double t = i / 6.0;
                rings.Add((Mix(2.05, top, t), r * (0.82 + 2.6 * t * t * t + 0.5 * t)));
            }
            Lathe(b, p.X, p.Z, rings, 12, 0.08, false, new ShellVertex { Wet = 0.85f, Tint = 0.2f, Dirt = 0.25f });
            for (int i = 0; i < b.Vertices.Count; i++)
            {
                ShellVertex v = b.Vertices[i];
                if (_drowned && v.Y < 1.4) v.Dirt = 0.8f;
                b.Vertices[i] = v;
            }
        }
    }
}
