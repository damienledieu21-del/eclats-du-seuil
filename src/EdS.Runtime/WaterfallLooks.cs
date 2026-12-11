using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.15.4 : une chute d'eau sur la face d'une falaise : la falaise et l'eau qui la touche, le point de la face d'où elle tombe (au sol ;
    /// m), le sens du large (vecteur unitaire, de la falaise vers l'eau), sa largeur au sommet, la hauteur de sa lèvre au-dessus du sol, ce
    /// dont la lèvre est en retrait dans la roche et la distance de la face où la nappe touche l'eau (m).
    /// </summary>
    public readonly struct Waterfall
    {
        public Waterfall(string cliff, string water, double x, double z, double outX, double outZ, double width, double lip, double inset, double reach)
        {
            Cliff = cliff;
            Water = water;
            X = x;
            Z = z;
            OutX = outX;
            OutZ = outZ;
            Width = width;
            Lip = lip;
            Inset = inset;
            Reach = reach;
        }

        public string Cliff { get; }
        public string Water { get; }
        public double X { get; }
        public double Z { get; }
        public double OutX { get; }
        public double OutZ { get; }
        public double Width { get; }
        public double Lip { get; }
        public double Inset { get; }
        public double Reach { get; }

        /// <summary>Le pied de la chute : là où la nappe touche l'eau (écume et brume).</summary>
        public double FootX => X + OutX * Reach;
        public double FootZ => Z + OutZ * Reach;
    }

    /// <summary>V3.15.4 : un sommet de la nappe d'une chute : place (m ; y : hauteur au-dessus du sol du pied), texture, teinte et opacité.</summary>
    public readonly struct WaterfallVertex
    {
        public WaterfallVertex(double x, double y, double z, double u, double v, double white, double alpha)
        {
            X = x;
            Y = y;
            Z = z;
            U = u;
            V = v;
            White = white;
            Alpha = alpha;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double U { get; }

        /// <summary>Le long de la chute, en tours de texture depuis la lèvre (la texture défile dans ce sens).</summary>
        public double V { get; }

        /// <summary>Part de blanc (0 : eau bleutée de la lèvre ; 1 : écume du pied).</summary>
        public double White { get; }
        public double Alpha { get; }
    }

    /// <summary>
    /// V3.15.4 (demande de Damien du 11 décembre 2026 : la chute d'eau de la cascade) : la cascade de la vallée, sans Unity. Une chute tombe
    /// là où une eau (« riviere… ») vient toucher une falaise habillée par le kit de la vallée (<see cref="Falls"/> : aux Vallons, la rivière
    /// de la vallée au pied de <c>falaise_cascade</c>) : place, largeur et hauteur sont tirées des données (les sommets de l'eau contre la
    /// falaise, le pan de falaise au-dessus). La nappe (<see cref="Sheet"/>) quitte la lèvre en retrait dans la roche et retombe en arc
    /// devant la face, de plus en plus blanche ; sa texture de filets d'eau (<see cref="Streak"/>) défile vers le bas
    /// (<see cref="Scroll"/>). En hiver elle gèle (V3.15.7 : <see cref="Freeze"/>). Écume et brume au pied (<see cref="Mist"/>, <see cref="Foam"/>). Affichage seulement : aucun obstacle,
    /// aucune règle ; rien dans l'Envers.
    /// </summary>
    public static class WaterfallLooks
    {
        /// <summary>Une eau touche une falaise si au moins deux de ses sommets sont à moins de cette distance (m) de son emprise.</summary>
        public const double TouchGap = 1.0;

        /// <summary>Largeur de la chute : celle de l'eau contre la falaise, élargie de cette part (la nappe s'étale sur la roche), entre deux bornes (m).</summary>
        public const double Spread = 1.6, MinWidth = 3.0, MaxWidth = 8.0;

        /// <summary>La lèvre est à cette part de la hauteur du pan de falaise (sous sa crête déchiquetée).</summary>
        public const double LipShare = 0.86;

        /// <summary>La lèvre est en retrait dans la roche de cette part de l'épaisseur de la falaise ; la nappe touche l'eau à cette distance (m) de la face.</summary>
        public const double InsetShare = 0.36, Reach = 1.2;

        /// <summary>La nappe s'élargit de cette part de la lèvre au pied ; son milieu est bombé d'autant (m) vers le large.</summary>
        public const double Widen = 0.3, Bulge = 0.3;

        /// <summary>Un tour de la texture de filets d'eau couvre cette longueur de chute (m) ; elle défile de tant de tours par seconde.</summary>
        public const double StreakMeters = 6.0, ScrollPerSecond = 0.85;

        /// <summary>
        /// Les chutes d'eau de l'aire : pour chaque falaise du kit (<see cref="ValleyPiece.Cliff"/>) et chaque eau (« riviere… », obstacle
        /// bas) qui la touche (<see cref="TouchGap"/>), une chute au milieu des sommets de l'eau contre la falaise, sur la face tournée vers
        /// cette eau. Hauteur : celle du pan de falaise au-dessus (<paramref name="layout"/>, <see cref="ValleyLooks.Layout"/>) ; sans pan
        /// (kit absent des données), pas de chute. Dans l'ordre de l'aire.
        /// </summary>
        public static IReadOnlyList<Waterfall> Falls(IEnumerable<SpaceObstacle> obstacles, IEnumerable<ValleyProp> layout)
        {
            if (obstacles is null) throw new ArgumentNullException(nameof(obstacles));
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            var all = obstacles.Select(o => (Obstacle: o, Points: o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList())).ToList();
            var modules = layout.Where(p => p.Piece == ValleyPiece.Cliff && p.Obstacle != null).ToList();
            var result = new List<Waterfall>();
            foreach (var cliff in all.Where(o => ValleyLooks.PieceFor(o.Obstacle.Id) == ValleyPiece.Cliff))
            {
                var f = ValleyLooks.FrameOf(cliff.Points);
                if (!(f.Length > 0) || !(f.Depth > 0)) continue;
                foreach (var water in all.Where(o => o.Obstacle.Low && o.Obstacle.Id.StartsWith("riviere", StringComparison.Ordinal)))
                {
                    var near = water.Points.Where(p => StyleRules.InsideDistance(p.X, p.Z, cliff.Points) > -TouchGap).ToList();
                    if (near.Count < 2) continue;
                    // Le long de la falaise : le milieu des sommets de l'eau contre elle ; la face : celle du côté de l'eau.
                    double u = near.Average(p => p.X * f.DirX + p.Z * f.DirZ);
                    double span = near.Max(p => p.X * f.DirX + p.Z * f.DirZ) - near.Min(p => p.X * f.DirX + p.Z * f.DirZ);
                    double side = water.Points.Average(p => p.X * f.NormalX + p.Z * f.NormalZ) >= f.Mid ? 1.0 : -1.0;
                    double v = f.Mid + side * f.Depth / 2;
                    double width = Math.Max(MinWidth, Math.Min(MaxWidth, span * Spread));
                    u = Math.Max(f.A0 + width / 2, Math.Min(f.A0 + f.Length - width / 2, u));
                    double x = u * f.DirX + v * f.NormalX, z = u * f.DirZ + v * f.NormalZ;
                    // Le pan de falaise au-dessus : celui dont le centre est le plus proche le long de la falaise.
                    ValleyProp? above = null;
                    double best = double.PositiveInfinity;
                    foreach (ValleyProp m in modules)
                    {
                        if (m.Obstacle != cliff.Obstacle.Id) continue;
                        double d = Math.Abs(m.X * f.DirX + m.Z * f.DirZ - u);
                        if (d < best) { best = d; above = m; }
                    }
                    if (above is null) continue;
                    result.Add(new Waterfall(cliff.Obstacle.Id, water.Obstacle.Id, x, z, side * f.NormalX, side * f.NormalZ, width,
                        (above.Value.Height - above.Value.Sink) * LipShare, f.Depth * InsetShare, Reach));
                }
            }
            return result;
        }

        /// <summary>Le pied de la chute est-il dans le rectangle donné (bords compris) ? La zone la pose alors ; sinon la case de son pied.</summary>
        public static bool Inside(Waterfall fall, (double MinX, double MinZ, double MaxX, double MaxZ) rect) =>
            fall.FootX >= rect.MinX && fall.FootX <= rect.MaxX && fall.FootZ >= rect.MinZ && fall.FootZ <= rect.MaxZ;

        /// <summary>La case [x0, x1[ × [z0, z1[ pose-t-elle la chute (son pied dans la case, hors de la fenêtre de la zone <paramref name="hole"/>) ?</summary>
        public static bool InCell(Waterfall fall, double x0, double z0, double x1, double z1, (double MinX, double MinZ, double MaxX, double MaxZ)? hole) =>
            fall.FootX >= x0 && fall.FootX < x1 && fall.FootZ >= z0 && fall.FootZ < z1 && !(hole is (double, double, double, double) rect && Inside(fall, rect));

        /// <summary>Rangs de la nappe selon la machine (chaque rang a trois sommets) : moins sur un téléphone.</summary>
        public static int Segments(DeviceTier tier) => tier == DeviceTier.Phone ? 6 : tier == DeviceTier.Modest ? 10 : 16;

        /// <summary>
        /// La nappe de la chute, en <paramref name="segments"/> rangs de trois sommets (bord, milieu, bord), de la lèvre au pied : l'eau
        /// quitte la lèvre à l'horizontale et retombe en arc (elle avance à vitesse égale et tombe de plus en plus vite), s'élargit, son
        /// milieu bombé vers le large. Transparente à la lèvre (elle sort de la roche) et sur ses bords, plus blanche vers le pied. Le sommet
        /// d'indice <c>3 × rang + colonne</c> ; triangles : <see cref="Triangles"/>.
        /// </summary>
        public static IReadOnlyList<WaterfallVertex> Sheet(Waterfall fall, int segments)
        {
            if (segments < 2 || segments > 64) throw new ArgumentOutOfRangeException(nameof(segments));
            var result = new List<WaterfallVertex>(3 * (segments + 1));
            // Le travers de la nappe : perpendiculaire au large, au sol.
            double ax = -fall.OutZ, az = fall.OutX, length = 0, px = 0, py = 0;
            for (int i = 0; i <= segments; i++)
            {
                double t = (double)i / segments;
                double away = -fall.Inset + (fall.Inset + fall.Reach) * t, y = fall.Lip * (1 - t * t);
                if (i > 0) length += Math.Sqrt((away - px) * (away - px) + (y - py) * (y - py));
                px = away;
                py = y;
                double half = fall.Width / 2 * (1 + Widen * t), white = t * t, alpha = Math.Min(1.0, t / 0.12) * (0.78 + 0.2 * t);
                for (int c = -1; c <= 1; c++)
                {
                    double o = away + (c == 0 ? Bulge * t : 0);
                    result.Add(new WaterfallVertex(fall.X + fall.OutX * o + ax * half * c, y, fall.Z + fall.OutZ * o + az * half * c, (c + 1) / 2.0,
                        length / StreakMeters, white, c == 0 ? alpha : alpha * 0.45));
                }
            }
            return result;
        }

        /// <summary>Les triangles de la nappe de <paramref name="segments"/> rangs (indices des sommets de <see cref="Sheet"/>), quatre par rang.</summary>
        public static IReadOnlyList<int> Triangles(int segments)
        {
            if (segments < 2 || segments > 64) throw new ArgumentOutOfRangeException(nameof(segments));
            var result = new List<int>(12 * segments);
            for (int i = 0; i < segments; i++)
                for (int c = 0; c < 2; c++)
                {
                    int a = 3 * i + c, b = a + 1, d = a + 3, e = d + 1;
                    result.AddRange(new[] { a, d, b, b, d, e });
                }
            return result;
        }

        /// <summary>
        /// Opacité (0 à 255) du point (<paramref name="x"/>, <paramref name="y"/>) de la texture de filets d'eau, large de
        /// <paramref name="width"/> et haute de <paramref name="height"/> : des filets verticaux d'épaisseurs inégales, chacun plus ou moins
        /// dense le long de sa course. Elle se répète sans couture de haut en bas (elle défile) ; toujours la même (aucun hasard).
        /// </summary>
        public static byte Streak(int x, int y, int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            int cx = ((x % width) + width) % width;
            double v = (((y % height) + height) % height) / (double)height;
            uint h = unchecked((uint)cx * 2654435761u);
            h ^= h >> 15;
            h = unchecked(h * 2246822519u);
            h ^= h >> 13;
            double strand = 0.35 + 0.65 * (h % 1000u) / 1000.0, phase = ((h >> 10) % 1000u) / 1000.0;
            int waves = 1 + (int)((h >> 20) % 3u);
            // Voisin doux : la moyenne avec la colonne d'à côté évite un peigne de traits durs.
            double run = 0.62 + 0.38 * Math.Sin(2 * Math.PI * (waves * v + phase));
            double fine = 0.85 + 0.15 * Math.Sin(2 * Math.PI * (7 * v + phase * 3));
            return (byte)Math.Round(255 * Math.Max(0.0, Math.Min(1.0, strand * run * fine)));
        }

        /// <summary>Décalage de la texture (tours, dans [0, 1[) au temps <paramref name="seconds"/> : les filets descendent, <see cref="ScrollPerSecond"/> tours par seconde.</summary>
        public static double Scroll(double seconds)
        {
            double turns = seconds * ScrollPerSecond;
            double frac = turns - Math.Floor(turns);
            return frac <= 0 ? 0.0 : 1.0 - frac;
        }

        /// <summary>
        /// La brume au pied de la chute selon la machine : bouffées à la seconde, au plus tant à la fois, de cette taille (m) au départ.
        /// Légère sur un téléphone.
        /// </summary>
        public static (double PerSecond, int Max, double Size) Mist(DeviceTier tier, Waterfall fall)
        {
            double k = Math.Max(0.6, Math.Min(1.6, fall.Width / 4.5));
            return tier == DeviceTier.Phone ? (2.0, 8, 1.6 * k) : tier == DeviceTier.Modest ? (4.0, 16, 1.8 * k) : (7.0, 30, 2.0 * k);
        }

        /// <summary>
        /// Le grondement de la chute, posé à son pied (la boucle de la rivière du catalogue, plus grave et plus forte, en son 3D comme les
        /// braises du four de Firmin) : entendu plein jusqu'à <c>Near</c> m, éteint à <c>Far</c> m ; <c>Gain</c> fois le volume de
        /// l'ambiance ; <c>Pitch</c> : hauteur de lecture. Plus la chute est haute, plus elle porte.
        /// </summary>
        public static (double Near, double Far, double Gain, double Pitch) Sound(Waterfall fall)
        {
            double k = Math.Max(0.5, Math.Min(1.5, fall.Lip / 12.0));
            return (5.0 * k, 45.0 * k, 1.6, 0.8);
        }

        /// <summary>
        /// Relecture indépendante de la PR #355 : hauteur (m, par rapport au sol affiché au pied de la face) où finit la nappe : la surface
        /// de l'eau réellement dessinée. Dans la zone, la vraie eau coule dans son lit creusé (<see cref="StyleRules.WaterLevel"/>, sous le
        /// sol) ; sans vraie eau, c'est le dessus du prisme d'eau posé au sol (<see cref="PrismWater"/>) ; dans une case (lit non creusé),
        /// l'eau est une nappe plate posée juste au-dessus du relief (<see cref="CellWater"/>).
        /// </summary>
        public static double WaterSurface(bool cell, bool carved) => cell ? CellWater : carved ? StyleRules.WaterLevel : PrismWater;

        public const double CellWater = 0.03, PrismWater = 0.12;

        /// <summary>
        /// V3.15.7 (demande de Damien du 11 décembre 2026 : la chute gèle en hiver) : le taux de gel de la chute (0 : elle coule ; 1 : prise
        /// par la glace) d'après la glace du lac montrée (<paramref name="ice"/>, de 0 à 1 : <c>SeasonLook.Ice</c>, le même calendrier, le
        /// même serveur en réseau). Borné à [0, 1] ; une valeur absente (NaN) vaut 0 (la chute coule). Affichage seulement.
        /// </summary>
        public static double Freeze(double ice) => double.IsNaN(ice) ? 0.0 : Math.Max(0.0, Math.Min(1.0, ice));

        /// <summary>Part de la vitesse de défilement de la nappe (1 : plein ; 0 : figée une fois gelée), pour un taux de gel (<see cref="Freeze"/>).</summary>
        public static double FlowSpeed(double freeze) => 1.0 - Freeze(freeze);

        /// <summary>
        /// Part du débit de la brume et de l'écume (1 : plein ; 0 : nul une fois gelée) : plus vite perdu que l'écoulement (le carré du
        /// reste), la brume tombe avant que la nappe ne s'arrête.
        /// </summary>
        public static double Spray(double freeze)
        {
            double rest = 1.0 - Freeze(freeze);
            return rest * rest;
        }

        /// <summary>Part du volume du grondement (1 : plein ; 0 : nul une fois gelée), comme <see cref="Spray"/>.</summary>
        public static double Rumble(double freeze) => Spray(freeze);

        /// <summary>La teinte de la glace : bleu pâle (rouge, vert, bleu), et la part de la teinte de la nappe qu'elle remplace une fois gelée.</summary>
        public const double IceR = 0.80, IceG = 0.92, IceB = 1.0, IceMix = 0.85;

        /// <summary>L'opacité de la nappe prise par la glace, en multiple de celle de l'eau (plus opaque ; le résultat reste borné à 1 par le shader).</summary>
        public const double IceOpacity = 1.45;

        /// <summary>
        /// La teinte de la nappe pour un taux de gel : <c>R, G, B</c> et <c>Mix</c> (part de la teinte de l'eau remplacée par cette couleur :
        /// 0, l'eau ; au plus <see cref="IceMix"/>, la glace bleu pâle) et <c>Opacity</c> (multiple de l'opacité de l'eau : 1, puis
        /// <see cref="IceOpacity"/>). À 0 : l'eau, sans rien changer (<c>Mix</c> 0, <c>Opacity</c> 1).
        /// </summary>
        public static (double R, double G, double B, double Mix, double Opacity) Tint(double freeze)
        {
            double f = Freeze(freeze);
            return (IceR, IceG, IceB, IceMix * f, 1.0 + (IceOpacity - 1.0) * f);
        }

        /// <summary>L'écume qui jaillit au pied selon la machine : gouttes à la seconde et au plus tant à la fois ; aucune sur un téléphone.</summary>
        public static (double PerSecond, int Max) Foam(DeviceTier tier) =>
            tier == DeviceTier.Phone ? (0.0, 0) : tier == DeviceTier.Modest ? (14.0, 24) : (28.0, 48);
    }
}
