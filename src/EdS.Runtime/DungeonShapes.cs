using System;
using System.Collections.Generic;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : ce qui bouge dans un objet des dessous (l'affichage anime la pièce autour de son pivot).</summary>
    public enum DungeonMotion
    {
        None = 0,

        /// <summary>Le bras d'un levier : bascule quand on le tire.</summary>
        Lever,

        /// <summary>Les pointes d'une dalle : affleurent tant que le piège est armé, rentrent désarmé.</summary>
        Spikes,

        /// <summary>Les lames autour de leur axe : tournent tant que le piège est armé.</summary>
        Blades,

        /// <summary>La roue dentée d'un mécanisme : avance d'un cran de temps en temps.</summary>
        Cog,

        /// <summary>Un éclat qui flotte et tourne lentement (sceau, pierre de l'Héroïque).</summary>
        Float,

        /// <summary>Une dalle qui s'enfonce sous le pied (plaque d'énigme allumée).</summary>
        Sink,
    }

    /// <summary>V3.28.1 : une pièce d'un objet des dessous : son maillage, sa place et ce qui la fait bouger ou luire.</summary>
    public sealed class DungeonPiece
    {
        public DungeonPiece(string name, StallMesh mesh, bool glow = false, DungeonMotion motion = DungeonMotion.None, double x = 0, double y = 0, double z = 0)
        {
            Name = name;
            Mesh = mesh;
            Glow = glow;
            Motion = motion;
            X = x;
            Y = y;
            Z = z;
        }

        public string Name { get; }
        public StallMesh Mesh { get; }

        /// <summary>La pièce luit à la couleur de l'état (rune, éclat) ; sinon, matière ordinaire.</summary>
        public bool Glow { get; }

        public DungeonMotion Motion { get; }

        /// <summary>Pivot de la pièce, dans le repère de l'objet (m).</summary>
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
    }

    /// <summary>
    /// V3.28.1 (« les donjons », accord de Damien du 29 décembre 2026) : les objets des dessous dessinés par le code, à la place des cubes et des cylindres unis :
    /// leviers, pièges, mécanismes, sceau de l'Érance, pierre de l'Héroïque, éléments d'énigme, trésors. Mêmes places, mêmes tailles utiles et mêmes états que
    /// <see cref="DungeonLooks"/> et <see cref="ExplorationLooks"/> : affichage seulement. Pierre taillée aux arêtes abattues, ferrures, bois : la matière est
    /// l'image commune des étals (<see cref="StallAtlas"/>), le grain vient du shader. Repère de Unity, objet posé sur y = 0.
    /// </summary>
    public static class DungeonShapes
    {
        private static readonly P Up = new P(0, 1, 0);

        /// <summary>Runes gravées : traits dans un carré de côté 2, centré.</summary>
        private static readonly double[][][] Runes =
        {
            new[] { new[] { 0, -1, 0, 1.0 }, new[] { 0, 1, 0.6, 0.45 }, new[] { 0, 0.35, 0.6, -0.2 } },
            new[] { new[] { -0.5, -1, -0.5, 1.0 }, new[] { 0.5, -1, 0.5, 1.0 }, new[] { -0.5, 0.45, 0.5, -0.25 } },
            new[] { new[] { 0, -1, 0, 1.0 }, new[] { -0.6, 0.35, 0, 1 }, new[] { 0.6, 0.35, 0, 1 } },
            new[] { new[] { 0, -1, 0.55, 0 }, new[] { 0.55, 0, 0, 1 }, new[] { 0, 1, -0.55, 0 }, new[] { -0.55, 0, 0, -1.0 } },
            new[] { new[] { -0.5, -1, -0.5, 1.0 }, new[] { -0.5, 1, 0.5, 0.4 }, new[] { 0.5, 0.4, -0.5, 0 }, new[] { -0.5, 0, 0.5, -1.0 } },
            new[] { new[] { -0.6, 1, 0.6, -1.0 }, new[] { 0.6, 1, -0.6, -1.0 } },
            new[] { new[] { 0, -1, 0, 1.0 }, new[] { -0.55, 0.2, 0.55, -0.35 } },
            new[] { new[] { -0.45, 1, 0.45, 0.35 }, new[] { 0.45, 0.35, -0.45, -0.35 }, new[] { -0.45, -0.35, 0.45, -1.0 } },
        };

        /// <summary>Nombre de runes différentes.</summary>
        public static int RuneCount => Runes.Length;

        // --- Marques des donjons -----------------------------------------------------------------------------------------------------------------

        /// <summary>Les pièces de la marque <paramref name="m"/> (vide : mécanisme d'un piège pas encore remarqué).</summary>
        public static IReadOnlyList<DungeonPiece> Mark(DungeonMark m) => Mark(m.Kind, m.Look, m.Armed, m.Noticed, m.Radius);

        public static IReadOnlyList<DungeonPiece> Mark(DungeonMarkKind kind, string look, bool armed, bool noticed, double radius)
        {
            (double l, double w, double h) = DungeonLooks.Size(kind, look);
            return kind switch
            {
                DungeonMarkKind.Seal => Seal(l, h, armed),
                DungeonMarkKind.HeroicStone => Heroic(l, w, h, armed),
                DungeonMarkKind.Lever => Lever(h),
                DungeonMarkKind.Mechanism => noticed ? Mechanism(l, w, h) : Array.Empty<DungeonPiece>(),
                _ => !noticed && armed ? Hint(look, l, w) : Trap(look, l, w, h, armed, radius),
            };
        }

        /// <summary>Le levier : dé de pierre taillée, plaque de fer clouée, chape ; le bras de bois ferré bascule autour de son axe.</summary>
        private static IReadOnlyList<DungeonPiece> Lever(double h)
        {
            const double axle = 0.24;
            var m = new StallMesh();
            m.Beveled("pierre_sombre", 0, 0, 0, 0.5, 0.05, 0.5, 0.015);
            m.Beveled("pierre", 0, 0.05, 0, 0.44, 0.13, 0.44, 0.03, 0.93);
            m.Beveled("fer", 0, 0.18, 0, 0.32, 0.014, 0.34, 0.006);
            m.Box("noir", 0, 0.195, 0, 0.075, 0.004, 0.27);   // la fente où passe le bras
            for (int i = 0; i < 4; i++) m.Ball("fer_clair", (i % 2 * 2 - 1) * 0.13, 0.194, (i / 2 * 2 - 1) * 0.14, 0.014, 0.01, 0.014, 6);
            foreach (int s in new[] { -1, 1 })
            {
                m.Push(s * 0.056, 0.19, 0, 90);
                m.Plate("fer", 0.014, (-0.055, 0), (0.055, 0), (0.04, 0.07), (0.018, 0.092), (-0.018, 0.092), (-0.04, 0.07));
                m.Pop();
            }
            m.Stick("fer_clair", new P(-0.08, axle, 0), new P(0.08, axle, 0), 0.013, -1, 8);
            var arm = new StallMesh();
            double top = h - axle;
            arm.Lathe("fer", 8, true, (0, -0.045), (0.027, -0.045), (0.032, 0.0), (0.03, 0.11), (0, 0.11));
            arm.Stick("poutre", new P(0, 0.08, 0), new P(0, top - 0.2, 0), 0.024, 0.02, 8);
            arm.Lathe("laiton", 8, true, (0.021, top - 0.235), (0.027, top - 0.235), (0.027, top - 0.215), (0.021, top - 0.215));
            for (int i = 0; i < 6; i++) arm.Ring("cuir", 0, top - 0.2 + i * 0.026, 0, 0.018, 0.014, 8, 5);
            arm.Lathe("laiton", 10, false, (0, top - 0.05), (0.02, top - 0.05), (0.034, top - 0.028), (0.03, top - 0.008), (0, top));
            return new[] { new DungeonPiece("socle", m), new DungeonPiece("bras", arm, false, DungeonMotion.Lever, 0, axle, 0) };
        }

        /// <summary>Le mécanisme d'un piège : boîtier de bois ferré, roue dentée de laiton sur le devant, tringle qui file au sol.</summary>
        private static IReadOnlyList<DungeonPiece> Mechanism(double l, double w, double h)
        {
            var m = new StallMesh();
            m.Beveled("pierre_sombre", 0, 0, 0, l, 0.04, w, 0.012);
            m.Beveled("bois_sombre", 0, 0.04, 0, l * 0.82, h - 0.07, w * 0.7, 0.012);
            m.Beveled("fer", 0, h - 0.045, 0, l * 0.88, 0.045, w * 0.76, 0.012);
            foreach (int s in new[] { -1, 1 })
            {
                m.Beveled("fer", s * l * 0.36, 0.035, 0, 0.034, h - 0.06, w * 0.74, 0.006);
                for (int i = 0; i < 3; i++) m.Ball("fer_clair", s * l * 0.36, 0.09 + i * (h - 0.16) / 2, w * 0.37, 0.009, 0.009, 0.007, 5);
                m.Stick("fer", new P(s * 0.12, 0.03, w * 0.35), new P(s * 0.17, 0.012, w * 0.5), 0.008, -1, 5);
            }
            var cog = new StallMesh();
            Cog(cog, "laiton", 0.105, 0.024, 10);
            return new[] { new DungeonPiece("boitier", m), new DungeonPiece("roue", cog, false, DungeonMotion.Cog, 0, h * 0.5, w * 0.35 + 0.02) };
        }

        /// <summary>Roue dentée debout, face à +z.</summary>
        private static void Cog(StallMesh m, string cell, double r, double thick, int teeth)
        {
            m.Push(0, 0, 0, 0, 90);
            m.Lathe(cell, 20, true, (0, -thick / 2), (r * 0.82, -thick / 2), (r * 0.82, thick / 2), (r * 0.66, thick / 2), (r * 0.62, thick * 0.2), (r * 0.26, thick * 0.2), (r * 0.24, thick * 0.8), (0, thick * 0.8));
            for (int i = 0; i < teeth; i++)
            {
                m.Push(0, 0, 0, i * 360.0 / teeth);
                m.Beveled(cell, 0, -thick / 2, r * 0.88, r * 0.24, thick, r * 0.26, 0.004, 0.85);
                m.Pop();
            }
            for (int i = 0; i < 4; i++)
            {
                m.Push(0, 0, 0, 45 + i * 90);
                m.Lathe("noir", 7, true, (0, thick * 0.21), (r * 0.09, thick * 0.21), (0, thick * 0.22));
                m.Pop();
            }
            m.Pop();
        }

        /// <summary>Dalle ronde du sceau : deux marches de pierre taillée, anneau de runes, six bornes gravées ; éveillé, un éclat flotte au centre.</summary>
        private static IReadOnlyList<DungeonPiece> Seal(double l, double h, bool armed)
        {
            double r = l / 2;
            var m = new StallMesh();
            var glow = new StallMesh();
            Disc(m, "pierre_sombre", r, 0, 0.07, 0.025, 24, 0.06);
            Disc(m, "pierre", r * 0.78, 0.07, h * 0.5, 0.025, 24, 0.05);
            double top = 0.07 + h * 0.5;
            Band(m, "pierre_sombre", r * 0.72, r * 0.5, top + 0.003, 32);
            Band(glow, "eclat", r * 0.735, r * 0.722, top + 0.005, 40);
            Band(glow, "eclat", r * 0.495, r * 0.482, top + 0.005, 40);
            for (int i = 0; i < 12; i++)
            {
                m.Push(0, 0, 0, i * 30);
                glow.Push(0, 0, 0, i * 30);
                Rune(glow, i, 0, top + 0.006, r * 0.61, 0.075, 0.012);
                glow.Pop();
                m.Pop();
            }
            // Au centre, l'éclipse de l'Érance : un croissant et son éclat.
            Band(glow, "eclat", r * 0.27, r * 0.22, top + 0.006, 28);
            for (int i = 0; i < 4; i++)
            {
                glow.Push(0, 0, 0, i * 90);
                Stroke(glow, 0, r * 0.29, 0, r * 0.44, 0.014, top + 0.006);
                glow.Pop();
            }
            m.Lathe("pierre_sombre", 20, true, (0, top + 0.002), (r * 0.2, top + 0.002), (r * 0.16, top - 0.03 + 0.05), (0, top + 0.02));
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 3, x = Math.Cos(a) * r * 1.1, z = Math.Sin(a) * r * 1.1, yaw = 90 - a * 180 / Math.PI;
                m.Push(x, 0, z, yaw);
                glow.Push(x, 0, z, yaw);
                double tall = 0.62 + 0.1 * StallMesh.Hash(i * 3.3);
                m.Beveled("pierre_sombre", 0, 0, 0, 0.32, 0.08, 0.3, 0.02);
                m.Beveled("pierre", 0, 0.08, 0, 0.24, tall, 0.2, 0.03, 0.78);
                FaceRune(glow, i + 2, 0, 0.08 + tall * 0.6, -0.093, 0.1, 0.012);
                glow.Pop();
                m.Pop();
            }
            var pieces = new List<DungeonPiece> { new DungeonPiece("dalle", m), new DungeonPiece("runes", glow, true) };
            if (armed) pieces.Add(new DungeonPiece("eclat", Shard(0.13, 0.36), true, DungeonMotion.Float, 0, 1.05, 0));
            return pieces;
        }

        /// <summary>La pierre de l'Héroïque : stèle dressée au front taillé, cadre et runes gravés du côté −z ; vivante, un éclat la surmonte.</summary>
        private static IReadOnlyList<DungeonPiece> Heroic(double l, double w, double h, bool armed)
        {
            var m = new StallMesh();
            var glow = new StallMesh();
            m.Beveled("pierre_sombre", 0, 0, 0, l * 1.3, 0.07, w * 1.6, 0.02);
            m.Beveled("pierre", 0, 0.07, 0, l * 1.14, 0.06, w * 1.3, 0.02);
            m.Beveled("pierre", 0, 0.13, 0, l * 0.98, h * 0.8, w * 0.8, 0.04, 0.9);
            // Fronton en pointe, trois pans.
            double y = 0.13 + h * 0.8, hx = l * 0.98 * 0.45 - 0.04, hz = w * 0.8 * 0.45 - 0.04, peak = h + 0.1;
            P o = new P(0, y, 0), a = new P(-hx, y, -hz), b = new P(hx, y, -hz), c = new P(hx, y, hz), d = new P(-hx, y, hz), t0 = new P(0, peak, -hz * 0.75), t1 = new P(0, peak, hz * 0.75);
            m.Facet("pierre", o, a, b, t0);
            m.Facet("pierre", o, d, t1, c);
            m.Facet("pierre", o, a, t0, t1, d);
            m.Facet("pierre", o, b, c, t1, t0);
            double front = w * 0.8 / 2;
            for (int i = 0; i < 4; i++) FaceRune(glow, i + 3, 0, 0.3 + i * h * 0.17, -(front - 0.0026 * i * 2) - 0.004, 0.085, 0.014);
            foreach (int s in new[] { -1, 1 }) FaceStroke(glow, s * l * 0.3, 0.22, s * l * 0.28, 0.13 + h * 0.72, 0.011, -front - 0.001);
            foreach (int s in new[] { -1, 1 })
            {
                m.Beveled("fer", s * l * 0.5, 0.13, 0, 0.05, 0.16, w * 0.5, 0.01, 0.9);
                m.Ball("fer_clair", s * (l * 0.5 + 0.024), 0.22, 0, 0.012, 0.02, 0.02, 6);
            }
            var pieces = new List<DungeonPiece> { new DungeonPiece("stele", m), new DungeonPiece("runes", glow, true) };
            if (armed) pieces.Add(new DungeonPiece("eclat", Shard(0.09, 0.24), true, DungeonMotion.Float, 0, h + 0.35, 0));
            return pieces;
        }

        // --- Pièges ------------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Pas encore remarqué : un détail de la taille d'avant (un tiers de la dalle), ton sur ton : il se voit si l'on regarde où l'on marche.
        /// </summary>
        private static IReadOnlyList<DungeonPiece> Hint(string look, double l, double w)
        {
            var m = new StallMesh();
            double s = l * 0.35, d = w * 0.35;
            switch (look)
            {
                case "pointes":   // une dalle descellée, percée, tachée
                    m.Push(0, 0, 0, 4, 0.8);
                    m.Beveled("pierre_sombre", 0, 0, 0, s, 0.018, d, 0.006);
                    for (int i = 0; i < 4; i++) Hole(m, (i % 2 - 0.5) * s * 0.5, 0.02, (i / 2 - 0.5) * d * 0.5, 0.028);
                    m.Pop();
                    break;
                case "flechettes":   // deux chevilles et une fléchette perdue
                    m.Stick("bois_sombre", new P(-0.09, 0, 0), new P(-0.09, 0.05, 0), 0.008);
                    m.Stick("bois_sombre", new P(0.09, 0, 0), new P(0.09, 0.05, 0), 0.008);
                    Dart(m, 0.02, 0.012, 0.05, 63);
                    break;
                case "pierres":   // gravats tombés de la voûte
                    for (int i = 0; i < 7; i++)
                    {
                        double a = i * 2.4, r = s * 0.5 * Math.Sqrt((i + 0.5) / 7), k = 0.018 + 0.03 * StallMesh.Hash(i * 5.1);
                        m.Rock(i % 3 == 0 ? "pierre_sombre" : "pierre", r * Math.Cos(a), k * 0.5, r * Math.Sin(a), k, k * 0.8, k, i + 2, 0.25, 6, 0);
                    }
                    break;
                case "gaz":   // une grille basse, verdie
                    Disc(m, "pierre_sombre", s * 0.55, 0, 0.014, 0.005, 12, 0.02);
                    for (int i = 0; i < 3; i++) m.Box("noir", 0, 0.016, (i - 1) * s * 0.26, s * 0.62, 0.003, 0.018);
                    Band(m, "sauge", s * 0.72, s * 0.52, 0.004, 14);
                    break;
                case "lames":   // la pierre rayée en arc
                    for (int i = 0; i < 3; i++) Arc(m, "suie", 0.16 + i * 0.045, 0.004, -40 + i * 13, 55 + i * 9, 0.004, 0.0035);
                    break;
                case "maree":   // laisse de mer : coquilles et algue
                    for (int i = 0; i < 4; i++) Shell(m, Math.Cos(i * 1.9) * s * 0.5, Math.Sin(i * 1.9) * s * 0.5, 0.05, i * 77);
                    Weed(m, 0.04, -0.02, 0.24, 3);
                    break;
                default:
                    m.Beveled("pierre_sombre", 0, 0, 0, s, 0.018, d, 0.006);
                    break;
            }
            return new[] { new DungeonPiece("detail", m) };
        }

        private static IReadOnlyList<DungeonPiece> Trap(string look, double l, double w, double h, bool armed, double radius)
        {
            var m = new StallMesh();
            var pieces = new List<DungeonPiece> { new DungeonPiece("piege", m) };
            switch (look)
            {
                case "pointes":
                {
                    // Quatre pierres jointes dans un cadre de fer, neuf trous cerclés d'où sortent les pointes.
                    m.Beveled("fer", 0, 0, 0, l, h * 0.55, w, 0.012);
                    for (int i = 0; i < 9; i++)
                    {
                        double x = (i % 3 - 1) * l * 0.31, z = (i / 3 - 1) * w * 0.31;
                        m.Beveled(i % 2 == 0 ? "pierre" : "pierre_sombre", x, h * 0.4, z, l * 0.3, h * 0.6, w * 0.3, 0.018);
                        Hole(m, x, h + 0.001, z, 0.062);
                    }
                    pieces.Add(new DungeonPiece("pointes", Spikes(l, w), false, DungeonMotion.Spikes, 0, armed ? h - 0.17 : h - 0.26, 0));
                    break;
                }
                case "flechettes":
                {
                    // Une borne de pierre à trois gueules ; le fil tendu entre deux chevilles.
                    m.Beveled("pierre_sombre", 0, 0, 0, l * 1.16, 0.09, w * 2.2, 0.02);
                    m.Beveled("pierre", 0, 0.09, 0, l * 0.96, 0.92, w * 1.6, 0.025, 0.92);
                    m.Beveled("pierre", 0, 0.96, 0, l, 0.29, w * 1.8, 0.03);
                    m.Beveled("pierre_sombre", 0, 1.25, 0, l * 0.86, 0.06, w * 1.3, 0.02, 0.8);
                    foreach (int s in new[] { -1, 1 })
                        for (int i = 0; i < 3; i++)
                        {
                            m.Push((i - 1) * 0.145, 1.1, s * (w * 0.9 + 0.001), s > 0 ? 0 : 180, 90);
                            m.Lathe("fer", 10, true, (0.042, 0), (0.046, 0.012), (0.03, 0.012), (0.028, 0.002));
                            m.Lathe("noir", 10, true, (0, 0.002), (0.029, 0.002), (0, 0.003));
                            if (armed) m.Lathe("fer_clair", 5, true, (0.008, 0.003), (0.008, 0.018), (0, 0.035));
                            m.Pop();
                        }
                    if (armed)
                    {
                        m.Stick("corde", new P(-1.2, 0.08, 0.02), new P(1.2, 0.08, 0.02), 0.006, -1, 5);
                        foreach (int s in new[] { -1, 1 })
                        {
                            m.Stick("bois_clair", new P(s * 1.2, 0, 0.02), new P(s * 1.2, 0.13, 0.02), 0.016, 0.02, 6);
                            m.Ring("corde", s * 1.2, 0.08, 0.02, 0.018, 0.007, 8, 4);
                        }
                    }
                    else Dart(m, 0.3, 0.012, 0.3, 40);
                    break;
                }
                case "pierres":
                {
                    // Le tas de blocs tombés ; armé, le sol est fendu en étoile sous la voûte qui s'effrite.
                    for (int i = 0; i < 11; i++)
                    {
                        double a = i * 2.39996, r = l * 0.5 * Math.Sqrt((i + 0.3) / 11), k = 0.11 + 0.15 * StallMesh.Hash(i * 7.7) * (1 - r / l);
                        double y = k * 0.55 + Math.Max(0, h * 0.42 * (1 - 2.2 * r / l));
                        m.Rock(i % 3 == 1 ? "pierre_sombre" : "pierre", r * Math.Cos(a), y, r * Math.Sin(a), k * 1.1, k * 0.85, k, i + 1, 0.2, 7, 0);
                    }
                    if (armed)
                        for (int i = 0; i < 7; i++) Crack(m, i * 51.4 + 9, l * 0.35, Math.Max(l * 0.8, radius * 0.85), i);
                    break;
                }
                case "gaz":
                {
                    Disc(m, "pierre_sombre", l * 0.5, 0, h * 0.45, 0.02, 16, 0.03);
                    Disc(m, "pierre", l * 0.42, h * 0.45, h * 0.5, 0.02, 16, 0.02);
                    m.Lathe("noir", 16, true, (0, h * 0.955), (l * 0.31, h * 0.955), (0, h * 0.956));
                    m.Ring("fer", 0, h * 0.97, 0, l * 0.32, 0.022, 20, 6);
                    for (int i = 0; i < 4; i++)
                    {
                        double x = (i - 1.5) * l * 0.155, half = Math.Sqrt(Math.Max(0, l * l * 0.1 - x * x));
                        m.Stick("fer", new P(x, h, -half), new P(x, h, half), 0.013, -1, 6);
                    }
                    m.Stick("fer", new P(-l * 0.31, h + 0.008, 0), new P(l * 0.31, h + 0.008, 0), 0.013, -1, 6);
                    if (armed) Band(m, "sauge", l * 0.66, l * 0.5, 0.004, 20);
                    break;
                }
                case "lames":
                {
                    m.Beveled("pierre_sombre", 0, 0, 0, 0.46, 0.08, 0.46, 0.03);
                    m.Lathe("pierre", 8, true, (0.17, 0.08), (0.14, 0.2), (0.12, 0.22), (0, 0.22));
                    m.Lathe("fer", 10, true, (0.06, 0.22), (0.05, 0.26), (0.045, 0.98), (0.06, 1.0), (0.05, 1.05), (0, 1.09));
                    var blades = new StallMesh();
                    blades.Lathe("fer", 12, true, (0.05, -0.05), (0.085, -0.05), (0.085, 0.05), (0.05, 0.05));
                    for (int i = 0; i < 3; i++)
                    {
                        blades.Push(0, (i - 1) * 0.022, 0, i * 120);
                        Blade(blades, l * 0.5);
                        blades.Pop();
                    }
                    pieces.Add(new DungeonPiece("lames", blades, false, DungeonMotion.Blades, 0, 0.9, 0));
                    break;
                }
                case "maree":
                {
                    // La laisse de mer, tout autour : algues, coquilles, bois flotté, sable mouillé.
                    double r = Math.Max(0.6, radius);
                    int n = Math.Min(34, 10 + (int)(r * 6));
                    for (int i = 0; i < n; i++)
                    {
                        double a = i * 2 * Math.PI / n + 0.2 * StallMesh.Hash(i), k = r * (0.93 + 0.09 * StallMesh.Hash(i * 3.1)), x = k * Math.Cos(a), z = k * Math.Sin(a);
                        if (i % 3 == 0) Weed(m, x, z, 0.22 + 0.16 * StallMesh.Hash(i * 1.7), i);
                        else if (i % 7 == 1) m.Rod("bois_clair", 3, 5, t => new P(x + (t - 0.5) * 0.34, 0.02 + 0.012 * Math.Sin(t * 5), z + (t - 0.5) * 0.1), t => (0.017 - 0.008 * t, 0.015), Up);
                        else Shell(m, x, z, 0.035 + 0.025 * StallMesh.Hash(i * 2.3), i * 71);
                    }
                    break;
                }
                default:
                    m.Beveled("pierre", 0, 0, 0, l, h, w, 0.03);
                    break;
            }
            return pieces;
        }

        private static StallMesh Spikes(double l, double w)
        {
            var m = new StallMesh();
            for (int i = 0; i < 9; i++)
            {
                m.Push((i % 3 - 1) * l * 0.31, 0, (i / 3 - 1) * w * 0.31, i * 31);
                m.Lathe("fer_clair", 6, true, (0.03, -0.2), (0.031, 0.02), (0.026, 0.07), (0, 0.24));
                m.Pop();
            }
            return m;
        }

        /// <summary>Une lame courbe, tranchant clair, à plat le long de +x.</summary>
        private static void Blade(StallMesh m, double reach)
        {
            const int n = 7;
            P At(double t, double side, double y) => new P(0.07 + (reach - 0.07) * t, y, -0.10 * Math.Sin(t * 2.2) + side * (0.075 * (1 - 0.75 * t * t) + 0.012));
            P inside = At(0.5, 0, 0);
            for (int i = 0; i < n; i++)
            {
                double a = i / (double)n, b = (i + 1) / (double)n;
                foreach (int s in new[] { -1, 1 })
                {
                    m.Facet("fer", inside + new P(0, -s, 0), At(a, 1, s * 0.004), At(b, 1, s * 0.004), At(b, -0.3, s * 0.009), At(a, -0.3, s * 0.009));
                    m.Facet("fer_clair", inside + new P(0, -s, 0), At(a, -0.3, s * 0.009), At(b, -0.3, s * 0.009), At(b, -1, 0), At(a, -1, 0));
                }
            }
        }

        private static void Hole(StallMesh m, double x, double y, double z, double r)
        {
            m.Push(x, y, z);
            m.Lathe("noir", 8, true, (0, 0.0005), (r * 0.72, 0.0005), (0, 0.001));
            m.Lathe("fer", 8, true, (r * 0.7, 0), (r * 0.78, 0.006), (r, 0.006), (r * 1.05, 0));
            m.Pop();
        }

        private static void Dart(StallMesh m, double x, double y, double z, double yaw)
        {
            m.Push(x, y, z, yaw);
            m.Stick("bois_clair", new P(0, 0, -0.07), new P(0, 0, 0.05), 0.005, -1, 5);
            m.Stick("fer_clair", new P(0, 0, 0.05), new P(0, 0, 0.095), 0.007, 0.001, 5);
            for (int i = 0; i < 3; i++)
            {
                m.Push(0, 0, -0.055, 0, 0, i * 120);
                m.Plate("lin", 0.002, (0, 0), (0.018, 0.002), (0.018, 0.004), (0, 0.006));
                m.Pop();
            }
            m.Pop();
        }

        /// <summary>Fente du sol : une ligne brisée sombre qui s'amincit.</summary>
        private static void Crack(StallMesh m, double degrees, double from, double to, int seed)
        {
            double a = degrees * Math.PI / 180, x = Math.Sin(a), z = Math.Cos(a);
            const int n = 5;
            P At(int i)
            {
                double t = i / (double)n, r = from + (to - from) * t, side = i == 0 ? 0 : 0.11 * (2 * StallMesh.Hash(seed * 9.1 + i * 3.3) - 1);
                return new P(x * r + z * side, 0.004, z * r - x * side);
            }
            for (int i = 0; i < n; i++)
            {
                P p = At(i), q = At(i + 1);
                Stroke(m, p.X, p.Z, q.X, q.Z, 0.024 * (1 - i / (double)n) + 0.005, 0.004, "noir", 0.024 * (1 - (i + 1) / (double)n) + 0.004);
            }
        }

        // --- Énigmes et trésors (ExplorationLooks) ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Les pièces d'un élément d'énigme (<paramref name="look"/> : « leviers », « plaques », « pierres », « cloches », « braseros », sinon stèle à signe),
        /// allumé si <paramref name="on"/> ; <paramref name="rune"/> choisit son signe. Null : une allure inconnue (l'ancienne forme reste).
        /// </summary>
        public static IReadOnlyList<DungeonPiece> Puzzle(string look, bool on, int rune)
        {
            (double l, double w, double h) = ExplorationLooks.Size(ExplorationMarkKind.PuzzleElement, look);
            var m = new StallMesh();
            var glow = new StallMesh();
            switch (look)
            {
                case "leviers": return Lever(h + 0.24);
                case "plaques":
                {
                    // Un cadre au ras du sol ; la dalle gravée s'enfonce dedans quand elle est allumée.
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Beveled("pierre_sombre", s * (l / 2 - 0.05), 0, 0, 0.1, h * 0.55, w, 0.014);
                        m.Beveled("pierre_sombre", 0, 0, s * (w / 2 - 0.05), l - 0.2, h * 0.55, 0.1, 0.014);
                        foreach (int t in new[] { -1, 1 }) m.Ball("fer_clair", s * (l / 2 - 0.05), h * 0.55, t * (w / 2 - 0.05), 0.022, 0.012, 0.022, 7);
                    }
                    m.Box("noir", 0, 0.004, 0, l - 0.2, 0.004, w - 0.2);
                    var slab = new StallMesh();
                    double a = l - 0.24;
                    slab.Beveled("pierre", 0, 0.006, 0, a, h - 0.006, w - 0.24, 0.022);
                    Square(slab, "pierre_sombre", a * 0.41, a * 0.385, h + 0.002);
                    Square(glow, "eclat", a * 0.36, a * 0.345, h + 0.003);
                    Rune(glow, rune, 0, h + 0.003, 0, a * 0.2, 0.03);
                    return new[]
                    {
                        new DungeonPiece("cadre", m), new DungeonPiece("dalle", slab, false, DungeonMotion.Sink), new DungeonPiece("rune", glow, true, DungeonMotion.Sink),
                    };
                }
                case "pierres":
                    Disc(m, "pierre_sombre", l * 0.56, 0, 0.06, 0.02, 16, 0.02);
                    Disc(m, "pierre", l * 0.46, 0.06, h * 0.82, 0.035, 14, 0.04);
                    Disc(m, "pierre", l * 0.5, 0.06 + h * 0.82, h * 0.18 - 0.06, 0.03, 14, 0.01);
                    m.Beveled("pierre_sombre", 0, h * 0.42, l * 0.44, l * 0.6, h * 0.44, 0.08, 0.02);
                    // La couronne : bandeau et trois pointes, du côté qui regarde.
                    FaceStroke(glow, -l * 0.18, h * 0.55, l * 0.18, h * 0.55, 0.035, l * 0.44 + 0.043);
                    for (int i = 0; i < 3; i++)
                    {
                        FaceStroke(glow, (i - 1) * l * 0.15 - 0.045, h * 0.59, (i - 1) * l * 0.15, h * 0.76, 0.022, l * 0.44 + 0.043);
                        FaceStroke(glow, (i - 1) * l * 0.15, h * 0.76, (i - 1) * l * 0.15 + 0.045, h * 0.59, 0.022, l * 0.44 + 0.043);
                    }
                    return new[] { new DungeonPiece("pierre", m), new DungeonPiece("couronne", glow, true) };
                case "cloches":
                    m.Beveled("pierre_sombre", 0, 0, 0, 0.42, 0.1, 0.42, 0.03);
                    m.Beveled("poutre", 0, 0.1, 0, 0.12, h - 0.1, 0.12, 0.018);
                    m.Beveled("bois_sombre", 0, h - 0.12, l * 0.28, 0.1, 0.1, l * 0.9, 0.015);
                    m.Stick("bois_sombre", new P(0, h - 0.42, 0.05), new P(0, h - 0.1, 0.32), 0.035, -1, 6);
                    m.Stick("fer", new P(0, h - 0.12, l * 0.55), new P(0, h - 0.24, l * 0.55), 0.012, -1, 6);
                    m.Push(0, h - 0.24, l * 0.55);
                    Bell(m, on ? "or" : "cuivre", l * 0.4, l * 0.72);
                    m.Pop();
                    return new[] { new DungeonPiece("cloche", m) };
                case "braseros":
                    Brazier(m, l * 0.5, h, on);
                    return new[] { new DungeonPiece("brasero", m) };
                case "phrase":
                case "symboles":
                    m.Beveled("pierre_sombre", 0, 0, 0, l * 1.12, 0.09, w * 1.3, 0.025);
                    m.Beveled("pierre", 0, 0.09, 0, l * 0.98, h - 0.09, w * 0.9, 0.035, 0.94);
                    FaceSquare(glow, 0, h * 0.62, w * 0.44, l * 0.31, 0.012);
                    FaceRune(glow, rune, 0, h * 0.62, w * 0.44 + 0.001, l * 0.19, 0.024, 1);
                    return new[] { new DungeonPiece("stele", m), new DungeonPiece("signe", glow, true) };
                default: return Array.Empty<DungeonPiece>();
            }
        }

        /// <summary>Un trésor (coffre, reliquaire, urne, sac, bourse, cache), fermé ou ouvert.</summary>
        public static IReadOnlyList<DungeonPiece> Treasure(string look, bool open)
        {
            (double l, double w, double h) = ExplorationLooks.Size(ExplorationMarkKind.Treasure, look);
            var m = new StallMesh();
            switch (look)
            {
                case "urne":
                    m.Lathe("terre_cuite", 16, false, (0, 0), (l * 0.27, 0), (l * 0.3, 0.02), (l * 0.44, h * 0.38), (l * 0.42, h * 0.58), (l * 0.24, h * 0.82), (l * 0.21, h * 0.9), (l * 0.27, h * 0.97),
                        (l * 0.25, h * 0.985), (l * 0.18, h * 0.93), (0, h * 0.9));
                    m.Ring("pierre_sombre", 0, h * 0.62, 0, l * 0.405, 0.012, 16, 5);
                    m.Ring("pierre_sombre", 0, h * 0.34, 0, l * 0.43, 0.01, 16, 5);
                    if (open) m.Lathe("noir", 12, true, (0, h * 0.94), (l * 0.19, h * 0.94), (0, h * 0.941));
                    else
                    {
                        m.Lathe("liege", 12, false, (l * 0.2, h * 0.92), (l * 0.21, h), (l * 0.15, h * 1.03), (0, h * 1.04));
                        m.Ring("corde", 0, h * 0.905, 0, l * 0.225, 0.013, 14, 5);
                    }
                    break;
                case "sac":
                case "bourse":
                {
                    double k = open ? 0.55 : 1, r = l * 0.5;
                    m.Lathe(look == "sac" ? "lin" : "cuir", 12, false, (0, 0), (r * 0.82, 0), (r, h * 0.2 * k), (r * 0.9, h * 0.52 * k), (r * 0.42, h * 0.78 * k), (r * 0.56, h * k), (r * 0.4, h * 0.98 * k),
                        (r * 0.25, h * 0.8 * k), (0, h * 0.78 * k));
                    m.Ring("corde", 0, h * 0.77 * k, 0, r * 0.46, 0.014, 12, 5);
                    if (!open) m.Stick("corde", new P(r * 0.44, h * 0.76, 0), new P(r * 0.75, h * 0.42, r * 0.2), 0.011, 0.009, 5);
                    break;
                }
                case "cache":
                    m.Push(open ? l * 0.56 : 0, open ? 0.02 : 0, 0, open ? 11 : 3, 0, open ? 9 : 0);
                    m.Beveled("pierre", 0, 0, 0, l, 0.11, w, 0.03);
                    Square(m, "pierre_sombre", l * 0.38, l * 0.355, 0.113);
                    m.Ring("fer", 0, 0.125, 0, 0.075, 0.012, 14, 6);
                    m.Pop();
                    if (open)
                    {
                        m.Box("noir", 0, 0.006, 0, l * 0.82, 0.006, w * 0.82);
                        foreach (int s in new[] { -1, 1 })
                        {
                            m.Beveled("pierre_sombre", s * l * 0.44, 0, 0, l * 0.08, 0.03, w * 0.96, 0.01);
                            m.Beveled("pierre_sombre", 0, 0, s * w * 0.44, l * 0.8, 0.03, w * 0.08, 0.01);
                        }
                    }
                    break;
                default:
                    Chest(m, l, w, h, open, look == "reliquaire");
                    break;
            }
            return new[] { new DungeonPiece("tresor", m) };
        }

        /// <summary>Coffre à couvercle bombé : planches, cornières et pentures de fer, serrure ; reliquaire : pierre claire et or.</summary>
        private static void Chest(StallMesh m, double l, double w, double h, bool open, bool holy)
        {
            string wood = holy ? "bois_clair" : "planches", iron = holy ? "or" : "fer", dark = holy ? "laiton" : "fer";
            double box = h * 0.6, r = w / 2;
            m.Beveled(dark, 0, 0, 0, l * 0.98, 0.05, w * 0.98, 0.012);
            m.Beveled(wood, 0, 0.03, 0, l * 0.95, box - 0.03, w * 0.95, 0.012);
            foreach (int s in new[] { -1, 1 })
                foreach (int t in new[] { -1, 1 })
                    m.Beveled(iron, s * (l * 0.475 - 0.02), 0.03, t * (w * 0.475 - 0.02), 0.06, box - 0.025, 0.06, 0.008);
            m.Beveled(iron, 0, box - 0.045, 0, l * 0.97, 0.045, w * 0.97, 0.01);
            if (open) m.Box("noir", 0, box + 0.001, 0, l * 0.87, 0.004, w * 0.83);
            // Le couvercle, autour de sa charnière.
            m.Push(0, box, -w * 0.475, 0, open ? -78 : 0);
            double lift = h - box;
            void Lid(string cell, double x0, double x1, double grow)
            {
                const int n = 7;
                P At(double x, int i)
                {
                    double a = Math.PI * i / n;
                    return new P(x, 0.002 + (lift + grow) * Math.Sin(a), w * 0.475 - (r * 0.95 + grow) * Math.Cos(a));
                }
                P o = new P((x0 + x1) / 2, 0, w * 0.475);
                for (int i = 0; i < n; i++) m.Facet(cell, o, At(x0, i), At(x1, i), At(x1, i + 1), At(x0, i + 1));
                foreach (double x in new[] { x0, x1 })
                {
                    var side = new P[n + 1];
                    for (int i = 0; i <= n; i++) side[i] = At(x, i);
                    m.Facet(cell, o, side);
                }
            }
            Lid(wood, -l * 0.47, l * 0.47, 0);
            foreach (double x in new[] { -0.36, 0, 0.36 }) Lid(iron, x * l - 0.03, x * l + 0.03, 0.012);
            if (!open)
            {
                m.Beveled(iron, 0, -0.1, w * 0.955, 0.13, 0.16, 0.03, 0.01);
                m.Ball("noir", 0, -0.02, w * 0.972, 0.013, 0.022, 0.006, 6);
            }
            m.Pop();
            foreach (int s in new[] { -1, 1 })
            {
                m.Push(s * l * 0.48, box * 0.55, 0, 90, 90);
                m.Rod(dark, 8, 5, t => new P(0.07 * Math.Cos(Math.PI * t), 0, 0.05 * Math.Sin(Math.PI * t)), _ => (0.009, 0.009), Up);
                m.Pop();
            }
        }

        // --- Cierges et braseros (les torchères et les lanternes des murs sont à l'enveloppe) -----------------------------------------------------

        /// <summary>Hauteur (m) de la plus haute mèche d'un groupe de cierges.</summary>
        public const double CandleFlame = 0.16;

        /// <summary>Groupe de cierges fondus dans leur cire ; <paramref name="seed"/> fait varier les hauteurs.</summary>
        public static void Candles(StallMesh m, int seed, int count = 5)
        {
            m.Lathe("creme", 11, false, (0, 0), (0.15, 0), (0.13, 0.014), (0.08, 0.022), (0, 0.026));
            for (int i = 0; i < count; i++)
            {
                double a = i * 2.4 + seed, r = i == 0 ? 0 : 0.05 + 0.045 * StallMesh.Hash(seed + i), h = i == 0 ? CandleFlame - 0.02 : 0.05 + 0.08 * StallMesh.Hash(seed * 3 + i * 7.1), k = 0.019 + 0.006 * StallMesh.Hash(i + seed * 2.2);
                m.Push(r * Math.Cos(a), 0.01, r * Math.Sin(a));
                m.Lathe("creme", 7, false, (k * 1.5, 0), (k * 1.05, 0.014), (k, h * 0.6), (k * 1.08, h * 0.93), (k * 0.8, h), (0, h * 0.965));
                m.Rod("creme", 2, 4, t => new P(k * 1.02, h * (0.92 - 0.5 * t), 0), t => (0.005, 0.004), new P(1, 0, 0));
                m.Stick("suie", new P(0, h * 0.96, 0), new P(0.002, h + 0.013, 0), 0.0022, -1, 4);
                m.Pop();
            }
        }

        /// <summary>Brasero : trépied de fer, vasque cerclée, charbons (rougeoyants si <paramref name="lit"/>).</summary>
        public static void Brazier(StallMesh m, double r, double h, bool lit)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = i * 2 * Math.PI / 3 + 0.3, x = Math.Cos(a), z = Math.Sin(a);
                m.Rod("fer", 7, 5, t => new P(x * r * (0.92 - 0.42 * Math.Sin(Math.PI * Math.Min(1, t * 1.05)) * (1 - 0.2 * t)), h * 0.72 * t, z * r * (0.92 - 0.42 * Math.Sin(Math.PI * Math.Min(1, t * 1.05)) * (1 - 0.2 * t))),
                    _ => (0.019, 0.019), new P(-z, 0, x));
                m.Ball("fer", x * r * 0.92, 0.012, z * r * 0.92, 0.035, 0.016, 0.035, 6);
            }
            m.Ring("fer", 0, h * 0.34, 0, r * 0.5, 0.012, 16, 5);
            m.Lathe("fer", 16, false, (0, h * 0.6), (r * 0.45, h * 0.64), (r * 0.85, h * 0.8), (r * 0.98, h * 0.95));
            m.Lathe("fer", 16, true, (r * 0.98, h * 0.95), (r * 1.04, h * 0.95), (r * 1.04, h), (r * 0.93, h), (r * 0.86, h * 0.86), (0, h * 0.84));
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 3;
                m.Ball("fer_clair", Math.Cos(a) * r * 1.04, h * 0.975, Math.Sin(a) * r * 1.04, 0.012, 0.012, 0.012, 5);
            }
            for (int i = 0; i < 12; i++)
            {
                double a = i * 2.4, q = r * 0.74 * Math.Sqrt((i + 0.4) / 12), k = 0.05 + 0.035 * StallMesh.Hash(i * 4.4);
                m.Shine = lit && i % 2 == 0 ? 0.3 : 0;
                m.Rock(m.Shine > 0 ? "pomme" : "charbon", q * Math.Cos(a), h * 0.88 + 0.03 * (1 - q / r), q * Math.Sin(a), k, k * 0.8, k, i, 0.25, 5);
            }
            m.Shine = 0;
        }

        // --- Petites formes communes -------------------------------------------------------------------------------------------------------------

        internal static void Bell(StallMesh m, string cell, double r, double h)
        {
            m.Lathe(cell, 14, false, (0, 0), (r * 0.3, -h * 0.02), (r * 0.46, -h * 0.16), (r * 0.56, -h * 0.55), (r * 0.78, -h * 0.82), (r, -h * 0.98), (r * 0.93, -h), (r * 0.7, -h * 0.84), (0, -h * 0.4));
            m.Ball("fer", 0, -h * 0.98, 0, r * 0.14, r * 0.16, r * 0.14, 7);
        }

        /// <summary>Un éclat : double pointe à six pans, de hauteur <paramref name="h"/>, centrée.</summary>
        public static StallMesh Shard(double r, double h)
        {
            var m = new StallMesh();
            m.Lathe("eclat", 6, true, (0, -h / 2), (r, -h * 0.12), (r * 0.92, h * 0.16), (0, h / 2));
            return m;
        }

        internal static void Shell(StallMesh m, double x, double z, double r, double yaw)
        {
            m.Push(x, 0.002, z, yaw, -8);
            m.Surface("os", 8, 3, (u, v) =>
            {
                double a = (u - 0.5) * Math.PI * 1.05, q = r * v * (1 + 0.07 * Math.Cos(u * 8 * 2 * Math.PI));
                return new P(q * Math.Sin(a), r * 0.42 * Math.Sin(v * Math.PI * 0.8) * (1 + 0.1 * Math.Cos(u * 8 * 2 * Math.PI)), q * Math.Cos(a) - r * 0.35);
            }, false, true);
            m.Pop();
        }

        internal static void Weed(StallMesh m, double x, double z, double length, int seed)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = seed * 1.3 + i * 0.9, bend = 0.4 * (StallMesh.Hash(seed + i * 2.7) - 0.5);
                m.Rod("feuille", 4, 4, t => new P(x + Math.Cos(a + bend * t * 3) * length * t, 0.006 + 0.012 * Math.Sin(t * 9 + i), z + Math.Sin(a + bend * t * 3) * length * t),
                    t => (0.017 * (1.05 - t), 0.004), Up);
            }
        }

        /// <summary>Palet de pierre à arête abattue, légèrement irrégulier.</summary>
        internal static void Disc(StallMesh m, string cell, double r, double y0, double height, double bevel, int sides, double rough)
        {
            P At(int i, double k, double y)
            {
                double a = (i % sides) * 2 * Math.PI / sides, q = r * (1 - rough * 0.5 * StallMesh.Hash(i % sides * 2.9 + r)) * k;
                return new P(q * Math.Sin(a), y, q * Math.Cos(a));
            }
            P o = new P(0, y0 + height / 2, 0);
            double inner = 1 - bevel / r;
            var lid = new P[sides];
            for (int i = 0; i < sides; i++)
            {
                m.Facet(cell, o, At(i, 1, y0), At(i + 1, 1, y0), At(i + 1, 1, y0 + height - bevel), At(i, 1, y0 + height - bevel));
                m.Facet(cell, o, At(i, 1, y0 + height - bevel), At(i + 1, 1, y0 + height - bevel), At(i + 1, inner, y0 + height), At(i, inner, y0 + height));
                lid[i] = At(i, inner, y0 + height);
            }
            m.Facet(cell, o, lid);
        }

        /// <summary>Anneau plat, vu d'en haut.</summary>
        internal static void Band(StallMesh m, string cell, double outer, double inner, double y, int sides)
        {
            P At(int i, double r) => new P(r * Math.Sin(i * 2 * Math.PI / sides), y, r * Math.Cos(i * 2 * Math.PI / sides));
            for (int i = 0; i < sides; i++) m.Facet(cell, new P(0, y - 1, 0), At(i, inner), At(i, outer), At(i + 1, outer), At(i + 1, inner));
        }

        private static void Arc(StallMesh m, string cell, double r, double y, double from, double to, double half, double endHalf)
        {
            const int n = 7;
            for (int i = 0; i < n; i++)
            {
                double a = (from + (to - from) * i / n) * Math.PI / 180, b = (from + (to - from) * (i + 1) / n) * Math.PI / 180;
                Stroke(m, r * Math.Sin(a), r * Math.Cos(a), r * Math.Sin(b), r * Math.Cos(b), half, y, cell, endHalf);
            }
        }

        /// <summary>Un trait plat au sol, de (x0, z0) à (x1, z1), demi-largeur <paramref name="half"/>.</summary>
        internal static void Stroke(StallMesh m, double x0, double z0, double x1, double z1, double half, double y, string cell = "eclat", double endHalf = -1)
        {
            double dx = x1 - x0, dz = z1 - z0, k = Math.Max(1e-9, Math.Sqrt(dx * dx + dz * dz)), nx = -dz / k, nz = dx / k, e = endHalf < 0 ? half : endHalf;
            m.Facet(cell, new P((x0 + x1) / 2, y - 1, (z0 + z1) / 2), new P(x0 - nx * half, y, z0 - nz * half), new P(x1 - nx * e, y, z1 - nz * e), new P(x1 + nx * e, y, z1 + nz * e), new P(x0 + nx * half, y, z0 + nz * half));
        }

        private static void Square(StallMesh m, string cell, double outer, double inner, double y)
        {
            double c = (outer + inner) / 2, half = (outer - inner) / 2;
            Stroke(m, -outer, -c, outer, -c, half, y, cell);
            Stroke(m, -outer, c, outer, c, half, y, cell);
            Stroke(m, -c, -inner, -c, inner, half, y, cell);
            Stroke(m, c, -inner, c, inner, half, y, cell);
        }

        /// <summary>Une rune au sol, centrée en (x, z).</summary>
        internal static void Rune(StallMesh m, int rune, double x, double y, double z, double size, double width)
        {
            foreach (double[] s in Runes[(rune % Runes.Length + Runes.Length) % Runes.Length]) Stroke(m, x + s[0] * size, z + s[1] * size, x + s[2] * size, z + s[3] * size, width / 2, y);
        }

        /// <summary>Un trait sur une face debout, au plan z.</summary>
        private static void FaceStroke(StallMesh m, double x0, double y0, double x1, double y1, double width, double z)
        {
            double dx = x1 - x0, dy = y1 - y0, k = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy)), nx = -dy / k * width / 2, ny = dx / k * width / 2;
            m.Facet("eclat", new P((x0 + x1) / 2, (y0 + y1) / 2, z > 0 ? z - 1 : z + 1), new P(x0 - nx, y0 - ny, z), new P(x1 - nx, y1 - ny, z), new P(x1 + nx, y1 + ny, z), new P(x0 + nx, y0 + ny, z));
        }

        /// <summary>Une rune sur une face debout, regardée de face (<paramref name="side"/> : 1 pour une face vers +z, −1 vers −z).</summary>
        private static void FaceRune(StallMesh m, int rune, double x, double y, double z, double size, double width, int side = -1)
        {
            foreach (double[] s in Runes[(rune % Runes.Length + Runes.Length) % Runes.Length])
                FaceStroke(m, x - side * s[0] * size, y + s[1] * size, x - side * s[2] * size, y + s[3] * size, width, z);
        }

        private static void FaceSquare(StallMesh m, double x, double y, double z, double half, double width)
        {
            FaceStroke(m, x - half, y - half, x + half, y - half, width, z);
            FaceStroke(m, x - half, y + half, x + half, y + half, width, z);
            FaceStroke(m, x - half, y - half, x - half, y + half, width, z);
            FaceStroke(m, x + half, y - half, x + half, y + half, width, z);
        }
    }
}
