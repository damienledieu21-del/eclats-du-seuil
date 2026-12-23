using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>La nappe d'une crue, prête pour un maillage : une grille de <see cref="Rows"/> × <see cref="Columns"/> sommets, l'amont d'abord.</summary>
    public sealed class FloodSheet
    {
        internal FloodSheet(int rows, int columns)
        {
            Rows = rows;
            Columns = columns;
            int n = checked(rows * columns);
            X = new float[n];
            Y = new float[n];
            Z = new float[n];
            Along = new float[n];
            Across = new float[n];
            Depth = new float[n];
            Current = new float[n];
            Shown = new float[n];
            Churn = new float[n];
            FlowX = new float[n];
            FlowZ = new float[n];
        }

        public int Rows { get; }
        public int Columns { get; }

        /// <summary>Place de chaque sommet (m), la surface de l'eau en <see cref="Y"/>.</summary>
        public float[] X { get; }
        public float[] Y { get; }
        public float[] Z { get; }

        /// <summary>Coordonnées du courant (m) : le long du lit, vers l'aval, et en travers.</summary>
        public float[] Along { get; }
        public float[] Across { get; }

        /// <summary>Hauteur d'eau (m) au-dessus du sol ; négative là où le sol dépasse : l'eau s'y arrête.</summary>
        public float[] Depth { get; }

        /// <summary>Force du courant (1 dans le lit, faible sur l'herbe) ; part montrée (0 aux deux bouts) ; remous du gué.</summary>
        public float[] Current { get; }
        public float[] Shown { get; }
        public float[] Churn { get; }

        /// <summary>Sens du courant (vecteur unitaire au sol).</summary>
        public float[] FlowX { get; }
        public float[] FlowZ { get; }

        /// <summary>Triangles, face vers le haut (Unity), sans ceux dont les trois sommets sont hors de l'eau.</summary>
        public int[] Triangles()
        {
            var list = new List<int>((Rows - 1) * (Columns - 1) * 6);
            void Add(int a, int b, int c)
            {
                if (Math.Max(Depth[a], Math.Max(Depth[b], Depth[c])) <= 0) return;
                double up = (Z[b] - Z[a]) * (X[c] - X[a]) - (X[b] - X[a]) * (Z[c] - Z[a]);   // y du produit (b − a) × (c − a)
                list.Add(a);
                list.Add(up >= 0 ? b : c);
                list.Add(up >= 0 ? c : b);
            }
            for (int r = 0; r + 1 < Rows; r++)
                for (int c = 0; c + 1 < Columns; c++)
                {
                    int i = r * Columns + c, j = i + Columns;
                    Add(i, j, i + 1);
                    Add(i + 1, j, j + 1);
                }
            return list.ToArray();
        }
    }

    /// <summary>
    /// Essai du 23 décembre 2026 (« les fleurs et les brins d'herbe percent au milieu du lit ») : où la crue noie les plantes basses : une carte
    /// de cases de <see cref="Cell"/> m, faite une fois avec la nappe (fil de calcul), lue touffe par touffe. Affichage seulement.
    /// </summary>
    public sealed class FloodCover
    {
        /// <summary>Côté (m) d'une case, et hauteur d'eau (m) qui couche et cache une touffe : au bord, dans l'eau mince, l'herbe perce encore.</summary>
        public const double Cell = 0.5, DrownDepth = 0.13;

        private readonly bool[] _under;
        private readonly int _columns, _rows;
        private readonly double _x0, _z0;

        public FloodCover(FloodSheet sheet)
        {
            if (sheet is null) throw new ArgumentNullException(nameof(sheet));
            double x1 = double.MinValue, z1 = double.MinValue;
            _x0 = _z0 = double.MaxValue;
            for (int i = 0; i < sheet.X.Length; i++)
            {
                _x0 = Math.Min(_x0, sheet.X[i]);
                _z0 = Math.Min(_z0, sheet.Z[i]);
                x1 = Math.Max(x1, sheet.X[i]);
                z1 = Math.Max(z1, sheet.Z[i]);
            }
            _columns = sheet.X.Length == 0 ? 0 : (int)Math.Ceiling((x1 - _x0) / Cell) + 1;
            _rows = sheet.X.Length == 0 ? 0 : (int)Math.Ceiling((z1 - _z0) / Cell) + 1;
            _under = new bool[checked(_columns * _rows)];
            // Chaque maille de la nappe est parcourue plus finement que les cases : aucune case sautée.
            int along = (int)Math.Ceiling(FloodCourse.Step / Cell * 1.5), across = (int)Math.Ceiling(FloodCourse.AcrossStep / Cell * 1.5);
            for (int r = 0; r + 1 < sheet.Rows; r++)
                for (int c = 0; c + 1 < sheet.Columns; c++)
                {
                    int a = r * sheet.Columns + c, b = a + sheet.Columns;
                    if (Math.Max(Math.Max(Shown(sheet, a), Shown(sheet, a + 1)), Math.Max(Shown(sheet, b), Shown(sheet, b + 1))) <= DrownDepth) continue;
                    for (int i = 0; i <= along; i++)
                        for (int j = 0; j <= across; j++)
                        {
                            double u = i / (double)along, v = j / (double)across;
                            double Mix(double p, double q, double s, double t) => (p + (q - p) * v) * (1 - u) + (s + (t - s) * v) * u;
                            if (Mix(Shown(sheet, a), Shown(sheet, a + 1), Shown(sheet, b), Shown(sheet, b + 1)) <= DrownDepth) continue;
                            _under[Index(Mix(sheet.X[a], sheet.X[a + 1], sheet.X[b], sheet.X[b + 1]), Mix(sheet.Z[a], sheet.Z[a + 1], sheet.Z[b], sheet.Z[b + 1]))] = true;
                        }
                }
        }

        /// <summary>Hauteur d'eau (m) qui se voit : nulle là où la crue s'efface, à ses deux bouts.</summary>
        private static double Shown(FloodSheet s, int i) => s.Shown[i] < 0.5f ? 0 : s.Depth[i];

        private int Index(double x, double z) => (int)((z - _z0) / Cell) * _columns + (int)((x - _x0) / Cell);

        /// <summary>Une touffe posée en (<paramref name="x"/>, <paramref name="z"/>) est-elle sous l'eau ?</summary>
        public bool Drowns(double x, double z)
        {
            if (!(x >= _x0) || !(z >= _z0)) return false;
            int c = (int)((x - _x0) / Cell), r = (int)((z - _z0) / Cell);
            return c < _columns && r < _rows && _under[r * _columns + c];
        }

        /// <summary>Le carré de demi-côté <paramref name="half"/> m autour de (<paramref name="x"/>, <paramref name="z"/>) touche-t-il la boîte de la crue ?</summary>
        public bool Touches(double x, double z, double half) =>
            x + half >= _x0 && z + half >= _z0 && x - half <= _x0 + _columns * Cell && z - half <= _z0 + _rows * Cell;
    }

    /// <summary>
    /// Essai du 22 décembre 2026 (la crue : « un tapis posé sur l'herbe », rectangle de 25 m coupé net) : le cours d'une crue. Les bras droits
    /// de la rivière (obstacles « riviere… » de quatre sommets) sont mis bout à bout depuis chaque gué en crue, sur <see cref="Reach"/> m en amont
    /// et en aval ; deux gués proches ont la même crue. L'axe est lissé aux coudes, et le niveau de l'eau, comparé au sol affiché, donne le
    /// bord : l'eau s'arrête où le terrain la dépasse. Aux deux bouts, la crue rejoint la rivière ordinaire sur <see cref="EndTaper"/> m.
    /// Affichage seulement (les règles restent dans <c>WorldSession.Floods</c>), sans Unity ni hasard : la même crue à chaque lancement.
    /// </summary>
    public sealed class FloodCourse
    {
        /// <summary>Longueur (m) de crue de chaque côté d'un gué, et raccord (m) à la rivière ordinaire à chaque bout.</summary>
        public const double Reach = 170, EndTaper = 65;

        /// <summary>
        /// Les eaux de <paramref name="obstacles"/> où une crue peut courir : la rivière en rase campagne (<see cref="RiverDecor.Open"/>). Elle s'arrête
        /// donc avant le pont suspendu, dont le tablier est au ras des berges et qui reste ouvert pendant la crue (décision du 19 décembre 2026).
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<(double X, double Z)>> Waters(IEnumerable<EdS.Domain.Space.SpaceObstacle> obstacles) =>
            (obstacles ?? throw new ArgumentNullException(nameof(obstacles))).Where(o => o.Low && RiverDecor.Open(o.Id))
                .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(q => (q.X.Raw / 10000.0, q.Z.Raw / 10000.0)).ToList()).ToList();

        /// <summary>Niveau (m) de l'eau au milieu du lit : la rivière ordinaire est à −0,3 m, le sol des berges à 0.</summary>
        public const double Level = 0.34, EndLevel = 0.05;

        /// <summary>Demi-largeur (m) calculée : le terrain (ou la pente de l'eau) arrête toujours la crue avant.</summary>
        public const double HalfWidth = 13.5;

        /// <summary>Pas (m) de la grille le long du courant et en travers.</summary>
        public const double Step = 1.5, AcrossStep = 0.75;

        /// <summary>Écart (m) au plus entre deux bras qui se suivent.</summary>
        public const double Joint = 8;

        private readonly (double X, double Z)[] _axis;

        private FloodCourse((double X, double Z)[] axis, double[] fords)
        {
            _axis = axis;
            Fords = fords;
        }

        /// <summary>L'axe du courant, un point tous les <see cref="Step"/> m, de l'amont vers l'aval.</summary>
        public IReadOnlyList<(double X, double Z)> Axis => _axis;

        /// <summary>Longueur (m).</summary>
        public double Length => (_axis.Length - 1) * Step;

        /// <summary>Place des gués le long du courant (m), croissante.</summary>
        public IReadOnlyList<double> Fords { get; }

        /// <summary>
        /// Les crues des gués <paramref name="fords"/> dans les bras <paramref name="waters"/> (les gués peuvent y être ; les eaux qui ne sont pas
        /// des bandes droites sont laissées). Une crue par suite de bras.
        /// </summary>
        public static IReadOnlyList<FloodCourse> Build(IReadOnlyList<IReadOnlyList<(double X, double Z)>> waters, IReadOnlyList<IReadOnlyList<(double X, double Z)>> fords)
        {
            if (waters is null) throw new ArgumentNullException(nameof(waters));
            if (fords is null) throw new ArgumentNullException(nameof(fords));
            var open = fords.Select(Arm).Where(a => a != null).Select(a => a!).ToList();
            var arms = waters.Select(Arm).Where(a => a != null).Select(a => a!).Where(a => !open.Any(f => Same(a, f))).ToList();
            var courses = new List<FloodCourse>();
            while (open.Count > 0)
            {
                (double X, double Z)[] first = open[0];
                open.RemoveAt(0);
                var line = new List<(double X, double Z)> { first[0], first[1] };
                var middles = new List<(double X, double Z)> { Mid(first) };
                for (int end = 0; end < 2; end++)
                {
                    line.Reverse();   // on prolonge par la fin de la ligne, d'un côté puis de l'autre
                    // On cherche le gué suivant jusqu'à deux fois la portée (leurs deux crues se rejoindraient), puis on coupe après le dernier gué.
                    int last = line.Count - 1;
                    double left = 2 * Reach;
                    while (left > 0)
                    {
                        (double X, double Z) tip = line[line.Count - 1], before = line[line.Count - 2];
                        (double X, double Z)[]? next = Nearest(open, tip, before, out int index), other = Nearest(arms, tip, before, out int otherIndex);
                        if (next != null && (other == null || Gap(tip, next[0]) <= Gap(tip, other[0])))
                        {
                            open.RemoveAt(index);
                            middles.Add(Mid(next));
                            line.Add(next[0]);
                            line.Add(next[1]);
                            last = line.Count - 1;
                            left = 2 * Reach;
                            continue;
                        }
                        if (other == null) break;
                        arms.RemoveAt(otherIndex);
                        line.Add(other[0]);
                        line.Add(other[1]);
                        left -= Gap(other[0], other[1]);
                    }
                    double kept = Reach;
                    for (int i = last + 1; i + 1 < line.Count; i += 2)
                    {
                        double length = Gap(line[i], line[i + 1]);
                        if (length >= kept)
                        {
                            line[i + 1] = Lerp(line[i], line[i + 1], kept / length);
                            line.RemoveRange(i + 2, line.Count - i - 2);
                        }
                        kept -= length;
                    }
                }
                courses.Add(Make(line, middles));
            }
            return courses;
        }

        private static FloodCourse Make(List<(double X, double Z)> line, List<(double X, double Z)> fords)
        {
            // Pas de recul au joint de deux bras qui se chevauchent : leurs deux bouts deviennent un seul point.
            var clean = new List<(double X, double Z)> { line[0] };
            for (int i = 1; i + 1 < line.Count; i += 2) clean.Add(Lerp(line[i], line[i + 1], 0.5));
            clean.Add(line[line.Count - 1]);
            // Vers l'aval : la rivière de la vallée va de la cascade à la plaine, vers le sud (l'eau reste au même niveau dans les données).
            if (clean[clean.Count - 1].Z > clean[0].Z) clean.Reverse();
            var even = Even(clean, Step);
            // Les coudes, lissés sur une dizaine de mètres.
            const int Half = 4;
            var smooth = new (double X, double Z)[even.Count];
            for (int i = 0; i < smooth.Length; i++)
            {
                int k = Math.Min(Half, Math.Min(i, smooth.Length - 1 - i));
                double x = 0, z = 0;
                for (int j = i - k; j <= i + k; j++)
                {
                    x += even[j].X;
                    z += even[j].Z;
                }
                smooth[i] = (x / (2 * k + 1), z / (2 * k + 1));
            }
            var course = new FloodCourse(smooth, Array.Empty<double>());
            return new FloodCourse(smooth, fords.Select(f => course.Locate(f.X, f.Z).Along).OrderBy(s => s).ToArray());
        }

        private static List<(double X, double Z)> Even(List<(double X, double Z)> line, double step)
        {
            var points = new List<(double X, double Z)> { line[0] };
            double into = step;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                double length = Gap(line[i], line[i + 1]);
                while (into <= length)
                {
                    points.Add(Lerp(line[i], line[i + 1], into / length));
                    into += step;
                }
                into -= length;
            }
            return points;
        }

        /// <summary>L'axe d'une bande droite (les milieux de ses deux petits côtés), ou null si ce n'en est pas une.</summary>
        private static (double X, double Z)[]? Arm(IReadOnlyList<(double X, double Z)> p)
        {
            if (p == null || p.Count != 4) return null;
            double a = Gap(p[0], p[1]), b = Gap(p[1], p[2]);
            if (Math.Max(a, b) < 1.5 * Math.Min(a, b)) return null;
            return a < b ? new[] { Lerp(p[0], p[1], 0.5), Lerp(p[2], p[3], 0.5) } : new[] { Lerp(p[1], p[2], 0.5), Lerp(p[3], p[0], 0.5) };
        }

        /// <summary>Le bras le plus proche du bout <paramref name="tip"/> (à <see cref="Joint"/> m au plus, sans faire demi-tour), tourné pour la suite.</summary>
        private static (double X, double Z)[]? Nearest(List<(double X, double Z)[]> arms, (double X, double Z) tip, (double X, double Z) before, out int index)
        {
            index = -1;
            (double X, double Z)[]? best = null;
            double gap = Joint;
            for (int i = 0; i < arms.Count; i++)
                for (int turn = 0; turn < 2; turn++)
                {
                    (double X, double Z) from = arms[i][turn], to = arms[i][1 - turn];
                    double d = Gap(tip, from);
                    if (d > gap || (to.X - from.X) * (tip.X - before.X) + (to.Z - from.Z) * (tip.Z - before.Z) <= 0) continue;
                    gap = d;
                    index = i;
                    best = new[] { from, to };
                }
            return best;
        }

        private static bool Same((double X, double Z)[] a, (double X, double Z)[] b) => Gap(Mid(a), Mid(b)) < 0.5;
        private static (double X, double Z) Mid((double X, double Z)[] a) => Lerp(a[0], a[1], 0.5);
        private static (double X, double Z) Lerp((double X, double Z) a, (double X, double Z) b, double t) => (a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);

        private static double Gap((double X, double Z) a, (double X, double Z) b) =>
            Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));

        /// <summary>Le point à <paramref name="along"/> m le long du courant, et le sens du courant (unitaire).</summary>
        public (double X, double Z, double FlowX, double FlowZ) At(double along)
        {
            double at = Math.Max(0, Math.Min(_axis.Length - 1, along / Step));
            int i = Math.Min(_axis.Length - 2, (int)at);
            (double X, double Z) p = Lerp(_axis[i], _axis[i + 1], at - i);
            (double X, double Z) a = _axis[Math.Max(0, i - 1)], b = _axis[Math.Min(_axis.Length - 1, i + 2)];
            double length = Math.Max(1e-9, Gap(a, b));
            return (p.X, p.Z, (b.X - a.X) / length, (b.Z - a.Z) / length);
        }

        /// <summary>La place de (<paramref name="x"/>, <paramref name="z"/>) dans le courant : le long et en travers (à gauche de l'aval, vu de dessus) (m).</summary>
        public (double Along, double Across) Locate(double x, double z)
        {
            double best = double.MaxValue, along = 0, across = 0;
            for (int i = 0; i + 1 < _axis.Length; i++)
            {
                (double X, double Z) a = _axis[i], b = _axis[i + 1];
                double ex = b.X - a.X, ez = b.Z - a.Z, l2 = Math.Max(1e-12, ex * ex + ez * ez);
                double t = Math.Max(0, Math.Min(1, ((x - a.X) * ex + (z - a.Z) * ez) / l2));
                double dx = x - a.X - t * ex, dz = z - a.Z - t * ez, d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                along = (i + t) * Step;
                across = (dz * ex - dx * ez) / Math.Sqrt(l2);
            }
            return (along, across);
        }

        /// <summary>Part (0 à 1) de la crue à <paramref name="along"/> m : pleine autour des gués, nulle aux deux bouts.</summary>
        public double Full(double along) => Taper(along, 1);

        /// <summary>De 0 au bout à 1 après le raccord (<paramref name="share"/> : sa part employée), qui finit toujours avant le gué le plus proche.</summary>
        private double Taper(double along, double share)
        {
            double start = Length / 2, end = Length / 2;
            if (Fords.Count > 0)
            {
                start = Math.Max(10, Fords[0] - 8);
                end = Math.Max(10, Length - Fords[Fords.Count - 1] - 8);
            }
            return Math.Min(Smooth(along / (Math.Min(EndTaper, start) * share)), Smooth((Length - along) / (Math.Min(EndTaper, end) * share)));
        }

        /// <summary>
        /// Hauteur (m) de la surface en (<paramref name="along"/>, <paramref name="across"/>), au point (<paramref name="x"/>, <paramref name="z"/>) :
        /// presque plate dans le lit, elle descend vers les berges, avec des langues irrégulières là où l'eau s'étale.
        /// </summary>
        public double Surface(double along, double across, double x, double z)
        {
            double side = Math.Abs(across), middle = EndLevel + (Level - EndLevel) * Full(along);
            double fall = Smooth((side - 3.5) / (HalfWidth - 3.5));
double tongues = (0.4 * (Wander(x / 17, z / 17) - 0.5) + 0.24 * (Wander(x / 7 + 40, z / 7) - 0.5) + 0.05 * (Wander(x / 2.6, z / 2.6 + 70) - 0.5)) * Smooth((side - 2) / 5);
            return middle + (EdgeLevel - middle) * fall + tongues * (0.4 + 0.6 * Full(along)) * (1 - fall * 0.6);
        }

        /// <summary>Niveau (m) de l'eau au bord de la grille : sous le sol des berges, l'eau n'y va jamais.</summary>
        private const double EdgeLevel = -0.12;

        /// <summary>Force du courant (0 à 1) à <paramref name="across"/> m de l'axe : le lit de 3 m court, l'eau étalée sur l'herbe traîne.</summary>
        public static double Current(double across) => 0.12 + 0.88 * (1 - Smooth((Math.Abs(across) - 1.4) / 2.6));

        /// <summary>Remous du gué (0 à 1) : l'eau bute sur les pierres du passage.</summary>
        public double Churn(double along, double across)
        {
            double churn = 0;
            foreach (double f in Fords) churn = Math.Max(churn, 1 - Smooth((Math.Abs(along - f) - 2.5) / 5));
            return churn * (1 - Smooth((Math.Abs(across) - 1.8) / 2.5));
        }

        /// <summary>
        /// Les pierres que le courant frappe autour de <paramref name="along"/> (le long, en travers, rayon à la surface de la crue ; m), les plus
        /// proches d'abord, au plus <paramref name="count"/> : seulement celles qui dépassent de l'eau et sont dans l'eau vive.
        /// </summary>
        public IReadOnlyList<(double Along, double Across, double Radius)> StonesNear(IReadOnlyList<RiverStone> stones, double along, int count)
        {
            if (stones is null) throw new ArgumentNullException(nameof(stones));
            (double x, double z, _, _) = At(along);
            var list = new List<(double Along, double Across, double Radius)>();
            foreach (RiverStone s in stones)
            {
                if (Gap((s.X, s.Z), (x, z)) > 60) continue;
                (double a, double b) = Locate(s.X, s.Z);
                if (Math.Abs(b) > 2.6 || s.Top < Surface(a, b, s.X, s.Z) + 0.04) continue;
                list.Add((a, b, s.Radius * 0.85));
            }
            return list.OrderBy(s => Math.Abs(s.Along - along)).Take(Math.Max(0, count)).ToList();
        }

        /// <summary>
        /// La nappe, d'après la hauteur du sol affiché <paramref name="ground"/> (lue sur n'importe quel fil). Un seul calcul par crue.
        /// </summary>
        public FloodSheet Sheet(Func<double, double, double> ground)
        {
            if (ground is null) throw new ArgumentNullException(nameof(ground));
            int half = (int)Math.Round(HalfWidth / AcrossStep);
            var s = new FloodSheet(_axis.Length, 2 * half + 1);
            for (int r = 0; r < s.Rows; r++)
            {
                double along = r * Step;
                (double cx, double cz, double fx, double fz) = At(along);
                for (int c = 0; c < s.Columns; c++)
                {
                    int i = r * s.Columns + c;
                    double across = (c - half) * AcrossStep, x = cx - fz * across, z = cz + fx * across;
                    double y = Surface(along, across, x, z);
                    s.X[i] = (float)x;
                    s.Y[i] = (float)y;
                    s.Z[i] = (float)z;
                    s.Along[i] = (float)along;
                    s.Across[i] = (float)across;
                    // Le bord de la grille n'est jamais montré, même si un creux du terrain y descend.
                    s.Depth[i] = (float)Math.Min(y - ground(x, z), (half - Math.Abs(c - half)) * 0.05);
                    s.Current[i] = (float)Current(across);
                    s.Shown[i] = (float)Taper(along, 0.7);
                    s.Churn[i] = (float)Churn(along, across);
                    s.FlowX[i] = (float)fx;
                    s.FlowZ[i] = (float)fz;
                }
            }
            return s;
        }

        /// <summary>Bruit doux de 0 à 1 (bruit de valeur sur une grille), fixe.</summary>
        internal static double Wander(double x, double z)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(z);
            double u = Smooth(x - i), v = Smooth(z - j);
            double a = Dice(i, j) + (Dice(i + 1, j) - Dice(i, j)) * u, b = Dice(i, j + 1) + (Dice(i + 1, j + 1) - Dice(i, j + 1)) * u;
            return a + (b - a) * v;
        }

        internal static double Dice(long i, long j)
        {
            unchecked
            {
                ulong h = (ulong)i * 0x9E3779B97F4A7C15UL ^ (ulong)j * 0xC2B2AE3D27D4EB4FUL;
                h = (h ^ (h >> 29)) * 0xBF58476D1CE4E5B9UL;
                h ^= h >> 32;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        private static double Smooth(double t)
        {
            if (!(t > 0)) return 0;
            return t >= 1 ? 1 : t * t * (3 - 2 * t);
        }
    }
}
