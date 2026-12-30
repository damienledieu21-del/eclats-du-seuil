using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.0 (relecture indépendante de la PR #451 : sur la crête, vers (324, 1146) et (344, 1141), la roche restait sous le terrain et l'on butait sur du
    /// vide) : les crêtes sur leur relief. La pose d'un pan (<see cref="Pose"/>), la hauteur de roche en travers de la bande (<see cref="Stops"/>), et ce qu'il
    /// faut ajouter là où elle ne montre pas l'arrêt.
    /// </summary>
    public static partial class CragLooks
    {
        /// <summary>
        /// Hauteur de la roche des deux pans du kit (part de leur hauteur), vus de dessus : douze colonnes le long de x, quatre rangs le long de z, repère de
        /// Unity ; la plus petite de chaque case (<c>scripts/atelier/vallee/profil_falaises.py</c>).
        /// </summary>
        private static readonly double[,] CliffProfile =
        {
            { 0.05, 0.06, 0.05, 0.00 }, { 0.34, 0.40, 0.41, 0.40 }, { 0.44, 0.48, 0.58, 0.44 }, { 0.65, 0.67, 0.65, 0.65 },
            { 0.66, 0.85, 0.85, 0.66 }, { 0.73, 0.87, 0.87, 0.57 }, { 0.59, 0.89, 0.89, 0.59 }, { 0.90, 0.91, 0.92, 0.90 },
            { 0.92, 0.96, 0.96, 0.91 }, { 0.67, 0.98, 0.98, 0.52 }, { 0.73, 0.99, 0.99, 0.08 }, { 0.06, 0.98, 0.98, 0.00 },
        }, ScreeProfile =
        {
            { 0.00, 0.00, 0.10, 0.00 }, { 0.00, 0.10, 0.36, 0.36 }, { 0.00, 0.12, 0.94, 0.86 }, { 0.09, 0.12, 0.94, 0.83 },
            { 0.00, 0.20, 0.96, 0.61 }, { 0.00, 0.16, 0.94, 0.61 }, { 0.08, 0.25, 0.94, 0.94 }, { 0.07, 0.25, 0.94, 0.94 },
            { 0.08, 0.88, 0.96, 0.94 }, { 0.12, 0.67, 0.94, 0.94 }, { 0.11, 0.64, 0.94, 0.88 }, { 0.09, 0.24, 0.41, 0.40 },
        };

        /// <summary>Hauteur (part) de la roche du modèle <paramref name="model"/> à la place (<paramref name="along"/>, <paramref name="across"/>), de -0,5 à 0,5 ; 0 au-dehors.</summary>
        public static double Profile(string model, double along, double across)
        {
            if (!(along > -0.5 && along < 0.5 && across > -0.5 && across < 0.5)) return 0;
            double[,] table = model == ValleyLooks.ScreeCliffModel ? ScreeProfile : CliffProfile;
            return table[Math.Min(11, (int)((along + 0.5) * 12)), Math.Min(3, (int)((across + 0.5) * 4))];
        }

        /// <summary>Un pan garde au moins cette hauteur (m) au-dessus du plus haut sol de sa partie du milieu ; il ne s'étire pas de plus de <see cref="StretchMost"/>.</summary>
        public const double PanAbove = 1.8, StretchMost = 1.9;

        /// <summary>
        /// La pose d'un pan couché (<see cref="ValleyProp.Lean"/>) sur le sol <paramref name="height"/> (null : plat) : la hauteur de son sol, son penchant
        /// (degrés, sens de Unity) et son étirement en hauteur. Le plus haut qu'il puisse être sans qu'aucun de ses bords ne flotte ; étiré si le terrain
        /// (une bosse, la pente en travers) le couvrirait.
        /// </summary>
        public static (double Ground, double Slant, double Stretch) Pose(ValleyProp pan, Func<double, double, double>? height)
        {
            double lean = pan.Lean ?? 0;
            if (height is null) return (0, lean, 1);
            (double ax, double az) = ValleyLooks.AxisOf(pan.Yaw);
            double At(double a, double b) => height(pan.X + ax * a * pan.Along - az * b * pan.Across, pan.Z + az * a * pan.Along + ax * b * pan.Across);
            double slant = Slant(At(0.5, 0) - At(-0.5, 0), pan.Along, lean), rise = Math.Tan(slant * Math.PI / 180) * pan.Along;
            double lowest = double.MaxValue, highest = double.MinValue;
            for (int i = 0; i <= 6; i++)
                for (int j = -1; j <= 1; j++)
                {
                    double a = i / 6.0 - 0.5, over = At(a, j * 0.5) - a * rise;
                    lowest = Math.Min(lowest, over);
                    if (i >= 1 && i <= 5) highest = Math.Max(highest, over);
                }
            double ground = Math.Min(At(0, 0), lowest + Math.Max(0, pan.Sink - 0.25));
            return (ground, slant, Math.Max(1, Math.Min(StretchMost, (highest + PanAbove - ground + pan.Sink) / (0.9 * pan.Height))));
        }

        /// <summary>
        /// La roche dans la bande d'une falaise, vue de dessus sur une grille : le sol et le plus haut de la roche de chaque case (m). Remplie pan par pan et rocher
        /// par rocher.
        /// </summary>
        private sealed class Field
        {
            public const double Step = 0.5;

            /// <summary>Mailles du sol relevé : un mètre le long, un quart de bande en travers ; entre elles, le sol est droit (à quelques centimètres près).</summary>
            private const int Quarters = 4;
            public readonly int Count, Lanes;
            private readonly double[] _coarse, _ground, _rock;
            private readonly double _a0, _v0, _dx, _dz, _nx, _nz, _width, _depth;
            private readonly int _meters;
            private readonly Func<double, double, double>? _height;

            public Field(IReadOnlyList<(double X, double Z)> points, Func<double, double, double>? height)
            {
                var f = ValleyLooks.FrameOf(points);
                (_dx, _dz, _nx, _nz, _a0, _v0, _depth, _height) = (f.DirX, f.DirZ, f.NormalX, f.NormalZ, f.A0, f.Mid - f.Depth / 2, f.Depth, height);
                Count = (int)Math.Floor(f.Length / Step) + 1;
                Lanes = Math.Max(2, (int)Math.Round(f.Depth / Step)) + 1;
                _width = f.Depth / (Lanes - 1);
                _meters = (int)Math.Ceiling(f.Length) + 1;
                _coarse = new double[height is null ? 0 : _meters * (Quarters + 1)];
                if (height != null)
                    for (int i = 0; i < _meters; i++)
                        for (int k = 0; k <= Quarters; k++)
                        {
                            double a = _a0 + i, b = _v0 + k * _depth / Quarters;
                            _coarse[i * (Quarters + 1) + k] = height(a * _dx + b * _nx, a * _dz + b * _nz);
                        }
                _ground = new double[Count * Lanes];
                _rock = new double[Count * Lanes];
                for (int i = 0; i < Count; i++)
                    for (int k = 0; k < Lanes; k++)
                    {
                        (double x, double z) = At(i, k);
                        _ground[i * Lanes + k] = Ground(x, z);
                        _rock[i * Lanes + k] = double.MinValue;
                    }
            }

            /// <summary>Le sol relevé en (<paramref name="x"/>, <paramref name="z"/>), celui du bord au-dehors de la bande.</summary>
            public double Ground(double x, double z)
            {
                if (_height is null) return 0;
                double u = Math.Max(0, Math.Min(_meters - 1.001, x * _dx + z * _dz - _a0)), v = Math.Max(0, Math.Min(Quarters - 0.001, (x * _nx + z * _nz - _v0) * Quarters / _depth));
                int i = (int)u, k = (int)v, at = i * (Quarters + 1) + k;
                double s = u - i, t = v - k;
                return (_coarse[at] * (1 - s) + _coarse[at + Quarters + 1] * s) * (1 - t) + (_coarse[at + 1] * (1 - s) + _coarse[at + Quarters + 2] * s) * t;
            }

            private (double X, double Z) At(int i, int k)
            {
                double a = _a0 + i * Step, b = _v0 + k * _width;
                return (a * _dx + b * _nx, a * _dz + b * _nz);
            }

            private (int From, int To) Reach(double x, double z, double reach)
            {
                double u = x * _dx + z * _dz - _a0;
                return (Math.Max(0, (int)Math.Ceiling((u - reach) / Step)), Math.Min(Count - 1, (int)Math.Floor((u + reach) / Step)));
            }

            public void Put(ValleyProp pan)
            {
                (double ground, double slant, double stretch) = Pose(pan, _height);
                double sin = Math.Sin(slant * Math.PI / 180), cos = Math.Cos(slant * Math.PI / 180), high = pan.Height * stretch;
                (double ax, double az) = ValleyLooks.AxisOf(pan.Yaw);
                // Le dessus du pan, point par point, tombe dans la case qu'il couvre une fois penché.
                int n = (int)Math.Ceiling(pan.Along / (0.5 * Step)), m = (int)Math.Ceiling(pan.Across / (0.5 * Step));
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < m; j++)
                    {
                        double a = (i + 0.5) / n - 0.5, b = (j + 0.5) / m - 0.5, h = high * Profile(pan.Model, a, b), s = a * pan.Along * cos - h * sin, t = b * pan.Across;
                        if (!(h > 0)) continue;
                        double x = pan.X + ax * s - az * t, z = pan.Z + az * s + ax * t;
                        int along = (int)Math.Round((x * _dx + z * _dz - _a0) / Step), lane = (int)Math.Round((x * _nx + z * _nz - _v0) / _width);
                        if (along >= 0 && along < Count && lane >= 0 && lane < Lanes) Raise(along, lane, ground - pan.Sink + a * pan.Along * sin + h * cos);
                    }
            }

            public void Put(CragStone stone)
            {
                double ground = Foot(stone, Ground), reach = Math.Min(stone.Rx, stone.Rz);
                (int from, int to) = Reach(stone.X, stone.Z, reach);
                for (int i = from; i <= to; i++)
                    for (int k = 0; k < Lanes; k++)
                    {
                        (double x, double z) = At(i, k);
                        double d = Math.Sqrt((x - stone.X) * (x - stone.X) + (z - stone.Z) * (z - stone.Z)) / reach;
                        if (d < 0.75) Raise(i, k, ground + stone.Height * (d < 0.3 ? 0.76 : d < 0.5 ? 0.5 : 0.28));   // le dessus, l'épaule, le ventre, au moins (StoneShapes.Boulder)
                    }
            }

            private void Raise(int i, int k, double top) => _rock[i * Lanes + k] = Math.Max(_rock[i * Lanes + k], top);

            /// <summary>
            /// Hauteur (m) de roche qui montre l'arrêt à qui vient du côté <paramref name="side"/> (-1, 1), au rang <paramref name="i"/> : la plus haute de sa moitié de
            /// bande, à un pas près, au-dessus du sol où l'on s'arrête et du sol sous elle.
            /// </summary>
            public double Stop(int i, int side)
            {
                int edge = side < 0 ? 0 : Lanes - 1, half = Lanes / 2;
                double best = 0, stop = _ground[i * Lanes + edge];
                for (int n = Math.Max(0, i - 1); n <= Math.Min(Count - 1, i + 1); n++)
                    for (int k = 0; k <= half; k++)
                    {
                        int at = n * Lanes + (side < 0 ? k : Lanes - 1 - k);
                        best = Math.Max(best, _rock[at] - Math.Max(stop, _ground[at]));
                    }
                return best;
            }

            /// <summary>Écart (m) entre deux rangs de cases en travers.</summary>
            public double Lane => _width;

            public double Edge(int i, int side) => _ground[i * Lanes + (side < 0 ? 0 : Lanes - 1)];
        }

        /// <summary>
        /// Ce qui montre l'arrêt, tous les demi-mètres le long de la bande et de chaque côté : la hauteur (m) de roche dans la moitié de bande de ce côté, au-dessus
        /// du sol affiché (<paramref name="height"/>, null : plat).
        /// </summary>
        public static IReadOnlyList<(double U, int Side, double High)> Stops(IReadOnlyList<(double X, double Z)> points, IEnumerable<ValleyProp> pans, IEnumerable<CragStone> stones,
            Func<double, double, double>? height = null)
        {
            var field = new Field(points, height);
            foreach (ValleyProp p in pans) field.Put(p);
            foreach (CragStone s in stones) field.Put(s);
            var result = new List<(double, int, double)>(2 * field.Count);
            for (int i = 0; i < field.Count; i++)
                for (int side = -1; side <= 1; side += 2) result.Add((i * Field.Step, side, field.Stop(i, side)));
            return result;
        }

        /// <summary>Le sol d'un rocher : le point le plus bas sous lui. Rien ne flotte sur une pente.</summary>
        internal static double Foot(CragStone s, Func<double, double, double>? height)
        {
            if (height is null) return 0;
            double reach = Math.Min(s.Rx, s.Rz) * 0.8;
            return Math.Min(height(s.X, s.Z), Math.Min(Math.Min(height(s.X - reach, s.Z), height(s.X + reach, s.Z)), Math.Min(height(s.X, s.Z - reach), height(s.X, s.Z + reach))));
        }

        /// <summary>
        /// Le sol des crêtes de l'aire <paramref name="whole"/> sur <paramref name="relief"/>, en texte (tous les 8 m, au centimètre) : même texte, mêmes rochers.
        /// Un pont ouvert ou une maison rebâtie change le relief de l'aire, pas celui des crêtes : leurs rochers ne sont pas refaits.
        /// </summary>
        public static string GroundKey(AdventureMap whole, GroundRelief? relief)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var text = new System.Text.StringBuilder();
            foreach (SpaceObstacle o in whole.Obstacles)
            {
                if (whole.Envers || ValleyLooks.PieceFor(o.Id) != ValleyPiece.Cliff) continue;
                var points = o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();
                if (!Covers(o.Id, points)) continue;
                var f = ValleyLooks.FrameOf(points);
                text.Append(o.Id).Append(FormattableString.Invariant($":{f.A0:0.##},{f.Mid:0.##},{f.Length:0.##},{f.Depth:0.##}"));
                for (double u = 0; u <= f.Length; u += 8)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        double a = f.A0 + u, b = f.Mid + side * f.Depth / 2;
                        text.Append(' ').Append(relief is null ? 0 : (int)Math.Round(100 * relief.Height(a * f.DirX + b * f.NormalX, a * f.DirZ + b * f.NormalZ)));
                    }
                text.Append(';');
            }
            return text.ToString();
        }

        /// <summary>
        /// Un rocher au bord de la bande partout où la roche ne montre pas l'arrêt de ce côté (<see cref="LowestStop"/>), assez haut pour le sol qu'il a sous lui.
        /// <paramref name="add"/> pose un rocher (le long, en travers, demi-tailles, hauteur, lacet, enfoncement) et le rend.
        /// </summary>
        private static void Fill(IReadOnlyList<(double X, double Z)> points, IEnumerable<ValleyProp> pans, IEnumerable<CragStone> stones, Func<double, double, double>? height,
            StoneDice dice, double half, Func<double, double, double, double, double, double, double, CragStone> add)
        {
            var field = new Field(points, height);
            foreach (ValleyProp p in pans) field.Put(p);
            foreach (CragStone s in stones) field.Put(s);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < field.Count; i++)
                {
                    // Le sol où l'on s'arrête, contre celui du rocher : ce qu'il lui faut de plus sur une pente en travers ; plus il est haut, plus il est large. (Tout
                    // au bout de la bande, un rocher plus petit : il n'en sort pas, et montre quand même le bout.) Un second s'il ne suffit pas.
                    for (int tries = 0; tries < 3 && field.Stop(i, side) < LowestStop + 0.05; tries++)
                    {
                        bool end = i < 2 || i > field.Count - 3;
                        double r = end ? 0.65 : Math.Min(half * 0.9, dice.Range(0.95, 2.0)), round = end ? 1 : dice.Range(0.85, 1), over = dice.Range(0.15, 0.8), yaw = dice.Range(0, 360), high = 0;
                        double u = i * Field.Step + (tries == 0 ? 0.25 * r : 0), v = 0;
                        for (int turn = 0; turn < 2; turn++)
                        {
                            if (!end) r = Math.Min(half * 0.9, Math.Max(r, 0.42 * high));
                            v = side * (half - Math.Ceiling((r + 0.05) / field.Lane) * field.Lane);
                            CragStone probe = add(u, v, r, r * round, 0, yaw, 0.35);
                            high = Math.Min(5.5, (Math.Max(field.Edge(i, side), field.Ground(probe.X, probe.Z)) - Foot(probe, field.Ground) + LowestStop + over) / 0.73);
                        }
                        field.Put(add(u, v, r, r * round, high, yaw, 0.3 + 0.1 * high));
                    }
                }
        }
    }
}
