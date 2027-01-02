using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : les dessous maçonnés (crypte, égouts). Le vide entre les murs est partagé en salles rectangulaires ; chacune a son berceau, ses arcs
    /// doubleaux sur des pilastres, ses lunettes ; les passages et les rangs de piliers ouvrent des arcades. Le nu du mur est
    /// <see cref="Back"/> m derrière le bord de l'aire : pilastres, banc et moulures tiennent dans ce retrait.
    /// </summary>
    internal sealed class DungeonMasonry : DungeonForm
    {
        private const double Back = 0.35;

        /// <summary>Un berceau : demi-ellipse de naissance <see cref="Spring"/> et de flèche <see cref="Rise"/> le long d'un axe.</summary>
        private readonly struct Barrel
        {
            internal Barrel(bool alongX, double center, double half, double spring, double rise, double from, double to)
            {
                AlongX = alongX;
                Center = center;
                Half = half;
                Spring = spring;
                Rise = rise;
                From = from;
                To = to;
            }

            internal readonly bool AlongX;
            internal readonly double Center, Half, Spring, Rise, From, To;

            internal double Height(double x, double z)
            {
                double along = AlongX ? x : z, t = Math.Abs((AlongX ? z : x) - Center) / Half;
                if (t >= 1 || along < From || along > To) return -9;
                return Spring + Rise * Math.Sqrt(1 - t * t);
            }
        }

        private sealed class Hall
        {
            internal double X0, Z0, X1, Z1;
            internal bool AlongX, Passage;
            internal double Spring, Rise;
            internal readonly List<Barrel> Barrels = new List<Barrel>();
            internal readonly List<double> Bays = new List<double>();
            /// <summary>Débord de la voûte sur chaque côté (ouest, est, sud, nord) : jusqu'au nu du mur, ou en retrait devant une salle plus grande.</summary>
            internal readonly double[] Ease = { Back, Back, Back, Back };
            internal double Top => Spring + Rise;
            internal double Length => AlongX ? X1 - X0 : Z1 - Z0;
            internal double Span => AlongX ? Z1 - Z0 : X1 - X0;
            internal bool Has(double x, double z, double ease) => x >= X0 - ease && x <= X1 + ease && z >= Z0 - ease && z <= Z1 + ease;

            internal double Ceiling(double x, double z)
            {
                double best = Spring;
                foreach (Barrel b in Barrels)
                {
                    double h = b.Height(x, z);
                    if (h > 0) best = Max(best, h, 0.10);
                }
                return best;
            }
        }

        private enum Filling
        {
            Plain,
            /// <summary>Arcature aveugle, peu profonde.</summary>
            Blind,
            /// <summary>Niche au-dessus du banc : une tombe, ou des os rangés.</summary>
            Tomb,
            Bones,
            /// <summary>Galerie comblée de gravats, ou fermée d'une grille.</summary>
            Fallen,
            Barred,
            /// <summary>Bouche de tuyau et sa coulure.</summary>
            Pipe,
            Door,
            /// <summary>L'escalier qui monte au jour.</summary>
            Day,
        }

        private struct Panel
        {
            internal int Edge, Hall;
            internal double U0, U1, Middle, Half, Spring, Depth, Sill;
            internal Filling Filling;
            internal double Arch(double u)
            {
                double t = (u - Middle) / Half;
                return Spring + Half * 0.92 * Math.Sqrt(Math.Max(0, 1 - t * t));
            }
        }

        private readonly bool _sewer;
        private readonly double[] _back;
        private readonly List<Hall> _halls = new List<Hall>();
        private readonly List<(bool AlongX, double Line)> _cuts = new List<(bool, double)>();
        private readonly List<Panel> _panels = new List<Panel>();
        private readonly double[,] _ends;
        /// <summary>Au-dessus de toutes les voûtes : les murs montent jusque-là, derrière elles.</summary>
        private double _lid;

        internal DungeonMasonry(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps) : base(plan, lamps)
        {
            _sewer = plan.Theme == DungeonTheme.Sewer;
            _back = plan.Edges.Select(e => e.Length < 2.4 || e.Room < 0.6 && !e.Outer ? Math.Min(0.03, e.Room) : Back).ToArray();
            _ends = new double[plan.Edges.Count, 2];
            Corners();
            Cut();
            Rooms();
            Vaults();
            Panels();
        }

        // --- Plan -------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Au bout d'un pan, le nu du mur avance ou recule jusqu'à celui du pan voisin.</summary>
        private void Corners()
        {
            for (int i = 0; i < Plan.Edges.Count; i++)
            {
                DungeonEdge e = Plan.Edges[i];
                double dx = (e.Bx - e.Ax) / e.Length, dz = (e.Bz - e.Az) / e.Length;
                for (int end = 0; end < 2; end++)
                {
                    double x = end == 0 ? e.Ax : e.Bx, z = end == 0 ? e.Az : e.Bz;
                    for (int j = 0; j < Plan.Edges.Count; j++)
                    {
                        DungeonEdge o = Plan.Edges[j];
                        if (j == i || Math.Abs(o.Nx) == Math.Abs(e.Nx) || (Far(o.Ax, o.Az, x, z) > 1e-3 && Far(o.Bx, o.Bz, x, z) > 1e-3)) continue;
                        _ends[i, end] = -(o.Nx * dx + o.Nz * dz) * _back[j];
                    }
                }
            }
        }

        /// <summary>Les rangs de piliers qui portent une arcade : au moins deux piliers en ligne, 4,5 m libres de chaque côté.</summary>
        private void Cut()
        {
            var lines = new List<(bool AlongX, double Line)>();
            foreach (bool alongX in new[] { true, false })
                foreach (IGrouping<double, DungeonBox> row in Plan.Pillars.GroupBy(p => Math.Round((alongX ? p.Z : p.X) * 2) / 2))
                {
                    if (row.Count() < 2) continue;
                    double line = row.Average(p => alongX ? p.Z : p.X);
                    bool free = row.All(p =>
                    {
                        for (double d = -4.5; d <= 4.5; d += 0.5)
                            if (Plan.Rock(alongX ? p.X : p.X + d, alongX ? p.Z + d : p.Z) > 0.01) return false;
                        return true;
                    });
                    if (free) lines.Add((alongX, line));
                }
            bool? keep = null;
            if (lines.Any(l => l.AlongX) && lines.Any(l => !l.AlongX))
            {
                DungeonBox[] water = Plan.Waters.OrderByDescending(w => w.Width * w.Depth).ToArray();
                keep = water.Length == 0 || water[0].Width >= water[0].Depth;
            }
            foreach ((bool AlongX, double Line) l in lines)
                if (keep is null || l.AlongX == keep) _cuts.Add(l);
        }

        private void Rooms()
        {
            var xs = new SortedSet<double> { Plan.X0, Plan.X1 };
            var zs = new SortedSet<double> { Plan.Z0, Plan.Z1 };
            foreach (DungeonBox w in Plan.Walls)
            {
                xs.Add(w.X0);
                xs.Add(w.X1);
                zs.Add(w.Z0);
                zs.Add(w.Z1);
            }
            foreach ((bool alongX, double line) in _cuts) (alongX ? zs : xs).Add(line);
            double[] gx = xs.ToArray(), gz = zs.ToArray();
            int nx = gx.Length - 1, nz = gz.Length - 1;
            var free = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++) free[i, k] = Plan.Rock((gx[i] + gx[i + 1]) / 2, (gz[k] + gz[k + 1]) / 2) < 0;
            bool Cuts(bool alongX, double from, double to) => _cuts.Any(c => c.AlongX == alongX && c.Line > from + 1e-6 && c.Line < to - 1e-6);
            while (true)
            {
                (double Area, int I0, int K0, int I1, int K1) best = (0, 0, 0, 0, 0);
                for (int i0 = 0; i0 < nx; i0++)
                    for (int k0 = 0; k0 < nz; k0++)
                        for (int i1 = i0; i1 < nx; i1++)
                            for (int k1 = k0; k1 < nz; k1++)
                            {
                                bool all = true;
                                for (int i = i0; i <= i1 && all; i++)
                                    for (int k = k0; k <= k1 && all; k++) all = free[i, k];
                                if (!all || Cuts(false, gx[i0], gx[i1 + 1]) || Cuts(true, gz[k0], gz[k1 + 1])) continue;
                                double area = (gx[i1 + 1] - gx[i0]) * (gz[k1 + 1] - gz[k0]);
                                if (area > best.Area + 1e-9) best = (area, i0, k0, i1, k1);
                            }
                if (best.Area <= 0) break;
                for (int i = best.I0; i <= best.I1; i++)
                    for (int k = best.K0; k <= best.K1; k++) free[i, k] = false;
                _halls.Add(new Hall { X0 = gx[best.I0], Z0 = gz[best.K0], X1 = gx[best.I1 + 1], Z1 = gz[best.K1 + 1] });
            }
        }

        /// <summary>L'ouverture commune à deux salles (le long de X ou de Z), ou null.</summary>
        private static (bool AlongX, double Line, double From, double To)? Opening(Hall a, Hall b)
        {
            const double e = 1e-6;
            foreach (double line in new[] { a.X0, a.X1 })
                if (Math.Abs(line - (line == a.X0 ? b.X1 : b.X0)) < e)
                {
                    double from = Math.Max(a.Z0, b.Z0), to = Math.Min(a.Z1, b.Z1);
                    if (to - from > 0.3) return (false, line, from, to);
                }
            foreach (double line in new[] { a.Z0, a.Z1 })
                if (Math.Abs(line - (line == a.Z0 ? b.Z1 : b.Z0)) < e)
                {
                    double from = Math.Max(a.X0, b.X0), to = Math.Min(a.X1, b.X1);
                    if (to - from > 0.3) return (true, line, from, to);
                }
            return null;
        }

        private void Vaults()
        {
            foreach (Hall h in _halls)
            {
                double w = h.X1 - h.X0, d = h.Z1 - h.Z0, openX = 0, openZ = 0;
                foreach (Hall o in _halls)
                    if (o != h && Opening(h, o) is (bool alongX, double, double from, double to))
                    {
                        if (alongX) openZ += (to - from) / w;
                        else openX += (to - from) / d;
                    }
                h.Passage = Math.Min(w, d) < 3;
                h.AlongX = h.Passage ? w < d : Math.Log(w / d) + 0.9 * Math.Min(1.5, openX) > 0.9 * Math.Min(1.5, openZ);
                h.Spring = h.Passage ? 2.1 : _sewer ? 2.7 : 3.1;
                h.Rise = h.Passage ? Math.Min(2.1, h.Span * 0.5) : Math.Max(1.5, Math.Min(_sewer ? 4.3 : 5.2, h.Span * (_sewer ? 0.38 : 0.46)));
            }
            // Une salle qui s'ouvre par son bout dans une plus grande reste plus basse qu'elle : son berceau y meurt en lunette.
            var ordered = _halls.OrderByDescending(h => (h.X1 - h.X0) * (h.Z1 - h.Z0)).ToList();
            for (int i = 1; i < ordered.Count; i++)
                for (int j = 0; j < i; j++)
                    if (Opening(ordered[i], ordered[j]) is (bool alongX, double, double, double) && ordered[i].AlongX != alongX && ordered[j].AlongX == alongX)
                        ordered[i].Rise = Math.Min(ordered[i].Rise, ordered[j].Top - 0.55 - ordered[i].Spring);
            for (int i = 0; i < _halls.Count; i++)
                for (int j = 0; j < _halls.Count; j++)
                {
                    if (i == j || !(Opening(_halls[i], _halls[j]) is (bool alongX, double line, double from, double to))) continue;
                    Hall h = _halls[i], o = _halls[j];
                    int side = alongX ? (Math.Abs(line - h.Z0) < 1e-6 ? 2 : 3) : Math.Abs(line - h.X0) < 1e-6 ? 0 : 1;
                    double wide = alongX ? h.X1 - h.X0 : h.Z1 - h.Z0;
                    if (IsCut(alongX, line)) h.Ease[side] = 0;
                    else if (Yields(h, o)) h.Ease[side] = to - from > 0.95 * wide ? -Back : Back;
                }
            foreach (Hall h in _halls)
                if (h.Passage)
                    for (int side = 0; side < 4; side++)
                        if (h.Ease[side] > 0) h.Ease[side] = 0.04;
            _lid = _halls.Max(h => h.Top) + 0.4;
            foreach (Hall h in _halls)
            {
                double c = h.AlongX ? (h.Z0 + h.Z1) / 2 : (h.X0 + h.X1) / 2, from = h.AlongX ? h.X0 : h.Z0, to = h.AlongX ? h.X1 : h.Z1;
                h.Barrels.Add(new Barrel(h.AlongX, c, h.Span / 2 + (h.Passage ? 0.04 : Back) + 0.03, h.Spring, h.Rise, from - 1, to + 1));
                double bay = _sewer ? 6.2 : 5.4;
                int n = h.Passage ? 1 : Math.Max(1, (int)Math.Round(h.Length / bay));
                for (int i = 0; i <= n; i++) h.Bays.Add(from + (to - from) * i / n);
                // Sur un rang de piliers, les travées suivent les piliers.
                foreach ((bool alongX, double line) in _cuts)
                    if (alongX == h.AlongX && (Math.Abs(line - (h.AlongX ? h.Z0 : h.X0)) < 0.01 || Math.Abs(line - (h.AlongX ? h.Z1 : h.X1)) < 0.01))
                        foreach (DungeonBox p in Plan.Pillars)
                        {
                            if (Math.Abs((alongX ? p.Z : p.X) - line) > 0.6) continue;
                            double at = alongX ? p.X : p.Z;
                            if (at < from + 1 || at > to - 1) continue;
                            int near = h.Bays.Select((v, i) => (Math.Abs(v - at), i)).Skip(1).Take(Math.Max(1, h.Bays.Count - 2)).Min().i;
                            if (near > 0 && near < h.Bays.Count - 1) h.Bays[near] = at;
                        }
                h.Bays.Sort();
            }
            for (int i = 0; i < _halls.Count; i++)
                for (int j = i + 1; j < _halls.Count; j++)
                {
                    Hall a = _halls[i], b = _halls[j];
                    if (!(Opening(a, b) is (bool alongX, double line, double from, double to))) continue;
                    if (IsCut(alongX, line))
                    {
                        // Une arcade : un arc entre deux appuis.
                        var posts = new List<double> { from - Back, to + Back };
                        posts.AddRange(Plan.Pillars.Where(p => Math.Abs((alongX ? p.Z : p.X) - line) < 0.6).Select(p => alongX ? p.X : p.Z).Where(v => v > from + 0.6 && v < to - 0.6));
                        posts.Sort();
                        double top = Math.Min(a.Top, b.Top) - 0.35;
                        for (int k = 0; k + 1 < posts.Count; k++)
                        {
                            double half = (posts[k + 1] - posts[k]) / 2 - 0.22, spring = Math.Min(a.Spring, b.Spring);
                            var arch = new Barrel(!alongX, (posts[k] + posts[k + 1]) / 2, half, spring, Math.Min(top - spring, half * 0.95), line - Math.Max(a.Span, b.Span), line + Math.Max(a.Span, b.Span));
                            a.Barrels.Add(arch);
                            b.Barrels.Add(arch);
                        }
                        continue;
                    }
                    // Le berceau d'une salle qui s'ouvre par son bout entre dans la voisine, si celle-ci porte ses voûtes sur ce côté.
                    foreach ((Hall small, Hall large) in new[] { (a, b), (b, a) })
                        if (small.AlongX != alongX && large.AlongX == alongX && small.Top < large.Top - 0.2)
                        {
                            Barrel s = small.Barrels[0];
                            large.Barrels.Add(new Barrel(s.AlongX, s.Center, s.Half, s.Spring, s.Rise, line - large.Span / 2, line + large.Span / 2));
                        }
                }
        }

        private bool IsCut(bool alongX, double line) => _cuts.Any(c => c.AlongX == alongX && Math.Abs(c.Line - line) < 0.01);

        /// <summary>La plus petite des deux salles cède l'épaisseur du mur à l'autre.</summary>
        private static bool Yields(Hall a, Hall b) => a.Span * a.Length < b.Span * b.Length;

        private Hall? HallAt(double x, double z, double ease = 1e-6) => _halls.FirstOrDefault(h => h.Has(x, z, ease));

        /// <summary>Les travées des murs : pleines, à arcature, à niche, ou ouvertes sur une porte ou une galerie condamnée.</summary>
        private void Panels()
        {
            for (int n = 0; n < Plan.Edges.Count; n++)
            {
                DungeonEdge e = Plan.Edges[n];
                double dx = (e.Bx - e.Ax) / e.Length, dz = (e.Bz - e.Az) / e.Length;
                for (int hi = 0; hi < _halls.Count; hi++)
                {
                    Hall h = _halls[hi];
                    double a = dx != 0 ? h.X0 - e.Ax : h.Z0 - e.Az, b = dx != 0 ? h.X1 - e.Ax : h.Z1 - e.Az;
                    double u0 = Math.Max(0, a), u1 = Math.Min(e.Length, b);
                    if (u1 - u0 < 0.05 || !h.Has(e.Ax + dx * (u0 + u1) / 2 + e.Nx * 0.1, e.Az + dz * (u0 + u1) / 2 + e.Nz * 0.1, 0)) continue;
                    var cuts = new List<double> { u0 };
                    bool side = h.AlongX == (dx != 0);
                    if (side) cuts.AddRange(h.Bays.Select(v => v - (dx != 0 ? e.Ax : e.Az)).Where(v => v > u0 + 1.4 && v < u1 - 1.4));
                    else if (u1 - u0 > 9) for (int k = 1; k < 3; k++) cuts.Add(u0 + (u1 - u0) * k / 3);
                    cuts.Add(u1);
                    for (int k = 0; k + 1 < cuts.Count; k++) Fill(n, hi, e, cuts[k], cuts[k + 1], side);
                }
            }
            foreach (Panel p in _panels)
            {
                if (p.Filling == Filling.Plain) continue;
                DungeonEdge e = Plan.Edges[p.Edge];
                (double x, double z) = e.At(p.Middle);
                if (p.Sill < 0.1 && p.Filling != Filling.Blind && p.Filling != Filling.Pipe)
                    Niches.Add(new DungeonNiche(x, z, -e.Nx, -e.Nz, p.Half, p.Depth + _back[p.Edge], p.Spring + p.Half, p.Filling == Filling.Door || p.Filling == Filling.Day, p.Filling == Filling.Day));
            }
        }

        private void Fill(int edge, int hall, DungeonEdge e, double u0, double u1, bool side)
        {
            double wide = u1 - u0, spring = _halls[hall].Spring;
            var p = new Panel { Edge = edge, Hall = hall, U0 = u0, U1 = u1, Middle = (u0 + u1) / 2, Filling = Filling.Plain };
            foreach (DungeonDoor d in Plan.Doors)
            {
                double x = d.X + d.OutX * d.ToEdge, z = d.Z + d.OutZ * d.ToEdge, u = e.Ax != e.Bx ? x - e.Ax : z - e.Az;
                if (d.OutX != -e.Nx || d.OutZ != -e.Nz || Math.Abs(e.Ax != e.Bx ? z - e.Az : x - e.Ax) > 0.01 || u < u0 || u >= u1) continue;
                p.Filling = d.Door.Outside ? Filling.Day : Filling.Door;
                p.Half = d.Door.Outside ? 1.7 : 1.05;
                p.Spring = d.Door.Outside ? 2.0 : 1.75;
                p.Depth = Math.Min(d.Door.Outside ? 5.2 : 1.7, e.Outer ? 9 : e.Room + 1.2 - Back);
                p.Middle = Math.Max(u0 + p.Half + 0.1, Math.Min(u1 - p.Half - 0.1, u));
                _panels.Add(p);
                return;
            }
            double back = _back[edge];
            bool lamp = Lamps.Any(l => l.Mounted && Math.Abs((l.X - e.Ax) * e.Nx + (l.Z - e.Az) * e.Nz) < 0.3 && Within(e, l.X, l.Z, p.Middle, 1.5));
            if (wide > 2.6 && back > 0.1 && !lamp)
            {
                p.Half = Math.Min(wide / 2 - 0.62, _sewer ? 1.25 : 1.35);
                p.Spring = Math.Min(spring - 0.55, _sewer ? 1.25 : 1.75);
                double pick = Dice.Next();
                if (_sewer)
                {
                    if (e.Outer && pick < 0.38) { p.Filling = pick < 0.2 ? Filling.Barred : Filling.Fallen; p.Depth = Dice.Between(2.6, 4.2); p.Half = Math.Min(wide / 2 - 0.62, 1.55); p.Spring = 1.45; }
                    else if (pick < 0.78) { p.Filling = Filling.Pipe; p.Half = Dice.Between(0.34, 0.6); p.Spring = Dice.Between(0.9, 1.5); p.Depth = 0.9; }
                }
                else if (e.Outer && pick < 0.24) { p.Filling = pick < 0.14 ? Filling.Fallen : Filling.Barred; p.Depth = Dice.Between(2.2, 3.8); p.Spring = 1.7; }
                else if (pick < 0.62 && (e.Outer || e.Room > 0.95)) { p.Filling = pick < 0.44 ? Filling.Tomb : Filling.Bones; p.Sill = 0.46; p.Depth = e.Outer ? 1.05 : 0.62; }
                else { p.Filling = Filling.Blind; p.Depth = Math.Min(0.22, Math.Max(0.1, e.Room - back)); p.Sill = 0.46; }
            }
            else if (wide > 2.6 && back > 0.1 && !_sewer && !lamp)
            {
                p.Filling = Filling.Blind;
                p.Half = wide / 2 - 0.62;
                p.Spring = 1.75;
                p.Depth = 0.2;
                p.Sill = 0.46;
            }
            _panels.Add(p);
        }

        private static bool Within(DungeonEdge e, double x, double z, double u, double ease) => Math.Abs((e.Ax != e.Bx ? x - e.Ax : z - e.Az) - u) < ease;

        // --- Mesures ------------------------------------------------------------------------------------------------------------------------------------

        internal override double Ceiling(double x, double z)
        {
            foreach (DungeonNiche n in Niches)
                if (n.Distance(x, 0.5, z) < 0 && Plan.Rock(x, z) > 0) return n.Height;
            Hall? h = HallAt(x, z) ?? HallAt(x, z, Back + 0.05);
            return h?.Ceiling(x, z) ?? 3;
        }

        internal override double Wall(double x, double z)
        {
            double d = Plan.Rock(x, z) - Back;
            foreach (DungeonNiche n in Niches) d = Math.Min(d, n.Distance(x, 0.5, z));
            return d;
        }

        internal override DungeonGround Ground(double x, double z)
        {
            double wear = Ways.Wear(x, z), n = Cloud(x / 3.1, z / 3.1, 3, 81), rock = Plan.Rock(x, z);
            var g = new DungeonGround { Floor = 1, Tint = n + 0.6 * wear, Height = Relief(x, z, 0.018, 0.6) };
            double water = Water(x, z);
            if (_sewer)
            {
                // Le sol s'assombrit et brille vers l'eau ; la vase reste au pied des murs.
                double puddle = Step(0.2, 0.45, Cloud(x / 3.6, z / 3.6, 2, 83) - 0.3 * wear);
                g.Wet = Clamp01(0.42 + 0.5 * Math.Exp(-Math.Max(0, water) / 1.2) + 0.55 * puddle);
                g.Height -= 0.02 * puddle;
                g.Dirt = Clamp01(0.75 * Math.Exp(Math.Min(0, rock) / 0.8) + 0.45 * Step(0.1, 0.6, n) - 0.35 * wear + 0.4 * Math.Exp(-Math.Max(0, water) / 0.5));
                if (water < 0) { g.Wet = 1; g.Dirt = 1; }
            }
            else
            {
                double puddle = Step(0.42, 0.62, Cloud(x / 4.4, z / 4.4, 2, 84)) * (1 - wear);
                g.Wet = 0.14 + 0.35 * wear + 0.7 * puddle;
                g.Dirt = Clamp01(0.55 * Math.Exp(Math.Min(0, rock) / 0.6) + 0.35 * Step(0.15, 0.7, n) - 0.45 * wear);
            }
            return g;
        }

        // --- Construction -------------------------------------------------------------------------------------------------------------------------------

        internal override void Raise(ShellBuilder b)
        {
            foreach (Hall h in _halls) Vault(b, h);
            foreach (Hall h in _halls) Ribs(b, h);
            for (int i = 0; i < _halls.Count; i++)
                for (int j = i + 1; j < _halls.Count; j++) Tympanum(b, _halls[i], _halls[j]);
            foreach (Panel p in _panels) Panelled(b, p);
            foreach (DungeonLamp l in Lamps)
                if (l.Mounted && l.Flame) Support(b, l);
            if (_sewer) Curbs(b);
        }

        private ShellVertex Look(double x, double y, double z)
        {
            double n = Cloud(x / 4.3 + y * 0.13, z / 4.3 - y * 0.11, 2, 61);
            double foot = Math.Exp(-Math.Max(0, y) / 0.55);
            if (_sewer)
            {
                double line = 0.95 + 0.10 * Value(x / 1.1, z / 1.1, 62);
                double run = Step(0.45, 0.8, Value(x / 0.55, z / 0.55, 63)) * Clamp01((y - 0.4) / 1.5);
                return new ShellVertex { Wet = (float)Clamp01(y < line ? 0.9 : 0.3 + 0.6 * run), Dirt = (float)Clamp01((y < line ? 0.75 : 0.12) + 0.45 * run + 0.25 * n), Tint = (float)n };
            }
            return new ShellVertex { Wet = (float)Clamp01(0.10 + 0.35 * Step(0.35, 0.8, Value(x / 2.2, z / 2.2, 64)) + 0.25 * foot), Dirt = (float)Clamp01(0.10 + 0.55 * foot + 0.4 * Step(0.2, 0.7, n)), Tint = (float)n };
        }

        private int Put(ShellBuilder b, double x, double y, double z, double nx, double ny, double nz, double tx, double ty, double tz, double u, double v, float wood = 0, float extra = 0)
        {
            double long3 = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            nx /= long3;
            ny /= long3;
            nz /= long3;
            ShellVertex s = Look(x, y, z);
            s.X = (float)x;
            s.Y = (float)y;
            s.Z = (float)z;
            s.Nx = (float)nx;
            s.Ny = (float)ny;
            s.Nz = (float)nz;
            s.Tx = (float)tx;
            s.Ty = (float)ty;
            s.Tz = (float)tz;
            s.U = (float)u;
            s.V = (float)v;
            s.Wood = wood;
            s.Dirt = (float)Clamp01(s.Dirt + extra);
            return b.Add(s);
        }

        /// <summary>Débord réel : trois centimètres de plus que le nu du mur ; rien au droit d'une arcade, où les deux voûtes se rejoignent.</summary>
        private static double Over(Hall h, int side) => h.Ease[side] == 0 ? 0 : h.Ease[side] + 0.03;

        /// <summary>La voûte d'une salle : serrée près des naissances, une rangée tous les 50 cm environ.</summary>
        private void Vault(ShellBuilder b, Hall h)
        {
            double c = h.AlongX ? (h.Z0 + h.Z1) / 2 : (h.X0 + h.X1) / 2, half = h.Span / 2 + (h.Passage ? 0.04 : Back) + 0.03;
            double left = h.Span / 2 + Over(h, h.AlongX ? 2 : 0), right = h.Span / 2 + Over(h, h.AlongX ? 3 : 1);
            double from = (h.AlongX ? h.X0 : h.Z0) - Over(h, h.AlongX ? 0 : 2), to = (h.AlongX ? h.X1 : h.Z1) + Over(h, h.AlongX ? 1 : 3);
            int rows = Math.Max(1, (int)Math.Ceiling((to - from) / 0.5)), cols = h.Passage ? 18 : Math.Max(14, (int)Math.Ceiling(half * 2 / 0.62));
            var before = new int[cols + 1];
            var row = new int[cols + 1];
            for (int r = 0; r <= rows; r++)
            {
                double along = from + (to - from) * r / rows, arc = 0, py = 0, pa = 0;
                for (int k = 0; k <= cols; k++)
                {
                    double across = Math.Max(-left, Math.Min(right, -half * Math.Cos(Math.PI * k / cols))), x = h.AlongX ? along : c + across, z = h.AlongX ? c + across : along;
                    double y = h.Ceiling(x, z), t = across / half, flat = h.Spring + h.Rise * Math.Sqrt(Math.Max(0, 1 - t * t));
                    if (k > 0) arc += Math.Sqrt((across - pa) * (across - pa) + (flat - py) * (flat - py));
                    pa = across;
                    py = flat;
                    const double e = 0.12;
                    double sx = (h.Ceiling(x + e, z) - h.Ceiling(x - e, z)) / (2 * e), sz = (h.Ceiling(x, z + e) - h.Ceiling(x, z - e)) / (2 * e);
                    sx = Math.Max(-6, Math.Min(6, sx));
                    sz = Math.Max(-6, Math.Min(6, sz));
                    double l = Math.Sqrt(sx * sx + sz * sz + 1);
                    row[k] = Put(b, x, y, z, sx / l, -1 / l, sz / l, h.AlongX ? 1 : 0, 0, h.AlongX ? 0 : 1, along, h.Spring + arc);
                    if (r > 0 && k > 0) b.Quad(before[k - 1], row[k - 1], row[k], before[k]);
                }
                (before, row) = (row, before);
            }
        }

        private bool Held(double x, double z) => Plan.Rock(x, z) > -0.05 || Plan.Pillars.Any(p => p.Distance(x, z) < 0.5);

        /// <summary>Les arcs doubleaux, là où leurs deux pieds portent sur un mur ou un pilier.</summary>
        private void Ribs(ShellBuilder b, Hall h)
        {
            if (h.Passage) return;
            double c = h.AlongX ? (h.Z0 + h.Z1) / 2 : (h.X0 + h.X1) / 2, half = h.Span / 2 + 0.02, wide = _sewer ? 0.62 : 0.56, thick = _sewer ? 0.24 : 0.34;
            int n = Math.Max(12, (int)(h.Span * 1.3));
            for (int k = 0; k < h.Bays.Count; k++)
            {
                double at = h.Bays[k];
                if (k == 0) at += wide / 2 - Back;
                if (k == h.Bays.Count - 1) at -= wide / 2 - Back;
                (double X, double Z) P(double across) => h.AlongX ? (at, c + across) : (c + across, at);
                if (!Held(P(-half).X, P(-half).Z) || !Held(P(half).X, P(half).Z)) continue;
                double ax = h.AlongX ? 1 : 0, az = h.AlongX ? 0 : 1;
                int[] last = Array.Empty<int>();
                double arc = 0;
                for (int i = 0; i <= n; i++)
                {
                    double t = Math.PI * i / n, across = -half * Math.Cos(t), y = h.Spring + h.Rise * Math.Sin(t);
                    double tx = half * Math.Sin(t), ty = h.Rise * Math.Cos(t), l = Math.Sqrt(tx * tx + ty * ty);
                    double inX = -(-ty) / l, inY = -tx / l;   // vers le vide, dans le plan de l'arc
                    double inner = across + (across > 0 ? -1 : 1) * Math.Abs(ty / l) * thick, innerY = y - Math.Abs(tx / l) * thick;
                    if (i > 0) arc += Math.Sqrt(Math.Pow(half * (Math.Cos(t) - Math.Cos(Math.PI * (i - 1) / n)), 2) + Math.Pow(h.Rise * (Math.Sin(t) - Math.Sin(Math.PI * (i - 1) / n)), 2));
                    var ring = new int[8];
                    (double X, double Z) o = P(across), q = P(inner);
                    double nx = h.AlongX ? 0 : (across > 0 ? -1 : 1) * Math.Abs(ty / l), nz = h.AlongX ? (across > 0 ? -1 : 1) * Math.Abs(ty / l) : 0, ny = -Math.Abs(tx / l);
                    double sx = h.AlongX ? 0 : tx / l, sz = h.AlongX ? tx / l : 0, sy = ty / l, w = wide / 2;
                    ring[0] = Put(b, q.X - ax * w, innerY, q.Z - az * w, nx, ny, nz, sx, sy, sz, arc, 0);
                    ring[1] = Put(b, q.X + ax * w, innerY, q.Z + az * w, nx, ny, nz, sx, sy, sz, arc, wide);
                    ring[2] = Put(b, o.X - ax * w, y + 0.12, o.Z - az * w, -ax, 0, -az, sx, sy, sz, arc, 0);
                    ring[3] = Put(b, q.X - ax * w, innerY, q.Z - az * w, -ax, 0, -az, sx, sy, sz, arc, thick);
                    ring[4] = Put(b, q.X + ax * w, innerY, q.Z + az * w, ax, 0, az, sx, sy, sz, arc, 0);
                    ring[5] = Put(b, o.X + ax * w, y + 0.12, o.Z + az * w, ax, 0, az, sx, sy, sz, arc, thick);
                    if (i > 0)
                    {
                        b.Quad(last[0], ring[0], ring[1], last[1]);
                        b.Quad(last[2], ring[2], ring[3], last[3]);
                        b.Quad(last[4], ring[4], ring[5], last[5]);
                    }
                    last = ring;
                }
            }
        }

        /// <summary>Le mur au-dessus d'une ouverture, quand les deux voûtes ne sont pas à la même hauteur.</summary>
        private void Tympanum(ShellBuilder b, Hall a, Hall o)
        {
            if (!(Opening(a, o) is (bool alongX, double line, double from, double to))) return;
            Hall small = Yields(a, o) ? a : o;
            if (!IsCut(alongX, line))
            {
                // Au nu du mur de la grande salle, sur toute la largeur de la petite, débords compris.
                line += Back * ((alongX ? small.Z0 : small.X0) >= line - 1e-6 ? 1 : -1);
                from -= Math.Max(0, small.Ease[alongX ? 0 : 2]);
                to += Math.Max(0, small.Ease[alongX ? 1 : 3]);
            }
            // De chaque côté, un mur du bord de l'autre voûte jusqu'au-dessus de la sienne : la sienne cache ce qui est de trop.
            foreach ((Hall mine, Hall other) in new[] { (a, o), (o, a) })
            {
                double way = (alongX ? mine.Z0 + mine.Z1 : mine.X0 + mine.X1) / 2 > line ? 1 : -1, top = _lid;
                double nx = alongX ? 0 : way, nz = alongX ? way : 0, tx = alongX ? 1 : 0, tz = alongX ? 0 : 1;
                int n = Math.Max(2, (int)Math.Ceiling((to - from) / 0.5)), p = -1, q = -1, r = -1;
                for (int i = 0; i <= n; i++)
                {
                    double u = from + (to - from) * i / n, x = alongX ? u : line, z = alongX ? line : u, y0 = other.Ceiling(x, z), y1 = Math.Max(y0, Math.Min(top, mine.Ceiling(x, z)));
                    int e = Put(b, x, y0 - 0.05, z, nx, 0, nz, tx, 0, tz, u, y0), f = Put(b, x, y1, z, nx, 0, nz, tx, 0, tz, u, y1), g = Put(b, x, Math.Max(y1, top), z, nx, 0, nz, tx, 0, tz, u, top);
                    if (i > 0)
                    {
                        b.Quad(p, e, f, q);
                        b.Quad(q, f, g, r);
                    }
                    p = e;
                    q = f;
                    r = g;
                }
            }
        }

        /// <summary>Un point d'un pan : <paramref name="u"/> m le long du bord, <paramref name="deep"/> m derrière lui.</summary>
        private static (double X, double Z) At(DungeonEdge e, double u, double deep)
        {
            double l = e.Length;
            return (e.Ax + (e.Bx - e.Ax) / l * u - e.Nx * deep, e.Az + (e.Bz - e.Az) / l * u - e.Nz * deep);
        }

        private void Panelled(ShellBuilder b, Panel p)
        {
            DungeonEdge e = Plan.Edges[p.Edge];
            Hall h = _halls[p.Hall];
            double back = _back[p.Edge], dx = (e.Bx - e.Ax) / e.Length, dz = (e.Bz - e.Az) / e.Length;
            double u0 = p.U0 < 0.01 ? _ends[p.Edge, 0] * 1.0 : p.U0, u1 = p.U1 > e.Length - 0.01 ? e.Length + _ends[p.Edge, 1] : p.U1;
            bool arch = p.Filling != Filling.Plain && p.Filling != Filling.Pipe;
            // Colonnes du mur : un pas de 60 cm, et le tracé de l'arc.
            var cols = new List<double>();
            int n = Math.Max(1, (int)Math.Ceiling((u1 - u0) / 0.6));
            for (int i = 0; i <= n; i++)
            {
                double u = u0 + (u1 - u0) * i / n;
                if (!arch || i == 0 || i == n || Math.Abs(u - p.Middle) > p.Half + 0.12) cols.Add(u);
            }
            const int parts = 10;
            if (arch) for (int i = 0; i <= parts; i++) cols.Add(p.Middle - p.Half * Math.Cos(Math.PI * i / parts));
            cols.Sort();
            double Top(double u)
            {
                (double x, double z) = At(e, u, back);
                double v = Math.Max(0, Math.Min(1, (u - p.U0) / (p.U1 - p.U0))), inner = p.U0 + 0.02 + v * (p.U1 - p.U0 - 0.04);
                (double ix, double iz) = At(e, inner, 0.02);
                return Math.Max(h.Ceiling(x, z), h.AlongX == (dx != 0) ? h.Ceiling(x, z) : h.Ceiling(ix, iz)) + 0.06;
            }
            for (int i = 0; i + 1 < cols.Count; i++)
            {
                double a = cols[i], c = cols[i + 1], m = (a + c) / 2;
                bool over = arch && Math.Abs(m - p.Middle) < p.Half;
                Strip(b, e, a, c, back, over ? p.Arch(a) : -0.1, over ? p.Arch(c) : -0.1, Top(a), Top(c));
                Strip(b, e, a, c, back, Top(a), Top(c), _lid, _lid, 1);   // derrière la voûte : aucun jour au raccord
                if (over && p.Sill > 0) Strip(b, e, a, c, back, -0.1, -0.1, p.Sill, p.Sill);
            }
            if (arch) Niche(b, e, p, back);
            if (p.Filling == Filling.Pipe) Pipe(b, e, p, back);
            if (back < 0.1) return;
            // Pilastres aux deux bouts, banc entre eux, moulure à la naissance de la voûte.
            foreach (double u in new[] { p.U0, p.U1 })
            {
                bool edgeEnd = u < 0.01 || u > e.Length - 0.01;
                if (!edgeEnd && u == p.U0) continue;   // le pilastre commun est posé par le pan d'avant
                double w = 0.31, at = edgeEnd ? (u < 0.01 ? w : e.Length - w) : u;
                // Au coin sortant d'une paroi, la moulure ne dépasse pas dans l'aire.
                double lo = _ends[p.Edge, 0] > 0 ? 0.01 : -1, hi = _ends[p.Edge, 1] < 0 ? e.Length - 0.01 : e.Length + 1;
                Block(b, e, Math.Max(lo, at - w), Math.Min(hi, at + w), 0.02, back + 0.02, -0.1, h.Spring - 0.26);
                Block(b, e, Math.Max(lo, at - w - 0.07), Math.Min(hi, at + w + 0.07), 0.005, back + 0.02, -0.1, 0.34);
                Block(b, e, Math.Max(lo, at - w - 0.09), Math.Min(hi, at + w + 0.09), 0.005, back + 0.02, h.Spring - 0.28, h.Spring + 0.02);
            }
            bool gap = arch && p.Sill <= 0;
            double from = p.U0 + 0.3, to = p.U1 - 0.3, seat = _sewer ? 0.24 : 0.42;
            foreach ((double s, double t) in gap ? new[] { (from, p.Middle - p.Half - 0.12), (p.Middle + p.Half + 0.12, to) } : new[] { (from, to) })
            {
                if (t - s < 0.3) continue;
                Block(b, e, s, t, 0.03, back + 0.02, -0.1, seat - 0.09);
                Block(b, e, s, t, 0.008, back + 0.02, seat - 0.10, seat);
            }
            if (h.AlongX == (dx != 0)) Block(b, e, p.U0 + 0.3, p.U1 - 0.3, back - 0.10, back + 0.02, h.Spring - 0.16, h.Spring);
        }

        /// <summary>Une bande de mur entre deux colonnes, coupée tous les 70 cm pour la lumière.</summary>
        private void Strip(ShellBuilder b, DungeonEdge e, double a, double c, double deep, double low0, double low1, double top0, double top1, int rows = 0)
        {
            (double ax, double az) = At(e, a, deep);
            (double cx, double cz) = At(e, c, deep);
            double dx = (e.Bx - e.Ax) / e.Length, dz = (e.Bz - e.Az) / e.Length;
            double wa = e.Ax != e.Bx ? ax : az, wc = e.Ax != e.Bx ? cx : cz;
            int n = rows > 0 ? rows : Math.Max(1, (int)Math.Ceiling(Math.Max(top0 - low0, top1 - low1) / 0.7)), p = -1, q = -1;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, y0 = Mix(low0, top0, t), y1 = Mix(low1, top1, t);
                int r = Put(b, ax, y0, az, e.Nx, 0, e.Nz, Math.Abs(dx), 0, Math.Abs(dz), wa, y0), s = Put(b, cx, y1, cz, e.Nx, 0, e.Nz, Math.Abs(dx), 0, Math.Abs(dz), wc, y1);
                if (i > 0) b.Quad(p, q, s, r);
                p = r;
                q = s;
            }
        }

        /// <summary>L'intérieur d'une niche : ébrasement, fond, intrados, claveaux ; puis ce qu'elle contient.</summary>
        private void Niche(ShellBuilder b, DungeonEdge e, Panel p, double back)
        {
            const int parts = 10;
            double floor = p.Sill > 0 ? p.Sill : -0.1, end = back + p.Depth;
            double dx = Math.Abs(e.Bx - e.Ax) / e.Length, dz = Math.Abs(e.Bz - e.Az) / e.Length;
            var line = new List<(double U, double Y)> { (p.Middle - p.Half, floor), (p.Middle - p.Half, Mix(floor, p.Spring, 0.5)) };
            for (int i = 0; i <= parts; i++)
            {
                double u = p.Middle - p.Half * Math.Cos(Math.PI * i / parts);
                line.Add((u, p.Arch(u)));
            }
            line.Add((p.Middle + p.Half, Mix(floor, p.Spring, 0.5)));
            line.Add((p.Middle + p.Half, floor));
            int deep = Math.Max(1, (int)Math.Ceiling(p.Depth / 0.8));
            double arc = 0;
            var last = new int[deep + 1];
            for (int i = 0; i < line.Count; i++)
            {
                (double u, double y) = line[i];
                (double pu, double py) = line[Math.Max(0, i - 1)];
                (double nu, double ny) = line[Math.Min(line.Count - 1, i + 1)];
                arc += Math.Sqrt((u - pu) * (u - pu) + (y - py) * (y - py));
                double tu = nu - pu, ty = ny - py, l = Math.Sqrt(tu * tu + ty * ty) + 1e-9, inU = ty / l, inY = -tu / l;
                double ex = (e.Bx - e.Ax) / e.Length, ez = (e.Bz - e.Az) / e.Length;
                for (int k = 0; k <= deep; k++)
                {
                    double d = back + p.Depth * k / deep;
                    (double x, double z) = At(e, u, d);
                    int v = Put(b, x, y, z, ex * inU, inY, ez * inU, Math.Abs(e.Nx), 0, Math.Abs(e.Nz), d, arc);
                    if (i > 0 && k > 0) b.Quad(last[k - 1], last[k], v, v - 1);
                    if (k > 0) last[k - 1] = v - 1;
                    if (k == deep) last[k] = v;
                }
            }
            // Le fond, par bandes.
            float dark = p.Depth > 2 ? 0.5f : 0.15f;
            for (int i = 0; i < parts; i++)
            {
                double a = p.Middle - p.Half * Math.Cos(Math.PI * i / parts), c = p.Middle - p.Half * Math.Cos(Math.PI * (i + 1) / parts);
                (double ax, double az) = At(e, a, end);
                (double cx, double cz) = At(e, c, end);
                int m = 3, f = -1, g = -1;
                for (int k = 0; k <= m; k++)
                {
                    double y0 = Mix(floor, p.Arch(a), (double)k / m), y1 = Mix(floor, p.Arch(c), (double)k / m);
                    int r = Put(b, ax, y0, az, e.Nx, 0, e.Nz, dx, 0, dz, a, y0, 0, dark), s = Put(b, cx, y1, cz, e.Nx, 0, e.Nz, dx, 0, dz, c, y1, 0, dark);
                    if (k > 0) b.Quad(f, g, s, r);
                    f = r;
                    g = s;
                }
            }
            if (p.Sill > 0)
            {
                // L'appui de la niche.
                (double ax, double az) = At(e, p.Middle - p.Half, back - 0.02);
                (double cx, double cz) = At(e, p.Middle + p.Half, end);
                Slab(b, Math.Min(ax, cx), Math.Min(az, cz), Math.Max(ax, cx), Math.Max(az, cz), p.Sill);
            }
            // Claveaux : un bandeau en léger relief autour de l'arc.
            double ring = Math.Max(0.05, Math.Min(_sewer ? 0.30 : 0.34, Math.Min(p.Middle - p.U0, p.U1 - p.Middle) - p.Half - 0.02)), proud = Math.Max(0.02, back - 0.06);
            int ia = -1, ib = -1, ic = -1, id = -1;
            for (int i = 0; i <= parts; i++)
            {
                double t = Math.PI * i / parts, cu = -Math.Cos(t), sy = Math.Sin(t) * 0.92;
                double u = p.Middle + cu * p.Half, y = p.Spring + sy * p.Half, uo = p.Middle + cu * (p.Half + ring), yo = p.Spring + sy * (p.Half + ring);
                (double x, double z) = At(e, u, proud);
                (double xo, double zo) = At(e, uo, proud);
                (double xb, double zb) = At(e, uo, back + 0.01);
                double way = p.Half * t, sx = dx * Math.Sin(t), sz = dz * Math.Sin(t), sv = -cu;
                int q = Put(b, x, y, z, e.Nx, 0, e.Nz, sx, sv, sz, way * 1.6, 0), r = Put(b, xo, yo, zo, e.Nx, 0, e.Nz, sx, sv, sz, way * 1.6, ring);
                double ex = (e.Bx - e.Ax) / e.Length, ez = (e.Bz - e.Az) / e.Length;
                // V3.28.2 : la tranche du bandeau regarde à moitié la salle, comme une arête usée : à l'équerre, elle faisait un trait noir autour de chaque arc.
                double bx = ex * cu + e.Nx * 1.3, bz = ez * cu + e.Nz * 1.3;
                int s = Put(b, xo, yo, zo, bx, sy, bz, sx, sv, sz, way * 1.6, 0), w = Put(b, xb, yo, zb, bx, sy, bz, sx, sv, sz, way * 1.6, 0.1);
                if (i > 0)
                {
                    b.Quad(ia, ib, r, q);
                    b.Quad(ic, id, w, s);
                }
                ia = q;
                ib = r;
                ic = s;
                id = w;
            }
            Contents(b, e, p, back, floor);
        }

        private void Contents(ShellBuilder b, DungeonEdge e, Panel p, double back, double floor)
        {
            switch (p.Filling)
            {
                case Filling.Tomb:
                    double w = p.Half - 0.14;
                    Block(b, e, p.Middle - w, p.Middle + w, back + 0.12, back + p.Depth - 0.04, p.Sill, p.Sill + 0.42);
                    Block(b, e, p.Middle - w - 0.06, p.Middle + w + 0.06, back + 0.05, back + p.Depth - 0.02, p.Sill + 0.42, p.Sill + 0.54);
                    break;
                case Filling.Bones:
                    for (int shelf = 0; shelf < 3; shelf++)
                    {
                        double y = p.Sill + 0.02 + shelf * 0.62;
                        if (y + 0.4 > p.Spring + p.Half * 0.7) break;
                        if (shelf > 0) Block(b, e, p.Middle - p.Half, p.Middle + p.Half, back + 0.06, back + p.Depth, y - 0.09, y);
                        double wide = y > p.Spring ? p.Half * 0.72 : p.Half - 0.14;
                        for (double u = -wide; u < wide; u += 0.23)
                        {
                            (double x, double z) = At(e, p.Middle + u + 0.03 * Dice.Next(), back + 0.20 + 0.06 * Dice.Next());
                            Skull(b, x, y + 0.10, z);
                        }
                    }
                    break;
                case Filling.Fallen:
                    for (int i = 0; i < 26; i++)
                    {
                        double l = Dice.Between(0.55, p.Depth - 0.3), r = Dice.Between(0.18, 0.52), u = (Dice.Next() * 2 - 1) * (p.Half - 0.25);
                        (double x, double z) = At(e, p.Middle + u, back + l);
                        Boulder(b, x, Dice.Next() * 0.62 * l - 0.05, z, r, 0.8, 0.35f, _sewer ? 0.6f : 0.15f);
                    }
                    break;
                case Filling.Barred:
                    for (int i = 0; i <= 6; i++)
                    {
                        double u = p.Middle + (i / 3.0 - 1) * (p.Half - 0.08);
                        (double x, double z) = At(e, u, back + 0.22);
                        Beam(b, x, floor, z, x, p.Arch(u), z, 0.045, 0.045, 0.5f, 0.7f);
                    }
                    foreach (double y in new[] { 0.6, 1.5 })
                    {
                        (double ax, double az) = At(e, p.Middle - p.Half, back + 0.22);
                        (double cx, double cz) = At(e, p.Middle + p.Half, back + 0.22);
                        Beam(b, ax, y, az, cx, y, cz, 0.05, 0.07, 0.5f, 0.7f);
                    }
                    break;
                case Filling.Day:
                    // L'escalier qui remonte au jour, une marche tous les 34 cm.
                    int steps = (int)((p.Depth - 0.9) / 0.34);
                    for (int i = 0; i < steps; i++) Block(b, e, p.Middle - p.Half, p.Middle + p.Half, back + 0.8 + i * 0.34, back + p.Depth, i * 0.17 - 0.1, (i + 1) * 0.17);
                    break;
            }
        }

        private void Skull(ShellBuilder b, double x, double y, double z)
        {
            int first = b.Vertices.Count;
            Boulder(b, x, y, z, 0.105, 1.05, 0.05f);
            for (int i = first; i < b.Vertices.Count; i++)
            {
                ShellVertex v = b.Vertices[i];
                v.Tint = 2.2f;   // os : bien plus clair que la pierre
                b.Vertices[i] = v;
            }
        }

        /// <summary>Une bouche de tuyau de terre cuite, noire dedans, et la coulure dessous.</summary>
        private void Pipe(ShellBuilder b, DungeonEdge e, Panel p, double back)
        {
            const int sides = 14;
            double ex = (e.Bx - e.Ax) / e.Length, ez = (e.Bz - e.Az) / e.Length, r = p.Half, y0 = p.Spring + 0.3;
            var ring = new int[sides + 1, 5];
            for (int s = 0; s <= sides; s++)
            {
                double a = 2 * Math.PI * s / sides, c = Math.Cos(a), q = Math.Sin(a);
                int P(double radius, double deep, double inward, double front, float dirt)
                {
                    (double x, double z) = At(e, p.Middle + c * radius, deep);
                    double l = Math.Sqrt(inward * inward + front * front);
                    return Put(b, x, y0 + q * radius, z, (ex * c * inward + e.Nx * front) / l, q * inward / l, (ez * c * inward + e.Nz * front) / l, Math.Abs(e.Nx), 0, Math.Abs(e.Nz), deep, a * r, 0, dirt);
                }
                ring[s, 0] = P(r + 0.12, back + 0.01, 1, 0.2, 0.2f);
                ring[s, 1] = P(r + 0.12, 0.12, 1, 0.8, 0.2f);
                ring[s, 2] = P(r, 0.12, -0.6, 0.8, 0.5f);
                ring[s, 3] = P(r, back + 0.5, -1, 0, 1f);
                ring[s, 4] = P(0.02, back + 0.52, 0, 1, 1f);
                if (s > 0) for (int k = 0; k < 4; k++) b.Quad(ring[s - 1, k], ring[s - 1, k + 1], ring[s, k + 1], ring[s, k]);
            }
            // La coulure : une bande de mur noire et mouillée sous la bouche.
            for (int i = 0; i < 3; i++)
            {
                double w = r * (0.55 - 0.1 * i), y1 = y0 - r - 0.02, u = p.Middle + (i - 1) * r * 0.5;
                int first = b.Vertices.Count;
                Strip(b, e, u - w / 2, u + w / 2, back - 0.012 - 0.004 * i, 0.2, 0.2, y1, y1);
                for (int v = first; v < b.Vertices.Count; v++)
                {
                    ShellVertex s = b.Vertices[v];
                    s.Wet = 1;
                    s.Dirt = 1;
                    s.Tint -= 0.6f;
                    b.Vertices[v] = s;
                }
            }
        }

        /// <summary>Un bloc droit contre un pan, de <paramref name="d0"/> à <paramref name="d1"/> m derrière le bord ; sans dos ni dessous.</summary>
        private void Block(ShellBuilder b, DungeonEdge e, double a, double c, double d0, double d1, double y0, double y1)
        {
            double ex = (e.Bx - e.Ax) / e.Length, ez = (e.Bz - e.Az) / e.Length, ax = Math.Abs(ex), az = Math.Abs(ez);
            int first = b.Vertices.Count;
            void Face(double u0, double e0, double u1, double e1, double nx, double nz, double tx, double tz)
            {
                double wide = Math.Max(Math.Abs(u1 - u0), Math.Abs(e1 - e0));
                int cols = Math.Max(1, (int)Math.Ceiling(wide / 1.2)), rows = Math.Max(1, (int)Math.Ceiling((y1 - y0) / 0.9));
                var grid = new int[cols + 1, rows + 1];
                for (int i = 0; i <= cols; i++)
                    for (int j = 0; j <= rows; j++)
                    {
                        double u = Mix(u0, u1, (double)i / cols), d = Mix(e0, e1, (double)i / cols), y = Mix(y0, y1, (double)j / rows);
                        (double x, double z) = At(e, u, d);
                        grid[i, j] = Put(b, x, y, z, nx, 0, nz, tx, 0, tz, tx != 0 ? x : z, y);
                        if (i > 0 && j > 0) b.Quad(grid[i - 1, j - 1], grid[i, j - 1], grid[i, j], grid[i - 1, j]);
                    }
            }
            Face(a, d0, c, d0, e.Nx, e.Nz, ax, az);
            if (d1 - d0 > 0.015)
            {
                Face(a, d1, a, d0, -ex, -ez, Math.Abs(e.Nx), Math.Abs(e.Nz));
                Face(c, d0, c, d1, ex, ez, Math.Abs(e.Nx), Math.Abs(e.Nz));
                foreach (bool over in new[] { true, false })
                {
                    if (!over && y0 < 1.5) continue;
                    int cols = Math.Max(1, (int)Math.Ceiling((c - a) / 1.2)), p = -1, q = -1;
                    for (int i = 0; i <= cols; i++)
                    {
                        double u = Mix(a, c, (double)i / cols), y = over ? y1 : y0;
                        (double x, double z) = At(e, u, d0);
                        (double bx, double bz) = At(e, u, d1);
                        int r = Put(b, x, y, z, 0, over ? 1 : -1, 0, ax, 0, az, ax != 0 ? x : z, d0), s = Put(b, bx, y, bz, 0, over ? 1 : -1, 0, ax, 0, az, ax != 0 ? x : z, d1);
                        if (i > 0) b.Quad(p, r, s, q);
                        p = r;
                        q = s;
                    }
                }
            }
            // Pierre d'une autre taille : un peu plus claire, le pilastre se détache du mur.
            for (int i = first; i < b.Vertices.Count; i++)
            {
                ShellVertex v = b.Vertices[i];
                v.Tint += 0.9f;
                v.Dirt *= 0.75f;
                b.Vertices[i] = v;
            }
        }

        private void Slab(ShellBuilder b, double x0, double z0, double x1, double z1, double y)
        {
            int p = Put(b, x0, y, z0, 0, 1, 0, 1, 0, 0, x0, z0), q = Put(b, x1, y, z0, 0, 1, 0, 1, 0, 0, x1, z0), r = Put(b, x1, y, z1, 0, 1, 0, 1, 0, 0, x1, z1), s = Put(b, x0, y, z1, 0, 1, 0, 1, 0, 0, x0, z1);
            b.Quad(p, q, r, s);
        }

        /// <summary>La margelle de pierre au ras du sol, autour de l'eau : dans l'emprise de l'eau, jamais sur le trottoir.</summary>
        private void Curbs(ShellBuilder b)
        {
            foreach (DungeonBox w in Plan.Waters)
            {
                foreach ((double x0, double z0, double x1, double z1, double nx, double nz) in new[]
                         {
                             (w.X0, w.Z0, w.X1, w.Z0, 0.0, -1.0), (w.X0, w.Z1, w.X1, w.Z1, 0.0, 1.0), (w.X0, w.Z0, w.X0, w.Z1, -1.0, 0.0), (w.X1, w.Z0, w.X1, w.Z1, 1.0, 0.0),
                         })
                {
                    if (Plan.Rock(x0 + (x1 - x0) / 2 + nx * 0.2, z0 + (z1 - z0) / 2 + nz * 0.2) > 0) continue;
                    // Vu du trottoir : la face tournée vers lui, puis vers l'eau.
                    Block(b, new DungeonEdge(x0, z0, x1, z1, nx, nz, 1, false), 0, Math.Abs(x1 - x0) + Math.Abs(z1 - z0), 0.01, 0.34, -0.6, 0.07);
                    Block(b, new DungeonEdge(x0 - nx * 0.34, z0 - nz * 0.34, x1 - nx * 0.34, z1 - nz * 0.34, -nx, -nz, 1, false), 0, Math.Abs(x1 - x0) + Math.Abs(z1 - z0), 0.0, 0.012, -0.6, 0.07);
                }
            }
        }

        /// <summary>Un pilier : base, fût, chapiteau jusqu'à la retombée des voûtes (crypte) ; pile de brique et sommier de pierre (égouts).</summary>
        internal override void Pillar(ShellBuilder b, DungeonBox p)
        {
            double half = Math.Min(p.Width, p.Depth) / 2, top = Ceiling(p.X, p.Z) + 0.1;
            var side = new DungeonEdge(p.X0, p.Z0, p.X1, p.Z0, 0, -1, 1, false);
            void Post(double r, double y0, double y1)
            {
                foreach ((double nx, double nz) in new[] { (0.0, -1.0), (0.0, 1.0), (-1.0, 0.0), (1.0, 0.0) })
                {
                    DungeonEdge e = nx == 0 ? new DungeonEdge(p.X - r, p.Z + nz * r, p.X + r, p.Z + nz * r, nx, nz, 1, false) : new DungeonEdge(p.X + nx * r, p.Z - r, p.X + nx * r, p.Z + r, nx, nz, 1, false);
                    Block(b, e, 0, 2 * r, 0, 0.012, y0, y1);
                }
                Slab(b, p.X - r, p.Z - r, p.X + r, p.Z + r, y1);
                int first = b.Vertices.Count;
                Slab(b, p.X - r, p.Z - r, p.X + r, p.Z + r, y0);
                for (int i = first; i < b.Vertices.Count; i++)
                {
                    ShellVertex v = b.Vertices[i];
                    v.Ny = -1;
                    b.Vertices[i] = v;
                }
                b.Triangles.RemoveRange(b.Triangles.Count - 6, 6);
                b.Quad(first, first + 1, first + 2, first + 3);
            }
            if (_sewer)
            {
                Post(half * 0.98, -0.1, 0.42);
                Post(half * 0.86, 0.42, top - 0.62);
                Post(half * 1.12, top - 0.62, top - 0.34);
                Post(half * 1.40, top - 0.34, top + 0.1);
                return;
            }
            Post(half * 0.97, -0.1, 0.24);
            double neck = top - 0.95;
            var rings = new List<(double, double)> { (0.24, half * 0.95), (0.33, half * 0.98), (0.40, half * 0.88), (0.44, half * 0.80), (0.50, half * 0.86), (0.56, half * 0.76) };
            for (double y = 1.3; y < neck - 0.4; y += 0.8) rings.Add((y, half * 0.72));
            rings.AddRange(new[] { (neck - 0.06, half * 0.70), (neck, half * 0.84), (neck + 0.07, half * 0.74), (neck + 0.38, half * 0.98), (neck + 0.62, half * 1.5) });
            Lathe(b, p.X, p.Z, rings, 16, 0, true, new ShellVertex { Wet = 0.15f, Dirt = 0.2f, Tint = 0.2f });
            Post(half * 1.55, neck + 0.62, top + 0.1);
        }
    }
}
