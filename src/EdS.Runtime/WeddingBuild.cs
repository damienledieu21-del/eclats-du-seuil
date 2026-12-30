using System;
using System.Collections.Generic;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.25.5 : le décor des noces fait par le code, avec l'image commune des étals (<see cref="StallAtlas"/>) : une seule matière, trois maillages en tout
    /// (le décor fixe, le banquet, ce qui brille). Repère : mètres du monde moins (<see cref="WeddingLooks.CenterX"/>, <see cref="WeddingLooks.CenterZ"/>), y absolu ;
    /// <c>ground</c> rend la hauteur du sol affiché en un point du monde. Sans Unity ; affichage seulement.
    /// </summary>
    public static class WeddingBuild
    {
        /// <summary>Triangles au plus du décor fixe, du banquet et de ce qui brille (vérifiés par les tests).</summary>
        public const int MostDecor = 19000, MostTable = 11000, MostGlow = 4500, MostPools = 2500;

        private const string Wood = "bois_clair", Dark = "bois_sombre", Beam = "poutre", White = "sucre", Red = "laine", Ribbon = "ruban", Green = "feuille", Violet = "fleur", Gold = "or", Linen = "torchon";
        private static readonly string[] Blooms = { White, Red, White, Violet, "creme" };

        private static StallMesh At(StallMesh m, double x, double z, double yaw, Func<double, double, double> ground) =>
            m.Push(x - WeddingLooks.CenterX, ground(x, z), z - WeddingLooks.CenterZ, yaw);

        private static void Check(WeddingScene scene, Func<double, double, double> ground)
        {
            if (scene is null) throw new ArgumentNullException(nameof(scene));
            if (ground is null) throw new ArgumentNullException(nameof(ground));
        }

        // --- Décor fixe --------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Dehors, sous le ciel (il prend la neige) : bancs, mâts fleuris, guirlandes, lanternes, dais, tonneau, pétales du chemin ; les fers au-dessus de la porte
        /// de la guilde et la marmite de Lison s'il le faut. <paramref name="arch"/> : l'arche en formes simples, quand son modèle manque.
        /// </summary>
        /// <param name="props">V3.27.1 : avec les bancs et le tonneau ; faux quand ils sont posés à part (<see cref="Props"/>).</param>
        public static StallMesh Decor(WeddingScene scene, bool arch, bool pole, Func<double, double, double> ground, bool props = true)
        {
            Check(scene, ground);
            var m = new StallMesh();
            if (props)
            {
                for (int i = 0; i < WeddingLooks.Benches.Count; i++) Bench(m, scene, i, ground);
                Barrel(m, ground);
            }
            for (int i = 0; i < WeddingLooks.Posts.Count; i++)
            {
                (double x, double z) = WeddingLooks.Posts[i];
                At(m, x, z, Inward(x, z), ground);
                Post(m, i);
                if (HasLantern(scene, i)) Lantern(m, 0, LanternDrop, LanternOut, scene.CopperLanterns ? "cuivre" : "suie", scene.CopperLanterns ? 1.15 : 1);
                m.Pop();
            }
            foreach (Span s in Spans(ground))
            {
                Garland(m, s);
                if (!scene.CopperLanterns || s.ToPole) continue;
                P low = s.At(0.5);
                m.Stick("fer", low, new P(low.X, low.Y - 0.16, low.Z), 0.006, 0.006, 4);
                Lantern(m, low.X, low.Y - 0.34, low.Z, "cuivre", 0.9);
            }
            if (pole) Pole(m, ground);
            if (arch) Arch(m, ground);
            Dais(m, ground);
            Petals(m, ground);
            if (!scene.Bell)
            {
                At(m, WeddingLooks.PotX, WeddingLooks.PotZ, 0, ground);
                m.Lathe("suie", 14, false, (0, 0.03), (0.13, 0.05), (0.21, 0.17), (0.215, 0.27), (0.18, 0.36), (0.21, 0.39), (0.19, 0.39), (0.16, 0.36), (0.19, 0.27), (0, 0.12));
                m.Rod("fer", 8, 5, t => new P(0.2 * Math.Cos(Math.PI * t), 0.38 + 0.17 * Math.Sin(Math.PI * t), 0), _ => (0.011, 0.011), new P(0, 0, 1));
                m.Stick(Wood, new P(0.16, 0.36, 0.05), new P(0.42, 0.7, 0.12), 0.016, 0.022, 6);   // la louche
                m.Pop();
            }
            if (scene.Horseshoes) Horseshoes(m, ground);
            return m;
        }

        /// <summary>
        /// V3.27.1 : chaque banc et le tonneau, un maillage chacun : celui qui cache le héros s'efface seul (<see cref="PropFade"/>). Les deux premiers bancs
        /// ne sont là que livrés ; les fleurs des places vides suivent le leur.
        /// </summary>
        public static IReadOnlyList<(string Id, StallMesh Mesh)> Props(WeddingScene scene, Func<double, double, double> ground)
        {
            Check(scene, ground);
            var all = new List<(string Id, StallMesh Mesh)>();
            for (int i = 0; i < WeddingLooks.Benches.Count; i++)
            {
                var m = new StallMesh();
                Bench(m, scene, i, ground);
                if (!m.Empty) all.Add((WeddingLooks.Benches[i].Id, m));
            }
            var barrel = new StallMesh();
            Barrel(barrel, ground);
            all.Add(("tonneau", barrel));
            return all;
        }

        private static void Bench(StallMesh m, WeddingScene scene, int i, Func<double, double, double> ground)
        {
            bool gift = i < 2;   // le premier rang : les deux bancs de la commande
            if (gift && !scene.Benches) return;
            WeddingPiece b = WeddingLooks.Benches[i];
            At(m, b.X, b.Z, b.Yaw, ground);
            Bench(m, gift, gift && scene.BenchesByHand);
            m.Pop();
            if (i != 0) return;
            foreach ((double x, double z) in WeddingLooks.EmptySeats)
            {
                // Deux places vides : un brin de fleurs blanches posé sur chacune. « Personne ne demande pour qui. »
                At(m, x, z, 25, ground).Push(0, WeddingLooks.BenchHeight + 0.015, 0, 0, 90);
                for (int k = 0; k < 3; k++) StallShapes.Leaf(m, Green, new P(0.02 * (k - 1), -0.12, 0), 0, 0, 0.24, 0.05);
                for (int k = 0; k < 4; k++) Bloom(m, White, 0.05 * (k % 2) - 0.02, 0.06 + 0.035 * k, -0.02, 0.028);
                m.Pop().Pop();
            }
        }

        /// <summary>Vers le milieu de la fête : là se tournent la lanterne et le nœud d'un mât.</summary>
        private static double Inward(double x, double z) => StyleRules.FaceYaw(x, z, WeddingLooks.CenterX, WeddingLooks.CenterZ);

        private static bool HasLantern(WeddingScene scene, int post)
        {
            if (scene.CopperLanterns) return true;
            foreach (int p in WeddingLooks.PlainLanterns) if (p == post) return true;
            return false;
        }

        private const double LanternDrop = 2.3, LanternOut = 0.34;

        private static void Bench(StallMesh m, bool gift, bool byHand)
        {
            double l = WeddingLooks.BenchLength, d = WeddingLooks.BenchDepth, h = WeddingLooks.BenchHeight;
            string seat = gift ? Wood : "planches";
            m.Box(seat, 0, h - 0.025, 0, l, 0.05, d);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double x = s * (l / 2 - 0.22);
                m.Box(gift ? Wood : Dark, x, (h - 0.05) / 2, 0, 0.06, h - 0.05, d - 0.08);
                m.Box(gift ? Wood : Dark, x, 0.03, 0, 0.09, 0.06, d);
            }
            m.Box(gift ? Wood : Dark, 0, h * 0.42, 0, l - 0.44, 0.08, 0.035);
            if (!gift) return;
            // Les bancs de la commande : un ruban noué à chaque bout ; de la main du héros, un chant sculpté, doré, et des fleurs.
            foreach (double s in new[] { -1.0, 1.0 })
            {
                m.Push(s * (l / 2 - 0.08), h - 0.02, 0);
                m.Box(Ribbon, 0, 0, 0, 0.09, 0.075, d + 0.03);
                m.Pop();
                Bow(m, s * (l / 2 - 0.08), h - 0.06, d / 2 + 0.02, 0.11, 0);
            }
            if (!byHand) return;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                m.Box(Wood, 0, h - 0.095, side * (d / 2 - 0.06), l - 0.44, 0.09, 0.02);
                m.Box(Gold, 0, h - 0.052, side * (d / 2 + 0.004), l - 0.36, 0.012, 0.012);
                for (int i = 0; i < 9; i++)
                {
                    m.Push(-0.84 + 0.21 * i, h - 0.095, side * (d / 2 - 0.05), side > 0 ? 0 : 180, 90);
                    m.Lathe(i % 2 == 0 ? Gold : Wood, 6, true, (0, 0), (0.045, 0), (0.03, 0.05), (0, 0.05));   // une frise de rosaces
                    m.Pop();
                }
            }
            foreach (double s in new[] { -1.0, 1.0 }) Posy(m, s * (l / 2 - 0.08), h + 0.01, 0, 0.8, (int)(s * 3) + 5);
        }

        /// <summary>Une fleur ronde à cinq pans, face en haut.</summary>
        private static void Bloom(StallMesh m, string cell, double x, double y, double z, double r)
        {
            m.Push(x, y, z, 72 * StallMesh.Hash(x * 31 + z * 17));
            m.Lathe(cell, 5, false, (0, 0), (r, r * 0.55), (r * 0.45, r * 0.62), (0, r * 0.4));
            m.Pop();
        }

        /// <summary>Un petit bouquet posé : quelques feuilles et des fleurs.</summary>
        private static void Posy(StallMesh m, double x, double y, double z, double size, int seed)
        {
            m.Push(x, y, z, seed * 47 % 360, 0, 0, size);
            for (int i = 0; i < 5; i++) StallShapes.Leaf(m, i % 2 == 0 ? Green : "sauge", new P(0, 0, 0), i * 72, 52, 0.2, 0.075);
            for (int i = 0; i < 6; i++)
            {
                double a = i * 60 * Math.PI / 180, r = i == 0 ? 0 : 0.075;
                Bloom(m, Blooms[(i + Math.Abs(seed)) % Blooms.Length], r * Math.Sin(a), 0.085 + 0.02 * (i % 2), r * Math.Cos(a), 0.042);
            }
            m.Pop();
        }

        /// <summary>Un nœud de ruban, vu de +z : deux boucles et deux pans.</summary>
        private static void Bow(StallMesh m, double x, double y, double z, double size, double yaw)
        {
            m.Push(x, y, z, yaw, 0, 0, size);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                m.Surface(Ribbon, 4, 1, (u, v) => new P(s * 0.95 * Math.Sin(Math.PI * u * 0.5) * (0.35 + 0.65 * u), (v - 0.5) * (0.25 + 0.75 * u), 0.28 * Math.Sin(Math.PI * u)), false, false, (u, v) => (u, v));
                m.Surface(Ribbon, 1, 3, (u, v) => new P(s * (0.1 + 0.5 * v) + (u - 0.5) * 0.42, -1.7 * v, 0.1 + 0.08 * Math.Sin(v * 5)), false, false, (u, v) => (v, u));
            }
            m.Ball(Ribbon, 0, 0, 0.12, 0.2, 0.22, 0.16, 6);
            m.Pop();
        }

        /// <summary>Un mât fleuri : la perche, sa jardinière, un ruban, le bras de la lanterne vers +z.</summary>
        private static void Post(StallMesh m, int seed)
        {
            m.Box(Beam, 0, WeddingLooks.PostTop / 2, 0, 0.085, WeddingLooks.PostTop, 0.085);
            m.Ball(Wood, 0, WeddingLooks.PostTop + 0.05, 0, 0.07, 0.07, 0.07, 6);
            m.Lathe("osier", 10, false, (0, 0), (0.15, 0), (0.18, 0.26), (0.15, 0.26), (0, 0.2));
            for (int i = 0; i < 6; i++) StallShapes.Leaf(m, i % 2 == 0 ? Green : "sauge", new P(0, 0.2, 0), i * 60 + 20, 44, 0.3, 0.1);
            for (int i = 0; i < 6; i++)
            {
                double a = (i * 60 + 10 * seed) * Math.PI / 180;
                Bloom(m, Blooms[(i + seed) % Blooms.Length], 0.12 * Math.Sin(a), 0.33 + 0.03 * (i % 3), 0.12 * Math.Cos(a), 0.05);
            }
            m.Box(Beam, 0, LanternDrop + 0.27, LanternOut / 2, 0.035, 0.035, LanternOut + 0.05);
            Bow(m, 0, 1.75, 0.06, 0.2, 0);
        }

        /// <summary>Une lanterne à quatre pans autour de (x, y, z) ; ses vitres sont dans <see cref="Glow"/>.</summary>
        private static void Lantern(StallMesh m, double x, double y, double z, string metal, double size)
        {
            m.Push(x, y, z, 0, 0, 0, size);
            m.Lathe(metal, 4, true, (0, 0.1), (0.12, 0.1), (0.035, 0.18), (0, 0.19));
            m.Box(metal, 0, -0.11, 0, 0.155, 0.02, 0.155);
            foreach (double sx in new[] { -0.064, 0.064 })
                foreach (double sz in new[] { -0.064, 0.064 }) m.Box(metal, sx, 0, sz, 0.014, 0.21, 0.014);
            m.Stick(metal, new P(0, 0.18, 0), new P(0, 0.26, 0), 0.007, 0.007, 4);
            m.Pop();
        }

        // --- Guirlandes ----------------------------------------------------------------------------------------------------------------------

        /// <summary>Une guirlande tendue entre deux points, qui pend entre eux.</summary>
        private readonly struct Span
        {
            public Span(P a, P b, double sag, bool toPole, int seed)
            {
                A = a;
                B = b;
                Sag = sag;
                ToPole = toPole;
                Seed = seed;
            }

            public readonly P A, B;
            public readonly double Sag;
            public readonly bool ToPole;
            public readonly int Seed;

            public P At(double t) => A + (B - A) * t - new P(0, 4 * Sag * t * (1 - t), 0);
            public double Length => (B - A).Length;
        }

        private static IEnumerable<Span> Spans(Func<double, double, double> ground)
        {
            P Top(int post)
            {
                (double x, double z, double y) = post == WeddingLooks.ToPole ? (WeddingLooks.PoleX, WeddingLooks.PoleZ, WeddingLooks.PoleTop)
                    : (WeddingLooks.Posts[post].X, WeddingLooks.Posts[post].Z, WeddingLooks.PostTop - 0.04);
                return new P(x - WeddingLooks.CenterX, ground(x, z) + y, z - WeddingLooks.CenterZ);
            }
            for (int i = 0; i < WeddingLooks.Garlands.Count; i++)
            {
                (int from, int to) = WeddingLooks.Garlands[i];
                P a = Top(from), b = Top(to);
                yield return new Span(a, b, Math.Min(0.42, 0.055 * (b - a).Length), to == WeddingLooks.ToPole, i);
            }
        }

        /// <summary>Hauteur la plus basse d'une guirlande au-dessus du sol (m) : personne ne s'y cogne (tests).</summary>
        public static double LowestGarland(Func<double, double, double> ground)
        {
            double low = double.MaxValue;
            foreach (Span s in Spans(ground))
                for (int k = 0; k <= 20; k++)
                {
                    P p = s.At(k / 20.0);
                    low = Math.Min(low, p.Y - ground(p.X + WeddingLooks.CenterX, p.Z + WeddingLooks.CenterZ));
                }
            return low;
        }

        private static void Garland(StallMesh m, Span s)
        {
            int steps = Math.Max(6, (int)(s.Length * 1.6));
            m.Rod(Green, steps, 5, s.At, t => { double k = 0.026 + 0.012 * Math.Abs(Math.Sin(t * steps * 1.7)); return (k, k); }, new P(0, 1, 0));
            for (int i = 1; i < s.Length * 4; i++)   // des feuilles tout du long, en losange
            {
                P p = s.At(Math.Min(1, i / (s.Length * 4)));
                m.Push(p.X, p.Y, p.Z, i * 137, 30 + 90 * StallMesh.Hash(i * 3.3 + s.Seed));
                m.Surface(i % 3 == 0 ? "sauge" : Green, 1, 1, (u, v) => new P((u - v) * 0.045, (u + v) * 0.08, 0), false);
                m.Pop();
            }
            int blooms = Math.Max(3, (int)(s.Length / 0.75));
            double yaw = StyleRules.FaceYaw(s.A.X, s.A.Z, s.B.X, s.B.Z) + 90;
            for (int i = 1; i < blooms; i++)
            {
                double t = i / (double)blooms;
                P p = s.At(t);
                if (i % 2 == 0)
                {
                    // Vue des deux côtés et d'en dessous : une fleur sur chaque flanc.
                    foreach (double side in new[] { 0.0, 180.0 })
                    {
                        m.Push(p.X, p.Y, p.Z, yaw + side, 75);
                        Bloom(m, Blooms[(i / 2 + s.Seed) % Blooms.Length], 0, 0.015, 0, 0.085);
                        m.Pop();
                    }
                    continue;
                }
                // Un fanion entre deux fleurs, rouge et or ou blanc.
                m.Push(p.X, p.Y, p.Z, yaw);
                m.Surface(i % 4 == 1 ? Red : Linen, 1, 2, (u, v) => new P((u - 0.5) * 0.26 * (1 - v), -0.02 - 0.3 * v, 0.03 * Math.Sin(v * 3 + i)), false, false, (u, v) => (u, 1 - v));
                m.Pop();
            }
        }

        /// <summary>Le mât des danses en formes simples, sans son modèle.</summary>
        private static void Pole(StallMesh m, Func<double, double, double> ground)
        {
            At(m, WeddingLooks.PoleX, WeddingLooks.PoleZ, 0, ground);
            m.Lathe("moellon", 10, true, (0, 0), (0.42, 0), (0.38, 0.16), (0, 0.16));
            m.Stick(Beam, new P(0, 0.1, 0), new P(0, 3.4, 0), 0.07, 0.05, 8);
            m.Ring(Gold, 0, 3.3, 0, 0.24, 0.025, 12, 5);
            for (int i = 0; i < 6; i++)
            {
                double a = i * 60 * Math.PI / 180;
                m.Push(0, 0, 0, i * 60);
                m.Surface(i % 2 == 0 ? Ribbon : Linen, 1, 5, (u, v) => new P((u - 0.5) * 0.07, 3.28 - 2.1 * v, 0.24 + 0.1 * Math.Sin(v * 3)), false, false, (u, v) => (v, u));
                m.Pop();
                Bloom(m, Blooms[i % Blooms.Length], 0.24 * Math.Sin(a + 0.5), 3.33, 0.24 * Math.Cos(a + 0.5), 0.05);
            }
            m.Pop();
        }

        /// <summary>L'arche en formes simples, sans son modèle : un arc d'osier dans deux baquets, un ruban et des fleurs.</summary>
        private static void Arch(StallMesh m, Func<double, double, double> ground)
        {
            At(m, WeddingLooks.ArchX, WeddingLooks.ArchZ, 0, ground);
            P Path(double t)
            {
                double a = Math.PI * t, up = Math.Sin(a);
                return new P(-1.3 * Math.Cos(a), 0.3 + 1.35 * Math.Min(1, up * 2.2) + 1.2 * Math.Max(0, up), 0);
            }
            foreach (double s in new[] { -1.3, 1.3 })
            {
                m.Push(s, 0, 0);
                m.Lathe(Wood, 12, false, (0, 0), (0.22, 0), (0.27, 0.42), (0.23, 0.42), (0, 0.34));
                m.Pop();
            }
            m.Rod("osier", 22, 7, Path, t => (0.075, 0.075), new P(0, 0, 1));
            for (int i = 1; i < 16; i++)
            {
                P p = Path(i / 16.0);
                for (int k = 0; k < 2; k++) StallShapes.Leaf(m, k == 0 ? Green : "sauge", p, i * 73 + k * 160, 60, 0.24, 0.09);
                m.Push(p.X, p.Y, p.Z + 0.07, 0, 90);
                Bloom(m, Blooms[i % Blooms.Length], 0, 0, 0, 0.065);
                m.Pop();
            }
            Bow(m, 0, 2.85, 0.1, 0.32, 0);
            m.Pop();
        }

        // --- Banquet -------------------------------------------------------------------------------------------------------------------------

        /// <summary>Le dais du banquet : quatre perches et une toile à deux pans ; le gâteau reste au sec sous la pluie et la neige.</summary>
        private static void Dais(StallMesh m, Func<double, double, double> ground)
        {
            double hx = WeddingLooks.DaisHalfLength, hz = WeddingLooks.DaisHalfDepth, over = WeddingLooks.DaisOver, eave = WeddingLooks.DaisEave, ridge = WeddingLooks.DaisRidge;
            At(m, WeddingLooks.TableX, WeddingLooks.TableZ, 0, ground);
            foreach (double x in new[] { -hx, hx })
            {
                foreach (double z in new[] { -hz, hz })
                {
                    m.Box(Beam, x, eave / 2, z, 0.075, eave, 0.075);
                    Bow(m, x, 1.95, z + Math.Sign(z) * 0.05, 0.16, z > 0 ? 0 : 180);
                }
                m.Box(Beam, x, eave, 0, 0.055, 0.07, 2 * hz);
                m.Box(Dark, x, (eave + ridge) / 2 - 0.03, 0, 0.055, ridge - eave, 0.055);
            }
            foreach (double z in new[] { -hz, hz }) m.Box(Beam, 0, eave, z, 2 * hx, 0.065, 0.055);
            m.Box(Beam, 0, ridge - 0.07, 0, 2 * hx + 0.3, 0.06, 0.06);
            double span = hx + over, deep = hz + over, low = eave - 0.02;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                m.Surface(Linen, 12, 4, (u, v) => new P((u - 0.5) * 2 * span, ridge - (ridge - low) * v - 0.04 * Math.Sin(Math.PI * u) * Math.Sin(Math.PI * v), side * deep * v), false, false, (u, v) => (u * 3 % 1, v));
                // Le lambrequin : un ruban rouge et or, festonné.
                m.Surface(Ribbon, 32, 1, (u, v) => new P((u - 0.5) * 2 * span, low - (0.1 + 0.07 * Math.Abs(Math.Sin(u * 8 * Math.PI))) * v, side * (deep + 0.004 + 0.012 * v)), false, false, (u, v) => (u, 1 - v));
            }
            m.Pop();
        }

        private static void Barrel(StallMesh m, Func<double, double, double> ground)
        {
            At(m, WeddingLooks.BarrelX, WeddingLooks.BarrelZ, 180, ground);
            foreach (double x in new[] { -0.26, 0.26 })
            {
                m.Box(Dark, x, 0.16, 0, 0.09, 0.32, 0.6);
                foreach (double z in new[] { -0.26, 0.26 }) m.Box(Dark, x, 0.36, z, 0.09, 0.14, 0.08);
            }
            // Le tonneau du fond, couché, son robinet vers la place.
            m.Push(-0.45, 0.68, 0, 0, 0, -90);
            m.Lathe("planches", 14, false, (0, 0.03), (0.27, 0.03), (0.28, 0), (0.33, 0.25), (0.345, 0.45), (0.33, 0.65), (0.28, 0.9), (0.27, 0.87), (0, 0.87));
            foreach ((double y, double r) in new[] { (0.09, 0.303), (0.3, 0.341), (0.6, 0.341), (0.81, 0.303) }) m.Ring("fer", 0, y, 0, r, 0.012, 16, 4, 0.03);
            m.Pop();
            m.Stick(Wood, new P(0, 0.5, 0.3), new P(0, 0.5, 0.46), 0.028, 0.022, 6);
            m.Stick("laiton", new P(0, 0.5, 0.42), new P(0, 0.58, 0.42), 0.012, 0.018, 5);
            Bow(m, 0, 0.92, 0.27, 0.2, 0);
            for (int i = 0; i < 3; i++) Goblet(m, -0.24 + 0.24 * i, 1.02, 0.02 * (i % 2), i);
            m.Pop();
        }

        private static void Goblet(StallMesh m, double x, double y, double z, int seed)
        {
            m.Push(x, y, z);
            m.Lathe(seed % 3 == 0 ? "laiton" : "argent", 7, false, (0, 0), (0.034, 0), (0.012, 0.015), (0.012, 0.05), (0.036, 0.075), (0.04, 0.125), (0.032, 0.12), (0, 0.075));
            m.Pop();
        }

        /// <summary>« J'en ai déjà lancé la moitié » (Lison) : les pétales, sur le chemin du cortège et devant la chapelle.</summary>
        private static void Petals(StallMesh m, Func<double, double, double> ground)
        {
            for (int i = 0; i < 150; i++)
            {
                double a = StallMesh.Hash(i * 1.7 + 3), b = StallMesh.Hash(i * 5.3 + 11) - 0.5, c = StallMesh.Hash(i * 9.1 + 29);
                bool way = i % 3 != 0;
                double t = 0.25 + 0.75 * a;
                double x = way ? WeddingLooks.TurnX + (WeddingLooks.BrideX - WeddingLooks.TurnX) * t : WeddingLooks.ArchX + (a - 0.5) * 3.4;
                double z = way ? WeddingLooks.TurnZ + (WeddingLooks.AltarZ - WeddingLooks.TurnZ) * t + b * 1.1 : WeddingLooks.AltarZ + 0.35 + b * 1.7;
                m.Push(x - WeddingLooks.CenterX, ground(x, z) + 0.018 + 0.012 * c, z - WeddingLooks.CenterZ, c * 360, 8 * b, 10 * (a - 0.5), 0.032 + 0.016 * c);
                m.Surface(Blooms[i % 3 == 1 ? 1 : i % 5 == 0 ? 3 : 0], 1, 1, (u, v) => new P((u - 0.5) * 1.2, 0.25 * Math.Abs(u - 0.5), v - 0.5), false);
                m.Pop();
            }
        }

        /// <summary>
        /// Les deux fers de la commande, cloués « droits » sur un linteau au-dessus de la porte de la guilde ; deux corbeaux l'y tiennent (le mur du modèle peut
        /// être un peu en retrait de la façade).
        /// </summary>
        private static void Horseshoes(StallMesh m, Func<double, double, double> ground)
        {
            At(m, WeddingLooks.GuildX, WeddingLooks.GuildZ, 0, ground).Push(0, WeddingLooks.GuildY, 0);
            Lintel(m);
            Posy(m, 0, 0.02, 0.03, 0.6, 3);
            Bow(m, 0, -0.03, 0.05, 0.13, 0);
            m.Pop().Pop();
        }

        private static void Lintel(StallMesh m)
        {
            m.Box(Dark, 0, 0, 0, 1.16, 0.42, 0.05);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                m.Box(Beam, s * 0.44, 0.02, -0.36, 0.07, 0.07, 0.7);
                m.Push(s * 0.28, 0, 0.027, 0, 90, 0, 0.32);
                StallShapes.Draw(m, StallShape.Horseshoe);
                m.Pop();
            }
        }

        // --- Après la noce (V3.25.6) -------------------------------------------------------------------------------------------------------

        /// <summary>Le banc des noces qui reste sur la place : un des deux bancs de la commande, sans fleurs, avec une petite plaque de cuivre. Posé au sol, face à +z.</summary>
        public static StallMesh KeptBench()
        {
            var m = new StallMesh();
            Bench(m, true, false);
            m.Box("cuivre", 0, WeddingLooks.BenchHeight - 0.025, WeddingLooks.BenchDepth / 2 + 0.006, 0.34, 0.045, 0.012);
            return m;
        }

        /// <summary>Les deux fers qui restent au-dessus de la porte de la guilde, sur leur linteau, sans fleurs ni ruban. Au pied de la façade, face à +z.</summary>
        public static StallMesh KeptHorseshoes()
        {
            var m = new StallMesh();
            m.Push(0, WeddingLooks.GuildY, 0);
            Lintel(m);
            m.Pop();
            return m;
        }

        /// <summary>Places (repère de la table) des chandeliers ; leurs flammes sont dans <see cref="Glow"/>.</summary>
        private static readonly (double X, double Z)[] Candles = { (-1.45, 0.24), (-0.3, 0.05), (0.72, 0.12), (1.5, -0.05) };

        /// <summary>Le banquet, sous le dais : la table et sa nappe, le pain et les tartes ; la pièce montée, les poissons et les élixirs s'ils ont été livrés.</summary>
        public static StallMesh Table(WeddingScene scene, Func<double, double, double> ground)
        {
            Check(scene, ground);
            var m = new StallMesh();
            double l = WeddingLooks.TableLength, d = WeddingLooks.TableDepth, top = WeddingLooks.TableTop;
            At(m, WeddingLooks.TableX, WeddingLooks.TableZ, 0, ground);
            m.Box("planches", 0, top - 0.035, 0, l - 0.04, 0.05, d - 0.04);
            foreach (double x in new[] { -1.35, 0, 1.35 })
            {
                foreach (double s in new[] { -1.0, 1.0 }) m.Box(Dark, x, (top - 0.05) / 2, s * 0.26, 0.08, top - 0.05, 0.08);
                m.Box(Dark, x, 0.2, 0, 0.06, 0.06, 0.5);
            }
            // La nappe blanche : elle couvre le plateau et tombe devant et derrière, avec un galon rouge et or.
            const int rows = 10;
            P Cloth(double u, double v)
            {
                double x = (u - 0.5) * (l + 0.02);
                int k = (int)Math.Round(v * rows);
                if (k >= 3 && k <= 7) return new P(x, top + 0.002, (k - 5) / 2.0 * (d / 2 + 0.004));
                double side = k < 3 ? -1 : 1, fall = (k < 3 ? 3 - k : k - 7) / 3.0;
                return new P(x, top - 0.006 - 0.4 * fall, side * (d / 2 + 0.012 + 0.016 * fall * (1 + Math.Sin(u * 15 * 2 * Math.PI))));
            }
            m.Surface(Linen, 30, rows, Cloth, false, false, (u, v) => (u * 4 % 1, v));
            foreach (double s in new[] { 0.0, 1.0 })
                m.Surface(Ribbon, 30, 1, (u, v) =>
                {
                    P p = Cloth(u, s);
                    return new P(p.X, p.Y + 0.05 - 0.07 * v, p.Z + (s > 0 ? 0.004 : -0.004));
                }, false, false, (u, v) => (u, 1 - v));
            foreach (double s in new[] { -1.0, 1.0 })
                m.Surface(Linen, 6, 2, (u, v) => new P(s * (l / 2 + 0.012 + 0.02 * v), top - 0.4 * v, (u - 0.5) * (d + 0.02 + 0.03 * v)), false);

            if (scene.Cake) Cake(m, scene, -0.92, top);
            if (scene.Fish > 0) Fish(m, scene.Fish, 0.34, top);
            Food(m, StallShape.RoundBread, 0.98, top, 0.2, 0.3, 10);
            Food(m, StallShape.Loaf, 1.32, top, 0.22, 0.27, 40);
            Food(m, StallShape.AppleTart, -0.32, top, -0.23, 0.28, 0);
            Food(m, StallShape.CreamRing, 0.98, top, -0.22, 0.26, 0);
            Food(m, StallShape.Galette, -1.42, top, -0.2, 0.26, 0);
            if (scene.Elixirs)
                foreach (double s in new[] { 0.0, 1.0 })
                {
                    Food(m, StallShape.AmberFlask, 1.28 + 0.16 * s, top, -0.2 + 0.05 * s, 0.115, 0);
                    m.Push(1.28 + 0.16 * s, top + 0.075, -0.2 + 0.05 * s);
                    m.Ring(Ribbon, 0, 0.05, 0, 0.04, 0.008, 10, 4);
                    m.Pop();
                }
            for (int i = 0; i < 9; i++) Goblet(m, -1.5 + 0.375 * i, top, 0.35 - 0.02 * (i % 2), i);
            for (int i = 0; i < 5; i++) Goblet(m, -0.1 + 0.4 * i, top, -0.36, i + 1);
            Posy(m, 0.02, top, 0.22, 0.75, 2);
            Posy(m, 1.14, top, 0.0, 0.7, 7);
            foreach ((double x, double z) in Candles)
            {
                m.Push(x, top, z);
                m.Lathe("laiton", 8, false, (0, 0), (0.06, 0), (0.05, 0.015), (0.014, 0.03), (0.014, 0.12), (0.03, 0.14), (0, 0.14));
                m.Stick("creme", new P(0, 0.13, 0), new P(0, 0.31, 0), 0.014, 0.013, 6);
                m.Pop();
            }
            m.Pop();
            return m;
        }

        private static void Food(StallMesh m, StallShape shape, double x, double y, double z, double width, double yaw)
        {
            StallBox b = StallBuild.Box(shape);
            double k = width / Math.Max(b.Width, b.Depth);
            m.Push(x, y, z, yaw, 0, 0, k).Push(-(b.MinX + b.MaxX) / 2, -b.MinY, -(b.MinZ + b.MaxZ) / 2);
            StallShapes.Draw(m, shape);
            m.Pop().Pop();
        }

        /// <summary>
        /// La pièce montée sur son pied. De la main du héros, droite et fleurie (« n'a pas bougé d'un doigt ») ; celle de Firmin « penche un peu à gauche » ; mangée,
        /// un plat et des miettes.
        /// </summary>
        private static void Cake(StallMesh m, WeddingScene scene, double x, double top)
        {
            m.Push(x, top, 0);
            m.Lathe("argent", 16, false, (0, 0), (0.2, 0), (0.06, 0.03), (0.06, 0.07), (0.38, 0.085), (0.38, 0.1), (0, 0.1));
            if (scene.CakeEaten)
            {
                for (int i = 0; i < 14; i++)
                {
                    double a = 2 * Math.PI * StallMesh.Hash(i * 3.1), r = 0.3 * Math.Sqrt(StallMesh.Hash(i * 7.7 + 1));
                    m.Box(i % 3 == 0 ? "doree" : "creme", r * Math.Sin(a), 0.107, r * Math.Cos(a), 0.022, 0.014, 0.018);
                }
                m.Pop();
                return;
            }
            // La gauche de qui vient manger (il regarde vers −z) est du côté des x croissants : un roulis négatif l'y penche.
            m.Push(0, 0.1, 0, 0, 0, scene.CakeByHand ? 0 : -3.2, 0.7);
            StallShapes.Draw(m, StallShape.TieredCake);
            if (scene.CakeByHand)
            {
                foreach ((double r, double y, int n) in new[] { (0.5, 0.05, 12), (0.36, 0.37, 9), (0.22, 0.67, 6) })
                    for (int i = 0; i < n; i++)
                    {
                        double a = 2 * Math.PI * i / n;
                        m.Push(r * Math.Sin(a), y, r * Math.Cos(a), a * 180 / Math.PI, 90);
                        Bloom(m, i % 3 == 0 ? Gold : i % 3 == 1 ? White : Violet, 0, 0, 0, 0.05);
                        m.Pop();
                    }
                foreach (double s in new[] { -1.0, 1.0 })   // deux alliances de sucre, au sommet
                {
                    m.Push(s * 0.055, 1.06, 0, s * 25, 90);
                    m.Ring(Gold, 0, 0, 0, 0.08, 0.014, 14, 5);
                    m.Pop();
                }
            }
            m.Pop().Pop();
        }

        private static void Fish(StallMesh m, int count, double x, double top)
        {
            m.Push(x, top, 0.02);
            m.Lathe("bois_clair", 14, true, (0, 0), (0.36, 0), (0.38, 0.022), (0, 0.022));
            for (int i = 0; i < 5; i++) StallShapes.Leaf(m, "sauge", new P(0, 0.02, 0), i * 72, 80, 0.33, 0.09);
            for (int i = 0; i < count; i++)
            {
                m.Push(0.012 * (i % 2), 0.03 + (i % 2) * 0.012, -0.25 + 0.1 * i, i % 2 == 0 ? 6 : -5, 0, 0, 0.5);
                StallShapes.Fish(m, "fume", 0.24, 0.09, 0.06);
                m.Pop();
            }
            m.Pop();
        }

        // --- Ce qui brille -------------------------------------------------------------------------------------------------------------------

        /// <summary>Les vitres des lanternes et les flammes des bougies : à part, leur lueur suit la nuit.</summary>
        public static StallMesh Glow(WeddingScene scene, Func<double, double, double> ground)
        {
            Check(scene, ground);
            var m = new StallMesh();
            void Pane(double x, double y, double z, double size) => m.Box("lanterne", x, y, z, 0.112 * size, 0.2 * size, 0.112 * size);
            for (int i = 0; i < WeddingLooks.Posts.Count; i++)
            {
                if (!HasLantern(scene, i)) continue;
                (double x, double z) = WeddingLooks.Posts[i];
                At(m, x, z, Inward(x, z), ground);
                Pane(0, LanternDrop, LanternOut, scene.CopperLanterns ? 1.15 : 1);
                m.Pop();
            }
            if (scene.CopperLanterns)
                foreach (Span s in Spans(ground))
                {
                    if (s.ToPole) continue;
                    P low = s.At(0.5);
                    Pane(low.X, low.Y - 0.34, low.Z, 0.9);
                }
            At(m, WeddingLooks.TableX, WeddingLooks.TableZ, 0, ground);
            foreach ((double x, double z) in Candles) m.Ball("lanterne", x, FlameY, z, 0.017, 0.047, 0.017, 6);
            m.Pop();
            foreach (P bulb in Bulbs(ground)) m.Ball("lanterne", bulb.X, bulb.Y, bulb.Z, 0.026, 0.034, 0.026, 5);
            return m;
        }

        private const double FlameY = WeddingLooks.TableTop + 0.357;

        /// <summary>V3.25.7 : petits lampions pendus sous les guirlandes, tous les 1,3 m environ.</summary>
        private static IEnumerable<P> Bulbs(Func<double, double, double> ground)
        {
            foreach (Span s in Spans(ground))
            {
                int n = Math.Max(2, (int)(s.Length / 1.3));
                for (int i = 0; i < n; i++) yield return s.At((i + 0.5) / n) - new P(0, 0.07, 0);
            }
        }

        /// <summary>
        /// V3.25.7 : les halos du soir, un par lumière : place (repère du décor), taille (m) et force. Dessinés face à la caméra, additifs : aucune lampe.
        /// </summary>
        public static IReadOnlyList<(P At, double Size, double Strength)> Halos(WeddingScene scene, Func<double, double, double> ground)
        {
            Check(scene, ground);
            var list = new List<(P, double, double)>();
            foreach (P at in Lamps(scene, ground)) list.Add((at, 1.5, 1));
            double x0 = WeddingLooks.TableX - WeddingLooks.CenterX, z0 = WeddingLooks.TableZ - WeddingLooks.CenterZ, y0 = ground(WeddingLooks.TableX, WeddingLooks.TableZ);
            foreach ((double x, double z) in Candles) list.Add((new P(x0 + x, y0 + FlameY, z0 + z), 0.42, 0.9));
            foreach (P bulb in Bulbs(ground)) list.Add((bulb, 0.5, 0.55));
            return list;
        }

        /// <summary>Le milieu de chaque lanterne allumée : aux mâts, et sous les guirlandes avec le cuivre.</summary>
        private static IEnumerable<P> Lamps(WeddingScene scene, Func<double, double, double> ground)
        {
            for (int i = 0; i < WeddingLooks.Posts.Count; i++)
            {
                if (!HasLantern(scene, i)) continue;
                (double x, double z) = WeddingLooks.Posts[i];
                double a = Inward(x, z) * Math.PI / 180;
                yield return new P(x + LanternOut * Math.Sin(a) - WeddingLooks.CenterX, ground(x, z) + LanternDrop, z + LanternOut * Math.Cos(a) - WeddingLooks.CenterZ);
            }
            if (!scene.CopperLanterns) yield break;
            foreach (Span s in Spans(ground))
                if (!s.ToPole) yield return s.At(0.5) - new P(0, 0.34, 0);
        }

        /// <summary>Rayon (m) d'une tache de lumière au sol.</summary>
        public const double PoolRadius = 2.7;

        /// <summary>
        /// V3.25.7 : la lumière chaude posée au sol, sur les bancs et sur la table, sous les lanternes : des nappes à 2 ou 3 cm de ce qu'elles éclairent, dont
        /// l'image (une lueur ronde, additive) est centrée sous la lampe. Un seul maillage, aucune lampe de plus. Coordonnées d'image de 0 à 1, sans
        /// l'image des étals.
        /// </summary>
        public static StallMesh Pools(WeddingScene scene, Func<double, double, double> ground)
        {
            Check(scene, ground);
            var m = new StallMesh();
            const int cells = 6;
            foreach (P lamp in Lamps(scene, ground))
            {
                // Au sol, en épousant le relief.
                m.Sheet(cells, cells, (u, v) =>
                {
                    double x = lamp.X + (u - 0.5) * 2 * PoolRadius, z = lamp.Z + (v - 0.5) * 2 * PoolRadius;
                    return new P(x, ground(x + WeddingLooks.CenterX, z + WeddingLooks.CenterZ) + 0.035, z);
                }, (u, v) => (u, v));
                foreach (WeddingPiece b in WeddingLooks.Benches) Lit(m, lamp, b, WeddingLooks.BenchHeight + 0.012, ground);
                Lit(m, lamp, new WeddingPiece("nappe", WeddingLooks.TableX, WeddingLooks.TableZ, 0, WeddingLooks.TableLength, WeddingLooks.TableDepth), WeddingLooks.TableTop + 0.012, ground);
            }
            return m;
        }

        /// <summary>Le dessus d'un meuble, éclairé comme le sol autour de lui (rien s'il est hors de la tache).</summary>
        private static void Lit(StallMesh m, P lamp, WeddingPiece piece, double height, Func<double, double, double> ground)
        {
            if (piece.Distance(lamp.X + WeddingLooks.CenterX, lamp.Z + WeddingLooks.CenterZ) > PoolRadius * 0.8) return;
            double a = piece.Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), y = ground(piece.X, piece.Z) + height;
            (double X, double Z) Place(double u, double v)
            {
                double x = (u - 0.5) * piece.Width, z = (v - 0.5) * piece.Depth;
                return (piece.X + x * c + z * s - WeddingLooks.CenterX, piece.Z - x * s + z * c - WeddingLooks.CenterZ);
            }
            m.Sheet(4, 1, (u, v) =>
            {
                (double x, double z) = Place(u, v);
                return new P(x, y, z);
            }, (u, v) =>
            {
                (double x, double z) = Place(u, v);
                return (Math.Max(0, Math.Min(1, 0.5 + (x - lamp.X) / (2 * PoolRadius))), Math.Max(0, Math.Min(1, 0.5 + (z - lamp.Z) / (2 * PoolRadius))));
            });
        }

        // --- Ce que portent les mariés ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Une écharpe de l'épaule droite à la hanche gauche, autour du torse : repère de l'os de la poitrine, corps debout, devant vers +z. Rouge et or pour le
        /// capitaine, blanche pour Dame Brunehilde.
        /// </summary>
        public static StallMesh Sash(bool bride)
        {
            var m = new StallMesh();
            P n = new P(-0.24, 0.17, 0).Unit;   // en travers de la bande
            P Path(double t)
            {
                double a = 2 * Math.PI * t;
                return new P(0.17 * Math.Sin(a) - 0.035, 0.24 * Math.Sin(a) - 0.07, 0.02 + 0.158 * Math.Cos(a));
            }
            m.Surface(bride ? White : Ribbon, 28, 1, (u, v) => Path(u >= 1 ? 0 : u) + n * ((v - 0.5) * (bride ? 0.085 : 0.11)), false, false, (u, v) => (u * 2 % 1, v));
            m.Push(-0.185, -0.27, 0.1, -40);
            Bow(m, 0, 0, 0.02, bride ? 0.075 : 0.07, 0);
            m.Pop();
            if (bride) for (int i = 0; i < 5; i++) { P p = Path(0.98 + 0.05 * i - (0.98 + 0.05 * i >= 1 ? 1 : 0)); m.Push(p.X, p.Y, p.Z + 0.008, 0, 90); Bloom(m, i % 2 == 0 ? Violet : "creme", 0, 0, 0, 0.022); m.Pop(); }
            return m;
        }

        /// <summary>Le bouquet de Dame Brunehilde, au-dessus de la main droite (os de la main, corps debout).</summary>
        public static StallMesh Bouquet()
        {
            var m = new StallMesh();
            m.Push(0, -0.02, 0.06, 0, 28);
            m.Stick(Green, new P(0, -0.12, 0), new P(0, 0.08, 0), 0.016, 0.024, 6);
            m.Ring(Ribbon, 0, 0.02, 0, 0.026, 0.009, 10, 4, 0.02);
            for (int i = 0; i < 7; i++) StallShapes.Leaf(m, i % 2 == 0 ? Green : "sauge", new P(0, 0.05, 0), i * 51, 50, 0.15, 0.06);
            for (int i = 0; i < 13; i++)
            {
                double a = i * 137.5 * Math.PI / 180, r = 0.022 * Math.Sqrt(i);
                Bloom(m, Blooms[i % Blooms.Length], r * Math.Sin(a), 0.135 - 6 * r * r, r * Math.Cos(a), 0.03);
            }
            foreach (double s in new[] { -1.0, 1.0 })
                m.Surface(Ribbon, 1, 3, (u, v) => new P((u - 0.5) * 0.028 + s * 0.03 * v, 0.02 - 0.24 * v, 0.03 + 0.01 * Math.Sin(v * 6)), false, false, (u, v) => (v, u));
            m.Pop();
            return m;
        }

        /// <summary>Sa couronne de fleurs et son voile court (os de la tête, corps debout).</summary>
        public static StallMesh Crown()
        {
            var m = new StallMesh();
            m.Ring(Green, 0, 0.155, 0.015, 0.108, 0.014, 16, 5);
            for (int i = 0; i < 11; i++)
            {
                double a = 2 * Math.PI * i / 11;
                m.Push(0.112 * Math.Sin(a), 0.158, 0.015 + 0.112 * Math.Cos(a), a * 180 / Math.PI, 62);   // tournées vers le dehors
                Bloom(m, Blooms[i % Blooms.Length], 0, 0, 0, 0.03);
                m.Pop();
            }
            m.Surface(Linen, 10, 5, (u, v) =>
            {
                double a = Math.PI + (u - 0.5) * 2.3, r = 0.112 + 0.075 * v + 0.008 * Math.Sin(u * 5 * 2 * Math.PI) * v;
                return new P(r * Math.Sin(a), 0.15 - 0.5 * v, 0.015 + r * Math.Cos(a) - 0.02 * v);
            }, false);
            return m;
        }

        /// <summary>La fleur et le ruban du témoin, sur la poitrine (os de la poitrine, corps debout).</summary>
        public static StallMesh Favour()
        {
            var m = new StallMesh();
            m.Push(0.085, 0.05, 0.155);
            Bow(m, 0, 0, 0, 0.055, 0);
            m.Push(0, 0.02, 0.02, 0, 80);
            Bloom(m, White, 0, 0, 0, 0.032);
            m.Pop();
            foreach (double s in new[] { -35.0, 35.0 })
            {
                m.Push(0, 0.01, 0.005, 0, 0, s);
                StallShapes.Leaf(m, Green, new P(0, 0, 0), 0, 0, 0.07, 0.024);
                m.Pop();
            }
            m.Pop();
            return m;
        }
    }
}
