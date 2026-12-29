using System;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>V3.25.7 : une jambe à cette image : hanche, genou, cheville (m, repère du corps : x à droite, y en haut depuis le sol, z devant).</summary>
    public readonly struct LegPose
    {
        public LegPose(P hip, P knee, P ankle)
        {
            Hip = hip;
            Knee = knee;
            Ankle = ankle;
        }

        public P Hip { get; }
        public P Knee { get; }
        public P Ankle { get; }

        /// <summary>Point de la jambe : 0 la hanche, 1 le genou, 2 la cheville.</summary>
        public P At(double t) => t <= 1 ? Hip + (Knee - Hip) * t : Knee + (Ankle - Knee) * (t - 1);
    }

    /// <summary>
    /// V3.25.7 (« Elle porte une robe que personne ne lui connaissait, et ses bottes de travail dessous ») : la jupe longue de Dame Brunehilde, ivoire, faite par le
    /// code. À chaque image, elle suit le bassin, tombe en s'évasant et s'écarte là où une cuisse ou un mollet la pousse : les jambes ne la traversent ni à
    /// l'arrêt ni en marche. L'ourlet s'arrête au-dessus des bottes. Les tableaux sont faits une fois ; rien n'est créé ensuite. Sans Unity.
    /// </summary>
    public sealed class WeddingSkirt
    {
        /// <summary>Points d'un tour et rangs de la taille à l'ourlet.</summary>
        public const int Sides = 36, Rows = 15;

        /// <summary>Hauteur (m) de l'ourlet au-dessus du sol : le pied et la moitié de la botte se voient.</summary>
        public const double Hem = 0.24;

        /// <summary>Demi-épaisseur (m) d'une cuisse, d'un genou, d'une botte, vêtement compris ; et l'aisance de l'étoffe.</summary>
        public const double Thigh = 0.105, Knee = 0.08, Boot = 0.085, Ease = 0.018;

        private const int Samples = 24;

        private readonly double[] _radius = new double[Sides];
        private readonly double[] _above = new double[Sides];

        /// <summary>Points et normales, rang par rang (<see cref="Sides"/> + 1 par rang, la couture deux fois), l'endroit puis l'envers.</summary>
        public readonly P[] Points = new P[2 * (Sides + 1) * (Rows + 1)], Normals = new P[2 * (Sides + 1) * (Rows + 1)];
        public readonly (double U, double V)[] Uvs = new (double, double)[2 * (Sides + 1) * (Rows + 1)];
        public readonly int[] Triangles = new int[2 * 6 * Sides * Rows];

        public WeddingSkirt()
        {
            StallCell ivory = StallAtlas.Cell("creme");
            int half = Points.Length / 2;
            for (int j = 0; j <= Rows; j++)
                for (int i = 0; i <= Sides; i++)
                    Uvs[At(i, j)] = Uvs[half + At(i, j)] = StallAtlas.Uv(ivory, i / (double)Sides, 1 - j / (double)Rows);
            int k = 0;
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < Sides; i++)
                {
                    // Angle croissant de +z vers +x, rangs vers le bas : l'endroit tourne comme les aiguilles d'une montre, vu du dehors.
                    int a = At(i, j), b = At(i + 1, j), c = At(i, j + 1), d = At(i + 1, j + 1);
                    foreach (int t in new[] { a, c, d, a, d, b }) Triangles[k++] = t;
                    foreach (int t in new[] { a, d, c, a, b, d }) Triangles[k++] = half + t;
                }
        }

        private static int At(int side, int row) => row * (Sides + 1) + side;

        private static double Flesh(double t) => t <= 1 ? Thigh + (Knee - Thigh) * t : Knee + (Boot - Knee) * (t - 1);

        /// <summary>Forme la jupe sur le bassin <paramref name="hips"/> et les deux jambes de cette image.</summary>
        public void Shape(P hips, LegPose left, LegPose right)
        {
            double top = hips.Y + 0.1, drop = Math.Max(0.2, top - Hem);
            for (int i = 0; i < Sides; i++) _above[i] = 0;
            for (int j = 0; j <= Rows; j++)
            {
                double v = j / (double)Rows, y = top - drop * v, near = drop / Rows * 1.15;
                // Le milieu du rang glisse du bassin vers l'entre-deux des jambes : la jupe balance avec elles.
                P l = Level(left, y), r = Level(right, y);
                double follow = 0.75 * v;
                double cx = hips.X * (1 - follow) + (l.X + r.X) / 2 * follow, cz = hips.Z * (1 - follow) + (l.Z + r.Z) / 2 * follow;
                for (int i = 0; i < Sides; i++)
                {
                    double a = 2 * Math.PI * i / Sides, ux = Math.Sin(a), uz = Math.Cos(a);
                    // La coupe : ajustée à la taille, ample dès les hanches (par-dessus la tunique), évasée jusqu'à l'ourlet ; dix plis.
                    double slack = Math.Max(0, 1 - v / 0.28), hipped = 1 - slack * slack, rx = 0.165 + 0.062 * hipped + 0.135 * v, rz = 0.135 + 0.068 * hipped + 0.15 * v;
                    double cut = rx * rz / Math.Sqrt(rz * rz * ux * ux + rx * rx * uz * uz) * (1 + 0.08 * v * Math.Cos(10 * a));
                    double need = Math.Max(Push(left, y, near, cx, cz, ux, uz), Push(right, y, near, cx, cz, ux, uz));
                    // L'étoffe tombe : un rang ne rentre presque pas sous celui du dessus.
                    _radius[i] = Math.Max(Math.Max(cut, need), _above[i] * 0.97);
                }
                for (int i = 0; i < Sides; i++)
                {
                    // Un peu de tenue entre voisins, sans jamais rentrer dans la jambe.
                    double smooth = Math.Max(_radius[i], (_radius[(i + 1) % Sides] + _radius[(i + Sides - 1) % Sides]) / 2 * 0.99), a = 2 * Math.PI * i / Sides;
                    _above[i] = smooth;
                    Points[At(i, j)] = new P(cx + smooth * Math.Sin(a), y, cz + smooth * Math.Cos(a));
                }
                Points[At(Sides, j)] = Points[At(0, j)];
            }
            int half = Points.Length / 2;
            for (int j = 0; j <= Rows; j++)
                for (int i = 0; i <= Sides; i++)
                {
                    P across = Points[At(i % Sides + 1, j)] - Points[At((i + Sides - 1) % Sides, j)], down = Points[At(i, Math.Min(Rows, j + 1))] - Points[At(i, Math.Max(0, j - 1))];
                    P n = P.Cross(down, across).Unit;
                    Normals[At(i, j)] = n;
                    Points[half + At(i, j)] = Points[At(i, j)];
                    Normals[half + At(i, j)] = n * -1;
                }
        }

        /// <summary>La jambe à la hauteur <paramref name="y"/> (son point le plus proche de cette hauteur).</summary>
        private static P Level(LegPose leg, double y)
        {
            if (y >= leg.Knee.Y) return leg.At(Part(leg.Hip.Y, leg.Knee.Y, y));
            return leg.At(1 + Part(leg.Knee.Y, leg.Ankle.Y, y));
        }

        private static double Part(double from, double to, double y) => Math.Abs(to - from) < 1e-6 ? 0 : Math.Max(0, Math.Min(1, (y - from) / (to - from)));

        /// <summary>Jusqu'où la jambe pousse l'étoffe dans la direction (ux, uz), pour tout ce qui passe près de ce rang (un mollet levé compris).</summary>
        private static double Push(LegPose leg, double y, double near, double cx, double cz, double ux, double uz)
        {
            double need = 0;
            for (int s = 0; s <= Samples; s++)
            {
                double t = 2.0 * s / Samples, flesh = Flesh(t) + Ease;
                P p = leg.At(t);
                double gap = Math.Abs(p.Y - y);
                if (gap > near + flesh) continue;
                double wide = gap <= near ? flesh : Math.Sqrt(Math.Max(0, flesh * flesh - (gap - near) * (gap - near)));
                need = Math.Max(need, (p.X - cx) * ux + (p.Z - cz) * uz + wide);
            }
            return need;
        }

        /// <summary>Le point <paramref name="p"/> est-il sous la jupe (dans son contour à sa hauteur) ? Hors de ses hauteurs : non.</summary>
        public bool Covers(P p)
        {
            for (int j = 0; j < Rows; j++)
            {
                double up = Points[At(0, j)].Y, low = Points[At(0, j + 1)].Y;
                if (p.Y > up || p.Y < low) continue;
                double t = (up - p.Y) / Math.Max(1e-9, up - low);
                bool inside = false;
                P last = Points[At(Sides - 1, j)] + (Points[At(Sides - 1, j + 1)] - Points[At(Sides - 1, j)]) * t;
                for (int i = 0; i < Sides; i++)
                {
                    P q = Points[At(i, j)] + (Points[At(i, j + 1)] - Points[At(i, j)]) * t;
                    if (q.Z > p.Z != last.Z > p.Z && p.X < (last.X - q.X) * (p.Z - q.Z) / (last.Z - q.Z) + q.X) inside = !inside;
                    last = q;
                }
                return inside;
            }
            return false;
        }
    }
}
