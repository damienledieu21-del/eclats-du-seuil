using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.1 (« les chemins tournent à angle droit, ont une largeur constante et un bord net ») : les chemins de terre tels qu'on les voit. Les
    /// données donnent quelques points et une largeur ; les PNJ, la monture et la neige les suivent toujours. Le chemin dessiné passe par une ligne
    /// adoucie : virages arrondis, léger flottement, largeur qui varie, évasée aux croisements et devant les portes, un raccourci usé en dedans des
    /// virages serrés, de l'herbe au milieu quand on y passe peu. Il ne s'éloigne jamais de plus de <see cref="Most"/> m des points donnés, et la ligne
    /// des données reste toujours sur sa terre. Les rues pavées ne changent pas. Fixe, tiré de la place dans le monde ; sans Unity, sur n'importe quel fil.
    /// </summary>
    public sealed class PathLooks
    {
        /// <summary>Écart (m) au plus entre l'axe dessiné et la ligne des données ; terre (m) gardée au moins autour de la ligne des données.</summary>
        public const double Most = 1.5, Kept = 0.4;

        /// <summary>Fondu (m) au plus du bord d'un chemin dans l'herbe, irrégularités comprises.</summary>
        public const double Ragged = 2.0;

        /// <summary>Un morceau de chemin dessiné : ses deux bouts, ses demi-largeurs (m), sa place le long du chemin, son passage (0 à 1).</summary>
        private readonly struct Piece
        {
            public Piece(double x0, double z0, double h0, double x1, double z1, double h1, double along, double use, int seed)
            {
                X0 = x0;
                Z0 = z0;
                H0 = h0;
                X1 = x1;
                Z1 = z1;
                H1 = h1;
                Along = along;
                Use = use;
                Seed = seed;
            }

            public readonly double X0, Z0, H0, X1, Z1, H1, Along, Use;
            public readonly int Seed;
        }

        private const double IndexCell = 8;

        private static readonly ConditionalWeakTable<IReadOnlyList<StyleRoad>, Lazy<PathLooks>> Known = new ConditionalWeakTable<IReadOnlyList<StyleRoad>, Lazy<PathLooks>>();

        private readonly Dictionary<string, (double X, double Z, double Half)[]> _axes = new Dictionary<string, (double X, double Z, double Half)[]>(StringComparer.Ordinal);
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly Dictionary<(int, int), int[]> _near = new Dictionary<(int, int), int[]>();
        private readonly List<StyleRoad> _paved;

        /// <summary>Les chemins de la carte, ses portes comprises ; calculés une fois, à la première lecture, et gardés avec la liste de ses routes.</summary>
        public static PathLooks Of(AdventureMap map) => Prepare(map).Value;

        /// <summary>
        /// Déclare les chemins de la carte sans les calculer : qui demandera ensuite ceux de sa liste de routes (<see cref="Of(IReadOnlyList{StyleRoad})"/>,
        /// le sol, l'herbe) aura les mêmes, portes comprises. Une fenêtre a les chemins de l'aire entière, calculés une seule fois.
        /// </summary>
        public static Lazy<PathLooks> Prepare(AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            AdventureMap whole = map.Whole;
            Lazy<PathLooks> looks = Known.GetValue(whole.Roads, _ => Shared(whole));
            return ReferenceEquals(map.Roads, whole.Roads) ? looks : Known.GetValue(map.Roads, _ => looks);
        }

        private static readonly List<(string Key, Lazy<PathLooks> Looks)> Recent = new List<(string, Lazy<PathLooks>)>();

        /// <summary>Ceux d'une carte de même relief et de mêmes portes (<see cref="GroundPlan.KeyOf"/>), refaite parce que l'heure a tourné : pas recalculés.</summary>
        private static Lazy<PathLooks> Shared(AdventureMap whole)
        {
            string key = GroundPlan.KeyOf(whole);
            lock (Recent)
            {
                int at = Recent.FindIndex(r => r.Key == key);
                var found = at >= 0 ? Recent[at] : (key, new Lazy<PathLooks>(() => new PathLooks(whole.Roads, whole.Doors.Select(d => (d.X, d.Z)).ToList())));
                if (at >= 0) Recent.RemoveAt(at);
                else if (Recent.Count >= 3) Recent.RemoveAt(0);
                Recent.Add(found);
                return found.Item2;
            }
        }

        /// <summary>Les chemins de la liste <paramref name="roads"/> ; ceux de sa carte si elle a déjà été vue (<see cref="Of(AdventureMap)"/>).</summary>
        public static PathLooks Of(IReadOnlyList<StyleRoad> roads) =>
            Known.GetValue(roads ?? throw new ArgumentNullException(nameof(roads)), r => new Lazy<PathLooks>(() => new PathLooks(r, Array.Empty<(double, double)>()))).Value;

        public PathLooks(IReadOnlyList<StyleRoad> roads, IReadOnlyList<(double X, double Z)> doors)
        {
            if (roads is null) throw new ArgumentNullException(nameof(roads));
            if (doors is null) throw new ArgumentNullException(nameof(doors));
            _paved = roads.Where(r => r.Paved).ToList();
            foreach (StyleRoad road in roads)
            {
                if (road.Paved) continue;
                double use = UseOf(road);
                int seed = StyleRules.Variant(road.Id, 9973);
                (double X, double Z, double Half)[] axis = AxisOf(road, roads, doors, use, seed);
                _axes[road.Id] = axis;
                double along = 0;
                for (int i = 0; i + 1 < axis.Length; i++)
                {
                    var a = axis[i];
                    var b = axis[i + 1];
                    _pieces.Add(new Piece(a.X, a.Z, a.Half, b.X, b.Z, b.Half, along, use, seed));
                    along += Gap((a.X, a.Z), (b.X, b.Z));
                }
                foreach (var cut in Shortcuts(road, use, seed)) _pieces.Add(cut);
            }
            // De la porte au chemin : le passage de ceux qui entrent et sortent.
            foreach (var door in doors)
            {
                RoadHit hit = TownRules.RoadAt(door.X, door.Z, roads);
                if (hit.Road is null || hit.Road.Paved || hit.Edge < 0.3 || hit.Edge > 7) continue;
                double side = hit.Across >= 0 ? 1 : -1, d = hit.Edge + hit.Road.Width / 2 * 0.5;
                double x = door.X + hit.DirZ * side * d, z = door.Z - hit.DirX * side * d;
                if (TownRules.RoadAt(x, z, roads).Edge > 0) continue;   // la porte regarde le bout d'un chemin : rien
                _pieces.Add(new Piece(door.X, door.Z, 0.75, x, z, 1.7, 0, 0.6, 5));
            }
            var near = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece p = _pieces[i];
                double reach = Math.Max(p.H0, p.H1) + Ragged;
                int c0 = Index(Math.Min(p.X0, p.X1) - reach), c1 = Index(Math.Max(p.X0, p.X1) + reach), r0 = Index(Math.Min(p.Z0, p.Z1) - reach), r1 = Index(Math.Max(p.Z0, p.Z1) + reach);
                for (int c = c0; c <= c1; c++)
                    for (int r = r0; r <= r1; r++)
                    {
                        if (!near.TryGetValue((c, r), out List<int> list)) near[(c, r)] = list = new List<int>();
                        list.Add(i);
                    }
            }
            foreach (var pair in near) _near[pair.Key] = pair.Value.ToArray();
        }

        private static int Index(double v) => (int)Math.Floor(v / IndexCell);

        /// <summary>Ce qu'on y passe (0 à 1) : une rue ou une grande route est nue ; un sentier garde son herbe au milieu.</summary>
        public static double UseOf(StyleRoad road)
        {
            if (road is null) throw new ArgumentNullException(nameof(road));
            if (road.Paved || road.Id.StartsWith("grand_rue", StringComparison.Ordinal) || road.Id.StartsWith("rue_", StringComparison.Ordinal) || road.Id.StartsWith("aire_", StringComparison.Ordinal)) return 1;
            if (road.Width >= 4) return 0.8;
            return road.Id.StartsWith("sentier", StringComparison.Ordinal) ? 0.25 : 0.45;
        }

        /// <summary>L'axe dessiné du chemin <paramref name="id"/> et ses demi-largeurs (m) ; vide pour une rue pavée ou un chemin inconnu.</summary>
        public IReadOnlyList<(double X, double Z, double Half)> Axis(string id) =>
            _axes.TryGetValue(id ?? string.Empty, out var axis) ? axis : Array.Empty<(double X, double Z, double Half)>();

        // --- Le tracé -------------------------------------------------------------------------------------------------------------------------

        private static double Sway(StyleRoad road) => Math.Min(0.5, 0.16 * road.Width);

        /// <summary>Un virage des données : sa place, ses deux sens (unitaires), le sinus de son demi-angle, et la place (m) laissée par ses voisins.</summary>
        private sealed class Turn
        {
            public (double X, double Z) At, In, Out;
            public double Half, Room;

            /// <summary>La courbe qui coupe ce coin, commencée à <paramref name="t"/> m de lui : <paramref name="steps"/> + 1 points.</summary>
            public IEnumerable<(double X, double Z)> Curve(double t, int steps)
            {
                (double X, double Z) a = (At.X - In.X * t, At.Z - In.Z * t), b = (At.X + Out.X * t, At.Z + Out.Z * t);
                for (int k = 0; k <= steps; k++)
                {
                    double v = (double)k / steps, u = 1 - v;
                    yield return (u * u * a.X + 2 * u * v * At.X + v * v * b.X, u * u * a.Z + 2 * u * v * At.Z + v * v * b.Z);
                }
            }
        }

        /// <summary>Le virage au point <paramref name="i"/> ; null s'il est droit.</summary>
        private static Turn? Bend(IReadOnlyList<(double X, double Z)> p, int i)
        {
            double before = Gap(p[i - 1], p[i]), after = Gap(p[i], p[i + 1]);
            if (before < 1e-6 || after < 1e-6) return null;
            (double X, double Z) u = ((p[i].X - p[i - 1].X) / before, (p[i].Z - p[i - 1].Z) / before), v = ((p[i + 1].X - p[i].X) / after, (p[i + 1].Z - p[i].Z) / after);
            double half = Math.Sqrt(Math.Max(0, (1 - (u.X * v.X + u.Z * v.Z)) / 2));
            return half < 0.01 ? null : new Turn { At = p[i], In = u, Out = v, Half = half, Room = 0.45 * Math.Min(before, after) };
        }

        /// <summary>
        /// Les points de l'axe : chaque virage devient une courbe (Bézier) qui coupe le coin d'au plus <see cref="Most"/> m, flottement compris ; puis le
        /// flottement, nul aux deux bouts (les croisements) ; puis la largeur.
        /// </summary>
        private static (double X, double Z, double Half)[] AxisOf(StyleRoad road, IReadOnlyList<StyleRoad> roads, IReadOnlyList<(double X, double Z)> doors, double use, int seed)
        {
            double sway = Sway(road), cut = Math.Min(Most, 0.5 * road.Width) - sway;
            var line = new List<(double X, double Z)> { road.Points[0] };
            for (int i = 1; i + 1 < road.Points.Count; i++)
            {
                if (!(Bend(road.Points, i) is Turn b))
                {
                    line.Add(road.Points[i]);
                    continue;
                }
                double t = Math.Min(Math.Min(20, b.Room), 2 * cut / b.Half);   // la courbe passe à t × sinus / 2 du coin
                line.AddRange(b.Curve(t, Math.Max(4, Math.Min(12, (int)Math.Ceiling(2 * t)))));
            }
            line.Add(road.Points[road.Points.Count - 1]);
            var even = new List<(double X, double Z)> { line[0] };
            for (int i = 0; i + 1 < line.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling(Gap(line[i], line[i + 1]) / 2.5));
                for (int k = 1; k <= n; k++) even.Add((line[i].X + (line[i + 1].X - line[i].X) * k / n, line[i].Z + (line[i + 1].Z - line[i].Z) * k / n));
            }
            even = even.Where((p, i) => i == 0 || Gap(p, even[i - 1]) > 1e-6).ToList();
            double length = 0;
            var along = new double[even.Count];
            for (int i = 1; i < even.Count; i++) along[i] = length += Gap(even[i - 1], even[i]);
            var axis = new (double X, double Z, double Half)[even.Count];
            var others = roads.Where(r => !ReferenceEquals(r, road) && r.MinX - 12 < road.MaxX && r.MaxX + 12 > road.MinX && r.MinZ - 12 < road.MaxZ && r.MaxZ + 12 > road.MinZ).ToList();
            var gates = doors.Where(d => d.X > road.MinX - 9 && d.X < road.MaxX + 9 && d.Z > road.MinZ - 9 && d.Z < road.MaxZ + 9).ToList();
            var own = new[] { road };
            for (int i = 0; i < even.Count; i++)
            {
                (double X, double Z) a = even[Math.Max(0, i - 1)], b = even[Math.Min(even.Count - 1, i + 1)];
                double l = Math.Max(1e-9, Gap(a, b)), nx = -(b.Z - a.Z) / l, nz = (b.X - a.X) / l, s = along[i];
                double ends = Smooth(Math.Min(s, length - s) / 9);
                double drift = sway * ends * Math.Max(-1, Math.Min(1, 2.6 * (0.7 * FloodCourse.Wander(s / 17 + seed, seed * 0.37) + 0.3 * FloodCourse.Wander(s / 6.5 - seed, seed * 0.11) - 0.5)));
                double x = even[i].X + nx * drift, z = even[i].Z + nz * drift;
                // La largeur : elle respire de 15 % ; plus régulière dans une rue ; évasée aux croisements et devant les portes.
                double breath = (use >= 1 ? 0.07 : 0.22) * Math.Max(-1, Math.Min(1, 2.4 * (0.6 * FloodCourse.Wander(s / 13 + 7, seed * 0.53) + 0.4 * FloodCourse.Wander(s / 4.6, seed * 0.29) - 0.5)));
                double half = road.Width / 2 * (1 + breath), flare = 0;
                if (others.Count > 0) flare = 1 - Smooth((TownRules.RoadAt(x, z, others).Edge - 0.3) / 6.5);
                foreach (var d in gates) flare = Math.Max(flare, 0.8 * (1 - Smooth((Gap(d, (x, z)) - road.Width / 2 - 1) / 5)));
                half += flare * Math.Min(1.3, 0.3 * road.Width);
                axis[i] = (x, z, half);
            }
            // La ligne des données reste sur la terre du chemin : au plus loin de l'axe, au coin d'un virage, le chemin s'élargit jusqu'à elle.
            for (int i = 0; i < axis.Length; i++)
            {
                double off = TownRules.RoadAt(axis[i].X, axis[i].Z, own).Edge + road.Width / 2;
                axis[i].Half = Math.Max(axis[i].Half, off + Kept + 0.35);
            }
            for (int k = 1; k + 1 < road.Points.Count; k++)
            {
                var corner = road.Points[k];
                double gap = axis.Min(p => Gap((p.X, p.Z), corner));
                for (int i = 0; i < axis.Length; i++) axis[i].Half = Math.Max(axis[i].Half, gap + Kept + 0.15 - 0.3 * Math.Max(0, Gap((axis[i].X, axis[i].Z), corner) - gap - 1.5));
            }
            return axis;
        }

        /// <summary>En dedans d'un virage serré, le passage de ceux qui coupent : une courbe plus large, plus étroite et moins nue que le chemin.</summary>
        private static IEnumerable<Piece> Shortcuts(StyleRoad road, double use, int seed)
        {
            for (int i = 1; i + 1 < road.Points.Count; i++)
            {
                if (!(Bend(road.Points, i) is Turn b) || b.Half < 0.24) continue;
                double t = Math.Min(Math.Min(15, b.Room), (1.2 + 0.75 * road.Width) * 2 / b.Half), half = road.Width * 0.36;
                (double X, double Z)? last = null;
                foreach (var next in b.Curve(t, 10))
                {
                    if (last is (double x, double z)) yield return new Piece(x, z, half, next.X, next.Z, half, 0, Math.Min(0.7, use), seed + i);
                    last = next;
                }
            }
        }

        // --- Ce qu'on en peint ----------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Le morceau de chemin le plus proche : distance (m) à son bord (négative sur le chemin), écart à son axe, place le long du chemin, passage ;
        /// +∞ s'il n'y en a pas à portée (<see cref="Ragged"/>).
        /// </summary>
        public (double Edge, double Across, double Along, double Use) Nearest(double x, double z)
        {
            double best = double.PositiveInfinity, across = 0, along = 0, use = 0;
            if (!_near.TryGetValue((Index(x), Index(z)), out int[] near)) return (best, 0, 0, 0);
            foreach (int i in near)
            {
                Piece p = _pieces[i];
                double ex = p.X1 - p.X0, ez = p.Z1 - p.Z0, l2 = Math.Max(1e-12, ex * ex + ez * ez), t = Math.Max(0, Math.Min(1, ((x - p.X0) * ex + (z - p.Z0) * ez) / l2));
                double dx = x - p.X0 - t * ex, dz = z - p.Z0 - t * ez, d = Math.Sqrt(dx * dx + dz * dz), edge = d - (p.H0 + (p.H1 - p.H0) * t);
                if (edge >= best) continue;
                best = edge;
                across = d;
                along = p.Along + t * Math.Sqrt(l2) + p.Seed * 13;
                use = p.Use;
            }
            return (best, across, along, use);
        }

        /// <summary>
        /// Part (0 à 1) de la terre du chemin en (<paramref name="x"/>, <paramref name="z"/>) : pleine dans les ornières, mordue par l'herbe au bord, par
        /// plaques, et au milieu d'un chemin peu passé. <paramref name="cell"/> : maille (m) du sol qui la reçoit : l'herbe du milieu, large d'un demi-mètre,
        /// ne s'y peint que si la maille est assez fine (sinon des perles) ; les touffes (<see cref="Tufts"/>) y sont toujours.
        /// </summary>
        public double Weight(double x, double z, double cell = 0.35)
        {
            double paved = _paved.Count == 0 ? 0 : TownRules.RoadWeight(x, z, TownRules.RoadAt(x, z, _paved));
            var hit = Nearest(x, z);
            if (hit.Edge > Ragged) return paved;
            double wild = 1.2 - 0.6 * hit.Use;
            double bite = wild * (0.8 * (FloodCourse.Wander(x / 6.5 - 77, z / 6.5 + 18) - 0.5) + 1.4 * (FloodCourse.Wander(x / 2.7 + 31, z / 2.7 - 12) - 0.5) + 0.7 * (FloodCourse.Wander(x / 0.95, z / 0.95 + 50) - 0.5));
            double fade = 0.55 + 1.1 * (1 - 0.6 * hit.Use) * FloodCourse.Wander(x / 8 - 9, z / 8 + 4);
            double w = 1 - Smooth((hit.Edge + bite + 0.5 * fade) / fade);
            if (hit.Use < 1)
            {
                double middle = Math.Exp(-(hit.Across * hit.Across) / (0.42 * 0.42)) * (1 - hit.Use) * Smooth((FloodCourse.Wander(hit.Along / 12, 3.7) - 0.22) / 0.3);
                w -= 0.75 * middle * Math.Max(0, Math.Min(1, (0.75 - cell) / 0.25));
                w *= 1 - 0.4 * (1 - hit.Use) * Smooth((FloodCourse.Wander(x / 5.5 + 200, z / 5.5) - 0.62) / 0.2);
            }
            return Math.Max(paved, Math.Max(0, Math.Min(1, w)));
        }

        /// <summary>Couches du sol en ce point, chemin compris (<see cref="TownRules.RoadMix"/>, avec le chemin dessiné).</summary>
        public StyleMix Mix(StyleMix mix, double x, double z)
        {
            double w = Weight(x, z);
            return w <= 0 ? mix : new StyleMix(mix.Soil * (1 - w) + w, mix.Rock * (1 - w), mix.Grass * (1 - w));
        }

        /// <summary>
        /// Les touffes des chemins de terre : au milieu de ceux où l'on passe peu, et sur leurs bords, où l'herbe mord (x, z, tour en degrés, taille) ; rien
        /// dans un obstacle de <paramref name="map"/> (mur, éboulement, pont effondré). <paramref name="window"/> : celles de ce rectangle seulement.
        /// </summary>
        public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Tufts(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            Func<double, double, bool> free = Free(map, window);
            var tufts = new List<(double X, double Z, double Yaw, double Scale)>();
            Walk(0.9, window, (x, z, nx, nz, half, along, use, seed) =>
            {
                double strip = (1 - use) * Smooth((FloodCourse.Wander(along / 12, 3.7) - 0.22) / 0.3);
                for (int k = 0; k < 2; k++)
                    if (Part(seed, k) < 1.15 * strip)
                    {
                        double a = 0.5 * (Part(seed, 10 + k) - 0.5), slide = 0.9 * (Part(seed, 20 + k) - 0.5);
                        Put(x + nx * a + nz * slide, z + nz * a - nx * slide, 0.13 + 0.12 * Part(seed, 30 + k), seed + k);
                    }
                for (int side = -1; side <= 1; side += 2)
                {
                    if (Part(seed, 40 + side) > 0.62 - 0.3 * use) continue;
                    double a = side * (half - 0.25 + 0.7 * Part(seed, 50 + side));
                    double px = x + nx * a, pz = z + nz * a;
                    if (Nearest(px, pz).Edge < -0.35) continue;   // sur un autre chemin
                    Put(px, pz, 0.15 + 0.17 * Part(seed, 60 + side), seed + 5 + side);
                }
            });
            return tufts;

            void Put(double x, double z, double scale, int seed)
            {
                if (!free(x, z) || _paved.Count > 0 && TownRules.RoadAt(x, z, _paved).Edge < 0.8) return;
                tufts.Add((x, z, 360 * Part(seed, 70), scale));
            }
        }

        /// <summary>Les cailloux des chemins, poussés sur les bords par les roues ; à ras (12 cm au plus) : rien où buter ; ni dans un obstacle (<see cref="Tufts"/>).</summary>
        public IReadOnlyList<RiverStone> Stones(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window = null)
        {
            Func<double, double, bool> free = Free(map, window);
            var stones = new List<RiverStone>();
            Walk(2.4, window, (x, z, nx, nz, half, along, use, seed) =>
            {
                if (use >= 1 || Part(seed, 1) > 0.15 + 0.9 * Smooth((FloodCourse.Wander(x / 14 + 3, z / 14 - 60) - 0.45) / 0.3)) return;
                double side = Part(seed, 2) < 0.5 ? -1 : 1, a = side * (half - 0.35 + 0.6 * Part(seed, 3)), radius = 0.07 + 0.13 * Part(seed, 4) * Part(seed, 5);
                if (Nearest(x + nx * a, z + nz * a).Edge < -0.6 || !free(x + nx * a, z + nz * a)) return;
                stones.Add(new RiverStone(x + nx * a, z + nz * a, radius, radius * 0.6, 360 * Part(seed, 6), seed));
            });
            return stones;
        }

        private delegate void Spot(double x, double z, double nx, double nz, double half, double along, double use, int seed);

        /// <summary>Le point est-il dans la fenêtre et hors de tout obstacle de la carte, passages fermés compris, à 20 cm près ?</summary>
        private static Func<double, double, bool> Free(AdventureMap map, (double MinX, double MinZ, double MaxX, double MaxZ)? window)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            const double Gap = 0.2;
            var solids = new List<(IReadOnlyList<(double X, double Z)> P, double X0, double Z0, double X1, double Z1)>();
            foreach (EdS.Domain.Space.SpaceObstacle o in map.Obstacles)
            {
                var p = ShoreLooks.Points(o);
                double x0 = p.Min(q => q.X) - Gap, z0 = p.Min(q => q.Z) - Gap, x1 = p.Max(q => q.X) + Gap, z1 = p.Max(q => q.Z) + Gap;
                if (window is (double wx0, double wz0, double wx1, double wz1) && (x1 < wx0 || x0 > wx1 || z1 < wz0 || z0 > wz1)) continue;
                solids.Add((p, x0, z0, x1, z1));
            }
            return (x, z) =>
            {
                if (window is (double wx0, double wz0, double wx1, double wz1) && (x < wx0 || x > wx1 || z < wz0 || z > wz1)) return false;
                foreach (var s in solids)
                    if (x >= s.X0 && x <= s.X1 && z >= s.Z0 && z <= s.Z1 && StyleRules.InsideDistance(x, z, s.P) > -Gap) return false;
                return true;
            };
        }

        private void Walk(double step, (double MinX, double MinZ, double MaxX, double MaxZ)? window, Spot spot)
        {
            var w = window is (double x0, double z0, double x1, double z1) ? (MinX: x0 - 5, MinZ: z0 - 5, MaxX: x1 + 5, MaxZ: z1 + 5)
                : (MinX: double.NegativeInfinity, MinZ: double.NegativeInfinity, MaxX: double.PositiveInfinity, MaxZ: double.PositiveInfinity);
            foreach (var pair in _axes.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                int name = StyleRules.Variant(pair.Key, 9973), rank = 0;
                double next = step / 2, walked = 0, use = -1;
                var axis = pair.Value;
                for (int i = 0; i + 1 < axis.Length; i++)
                {
                    var a = axis[i];
                    var b = axis[i + 1];
                    double length = Gap((a.X, a.Z), (b.X, b.Z)), nx = -(b.Z - a.Z) / length, nz = (b.X - a.X) / length;
                    for (; next < walked + length; next += step, rank++)
                    {
                        double t = (next - walked) / length, x = a.X + (b.X - a.X) * t, z = a.Z + (b.Z - a.Z) * t;
                        if (use < 0) use = Nearest(x, z).Use;
                        if (x < w.MinX || x > w.MaxX || z < w.MinZ || z > w.MaxZ) continue;
                        int seed = unchecked((int)(FloodCourse.Dice(name * 100003L + rank, 77) * int.MaxValue));
                        spot(x, z, nx, nz, a.Half + (b.Half - a.Half) * t, next + name * 13, use, seed);
                    }
                    walked += length;
                }
            }
        }

        // --- Au loin --------------------------------------------------------------------------------------------------------------------------

        private static readonly (double R, double G, double B) Dirt = (0.150, 0.108, 0.070), Rut = (0.122, 0.087, 0.056), Verge = (0.110, 0.104, 0.048);

        /// <summary>Distance (m) à une case au-delà de laquelle un chemin n'y laisse rien, bords et virages compris.</summary>
        private const double FarReach = 12;

        /// <summary>
        /// Les chemins de terre des cases lointaines, dans le rectangle donné et hors de <paramref name="hole"/> (la fenêtre peinte) : l'axe dessiné, pas la ligne
        /// brisée des données, comme sous la fenêtre (<see cref="Ribbon"/>).
        /// </summary>
        public ShoreMesh Far((double MinX, double MinZ, double MaxX, double MaxZ) rect, (double MinX, double MinZ, double MaxX, double MaxZ)? hole, Func<double, double, double> ground)
        {
            var mesh = new ShoreMesh();
            var parts = CellDecor.Outside(rect, hole);
            if (parts.Count == 0) return mesh;
            foreach (var axis in _axes.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value))
            {
                // Les points de l'axe à moins de FarReach de la case, pris entiers, puis le ruban coupé (ShoreMesh.Cut) : le même bord d'une case à l'autre.
                var run = new List<(double X, double Z)>();
                for (int i = 0; i + 1 < axis.Length; i++)
                {
                    bool near = Math.Max(axis[i].X, axis[i + 1].X) > rect.MinX - FarReach && Math.Min(axis[i].X, axis[i + 1].X) < rect.MaxX + FarReach
                        && Math.Max(axis[i].Z, axis[i + 1].Z) > rect.MinZ - FarReach && Math.Min(axis[i].Z, axis[i + 1].Z) < rect.MaxZ + FarReach;
                    if (near && run.Count == 0) run.Add((axis[i].X, axis[i].Z));
                    if (near) run.Add((axis[i + 1].X, axis[i + 1].Z));
                    if (near && i + 2 < axis.Length) continue;
                    if (run.Count > 1) Ribbon(run, ground, mesh);
                    run.Clear();
                }
            }
            return mesh.Cut(parts);
        }

        /// <summary>
        /// Un morceau de chemin des cases lointaines : un ruban de sept points en travers qui suit <paramref name="ground"/> et se perd dans l'herbe des deux
        /// côtés ; ornières et herbe du milieu par la couleur. <paramref name="axis"/> : l'axe dessiné, coupé à la case (<see cref="Far"/>).
        /// </summary>
        public ShoreMesh Ribbon(IReadOnlyList<(double X, double Z)> axis, Func<double, double, double> ground, ShoreMesh? into = null)
        {
            if (axis is null) throw new ArgumentNullException(nameof(axis));
            if (ground is null) throw new ArgumentNullException(nameof(ground));
            ShoreMesh mesh = into ?? new ShoreMesh();
            int before = -1;
            for (int i = 0; i < axis.Count; i++)
            {
                var a = axis[Math.Max(0, i - 1)];
                var b = axis[Math.Min(axis.Count - 1, i + 1)];
                double l = Gap(a, b);
                if (l < 1e-9) continue;
                double x = axis[i].X, z = axis[i].Z, nx = -(b.Z - a.Z) / l, nz = (b.X - a.X) / l;
                var hit = Nearest(x, z);
                double half = double.IsInfinity(hit.Edge) ? 1.5 : Math.Max(0.6, hit.Across - hit.Edge), use = double.IsInfinity(hit.Edge) ? 0.5 : hit.Use;
                double left = 0.35 + 0.9 * FloodCourse.Wander(x / 5 + 11, z / 5), right = 0.35 + 0.9 * FloodCourse.Wander(x / 5 - 23, z / 5 + 8);
                double grass = (1 - use) * Smooth((FloodCourse.Wander(hit.Along / 12, 3.7) - 0.22) / 0.3), shade = 0.85 + 0.3 * FloodCourse.Wander(x / 7, z / 7 + 31);
                int at = mesh.Vertices.Count;
                void Put(double across, (double R, double G, double B) c, double alpha)
                {
                    double px = x + nx * across, pz = z + nz * across;
                    mesh.Add(px, ground(px, pz) + 0.06, pz, (c.R * shade, c.G * shade, c.B * shade), alpha);
                }
                Put(-half - left, Verge, 0);
                Put(-half * 0.8, Dirt, 0.85);
                Put(-half * 0.45, Rut, 1);
                Put(0, Blend(Dirt, Verge, 0.7 * grass), 1 - 0.45 * grass);
                Put(half * 0.45, Rut, 1);
                Put(half * 0.8, Dirt, 0.85);
                Put(half + right, Verge, 0);
                if (before >= 0)
                    for (int k = 0; k < 6; k++)
                    {
                        mesh.Triangle(before + k, at + k, before + k + 1);
                        mesh.Triangle(before + k + 1, at + k, at + k + 1);
                    }
                before = at;
            }
            return mesh;
        }

        private static (double R, double G, double B) Blend((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
            (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

        private static double Part(int seed, int draw) => FloodCourse.Dice(seed, draw * 31L + 7);

        private static double Gap((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));

        private static double Smooth(double t) => !(t > 0) ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
    }
}
