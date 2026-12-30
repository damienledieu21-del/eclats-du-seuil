using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>Un rocher d'éboulis d'une crête : sa place au sol, ses demi-tailles, sa hauteur, son lacet, son enfoncement (m, degrés).</summary>
    public readonly struct CragStone
    {
        public CragStone(string id, double x, double z, double rx, double rz, double height, double yaw, double sink, int stretch = 0)
        {
            Id = id;
            Stretch = stretch;
            X = x;
            Z = z;
            Rx = rx;
            Rz = rz;
            Height = height;
            Yaw = yaw;
            Sink = sink;
        }

        /// <summary>Nom stable (« falaise/r12 ») : sa forme en est tirée, la même dans la zone et dans une case.</summary>
        public string Id { get; }

        /// <summary>Le tronçon de la bande où il se trouve (<see cref="CragLooks.StretchMeters"/>) : les grands rochers d'un tronçon s'effacent ensemble devant la caméra.</summary>
        public int Stretch { get; }
        public double X { get; }
        public double Z { get; }
        public double Rx { get; }
        public double Rz { get; }
        public double Height { get; }
        public double Yaw { get; }
        public double Sink { get; }
    }

    /// <summary>
    /// V3.29.0 (campagne des Vallons, défaut relevé sur les photos du jeu : « la même dalle de rocher répétée en créneaux réguliers sur la crête ») : les
    /// longues falaises des collines et de la crête en lignes de rochers. Avant, des pans tous pareils (même longueur, même épaisseur, même sens, un tous les
    /// 12 m, ± 10 % de hauteur). Maintenant : de grands pans, des pans moyens et des trouées, de longueurs, hauteurs, sens et enfoncements tirés au sort ;
    /// dans chaque trouée, un éboulis de gros rochers à hauteur d'homme ; une épaule de roche au bout des pans ; des pierrailles au pied, des deux
    /// côtés. L'obstacle du moteur ne change pas : tout ce qui dépasse le genou reste dans sa bande, et la bande n'est nulle part vide
    /// (<see cref="Stops"/>, <see cref="LowestStop"/>) : on voit la roche là où l'on est arrêté. Les pans sont les deux modèles du kit de la vallée ;
    /// les rochers, des formes faites par le code (<see cref="StoneShapes.Boulder"/>) réunies en un dessin par vue ou par case. Pur, sans Unity.
    /// </summary>
    public static partial class CragLooks
    {
        /// <summary>Longueurs (m) de falaise concernées : plus courte, un seul tenant se tient ; plus longue, trop de pans.</summary>
        public const double Shortest = 40, Longest = 1800;

        /// <summary>Hauteur (m) au-dessous de laquelle une pierre s'enjambe : seules celles-là sortent de la bande de l'obstacle, d'au plus <see cref="Spill"/> m.</summary>
        public const double StepOver = 0.3, Spill = 1.6;

        /// <summary>Hauteur (m) que la roche atteint au moins, tout le long de la bande et de chaque côté, au-dessus du sol où l'on s'arrête (<see cref="Stops"/>).</summary>
        public const double LowestStop = 0.9;

        /// <summary>Longueur (m) d'un tronçon de grands rochers, et hauteur (m) à partir de laquelle un rocher en est un : il peut cacher le héros.</summary>
        public const double StretchMeters = 16, TallStone = 1.3;

        /// <summary>Hauteur montrée (m) de la crête : la plus basse et la plus haute d'un pan.</summary>
        public const double RidgeLow = 2.4, RidgeHigh = 10.5;

        /// <summary>
        /// Un pan suit la pente sous lui de cette part, d'au plus <see cref="SlantMost"/> degrés ; mais d'un bout à l'autre, il ne s'écarte pas de la pente de plus de
        /// <see cref="SlantGap"/> m : sur un versant raide, un long pan presque droit sortait du sol d'un côté et disparaissait dessous de l'autre.
        /// </summary>
        public const double SlantShare = 0.75, SlantMost = 18, SlantGap = 2.4;

        /// <summary>
        /// Penchant (degrés autour de son avant, sens de Unity ; positif : le bout du côté de son grand axe monte) d'un pan long de <paramref name="along"/> m sur un sol qui monte de
        /// <paramref name="rise"/> m d'un bout à l'autre, penché en plus de <paramref name="lean"/> degrés.
        /// </summary>
        public static double Slant(double rise, double along, double lean)
        {
            double length = Math.Max(0.1, along), slope = Math.Atan2(rise, length) * 180 / Math.PI, free = Math.Atan2(SlantGap, length) * 180 / Math.PI;
            double own = Math.Max(-SlantMost, Math.Min(SlantMost, slope * SlantShare)) + lean;
            return Math.Max(slope - free, Math.Min(slope + free, own));
        }

        /// <summary>
        /// La silhouette de la crête <paramref name="id"/> : la hauteur voulue (m) à <paramref name="u"/> m de son début, trois ondes de longueurs sans
        /// rapport : la ligne monte et descend d'un pan à l'autre, sans créneaux.
        /// </summary>
        public static double Ridge(string id, double u)
        {
            double Phase(string wave) => StyleRules.Variant(id + "/" + wave, 1000) * Math.PI / 500;
            double h = 5.4 + 2.3 * Math.Sin(u * 2 * Math.PI / 113 + Phase("a")) + 1.6 * Math.Sin(u * 2 * Math.PI / 47 + Phase("b")) + 0.9 * Math.Sin(u * 2 * Math.PI / 21 + Phase("c"));
            return Math.Max(RidgeLow, Math.Min(RidgeHigh, h));
        }

        /// <summary>Un pan ne s'amincit pas sous cette épaisseur (m) quand il se tourne.</summary>
        public const double ThinnestPan = 3.4;

        /// <summary>Teinte des rochers d'éboulis : le gris un peu chaud des pans du kit.</summary>
        public static readonly (double R, double G, double B) Tint = (0.56, 0.54, 0.50);

        private readonly struct Stretch
        {
            public Stretch(double from, double to, int kind)
            {
                From = from;
                To = to;
                Kind = kind;
            }

            public double From { get; }
            public double To { get; }

            /// <summary>0 : trouée ; 1 : pan moyen ; 2 : grand pan.</summary>
            public int Kind { get; }
            public double Length => To - From;
        }

        /// <summary>La falaise d'emprise <paramref name="points"/> prend-elle cette mise en place ? (longue bande étroite ; la grande paroi de la cascade non)</summary>
        public static bool Covers(string? id, IReadOnlyList<(double X, double Z)>? points)
        {
            if (ValleyLooks.PieceFor(id) != ValleyPiece.Cliff || points is null || points.Count < 3) return false;
            var f = ValleyLooks.FrameOf(points);
            return f.Length >= Shortest && f.Length <= Longest && f.Depth > 1 && f.Depth < ValleyLooks.GreatCliffDepth;
        }

        /// <summary>
        /// La suite des tronçons d'une falaise de <paramref name="length"/> m, bout à bout et sans reste : jamais deux trouées de suite, jamais une trouée au
        /// bout, jamais trois pans du même genre à la file.
        /// </summary>
        private static List<Stretch> Stretches(string id, double length, DeviceTier tier)
        {
            var dice = new StoneDice(id + "/crete");
            double pitch = ValleyLooks.Pitch(tier);
            var parts = new List<(double Length, int Kind)>();
            double sum = 0;
            int same = 0, last = -1;
            while (sum < length)
            {
                int kind = last > 0 && dice.Next() < 0.36 ? 0 : dice.Next() < 0.6 ? 2 : 1;
                if (kind != 0 && kind == last && ++same >= 2) kind = 3 - kind;
                if (kind != last) same = 0;
                double l = kind == 0 ? dice.Range(4.0, 9.5) : kind == 1 ? dice.Range(7.5, 12.0) * pitch : dice.Range(14.0, 23.0) * pitch;
                parts.Add((l, kind));
                sum += l;
                last = kind;
            }
            if (parts[parts.Count - 1].Kind == 0)
            {
                sum -= parts[parts.Count - 1].Length;
                parts.RemoveAt(parts.Count - 1);
            }
            double k = length / sum, at = 0;
            var result = new List<Stretch>(parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                double to = i == parts.Count - 1 ? length : at + parts[i].Length * k;
                result.Add(new Stretch(at, to, parts[i].Kind));
                at = to;
            }
            return result;
        }

        /// <summary>
        /// Les pans de la falaise <paramref name="id"/>, dans l'ordre : chacun son modèle, sa longueur (il pénètre ses voisins), son épaisseur, sa hauteur,
        /// son enfoncement et son lacet, tourné autant que sa longueur le permet sans qu'un coin sorte de la bande. Vide si <see cref="Covers"/> est faux.
        /// </summary>
        public static IReadOnlyList<ValleyProp> Pans(string id, IReadOnlyList<(double X, double Z)> points, DeviceTier tier = DeviceTier.Full)
        {
            var result = new List<ValleyProp>();
            if (!Covers(id, points)) return result;
            var f = ValleyLooks.FrameOf(points);
            var stretches = Stretches(id, f.Length, tier);
            double way = ValleyLooks.YawOf(f.DirX, f.DirZ);
            int rank = 0;
            for (int i = 0; i < stretches.Count; i++)
            {
                Stretch s = stretches[i];
                if (s.Kind == 0) continue;
                var dice = new StoneDice(id + "/" + rank + "/pan");
                // Le pan mord sur le pan voisin (pas sur une trouée, qu'il laisse ouverte), jamais au-delà des bouts de la bande.
                double before = i > 0 && stretches[i - 1].Kind != 0 ? 0.16 * s.Length : 0, after = i + 1 < stretches.Count && stretches[i + 1].Kind != 0 ? 0.16 * s.Length : 0;
                double u0 = s.From - before, u1 = s.To + after, wanted = u1 - u0;
                double turnMost = Math.Asin(Math.Min(0.36, Math.Max(0, f.Depth - ThinnestPan) / wanted)), turn = turnMost * dice.Range(-1, 1);
                double sin = Math.Abs(Math.Sin(turn)), cos = Math.Cos(turn);
                double across = Math.Max(1.0, Math.Min(f.Depth, (f.Depth - wanted * sin) / cos)), along = (wanted - across * sin) / cos;
                if (sin < 0.12) across *= dice.Range(0.78, 1.0);
                double room = Math.Max(0, f.Depth - along * sin - across * cos) / 2, v = f.Mid + room * dice.Range(-1, 1), u = f.A0 + (u0 + u1) / 2;
                // La crête donne la hauteur ; un pan garde l'allure d'un affleurement, plus long que haut, sauf une dent de temps en temps.
                double ridge = Ridge(id, (u0 + u1) / 2), shown = Math.Max(RidgeLow, Math.Min(ridge * dice.Range(0.82, 1.18), along * (dice.Next() < 0.08 ? 0.8 : 0.5)));
                double sink = dice.Range(0.18, 0.5) * shown + 0.4;
                string model = ValleyLooks.CliffVariant(id, rank) == 0 ? ValleyLooks.CliffModel : ValleyLooks.ScreeCliffModel;
                result.Add(new ValleyProp(id + "/" + rank, id, ValleyPiece.Cliff, model, u * f.DirX + v * f.NormalX, u * f.DirZ + v * f.NormalZ, along, across, shown + sink,
                    ValleyLooks.Turn(way + turn * 180 / Math.PI + (dice.Next() < 0.5 ? 180 : 0)), sink, dice.Range(-5, 5)));
                rank++;
            }
            return result;
        }

        /// <summary>
        /// Les rochers d'éboulis de la falaise <paramref name="id"/>, dans l'ordre : ceux des trouées (à hauteur d'homme, sur deux rangs), les épaules au bout
        /// des pans (jusqu'aux trois quarts de la crête), les pierrailles du pied des deux côtés de la bande, quelques cailloux roulés au-dehors ; puis ceux qui
        /// manquent pour montrer l'arrêt sur le sol affiché <paramref name="ground"/> (null : plat).
        /// </summary>
        public static IReadOnlyList<CragStone> Stones(string id, IReadOnlyList<(double X, double Z)> points, DeviceTier tier = DeviceTier.Full, Func<double, double, double>? ground = null)
        {
            var result = new List<CragStone>();
            if (!Covers(id, points)) return result;
            var f = ValleyLooks.FrameOf(points);
            var stretches = Stretches(id, f.Length, tier);
            var dice = new StoneDice(id + "/eboulis");
            double half = f.Depth / 2;
            CragStone Make(double u, double v, double rx, double rz, double height, double yaw, double sink)
            {
                // Un rocher qui arrête reste dans la bande : ramené vers son milieu s'il le faut.
                double reach = Math.Max(rx, rz);
                if (height > StepOver) v = Math.Max(-half + reach, Math.Min(half - reach, v));
                u = Math.Max(reach, Math.Min(f.Length - reach, u));
                double a = f.A0 + u, b = f.Mid + v;
                return new CragStone(id + "/r" + result.Count, a * f.DirX + b * f.NormalX, a * f.DirZ + b * f.NormalZ, rx, rz, height, ValleyLooks.Turn(yaw), sink, (int)(u / StretchMeters));
            }
            void Add(double u, double v, double rx, double rz, double height, double yaw, double sink) => result.Add(Make(u, v, rx, rz, height, yaw, sink));
            for (int i = 0; i < stretches.Count; i++)
            {
                Stretch s = stretches[i];
                if (s.Kind == 0)
                {
                    // Le rang qui arrête : des rochers qui se touchent, au milieu de la bande ; un second rang, plus bas, un peu partout autour.
                    double u = s.From - 0.7;
                    while (u < s.To + 0.7)
                    {
                        double r = dice.Range(0.95, 1.6);
                        Add(u + r * 0.6, dice.Range(-0.45, 0.45) * half, r, r * dice.Range(0.82, 0.98), dice.Range(1.35, 2.7), dice.Range(0, 360), dice.Range(0.3, 0.7));
                        u += r * 1.05;
                    }
                    int more = (int)Math.Round(s.Length * 0.9);
                    for (int k = 0; k < more; k++)
                    {
                        double r = dice.Range(0.4, 0.95);
                        Add(s.From + s.Length * dice.Next(), dice.Range(-0.95, 0.95) * half, r, r * dice.Range(0.7, 0.95), r * dice.Range(0.8, 1.35), dice.Range(0, 360), 0.25);
                    }
                    continue;
                }
                // Des épaules à chaque bout du pan, de chaque côté : sa tranche droite ne se voit plus, la crête descend par paliers.
                double high = Ridge(id, (s.From + s.To) / 2);
                for (int k = 0; k < 4; k++)
                {
                    bool end = k >= 2;
                    double r = Math.Min(half * 0.94, dice.Range(1.1, 2.0) * (0.7 + high / 14)), off = r * dice.Range(-0.35, 0.8);
                    Add(end ? s.To - off : s.From + off, (k % 2 == 0 ? -1 : 1) * dice.Range(0.1, 0.6) * half, r, r * dice.Range(0.7, 0.95), high * dice.Range(0.28, 0.72), dice.Range(0, 360), dice.Range(0.4, 0.9));
                }
            }
            // Le pied, des deux côtés : des pierres de plus en plus petites vers le dehors.
            double step = tier == DeviceTier.Phone ? 3.4 : tier == DeviceTier.Modest ? 1.9 : 1.5;
            for (int side = -1; side <= 1; side += 2)
                for (double u = dice.Range(0, step); u < f.Length; u += step * dice.Range(0.5, 1.5))
                {
                    double roll = dice.Next();
                    if (roll < 0.62)
                    {
                        double r = dice.Range(0.28, 0.7);
                        Add(u, side * half * dice.Range(0.72, 0.98), r, r * dice.Range(0.65, 0.95), r * dice.Range(0.75, 1.3), dice.Range(0, 360), 0.15);
                    }
                    else
                    {
                        double r = dice.Range(0.12, 0.3);
                        Add(u, side * (half + Spill * dice.Next() * dice.Next()), r, r * dice.Range(0.65, 0.95), Math.Min(StepOver, r * dice.Range(0.6, 1.0)), dice.Range(0, 360), 0.06);
                    }
                }
            // Là où la roche ne montre pas l'arrêt (un creux entre deux rochers, un pan que le terrain couvre) : un rocher de plus, au bord.
            Fill(points, Pans(id, points, tier), result.ToList(), ground, dice, half, (u, v, rx, rz, height, yaw, sink) =>
            {
                CragStone stone = Make(u, v, rx, rz, height, yaw, sink);
                if (height > 0) result.Add(stone);
                return stone;
            });
            return result;
        }

        /// <summary>
        /// Tous les rochers d'éboulis de l'aire <paramref name="whole"/> (jamais l'Envers) sur son relief <paramref name="relief"/> (null : plat), dans l'ordre de ses
        /// obstacles ; à faire une fois par relief.
        /// </summary>
        public static IReadOnlyList<CragStone> Layout(AdventureMap whole, DeviceTier tier = DeviceTier.Full, GroundRelief? relief = null)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<CragStone>();
            if (whole.Envers) return result;
            Func<double, double, double>? ground = relief is null || relief.IsFlat ? (Func<double, double, double>?)null : (x, z) => relief.Height(x, z);
            foreach (SpaceObstacle o in whole.Obstacles)
                if (ValleyLooks.PieceFor(o.Id) == ValleyPiece.Cliff)
                    result.AddRange(Stones(o.Id, o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList(), tier, ground));
            return result;
        }

        /// <summary>
        /// Les rochers posés sur le sol <paramref name="height"/> (hauteur en x, z), réunis en un maillage. Chacun part du point le plus bas sous lui : rien
        /// ne flotte sur une pente. Même forme pour un même rocher, quelle que soit la vue.
        /// </summary>
        public static StyleMesh Shape(IEnumerable<CragStone> stones, Func<double, double, double>? height, double tile = 1.8)
        {
            if (stones is null) throw new ArgumentNullException(nameof(stones));
            var mesh = new StyleMesh();
            foreach (CragStone s in stones)
            {
                StoneShapes.Boulder(mesh, new StoneDice(s.Id), new StyleVector(s.X, Foot(s, height), s.Z), s.Rx, s.Rz, s.Height, s.Yaw, s.Sink, tile);
            }
            return mesh;
        }

        /// <summary>
        /// Les rochers <paramref name="stones"/> en groupes : d'abord toutes les pierrailles ensemble (<c>Tall</c> faux), puis les grands rochers
        /// (<see cref="TallStone"/>) d'un même tronçon d'une même falaise, qui peuvent cacher le héros : la vue inscrit chacun de ces groupes parmi ce qui
        /// s'efface devant la caméra. L'ordre ne dépend que des rochers.
        /// </summary>
        public static IReadOnlyList<(bool Tall, IReadOnlyList<CragStone> Stones)> Groups(IEnumerable<CragStone> stones)
        {
            var result = new List<(bool, IReadOnlyList<CragStone>)>();
            var small = new List<CragStone>();
            var tall = new Dictionary<(string, int), List<CragStone>>();
            var order = new List<(string, int)>();
            foreach (CragStone s in stones ?? throw new ArgumentNullException(nameof(stones)))
            {
                if (s.Height < TallStone)
                {
                    small.Add(s);
                    continue;
                }
                (string, int) key = (s.Id.Substring(0, s.Id.LastIndexOf('/')), s.Stretch);
                if (!tall.TryGetValue(key, out List<CragStone>? group))
                {
                    tall[key] = group = new List<CragStone>();
                    order.Add(key);
                }
                group.Add(s);
            }
            if (small.Count > 0) result.Add((false, small));
            foreach ((string, int) key in order) result.Add((true, tall[key]));
            return result;
        }

        /// <summary>Les rochers de la fenêtre de la zone (bords compris) ; tous sans fenêtre.</summary>
        public static IEnumerable<CragStone> ForZone(IEnumerable<CragStone> layout, (double MinX, double MinZ, double MaxX, double MaxZ)? window) =>
            window is (double x0, double z0, double x1, double z1) ? layout.Where(s => s.X >= x0 && s.X <= x1 && s.Z >= z0 && s.Z <= z1) : layout;

        /// <summary>Les rochers d'une case, hors de la fenêtre de la zone (<paramref name="hole"/>) : ni double, ni manque (<see cref="ValleyLooks.ForCell"/>).</summary>
        public static IEnumerable<CragStone> ForCell(IEnumerable<CragStone> layout, double x0, double z0, double x1, double z1, (double MinX, double MinZ, double MaxX, double MaxZ)? hole) =>
            layout.Where(s => s.X >= x0 && s.X < x1 && s.Z >= z0 && s.Z < z1
                && !(hole is (double hx0, double hz0, double hx1, double hz1) && s.X >= hx0 && s.X <= hx1 && s.Z >= hz0 && s.Z <= hz1));
    }
}
