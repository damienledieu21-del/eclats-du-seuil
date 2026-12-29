using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>Une touffe ou un groupe de cailloux posé au pied d'un mur ou au bord des pavés (m, degrés).</summary>
    public readonly struct GroundSpot
    {
        public GroundSpot(double x, double z, double yaw, double scale, bool stones)
        {
            X = x;
            Z = z;
            Yaw = yaw;
            Scale = scale;
            Stones = stones;
        }

        public double X { get; }
        public double Z { get; }
        public double Yaw { get; }
        public double Scale { get; }
        public bool Stones { get; }
    }

    /// <summary>
    /// V3.26.5 : le plan du sol autour d'une place pavée, lu par « EdS/Sol » : une image d'un carré du monde qui dit, en chaque point, à quelle distance il est du bord
    /// des pavés (rouge), combien on y passe (vert), s'il est au pied d'un mur (bleu) et à l'ombre des bâtiments (alpha). Tiré des données du jeu (routes,
    /// obstacles, places des PNJ et des portes), sans Unity, sur un fil de calcul, une fois par place. Affichage seulement : ni le moteur ni les PNJ ne le lisent.
    /// </summary>
    public sealed class GroundPlan
    {
        /// <summary>Points par côté ; marge (m) autour des pavés ; portée (m) des distances écrites, de part et d'autre du bord.</summary>
        public const int Side = 512;
        public const double Margin = 44, Reach = 4;

        /// <summary>Le soleil du jour vient toujours du même côté (StyleCatalog.SunTurn, -35 degrés) : sa direction au sol, vers lui.</summary>
        internal static readonly (double X, double Z) TowardSun = (Math.Sin(35 * Math.PI / 180), -Math.Cos(35 * Math.PI / 180));

        /// <summary>Hauteur (m) prêtée aux bâtiments pour leur ombre.</summary>
        private const double WallHeight = 6.5;

        private GroundPlan(double x0, double z0, double size, byte[] pixels, IReadOnlyList<GroundSpot> spots)
        {
            X0 = x0;
            Z0 = z0;
            Size = size;
            Pixels = pixels;
            Spots = spots;
        }

        /// <summary>Coin et côté (m) du carré.</summary>
        public double X0 { get; }
        public double Z0 { get; }
        public double Size { get; }

        /// <summary>Quatre octets par point, rang par rang vers +z.</summary>
        public byte[] Pixels { get; }

        /// <summary>Touffes et cailloux des murs et des bords.</summary>
        public IReadOnlyList<GroundSpot> Spots { get; }

        /// <summary>Une valeur (0 à 1) au point du monde (x, z) : 0 bord des pavés, 1 passage, 2 pied de mur, 3 ombre ; 0 hors du carré.</summary>
        public double At(double x, double z, int channel)
        {
            int c = (int)Math.Floor((x - X0) / Size * Side), r = (int)Math.Floor((z - Z0) / Size * Side);
            return c < 0 || r < 0 || c >= Side || r >= Side ? 0 : Pixels[(r * Side + c) * 4 + channel] / 255.0;
        }

        /// <summary>Le plan de la place pavée de <paramref name="map"/> (l'aire entière) ; null sans rue pavée.</summary>
        public static GroundPlan? For(AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            IReadOnlyList<(double X, double Z)> Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();
            var walls = map.Obstacles.Where(o => IsWall(TownRules.BuildingFor(o.Id))).Select(Points).ToList();
            var others = map.Obstacles.Where(o => TownRules.BuildingFor(o.Id) == StyleBuilding.Stall || TownRules.BuildingFor(o.Id) == StyleBuilding.Well).Select(Points).ToList();
            return Build(map.Roads, walls, others, map.ReliefClearings, map.Doors.Select(d => (d.X, d.Z)).ToList());
        }

        private static bool IsWall(StyleBuilding b) => b == StyleBuilding.House || b == StyleBuilding.Inn || b == StyleBuilding.Chapel || b == StyleBuilding.Barn || b == StyleBuilding.Tower;

        /// <summary>
        /// Le plan de <paramref name="roads"/>, des murs <paramref name="walls"/> et des autres obstacles <paramref name="others"/> (polygones), et des places
        /// <paramref name="goals"/> où l'on va ; rien n'est semé devant les portes <paramref name="doors"/>. Null sans rue pavée.
        /// </summary>
        public static GroundPlan? Build(IReadOnlyList<StyleRoad> roads, IReadOnlyList<IReadOnlyList<(double X, double Z)>> walls,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> others, IReadOnlyList<(double X, double Z)> goals,
            IReadOnlyList<(double X, double Z)>? doors = null)
        {
            if (roads is null) throw new ArgumentNullException(nameof(roads));
            if (walls is null) throw new ArgumentNullException(nameof(walls));
            if (others is null) throw new ArgumentNullException(nameof(others));
            if (goals is null) throw new ArgumentNullException(nameof(goals));
            var paved = roads.Where(r => r.Paved).ToList();
            if (paved.Count == 0) return null;
            double minX = paved.Min(r => r.Points.Min(p => p.X) - r.Width / 2), maxX = paved.Max(r => r.Points.Max(p => p.X) + r.Width / 2);
            double minZ = paved.Min(r => r.Points.Min(p => p.Z) - r.Width / 2), maxZ = paved.Max(r => r.Points.Max(p => p.Z) + r.Width / 2);
            double size = Math.Max(maxX - minX, maxZ - minZ) + 2 * Margin, x0 = (minX + maxX - size) / 2, z0 = (minZ + maxZ - size) / 2, cell = size / Side;
            var near = new Shapes(walls, x0, z0, size);
            var blocks = new Shapes(walls.Concat(others).ToList(), x0, z0, size);
            roads = roads.Where(r => r.MinX < x0 + size && r.MaxX > x0 && r.MinZ < z0 + size && r.MaxZ > z0).ToList();   // les autres n'y passent pas
            float[] traffic = Traffic(roads, paved, blocks, goals, x0, z0, size);
            float[] shade = Shade(near, x0, z0, size);
            var pixels = new byte[Side * Side * 4];
            Parallel.For(0, Side, r =>
            {
                for (int c = 0; c < Side; c++)
                {
                    double x = x0 + (c + 0.5) * cell, z = z0 + (r + 0.5) * cell;
                    int at = (r * Side + c) * 4;
                    double inside = Math.Max(-Reach, Math.Min(Reach, -TownRules.RoadAt(x, z, paved).Edge));
                    pixels[at] = Byte(0.5 + inside / (2 * Reach));
                    pixels[at + 1] = Byte(traffic[r * Side + c]);
                    pixels[at + 2] = Byte(Math.Exp(-Math.Max(0, near.Distance(x, z, 4)) / 0.8));
                    pixels[at + 3] = Byte(Smooth(shade, ShadeSide, (c + 0.5) / Side, (r + 0.5) / Side));
                }
            });
            var plan = new GroundPlan(x0, z0, size, pixels, Array.Empty<GroundSpot>());
            return new GroundPlan(x0, z0, size, pixels, SpotsOf(plan, paved, near, blocks, doors));
        }

        private static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));

        // --- Distances ------------------------------------------------------------------------------------------------------------------------

        private sealed class Shapes
        {
            private readonly List<(IReadOnlyList<(double X, double Z)> P, double X0, double Z0, double X1, double Z1)> _all;

            public Shapes(IReadOnlyList<IReadOnlyList<(double X, double Z)>> polygons, double x0, double z0, double size) =>
                _all = polygons.Where(p => p.Count >= 3).Select(p => (p, p.Min(q => q.X), p.Min(q => q.Z), p.Max(q => q.X), p.Max(q => q.Z)))
                    .Where(b => b.Item2 < x0 + size + 20 && b.Item4 > x0 - 20 && b.Item3 < z0 + size + 20 && b.Item5 > z0 - 20).ToList();

            public IEnumerable<IReadOnlyList<(double X, double Z)>> Polygons => _all.Select(a => a.P);

            /// <summary>Distance (m) au polygone le plus proche, négative dedans ; au plus <paramref name="most"/>.</summary>
            public double Distance(double x, double z, double most)
            {
                double best = most;
                foreach (var b in _all)
                {
                    if (x < b.X0 - best || x > b.X1 + best || z < b.Z0 - best || z > b.Z1 + best) continue;
                    bool inside = false;
                    double edge = double.MaxValue;
                    IReadOnlyList<(double X, double Z)> p = b.P;
                    for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                    {
                        double ex = p[j].X - p[i].X, ez = p[j].Z - p[i].Z, wx = x - p[i].X, wz = z - p[i].Z;
                        double t = Math.Max(0, Math.Min(1, (wx * ex + wz * ez) / Math.Max(1e-12, ex * ex + ez * ez)));
                        edge = Math.Min(edge, (wx - ex * t) * (wx - ex * t) + (wz - ez * t) * (wz - ez * t));
                        if ((p[i].Z > z) != (p[j].Z > z) && x < (p[j].X - p[i].X) * (z - p[i].Z) / (p[j].Z - p[i].Z) + p[i].X) inside = !inside;
                    }
                    edge = Math.Sqrt(edge);
                    best = Math.Min(best, inside ? -edge : edge);
                }
                return best;
            }
        }

        // --- Ombre des bâtiments ----------------------------------------------------------------------------------------------------------------

        private const int ShadeSide = 128;

        /// <summary>1 au pied nord des murs (à l'ombre à midi), 0,5 où le soleil bas ne vient pas, 0 au soleil.</summary>
        private static float[] Shade(Shapes walls, double x0, double z0, double size)
        {
            var shade = new float[ShadeSide * ShadeSide];
            Parallel.For(0, ShadeSide, r =>
            {
                for (int c = 0; c < ShadeSide; c++)
                {
                    double x = x0 + (c + 0.5) / ShadeSide * size, z = z0 + (r + 0.5) / ShadeSide * size, value = 0;
                    for (double t = 0.5; t <= WallHeight * 2.1 && value <= 0; t += 0.75)
                        if (walls.Distance(x + TowardSun.X * t, z + TowardSun.Z * t, 0.5) <= 0) value = t <= WallHeight ? 1 : 0.5;
                    shade[r * ShadeSide + c] = (float)value;
                }
            });
            Blur(shade, ShadeSide, 2);
            return shade;
        }

        /// <summary>Valeur lissée d'une grille de <paramref name="side"/> points, au point (u, v) du carré.</summary>
        private static double Smooth(float[] grid, int side, double u, double v)
        {
            double x = Math.Max(0, Math.Min(side - 1.001, u * side - 0.5)), y = Math.Max(0, Math.Min(side - 1.001, v * side - 0.5));
            int c = (int)x, r = (int)y;
            double fx = x - c, fy = y - r;
            return (grid[r * side + c] * (1 - fx) + grid[r * side + c + 1] * fx) * (1 - fy) + (grid[(r + 1) * side + c] * (1 - fx) + grid[(r + 1) * side + c + 1] * fx) * fy;
        }

        // --- Passages ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>Grille (points par côté) où se cherchent les chemins, et demi-largeur (m) d'un passage.</summary>
        private const int WalkSide = 256;
        private const double WalkHalf = 0.62;

        /// <summary>Ce que creuse un seul chemin (0 à 1).</summary>
        private const double OnePath = 0.2;

        /// <summary>
        /// Les chemins que tracent les gens : de chaque place où l'on va (portes, étals, PNJ, bouts des routes) aux deux bouts et au milieu de la place, au plus
        /// court, en contournant les murs. Là où plusieurs se rejoignent, on passe davantage.
        /// </summary>
        private static float[] Traffic(IReadOnlyList<StyleRoad> roads, IReadOnlyList<StyleRoad> paved, Shapes blocks, IReadOnlyList<(double X, double Z)> goals,
            double x0, double z0, double size)
        {
            double step = size / WalkSide;
            var cost = new float[WalkSide * WalkSide];
            Parallel.For(0, WalkSide, r =>
            {
                for (int c = 0; c < WalkSide; c++)
                {
                    double x = x0 + (c + 0.5) * step, z = z0 + (r + 0.5) * step, wall = blocks.Distance(x, z, 2);
                    double k = (TownRules.RoadAt(x, z, roads).Edge < 0 ? 0.8 : 1.25) * (0.7 + 0.6 * StyleRules.Noise(x * 0.31 + 7.3, z * 0.31 - 3.1));
                    cost[r * WalkSide + c] = wall < 0.3 ? 40f : (float)(k * (wall < 1.1 ? 1.8 : 1));
                }
            });
            int Cell((double X, double Z) p) => (int)((p.Z - z0) / step) * WalkSide + (int)((p.X - x0) / step);
            bool In((double X, double Z) p) => p.X > x0 + 3 && p.X < x0 + size - 3 && p.Z > z0 + 3 && p.Z < z0 + size - 3;
            var ends = new List<(double X, double Z)>();
            foreach (StyleRoad road in roads)
                foreach ((double X, double Z) p in road.Points)
                    if (In(p)) ends.Add(p);
            var from = goals.Where(In).Concat(ends).Select(Cell).Distinct().OrderBy(i => i).ToList();
            var hubs = new List<int>();
            foreach (StyleRoad road in paved)
            {
                (double X, double Z) a = road.Points[0], b = road.Points[road.Points.Count - 1];
                double nx = -(b.Z - a.Z), nz = b.X - a.X, length = Math.Max(1e-9, Math.Sqrt(nx * nx + nz * nz)), aside = road.Width * 0.22;
                hubs.Add(Cell(a));
                hubs.Add(Cell(((a.X + b.X) / 2 + nx / length * aside, (a.Z + b.Z) / 2 + nz / length * aside)));   // à côté du puits, pas dedans
                hubs.Add(Cell(b));
            }
            // Chaque chemin, adouci, étale son passage autour de lui ; ceux qui se rejoignent s'ajoutent.
            var worn = new float[Side * Side];
            var mine = new float[Side * Side];
            var touched = new List<int>();
            double cell = size / Side;
            int reach = (int)Math.Ceiling(WalkHalf * 2.6 / cell);
            foreach (int hub in hubs.Distinct())
            {
                int[] back = Paths(cost, hub);
                foreach (int start in from)
                {
                    var steps = new List<(double X, double Z)>();
                    for (int at = start, guard = 0; at >= 0 && guard < WalkSide * 4; at = back[at], guard++)
                        steps.Add(((at % WalkSide + 0.5) * step / cell - 0.5, (at / WalkSide + 0.5) * step / cell - 0.5));
                    touched.Clear();
                    for (int k = 0; k < steps.Count; k++)
                    {
                        int around = Math.Min(5, Math.Min(k, steps.Count - 1 - k));
                        double px = 0, pz = 0;
                        for (int q = k - around; q <= k + around; q++)
                        {
                            px += steps[q].X / (2 * around + 1);
                            pz += steps[q].Z / (2 * around + 1);
                        }
                        for (int j = -reach; j <= reach; j++)
                            for (int i = -reach; i <= reach; i++)
                            {
                                int c = (int)Math.Round(px) + i, r = (int)Math.Round(pz) + j;
                                if (c < 0 || r < 0 || c >= Side || r >= Side) continue;
                                double d = ((c - px) * (c - px) + (r - pz) * (r - pz)) * cell * cell / (WalkHalf * WalkHalf);
                                float v = (float)(OnePath * Math.Exp(-0.5 * d));
                                int to = r * Side + c;
                                if (mine[to] <= 0) touched.Add(to);
                                if (v > mine[to]) mine[to] = v;
                            }
                    }
                    foreach (int to in touched)
                    {
                        worn[to] = 1 - (1 - worn[to]) * (1 - mine[to]);
                        mine[to] = 0;
                    }
                }
            }
            Blur(worn, Side, 1);
            return worn;
        }

        /// <summary>Pour chaque case, la suivante vers <paramref name="goal"/> au plus court (Dijkstra, huit voisines) ; -1 au but ou sans chemin.</summary>
        private static int[] Paths(float[] cost, int goal)
        {
            const int n = WalkSide;
            var best = new float[n * n];
            var back = new int[n * n];
            for (int i = 0; i < best.Length; i++)
            {
                best[i] = float.MaxValue;
                back[i] = -1;
            }
            // File par paliers de coût : assez fine pour des chemins, sans tas à entretenir.
            const float band = 0.5f;
            var queue = new SortedDictionary<int, List<int>>();
            void Push(int at)
            {
                int key = (int)(best[at] / band);
                if (!queue.TryGetValue(key, out List<int>? list)) queue[key] = list = new List<int>();
                list.Add(at);
            }
            best[goal] = 0;
            Push(goal);
            while (queue.Count > 0)
            {
                KeyValuePair<int, List<int>> first = queue.First();
                queue.Remove(first.Key);
                for (int q = 0; q < first.Value.Count; q++)
                {
                    int at = first.Value[q], c = at % n, r = at / n;
                    if ((int)(best[at] / band) != first.Key) continue;   // déjà mieux atteinte
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            if ((i | j) == 0 || c + i < 0 || r + j < 0 || c + i >= n || r + j >= n) continue;
                            int to = at + j * n + i;
                            float d = best[at] + (cost[at] + cost[to]) * 0.5f * (i != 0 && j != 0 ? 1.41421f : 1f);
                            if (d >= best[to] - 1e-4f) continue;
                            best[to] = d;
                            back[to] = at;
                            if ((int)(d / band) == first.Key) first.Value.Add(to);
                            else Push(to);
                        }
                }
            }
            return back;
        }

        private static void Blur(float[] grid, int side, int times)
        {
            var other = new float[grid.Length];
            for (int t = 0; t < times; t++)
            {
                Parallel.For(1, side - 1, r =>
                {
                    for (int c = 1; c < side - 1; c++)
                    {
                        int at = r * side + c;
                        other[at] = grid[at] * 0.25f + (grid[at - 1] + grid[at + 1] + grid[at - side] + grid[at + side]) * 0.125f
                            + (grid[at - side - 1] + grid[at - side + 1] + grid[at + side - 1] + grid[at + side + 1]) * 0.0625f;
                    }
                });
                Array.Copy(other, grid, grid.Length);
            }
        }

        // --- Touffes et cailloux ------------------------------------------------------------------------------------------------------------------

        /// <summary>Au plus autant de touffes et de groupes de cailloux.</summary>
        public const int MostSpots = 1400;

        /// <summary>Rien ne pousse et aucun caillou ne traîne à moins de cette distance (m) d'une porte.</summary>
        public const double DoorReach = 1.2;

        /// <summary>Ce qui décide du plan, en texte : le relief (obstacles, routes, places dégagées de toujours) et les portes, pas l'heure.</summary>
        public static string KeyOf(AdventureMap map) =>
            map.ReliefSignature + string.Concat(map.Doors.Select(d => FormattableString.Invariant($"+{d.X},{d.Z}")));

        private static IReadOnlyList<GroundSpot> SpotsOf(GroundPlan plan, IReadOnlyList<StyleRoad> paved, Shapes walls, Shapes blocks,
            IReadOnlyList<(double X, double Z)>? doors)
        {
            var spots = new List<GroundSpot>();
            uint seed = 0x6D2B79F5;
            double Next()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (seed >> 8) / 16777216.0;
            }
            bool AtDoor(double x, double z) => doors != null && doors.Any(d => (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) < DoorReach * DoorReach);
            void Try(double x, double z, double chance, double big, double stones)
            {
                double roll = Next(), yaw = Next() * 360, size = Next(), kind = Next();
                double walked = plan.At(x, z, 1), patch = StyleRules.Noise(x * 0.8 + 3.7, z * 0.8 + 11.9);
                if (spots.Count >= MostSpots || roll > chance * (0.25 + 1.5 * patch) || walked > 0.34 || blocks.Distance(x, z, 1) < 0.05 || AtDoor(x, z)) return;
                bool stone = kind < stones;
                spots.Add(new GroundSpot(x, z, yaw, stone ? 0.7 + 0.7 * size : big * (0.55 + 0.6 * size), stone));
            }
            // Le long des murs, à deux largeurs de main d'eux.
            foreach (IReadOnlyList<(double X, double Z)> p in walls.Polygons)
            {
                double turn = 0;
                for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) turn += p[j].X * p[i].Z - p[i].X * p[j].Z;
                for (int i = 0; i < p.Count; i++)
                {
                    (double X, double Z) a = p[i], b = p[(i + 1) % p.Count];
                    double ex = b.X - a.X, ez = b.Z - a.Z, length = Math.Sqrt(ex * ex + ez * ez);
                    if (length < 0.5) continue;
                    double ux = ex / length, uz = ez / length, side = turn > 0 ? 1 : -1;
                    for (double t = 0.15; t < length; t += 0.42)
                    {
                        double at = t + Next() * 0.3, off = 0.12 + 0.38 * Next() * Next();
                        Try(a.X + ux * at + uz * side * off, a.Z + uz * at - ux * side * off, 0.62, 0.62, 0.16);
                    }
                }
            }
            // Au bord des pavés, là où ils se défont.
            foreach (StyleRoad road in paved)
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    (double X, double Z) a = road.Points[i], b = road.Points[i + 1];
                    double ex = b.X - a.X, ez = b.Z - a.Z, length = Math.Sqrt(ex * ex + ez * ez), half = road.Width / 2;
                    if (length < 1e-9) continue;
                    double ux = ex / length, uz = ez / length;
                    for (int side = -1; side <= 1; side += 2)
                        for (double t = 0; t < length; t += 0.34)
                        {
                            double at = t + Next() * 0.3, off = half + 0.55 - 1.0 * Next();
                            Try(a.X + ux * at - uz * side * off, a.Z + uz * at + ux * side * off, 0.6, 0.5, 0.42);
                        }
                    foreach (((double X, double Z) c, double way) in new[] { (a, -1.0), (b, 1.0) })
                        for (double angle = -Math.PI / 2; angle < Math.PI / 2; angle += 0.34 / half)
                        {
                            double g = angle + Next() * 0.05, off = half + 0.55 - 1.0 * Next(), dx = Math.Cos(g) * way, dz = Math.Sin(g);
                            double x = c.X + (ux * dx - uz * dz) * off, z = c.Z + (uz * dx + ux * dz) * off;
                            if (TownRules.RoadAt(x, z, paved).Edge > -0.7) Try(x, z, 0.6, 0.5, 0.42);
                        }
                }
            return spots;
        }
    }
}
