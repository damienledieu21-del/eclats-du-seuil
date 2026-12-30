using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>Ce que montre un obstacle de pierre taillée (<see cref="CutStones"/>).</summary>
    public enum CutStoneKind
    {
        None = 0,

        /// <summary>Blocs équarris empilés en assises croisées, la pile entamée d'un côté.</summary>
        Pile = 1,

        /// <summary>Gros blocs qu'on débite : deux masses en lits, fendues, des pierres déjà débitées sur la plus basse.</summary>
        Split = 2,

        /// <summary>Pile en gradins : on charge le traîneau par le bas.</summary>
        Steps = 3,

        /// <summary>Front de taille : trois gradins du côté exploité, la roche brute derrière.</summary>
        Face = 4,

        /// <summary>Mur de grand appareil en ruine, son arase brisée, ses pierres tombées au pied.</summary>
        Ruin = 5,

        /// <summary>Une pierre de taille dégrossie, ses éclats dessus et autour.</summary>
        Dressed = 6,

        /// <summary>Pile de pont écroulée.</summary>
        Pier = 7,

        /// <summary>Pierre d'ancrage debout.</summary>
        Anchor = 8,
    }

    /// <summary>
    /// V3.29.0 (campagne des Vallons, défaut relevé sur les photos du jeu : « cubes et murs beiges unis dans l'herbe ») : les pierres taillées des
    /// Vallons. Les modèles de l'atelier de la carrière (V2.25.2 : six blocs, le front de taille) sont de vraies boîtes : quatre faces planes et une peinture
    /// presque unie ; les deux murs des ruines, des plaques découpées. Ils laissent la place à des formes faites par le code, pierre par pierre, dans la roche
    /// du catalogue : piles, blocs débités, gradins, front de taille, murs en ruine. <b>Même emprise au sol, même hauteur</b> que ce qu'elles remplacent :
    /// l'obstacle du moteur ne change pas, on voit la pierre là où l'on est arrêté. Chaque obstacle a la sienne, tirée de son identifiant, enterrée de
    /// <see cref="Buried"/> m. Un seul maillage, un seul dessin par obstacle. Pur, sans Unity ; affichage seulement.
    /// </summary>
    public static class CutStones
    {
        /// <summary>Profondeur (m) dont la première assise descend sous le sol : rien ne flotte sur une pente.</summary>
        public const double Buried = 0.4;

        /// <summary>Débord (m) au plus des pierres posées hors de l'emprise : de petits éclats qu'on enjambe, jamais plus hauts que <see cref="ChipHeight"/>.</summary>
        public const double ChipReach = 0.9, ChipHeight = 0.24;

        /// <summary>Mètres d'une répétition de la roche sur les pierres taillées (celle du muret, 1,2 m, serait trop serrée sur de gros blocs).</summary>
        public const double Tile = 2.2;

        /// <summary>Teinte de la roche des carrières et des ruines (calcaire chaud, moins clair que la peinture d'avant).</summary>
        public static readonly (double R, double G, double B) Tint = (0.80, 0.74, 0.64);

        /// <summary>Ce que montre l'obstacle <paramref name="id"/> ; <see cref="CutStoneKind.None"/> pour ceux qui gardent leur habit.</summary>
        public static CutStoneKind KindOf(string? id)
        {
            string key = StyleRules.Key(id ?? string.Empty);
            if (key == "frontdetaille") return CutStoneKind.Face;
            if (key == "murnord" || key == "mursud") return CutStoneKind.Ruin;
            if (key.Length == 5 && key.StartsWith("bloc", StringComparison.Ordinal) && key[4] >= '1' && key[4] <= '9')
                return ((key[4] - '1') % 3) switch { 0 => CutStoneKind.Pile, 1 => CutStoneKind.Split, _ => CutStoneKind.Steps };
            if (key.StartsWith("bloctaillemine", StringComparison.Ordinal)) return CutStoneKind.Dressed;
            if (key.StartsWith("blocpilepont", StringComparison.Ordinal)) return CutStoneKind.Pier;
            if (key.StartsWith("blocancragepont", StringComparison.Ordinal)) return CutStoneKind.Anchor;
            return CutStoneKind.None;
        }

        /// <summary>Hauteur (m) de l'obstacle <paramref name="id"/> : celle du modèle de l'atelier qu'il avait ; sinon celle de son genre.</summary>
        public static double HeightOf(string? id)
        {
            switch (StyleRules.Key(id ?? string.Empty))
            {
                case "bloc1": return 1.8;
                case "bloc2": return 2.0;
                case "bloc3": return 1.5;
                case "bloc4": return 2.4;
                case "bloc5": return 2.5;
                case "bloc6": return 2.0;
                case "frontdetaille": return 8.0;
                case "murnord": return 3.5;
                case "mursud": return 2.5;
            }
            return KindOf(id) switch { CutStoneKind.Dressed => 1.35, CutStoneKind.Pier => 3.2, CutStoneKind.Anchor => 1.1, _ => 0.0 };
        }

        /// <summary>
        /// La pierre de l'obstacle <paramref name="id"/> sur son emprise (m, monde), le sol à 0. <paramref name="facing"/> : le côté exploité du front de
        /// taille (l'ouest dans les Vallons) ; sans effet sur les autres. Vide pour un obstacle qui n'en a pas ou une emprise vide.
        /// </summary>
        public static StyleMesh Shape(string id, double minX, double minZ, double maxX, double maxZ, (int X, int Z) facing, double tile = Tile)
        {
            var mesh = new StyleMesh();
            CutStoneKind kind = KindOf(id);
            double dx = maxX - minX, dz = maxZ - minZ;
            if (kind == CutStoneKind.None || !(dx > 0.1) || !(dz > 0.1)) return mesh;
            var dice = new StoneDice(id + "/taille");
            // Repère de l'emprise : le long du grand côté, et en travers depuis la face exploitée (ou depuis les petites coordonnées).
            bool alongX = dx > dz || dx == dz && dice.Next() < 0.5;
            bool near = kind != CutStoneKind.Face || (alongX ? facing.Z : facing.X) <= 0;
            var yard = new Yard(mesh, dice, tile, new StyleVector(minX, 0, minZ), alongX ? dx : dz, alongX ? dz : dx, alongX, near);
            double height = HeightOf(id);
            switch (kind)
            {
                case CutStoneKind.Pile: Pile(yard, height); break;
                case CutStoneKind.Split: Split(yard, height); break;
                case CutStoneKind.Steps: Steps(yard, height); break;
                case CutStoneKind.Face: Face(yard, height); break;
                case CutStoneKind.Ruin: Ruin(yard, height); break;
                case CutStoneKind.Dressed: Dressed(yard, height); break;
                case CutStoneKind.Pier: Pier(yard, height); break;
                case CutStoneKind.Anchor: Anchor(yard, height); break;
            }
            return mesh;
        }

        /// <summary>
        /// Le tas d'éclats de la carrière (un disque presque blanc de l'atelier) : un cône bas de pierrailles et de déchets de taille, de
        /// <paramref name="radius"/> m, posé en (0, 0, 0).
        /// </summary>
        public static StyleMesh Spoil(string id, double radius, double tile = Tile)
        {
            var mesh = new StyleMesh();
            if (!(radius > 0)) return mesh;
            var dice = new StoneDice(id + "/eclats");
            // Le corps du tas : un rocher très plat, enterré ; dessus, des déchets de toutes tailles, plus gros au pied (ils ont roulé).
            StoneShapes.Boulder(mesh, dice, new StyleVector(0, 0, 0), radius * 0.8, radius * 0.72, radius * 0.34, dice.Range(0, 360), 0.2, tile);
            int count = (int)Math.Round(26 * radius);
            for (int i = 0; i < count; i++)
            {
                double d = Math.Sqrt((i + dice.Next()) / count), a = dice.Range(0, 2 * Math.PI), r = d * radius * 0.94, y = radius * 0.30 * Math.Max(0, 1 - d * 1.25);
                double s = dice.Range(0.07, 0.13) + 0.13 * d * dice.Next();
                var at = new StyleVector(Math.Cos(a) * r, y - 0.05, Math.Sin(a) * r);
                if (i % 3 == 0) StoneShapes.Boulder(mesh, dice, at, s * 1.2, s, s * 1.3, dice.Range(0, 360), 0.05, tile);
                else Chip(mesh, dice, at + StyleVector.Up * (s * 0.35), s, tile);
            }
            return mesh;
        }

        // --- Le chantier : une emprise, un tirage, et de quoi y poser une pierre ----------------------------------------------------------------------

        private sealed class Yard
        {
            public Yard(StyleMesh mesh, StoneDice dice, double tile, StyleVector corner, double length, double depth, bool alongX, bool near)
            {
                Mesh = mesh;
                Dice = dice;
                Tile = tile;
                Length = length;
                Depth = depth;
                L = alongX ? new StyleVector(1, 0, 0) : new StyleVector(0, 0, 1);
                StyleVector across = alongX ? new StyleVector(0, 0, 1) : new StyleVector(1, 0, 0);
                T = near ? across : -across;
                Origin = near ? corner : corner + across * depth;
            }

            public StyleMesh Mesh { get; }
            public StoneDice Dice { get; }
            public double Tile { get; }

            /// <summary>Longueur (le long de <see cref="L"/>) et épaisseur (le long de <see cref="T"/>) de l'emprise (m).</summary>
            public double Length { get; }
            public double Depth { get; }
            public StyleVector Origin { get; }
            public StyleVector L { get; }
            public StyleVector T { get; }

            public StyleVector At(double u, double y, double t) => Origin + L * u + StyleVector.Up * y + T * t;

            /// <summary>Un bloc de [u0, u1] × [y0, y1] × [t0, t1], un peu tourné (<paramref name="yaw"/>, radians) ; <paramref name="faces"/> : côté L, haut, côté T.</summary>
            public void Put(double u0, double u1, double y0, double y1, double t0, double t1, double yaw, double bevel, double bump, double wobble,
                StoneShapes.Faces faces = StoneShapes.Faces.Resting, double tilt = 0)
            {
                if (u1 - u0 < 0.03 || y1 - y0 < 0.03 || t1 - t0 < 0.03) return;
                StyleVector l = L * Math.Cos(yaw) + T * Math.Sin(yaw), t = T * Math.Cos(yaw) - L * Math.Sin(yaw);
                StyleVector up = (StyleVector.Up * Math.Cos(tilt) + l * Math.Sin(tilt)).Normalized, along = (l * Math.Cos(tilt) - StyleVector.Up * Math.Sin(tilt)).Normalized;
                StoneShapes.Block(Mesh, Dice, At((u0 + u1) / 2, (y0 + y1) / 2, (t0 + t1) / 2), along * ((u1 - u0) / 2), up * ((y1 - y0) / 2), t * ((t1 - t0) / 2),
                    bevel, bump, wobble, Tile, faces);
            }

            /// <summary>Coupe [<paramref name="from"/>, <paramref name="to"/>] en morceaux de longueurs inégales, d'environ <paramref name="min"/> à <paramref name="max"/> m.</summary>
            public List<double> Cuts(double from, double to, double min, double max)
            {
                var cuts = new List<double> { from };
                double at = from;
                while (to - at > max)
                {
                    double next = at + Dice.Range(min, max);
                    if (to - next < min * 0.7) next = (at + to) / 2;
                    cuts.Add(next);
                    at = next;
                }
                cuts.Add(to);
                return cuts;
            }

            /// <summary>De petits éclats au pied de l'emprise (dehors, à moins de <see cref="ChipReach"/> m) : on les enjambe.</summary>
            public void Chips(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    double around = Dice.Range(0, 2 * (Length + Depth)), off = 0.08 + 0.7 * Dice.Next() * Dice.Next(), s = Dice.Range(0.05, 0.11);
                    double u = around < Length ? around : around < Length + Depth ? Length + off : around < 2 * Length + Depth ? around - Length - Depth : -off;
                    double t = around < Length ? -off : around < Length + Depth ? around - Length : around < 2 * Length + Depth ? Depth + off : around - 2 * Length - Depth;
                    Chip(Mesh, Dice, At(u, s * 0.5, t), s, Tile);
                }
            }
        }

        /// <summary>Un éclat de taille : un petit bloc anguleux, posé de travers.</summary>
        private static void Chip(StyleMesh mesh, StoneDice dice, StyleVector at, double size, double tile)
        {
            double a = dice.Range(0, 2 * Math.PI), lean = dice.Range(-0.5, 0.5);
            var side = new StyleVector(Math.Cos(a), 0, Math.Sin(a));
            var cross = new StyleVector(-side.Z, 0, side.X);
            StyleVector up = (StyleVector.Up * Math.Cos(lean) + side * Math.Sin(lean)).Normalized, along = (side * Math.Cos(lean) - StyleVector.Up * Math.Sin(lean)).Normalized;
            StoneShapes.Block(mesh, dice, at, along * (size * dice.Range(0.8, 1.35)), up * (size * dice.Range(0.4, 0.8)), cross * (size * dice.Range(0.6, 1.0)), 0, 0, size * 0.5, tile);
        }

        // --- Piles et blocs de la carrière ----------------------------------------------------------------------------------------------------------------

        /// <summary>Une assise de blocs équarris sur tout [u0, u1] × [t0, t1] ; <paramref name="keep"/> : le bloc (centre u, t) est-il là ?</summary>
        private static void Course(Yard y, double u0, double u1, double t0, double t1, double y0, double y1, bool crossed, Func<double, double, bool>? keep)
        {
            var rows = crossed ? y.Cuts(u0, u1, 0.75, 1.25) : y.Cuts(t0, t1, 0.75, 1.25);
            for (int r = 0; r + 1 < rows.Count; r++)
            {
                var cells = crossed ? y.Cuts(t0, t1, 1.1, 2.0) : y.Cuts(u0, u1, 1.1, 2.0);
                for (int c = 0; c + 1 < cells.Count; c++)
                {
                    double a0 = crossed ? rows[r] : cells[c], a1 = crossed ? rows[r + 1] : cells[c + 1], b0 = crossed ? cells[c] : rows[r], b1 = crossed ? cells[c + 1] : rows[r + 1];
                    if (keep != null && !keep((a0 + a1) / 2, (b0 + b1) / 2)) continue;
                    double joint = 0.012, back = 0.05 * y.Dice.Next();
                    // Les blocs du bord affleurent l'emprise, à quelques centimètres près : la pile n'est pas un mur lisse.
                    y.Put(a0 + (a0 <= u0 + 1e-6 ? back : joint), a1 - (a1 >= u1 - 1e-6 ? 0.05 * y.Dice.Next() : joint), y0, y1 - 0.006 - 0.02 * y.Dice.Next(),
                        b0 + (b0 <= t0 + 1e-6 ? 0.05 * y.Dice.Next() : joint), b1 - (b1 >= t1 - 1e-6 ? 0.05 * y.Dice.Next() : joint),
                        y.Dice.Range(-0.018, 0.018), 0.035, 0.035, 0.035);
                }
            }
        }

        private static int Beds(double height, double bed) => Math.Max(2, (int)Math.Round(height / bed));

        private static void Pile(Yard y, double height)
        {
            int beds = Beds(height, 0.56);
            double bed = height / beds, corner = y.Dice.Next() < 0.5 ? 0 : y.Length, side = y.Dice.Next() < 0.5 ? 0 : y.Depth;
            for (int c = 0; c < beds; c++)
            {
                // L'assise du haut est entamée : il manque les blocs du coin par où l'on se sert ; un seul reste à sa pleine hauteur au moins.
                double gone = c == beds - 1 ? 1.75 : c == beds - 2 && beds > 3 ? 1.15 : 0;
                Course(y, 0, y.Length, 0, y.Depth, c == 0 ? -Buried : c * bed, (c + 1) * bed, (c & 1) == 1,
                    gone <= 0 ? (Func<double, double, bool>?)null : (u, t) => Math.Abs(u - corner) + Math.Abs(t - side) * 0.8 > gone * y.Length / 3.0);
            }
            // Un bloc sorti de la pile, posé de travers à l'endroit entamé.
            double pu = corner <= 0 ? 0.55 : y.Length - 0.55, pt = side <= 0 ? 0.6 : y.Depth - 0.6, base0 = (beds > 3 ? beds - 2 : beds - 1) * bed;
            y.Put(pu - 0.36, pu + 0.36, base0, base0 + 0.34, pt - 0.24, pt + 0.24, y.Dice.Range(0.3, 0.9), 0.03, 0.03, 0.05);
            y.Chips(22);
        }

        private static void Split(Yard y, double height)
        {
            // Deux masses inégales, chacune en deux ou trois lits ; la fente court en travers, large d'une main, un peu ouverte vers le haut.
            double cut = y.Length * y.Dice.Range(0.52, 0.62), gap = 0.12, shelf = height * y.Dice.Range(0.70, 0.80);
            for (int half = 0; half < 2; half++)
            {
                double u0 = half == 0 ? 0 : cut + gap / 2, u1 = half == 0 ? cut - gap / 2 : y.Length, top = half == 0 ? height : shelf;
                int beds = half == 0 ? 3 : 2;
                double from = -Buried;
                for (int c = 0; c < beds; c++)
                {
                    double to = c == beds - 1 ? top : top * (c + 1) / beds * y.Dice.Range(0.86, 1.1), inset = 0.03 + 0.05 * c;
                    y.Put(u0 + (half == 0 ? inset * y.Dice.Next() : 0), u1 - (half == 1 ? inset * y.Dice.Next() : 0), from, to, inset * y.Dice.Next(), y.Depth - inset * y.Dice.Next(),
                        y.Dice.Range(-0.008, 0.008), 0.07, 0.10, 0.06, StoneShapes.Faces.Resting, half == 1 ? 0.010 : -0.005);
                    from = to - 0.03;
                }
            }
            // Une assise de pierres déjà débitées, rangées sur la masse la plus basse, sans dépasser l'autre ; quelques déchets à côté.
            double room = y.Length - cut - gap, t0 = y.Depth * 0.12;
            while (room > 0.9 && t0 < y.Depth * 0.72)
            {
                double w = y.Dice.Range(0.34, 0.52), u = cut + gap + room * 0.5;
                y.Put(u - room * 0.34, u + room * 0.30, shelf - 0.06, Math.Min(height, shelf + 0.40), t0, t0 + w - 0.02, y.Dice.Range(-0.05, 0.05), 0.025, 0.02, 0.04);
                t0 += w;
            }
            for (int i = 0; i < 5; i++) Chip(y.Mesh, y.Dice, y.At(cut + gap + room * y.Dice.Range(0.2, 0.85), shelf + 0.03, y.Depth * y.Dice.Range(0.76, 0.92)), y.Dice.Range(0.07, 0.12), y.Tile);
            y.Chips(30);
        }

        private static void Steps(Yard y, double height)
        {
            // Trois rangs, du plus haut au plus bas : la première marche garde la hauteur du genou, on voit qu'elle arrête.
            int beds = Beds(height, 0.5);
            double bed = height / beds;
            bool flip = y.Dice.Next() < 0.5;
            for (int c = 0; c < beds; c++)
            {
                double part = c < beds / 3.0 ? 1.0 : c < beds * 2 / 3.0 ? 0.68 : 0.40, reach = y.Length * part;
                Course(y, flip ? y.Length - reach : 0, flip ? y.Length : reach, 0, y.Depth, c == 0 ? -Buried : c * bed, (c + 1) * bed, (c & 1) == 0, null);
            }
            // Deux blocs descendus d'une marche, de travers.
            for (int i = 0; i < 2; i++)
            {
                double u = y.Length * (i == 0 ? 0.84 : 0.53), t = y.Depth * y.Dice.Range(0.25, 0.75), floor = Math.Ceiling(beds / 3.0 * (i + 1) - 1e-9) * bed;
                if (flip) u = y.Length - u;
                y.Put(u - 0.32, u + 0.32, floor - 0.02, Math.Min(height, floor + 0.32), t - 0.22, t + 0.22, y.Dice.Range(-0.7, 0.7), 0.03, 0.03, 0.05);
            }
            y.Chips(24);
        }

        private static void Dressed(Yard y, double height)
        {
            // Un bloc équarri sur trois faces, encore brut au bout, calé sur deux pierres ; ses éclats autour.
            double raw = y.Length * y.Dice.Range(0.16, 0.24), bed = height * y.Dice.Range(0.40, 0.55);
            y.Put(0.02, y.Length - raw, -Buried, bed - 0.01, 0.03, y.Depth - 0.02, 0, 0.05, 0.04, 0.05);
            y.Put(0.05, y.Length - raw * 0.7, bed, height, 0.05, y.Depth - 0.06, y.Dice.Range(-0.03, 0.03), 0.045, 0.03, 0.04);
            StoneShapes.Boulder(y.Mesh, y.Dice, y.At(y.Length - raw * 0.95, 0, y.Depth / 2), y.Depth * 0.46, raw * 0.9, height * 0.55, y.L.X != 0 ? 90 : 0, Buried, y.Tile);
            y.Chips(20);
        }

        private static void Anchor(Yard y, double height)
        {
            y.Put(0.02, y.Length - 0.02, -Buried, height * 0.32, 0.02, y.Depth - 0.02, 0, 0.03, 0.02, 0.03);
            y.Put(0.07, y.Length - 0.07, height * 0.32, height, 0.07, y.Depth - 0.07, y.Dice.Range(-0.04, 0.04), 0.05, 0.02, 0.05, StoneShapes.Faces.Resting, 0.02);
            y.Chips(6);
        }

        // --- Murs, pile de pont et front de taille --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Un pan de grand appareil : assises d'environ <paramref name="bed"/> m, deux parements, joints croisés, jusqu'à l'arase <paramref name="top"/>
        /// (hauteur du mur à chaque u). Une pierre dont le milieu dépasse l'arase n'est pas là : le bord se brise en escalier.
        /// </summary>
        private static void Ashlar(Yard y, double bed, double min, double max, Func<double, double> top, double highest)
        {
            double t0 = 0.05, t1 = y.Depth - 0.05, middle = y.Depth / 2;
            int c = 0;
            for (double at = -Buried; at < highest - 0.08; c++)
            {
                double next = c == 0 ? 0.24 : Math.Min(highest, at + bed * y.Dice.Range(0.88, 1.12));
                if (highest - next < bed * 0.4) next = highest;
                for (int face = 0; face < 2; face++)
                {
                    var cuts = y.Cuts(c % 2 == 0 ? 0 : -y.Dice.Range(0.1, 0.4), y.Length, min, max);
                    for (int i = 0; i + 1 < cuts.Count; i++)
                    {
                        double a = Math.Max(0, cuts[i]), b = cuts[i + 1], half = (a + b) / 2, over = top(half) - (at + next) / 2;
                        if (over < 0) continue;
                        bool edge = over < bed * 1.2;   // au bord de la brèche : la pierre a bougé
                        double loose = edge ? 0.05 : 0.008, set = 0.03 * y.Dice.Next();
                        StoneShapes.Faces faces = edge ? StoneShapes.Faces.Resting
                            : StoneShapes.Faces.Top | StoneShapes.Faces.Left | StoneShapes.Faces.Right | (face == 0 ? StoneShapes.Faces.Back : StoneShapes.Faces.Front);
                        // Les deux parements se pénètrent au cœur du mur : pas de jour par les joints.
                        double core = edge ? 0.02 : 0.16;
                        y.Put(a + 0.005, b - 0.005, at, next - (face == 0 ? 0.002 : 0.009), face == 0 ? t0 + set : middle - core, face == 0 ? middle + core : t1 - set,
                            y.Dice.Range(-loose, loose), 0.022, 0.022, 0.022, faces, edge ? y.Dice.Range(-0.04, 0.04) : 0);
                    }
                }
                at = next;
            }
        }

        /// <summary>L'arase d'un mur en ruine : bas aux bouts, un ou deux pans restés debout, une brèche ; jamais sous <paramref name="low"/> m.</summary>
        private static Func<double, double> Broken(StoneDice dice, double length, double low, double height)
        {
            // Le pan le plus haut, à sa pleine hauteur sur plus d'un mètre et demi ; un second, moins haut, de l'autre côté de la brèche.
            double peak = length * dice.Range(0.24, 0.34), other = length * dice.Range(0.66, 0.78), second = low + (height - low) * dice.Range(0.45, 0.6);
            if (dice.Next() < 0.5)
            {
                peak = length - peak;
                other = length - other;
            }
            double wave = dice.Range(0, 6.28), rough = dice.Range(0, 6.28);
            return u =>
            {
                double Pan(double center, double flat, double slope, double h) => h - Math.Max(0, Math.Abs(u - center) - flat) * slope;
                double line = Math.Max(Pan(peak, 0.95, 1.55, height + 0.2), Pan(other, 0.8, 1.1, second));
                return Math.Max(low + 0.22 * Math.Sin(u * 1.7 + wave) + 0.12 * Math.Sin(u * 4.3 + rough), Math.Min(height, line));
            };
        }

        private static void Ruin(Yard y, double height)
        {
            Ashlar(y, 0.33, 0.42, 0.95, Broken(y.Dice, y.Length, 0.95, height), height);
            // Pierres tombées de l'arase, au pied et de chaque côté : assez basses pour qu'on les enjambe.
            int fallen = (int)Math.Round(y.Length * 1.1);
            for (int i = 0; i < fallen; i++)
            {
                double u = y.Length * (i + y.Dice.Next()) / fallen, off = y.Dice.Range(0.12, 0.62), t = y.Dice.Next() < 0.5 ? -off : y.Depth + off, w = y.Dice.Range(0.14, 0.26);
                y.Put(u - w, u + w, -0.12, y.Dice.Range(0.12, ChipHeight - 0.02), t - w * 0.7, t + w * 0.7, y.Dice.Range(-1.2, 1.2), 0.02, 0.02, 0.05, StoneShapes.Faces.Resting, y.Dice.Range(-0.10, 0.10));
            }
            y.Chips((int)Math.Round(y.Length * 3));
        }

        private static void Pier(Yard y, double height)
        {
            double lean = y.Dice.Range(0, 1), way = y.Dice.Next() < 0.5 ? 1 : -1;
            Ashlar(y, 0.42, 0.55, 1.05, u => height + 0.35 - (way > 0 ? u : y.Length - u) * (0.75 + 0.45 * lean), height);
            // Le blocage au cœur de la pile, à nu là où l'arase est tombée.
            StoneShapes.Boulder(y.Mesh, y.Dice, y.At(y.Length / 2, height * 0.35, y.Depth / 2), y.Length * 0.36, y.Depth * 0.36, height * 0.26, 20, 0.3, y.Tile);
            y.Chips(18);
        }

        /// <summary>Recul (m) des trois gradins du front de taille depuis la face exploitée, et haut des deux premiers en part de la hauteur.</summary>
        private static readonly double[] BenchBack = { 0, 1.25, 2.4 }, BenchTop = { 0.31, 0.62 };

        /// <summary>Le haut du front de taille en u (m) : la colline entamée, plus haute vers le milieu, son bord brisé par la roche.</summary>
        public static double FaceTop(double u, double length, double height)
        {
            double s = Math.Max(0, Math.Min(1, u / Math.Max(0.1, length))), hill = Math.Sin(Math.PI * (0.16 + 0.76 * s));
            return height * Math.Min(1, 0.70 + 0.33 * hill * hill + 0.02 * Math.Sin(s * 31));
        }

        private static void Face(Yard y, double height)
        {
            var dice = y.Dice;
            // Le cœur, en retrait partout : on ne voit pas le jour entre deux blocs.
            for (int b = 0; b < 3; b++)
                for (double u = 0.35; u < y.Length - 0.5; u += 3.5)
                {
                    double end = Math.Min(y.Length - 0.35, u + 3.5), top = b < 2 ? height * BenchTop[b] : Math.Min(FaceTop(u, y.Length, height), FaceTop(end, y.Length, height));
                    y.Put(u, end, -Buried, top - 0.35, BenchBack[b] + 0.4, y.Depth - 1.05, 0, 0, 0, 0);
                }
            // Le côté exploité : chaque gradin en pans verticaux, débités en un, deux ou trois lits, chacun plus ou moins avancé ; leur dessus fait la banquette.
            for (int b = 0; b < 3; b++)
            {
                var cuts = y.Cuts(0, y.Length, 1.15, 2.6);
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    double middle = (cuts[i] + cuts[i + 1]) / 2, y0 = b == 0 ? -Buried : height * BenchTop[b - 1] - 0.12, y1 = b < 2 ? height * BenchTop[b] : FaceTop(middle, y.Length, height);
                    double set = BenchBack[b] + dice.Range(0.02, 0.26), depth = b < 2 ? BenchBack[b + 1] - BenchBack[b] + 0.35 : y.Depth - 0.95 - BenchBack[b];
                    // Un pan sur sept a été emporté : son lit du haut manque, la banquette descend d'une marche.
                    if (b < 2 && dice.Next() < 0.15) y1 -= (y1 - Math.Max(0, y0)) * dice.Range(0.28, 0.42);
                    int beds = y1 - y0 > 2.2 && dice.Next() < 0.6 ? 2 + (dice.Next() < 0.35 ? 1 : 0) : 1;
                    double at = y0;
                    for (int c = 0; c < beds; c++)
                    {
                        double next = c == beds - 1 ? y1 : at + (y1 - at) / (beds - c) * dice.Range(0.8, 1.2);
                        y.Put(cuts[i] + 0.012, cuts[i + 1] - 0.012, at, next - 0.012, set + 0.05 * c * dice.Next(), BenchBack[b] + depth, dice.Range(-0.012, 0.012), 0.05, 0.07, 0.05,
                            b < 2 ? StoneShapes.Faces.Resting & ~StoneShapes.Faces.Front : StoneShapes.Faces.Resting);
                        at = next;
                    }
                }
            }
            // Derrière : la roche en place, que personne n'a taillée : de gros rochers serrés, en rangs qui montent et se chevauchent, en léger fruit.
            double pitch = 1.75, layer = 1.75;
            for (int r = 0; r * layer < height - 0.9; r++)
                for (double u = 0.95 + (r % 2) * pitch * 0.5; u < y.Length - 0.75; u += pitch * dice.Range(0.85, 1.15))
                {
                    double floor = r * layer + (r == 0 ? 0 : dice.Range(-0.35, 0.25)), high = FaceTop(u, y.Length, height) - floor, tall = Math.Min(high, dice.Range(2.3, 3.2));
                    if (tall < 0.7) continue;
                    double wide = Math.Min(dice.Range(1.15, 1.65), Math.Min(u, y.Length - u)), thick = dice.Range(0.82, 1.0), back = thick + 0.03 + r * 0.10;
                    StoneShapes.Boulder(y.Mesh, dice, y.At(u, floor, y.Depth - back), wide, thick, tall, y.L.X != 0 ? 0 : 90, r == 0 ? Buried : 0.35, y.Tile);
                }
            // Aux deux bouts, les lits coupés net.
            for (int end = 0; end < 2; end++)
            {
                double u = end == 0 ? 0 : y.Length;
                for (int b = 0; b < 3; b++)
                {
                    double from = BenchBack[b] + 0.3, to = b < 2 ? BenchBack[b + 1] + 0.35 : y.Depth - 0.3, high = b < 2 ? height * BenchTop[b] - 0.1 : FaceTop(u, y.Length, height) - 0.15, at = -Buried;
                    while (at < high - 0.2)
                    {
                        double next = at + dice.Range(1.0, 1.9), set = 0.03 + 0.2 * dice.Next();
                        if (high - next < 0.7) next = high;
                        y.Put(end == 0 ? set : u - set - 0.9, end == 0 ? set + 0.9 : u - set, at, next, from, to, dice.Range(-0.03, 0.03), 0.09, 0.12, 0.10);
                        at = next;
                    }
                }
            }
            // Blocs tombés sur les banquettes, dans l'emprise.
            for (int i = 0; i < 9; i++)
            {
                int b = i % 2;
                double u = y.Length * (i + dice.Range(0.2, 0.8)) / 9, t = BenchBack[b] + dice.Range(0.45, 0.8), floor = height * BenchTop[b] - 0.04, s = dice.Range(0.2, 0.38);
                y.Put(u - s, u + s, floor, floor + s * 1.1, t - s * 0.7, t + s * 0.7, dice.Range(-0.8, 0.8), 0.03, 0.04, 0.08);
            }
            y.Chips(60);
        }
    }
}
