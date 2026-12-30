using System;
using System.Collections.Generic;
using System.Linq;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : les galeries du Seuil : tout y est fait de prismes de basalte, comme une coulée refroidie. Le sol, les murs en gradins, la voûte de prismes
    /// pendants sont les cellules d'un même pavage ; ses arêtes tombent exactement sur les bords de l'aire, des parois et du gouffre, qui n'ont donc pas
    /// besoin d'autre raccord. Le violet du Seuil luit dans les joints.
    /// </summary>
    internal sealed class DungeonPrisms : DungeonForm
    {
        private const double Side = 1.12, Pair = 0.46, Depth = 5.5;

        private sealed class Prism
        {
            internal double X, Z, Floor, Ceiling, Tint, Glow;
            internal bool Solid, Walk, Pit;
            internal readonly List<(double X, double Z, int Next)> Rim = new List<(double, double, int)>();
        }

        private readonly List<Prism> _prisms = new List<Prism>();
        private readonly Dictionary<(int, int), List<int>> _near = new Dictionary<(int, int), List<int>>();
        private readonly double _x0, _z0, _x1, _z1;

        internal DungeonPrisms(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps) : base(plan, lamps)
        {
            Dig(15, 1.6, 3.6, 3.2);
            _x0 = plan.X0 - Reach;
            _z0 = plan.Z0 - Reach;
            _x1 = plan.X1 + Reach;
            _z1 = plan.Z1 + Reach;
            Seeds();
            Cells();
        }

        // --- Le pavage --------------------------------------------------------------------------------------------------------------------------------

        private void Seeds()
        {
            var lines = Plan.Edges.Select(e => (e.Ax, e.Az, e.Bx, e.Bz)).ToList();
            foreach (DungeonBox c in Plan.Chasms)
            {
                lines.Add((c.X0, c.Z0, c.X1, c.Z0));
                lines.Add((c.X0, c.Z1, c.X1, c.Z1));
                lines.Add((c.X0, c.Z0, c.X0, c.Z1));
                lines.Add((c.X1, c.Z0, c.X1, c.Z1));
            }
            var corners = new HashSet<(double, double)>();
            foreach ((double ax, double az, double bx, double bz) in lines)
            {
                corners.Add((Math.Round(ax, 3), Math.Round(az, 3)));
                corners.Add((Math.Round(bx, 3), Math.Round(bz, 3)));
            }
            foreach ((double x, double z) in corners.OrderBy(c => c.Item1).ThenBy(c => c.Item2))
                foreach (int a in new[] { -1, 1 })
                    foreach (int c in new[] { -1, 1 }) Seed(x + a * Pair, z + c * Pair);
            var done = new HashSet<(double, double)>();
            foreach ((double ax, double az, double bx, double bz) in lines)
            {
                double l = Math.Abs(bx - ax) + Math.Abs(bz - az), dx = (bx - ax) / l, dz = (bz - az) / l;
                // Entre deux coins de la ligne (un coin d'une autre pièce peut tomber dessus).
                var stops = corners.Where(c => Math.Abs((c.Item1 - ax) * dz - (c.Item2 - az) * dx) < 1e-3).Select(c => (c.Item1 - ax) * dx + (c.Item2 - az) * dz).Where(v => v > -1e-3 && v < l + 1e-3)
                    .OrderBy(v => v).ToList();
                for (int s = 0; s + 1 < stops.Count; s++)
                {
                    double from = stops[s] + Pair, to = stops[s + 1] - Pair, free = to - from;
                    int n = (int)Math.Round(free / 1.0) - 1;
                    for (int i = 1; i <= n; i++)
                    {
                        double at = from + free * (i + 0.28 * (Hash(i, s, (int)Math.Round(ax * 7 + az * 13), 7) - 0.5)) / (n + 1), x = ax + dx * at, z = az + dz * at;
                        if (!done.Add((Math.Round(x, 2), Math.Round(z, 2)))) continue;
                        Seed(x + dz * Pair, z - dx * Pair);
                        Seed(x - dz * Pair, z + dx * Pair);
                    }
                }
            }
            int rows = (int)((_z1 - _z0) / (Side * 0.866)), cols = (int)((_x1 - _x0) / Side);
            for (int k = 0; k <= rows; k++)
                for (int i = 0; i <= cols; i++)
                {
                    double x = _x0 + (i + (k % 2) * 0.5 + 0.42 * (Hash(i, k, 0, 1) - 0.5)) * Side, z = _z0 + (k + 0.42 * (Hash(i, k, 0, 2) - 0.5)) * Side * 0.866;
                    if (lines.Any(l => Segment(l.Ax, l.Az, l.Bx, l.Bz, x, z) < Pair + 0.42)) continue;
                    Seed(x, z);
                }
        }

        private static double Segment(double ax, double az, double bx, double bz, double x, double z)
        {
            double dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz, t = Clamp01(((x - ax) * dx + (z - az) * dz) / l);
            return Far(ax + dx * t, az + dz * t, x, z);
        }

        private void Seed(double x, double z)
        {
            var key = (Floor(x / 2), Floor(z / 2));
            if (!_near.TryGetValue(key, out List<int>? list)) _near[key] = list = new List<int>();
            foreach (int o in list)
                if (Far(_prisms[o].X, _prisms[o].Z, x, z) < 0.05) return;
            list.Add(_prisms.Count);
            _prisms.Add(new Prism { X = x, Z = z });
        }

        private IEnumerable<int> Around(double x, double z, int reach)
        {
            int cx = Floor(x / 2), cz = Floor(z / 2);
            for (int a = -reach; a <= reach; a++)
                for (int c = -reach; c <= reach; c++)
                    if (_near.TryGetValue((cx + a, cz + c), out List<int>? list))
                        foreach (int i in list) yield return i;
        }

        private void Cells()
        {
            for (int n = 0; n < _prisms.Count; n++)
            {
                Prism p = _prisms[n];
                double x = p.X, z = p.Z;
                var rim = new List<(double X, double Z, int Next)> { (x - 2.4, z - 2.4, -1), (x + 2.4, z - 2.4, -1), (x + 2.4, z + 2.4, -1), (x - 2.4, z + 2.4, -1) };
                foreach (int o in Around(x, z, 2))
                {
                    if (o == n) continue;
                    double mx = (_prisms[o].X + x) / 2, mz = (_prisms[o].Z + z) / 2, nx = _prisms[o].X - x, nz = _prisms[o].Z - z;
                    var kept = new List<(double, double, int)>();
                    for (int i = 0; i < rim.Count; i++)
                    {
                        (double ax, double az, int side) = rim[i];
                        (double bx, double bz, int _) = rim[(i + 1) % rim.Count];
                        double da = (ax - mx) * nx + (az - mz) * nz, db = (bx - mx) * nx + (bz - mz) * nz;
                        if (da <= 0) kept.Add((ax, az, side));
                        if (da <= 0 == db <= 0) continue;
                        double t = da / (da - db);
                        kept.Add((ax + (bx - ax) * t, az + (bz - az) * t, da <= 0 ? o : side));
                    }
                    rim = kept;
                }
                p.Rim.AddRange(rim);
                Shape(p, n);
            }
        }

        /// <summary>Hauteur du sol et de la voûte d'un prisme.</summary>
        private void Shape(Prism p, int n)
        {
            double rock = Plan.Rock(p.X, p.Z), outside = Plan.Outside(p.X, p.Z), roll = Hash(n, 3, 0, 11), roll2 = Hash(n, 5, 0, 12);
            p.Tint = roll * 2 - 1;
            p.Ceiling = Smooth(p.X, p.Z) + 0.85 * (roll2 - 0.5) + (roll2 > 0.86 ? -0.7 * roll : 0);
            p.Ceiling = Math.Max(3.3, Math.Min(8.9, p.Ceiling));
            p.Pit = Hole(p.X, p.Z);
            p.Walk = rock < 0 && !p.Pit;
            p.Glow = Seuil(p.X, p.Z);
            if (p.Pit)
            {
                p.Floor = -Depth * (0.75 + 0.5 * roll);
                p.Glow = 1;
                return;
            }
            if (p.Walk) return;
            if (outside <= 0)
            {
                // Une paroi du plan : pleine jusqu'à la voûte ; quelques prismes du premier rang, cassés au-dessus de 2,2 m, laissent voir le suivant.
                bool front = rock < Pair + 0.12;
                p.Floor = front && roll < 0.2 ? 2.2 + 2.2 * roll2 : 20;
                if (p.Floor < 20) p.Ceiling = Math.Min(8.9, Smooth(p.X, p.Z) + 1.2);   // cassé : la gorge monte jusqu'à la voûte
            }
            else
            {
                DungeonNiche? cave = null;
                foreach (DungeonNiche m in Niches)
                    if (m.Distance(p.X, 1, p.Z) < 0.1) cave = m;
                if (cave is DungeonNiche mouth)
                {
                    double along = mouth.Local(p.X, p.Z).Along;
                    p.Floor = mouth.Mouth ? 0 : 0.25 + 0.34 * along * (0.6 + roll);
                    p.Ceiling = Math.Min(p.Ceiling, mouth.Height + 0.5 * (roll2 - 0.5));
                    p.Walk = mouth.Mouth;
                }
                else
                {
                    // Des gradins, comme une chaussée de géants, plus ou moins raides selon l'endroit.
                    double steep = 0.75 + 1.0 * Clamp01(0.5 + 0.9 * Cloud(p.X / 8, p.Z / 8, 2, 13));
                    p.Floor = 0.18 + Math.Pow(outside, 1.25) * steep * (0.55 + 0.9 * roll);
                    if (outside > 4.4 || p.Floor > p.Ceiling - 1.1) p.Floor = 20;
                }
                if (p.X < _x0 + 1.2 || p.X > _x1 - 1.2 || p.Z < _z0 + 1.2 || p.Z > _z1 - 1.2) p.Floor = 20;
            }
            p.Solid = p.Floor >= p.Ceiling;
        }

        /// <summary>La force du violet dans les joints : forte au bord du gouffre et sous les éclats, en veines ailleurs.</summary>
        private double Seuil(double x, double z)
        {
            double best = 0;
            foreach (DungeonBox c in Plan.Chasms) best = Math.Max(best, 1 - c.Distance(x, z) / 3.2);
            foreach (DungeonLamp l in Lamps)
                if (l.Kind != DungeonLampKind.Day) best = Math.Max(best, 0.9 * (1 - Far(l.X, l.Z, x, z) / 4.5));
            double vein = 1 - Math.Abs(Cloud(x / 7, z / 7, 3, 14)) / 0.075;
            return Clamp01(Math.Max(best, 0.55 * vein));
        }

        private double Smooth(double x, double z)
        {
            double c = 4.9 + 0.36 * Math.Min(9, Math.Max(0, -Plan.Rock(x, z))) + 1.2 * Cloud(x / 8, z / 8, 2, 15) - 0.45 * Plan.Outside(x, z);
            return Math.Max(3.3, Math.Min(8.6, c));
        }

        private Prism? At(double x, double z)
        {
            Prism? best = null;
            double far = 9e9;
            foreach (int i in Around(x, z, 1))
            {
                double d = Far(_prisms[i].X, _prisms[i].Z, x, z);
                if (d >= far) continue;
                far = d;
                best = _prisms[i];
            }
            return best;
        }

        internal override double Ceiling(double x, double z) => At(x, z)?.Ceiling ?? 4;

        internal override double Wall(double x, double z)
        {
            double d = Plan.Outside(x, z) > 0 ? Plan.Outside(x, z) - 1.6 : Plan.Rock(x, z);
            foreach (DungeonNiche n in Niches) d = Math.Min(d, n.Distance(x, 1, z));
            return d;
        }

        internal override DungeonGround Ground(double x, double z) => new DungeonGround { Floor = 1 };

        internal override double Open(double x, double y, double z)
        {
            double floor = Plan.Outside(x, z) > 0 ? 0.8 * Plan.Outside(x, z) : 0;
            foreach (DungeonBox c in Plan.Chasms)
                if (c.Distance(x, z) < 0) floor = -Depth;
            return Math.Min(Math.Min(-Wall(x, z), Smooth(x, z) - y + 0.3), y - floor);
        }

        /// <summary>Le sol est fait avec le reste (<see cref="Raise"/>).</summary>
        internal override void Pave(ShellBuilder b, bool paved) { }

        private static int Floor(double v) => DungeonNoise.Floor(v);

        // --- Construction -------------------------------------------------------------------------------------------------------------------------------

        internal override void Raise(ShellBuilder b)
        {
            foreach (Prism p in _prisms)
            {
                if (p.Solid) continue;
                if (p.X < _x0 || p.X > _x1 || p.Z < _z0 || p.Z > _z1) continue;
                Cap(b, p, p.Floor, true);
                Cap(b, p, p.Ceiling, false);
                for (int i = 0; i < p.Rim.Count; i++)
                {
                    (double ax, double az, int next) = p.Rim[i];
                    (double bx, double bz, int _) = p.Rim[(i + 1) % p.Rim.Count];
                    if (next < 0 || Far(ax, az, bx, bz) < 1e-4) continue;
                    Prism o = _prisms[next];
                    if (o.Solid && p.Walk && Plan.Outside(o.X, o.Z) <= 0 && Far(ax, az, bx, bz) > 0.3) Column(b, p, o, ax, az, bx, bz, p.Floor, p.Ceiling);
                    else if (o.Solid) Face(b, p, o, ax, az, bx, bz, p.Floor, p.Ceiling);
                    else
                    {
                        if (o.Floor > p.Floor + 1e-4) Face(b, p, o, ax, az, bx, bz, p.Floor, Math.Min(o.Floor, p.Ceiling));
                        if (o.Ceiling < p.Ceiling - 1e-4) Face(b, p, o, ax, az, bx, bz, Math.Max(o.Ceiling, p.Floor), p.Ceiling);
                    }
                }
            }
            foreach (DungeonLamp l in Lamps)
                if (l.Mounted) Crystals(b, l);
            foreach (DungeonEdge e in Plan.Edges)
            {
                if (!e.Outer) continue;
                for (int i = 0; i < e.Length * 0.8; i++)
                {
                    (double x, double z) = e.At(Dice.Next() * e.Length);
                    double r = 0.07 + 0.22 * Dice.Next() * Dice.Next(), back = r * 1.2 + 0.08 + 1.2 * Dice.Next();
                    x -= e.Nx * back;
                    z -= e.Nz * back;
                    Prism? p = At(x, z);
                    if (p == null || p.Solid || p.Walk) continue;
                    Boulder(b, x, p.Floor + r * 0.2, z, r, 0.7);
                }
            }
        }

        /// <summary>Le dessus (ou le dessous) d'un prisme : un éventail ; V est la distance au joint, pour que le shader le creuse et l'allume.</summary>
        private void Cap(ShellBuilder b, Prism p, double y, bool up)
        {
            double cx = 0, cz = 0, inner = 9;
            foreach ((double x, double z, int _) in p.Rim)
            {
                cx += x / p.Rim.Count;
                cz += z / p.Rim.Count;
            }
            for (int i = 0; i < p.Rim.Count; i++)
            {
                (double ax, double az, int _) = p.Rim[i];
                (double bx, double bz, int _) = p.Rim[(i + 1) % p.Rim.Count];
                double l = Far(ax, az, bx, bz);
                if (l > 0.05) inner = Math.Min(inner, Math.Abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax)) / l);
            }
            // Un pas de quelques millimètres d'une dalle à l'autre se voit à la lumière ; les pieds n'y voient rien.
            double lift = up && p.Walk && !p.Pit ? MostRise * p.Tint : 0, wear = up ? Ways.Wear(p.X, p.Z) : 0;
            var v = new ShellVertex
            {
                X = (float)cx, Y = (float)(y + lift), Z = (float)cz, Ny = up ? 1 : -1, V = (float)Math.Min(0.5, inner), Floor = up ? 1 : 0, Tint = (float)p.Tint, Glow = (float)(up ? p.Glow * (1 - 0.5 * wear) : 0.35 * p.Glow),
                Wet = (float)(up ? 0.18 + 0.5 * wear + 0.35 * Step(0.3, 0.6, Cloud(cx / 5, cz / 5, 2, 16)) : 0.15), Dirt = (float)(up ? 0.35 * (1 - wear) : 0.15),
            };
            int middle = b.Add(v), first = -1, last = -1;
            v.V = 0;
            v.Y = (float)y;
            foreach ((double x, double z, int _) in p.Rim)
            {
                v.X = (float)x;
                v.Z = (float)z;
                int at = b.Add(v);
                if (first < 0) first = at;
                else b.Triangle(middle, last, at);
                last = at;
            }
            b.Triangle(middle, last, first);
        }

        /// <summary>Le flanc du prisme <paramref name="of"/>, vu depuis <paramref name="from"/>. U : écart à l'axe de la face, V : sa demi-largeur.</summary>
        private void Face(ShellBuilder b, Prism from, Prism of, double ax, double az, double bx, double bz, double y0, double y1)
        {
            if (y1 - y0 < 1e-4) return;
            double l = Far(ax, az, bx, bz), nx = from.X - of.X, nz = from.Z - of.Z, n = Math.Sqrt(nx * nx + nz * nz);
            nx /= n;
            nz /= n;
            int rows = Math.Max(1, (int)Math.Ceiling((y1 - y0) / 1.15)), p = -1, q = -1;
            for (int i = 0; i <= rows; i++)
            {
                double y = Mix(y0, y1, (double)i / rows), foot = Math.Exp(-Math.Max(0, y) / 0.8);
                var v = new ShellVertex
                {
                    Y = (float)y, Nx = (float)nx, Nz = (float)nz, V = (float)(l / 2), Tint = (float)of.Tint, Wet = 0.22f, Dirt = (float)(0.15 + 0.35 * foot),
                    Glow = (float)((from.Pit ? 1.0 : 0.75) * Math.Max(from.Glow, of.Glow) * (from.Pit ? 1 : Math.Exp(-Math.Max(0, y) / 1.6))),
                };
                v.X = (float)ax;
                v.Z = (float)az;
                v.U = (float)(-l / 2);
                int r = b.Add(v);
                v.X = (float)bx;
                v.Z = (float)bz;
                v.U = (float)(l / 2);
                int s = b.Add(v);
                if (i > 0) b.Quad(p, q, s, r);
                p = r;
                q = s;
            }
        }

        /// <summary>
        /// Une colonne pleine, vue de la salle : deux pans et une arête au ras du bord, une gorge creusée dans la roche de chaque côté (la même pour les
        /// deux colonnes qui la partagent) ; un bout de sol et de plafond ferme chaque gorge. Rien n'avance dans l'aire.
        /// </summary>
        private void Column(ShellBuilder b, Prism from, Prism of, double ax, double az, double bx, double bz, double y0, double y1)
        {
            double l = Far(ax, az, bx, bz), nx = (az - bz) / l, nz = (bx - ax) / l;
            if (nx * (from.X - ax) + nz * (from.Z - az) < 0) (nx, nz) = (-nx, -nz);
            double lx = (bx - ax) / l, lz = (bz - az) / l;
            // La gorge d'un bout n'est creusée que si la colonne d'à côté la partage : au coin d'une paroi ou près d'un prisme cassé, la face reste droite.
            (double Deep, double Next) Groove(double x, double z, int way)
            {
                Prism? rock = At(x + lx * way * 0.25 - nx * 0.3, z + lz * way * 0.25 - nz * 0.3), room = At(x + lx * way * 0.25 + nx * 0.3, z + lz * way * 0.25 + nz * 0.3);
                if (rock == null || room == null || !rock.Solid || !room.Walk || Plan.Outside(rock.X, rock.Z) > 0) return (0, 99);
                if (Math.Abs(Plan.Rock(x + lx * way * 0.3, z + lz * way * 0.3)) > 1e-3) return (0, 99);
                return (0.10 + 0.24 * Hash((int)Math.Round(x * 50), (int)Math.Round(z * 50), 0, 19), room.Ceiling);
            }
            (double da, double nextA) = Groove(ax, az, -1);
            (double db, double nextB) = Groove(bx, bz, 1);
            double shift = 0.18 * of.Tint * l, mx = (ax + bx) / 2 + (bx - ax) / l * shift, mz = (az + bz) / 2 + (bz - az) / l * shift, edge = 0.02 + 0.05 * Hash((int)Math.Round(of.X * 50), (int)Math.Round(of.Z * 50), 0, 20);
            (double X, double Z) ga = (ax - nx * da, az - nz * da), gb = (bx - nx * db, bz - nz * db), top = (mx - nx * edge, mz - nz * edge);
            Pan(ga, top);
            Pan(gb, top);
            if (da > 0 && nextA < y1) Side((ax, az), ga, nextA, 1);
            if (db > 0 && nextB < y1) Side((bx, bz), gb, nextB, -1);
            // La joue d'une gorge, au-dessus de la voûte plus basse d'à côté.
            void Side((double X, double Z) at, (double X, double Z) deep, double low, int way)
            {
                var v = new ShellVertex { Nx = (float)(lx * way), Nz = (float)(lz * way), Tint = -1, Dirt = 0.4f, Wet = 0.2f, V = 0.02f };
                int P((double X, double Z) p, double y)
                {
                    v.X = (float)p.X;
                    v.Z = (float)p.Z;
                    v.Y = (float)y;
                    return b.Add(v);
                }
                b.Quad(P(at, low), P(deep, low), P(deep, y1), P(at, y1));
            }
            foreach (bool up in new[] { true, false })
            {
                var v = new ShellVertex { Y = (float)(up ? y0 : y1), Ny = up ? 1 : -1, V = 0.02f, Floor = up ? 1 : 0, Tint = -1, Dirt = 0.6f, Wet = 0.2f };
                int P(double x, double z)
                {
                    v.X = (float)x;
                    v.Z = (float)z;
                    return b.Add(v);
                }
                int e = P(ax, az), f = P(bx, bz), t = P(top.X, top.Z), g = P(ga.X, ga.Z), h = P(gb.X, gb.Z);
                b.Triangle(e, g, t);
                b.Triangle(e, t, f);
                b.Triangle(f, t, h);
            }
            void Pan((double X, double Z) groove, (double X, double Z) ridge)
            {
                double w = Far(groove.X, groove.Z, ridge.X, ridge.Z), px = (groove.Z - ridge.Z) / w, pz = (ridge.X - groove.X) / w;
                if (px * nx + pz * nz < 0) (px, pz) = (-px, -pz);
                int rows = Math.Max(1, (int)Math.Ceiling((y1 - y0) / 1.15)), p = -1, q = -1;
                for (int i = 0; i <= rows; i++)
                {
                    double y = Mix(y0, y1, (double)i / rows), foot = Math.Exp(-Math.Max(0, y) / 0.8);
                    var v = new ShellVertex
                    {
                        Y = (float)y, Nx = (float)px, Nz = (float)pz, Tint = (float)of.Tint, Wet = 0.24f, Dirt = (float)(0.15 + 0.35 * foot), Glow = (float)(0.75 * Math.Max(from.Glow, of.Glow) * Math.Exp(-Math.Max(0, y) / 1.6)),
                        X = (float)groove.X, Z = (float)groove.Z,
                    };
                    int r = b.Add(v);
                    v.X = (float)ridge.X;
                    v.Z = (float)ridge.Z;
                    v.V = (float)w;
                    int s = b.Add(v);
                    if (i > 0) b.Quad(p, q, s, r);
                    p = r;
                    q = s;
                }
            }
        }

        /// <summary>Des cristaux violets sortis des joints, contre le mur, sous chaque lampe ajoutée.</summary>
        private void Crystals(ShellBuilder b, DungeonLamp l)
        {
            for (int i = 0; i < 12; i++)
            {
                double side = 1.2 * (Dice.Next() + Dice.Next() - 1), x = l.X - l.Nx * 0.56 - l.Nz * side, z = l.Z - l.Nz * 0.56 + l.Nx * side, back = 0;
                Prism? p = At(x, z);
                while (back < 2.4 && p != null && !p.Solid && p.Floor < 1.2)
                {
                    back += 0.2;
                    p = At(x - l.Nx * back, z - l.Nz * back);
                }
                if (back < 0.2) continue;
                double y = 0.1 + 1.5 * Dice.Next() * Dice.Next(), length = Math.Min(Dice.Between(0.35, 1.05), back + 0.2);
                Crystal(b, x - l.Nx * (back + 0.02), y, z - l.Nz * (back + 0.02), l.Nx * 0.8 + (Dice.Next() - 0.5) * 1.2, 0.8 + 1.2 * Dice.Next(), l.Nz * 0.8 + (Dice.Next() - 0.5) * 1.2, Dice.Between(0.05, 0.12), length * 1.25, 1.55f);
            }
        }

        /// <summary>Un pilier : un faisceau de sept prismes, le plus grand jusqu'à la voûte.</summary>
        internal override void Pillar(ShellBuilder b, DungeonBox p)
        {
            double half = Math.Min(p.Width, p.Depth) / 2, top = Ceiling(p.X, p.Z) + 0.6;
            for (int i = 0; i < 7; i++)
            {
                double a = i * Math.PI / 3 + 0.3, r = i == 0 ? half * 0.46 : half * 0.36, at = i == 0 ? 0 : half * 0.58, h = i < 3 ? top : Dice.Between(2.4, top - 1.2);
                var rings = new List<(double, double)>();
                for (double y = -0.15; y < h; y += 1.15) rings.Add((y, r));
                rings.Add((h, r));
                double cx = p.X + Math.Cos(a) * at, cz = p.Z + Math.Sin(a) * at;
                float tint = (float)(Dice.Next() * 2 - 1);
                for (int s = 0; s < 6; s++)
                {
                    double a0 = s * Math.PI / 3 + a, a1 = a0 + Math.PI / 3, l = r;
                    int u = -1, v = -1;
                    foreach ((double y, double q) in rings)
                    {
                        var k = new ShellVertex
                        {
                            Y = (float)y, Nx = (float)Math.Cos((a0 + a1) / 2), Nz = (float)Math.Sin((a0 + a1) / 2), V = (float)(l / 2), Tint = tint, Wet = 0.2f, Dirt = 0.2f, Glow = (float)(0.45 * Math.Exp(-Math.Max(0, y) / 1.1)),
                        };
                        k.X = (float)(cx + Math.Cos(a0) * q);
                        k.Z = (float)(cz + Math.Sin(a0) * q);
                        k.U = (float)(-l / 2);
                        int m = b.Add(k);
                        k.X = (float)(cx + Math.Cos(a1) * q);
                        k.Z = (float)(cz + Math.Sin(a1) * q);
                        k.U = (float)(l / 2);
                        int n = b.Add(k);
                        if (u >= 0) b.Quad(u, v, n, m);
                        u = m;
                        v = n;
                    }
                }
                var cap = new ShellVertex { X = (float)cx, Y = (float)h, Z = (float)cz, Ny = 1, V = (float)(r * 0.86), Tint = tint, Wet = 0.2f };
                int middle = b.Add(cap), first = -1, last = -1;
                cap.V = 0;
                for (int s = 0; s < 6; s++)
                {
                    cap.X = (float)(cx + Math.Cos(s * Math.PI / 3 + a) * r);
                    cap.Z = (float)(cz + Math.Sin(s * Math.PI / 3 + a) * r);
                    int k = b.Add(cap);
                    if (first < 0) first = k;
                    else b.Triangle(middle, last, k);
                    last = k;
                }
                b.Triangle(middle, last, first);
            }
        }
    }
}
