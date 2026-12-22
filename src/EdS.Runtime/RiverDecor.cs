using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>Une pierre de la rivière : sa place, son rayon (m), son sommet au-dessus du sol des berges (m), son tour (degrés), sa graine.</summary>
    public readonly struct RiverStone
    {
        public RiverStone(double x, double z, double radius, double top, double yaw, int seed)
        {
            X = x;
            Z = z;
            Radius = radius;
            Top = top;
            Yaw = yaw;
            Seed = seed;
        }

        public double X { get; }
        public double Z { get; }
        public double Radius { get; }
        public double Top { get; }
        public double Yaw { get; }
        public int Seed { get; }
    }

    /// <summary>
    /// Essai du 22 décembre 2026 (la rivière ordinaire : « un canal bleu tout droit aux berges marron comme découpées ») : ce qui adoucit une
    /// berge sans toucher à la rivière elle-même (son tracé droit est un obstacle du monde) : la bande de terre se perd dans l'herbe, sa largeur et
    /// la ligne d'eau varient, des pierres et des galets au bord, des roseaux par touffes. Tout est fixe, tiré de la place dans le monde : la même
    /// berge d'une fenêtre à l'autre et à chaque lancement. Affichage seulement : aucune pierre n'arrête personne (toutes sont dans l'eau ou à ras).
    /// </summary>
    public static class RiverDecor
    {
        /// <summary>
        /// Largeur (m) de la berge fondue vers la terre ; ce que sa bande descend dans l'eau en rase campagne (<see cref="Open"/>), et ailleurs (village,
        /// lacs : comme avant, l'eau garde toute sa largeur).
        /// </summary>
        public const double BankWidth = 2.0, BankOverlap = 1.7, NarrowOverlap = 0.2;

        /// <summary>Ligne d'eau (m dans le lit) : celle du lit creusé, et la plus avancée d'une plage de terre.</summary>
        public const double ShoreLeast = 0.36, ShoreMost = 1.15;

        /// <summary>Colonnes de la berge en travers : part de la largeur, de l'eau (0) à la terre (1).</summary>
        public static readonly IReadOnlyList<double> BankColumns = new[] { 0.0, 0.07, 0.14, 0.21, 0.28, 0.35, 0.42, 0.52, 0.7, 1.0 };

        /// <summary>
        /// Où passe la ligne d'eau (m dans le lit) sur la rive <paramref name="side"/> (−1 ou 1) en (<paramref name="x"/>, <paramref name="z"/>) : quand une
        /// rive avance en plage, l'autre recule presque toujours : le filet d'eau serpente dans son lit droit, sans se fermer.
        /// </summary>
        public static double Shore(int side, double x, double z)
        {
            double swing = 2.3 * (FloodCourse.Wander(x / 5.2 + 21, z / 5.2) - 0.5) * side + 0.45 * (FloodCourse.Wander(x / 1.7, z / 1.7 + 13) - 0.5);
            return ShoreLeast + (ShoreMost - ShoreLeast) * Smooth(0.4 + swing);
        }

        /// <summary>
        /// Hauteur (m) de la berge à <paramref name="land"/> m du bord du lit (négatif : dedans), par rapport au sol. En rase campagne, une pente douce
        /// jusqu'à la ligne d'eau (<see cref="Shore"/>) et un peu au-delà, où le fond se voit sous l'eau ; <paramref name="side"/> à 0 : le lit creusé, tel quel.
        /// </summary>
        public static double BankLift(double land, double x, double z, int side)
        {
            if (land >= 0) return 0.04;
            double bed = -StyleRules.ChannelDepth(-land);
            if (side == 0) return bed + 0.04;
            double beach = (StyleRules.WaterLevel - 0.12) * Math.Pow(-land / Shore(side, x, z), 1.3);   // au ras de l'eau à la ligne d'eau, une fois posée
            // Le bord de la bande plonge toujours sous le lit : on n'en voit jamais la tranche.
            double end = Unit((land + BankOverlap) / 0.3);
            // Dans l'eau, un peu plus d'écart avec le sol : celui de Unity, à mailles de 0,34 m, percerait la berge.
            double lift = 0.04 + 0.08 * Unit(-land / 0.3);
            return (Math.Max(bed, beach) + lift) * end + (bed - 0.1) * (1 - end);
        }

        /// <summary>Opacité (0 à 1) de la berge à <paramref name="land"/> m du bord : pleine près de l'eau, perdue dans l'herbe, irrégulière.</summary>
        public static double BankAlpha(double land, double x, double z)
        {
            double wide = 0.2 + 1.7 * FloodCourse.Wander(x / 3.8 + 3, z / 3.8);
            return 1 - Smooth((land + 0.12) / wide) - (land >= BankWidth - 1e-6 ? 1 : 0);
        }

        /// <summary>La rive (−1 ou 1) du côté (<paramref name="dx"/>, <paramref name="dz"/>) de la rivière, qui va à peu près du nord au sud.</summary>
        private static int Bank(double dx, double dz) => dx - 0.3 * dz >= 0 ? 1 : -1;

        /// <summary>
        /// La rive d'une bande (<see cref="StyleRules.RiverBanks"/>) : −1 ou 1 si elle borde une eau de <paramref name="open"/> (la rivière en rase
        /// campagne, <see cref="FloodCourse.Waters"/>), 0 sinon : la rivière du village et les lacs gardent leur largeur.
        /// </summary>
        public static int SideOf(IReadOnlyList<((double X, double Z) Water, (double X, double Z) Land)> strip, IReadOnlyList<IReadOnlyList<(double X, double Z)>> open)
        {
            if (strip is null) throw new ArgumentNullException(nameof(strip));
            if (open is null) throw new ArgumentNullException(nameof(open));
            var pair = strip[strip.Count / 2];
            double t = BankOverlap / (BankWidth + BankOverlap), dx = pair.Land.X - pair.Water.X, dz = pair.Land.Z - pair.Water.Z;
            double x = pair.Water.X + dx * t, z = pair.Water.Z + dz * t;   // le bord même du lit
            foreach (var water in open)
                if (StyleRules.InsideDistance(x, z, water) > -0.05) return Bank(dx, dz);
            return 0;
        }

        /// <summary>
        /// Les sommets d'une bande de berge (<see cref="StyleRules.RiverBanks"/>, faite avec <see cref="BankOverlap"/> et <see cref="BankWidth"/>) : pour
        /// chaque paire, <see cref="BankColumns"/> sommets de l'eau à la terre, posés sur <paramref name="ground"/>, avec leur opacité ;
        /// <paramref name="side"/> : <see cref="SideOf"/>.
        /// </summary>
        public static List<(double X, double Y, double Z, double Alpha)> Bank(IReadOnlyList<((double X, double Z) Water, (double X, double Z) Land)> strip,
            Func<double, double, double> ground, int side)
        {
            if (strip is null) throw new ArgumentNullException(nameof(strip));
            if (ground is null) throw new ArgumentNullException(nameof(ground));
            var vertices = new List<(double X, double Y, double Z, double Alpha)>(strip.Count * BankColumns.Count);
            double bite = side == 0 ? NarrowOverlap : BankOverlap;
            foreach (var pair in strip)
            {
                // Le sol est presque plat à moins de 3 m de l'eau (GroundRelief) : lu aux deux bouts seulement.
                double low = ground(pair.Water.X, pair.Water.Z), high = ground(pair.Land.X, pair.Land.Z);
                foreach (double column in BankColumns)
                {
                    double land = column * (BankWidth + bite) - bite, t = (land + BankOverlap) / (BankWidth + BankOverlap);
                    double x = pair.Water.X + (pair.Land.X - pair.Water.X) * t, z = pair.Water.Z + (pair.Land.Z - pair.Water.Z) * t;
                    vertices.Add((x, low + (high - low) * t + BankLift(land, x, z, side), z, Unit(BankAlpha(land, x, z))));
                }
            }
            return vertices;
        }

        private const double StoneStep = 2.6;

        /// <summary>
        /// Les pierres des bras ouverts de la rivière (vallée et champs) : une place tous les <see cref="StoneStep"/> m, une sur deux gardée, au bord
        /// de l'eau ; plus rarement un rocher dans le lit. Ni sur un chemin (gués et ponts compris), ni contre un autre obstacle.
        /// </summary>
        public static IReadOnlyList<RiverStone> Stones(AdventureMap map)
        {
            var stones = new List<RiverStone>();
            Along(map, StoneStep, 3.2, (x, z, fx, fz, half, roll, seed) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    double pick = Part(seed, side + 2);
                    if (pick > 0.5) continue;
                    double radius = 0.13 + 0.3 * Part(seed, side + 12) * Part(seed, side + 22);
                    double across = side * (half - Shore(Bank(-fz * side, fx * side), x, z) - 0.2 + 0.75 * Part(seed, side + 32));
                    double inside = half - Math.Abs(across), top = (inside > 0 ? StyleRules.WaterLevel : 0) + radius * 0.7;
                    stones.Add(new RiverStone(x - fz * across, z + fx * across, radius, top, 360 * Part(seed, side + 42), unchecked(seed * 4 + side + 1)));
                }
                if (Part(seed, 5) < 0.16)
                {
                    double radius = 0.42 + 0.3 * Part(seed, 6), across = (half - 0.75) * (2 * Part(seed, 7) - 1);
                    stones.Add(new RiverStone(x - fz * across, z + fx * across, radius, 0.1 + 0.5 * Part(seed, 8), 360 * Part(seed, 9), unchecked(seed * 4 + 3)));
                }
            });
            return stones;
        }

        /// <summary>
        /// Les roseaux des mêmes bras : des touffes serrées par bouquets, les pieds au bord de l'eau (x, z, tour en degrés, taille), comme les cultures.
        /// </summary>
        public static IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Reeds(AdventureMap map)
        {
            var reeds = new List<(double X, double Z, double Yaw, double Scale)>();
            Along(map, 0.42, 3.5, (x, z, fx, fz, half, roll, seed) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    double grove = FloodCourse.Wander(x / 8 + 50 * side, z / 8);
                    if (grove < 0.56) continue;
                    double across = side * (half - Shore(Bank(-fz * side, fx * side), x, z) - 0.1 + 1.1 * Part(seed, side + 2) * Part(seed, side + 12));
                    double tall = 0.5 + 0.55 * Smooth((grove - 0.56) / 0.2) * (0.6 + 0.4 * Part(seed, side + 22));
                    reeds.Add((x - fz * across, z + fx * across, 360 * Part(seed, side + 32), tall));
                }
            });
            return reeds;
        }

        /// <summary>L'herbe de la berge : de petites touffes sur la lèvre du lit, qui cassent la ligne entre la terre et le pré (comme <see cref="Reeds"/>).</summary>
        public static IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Tufts(AdventureMap map)
        {
            var tufts = new List<(double X, double Z, double Yaw, double Scale)>();
            Along(map, 0.3, 0.4, (x, z, fx, fz, half, roll, seed) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (Part(seed, side + 2) > 0.45 + 0.5 * FloodCourse.Wander(x / 4 - 30 * side, z / 4)) continue;
                    double across = side * (half + 0.02 + 0.85 * Part(seed, side + 12));
                    tufts.Add((x - fz * across, z + fx * across, 360 * Part(seed, side + 22), 0.2 + 0.2 * Part(seed, side + 32)));
                }
            });
            return tufts;
        }

        private delegate void Spot(double x, double z, double flowX, double flowZ, double half, double roll, int seed);

        /// <summary>Parcourt les bras ouverts, un point tous les <paramref name="step"/> m, à <paramref name="clear"/> m des chemins et des obstacles.</summary>
        private static void Along(AdventureMap map, double step, double clear, Spot spot)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            var solids = new List<IReadOnlyList<(double X, double Z)>>();
            foreach (SpaceObstacle o in map.Obstacles)
                if (!o.Low) solids.Add(o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList());
            foreach (SpaceObstacle o in map.Obstacles)
            {
                if (!Open(o.Id) || o.Points.Count != 4) continue;
                var p = o.Points.Select(q => (X: q.X.Raw / 10000.0, Z: q.Z.Raw / 10000.0)).ToList();
                double a = Gap(p[0], p[1]), b = Gap(p[1], p[2]);
                if (Math.Max(a, b) < 4 * Math.Min(a, b)) continue;   // un gué (7 m) : rien dans le passage
                int k = a < b ? 0 : 1;
                (double X, double Z) from = ((p[k].X + p[k + 1].X) / 2, (p[k].Z + p[k + 1].Z) / 2);
                (double X, double Z) to = ((p[(k + 2) % 4].X + p[(k + 3) % 4].X) / 2, (p[(k + 2) % 4].Z + p[(k + 3) % 4].Z) / 2);
                double length = Math.Max(a, b), half = Math.Min(a, b) / 2, fx = (to.X - from.X) / length, fz = (to.Z - from.Z) / length;
                var near = solids.Where(s => s.Any(q => Math.Abs((q.X - from.X) * -fz + (q.Z - from.Z) * fx) < 40)).ToList();
                for (int i = 1; (i + 0.5) * step < length; i++)
                {
                    int seed = unchecked((int)(FloodCourse.Dice((long)Math.Round(from.X * 10) + i * 7919L, (long)Math.Round(from.Z * 10)) * int.MaxValue));
                    double t = (i + 0.7 * (Part(seed, 0) - 0.5)) * step, x = from.X + fx * t, z = from.Z + fz * t;
                    if (TownRules.RoadAt(x, z, map.Roads).Edge < clear + half) continue;
                    if (near.Any(s => StyleRules.InsideDistance(x, z, s) > -clear)) continue;
                    spot(x, z, fx, fz, half, Part(seed, 1), seed);
                }
            }
        }

        /// <summary>La rivière en rase campagne : la vallée et les champs (ni le village, ni le lac, ni une chute ou un pont suspendu).</summary>
        public static bool Open(string id) => id != null && (id.StartsWith("riviere_vallee", StringComparison.Ordinal) || id.StartsWith("riviere_champs", StringComparison.Ordinal))
            && !id.EndsWith("_chute", StringComparison.Ordinal);

        private static double Part(int seed, int draw) => FloodCourse.Dice(seed, draw * 31L + 7);

        private static double Gap((double X, double Z) a, (double X, double Z) b) =>
            Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));

        private static double Unit(double t) => !(t > 0) ? 0 : t > 1 ? 1 : t;

        private static double Smooth(double t)
        {
            t = Unit(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>
        /// La forme d'une pierre : une boule de 10 pans sur 5 rangs, bosselée d'après <paramref name="stone"/>, un peu aplatie ; sommets en mètres
        /// autour de son centre au sol (0, 0, 0), coordonnées de texture en mètres. Triangles dans le sens de Unity (face dehors).
        /// </summary>
        public static StyleMesh Shape(RiverStone stone)
        {
            const int Around = 10, Rings = 5;
            var mesh = new StyleMesh();
            double yaw = stone.Yaw * Math.PI / 180, height = Math.Max(0.12, stone.Radius * 0.85), middle = stone.Top - height;
            for (int r = 0; r <= Rings; r++)
            {
                double lat = Math.PI * (r / (double)Rings - 0.5);
                for (int i = 0; i <= Around; i++)
                {
                    double a = 2 * Math.PI * (i % Around) / Around, cx = Math.Cos(a) * Math.Cos(lat), cz = Math.Sin(a) * Math.Cos(lat), cy = Math.Sin(lat);
                    int corner = r == 0 || r == Rings ? r * 100 : r * 100 + i % Around;
                    double bump = 0.82 + 0.3 * Part(stone.Seed, 60 + corner), x = cx * stone.Radius * bump * 1.15, z = cz * stone.Radius * bump * 0.9;
                    mesh.Vertices.Add(new StyleVector(x * Math.Cos(yaw) - z * Math.Sin(yaw), middle + cy * height * (0.9 + 0.1 * bump), x * Math.Sin(yaw) + z * Math.Cos(yaw)));
                    mesh.Uvs.Add((a * stone.Radius, lat * stone.Radius));
                }
            }
            for (int r = 0; r < Rings; r++)
                for (int i = 0; i < Around; i++)
                {
                    int p = r * (Around + 1) + i, q = p + Around + 1;
                    StyleVector v = mesh.Vertices[p], w = mesh.Vertices[q + 1];
                    var outward = new StyleVector(v.X + w.X, (v.Y + w.Y) - 2 * middle, v.Z + w.Z);
                    mesh.Indexed(p, q, p + 1, outward);
                    mesh.Indexed(p + 1, q, q + 1, outward);
                }
            return mesh;
        }
    }
}
