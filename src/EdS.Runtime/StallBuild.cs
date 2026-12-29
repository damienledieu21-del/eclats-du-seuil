using System;
using System.Collections.Generic;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>
    /// Étals d'artisan (essai du 22 décembre 2026) : la charpente, la bâche, la nappe, la pancarte et la lanterne d'un étal, faites par le code
    /// d'après <see cref="StallAtlas"/>, dans le repère de l'étal (z vers les clients, pivot au sol au centre : la place des données, inchangée).
    /// Affichage seulement, aucun obstacle ; sans Unity.
    /// </summary>
    public static class StallBuild
    {
        /// <summary>Milieu et taille de la pancarte (m).</summary>
        public const double SignY = 2.08, SignZ = 1.0, SignWidth = 1.16, SignHeight = 0.58;

        /// <summary>Milieu des vitres de la lanterne, pendue devant, du côté des outils.</summary>
        public const double LanternX = -0.98, LanternY = 1.97, LanternZ = 0.7;

        private const double RidgeY = 2.84, EaveY = 2.44;

        /// <summary>Demi-profondeur et demi-longueur (m) de la bâche.</summary>
        internal const double EaveZ = 0.92, HalfLength = 1.46;

        /// <summary>Faîte de la bâche au-dessus du sol (m).</summary>
        public const double RoofHeight = RidgeY;

        /// <summary>
        /// La bâche de <paramref name="stall"/> vue de la neige qui tombe (<see cref="SnowShelter"/>) : son identifiant et son contour au sol, en
        /// mètres dans le monde ; aucun flocon ne la traverse pour tomber sur les pièces.
        /// </summary>
        public static (string Id, IReadOnlyList<(double X, double Z)> Points) Cover(EdS.Data.Stalls.ArtisanStall stall)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            return (SnowfallLooks.StallRoof + stall.Id, new[] { StallClients.World(stall, -HalfLength, -EaveZ), StallClients.World(stall, HalfLength, -EaveZ),
                StallClients.World(stall, HalfLength, EaveZ), StallClients.World(stall, -HalfLength, EaveZ) });
        }

        /// <summary>
        /// Charpente, plateau et pancarte ; louée : nappe, marche du fond, lanterne et pictogramme du métier ; à louer : table nue, « À LOUER » et le
        /// petit panneau du métier posé contre la table. <paramref name="master"/> : cadre doré et ruban du maître artisan.
        /// </summary>
        public static StallMesh Frame(string profession, bool rented, bool master)
        {
            var m = new StallMesh();
            // Plateau : cinq planches jointives, un peu inégales, sur quatre pieds entretoisés.
            for (int i = 0; i < 5; i++)
                m.Box("planches", 0.012 * (i % 2), StallLooks.TableTop - 0.03 - 0.002 * (i % 3), -0.44 + 0.22 * i, 2.62 - 0.02 * (i % 3), 0.055, 0.214);
            foreach (double x in new[] { -1.12, 1.12 })
            {
                foreach (double z in new[] { -0.4, 0.4 }) m.Box("bois_sombre", x, 0.415, z, 0.095, 0.83, 0.095);
                m.Box("poutre", x, 0.78, 0, 0.07, 0.09, 0.9);
                m.Box("poutre", x, 0.24, 0, 0.05, 0.08, 0.76);
            }
            m.Box("poutre", 0, 0.24, 0, 2.2, 0.07, 0.05);
            // Perches, sablières, faîtière et chevrons.
            foreach (double x in new[] { -1.27, 1.27 })
            {
                foreach (double z in new[] { -0.66, 0.66 }) m.Box("poutre", x, 1.25, z, 0.08, 2.5, 0.08);
                m.Box("poutre", x, 2.46, 0, 0.06, 0.08, 1.4);
                m.Box("bois_sombre", x, 2.62, 0, 0.06, 0.34, 0.06);
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    m.Push(x, (RidgeY + EaveY) / 2 - 0.085, s * (EaveZ / 2 - 0.03), 0, s * Math.Atan2(RidgeY - EaveY, EaveZ) * 180 / Math.PI);
                    m.Box("poutre", 0, 0, 0, 0.05, 0.05, 0.92);
                    m.Pop();
                }
            }
            foreach (double z in new[] { -0.66, 0.66 }) m.Box("poutre", 0, 2.44, z, 2.62, 0.07, 0.06);
            m.Box("poutre", 0, RidgeY - 0.085, 0, 2.9, 0.07, 0.07);
            Sign(m, rented ? "enseigne_" + Trade(profession) : "enseigne_a_louer", rented && master);
            if (!rented)
            {
                // Le métier de l'étal à louer : son pictogramme, en petit, posé contre la table.
                m.Push(0.62, 0.3, 0.62, -7, -13);
                m.Box("bois_sombre", 0, 0, -0.018, 0.72, 0.37, 0.03);
                m.Picture("enseigne_" + Trade(profession), 0, 0, 0, 0.7, 0.35);
                m.Pop();
                return m;
            }
            // La marche du fond et la nappe : elle la suit, couvre le plateau et tombe devant.
            string cloth = "nappe_" + Trade(profession);
            m.Surface(cloth, 26, 11, (u, v) =>
            {
                double x = (u - 0.5) * 2.64, top = StallLooks.TableTop + 0.004, back = top + StallLooks.Step - 0.008;
                double wave = Math.Sin(u * 9 * 2 * Math.PI);
                switch ((int)Math.Round(v * 11))
                {
                    case 0: return new P(x, StallLooks.TableTop - 0.06, -0.558);
                    case 1: return new P(x, back, -0.555);
                    case 2: return new P(x, back, -0.3);
                    case 3: return new P(x, back, -0.045);
                    case 4: return new P(x, top, -0.035);
                    case 5: return new P(x, top, 0.25);
                    case 6: return new P(x, top, 0.553);
                    default:
                        double fall = ((int)Math.Round(v * 11) - 6) / 5.0;
                        return new P(x * (1 + 0.004 * fall), top - 0.02 - 0.44 * fall, 0.566 + 0.022 * wave * fall + 0.015 * fall);
                }
            }, false, false, (u, v) => (u, v * 11 <= 6 ? 1 - 0.6 * v * 11 / 6 : 0.4 * (1 - (v * 11 - 6) / 5)));
            if (profession == "peche")   // la glace pilée sous les poissons (les deux rangs, pas le coin des outils)
                foreach ((double z, double y) in new[] { (0.23, StallLooks.TableTop), (-0.29, StallLooks.TableTop + StallLooks.Step) })
                    m.Surface("glace", 22, 5, (u, v) =>
                    {
                        double rim = Math.Min(1, 7 * Math.Min(Math.Min(u * 2.5, (1 - u) * 2.5), Math.Min(v, 1 - v)));
                        return new P(-0.88 + 2.13 * u, y + 0.004 + rim * (0.008 + 0.012 * StallMesh.Hash(u * 41.3 + v * 17.9)), z - 0.24 + 0.48 * v);
                    }, false, true);
            if (profession == "herboristerie")   // les ficelles des bouquets, du cœur de chaque botte à la sablière
                foreach (StallPiece p in StallLooks.Props(profession, false))
                    if (p.Shape == StallShape.HerbBunch) m.Stick("corde", new P(p.X, p.Y + 0.12, p.Z), new P(p.X, 2.42, p.Z), 0.005, 0.005, 4);
            Lantern(m);
            return m;
        }

        /// <summary>Cases et outils : la pancarte de la boulangerie sert au métier inconnu.</summary>
        private static string Trade(string profession) => StallAtlas.Has("enseigne_" + profession) && StallAtlas.Has("nappe_" + profession) ? profession : "cuisine";

        private static void Sign(StallMesh m, string picture, bool master)
        {
            foreach (double x in new[] { -0.42, 0.42 })
            {
                m.Box("poutre", x, 2.44, 0.83, 0.05, 0.05, 0.42);
                m.Box("fer", x, SignY + SignHeight / 2 + 0.03, SignZ, 0.02, 0.09, 0.02);
            }
            m.Box("bois_sombre", 0, SignY, SignZ, SignWidth + 0.03, SignHeight + 0.03, 0.04);
            m.Picture(picture, 0, SignY, SignZ + 0.0215, SignWidth, SignHeight);
            m.Picture(picture, 0, SignY, SignZ - 0.0215, SignWidth, SignHeight, true);
            if (!master) return;
            // Maître artisan : un filet doré autour de la pancarte et une cocarde à son coin.
            foreach (double s in new[] { -1.0, 1.0 })
            {
                m.Box("or", 0, SignY + s * (SignHeight / 2 + 0.012), SignZ, SignWidth + 0.075, 0.035, 0.062);
                m.Box("or", s * (SignWidth / 2 + 0.02), SignY, SignZ, 0.035, SignHeight + 0.05, 0.062);
                m.Push(s * (SignWidth / 2 + 0.02), SignY + SignHeight / 2 + 0.03, SignZ);
                m.Ball("or", 0, 0.02, 0, 0.034, 0.034, 0.034, 8);
                m.Pop();
            }
            foreach (double s in new[] { -1.0, 1.0 })
            {
                m.Push(SignWidth / 2 - 0.03, SignY - SignHeight / 2 + 0.04, SignZ + 0.05 * s, s > 0 ? 0 : 180);
                foreach (double lean in new[] { -16.0, 14.0 })
                {
                    m.Push(0, 0, 0.004 + 0.003 * Math.Sign(lean), 0, 0, lean);
                    m.Surface("ruban", 1, 4, (u, v) => new P((u - 0.5) * 0.07, -0.25 * v, 0.012 * Math.Sin(v * 5)), false, false, (u, v) => (v, u));
                    m.Pop();
                }
                m.Push(0, 0, 0.012, 0, 90);
                m.Lathe("laine", 14, true, (0, -0.012), (0.085, -0.006), (0.085, 0.006), (0, 0.016));
                m.Lathe("or", 10, false, (0.045, 0.01), (0.034, 0.024), (0, 0.028));
                m.Pop();
                m.Pop();
            }
        }

        private static void Lantern(StallMesh m)
        {
            m.Stick("fer", new P(LanternX, 2.41, LanternZ), new P(LanternX, LanternY + 0.18, LanternZ), 0.007, 0.007, 4);
            m.Push(LanternX, LanternY, LanternZ);
            m.Lathe("suie", 4, true, (0, 0.1), (0.115, 0.1), (0.035, 0.17), (0, 0.18));
            m.Box("suie", 0, -0.11, 0, 0.15, 0.02, 0.15);
            foreach (double x in new[] { -0.064, 0.064 })
                foreach (double z in new[] { -0.064, 0.064 }) m.Box("suie", x, 0, z, 0.014, 0.21, 0.014);
            m.Pop();
        }

        /// <summary>Les quatre vitres de la lanterne : à part, leur lueur suit la nuit.</summary>
        public static StallMesh Glass()
        {
            var m = new StallMesh();
            m.Box("lanterne", LanternX, LanternY, LanternZ, 0.112, 0.2, 0.112);
            return m;
        }

        /// <summary>
        /// La bâche : deux pans tendus sur la charpente, qui pendent un peu entre les chevrons, et leur lambrequin festonné ; rayée aux couleurs du
        /// métier une fois louée, toile nue sinon. À part : c'est elle qui prend la neige l'hiver.
        /// </summary>
        public static StallMesh Roof(string profession, bool rented)
        {
            var m = new StallMesh();
            string cloth = rented ? "toile_" + Trade(profession) : "toile_nue";
            // Festons : un par rayure (neuf sur la longueur, comme l'image).
            double Drop(double u) => 0.11 + 0.06 * Math.Abs(Math.Sin(u * 9 * Math.PI));
            foreach (double side in new[] { -1.0, 1.0 })
            {
                m.Surface(cloth, 18, 6, (u, v) =>
                {
                    double sag = 0.035 * Math.Sin(Math.PI * u) * Math.Sin(Math.PI * v) + 0.012 * Math.Sin(Math.PI * u);
                    return new P((u - 0.5) * 2 * HalfLength, RidgeY - (RidgeY - EaveY) * v - sag, side * EaveZ * v);
                }, false, false, (u, v) => (u, 1 - 0.86 * v));
                m.Surface(cloth, 36, 2, (u, v) => new P((u - 0.5) * 2 * HalfLength, EaveY - 0.012 * Math.Sin(Math.PI * u) - Drop(u) * v, side * (EaveZ + 0.004 + 0.012 * v)), false, false,
                    (u, v) => (u, 0.14 * (1 - v)));
            }
            return m;
        }

        /// <summary>
        /// Dessine d'un bloc les pièces et outils <paramref name="pieces"/> (leurs formes ; l'appelant en a retiré celles montrées par un modèle).
        /// Chaque forme est mise à sa taille d'après sa vraie boîte, comme les modèles du jeu : son plus grand côté au sol vaut
        /// <see cref="StallPiece.Width"/>, centrée, posée sur son support.
        /// </summary>
        public static StallMesh Shapes(IEnumerable<StallPiece> pieces)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            var m = new StallMesh();
            foreach (StallPiece p in pieces)
            {
                StallBox b = Box(p.Shape, p.Variant);
                double k = p.Width / Math.Max(b.Width, b.Depth);
                m.Push(p.X, p.Y, p.Z, p.Yaw, 0, 0, k);
                m.Push(-(b.MinX + b.MaxX) / 2, -b.MinY, -(b.MinZ + b.MaxZ) / 2);
                StallShapes.Draw(m, p.Shape, p.Variant);
                m.Pop();
                m.Pop();
            }
            return m;
        }

        /// <summary>La boîte de la forme <paramref name="shape"/> telle que <see cref="StallShapes.Draw"/> la dessine.</summary>
        public static StallBox Box(StallShape shape, int variant = 0)
        {
            var m = new StallMesh();
            StallShapes.Draw(m, shape, variant);
            return StallBox.Of(m);
        }
    }

    /// <summary>Boîte droite d'un maillage (m).</summary>
    public readonly struct StallBox
    {
        public StallBox(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
        {
            MinX = minX;
            MinY = minY;
            MinZ = minZ;
            MaxX = maxX;
            MaxY = maxY;
            MaxZ = maxZ;
        }

        public double MinX { get; }
        public double MinY { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxY { get; }
        public double MaxZ { get; }
        public double Width => MaxX - MinX;
        public double Height => MaxY - MinY;
        public double Depth => MaxZ - MinZ;

        public static StallBox Of(StallMesh m)
        {
            if (m is null) throw new ArgumentNullException(nameof(m));
            if (m.Points.Count == 0) return default;
            double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
            foreach (P p in m.Points)
            {
                x0 = Math.Min(x0, p.X);
                y0 = Math.Min(y0, p.Y);
                z0 = Math.Min(z0, p.Z);
                x1 = Math.Max(x1, p.X);
                y1 = Math.Max(y1, p.Y);
                z1 = Math.Max(z1, p.Z);
            }
            return new StallBox(x0, y0, z0, x1, y1, z1);
        }
    }
}
