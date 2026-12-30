using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>Un maillage de rive ou de chemin : sommets, couleur (lumière linéaire, 0 à 1) et opacité, triangles face vers le haut (Unity).</summary>
    public sealed class ShoreMesh
    {
        public List<(double X, double Y, double Z)> Vertices { get; } = new List<(double X, double Y, double Z)>();
        public List<(double R, double G, double B, double A)> Colors { get; } = new List<(double R, double G, double B, double A)>();
        public List<int> Triangles { get; } = new List<int>();

        internal int Add(double x, double y, double z, (double R, double G, double B) color, double alpha)
        {
            Vertices.Add((x, y, z));
            Colors.Add((color.R, color.G, color.B, Math.Max(0, Math.Min(1, alpha))));
            return Vertices.Count - 1;
        }

        internal void Triangle(int a, int b, int c)
        {
            var (ax, _, az) = Vertices[a];
            var (bx, _, bz) = Vertices[b];
            var (cx, _, cz) = Vertices[c];
            bool up = (bz - az) * (cx - ax) - (bx - ax) * (cz - az) >= 0;   // y du produit (b − a) × (c − a)
            Triangles.Add(a);
            Triangles.Add(up ? b : c);
            Triangles.Add(up ? c : b);
        }

        /// <summary>
        /// Ce maillage coupé aux rectangles <paramref name="parts"/> (sans chevauchement), vu de dessus : ses triangles, pas la ligne qui les porte. Un ruban déborde de
        /// sa ligne : deux cases voisines, ou une case et la fenêtre détaillée, le montraient deux fois (revue Codex de la PR #450).
        /// </summary>
        internal ShoreMesh Cut(IReadOnlyList<(double MinX, double MinZ, double MaxX, double MaxZ)> parts)
        {
            if (parts.Count == 1)
            {
                var only = parts[0];
                bool all = true;
                foreach (var v in Vertices) if (v.X < only.MinX || v.X > only.MaxX || v.Z < only.MinZ || v.Z > only.MaxZ) { all = false; break; }
                if (all) return this;
            }
            var cut = new ShoreMesh();
            var kept = new Dictionary<int, int>();
            var polygon = new List<(double X, double Y, double Z, double R, double G, double B, double A)>();
            var next = new List<(double X, double Y, double Z, double R, double G, double B, double A)>();
            foreach (var part in parts)
                for (int t = 0; t < Triangles.Count; t += 3)
                {
                    double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity, z0 = x0, z1 = x1;
                    for (int k = 0; k < 3; k++)
                    {
                        var v = Vertices[Triangles[t + k]];
                        x0 = Math.Min(x0, v.X);
                        x1 = Math.Max(x1, v.X);
                        z0 = Math.Min(z0, v.Z);
                        z1 = Math.Max(z1, v.Z);
                    }
                    if (x1 <= part.MinX || x0 >= part.MaxX || z1 <= part.MinZ || z0 >= part.MaxZ) continue;
                    if (x0 >= part.MinX && x1 <= part.MaxX && z0 >= part.MinZ && z1 <= part.MaxZ)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int from = Triangles[t + k];
                            if (!kept.TryGetValue(from, out int to))
                            {
                                to = cut.Vertices.Count;
                                kept.Add(from, to);
                                cut.Vertices.Add(Vertices[from]);
                                cut.Colors.Add(Colors[from]);
                            }
                            cut.Triangles.Add(to);
                        }
                        continue;
                    }
                    polygon.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        var v = Vertices[Triangles[t + k]];
                        var c = Colors[Triangles[t + k]];
                        polygon.Add((v.X, v.Y, v.Z, c.R, c.G, c.B, c.A));
                    }
                    for (int side = 0; side < 4 && polygon.Count > 0; side++)
                    {
                        next.Clear();
                        for (int k = 0; k < polygon.Count; k++)
                        {
                            var a = polygon[k];
                            var b = polygon[(k + 1) % polygon.Count];
                            double da = side == 0 ? a.X - part.MinX : side == 1 ? part.MaxX - a.X : side == 2 ? a.Z - part.MinZ : part.MaxZ - a.Z;
                            double db = side == 0 ? b.X - part.MinX : side == 1 ? part.MaxX - b.X : side == 2 ? b.Z - part.MinZ : part.MaxZ - b.Z;
                            if (da >= 0) next.Add(a);
                            if (da >= 0 == db >= 0) continue;
                            double f = da / (da - db);
                            next.Add((a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f, a.Z + (b.Z - a.Z) * f, a.R + (b.R - a.R) * f, a.G + (b.G - a.G) * f, a.B + (b.B - a.B) * f, a.A + (b.A - a.A) * f));
                        }
                        (polygon, next) = (next, polygon);
                    }
                    int first = cut.Vertices.Count;
                    foreach (var v in polygon) cut.Add(v.X, v.Y, v.Z, (v.R, v.G, v.B), v.A);
                    for (int k = 1; k + 1 < polygon.Count; k++)
                    {
                        var (ax, _, az) = cut.Vertices[first];
                        var (bx, _, bz) = cut.Vertices[first + k];
                        var (cx, _, cz) = cut.Vertices[first + k + 1];
                        if (Math.Abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax)) > 1e-6) cut.Triangle(first, first + k, first + k + 1);
                    }
                }
            return cut;
        }
    }

    /// <summary>La sorte d'une eau, d'après sa taille : elle règle l'ampleur des anses, des roselières et des hauts-fonds.</summary>
    public enum ShoreKind
    {
        River = 0,
        Pond = 1,
        Lake = 2,
    }

    /// <summary>Ce que la rive affichée montre en un point (<see cref="ShoreLooks.At"/>).</summary>
    public readonly struct ShorePoint
    {
        internal ShorePoint(double inside, ShoreKind kind, double line, double lift, double alpha, (double R, double G, double B) color, double shallow, double reeds)
        {
            Inside = inside;
            Kind = kind;
            Line = line;
            Lift = lift;
            Alpha = alpha;
            Color = color;
            Shallow = shallow;
            Reeds = reeds;
        }

        /// <summary>Distance (m) au vrai bord de l'eau, celui de la collision : positive dans l'eau, négative sur la terre ; ±∞ loin de tout bord.</summary>
        public double Inside { get; }
        public ShoreKind Kind { get; }

        /// <summary>Où passe la ligne d'eau affichée, en m dans l'eau depuis le vrai bord (jamais plus de <see cref="ShoreLooks.Most"/>).</summary>
        public double Line { get; }

        /// <summary>Hauteur (m) de la rive, par rapport au sol ; opacité et couleur de sa terre.</summary>
        public double Lift { get; }
        public double Alpha { get; }
        public (double R, double G, double B) Color { get; }

        /// <summary>Part (0 à 1) du voile clair des hauts-fonds ; part des roseaux.</summary>
        public double Shallow { get; }
        public double Reeds { get; }
    }

    /// <summary>Une racine de la rive : son départ sur la berge, son sens vers l'eau (unitaire), sa longueur (m), sa grosseur (m), sa graine.</summary>
    public readonly struct ShoreRoot
    {
        public ShoreRoot(double x, double z, double dirX, double dirZ, double length, double radius, int seed)
        {
            X = x;
            Z = z;
            DirX = dirX;
            DirZ = dirZ;
            Length = length;
            Radius = radius;
            Seed = seed;
        }

        public double X { get; }
        public double Z { get; }
        public double DirX { get; }
        public double DirZ { get; }
        public double Length { get; }
        public double Radius { get; }
        public int Seed { get; }
    }

    /// <summary>
    /// V3.29.1 (« l'eau et les chemins de la campagne ressemblent à des tracés de plan ») : la rive affichée de toutes les eaux (rivière, étang du
    /// village, grand lac). Le vrai bord, celui des collisions, est un polygone droit et ne change pas ; ce qu'on voit serpente contre lui : la ligne
    /// d'eau reste entre <see cref="Least"/> et <see cref="Most"/> m <b>du côté de l'eau</b>, jamais du côté de la terre. Le héros s'arrête à un
    /// demi-mètre du vrai bord : il ne marche donc jamais sur l'eau, et la terre qu'il ne peut pas atteindre tient en deux pas. Sur la berge abrupte,
    /// l'herbe va jusqu'au bord ; ailleurs une plage de sable ou de galets ; au large, roselières et hauts-fonds clairs donnent au lac de grandes anses
    /// que l'on voit de loin. Tout est fixe, tiré de la place dans le monde. Affichage seulement ; sans Unity, sur n'importe quel fil.
    /// </summary>
    public sealed class ShoreLooks
    {
        /// <summary>Écart (m) de la ligne d'eau affichée au vrai bord, vers l'eau : au moins, au plus ; près d'un ouvrage (<see cref="ShoreCalm"/>).</summary>
        public const double Least = 0.2, Most = 1.6, CalmLine = 0.36;

        /// <summary>La berge commence à descendre à cette distance (m) avant le vrai bord ; elle passe sous le lit à tant de m après la ligne d'eau.</summary>
        public const double Lip = 0.28, Under = 1.2;

        /// <summary>Largeur (m) au plus de la terre de la rive, du côté du pré (au lac, des plages où l'on marche) ; côté (m) d'une maille.</summary>
        public const double Land = 2.6, LakeLand = 7.5, Cell = 0.5;

        /// <summary>Au plus loin (m) dans l'eau : hauts-fonds et roselières du grand lac.</summary>
        public const double Reach = 18;

        /// <summary>Les bancs de galets du lac affleurent entre ces distances (m) de la ligne d'eau : toujours de l'eau entre la rive et eux.</summary>
        public const double BarFrom = 1.8, BarTo = 9;

        private readonly struct Edge
        {
            public Edge(double x0, double z0, double x1, double z1, double nx, double nz, ShoreKind kind)
            {
                X0 = x0;
                Z0 = z0;
                X1 = x1;
                Z1 = z1;
                Nx = nx;
                Nz = nz;
                Kind = kind;
                Length = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            }

            public readonly double X0, Z0, X1, Z1, Nx, Nz, Length;   // Nx, Nz : vers l'eau
            public readonly ShoreKind Kind;

            public double Distance(double x, double z)
            {
                double ex = X1 - X0, ez = Z1 - Z0, t = Math.Max(0, Math.Min(1, ((x - X0) * ex + (z - Z0) * ez) / (Length * Length)));
                double dx = x - X0 - t * ex, dz = z - Z0 - t * ez;
                return Math.Sqrt(dx * dx + dz * dz);
            }
        }

        private const double IndexCell = 8;

        private readonly IReadOnlyList<IReadOnlyList<(double X, double Z)>> _waters;
        private readonly (double X0, double Z0, double X1, double Z1)[] _boxes;
        private readonly Edge[] _edges;
        private readonly Joint?[] _joints;   // début et fin de chaque bord
        private readonly Dictionary<(int, int), int[]> _near = new Dictionary<(int, int), int[]>();
        private readonly ShoreCalm _calm;

        /// <param name="waters">Les eaux dessinées (polygones convexes, m), celles dont le lit est creusé.</param>
        /// <param name="calm">Les ouvrages posés au bord de l'eau : la rive y reste sage ; null : aucun.</param>
        public ShoreLooks(IReadOnlyList<IReadOnlyList<(double X, double Z)>> waters, ShoreCalm? calm = null)
        {
            _waters = (waters ?? throw new ArgumentNullException(nameof(waters))).Where(w => w != null && w.Count >= 3).ToList();
            _calm = calm ?? ShoreCalm.None;
            _boxes = _waters.Select(w => (w.Min(p => p.X), w.Min(p => p.Z), w.Max(p => p.X), w.Max(p => p.Z))).ToArray();
            ShoreKind[] kinds = _waters.Select(KindOf).ToArray();
            var edges = new List<Edge>();
            foreach (var b in StyleRules.UnionBoundary(_waters))
            {
                double ex = b.X1 - b.X0, ez = b.Z1 - b.Z0, length = Math.Sqrt(ex * ex + ez * ez);
                if (length < 0.02) continue;
                double nx = -ez / length, nz = ex / length, mx = (b.X0 + b.X1) / 2, mz = (b.Z0 + b.Z1) / 2;
                int own = Water(mx + nx * 0.01, mz + nz * 0.01);
                if (own < 0)
                {
                    nx = -nx;
                    nz = -nz;
                    own = Water(mx + nx * 0.01, mz + nz * 0.01);
                }
                if (own >= 0) edges.Add(new Edge(b.X0, b.Z0, b.X1, b.Z1, nx, nz, kinds[own]));
            }
            _edges = edges.ToArray();
            _joints = Enumerable.Range(0, 2 * _edges.Length).Select(i => JointOf(i / 2, i % 2 == 1)).ToArray();
            var near = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < _edges.Length; i++)
                foreach ((int c, int r) in Along(_edges[i], IndexCell, Reach + 2 + IndexCell))
                {
                    if (!near.TryGetValue((c, r), out List<int> list)) near[(c, r)] = list = new List<int>();
                    list.Add(i);
                }
            foreach (var pair in near) _near[pair.Key] = pair.Value.ToArray();
        }

        /// <summary>Les rives de toute la carte <paramref name="whole"/> : ses rivières et ses lacs, et la rivière sous le pont du village.</summary>
        public static ShoreLooks Of(AdventureMap whole)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            return new ShoreLooks(WatersOf(whole.Obstacles), ShoreCalm.Of(whole));
        }

        /// <summary>Les eaux de <paramref name="obstacles"/> (« riviere… », obstacles bas), et la coupure sous le pont du village.</summary>
        public static IReadOnlyList<IReadOnlyList<(double X, double Z)>> WatersOf(IEnumerable<SpaceObstacle> obstacles)
        {
            if (obstacles is null) throw new ArgumentNullException(nameof(obstacles));
            var all = obstacles.Where(o => o.Low && o.Id.StartsWith("riviere", StringComparison.Ordinal)).ToList();
            var waters = all.Select(Points).ToList();
            if (Gap(all) is (double x0, double z0, double x1, double z1))
                waters.Add(new List<(double X, double Z)> { (x0, z0), (x1, z0), (x1, z1), (x0, z1) });
            return waters;
        }

        internal static (double X0, double Z0, double X1, double Z1)? Gap(IEnumerable<SpaceObstacle> obstacles)
        {
            var south = obstacles.FirstOrDefault(o => o.Id == "riviere_sud");
            var north = obstacles.FirstOrDefault(o => o.Id == "riviere_nord");
            if (south is null || north is null) return null;
            var s = Points(south);
            double z0 = s.Max(p => p.Z), z1 = Points(north).Min(p => p.Z);
            return z1 <= z0 ? ((double, double, double, double)?)null : (s.Min(p => p.X), z0, s.Max(p => p.X), z1);
        }

        internal static IReadOnlyList<(double X, double Z)> Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();

        /// <summary>Rivière : moins de 6 m de large ; étang : moins de 2 000 m² ; lac au-delà.</summary>
        public static ShoreKind KindOf(IReadOnlyList<(double X, double Z)> water)
        {
            var frame = ValleyLooks.FrameOf(water);
            if (frame.Depth < 6) return ShoreKind.River;
            return frame.Depth * frame.Length < 2000 ? ShoreKind.Pond : ShoreKind.Lake;
        }

        private int Water(double x, double z)
        {
            for (int i = 0; i < _waters.Count; i++)
            {
                var b = _boxes[i];
                if (x < b.X0 || x > b.X1 || z < b.Z0 || z > b.Z1) continue;
                if (StyleRules.InsideDistance(x, z, _waters[i]) >= 0) return i;
            }
            return -1;
        }

        /// <summary>Les mailles de côté <paramref name="cell"/> à <paramref name="reach"/> m au plus d'un bord.</summary>
        private static IEnumerable<(int C, int R)> Along(Edge e, double cell, double reach)
        {
            int c0 = (int)Math.Floor((Math.Min(e.X0, e.X1) - reach) / cell), c1 = (int)Math.Floor((Math.Max(e.X0, e.X1) + reach) / cell);
            int r0 = (int)Math.Floor((Math.Min(e.Z0, e.Z1) - reach) / cell), r1 = (int)Math.Floor((Math.Max(e.Z0, e.Z1) + reach) / cell);
            double ux = (e.X1 - e.X0) / e.Length, uz = (e.Z1 - e.Z0) / e.Length;
            for (int r = r0; r <= r1; r++)
            {
                // Sur un rang, un bord oblique ne touche que quelques mailles : pas toute sa boîte.
                double z = (r + 0.5) * cell;
                int from = c0, to = c1;
                if (Math.Abs(uz) > 0.02)
                {
                    double x = e.X0 + ux * (z - e.Z0) / uz, wide = (reach + cell) / Math.Abs(uz);
                    from = Math.Max(c0, (int)Math.Floor((x - wide) / cell));
                    to = Math.Min(c1, (int)Math.Floor((x + wide) / cell));
                }
                for (int c = from; c <= to; c++)
                    if (e.Distance((c + 0.5) * cell, z) <= reach + cell) yield return (c, r);
            }
        }

        // --- Le profil ------------------------------------------------------------------------------------------------------------------------

        private static readonly (double R, double G, double B) Turf = (0.080, 0.098, 0.031), Earth = (0.128, 0.093, 0.058), Mud = (0.060, 0.047, 0.031),
            Sand = (0.190, 0.152, 0.100), Gravel = (0.140, 0.128, 0.107), Shoal = (0.165, 0.190, 0.125), ReedBed = (0.082, 0.092, 0.034);

        /// <summary>
        /// La ligne d'eau (m dans l'eau) devant ce bord, sans arrondi ni ouvrage. La rivière garde son filet d'eau qui va d'une rive à l'autre
        /// (<see cref="RiverDecor.Shore"/>) ; l'étang a des anses de quelques mètres, le lac de plus grandes.
        /// </summary>
        private static double LineOf(Edge e, double x, double z)
        {
            if (e.Kind == ShoreKind.River) return RiverDecor.Shore(RiverDecor.SideOf(-e.Nx, -e.Nz), x, z);
            double wide = e.Kind == ShoreKind.Lake ? 24 : 6.5;
            double n = 0.62 * FloodCourse.Wander(x / wide + 5, z / wide - 8) + 0.38 * FloodCourse.Wander(x / 2.4 - 40, z / 2.4 + 3);
            return Least + (Most - 0.25 - Least) * Smooth((n - 0.24) / 0.5);
        }

        /// <summary>Fond (m) de la rive au large : sous le lit du terrain, où elle ne se voit plus.</summary>
        private const double Deep = StyleRules.WaterLevel - 0.76;

        /// <summary>Hauteur (m) de la berge à <paramref name="inside"/> m dans l'eau : −0,3 exactement à la ligne d'eau, puis sous le lit.</summary>
        private static double Profile(double inside, double line, double lip, double beach)
        {
            if (inside <= -lip) return 0.04;
            if (inside < line)
            {
                double t = (inside + lip) / (line + lip);
                return StyleRules.WaterLevel * Math.Pow(t, 1.0 + 0.45 * beach) + 0.04 * (1 - t);
            }
            return StyleRules.WaterLevel + (Deep - StyleRules.WaterLevel) * Smooth((inside - line) / Under);
        }

        /// <summary>Ce que la rive montre en (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public ShorePoint At(double x, double z)
        {
            if (!_near.TryGetValue(((int)Math.Floor(x / IndexCell), (int)Math.Floor(z / IndexCell)), out int[] near))
                return Water(x, z) >= 0 ? new ShorePoint(double.PositiveInfinity, ShoreKind.Lake, 0, Deep, 1, Mud, 0, 0) : new ShorePoint(double.NegativeInfinity, ShoreKind.River, 0, 0, 0, Turf, 0, 0);
            double best = double.PositiveInfinity;
            int first = near[0];
            foreach (int i in near)
            {
                double d = _edges[i].Distance(x, z);
                if (d < best - 1e-9)
                {
                    best = d;
                    first = i;
                }
            }
            Edge e = _edges[first];
            bool wet = Water(x, z) >= 0;
            double inside = wet ? best : -best;
            double width = e.Kind == ShoreKind.Lake ? LakeLand : Land;
            if (inside < -width - 1) return new ShorePoint(inside, e.Kind, 0, 0, 0, Turf, 0, 0);
            if (inside > Reach + 1) return new ShorePoint(inside, e.Kind, 0, Deep, 1, Mud, 0, 0);

            // Aux coins du polygone, la rive s'arrondit : la terre gagne un peu sur l'eau, d'autant plus que le coin est fermé.
            double soft = e.Kind == ShoreKind.River ? 0.4 : 1.1, sum = 1;
            double calm = _calm.At(x, z), opposite = double.NegativeInfinity;
            foreach (int i in near)
            {
                if (i == first) continue;
                Edge o = _edges[i];
                double d = o.Distance(x, z), dot = o.Nx * e.Nx + o.Nz * e.Nz;
                if (dot > -0.2)
                {
                    if (d < best + 6 * soft) sum += Math.Min(1, (1 - dot) * 4) * Math.Exp(-(d - best) / soft);
                }
                else if (wet && d < Most + Under)   // l'autre rive d'une eau étroite
                {
                    double other = Mix(LineOf(o, x, z), CalmLine, calm);
                    opposite = Math.Max(opposite, Profile(d, other, 0, 0.5));
                }
            }
            // Près d'un ouvrage, la ligne reste sage, sans être tirée au cordeau.
            double quiet = CalmLine + 0.22 * (FloodCourse.Wander(x / 1.9 + 33, z / 1.9) - 0.5);
            double line = Mix(Math.Min(Most, LineOf(e, x, z) + soft * Math.Log(sum)), quiet, calm), lip = Lip * (1 - calm);
            double beach = Smooth((line - 0.4) / 0.8);
            double lift = Math.Max(Profile(inside, line, lip, beach), opposite);

            // La terre : une bande étroite sur la berge abrupte, un fondu large et irrégulier derrière une plage.
            double fine = FloodCourse.Wander(x / 0.9 + 70, z / 0.9), patch = FloodCourse.Wander(x / 3.1 - 12, z / 3.1 + 44);
            // Au lac, par places, de grandes plages qui entrent dans le pré : on y marche, elles ne trompent personne.
            double cove = e.Kind == ShoreKind.Lake ? Cove(x, z) * (1 - calm) : 0;
            double wide = 0.35 + 1.75 * beach * (0.35 + 0.65 * patch) + 0.25 * fine + 8.5 * cove * (0.4 + 0.6 * patch);
            double alpha = 1 - Smooth((-inside - 0.55) / Math.Min(width - 0.6, wide));
            bool gravel = FloodCourse.Wander(x / 31 + 9, z / 31 - 17) > 0.5;
            var dry = Mix(Earth, gravel ? Gravel : Sand, Math.Max(cove, Smooth((beach - 0.25) / 0.5)) * (0.55 + 0.45 * patch));
            // De la terre au bord : gazon ras sur la berge abrupte ; puis la coupe de terre, mouillée au ras de l'eau, et la vase au fond.
            double turf = (1 - Math.Max(beach, cove)) * (1 - Smooth((inside + 0.1 - 0.75 * (patch - 0.25) + 0.3 * (fine - 0.5)) / 0.22));
            var color = Mix(dry, Turf, turf);
            double damp = Smooth((-0.10 - lift) / 0.16);
            color = Mix(color, Mix(Mud, dry, 0.35 + 0.35 * beach), damp);
            if (lift < StyleRules.WaterLevel) color = Mix(color, Mud, Smooth((StyleRules.WaterLevel - lift) / 0.5));
            double shade = 0.86 + 0.28 * fine;
            color = (color.R * shade, color.G * shade, color.B * shade);

            // Des bancs de galets affleurent devant la rive du lac ; un bras d'eau les en sépare toujours.
            double bar = e.Kind == ShoreKind.Lake && inside > line + BarFrom && !_calm.Frozen(x, z) ? Bar(x, z, inside - line) * (1 - _calm.Busy(x, z)) : 0;
            if (bar > 0)
            {
                double top = Deep + 0.93 * bar;
                lift = Math.Max(lift, top);
                color = Mix(Mix(Mud, Gravel, 0.6), Gravel, Smooth((top - StyleRules.WaterLevel) / 0.06));
                color = (color.R * shade, color.G * shade, color.B * shade);
            }

            // Au large : hauts-fonds clairs et roselières, en grandes anses sur le lac ; ni sur la bande qui gèle, ni devant un ouvrage.
            double shallow = 0, reeds = 0;
            if (inside > line - 0.6 && e.Kind != ShoreKind.River && !_calm.Frozen(x, z))
            {
                double off = inside - line, bed = ReedWidth(e.Kind, x, z);
                reeds = bed <= 0.3 ? 0 : (1 - Smooth((off - bed + 0.8) / 0.8)) * Smooth((off + 0.6) / 0.4) * (1 - _calm.Busy(x, z));
                double far = e.Kind == ShoreKind.Lake ? 2.5 + 17 * Math.Pow(FloodCourse.Wander(x / 27 - 3, z / 27 + 60), 1.4) + 2 * FloodCourse.Wander(x / 6, z / 6 + 9)
                    : 1.2 + 3 * FloodCourse.Wander(x / 7 + 30, z / 7);
                shallow = Math.Max(1 - Smooth(off / Math.Min(Reach - 1, Math.Max(far, bed + 1))), Smooth(bar * 1.5));
            }
            return new ShorePoint(inside, e.Kind, line, lift, alpha, color, shallow, reeds);
        }

        /// <summary>Les grandes plages du lac (0 à 1), larges d'une trentaine de mètres.</summary>
        private static double Cove(double x, double z) => Smooth((FloodCourse.Wander(x / 31 + 9, z / 31 - 17) - 0.48) / 0.2);

        /// <summary>Largeur (m) d'une roselière devant la rive, à cet endroit : jusqu'à 9 m sur le lac, 2,4 m sur l'étang ; nulle devant une plage.</summary>
        private static double ReedWidth(ShoreKind kind, double x, double z)
        {
            if (kind == ShoreKind.River) return 0;
            if (kind == ShoreKind.Pond)
                return 2.4 * Smooth((0.65 * FloodCourse.Wander(x / 7.5 + 150, z / 7.5 - 20) + 0.35 * FloodCourse.Wander(x / 2.6, z / 2.6 + 80) - 0.44) / 0.2);
            double grove = 0.68 * FloodCourse.Wander(x / 29 + 150, z / 29 - 20) + 0.32 * FloodCourse.Wander(x / 8, z / 8 + 80);
            return 11 * Smooth((grove - 0.40) / 0.26) * (1 - Cove(x, z));
        }

        /// <summary>Un banc de galets du lac (0 à 1) à <paramref name="off"/> m de la ligne d'eau.</summary>
        private static double Bar(double x, double z, double off) =>
            Smooth((0.7 * FloodCourse.Wander(x / 12 - 200, z / 12 + 35) + 0.3 * FloodCourse.Wander(x / 3.7, z / 3.7 - 90) - 0.55) / 0.2)
            * Smooth((off - BarFrom) / 1.4) * (1 - Smooth((off - BarTo + 2.5) / 2.5));

        /// <summary>
        /// Profondeur (m) du lit creusé dans le terrain à <paramref name="inside"/> m dans l'eau. Le terrain de Unity a des mailles d'un demi-mètre à un
        /// mètre : son lit descend un peu avant celui de la rive dessinée, qui reste toujours au-dessus de lui près du bord.
        /// </summary>
        public static double Dig(double inside) => StyleRules.RiverBed * Smooth((inside + 0.25) / 0.8);

        /// <summary>Part de terre mouillée peinte dans le terrain : sous l'eau seulement ; la terre du bord est celle de la rive dessinée.</summary>
        public static double Wet(double inside) => Smooth((inside - 0.1) / 0.8);

        /// <summary>L'herbe pousse-t-elle en (<paramref name="x"/>, <paramref name="z"/>) ? Jusqu'au bord de la berge abrupte, pas sur une plage.</summary>
        public bool Grass(double x, double z)
        {
            ShorePoint p = At(x, z);
            return p.Inside < -0.45 && p.Alpha < 0.45;
        }

        // --- Les maillages --------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// La rive dans le rectangle donné, posée sur <paramref name="ground"/> : une grille de <see cref="Cell"/> m le long des bords, sans la
        /// partie du pré où elle ne se voit pas, ni l'eau profonde. Elle s'ouvre sous l'eau : la ligne d'eau est là où l'eau la coupe.
        /// </summary>
        public ShoreMesh Bank((double MinX, double MinZ, double MaxX, double MaxZ) rect, Func<double, double, double> ground)
        {
            if (ground is null) throw new ArgumentNullException(nameof(ground));
            var mesh = new ShoreMesh();
            foreach (bool lake in new[] { false, true })
                Grid(rect, Cell, lake ? BarTo + Most : Math.Max(Land, Most + Under), k => k == ShoreKind.Lake == lake, p => (p.Kind == ShoreKind.Lake) == lake &&  p.Alpha > 0.02 && (p.Inside < (p.Kind == ShoreKind.River ? Most + Under : p.Line + Under) || p.Lift > -0.95), (p, x, z) => (ground(x, z) + p.Lift, p.Color, p.Alpha), mesh);
            return mesh;
        }

        /// <summary>Un gué de la rivière (« riviere_…_gue_… ») : hors d'une crue, on y passe à pied sec et ce n'est plus un obstacle de la session.</summary>
        public static bool IsFord(string? id) => id != null && id.StartsWith("riviere", StringComparison.Ordinal) && id.Contains("_gue_");

        /// <summary>
        /// Les gués ouverts <paramref name="fords"/> (l'emprise de chacun) : un lit de galets mouillés, à fleur de sol, d'un bout de rivière à l'autre ; ajouté à
        /// <paramref name="mesh"/> (<see cref="Bank"/>). On y marche : rien n'y est creusé.
        /// </summary>
        public static void Fords(IEnumerable<IReadOnlyList<(double X, double Z)>> fords, Func<double, double, double> ground, ShoreMesh mesh)
        {
            if (fords is null) throw new ArgumentNullException(nameof(fords));
            if (ground is null) throw new ArgumentNullException(nameof(ground));
            if (mesh is null) throw new ArgumentNullException(nameof(mesh));
            foreach (var ford in fords)
            {
                int c0 = (int)Math.Floor((ford.Min(p => p.X) - 1.5) / Cell), c1 = (int)Math.Ceiling((ford.Max(p => p.X) + 1.5) / Cell);
                int r0 = (int)Math.Floor((ford.Min(p => p.Z) - 1.5) / Cell), r1 = (int)Math.Ceiling((ford.Max(p => p.Z) + 1.5) / Cell), wide = c1 - c0 + 1, start = mesh.Vertices.Count;
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        double x = c * Cell, z = r * Cell, inside = StyleRules.InsideDistance(x, z, ford), rough = FloodCourse.Wander(x / 1.3, z / 1.3 + 25);
                        double wet = Smooth((inside + 0.3 * rough) / 1.1), shade = 0.8 + 0.4 * rough;
                        var color = Mix(Gravel, Mix(Mud, Gravel, 0.45), wet);
                        mesh.Add(x, ground(x, z) + 0.05, z, (color.R * shade, color.G * shade, color.B * shade), 0.95 * Smooth((inside + 0.9 - 0.7 * rough) / 0.9));
                    }
                for (int r = 0; r < r1 - r0; r++)
                    for (int c = 0; c + 1 < wide; c++)
                    {
                        int a = start + r * wide + c, b = a + wide;
                        if (Math.Max(Math.Max(mesh.Colors[a].A, mesh.Colors[a + 1].A), Math.Max(mesh.Colors[b].A, mesh.Colors[b + 1].A)) <= 0) continue;
                        mesh.Triangle(a, b, b + 1);
                        mesh.Triangle(a, b + 1, a + 1);
                    }
            }
        }

        /// <summary>
        /// Le voile clair des hauts-fonds et la teinte des roselières, à un doigt au-dessus de l'eau, sur l'étang et les lacs du rectangle : mailles
        /// de 1 m sur l'étang, de 2 m sur le lac.
        /// </summary>
        public ShoreMesh Shoals((double MinX, double MinZ, double MaxX, double MaxZ) rect)
        {
            var mesh = new ShoreMesh();
            foreach ((ShoreKind kind, double cell) in new[] { (ShoreKind.Pond, 1.0), (ShoreKind.Lake, 2.0) })
                Grid(rect, cell, kind == ShoreKind.Lake ? Reach : 5, k => k == kind, p => p.Kind == kind && Veil(p).Alpha > 0.01,
                    (p, x, z) => (StyleRules.WaterLevel + 0.02, Veil(p).Color, Veil(p).Alpha), mesh);
            return mesh;
        }

        /// <summary>
        /// Couleur et opacité du voile : à demi opaque au ras de la rive, un peu plus sur une roselière. L'opacité est écrite pour la matière de la
        /// berge, qui la passe dans une courbe (rien sous 0,25, tout à 0,75 : <c>BergeOpacite</c>) : c'est ici son inverse.
        /// </summary>
        private static ((double R, double G, double B) Color, double Alpha) Veil(ShorePoint p)
        {
            if (p.Inside < -0.8) return (Shoal, 0);
            double shown = Math.Max(0.58 * p.Shallow, 0.78 * p.Reeds);
            return (Mix(Shoal, ReedBed, p.Reeds), shown < 0.01 ? 0 : 0.25 + 0.5 * (0.5 - Math.Sin(Math.Asin(1 - 2 * shown) / 3)));
        }

        private ShoreMesh Grid((double MinX, double MinZ, double MaxX, double MaxZ) rect, double cell, double reach, Func<ShoreKind, bool> kinds, Func<ShorePoint, bool> shown,
            Func<ShorePoint, double, double, (double Y, (double R, double G, double B) Color, double Alpha)> vertex, ShoreMesh? into = null)
        {
            ShoreMesh mesh = into ?? new ShoreMesh();
            var cells = new HashSet<(int C, int R)>();
            var order = new List<(int C, int R)>();
            foreach (Edge e in _edges)
            {
                if (!kinds(e.Kind)) continue;
                if (Math.Max(e.X0, e.X1) < rect.MinX - reach || Math.Min(e.X0, e.X1) > rect.MaxX + reach || Math.Max(e.Z0, e.Z1) < rect.MinZ - reach || Math.Min(e.Z0, e.Z1) > rect.MaxZ + reach) continue;
                foreach (var at in Along(e, cell, reach))
                    if (at.C * cell >= rect.MinX && (at.C + 1) * cell <= rect.MaxX && at.R * cell >= rect.MinZ && (at.R + 1) * cell <= rect.MaxZ && cells.Add(at)) order.Add(at);
            }
            var points = new Dictionary<(int, int), (ShorePoint Point, int Index)>();
            ShorePoint Get(int c, int r)
            {
                if (!points.TryGetValue((c, r), out var known)) points[(c, r)] = known = (At(c * cell, r * cell), -1);
                return known.Point;
            }
            int Vertex(int c, int r)
            {
                var known = points[(c, r)];
                if (known.Index >= 0) return known.Index;
                double x = c * cell, z = r * cell;
                var v = vertex(known.Point, x, z);
                int index = mesh.Add(x, v.Y, z, v.Color, v.Alpha);
                points[(c, r)] = (known.Point, index);
                return index;
            }
            foreach ((int c, int r) in order)
            {
                if (!(shown(Get(c, r)) | shown(Get(c + 1, r)) | shown(Get(c, r + 1)) | shown(Get(c + 1, r + 1)))) continue;
                int a = Vertex(c, r), b = Vertex(c + 1, r), d = Vertex(c, r + 1), f = Vertex(c + 1, r + 1);
                // La diagonale suit la pente : la ligne d'eau, coupée par l'eau, n'a pas de dents.
                if (Math.Abs(mesh.Vertices[a].Y - mesh.Vertices[f].Y) <= Math.Abs(mesh.Vertices[b].Y - mesh.Vertices[d].Y))
                {
                    mesh.Triangle(a, d, f);
                    mesh.Triangle(a, f, b);
                }
                else
                {
                    mesh.Triangle(a, d, b);
                    mesh.Triangle(b, d, f);
                }
            }
            return mesh;
        }

        /// <summary>
        /// Hauteurs (m) entre lesquelles la neige gagne la rive et sous lesquelles rien ne suit la saison (<c>_Sec</c> de Berge.shader) : au-dessus de l'eau du
        /// lit creusé, et de celle des cases lointaines (<see cref="Far"/>, eau à <paramref name="water"/>).
        /// </summary>
        public static readonly (double From, double To) Dry = (StyleRules.WaterLevel + 0.06, StyleRules.WaterLevel + 0.22);

        /// <inheritdoc cref="Dry"/>
        public static (double From, double To) FarDry(double water) => (water + 0.018, water + 0.028);

        /// <summary>De combien (m) la terre et les roselières lointaines dépassent de l'eau.</summary>
        private const double FarLand = 0.03, FarReeds = 0.015;

        /// <summary>De combien (m) la rive lointaine du lac s'écarte de son bord, au plus : la roselière et son fond (test).</summary>
        internal const double FarReach = 20;

        /// <summary>Le raccord de deux bords : leur bissectrice, telle qu'avancer de a m sur elle éloigne de a m de chacun, et la plus petite de leurs deux eaux.</summary>
        private readonly struct Joint
        {
            public Joint(double x, double z, ShoreKind kind)
            {
                X = x;
                Z = z;
                Kind = kind;
            }

            public readonly double X, Z;
            public readonly ShoreKind Kind;
        }

        private Joint? JointOf(int edge, bool end)
        {
            Edge e = _edges[edge];
            double x = end ? e.X1 : e.X0, z = end ? e.Z1 : e.Z0, best = 0.05;
            int other = -1;
            for (int i = 0; i < _edges.Length; i++)
            {
                if (i == edge) continue;
                Edge o = _edges[i];
                double d = Math.Min(Math.Sqrt((o.X0 - x) * (o.X0 - x) + (o.Z0 - z) * (o.Z0 - z)), Math.Sqrt((o.X1 - x) * (o.X1 - x) + (o.Z1 - z) * (o.Z1 - z)));
                if (d >= best) continue;
                best = d;
                other = i;
            }
            if (other < 0) return null;
            Edge n = _edges[other];
            double k = 1 / Math.Max(0.35, 1 + e.Nx * n.Nx + e.Nz * n.Nz);
            return new Joint((e.Nx + n.Nx) * k, (e.Nz + n.Nz) * k, (ShoreKind)Math.Min((int)e.Kind, (int)n.Kind));
        }

        /// <summary>
        /// La rive des cases lointaines (l'eau y est à plat, <paramref name="water"/> m au-dessus d'un sol non creusé) : un ruban le long des bords,
        /// lui-même coupé au rectangle (<see cref="ShoreMesh.Cut"/> : chaque case montre sa part, un bord de la voisine compris), hors de <paramref name="hole"/> (la fenêtre peinte) : la même ligne d'eau que de près, et les roselières du lac. Deux
        /// bords qui se touchent partagent la bissectrice de leur coin : ni trou côté terre, ni bandes l'une sur l'autre côté eau.
        /// </summary>
        public ShoreMesh Far((double MinX, double MinZ, double MaxX, double MaxZ) rect, (double MinX, double MinZ, double MaxX, double MaxZ)? hole, double water)
        {
            var mesh = new ShoreMesh();
            var parts = CellDecor.Outside(rect, hole);
            if (parts.Count == 0) return mesh;
            for (int n = 0; n < _edges.Length; n++)
            {
                Edge e = _edges[n];
                double step = e.Kind == ShoreKind.Lake ? 4 : 2.5, wide = e.Kind == ShoreKind.Lake ? FarReach : 8;
                if (Math.Max(e.X0, e.X1) < rect.MinX - wide || Math.Min(e.X0, e.X1) > rect.MaxX + wide || Math.Max(e.Z0, e.Z1) < rect.MinZ - wide || Math.Min(e.Z0, e.Z1) > rect.MaxZ + wide) continue;
                Joint? start = _joints[2 * n], end = _joints[2 * n + 1];
                double ux = (e.X1 - e.X0) / e.Length, uz = (e.Z1 - e.Z0) / e.Length;
                foreach (var piece in CellDecor.ClipPolyline(new[] { (e.X0, e.Z0), (e.X1, e.Z1) }, (rect.MinX - wide, rect.MinZ - wide, rect.MaxX + wide, rect.MaxZ + wide)))
                {
                    // Les mêmes rangées d'une case à l'autre : elles partent du début du bord, pas de la coupe.
                    double from = (piece[0].X - e.X0) * ux + (piece[0].Z - e.Z0) * uz, to = (piece[piece.Count - 1].X - e.X0) * ux + (piece[piece.Count - 1].Z - e.Z0) * uz;
                    int rows = Math.Max(1, (int)Math.Ceiling(e.Length / step)), before = -1;
                    for (int i = Math.Max(0, (int)Math.Floor(from / e.Length * rows)); i <= Math.Min(rows, (int)Math.Ceiling(to / e.Length * rows)); i++)
                    {
                        int at = mesh.Vertices.Count;
                        FarRow(mesh, e, ux, uz, e.Length * i / rows, i == 0 ? start : i == rows ? end : null, start, end, water);
                        if (before >= 0)
                            for (int k = 0; k + 1 < at - before; k++)
                            {
                                FarTriangle(mesh, before + k, at + k, before + k + 1);
                                FarTriangle(mesh, before + k + 1, at + k, at + k + 1);
                            }
                        before = at;
                    }
                }
            }
            return mesh.Cut(parts);
        }

        /// <summary>Une rangée du ruban, à <paramref name="s"/> m du début du bord ; sur un coin (<paramref name="here"/>), la même pour ses deux bords.</summary>
        private void FarRow(ShoreMesh mesh, Edge e, double ux, double uz, double s, Joint? here, Joint? start, Joint? end, double water)
        {
            double x = e.X0 + ux * s, z = e.Z0 + uz * s, nx = here?.X ?? e.Nx, nz = here?.Z ?? e.Nz;
            ShoreKind kind = here?.Kind ?? e.Kind;
            ShorePoint p = At(x + nx * 0.8, z + nz * 0.8), land = At(x - nx * 0.6, z - nz * 0.6);
            double fx = x + nx * 2, fz = z + nz * 2, bed = _calm.Busy(fx, fz) > 0.1 || _calm.Frozen(fx, fz) ? 0 : ReedWidth(kind, fx, fz), beach = Smooth((p.Line - 0.4) / 0.8);
            double cove = kind == ShoreKind.Lake ? Cove(x, z) : 0, back = 0.8 + 1.4 * beach + 4 * cove;
            var shore = Mix(Turf, land.Color, 0.35 + 0.65 * Math.Max(beach, cove));
            bool reeds = bed > 0.3;
            // Un bras de 3 m : les fonds de ses deux rives ne se croisent pas au milieu.
            double most = kind == ShoreKind.River ? 1.45 : double.PositiveInfinity, line = Math.Min(p.Line, most - 0.25), deep = line + Math.Max(0.5, bed);
            Put(-back, water + FarLand, shore, 0);
            Put(-0.35, water + FarLand, shore, 0.85);
            Put(line, water + (reeds ? FarReeds : 0), Mix(p.Color, ReedBed, reeds ? 0.7 : 0), 1);
            Put(Math.Min(most - 0.1, deep), water - (reeds ? 0.002 : 0.05), reeds ? ReedBed : Mud, 1);
            Put(Math.Min(most, deep + 0.4), water - 0.08, reeds ? ReedBed : Mud, 1);

            void Put(double across, double y, (double R, double G, double B) color, double alpha)
            {
                double along = s, off = across;
                if (here is Joint j)
                {
                    along += (j.X * ux + j.Z * uz) * across;
                    off = (j.X * e.Nx + j.Z * e.Nz) * across;
                }
                else
                {
                    // Près d'un coin, une rangée s'arrête à la bissectrice.
                    double low = start is Joint a ? (a.X * ux + a.Z * uz) * across : double.NegativeInfinity, high = end is Joint b ? e.Length + (b.X * ux + b.Z * uz) * across : double.PositiveInfinity;
                    along = low > high ? (low + high) / 2 : Math.Max(low, Math.Min(high, along));
                }
                mesh.Add(e.X0 + ux * along + e.Nx * off, y, e.Z0 + uz * along + e.Nz * off, color, alpha);
            }
        }

        private static void FarTriangle(ShoreMesh mesh, int a, int b, int c)
        {
            var (ax, _, az) = mesh.Vertices[a];
            var (bx, _, bz) = mesh.Vertices[b];
            var (cx, _, cz) = mesh.Vertices[c];
            if (Math.Abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax)) > 1e-6) mesh.Triangle(a, b, c);   // les rangées arrêtées à la bissectrice se confondent
        }

        // --- Ce qui pousse et ce qui traîne au bord -------------------------------------------------------------------------------------------

        private delegate void Spot(double x, double z, double nx, double nz, ShoreKind kind, int seed);

        /// <summary>Un point tous les <paramref name="step"/> m du bord, à <paramref name="clear"/> m des chemins ; ni près d'un ouvrage, ni sur la glace.</summary>
        /// <remarks><paramref name="window"/> : seuls les points à moins de <see cref="Reach"/> m de ce rectangle (les mêmes que sans lui) ; null : partout.</remarks>
        private void Walk(double step, double clear, IReadOnlyList<StyleRoad> roads, (double MinX, double MinZ, double MaxX, double MaxZ)? window, Spot spot)
        {
            var w = window ?? (double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
            foreach (Edge e in _edges)
            {
                if (Math.Max(e.X0, e.X1) < w.MinX - Reach || Math.Min(e.X0, e.X1) > w.MaxX + Reach || Math.Max(e.Z0, e.Z1) < w.MinZ - Reach || Math.Min(e.Z0, e.Z1) > w.MaxZ + Reach) continue;
                double ux = (e.X1 - e.X0) / e.Length, uz = (e.Z1 - e.Z0) / e.Length;
                for (int i = 0; (i + 0.5) * step < e.Length; i++)
                {
                    int seed = unchecked((int)(FloodCourse.Dice((long)Math.Round(e.X0 * 10) + i * 7919L, (long)Math.Round(e.Z0 * 10) + 31L * (e.Nx >= 0 ? 1 : 2)) * int.MaxValue));
                    double t = (i + 0.5 + 0.7 * (Part(seed, 0) - 0.5)) * step, x = e.X0 + ux * t, z = e.Z0 + uz * t;
                    if (x < w.MinX - Reach || x > w.MaxX + Reach || z < w.MinZ - Reach || z > w.MaxZ + Reach) continue;
                    if (_calm.At(x, z) > 0.4 || _calm.Frozen(x + e.Nx * 2, z + e.Nz * 2)) continue;
                    if (TownRules.RoadAt(x, z, roads).Edge < clear) continue;
                    spot(x, z, e.Nx, e.Nz, e.Kind, seed);
                }
            }
        }

        /// <summary>L'étang, les lacs et la rivière du village : la rivière en rase campagne est garnie par <see cref="RiverDecor"/>.</summary>
        private Func<ShoreKind, double, double, bool> Mine(AdventureMap map)
        {
            var open = map.Obstacles.Where(o => o.Low && RiverDecor.Open(o.Id)).Select(Points).ToList();
            return (kind, x, z) => kind != ShoreKind.River || !open.Any(w => StyleRules.InsideDistance(x, z, w) > -0.3);
        }

        /// <summary>
        /// Pierres et galets : par poignées le long des plages ; sur le lac, des rochers à fleur d'eau devant la rive. Sur la berge, rien que des
        /// galets (on n'y bute pas) ; ce qui dépasse est dans l'eau, où l'on ne marche pas.
        /// </summary>
        public IReadOnlyList<RiverStone> Stones(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            var mine = Mine(map);
            var stones = new List<RiverStone>();
            Walk(1.5, 1.6, map.Roads, window, (x, z, nx, nz, kind, seed) =>
            {
                if (!mine(kind, x, z)) return;
                double heap = FloodCourse.Wander(x / 11 - 70, z / 11 + 14);
                if (Part(seed, 1) > 0.12 + 1.3 * Smooth((heap - 0.5) / 0.3)) return;
                double radius = 0.12 + 0.3 * Part(seed, 2) * Part(seed, 3), line = At(x + nx * 0.6, z + nz * 0.6).Line, across = line - 0.45 + 1.1 * Part(seed, 4);
                Put(across, radius, across > 0 ? StyleRules.WaterLevel + radius * (0.45 + 0.5 * Part(seed, 5)) : radius * 0.55, 0);
                if (kind != ShoreKind.Lake || Part(seed, 6) > 0.3 * Smooth((heap - 0.6) / 0.2)) return;
                radius = 0.4 + 0.6 * Part(seed, 7);
                if (_calm.Busy(x + nx * 2.5, z + nz * 2.5) > 0) return;
                Put(line + 0.5 + 3.5 * Part(seed, 8), radius, StyleRules.WaterLevel + 0.08 + 0.55 * radius * Part(seed, 9), 1);

                void Put(double at, double r, double top, int rank) =>
                    stones.Add(new RiverStone(x + nx * at, z + nz * at, r, top, 360 * Part(seed, 10 + rank), unchecked(seed * 4 + rank)));
            });
            return stones;
        }

        /// <summary>Les roseaux : en touffes au bord et dans l'eau, dans toute l'épaisseur des roselières du lac (x, z, tour en degrés, taille).</summary>
        public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Reeds(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            var mine = Mine(map);
            var reeds = new List<(double X, double Z, double Yaw, double Scale)>();
            Walk(0.75, 2.2, map.Roads, window, (x, z, nx, nz, kind, seed) =>
            {
                if (!mine(kind, x, z)) return;
                double line = At(x + nx * 0.6, z + nz * 0.6).Line, depth = kind == ShoreKind.Lake ? 11.2 : kind == ShoreKind.Pond ? 2.4 : 0.7;
                for (int k = 0; k * 0.8 < depth; k++)
                {
                    double across = line - 0.35 + (k + Part(seed, 20 + k)) * 0.8, px = x + nx * across + 0.5 * (Part(seed, 40 + k) - 0.5), pz = z + nz * across + 0.5 * (Part(seed, 60 + k) - 0.5);
                    double grove;
                    if (kind == ShoreKind.River) grove = Smooth((FloodCourse.Wander(x / 8 + 90, z / 8) - 0.58) / 0.15);
                    else
                    {
                        ShorePoint p = At(px, pz);
                        if (p.Inside < 0) continue;
                        grove = p.Reeds;
                    }
                    if (Part(seed, 80 + k) > 0.92 * grove) continue;
                    reeds.Add((px, pz, 360 * Part(seed, 100 + k), (kind == ShoreKind.Lake ? 0.85 : 0.6) + 0.45 * grove * Part(seed, 120 + k)));
                }
            });
            return reeds;
        }

        /// <summary>L'herbe qui retombe sur la berge abrupte : de petites touffes à la lèvre, rares derrière une plage (comme <see cref="Reeds"/>).</summary>
        public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Tufts(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            var mine = Mine(map);
            var tufts = new List<(double X, double Z, double Yaw, double Scale)>();
            Walk(0.45, 0.5, map.Roads, window, (x, z, nx, nz, kind, seed) =>
            {
                if (!mine(kind, x, z)) return;
                double beach = Smooth((At(x + nx * 0.4, z + nz * 0.4).Line - 0.4) / 0.8);
                if (Part(seed, 1) > 0.95 - 0.75 * beach) return;
                double across = -0.2 - (0.5 + 1.6 * beach) * Part(seed, 2);
                tufts.Add((x + nx * across, z + nz * across, 360 * Part(seed, 3), 0.2 + 0.24 * Part(seed, 4)));
            });
            return tufts;
        }

        /// <summary>Des racines qui sortent de la berge abrupte et plongent dans l'eau, par deux ou trois, de loin en loin.</summary>
        public IReadOnlyList<ShoreRoot> Roots(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            var roots = new List<ShoreRoot>();
            Walk(9, 2.5, map.Roads, window, (x, z, nx, nz, kind, seed) =>
            {
                double line = At(x + nx * 0.4, z + nz * 0.4).Line;
                if (line > 0.75 || Part(seed, 1) > 0.6) return;
                for (int k = 0; k < 2 + (int)(2 * Part(seed, 2)); k++)
                {
                    double slide = 0.32 * k - 0.4 + 0.2 * Part(seed, 10 + k), turn = 0.9 * (Part(seed, 20 + k) - 0.5);
                    double dx = nx * Math.Cos(turn) - nz * Math.Sin(turn), dz = nx * Math.Sin(turn) + nz * Math.Cos(turn);
                    double px = x - nx * 0.5 - nz * slide, pz = z - nz * 0.5 + nx * slide;
                    if (At(px, pz).Inside > -0.3) continue;
                    roots.Add(new ShoreRoot(px, pz, dx, dz, 1.1 + line + 0.5 * Part(seed, 30 + k), 0.035 + 0.045 * Part(seed, 40 + k), unchecked(seed * 4 + k)));
                }
            });
            return roots;
        }

        /// <summary>
        /// La forme d'une racine, sommets dans le monde (hauteur par rapport au sol) : cinq pans sur six anneaux, de plus en plus fine ; elle suit la
        /// berge, collée à elle, et finit sous l'eau.
        /// </summary>
        public StyleMesh RootShape(ShoreRoot root)
        {
            const int Sides = 5, Rings = 6;
            var mesh = new StyleMesh();
            var spine = new (double X, double Y, double Z)[Rings];
            for (int i = 0; i < Rings; i++)
            {
                double t = i / (Rings - 1.0), sway = 0.16 * (FloodCourse.Dice(root.Seed, i * 31L + 5) - 0.5) * (i == 0 ? 0 : 1);
                double x = root.X + root.DirX * root.Length * t - root.DirZ * sway, z = root.Z + root.DirZ * root.Length * t + root.DirX * sway;
                double radius = root.Radius * (1 - 0.7 * t);
                spine[i] = (x, i == 0 ? -radius : Math.Max(At(x, z).Lift, StyleRules.WaterLevel - 0.25) + radius * 0.35, z);
            }
            for (int i = 0; i < Rings; i++)
            {
                double radius = root.Radius * (1 - 0.7 * i / (Rings - 1.0));
                for (int k = 0; k <= Sides; k++)
                {
                    double a = 2 * Math.PI * (k % Sides) / Sides, side = Math.Cos(a) * radius;
                    mesh.Vertex(new StyleVector(spine[i].X - root.DirZ * side, spine[i].Y + Math.Sin(a) * radius, spine[i].Z + root.DirX * side), (k * 0.12, i * 0.3));
                }
            }
            for (int i = 0; i + 1 < Rings; i++)
                for (int k = 0; k < Sides; k++)
                {
                    int p = i * (Sides + 1) + k, q = p + Sides + 1;
                    double a = 2 * Math.PI * (k + 0.5) / Sides;
                    var outward = new StyleVector(-root.DirZ * Math.Cos(a), Math.Sin(a), root.DirX * Math.Cos(a));
                    mesh.Indexed(p, q, p + 1, outward);
                    mesh.Indexed(p + 1, q, q + 1, outward);
                }
            return mesh;
        }

        /// <summary>De combien (m) descend le pied d'une plante posée en (<paramref name="x"/>, <paramref name="z"/>) : sur la berge, ou un peu sous l'eau.</summary>
        public float Foot(double x, double z)
        {
            ShorePoint p = At(x, z);
            return p.Inside < -Lip || double.IsInfinity(p.Inside) && p.Inside < 0 ? 0f : (float)Math.Max(StyleRules.WaterLevel - 0.25, p.Lift) - 0.03f;
        }

        private static double Part(int seed, int draw) => FloodCourse.Dice(seed, draw * 31L + 7);

        private static double Mix(double a, double b, double t) => a + (b - a) * t;

        private static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
            (Mix(a.R, b.R, t), Mix(a.G, b.G, t), Mix(a.B, b.B, t));

        private static double Smooth(double t) => !(t > 0) ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
    }

    /// <summary>
    /// V3.29.1 : les places où la rive reste sage (la ligne d'eau près du vrai bord, ni roseaux, ni pierres) : pont, moulin, murets qui finissent dans
    /// l'eau, pontons, postes de pêche, portes du bord de l'eau, pied des chutes ; et la bande du lac qui gèle, où l'on marche en hiver.
    /// </summary>
    public sealed class ShoreCalm
    {
        /// <summary>Les postes de pêche du bord de l'eau (<c>fishing.json</c> ; un test les relit) : le bouchon tombe à deux ou trois mètres, dans l'eau.</summary>
        public static readonly IReadOnlyList<(double X, double Z)> FishingPosts = new[] { (-9.0, -54.0), (20.0, -54.0), (3.0, -11.0) };

        /// <summary>Largeur (m) du retour à la rive libre autour d'une place.</summary>
        private const double Fade = 2;

        public static readonly ShoreCalm None = new ShoreCalm(Array.Empty<(double, double, double)>(), Array.Empty<(double, double, double)>(), Array.Empty<IReadOnlyList<(double, double)>>());

        private readonly (double X, double Z, double Radius)[] _spots, _busy;
        private readonly IReadOnlyList<IReadOnlyList<(double X, double Z)>> _ice;

        /// <param name="spots">Où la ligne d'eau reste près du vrai bord : le pied d'un ouvrage.</param>
        /// <param name="busy">Où rien ne pousse dans l'eau : pontons, barques, ligne des pêcheurs.</param>
        /// <param name="ice">La bande du lac qui gèle.</param>
        public ShoreCalm(IReadOnlyList<(double X, double Z, double Radius)> spots, IReadOnlyList<(double X, double Z, double Radius)> busy, IReadOnlyList<IReadOnlyList<(double X, double Z)>> ice)
        {
            _spots = (spots ?? throw new ArgumentNullException(nameof(spots))).ToArray();
            _busy = _spots.Concat(busy ?? throw new ArgumentNullException(nameof(busy))).ToArray();
            _ice = ice ?? throw new ArgumentNullException(nameof(ice));
        }

        public IReadOnlyList<(double X, double Z, double Radius)> Spots => _spots;

        public static ShoreCalm Of(AdventureMap whole)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var spots = new List<(double X, double Z, double Radius)>();
            var busy = new List<(double X, double Z, double Radius)>();
            var waters = whole.Obstacles.Where(o => o.Low && o.Id.StartsWith("riviere", StringComparison.Ordinal)).ToList();
            var shapes = waters.Select(ShoreLooks.Points).ToList();
            var boxes = shapes.Select(w => (X0: w.Min(p => p.X), Z0: w.Min(p => p.Z), X1: w.Max(p => p.X), Z1: w.Max(p => p.Z))).ToList();
            if (ShoreLooks.Gap(waters) is (double x0, double z0, double x1, double z1)) spots.Add(((x0 + x1) / 2, (z0 + z1) / 2, 2.8));
            foreach (LakePlacement p in LakeLooks.Layout(whole.Obstacles, whole.Roads))
            {
                if (p.Prop == LakeProp.Reeds) continue;
                busy.Add((p.X, p.Z, 2.6));
                if (p.Id.EndsWith("/troncon1", StringComparison.Ordinal)) spots.Add((p.X, p.Z, 2.4));
            }
            foreach (var post in FishingPosts)
            {
                spots.Add((post.X, post.Z, 1.6));
                // Sa ligne, vers le milieu de l'eau, jusqu'au bouchon.
                var water = shapes.OrderByDescending(w => StyleRules.InsideDistance(post.X, post.Z, w)).FirstOrDefault();
                if (water is null || ShoreLooks.KindOf(water) == ShoreKind.River) continue;
                double dx = water.Average(p => p.X) - post.X, dz = water.Average(p => p.Z) - post.Z, l = Math.Max(1e-6, Math.Sqrt(dx * dx + dz * dz));
                for (double d = 1.5; d <= FishingLook.CastDistance; d += 1.5) busy.Add((post.X + dx / l * d, post.Z + dz / l * d, 1));
            }
            foreach (MapDoor door in whole.Doors) Touch(door.X, door.Z, 8, 6);
            foreach (SpaceObstacle o in waters.Where(o => ValleyLooks.PieceFor(o.Id) == ValleyPiece.Bridge))
            {
                var p = ShoreLooks.Points(o);
                spots.Add((p.Average(q => q.X), p.Average(q => q.Z), 4));
            }
            // Ce qui est bâti au ras de l'eau : le moulin, les murets, les falaises (le pied de la cascade), chaque mètre de son bord.
            foreach (SpaceObstacle o in whole.Obstacles)
            {
                if (o.Id.StartsWith("riviere", StringComparison.Ordinal)) continue;
                var p = ShoreLooks.Points(o);
                double ox0 = p.Min(q => q.X) - 1, oz0 = p.Min(q => q.Z) - 1, ox1 = p.Max(q => q.X) + 1, oz1 = p.Max(q => q.Z) + 1;
                if (!boxes.Any(b => b.X0 < ox1 && b.X1 > ox0 && b.Z0 < oz1 && b.Z1 > oz0)) continue;
                for (int i = 0; i < p.Count; i++)
                {
                    var a = p[i];
                    var b = p[(i + 1) % p.Count];
                    int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))));
                    for (int k = 0; k < n; k++) Touch(a.X + (b.X - a.X) * k / n, a.Z + (b.Z - a.Z) * k / n, 1.1, 1.2);
                }
            }
            return new ShoreCalm(spots, busy, waters.Where(o => WinterLook.IceWater(o.Id)).Select(ShoreLooks.Points).ToList());

            void Touch(double x, double z, double reach, double radius)
            {
                for (int i = 0; i < shapes.Count; i++)
                    if (x > boxes[i].X0 - reach && x < boxes[i].X1 + reach && z > boxes[i].Z0 - reach && z < boxes[i].Z1 + reach
                        && StyleRules.InsideDistance(x, z, shapes[i]) > -reach)
                    {
                        spots.Add((x, z, radius));
                        return;
                    }
            }
        }

        /// <summary>Part (0 à 1) de rive sage en ce point : entière autour d'un ouvrage et devant la bande de glace.</summary>
        public double At(double x, double z)
        {
            double calm = Near(_spots, x, z);
            foreach (var strip in _ice)
            {
                double d = StyleRules.InsideDistance(x, z, strip);
                if (d <= -Fade - 3) continue;
                double t = Math.Min(1, (d + Fade + 3) / Fade);
                calm = Math.Max(calm, t * t * (3 - 2 * t));
            }
            return calm;
        }

        /// <summary>Part (0 à 1) d'eau à laisser libre en ce point : ni roseaux, ni rochers.</summary>
        public double Busy(double x, double z) => Near(_busy, x, z);

        private static double Near((double X, double Z, double Radius)[] spots, double x, double z)
        {
            double calm = 0;
            foreach (var s in spots)
            {
                double dx = x - s.X, dz = z - s.Z, d2 = dx * dx + dz * dz, far = s.Radius + Fade;
                if (d2 >= far * far) continue;
                double t = (far - Math.Sqrt(d2)) / Fade;
                calm = Math.Max(calm, t >= 1 ? 1 : t * t * (3 - 2 * t));
                if (calm >= 1) return 1;
            }
            return calm;
        }

        /// <summary>Le point est-il sur la bande du lac qui gèle, ou à moins de 2 m d'elle ? Rien n'y est posé : on y marche en hiver.</summary>
        public bool Frozen(double x, double z) => _ice.Any(strip => StyleRules.InsideDistance(x, z, strip) > -2);
    }
}
