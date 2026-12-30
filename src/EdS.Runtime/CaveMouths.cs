using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.27.1 : ce qui marque l'entrée d'un dessous, dehors.</summary>
    public enum MouthKind
    {
        /// <summary>L'entrée a déjà son modèle : une lanterne sur un poteau, à côté.</summary>
        Lantern,

        /// <summary>Bouche de mine : un tertre de roche, un cadre de bois et ses étais, deux rails.</summary>
        Mine,

        /// <summary>Bouche de grotte : une arche de roche irrégulière contre la falaise, des blocs à ses pieds.</summary>
        Cave,

        /// <summary>Entrée de crypte : un portail de pierre taillée, son fronton, ses marches.</summary>
        Crypt,

        /// <summary>Bouche d'égout au sol (modèle) : deux arceaux de fer pour y descendre, et sa lanterne.</summary>
        Hatch,
    }

    /// <summary>V3.27.1 : une entrée, dite par sa porte ; sa place se déduit de celle de la porte, qui ne bouge pas.</summary>
    public sealed class CaveMouth
    {
        internal CaveMouth(string door, MouthKind kind, double yaw, double behind, (double X, double Y, double Z) lamp, string? covers = null)
        {
            Door = door;
            Kind = kind;
            Yaw = yaw;
            Behind = behind;
            Lamp = lamp;
            Covers = covers;
        }

        /// <summary>Identifiant de la porte.</summary>
        public string Door { get; }

        public MouthKind Kind { get; }

        /// <summary>Vers où elle regarde (degrés, 0 au nord, 90 à l'est) : vers qui arrive.</summary>
        public double Yaw { get; }

        /// <summary>De la porte au seuil (m), dans le dos de qui en sort : on se tient devant, jamais dedans.</summary>
        public double Behind { get; }

        /// <summary>Sa lanterne, dans son repère (à droite de qui en sort, en haut, devant) ; sur un poteau pour <see cref="LampOnPost"/>.</summary>
        public (double X, double Y, double Z) Lamp { get; }

        /// <summary>L'obstacle dont elle prend la place à l'écran (une palissade qui bouchait la mine), ou null.</summary>
        public string? Covers { get; }

        /// <summary>Sa lanterne est sur un poteau planté là, et non pendue à sa bouche.</summary>
        public bool LampOnPost => Kind == MouthKind.Lantern || Kind == MouthKind.Hatch;

        /// <summary>Le milieu du seuil, pour une porte en (<paramref name="doorX"/>, <paramref name="doorZ"/>).</summary>
        public (double X, double Z) Sill(double doorX, double doorZ)
        {
            double a = Yaw * Math.PI / 180;
            return (doorX - Math.Sin(a) * Behind, doorZ - Math.Cos(a) * Behind);
        }

        /// <summary>Un point de son repère, dans le monde.</summary>
        public (double X, double Z) ToWorld(double doorX, double doorZ, double x, double z)
        {
            (double sx, double sz) = Sill(doorX, doorZ);
            double a = Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            return (sx + x * c + z * s, sz - x * s + z * c);
        }
    }

    /// <summary>V3.27.1 : ce qui se dessine d'une bouche, par matière, dans son repère (x à droite de qui en sort, y en haut depuis le sol du seuil, z devant).</summary>
    public sealed class MouthShapes
    {
        public StyleMesh Rock { get; } = new StyleMesh();
        public StyleMesh Stone { get; } = new StyleMesh();
        public StyleMesh Wood { get; } = new StyleMesh();
        public StyleMesh Iron { get; } = new StyleMesh();

        /// <summary>Le noir du passage.</summary>
        public StyleMesh Dark { get; } = new StyleMesh();

        public IEnumerable<StyleMesh> All
        {
            get
            {
                yield return Rock;
                yield return Stone;
                yield return Wood;
                yield return Iron;
                yield return Dark;
            }
        }
    }

    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : « l'entrée de la mine est invisible », un petit carré pâle dans la neige devant une palissade) : les bouches des
    /// dessous, vues de dehors. Trois n'avaient rien : la mine (une palissade fermée), la grotte de la cascade (la falaise nue) et la crypte de l'abbaye (le sol du
    /// chœur) ; elles sont faites ici par le code. Quatre avaient déjà leur modèle (bouche d'égout, déversoir, roselières, pierres levées) et gagnent une lanterne.
    /// Décor seulement : ni la porte, ni les obstacles, ni l'aire ne changent. Les formes sont les mêmes à chaque lancement. Sans Unity.
    /// </summary>
    public static class CaveMouths
    {
        /// <summary>Rayon (m) autour de la porte où rien ne se dresse : le héros s'y tient.</summary>
        public const double DoorRoom = 1.1;

        /// <summary>De même à la bouche d'égout, dont les arceaux tiennent au bord du trou : hors du corps du héros, posé sur la plaque.</summary>
        public const double HatchRoom = 0.7;

        /// <summary>Sol (m au-dessus du seuil) du passage, pour couvrir l'herbe et la neige qui y passeraient.</summary>
        public const double DarkFloor = 0.07;

        public static IReadOnlyList<CaveMouth> All { get; } = new[]
        {
            // La mine : l'obstacle de la bouche (8 × 1 m) commence 2 m derrière la porte ; le front de taille est derrière lui.
            new CaveMouth("porte_mine_galeries", MouthKind.Mine, 180, 2.0, (2.05, 2.35, 0.75), "porte_bouche_de_la_mine_mine"),
            // La grotte : la falaise commence 2 m derrière la porte ; l'arche dépasse d'elle d'un demi-mètre.
            new CaveMouth("porte_grotte_cascade", MouthKind.Cave, 180, 1.7, (1.95, 2.1, 0.55)),
            // La crypte : au fond du chœur, contre son mur (5,3 m derrière la porte), face à la nef d'où l'on vient. Relecture indépendante de la
            // PR #446 : presque plat contre le mur, le chœur devant lui reste libre (aucun obstacle ne l'arrête).
            new CaveMouth("porte_crypte_abbaye", MouthKind.Crypt, 270, 4.55, (1.6, 2.15, 0.3)),
            new CaveMouth("porte_egouts_marche", MouthKind.Hatch, 0, 0, (1.7, 0, -1.2)),
            new CaveMouth("porte_egouts_deversoir", MouthKind.Lantern, 0, 0, (1.75, 0, 1.1)),
            new CaveMouth("porte_grottes_noyees", MouthKind.Lantern, 0, 0, (2.6, 0, 0.3)),
            new CaveMouth("porte_galeries_seuil", MouthKind.Lantern, 0, 0, (2.3, 0, -1.9)),
        };

        /// <summary>La bouche de la porte <paramref name="door"/>, ou null.</summary>
        public static CaveMouth? For(string? door)
        {
            foreach (CaveMouth m in All)
                if (m.Door == door) return m;
            return null;
        }

        /// <summary>La bouche qui prend la place de l'obstacle <paramref name="obstacle"/> à l'écran, ou null.</summary>
        public static CaveMouth? Covering(string? obstacle)
        {
            if (obstacle != null)
                foreach (CaveMouth m in All)
                    if (m.Covers == obstacle) return m;
            return null;
        }

        /// <summary>
        /// La lanterne d'une bouche dont la porte est en (<paramref name="doorX"/>, <paramref name="doorZ"/>), avec celles du monde (<see cref="NightLamps"/>) :
        /// éteinte le jour, allumée du crépuscule à l'aube.
        /// </summary>
        public static NightLamp Lantern(CaveMouth mouth, double doorX, double doorZ)
        {
            if (mouth is null) throw new ArgumentNullException(nameof(mouth));
            (double x, double z) = mouth.ToWorld(doorX, doorZ, mouth.Lamp.X, mouth.Lamp.Z);
            return new NightLamp("bouche/" + mouth.Door, mouth.LampOnPost ? NightLampKind.StreetLantern : NightLampKind.DoorLantern, x, mouth.Lamp.Y, z, mouth.Yaw);
        }

        // --- Formes -------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Les formes d'une bouche (vides pour <see cref="MouthKind.Lantern"/>) ; <paramref name="rockTile"/>, <paramref name="stoneTile"/>,
        /// <paramref name="woodTile"/> : mètres d'une répétition de chaque texture.
        /// </summary>
        public static MouthShapes Build(MouthKind kind, double rockTile = 1.2, double stoneTile = 2.0, double woodTile = 1.5)
        {
            var s = new MouthShapes();
            switch (kind)
            {
                case MouthKind.Mine: Mine(s, rockTile, woodTile); break;
                case MouthKind.Cave: Cave(s, rockTile); break;
                case MouthKind.Crypt: Crypt(s, stoneTile); break;
                case MouthKind.Hatch: Hatch(s); break;
            }
            return s;
        }

        private static StyleVector P(double x, double y, double z) => new StyleVector(x, y, z);

        /// <summary>Un écart entre -1 et 1, toujours le même pour la même graine.</summary>
        private static double Jitter(string seed) => (StyleRules.Variant(seed, 2001) - 1000) / 1000.0;

        private static void Mine(MouthShapes s, double rockTile, double woodTile)
        {
            const double hw = 1.55, h = 2.75;
            Arch(s, "mine", hw, h, 7, 4.3, 4.9, 5.4, 1.9, rockTile);
            // Cadre de l'entrée, puis un second, plus étroit, dans l'ombre : la galerie s'enfonce.
            Frame(s.Wood, hw + 0.1, h + 0.05, 0.42, 0.34, woodTile);
            Frame(s.Wood, hw - 0.2, h - 0.25, -0.75, 0.24, woodTile);
            for (int i = 0; i < 3; i++)   // trois planches clouées sur le linteau
                StyleShapes.Beam(s.Wood, P(-hw - 0.35 + 0.1 * i, h + 0.5 + 0.21 * i, 0.5 - 0.05 * i), P(hw + 0.45 - 0.12 * i, h + 0.48 + 0.21 * i, 0.5 - 0.05 * i), 0.06, 0.2, woodTile, (0.31 * i, 0.17 * i));
            foreach (double side in new[] { -1.0, 1.0 })
            {
                StyleShapes.Beam(s.Wood, P(side * (hw + 0.1), h - 0.75, 0.42), P(side * (hw - 0.55), h + 0.05, 0.42), 0.16, 0.16, woodTile);
                // Potence de la lanterne, et ce que la palissade gardait : quelques rondins de chaque côté du cadre.
                for (int i = 0; i < 4; i++)
                {
                    double x = side * (hw + 0.62 + 0.36 * i), top = 2.1 - 0.28 * i + 0.12 * Jitter("mine/rondin/" + side + "/" + i);
                    StyleShapes.Log(s.Wood, P(x, -0.4, 0.38), P(x, top, 0.3), 0.18, 8, woodTile, i);
                }
                StyleShapes.Beam(s.Iron, P(side * 0.36, 0.13, 1.15), P(side * 0.36, 0.13, -1.8), 0.06, 0.1, 1);
            }
            StyleShapes.Beam(s.Wood, P(hw + 0.05, 2.62, 0.75), P(hw + 0.85, 2.62, 0.75), 0.09, 0.09, woodTile);
            StyleShapes.Beam(s.Wood, P(hw + 0.15, 2.62, 0.35), P(hw + 0.15, 2.62, 0.8), 0.09, 0.09, woodTile);
            for (int i = 0; i < 5; i++)
                StyleShapes.Beam(s.Wood, P(-0.62, 0.05, 1.0 - 0.62 * i), P(0.62, 0.05, 1.0 - 0.62 * i), 0.2, 0.09, woodTile, (0.23 * i, 0));
            // Au pied du tertre, sur l'obstacle de la bouche : personne ne marche dedans.
            Boulder(s.Rock, "mine/a", 3.5, -0.45, 0.95, rockTile);
            Boulder(s.Rock, "mine/b", -3.6, -0.65, 1.15, rockTile);
            Boulder(s.Rock, "mine/c", -4.3, -0.4, 0.7, rockTile);
        }

        /// <summary>Deux montants et un chapeau de bois à <paramref name="z"/>, de section <paramref name="size"/>.</summary>
        private static void Frame(StyleMesh wood, double hw, double h, double z, double size, double tile)
        {
            foreach (double side in new[] { -1.0, 1.0 })
                StyleShapes.Beam(wood, P(side * hw, -0.5, z), P(side * (hw - 0.08), h, z), size, size, tile, (0.4 * side, 0));
            StyleShapes.Beam(wood, P(-hw - 0.4, h + size / 2, z), P(hw + 0.4, h + size / 2, z), size * 1.1, size * 1.1, tile, (0.7, 0.2));
        }

        private static void Cave(MouthShapes s, double rockTile)
        {
            // Peu profonde : la falaise est tout de suite derrière, le noir doit rester devant elle.
            Arch(s, "cascade", 1.5, 2.7, 2.3, 3.1, 4.1, 2.6, 0.5, rockTile);
            Boulder(s.Rock, "cascade/a", 2.7, -0.7, 0.85, rockTile);
            Boulder(s.Rock, "cascade/b", -2.6, -0.8, 0.95, rockTile);
            Boulder(s.Rock, "cascade/c", -3.4, -0.45, 0.6, rockTile);
        }

        /// <summary>
        /// Une ouverture dans un tertre de roche : l'arche (demi-largeur <paramref name="hw"/>, hauteur <paramref name="h"/>, <paramref name="square"/> : 2 ronde,
        /// au-delà de plus en plus carrée), sa lèvre épaisse, le tertre (<paramref name="outerW"/>, <paramref name="outerH"/>) qui descend vers l'arrière sur
        /// <paramref name="depth"/> m, le passage de <paramref name="throat"/> m et son noir.
        /// </summary>
        private static void Arch(MouthShapes s, string seed, double hw, double h, double square, double outerW, double outerH, double depth, double throat, double tile)
        {
            const int n = 16;
            const double foot = -0.6;
            // Les anneaux, du bord de l'ouverture au pied du tertre : (part de l'ouverture au tertre, hauteur, recul, irrégularité).
            var rings = new StyleVector[6][];
            for (int r = 0; r < rings.Length; r++) rings[r] = new StyleVector[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double a = Math.PI * (1 - (double)i / n), c = Math.Cos(a), v = Math.Sin(a);
                double Side(double half, double e) => half * Math.Sign(c) * Math.Pow(Math.Abs(c), 2 / e);
                double Rise(double top, double e) => foot + (top - foot) * Math.Pow(Math.Max(0, v), 2 / e);
                double J(string part) => Jitter(seed + "/" + part + "/" + i);
                bool ends = i == 0 || i == n;
                StyleVector inner = P(Side(hw, square), Rise(h, square), 0.02);
                StyleVector outer = P(Side(outerW, 2.6) * (1 + 0.07 * J("large")), Rise(outerH, 2.6) * (ends ? 1 : 1 + 0.09 * J("haut")), -0.55 - 0.3 * Math.Abs(J("recul")));
                rings[0][i] = inner;
                rings[1][i] = P(inner.X + (outer.X - inner.X) * 0.22, inner.Y + (outer.Y - inner.Y) * 0.22, 0.24 + 0.1 * J("levre"));
                rings[2][i] = P(inner.X + (outer.X - inner.X) * 0.62, inner.Y + (outer.Y - inner.Y) * 0.62, 0.05 + 0.2 * J("joue"));
                rings[3][i] = outer;
                rings[4][i] = P(outer.X * (0.99 + 0.05 * J("dos")), foot + (outer.Y - foot) * (0.86 + 0.07 * J("dos2")), -0.55 - (depth - 0.55) * 0.5);
                rings[5][i] = P(outer.X * 0.78, foot + (outer.Y - foot) * 0.42, -depth);
            }
            var heart = P(0, foot, -depth * 0.5);
            for (int r = 0; r + 1 < rings.Length; r++)
                for (int i = 0; i < n; i++)
                {
                    StyleVector a = rings[r][i], b = rings[r][i + 1], c = rings[r + 1][i + 1], d = rings[r + 1][i];
                    StyleVector mid = (a + b + c + d) * 0.25;
                    Facet(s.Rock, a, b, c, d, r < 2 ? P(0, 0, 1) : mid - heart, tile);
                }
            var back = P(0, 0.2, -depth);
            for (int i = 0; i < n; i++) Plane(s.Rock, rings[5][i], rings[5][i + 1], back, P(0, 0.2, -1), tile);
            // Le passage : une bande de roche, puis le noir, son fond et son sol.
            double lip = Math.Min(0.35, throat * 0.4);
            for (int i = 0; i < n; i++)
            {
                StyleVector a = rings[0][i], b = rings[0][i + 1];
                StyleVector inward = P(0, h * 0.4, 0) - (a + b) * 0.5;
                Facet(s.Rock, a, b, P(b.X, b.Y, -lip), P(a.X, a.Y, -lip), inward, tile);
                Facet(s.Dark, P(a.X, a.Y, -lip), P(b.X, b.Y, -lip), P(b.X * 0.97, b.Y, -throat), P(a.X * 0.97, a.Y, -throat), inward, tile);
                Plane(s.Dark, P(a.X, a.Y, -throat), P(b.X, b.Y, -throat), P(0, foot, -throat), P(0, 0, 1), tile);
            }
            Facet(s.Dark, P(-hw, DarkFloor, -lip * 0.5), P(hw, DarkFloor, -lip * 0.5), P(hw, DarkFloor, -throat), P(-hw, DarkFloor, -throat), StyleVector.Up, tile);
        }

        private static void Crypt(MouthShapes s, double tile)
        {
            const double hw = 0.95, spring = 1.55, HoleZ = -0.16;   // demi-largeur, naissance de l'arc brisé, plan du noir
            // Deux piles, l'arc de claveaux, le fronton.
            foreach (double side in new[] { -1.0, 1.0 })
            {
                for (int i = 0; i < 4; i++)
                {
                    double y = -0.35 + 0.48 * i, d = 0.03 * Jitter("crypte/pile/" + side + "/" + i);
                    StyleShapes.Box(s.Stone, P(side * (hw + 0.27), y + 0.24, -0.32 + d), P(0.27 + d, 0, 0), P(0, 0.235, 0), P(0, 0, 0.36), tile, (0.37 * i, 0.21 * i + side));
                }
                StyleShapes.Box(s.Stone, P(side * (hw + 0.27), spring + 0.1, -0.32), P(0.34, 0, 0), P(0, 0.09, 0), P(0, 0, 0.42), tile, (0.1, 0.6));
                StyleVector before = P(side * (hw + 0.2), spring + 0.18, 0);
                for (int i = 1; i <= 4; i++)   // arc brisé : deux quarts de cercle qui se rejoignent en pointe
                {
                    double t = i / 4.0 * 62 * Math.PI / 180, r = 2 * hw + 0.2;
                    StyleVector next = P(side * (hw + 0.2 - r * (1 - Math.Cos(t))), spring + 0.18 + r * Math.Sin(t), 0);
                    if (side * next.X < 0) next = P(0, next.Y, 0);
                    StyleShapes.Beam(s.Stone, P(before.X, before.Y, -0.05), P(next.X, next.Y, -0.05), 0.42, 0.36, tile, (0.29 * i, 0.4 * side));
                    before = next;
                }
            }
            double peak = spring + 0.18 + (2 * hw + 0.2) * Math.Sin(62 * Math.PI / 180);
            // Le massif derrière l'arc, son toit à deux pans et sa pierre de faîte.
            Gable(s.Stone, hw + 0.6, spring + 0.15, peak + 0.55, -0.22, -0.75, tile);
            StyleShapes.Box(s.Stone, P(0, peak + 0.62, -0.3), P(0.14, 0, 0), P(0, 0.3, 0), P(0, 0, 0.1), tile);
            StyleShapes.Box(s.Stone, P(0, peak + 0.7, -0.3), P(0.3, 0, 0), P(0, 0.08, 0), P(0, 0, 0.09), tile, (0.5, 0.1));
            // Deux marches et un palier, puis le noir de l'escalier.
            StyleShapes.Box(s.Stone, P(0, -0.12, 0.55), P(hw + 0.45, 0, 0), P(0, 0.2, 0), P(0, 0, 0.28), tile, (0.2, 0.7));
            StyleShapes.Box(s.Stone, P(0, -0.04, 0.05), P(hw + 0.2, 0, 0), P(0, 0.24, 0), P(0, 0, 0.3), tile, (0.6, 0.3));
            // Le noir suit l'arc, devant la face pleine du massif et derrière les claveaux.
            var hole = new List<StyleVector> { P(-hw - 0.05, -0.3, HoleZ), P(-hw - 0.05, spring + 0.18, HoleZ) };
            for (int i = 1; i <= 8; i++)
            {
                double t = i / 8.0 * 62 * Math.PI / 180, r = 2 * hw + 0.2;
                hole.Add(P(Math.Min(0, r * (1 - Math.Cos(t)) - hw - 0.05), spring + 0.18 + r * Math.Sin(t), HoleZ));
            }
            for (int i = hole.Count - 2; i >= 0; i--) hole.Add(P(-hole[i].X, hole[i].Y, HoleZ));
            for (int i = 1; i + 1 < hole.Count; i++) Plane(s.Dark, hole[0], hole[i], hole[i + 1], P(0, 0, 1), tile);
            // Potence de fer de la lanterne.
            StyleShapes.Beam(s.Iron, P(1.55, 2.42, -0.1), P(1.65, 2.42, 0.34), 0.05, 0.05, 1);
        }

        /// <summary>Un massif à pignon : deux murs, deux pans de toit, sa face avant pleine (le noir de la porte est posé devant elle).</summary>
        private static void Gable(StyleMesh m, double hw, double eave, double ridge, double front, double back, double tile)
        {
            StyleVector a = P(-hw, -0.5, front), b = P(-hw, eave, front), c = P(0, ridge, front), d = P(hw, eave, front), e = P(hw, -0.5, front);
            StyleVector Back(StyleVector p) => P(p.X, p.Y, back);
            Plane(m, a, b, d, P(0, 0, 1), tile);
            Plane(m, a, d, e, P(0, 0, 1), tile);
            Plane(m, b, c, d, P(0, 0, 1), tile);
            Plane(m, Back(b), Back(c), Back(d), P(0, 0, -1), tile);
            Facet(m, a, b, Back(b), Back(a), P(-1, 0, 0), tile);
            Facet(m, d, e, Back(e), Back(d), P(1, 0, 0), tile);
            foreach (double side in new[] { -1.0, 1.0 })   // le toit déborde un peu, en dalles épaisses
            {
                StyleVector low = P(side * (hw + 0.16), eave - 0.1, (front + back) / 2), high = P(0, ridge + 0.06, (front + back) / 2);
                StyleVector along = (high - low) * 0.5, flat = P(0, 0, (front - back) / 2 + 0.12);
                StyleVector up = StyleVector.Cross(flat, along).Normalized * 0.07;
                StyleShapes.Box(m, (low + high) * 0.5, along, up, flat, tile, (0.3 * side, 0.5));
            }
        }

        private static void Hatch(MouthShapes s)
        {
            // Deux arceaux au bord nord du trou, comme on s'y tient pour descendre.
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var path = new[] { P(side * 0.32, -0.3, -0.78), P(side * 0.32, 0.86, -0.78), P(side * 0.32, 1.02, -0.92), P(side * 0.32, 0.86, -1.08), P(side * 0.32, -0.3, -1.08) };
                for (int i = 0; i + 1 < path.Length; i++) StyleShapes.Log(s.Iron, path[i], path[i + 1], 0.028, 6, 1);
            }
            StyleShapes.Log(s.Iron, P(-0.32, 0.5, -1.08), P(0.32, 0.5, -1.08), 0.022, 6, 1);
        }

        /// <summary>Un bloc de roche à facettes, à demi enfoncé, de rayon <paramref name="r"/>.</summary>
        private static void Boulder(StyleMesh m, string seed, double x, double z, double r, double tile)
        {
            const int sides = 8, rows = 4;
            var ring = new StyleVector[rows + 1, sides + 1];
            for (int i = 0; i <= rows; i++)
                for (int k = 0; k <= sides; k++)
                {
                    double up = Math.PI * i / rows, turn = 2 * Math.PI * (k % sides) / sides, wide = 1 + 0.2 * Jitter(seed + "/" + i + "/" + (i == 0 || i == rows ? 0 : k % sides));
                    ring[i, k] = P(x + r * wide * Math.Sin(up) * Math.Cos(turn), r * (0.25 + 0.78 * wide * Math.Cos(up)), z + r * wide * Math.Sin(up) * Math.Sin(turn));
                }
            StyleVector heart = P(x, r * 0.25, z);
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < sides; k++)
                    Facet(m, ring[i, k], ring[i, k + 1], ring[i + 1, k + 1], ring[i + 1, k], (ring[i, k] + ring[i + 1, k + 1]) * 0.5 - heart, tile);
        }

        /// <summary>Deux triangles, chacun texturé à plat selon la direction où il regarde le plus ; un triangle sans aire n'est pas posé.</summary>
        private static void Facet(StyleMesh m, StyleVector a, StyleVector b, StyleVector c, StyleVector d, StyleVector outward, double tile)
        {
            Plane(m, a, b, c, outward, tile);
            Plane(m, a, c, d, outward, tile);
        }

        private static void Plane(StyleMesh m, StyleVector a, StyleVector b, StyleVector c, StyleVector outward, double tile)
        {
            StyleVector n = StyleVector.Cross(b - a, c - a);
            if (n.Length < 1e-6) return;
            double x = Math.Abs(n.X), y = Math.Abs(n.Y), z = Math.Abs(n.Z), k = 1 / Math.Max(0.05, tile);
            (double U, double V) Uv(StyleVector p) => y >= x && y >= z ? (p.X * k, p.Z * k) : x >= z ? (p.Z * k, p.Y * k) : (p.X * k, p.Y * k);
            m.Triangle(a, b, c, Uv(a), Uv(b), Uv(c), outward);
        }
    }
}
