using System;
using System.Collections.Generic;
using System.Linq;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : un petit détail de vie des dessous, posé contre un mur.</summary>
    public enum DungeonDetail
    {
        Pickaxe = 0,
        Shovel,
        Rope,
        Helmet,
        Sack,
        OreBasket,
        Planks,
        Keg,
        Mushrooms,
        Pebbles,
        Bones,
        Skulls,
        Candles,
        Urn,
        BrokenUrn,
        Books,
        Bottles,
        SmallCrate,
        Pipe,
        Shards,
        RuneStone,
        Feathers,
        Net,
        Shells,
        Driftwood,
        Cobweb,
    }

    /// <summary>V3.28.1 : un détail posé : sa place (au pied du mur, sur le sol qu'on voit), son lacet (degrés : +z s'éloigne du mur) et sa variante.</summary>
    public readonly struct PlacedDetail
    {
        public PlacedDetail(DungeonDetail kind, double x, double y, double z, double yaw, int variant)
        {
            Kind = kind;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Variant = variant;
        }

        public DungeonDetail Kind { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double Yaw { get; }
        public int Variant { get; }
    }

    /// <summary>
    /// V3.28.1 : petits détails de vie des dessous (outils, cordes, os, cierges, champignons luisants, filets, toiles d'araignée…), dessinés par le code et posés
    /// le long des murs, toujours aux mêmes places. Le cœur ne les connaît pas : rien ne bloque. Règle tenue par les tests : au-dessus de la cheville
    /// (<see cref="Ankle"/>), un détail reste dans la bande du mur où le centre d'un personnage ne peut pas aller (son rayon, 0,5 m) ; jamais devant une porte,
    /// un piège, un levier, un trésor ni un personnage. Avec l'enveloppe (<see cref="DungeonFoot"/>), un détail recule jusqu'au mur qu'on voit : il ne fait que
    /// s'éloigner de ce qui se marche.
    /// </summary>
    public static class DungeonDetails
    {
        /// <summary>Hauteur de la cheville (m), profondeur de la bande inaccessible (m, sous le rayon d'un personnage), dégagement d'une porte et du reste (m).</summary>
        public const double Ankle = 0.12, Band = 0.48, DoorClear = 2.8, OtherClear = 1.7;

        /// <summary>Recul (m) du mur au-delà duquel rien ne se pose : une galerie bouchée, que l'enveloppe habille déjà de gravats et de planches.</summary>
        public const double MostBack = 1.3;

        /// <summary>Détails au plus dans un dessous, à quantité pleine (le PC cible est limité par le nombre de dessins, pas par celui des triangles).</summary>
        public const int MaxDetails = 130;

        /// <summary>Les détails d'un thème, les plus fréquents répétés.</summary>
        public static IReadOnlyList<DungeonDetail> Of(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Mine => new[] { DungeonDetail.Pickaxe, DungeonDetail.Shovel, DungeonDetail.Rope, DungeonDetail.Helmet, DungeonDetail.Sack, DungeonDetail.OreBasket, DungeonDetail.Planks, DungeonDetail.Keg, DungeonDetail.Pebbles },
            DungeonTheme.Crypt => new[] { DungeonDetail.Bones, DungeonDetail.Skulls, DungeonDetail.Candles, DungeonDetail.Candles, DungeonDetail.Urn, DungeonDetail.BrokenUrn, DungeonDetail.Books, DungeonDetail.Pebbles },
            DungeonTheme.Sewer => new[] { DungeonDetail.Bottles, DungeonDetail.Keg, DungeonDetail.SmallCrate, DungeonDetail.Sack, DungeonDetail.Rope, DungeonDetail.Bones, DungeonDetail.Mushrooms, DungeonDetail.Pipe },
            DungeonTheme.Gallery => new[] { DungeonDetail.Shards, DungeonDetail.Shards, DungeonDetail.RuneStone, DungeonDetail.Feathers, DungeonDetail.Bones, DungeonDetail.Pebbles },
            DungeonTheme.Drowned => new[] { DungeonDetail.Net, DungeonDetail.Shells, DungeonDetail.Driftwood, DungeonDetail.Keg, DungeonDetail.Rope, DungeonDetail.Shells, DungeonDetail.Bottles },
            DungeonTheme.Cave => new[] { DungeonDetail.Mushrooms, DungeonDetail.Mushrooms, DungeonDetail.Pebbles, DungeonDetail.Bones, DungeonDetail.Feathers, DungeonDetail.Pebbles },
            _ => Array.Empty<DungeonDetail>(),
        };

        /// <summary>Place prise par un détail (m) : demi-largeur le long du mur, profondeur depuis le mur, hauteur.</summary>
        public static (double Half, double Depth, double Height) Size(DungeonDetail kind) => kind switch
        {
            DungeonDetail.Pickaxe => (0.40, 0.36, 0.95),
            DungeonDetail.Shovel => (0.2, 0.36, 1.2),
            DungeonDetail.Rope => (0.26, 0.5, 0.2),
            DungeonDetail.Helmet => (0.18, 0.4, 0.22),
            DungeonDetail.Sack => (0.5, 0.46, 0.58),
            DungeonDetail.OreBasket => (0.25, 0.46, 0.46),
            DungeonDetail.Planks => (0.75, 0.4, 0.12),
            DungeonDetail.Keg => (0.28, 0.46, 0.6),
            DungeonDetail.Mushrooms => (0.37, 0.46, 0.31),
            DungeonDetail.Pebbles => (0.54, 0.74, 0.115),
            DungeonDetail.Bones => (0.45, 0.7, 0.115),
            DungeonDetail.Skulls => (0.32, 0.44, 0.32),
            DungeonDetail.Candles => (0.26, 0.42, 0.24),
            DungeonDetail.Urn => (0.22, 0.44, 0.58),
            DungeonDetail.BrokenUrn => (0.42, 0.48, 0.32),
            DungeonDetail.Books => (0.26, 0.42, 0.2),
            DungeonDetail.Bottles => (0.3, 0.38, 0.34),
            DungeonDetail.SmallCrate => (0.3, 0.46, 0.4),
            DungeonDetail.Pipe => (0.62, 0.3, 0.26),
            DungeonDetail.Shards => (0.47, 0.44, 0.5),
            DungeonDetail.RuneStone => (0.26, 0.34, 0.72),
            DungeonDetail.Feathers => (0.4, 0.76, 0.07),
            DungeonDetail.Net => (0.55, 0.46, 0.5),
            DungeonDetail.Shells => (0.54, 0.9, 0.09),
            DungeonDetail.Driftwood => (0.6, 0.4, 0.24),
            _ => (0.75, 0.75, 1.9),   // toile d'araignée : tendue en travers d'un coin de murs
        };

        /// <summary>Un détail tout au sol (sous la cheville) peut s'éloigner un peu du mur ; les autres restent dans la bande.</summary>
        public static bool Flat(DungeonDetail kind) => Size(kind).Height <= Ankle;

        /// <summary>
        /// Les détails du dessous <paramref name="plan"/>, toujours les mêmes, le long de ses pans de mur (<see cref="DungeonPlan.Edges"/>).
        /// <paramref name="keep"/> : places à laisser libres (pièges, leviers, trésors, personnages, points sûrs) ; <paramref name="share"/> : part de la
        /// quantité pleine (machine modeste : moins) ; <paramref name="foot"/> : le vrai pied des murs, null pour des murs droits au bord de l'aire.
        /// </summary>
        public static IReadOnlyList<PlacedDetail> Place(DungeonPlan plan, IEnumerable<(double X, double Z)> keep, double share, DungeonFoot? foot = null)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var placed = new List<PlacedDetail>();
            var keepList = new List<(double X, double Z)>(keep);
            IReadOnlyList<DungeonDetail> kinds = Of(plan.Theme);
            share = Math.Max(0, Math.Min(1, share));
            if (kinds.Count == 0 || share <= 0) return placed;
            int most = (int)(MaxDetails * share), serial = 0;

            // Toiles d'araignée dans les coins de l'aire (sauf sous l'eau et dans le cristal).
            if (plan.Theme != DungeonTheme.Drowned && plan.Theme != DungeonTheme.Gallery)
                foreach ((double x, double z, double yaw) in new[] { (plan.X0, plan.Z0, 45.0), (plan.X1, plan.Z0, -45.0), (plan.X1, plan.Z1, -135.0), (plan.X0, plan.Z1, 135.0) })
                    if (Clear(x, z, 0.3) && plan.Boxes.All(b => b.Distance(x, z) > 1.1) && Corner(x, z, x == plan.X0 ? 1 : -1, z == plan.Z0 ? 1 : -1) is (double bx, double bz))
                        placed.Add(new PlacedDetail(DungeonDetail.Cobweb, x + bx, 0, z + bz, yaw, serial++));

            // Le long d'un mur : une place tous les 1,7 à 4 m, parfois deux objets voisins ; un mur après l'autre, chacun à son tour, pour ne rien
            // laisser nu quand la quantité est comptée.
            var walls = plan.Edges.Where(e => e.Length > 1.4).ToList();
            var at = walls.Select(e => 0.7 + 1.6 * StallMesh.Hash(e.Ax * 1.7 + e.Az * 3.1 + e.Nx + 2 * e.Nz)).ToArray();
            var last = new DungeonDetail?[walls.Count];   // jamais deux fois de suite le même le long d'un mur
            for (bool more = true; more && placed.Count < most;)
            {
                more = false;
                for (int w = 0; w < walls.Count && placed.Count < most; w++)
                {
                    DungeonEdge e = walls[w];
                    if (at[w] >= e.Length - 0.5) continue;
                    more = true;
                    (double x, double z) = e.At(at[w]);
                    double roll = StallMesh.Hash(x * 5.3 + z * 9.7 + e.Nx * 3);
                    at[w] += (1.7 + 2.3 * StallMesh.Hash(roll * 91.7)) / Math.Max(0.35, share);
                    DungeonDetail wanted = kinds[(int)(StallMesh.Hash(roll * 37.1 + 0.3) * kinds.Count) % kinds.Count];
                    if (wanted == last[w]) wanted = kinds[(int)(StallMesh.Hash(roll * 17.9 + 0.6) * kinds.Count) % kinds.Count];
                    if (wanted == last[w] || !Try(wanted, e, x, z)) continue;
                    last[w] = wanted;
                    // Une fois sur deux, un second objet tout contre le premier.
                    if (StallMesh.Hash(roll * 53.9) > 0.5) continue;
                    DungeonDetail beside = kinds[(int)(StallMesh.Hash(roll * 71.3 + 0.7) * kinds.Count) % kinds.Count];
                    if (beside == wanted) continue;
                    double gap = Size(wanted).Half + Size(beside).Half + 0.04;
                    Try(beside, e, x + (e.Bx - e.Ax) / e.Length * gap, z + (e.Bz - e.Az) / e.Length * gap);
                }
            }
            return placed;

            bool Try(DungeonDetail wanted, DungeonEdge e, double x, double z)
            {
                (double half, double depth, _) = Size(wanted);
                if (!Fits(e, x, z, half, depth) || !Clear(x, z, half) || !Settle(wanted, e, ref x, out double y, ref z)) return false;
                placed.Add(new PlacedDetail(wanted, x, y, z, Math.Atan2(e.Nx, e.Nz) * 180 / Math.PI, serial++));
                return true;
            }

            // Contre le mur qu'on voit, sur le sol qu'on voit ; faux : une galerie bouchée, un outil sans rien où s'appuyer, un sol trop bosselé.
            bool Settle(DungeonDetail wanted, DungeonEdge e, ref double x, out double y, ref double z)
            {
                y = 0;
                if (foot == null) return true;
                (double half, double depth, double height) = Size(wanted);
                double back = foot.Behind(x, z, e.Nx, e.Nz, half, 0, Math.Max(0.1, height)).Least;
                if (back > MostBack) return false;
                if (height >= 0.7 && foot.Behind(x, z, e.Nx, e.Nz, 0.12, height * 0.6, height).Least - back > 0.22) return false;
                back = Math.Max(0, back - 0.01);
                x -= e.Nx * back;
                z -= e.Nz * back;
                double least = 1e9, most = -1e9, sum = 0;
                for (int i = 0; i < 6; i++)
                {
                    double side = (i % 3 - 1) * half * 0.75, off = depth * (i < 3 ? 0.35 : 0.75), at = foot.Floor(x + e.Nx * off + Math.Abs(e.Nz) * side, z + e.Nz * off + Math.Abs(e.Nx) * side);
                    if (double.IsNaN(at)) return false;
                    least = Math.Min(least, at);
                    most = Math.Max(most, at);
                    sum += at / 6;
                }
                y = Flat(wanted) ? sum : least + 0.3 * (most - least);
                return most - least < (Flat(wanted) ? 0.05 : 0.11) && Math.Abs(y) < 0.4;
            }

            // Le coin de deux murs, à la hauteur d'une toile ; null s'ils sont trop loin ou trop creusés pour qu'elle y tienne.
            (double X, double Z)? Corner(double x, double z, double sx, double sz)
            {
                if (foot == null) return (0, 0);
                (double Least, double Most) a = foot.Behind(x, z + sz * 0.45, sx, 0, 0.3, 1.1, 1.9), b = foot.Behind(x + sx * 0.45, z, 0, sz, 0.3, 1.1, 1.9);
                if (Math.Max(a.Most, b.Most) > 1.0 || Math.Max(a.Most - a.Least, b.Most - b.Least) > 0.3) return null;
                return (-sx * Math.Max(0, (a.Least + a.Most) / 2), -sz * Math.Max(0, (b.Least + b.Most) / 2));
            }

            bool Clear(double x, double z, double half)
            {
                foreach (DungeonDoor d in plan.Doors)
                    if (Sq(d.X - x) + Sq(d.Z - z) < Sq(DoorClear + half)) return false;
                foreach ((double X, double Z) k in keepList)
                    if (Sq(k.X - x) + Sq(k.Z - z) < Sq(OtherClear + half)) return false;
                return true;
            }

            // L'emprise tient le long de son mur, ne touche ni un autre obstacle ni un autre détail, et reste dans l'aire.
            bool Fits(DungeonEdge e, double x, double z, double half, double depth)
            {
                double lo = e.Nx == 0 ? x - half : z - half, hi = e.Nx == 0 ? x + half : z + half;
                if (lo < (e.Nx == 0 ? e.Ax : e.Az) || hi > (e.Nx == 0 ? e.Bx : e.Bz)) return false;
                double x0 = Math.Min(x + e.Nx * depth, x) - Math.Abs(e.Nz) * half, x1 = Math.Max(x + e.Nx * depth, x) + Math.Abs(e.Nz) * half;
                double z0 = Math.Min(z + e.Nz * depth, z) - Math.Abs(e.Nx) * half, z1 = Math.Max(z + e.Nz * depth, z) + Math.Abs(e.Nx) * half;
                const double skin = 0.005;   // le mur contre lequel il est posé le touche
                if (x0 < plan.X0 - skin || z0 < plan.Z0 - skin || x1 > plan.X1 + skin || z1 > plan.Z1 + skin) return false;
                foreach (DungeonBox b in plan.Boxes)
                {
                    double gap = b.Kind == DungeonSolid.Wall ? -skin : 0.06;
                    if (x0 < b.X1 + gap && x1 > b.X0 - gap && z0 < b.Z1 + gap && z1 > b.Z0 - gap) return false;
                }
                foreach (PlacedDetail p in placed)
                    if (Sq(p.X - x) + Sq(p.Z - z) < Sq((Size(p.Kind).Half + half) * 0.98)) return false;
                return true;
            }
        }

        private static double Sq(double a) => a * a;

        /// <summary>
        /// Les pierres de la rive d'une eau creusée dans la roche (V3.28.0 : un creux au bord droit, sans margelle) : (x, z) et rayon (m), toujours dans l'emprise
        /// de l'eau, où personne ne marche. Rien aux égouts, que l'enveloppe borde de pierre.
        /// </summary>
        public static IReadOnlyList<(double X, double Z, double Radius)> Shore(DungeonPlan plan, double share)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var stones = new List<(double X, double Z, double Radius)>();
            if (plan.Theme == DungeonTheme.Sewer) return stones;
            foreach (DungeonBox w in plan.Waters)
            {
                // Les coins d'abord : de grosses pierres y cassent l'angle droit.
                foreach ((double cx, double cz, double sx, double sz) in new[] { (w.X0, w.Z0, 1.0, 1.0), (w.X1, w.Z0, -1.0, 1.0), (w.X0, w.Z1, 1.0, -1.0), (w.X1, w.Z1, -1.0, -1.0) })
                {
                    if (plan.Rock(cx - sx * 0.2, cz - sz * 0.2) > 0) continue;
                    double r = 0.36 + 0.14 * DungeonLamps.Hash(cx, cz, 74), k = 0.24 + 0.08 * DungeonLamps.Hash(cx, cz, 75), turn = DungeonLamps.Hash(cx, cz, 76);
                    stones.Add((cx + sx * r * 1.25, cz + sz * r * 1.25, r));
                    stones.Add((cx + sx * (r * 2.3 + k * 0.9), cz + sz * k * (1.25 + 0.5 * turn), k));
                    stones.Add((cx + sx * k * (1.75 - 0.5 * turn), cz + sz * (r * 2.3 + k * 0.7), k * 0.9));
                }
                foreach ((double ax, double az, double ux, double uz, double nx, double nz, double length) in new[]
                         {
                             (w.X0, w.Z0, 1.0, 0.0, 0.0, 1.0, w.Width), (w.X0, w.Z1, 1.0, 0.0, 0.0, -1.0, w.Width), (w.X0, w.Z0, 0.0, 1.0, 1.0, 0.0, w.Depth), (w.X1, w.Z0, 0.0, 1.0, -1.0, 0.0, w.Depth),
                         })
                {
                    if (plan.Rock(ax + ux * length / 2 - nx * 0.2, az + uz * length / 2 - nz * 0.2) > 0) continue;   // contre la paroi
                    for (double at = 0.1; at < length - 0.1;)
                    {
                        double x = ax + ux * at, z = az + uz * at, roll = DungeonLamps.Hash(x + nx, z + nz, 71), r = 0.10 + 0.33 * Math.Pow(DungeonLamps.Hash(x + nx, z + nz, 72), 1.7);
                        at += r * (1.3 + 2.4 * roll) / Math.Max(0.5, share);
                        double along = ux * x + uz * z, most = ux != 0 ? w.X1 : w.Z1, least = ux != 0 ? w.X0 : w.Z0, into = r * 1.25 + 0.12 * DungeonLamps.Hash(x + nx, z + nz, 73);
                        if (along - r * 1.25 < least || along + r * 1.25 > most) continue;
                        (double X, double Z, double R) stone = (x + nx * into, z + nz * into, r);
                        if (stones.TrueForAll(o => Sq(o.X - stone.X) + Sq(o.Z - stone.Z) > Sq((o.Radius + r) * 0.75))) stones.Add(stone);
                    }
                }
            }
            return stones;
        }

        /// <summary>
        /// Les détails <paramref name="placed"/> et les pierres <paramref name="shore"/> réunis par carrés de <paramref name="cell"/> m : un seul maillage, donc un seul
        /// dessin, par carré.
        /// </summary>
        public static IReadOnlyList<(int X, int Z, StallMesh Mesh)> Batches(IReadOnlyList<PlacedDetail> placed, double cell, IReadOnlyList<(double X, double Z, double Radius)>? shore = null)
        {
            var meshes = new Dictionary<(int, int), StallMesh>();
            var order = new List<(int X, int Z, StallMesh Mesh)>();
            StallMesh At(double x, double z)
            {
                (int, int) key = ((int)Math.Floor(x / cell), (int)Math.Floor(z / cell));
                if (meshes.TryGetValue(key, out StallMesh? known)) return known;
                var made = new StallMesh();
                meshes[key] = made;
                order.Add((key.Item1, key.Item2, made));
                return made;
            }
            foreach (PlacedDetail p in placed)
            {
                StallMesh m = At(p.X, p.Z);
                m.Push(p.X, p.Y, p.Z, p.Yaw);
                Draw(m, p.Kind, p.Variant);
                m.Pop();
            }
            if (shore == null) return order;
            for (int i = 0; i < shore.Count; i++)
            {
                (double x, double z, double r) = shore[i];
                double flat = r * (0.62 + 0.3 * StallMesh.Hash(i * 1.7));
                At(x, z).Rock(i % 4 == 0 && r < 0.3 ? "pierre" : "pierre_sombre", x, DungeonWaters.BedLevel + flat * 0.15, z, r, flat, r, x * 3.1 + z * 1.7, 0.2, 9);
            }
            return order;
        }

        /// <summary>Dessine un détail : l'origine est au pied du mur, +z s'en éloigne.</summary>
        public static void Draw(StallMesh m, DungeonDetail kind, int variant)
        {
            double H(double k) => StallMesh.Hash(variant * 7.13 + k);
            P up = new P(0, 1, 0);
            switch (kind)
            {
                case DungeonDetail.Pickaxe:
                    m.Push(0, 0, 0.31, 0, -17, 8 - 16 * H(1));
                    m.Stick("poutre", new P(0, 0.01, 0), new P(0, 0.88, 0), 0.018, 0.022, 7);
                    m.Rod("fer", 8, 5, t => new P((t - 0.5) * 0.56, 0.86 - 0.1 * Sq(2 * t - 1), 0), t => (0.011 + 0.013 * (1 - Sq(2 * t - 1)), 0.009 + 0.017 * (1 - Sq(2 * t - 1))), new P(0, 0, 1));
                    m.Beveled("fer", 0, 0.825, 0, 0.066, 0.07, 0.056, 0.01);
                    m.Pop();
                    break;
                case DungeonDetail.Shovel:
                    m.Push(0, 0.16, 0.3, 0, -13, 5 - 10 * H(1));
                    m.Stick("poutre", new P(0, 0.05, 0), new P(0, 0.96, 0), 0.016, 0.016, 7);
                    m.Stick("bois_sombre", new P(-0.07, 0.97, 0), new P(0.07, 0.97, 0), 0.015, -1, 6);
                    m.Push(0, 0.02, 0, 0, 0, 180);
                    m.Plate("fer", 0.012, (-0.1, -0.1), (0.1, -0.1), (0.1, 0.08), (0, 0.16), (-0.1, 0.08));
                    m.Pop();
                    m.Pop();
                    break;
                case DungeonDetail.Rope:
                    m.Push(0, 0, 0.24, H(1) * 360);
                    for (int i = 0; i < 5; i++)
                    {
                        double r = 0.148 + 0.025 * H(i + 2) - (i == 4 ? 0.035 : 0), y = 0.02 + i * 0.03, ox = 0.02 * (H(i + 9) - 0.5);
                        m.Ring("corde", ox, y, 0.02 * (H(i + 5) - 0.5), r, 0.017, 18, 5);
                    }
                    m.Rod("corde", 6, 5, t => new P(0.15 + 0.04 * Math.Sin(t * 3), 0.14 * (1 - t) + 0.015, -0.02 - 0.16 * t), _ => (0.016, 0.016), up);
                    m.Pop();
                    break;
                case DungeonDetail.Helmet:   // le casque de cuir d'un mineur, sa bougie collée à l'avant
                    m.Push(0, 0, 0.21, 160 + 40 * H(1), 0, 6);
                    m.Lathe("cuir", 14, false, (0.17, 0.012), (0.172, 0.02), (0.128, 0.034), (0.122, 0.08), (0.09, 0.145), (0.04, 0.17), (0, 0.175));
                    m.Lathe("suie", 14, false, (0.125, 0.012), (0, 0.013));
                    m.Ring("fer", 0, 0.045, 0, 0.127, 0.006, 16, 4);
                    m.Stick("creme", new P(0, 0.09, -0.125), new P(0, 0.16, -0.13), 0.015, 0.012, 6);
                    m.Pop();
                    break;
                case DungeonDetail.Sack:
                    for (int i = 0; i < 2 + (int)(H(1) * 1.99); i++)
                    {
                        double x = i == 2 ? 0.02 : (i - 0.5) * 0.38, y = i == 2 ? 0.26 : 0, s = 0.9 + 0.2 * H(i);
                        m.Push(i == 2 ? -0.2 : x, i == 2 ? 0.36 : y, 0.23, i == 2 ? 86 : H(i + 3) * 40, i == 2 ? 78 : -4, 0, s);
                        m.Surface("cuir", 12, 7, (u, v) =>
                        {
                            double a = (u >= 1 ? 0 : u) * 2 * Math.PI, swell = Math.Pow(Math.Sin(Math.PI * Math.Min(1, 0.12 + v * 0.8)), 0.6);
                            double r = v <= 0 || v >= 1 ? 0 : 0.185 * swell * (1 + 0.05 * Math.Sin(a * 3 + variant) + 0.03 * Math.Sin(a * 7 + v * 9));
                            return new P(r * Math.Sin(a), 0.42 * v - 0.02 * Math.Sin(v * Math.PI), r * 0.82 * Math.Cos(a));
                        }, true);
                        m.Ring("corde", 0, 0.375, 0, 0.055, 0.012, 9, 4);
                        m.Lathe("cuir", 9, false, (0.045, 0.375), (0.085, 0.45), (0.03, 0.43), (0, 0.41));
                        m.Pop();
                    }
                    break;
                case DungeonDetail.OreBasket:
                    m.Push(0, 0, 0.235);
                    m.Lathe("osier", 14, false, (0, 0), (0.15, 0), (0.18, 0.13), (0.205, 0.27), (0.215, 0.285), (0.19, 0.28), (0.17, 0.22), (0, 0.22));
                    m.Ring("osier", 0, 0.28, 0, 0.202, 0.014, 16, 5);
                    for (int i = 0; i < 7; i++)
                    {
                        double a = i * 2.4, r = i == 0 ? 0 : 0.1, k = 0.05 + 0.025 * H(i);
                        m.Rock(i % 3 == 0 ? "minerai_cuivre" : i % 3 == 1 ? "minerai_fer" : "pierre_sombre", r * Math.Cos(a), 0.27 + (i == 0 ? 0.05 : 0), r * Math.Sin(a), k, k * 0.8, k, i + variant, 0.25, 6);
                    }
                    m.Pop();
                    break;
                case DungeonDetail.Planks:
                    for (int i = 0; i < 5; i++)
                    {
                        m.Push(0.06 * (H(i) - 0.5), (i < 3 ? 0 : 0.055) + 0.002, 0.1 + (i % 3) * 0.1 + (i >= 3 ? 0.05 : 0), (H(i + 4) - 0.5) * 7);
                        m.Beveled(i % 2 == 0 ? "poutre" : "bois_sombre", 0, 0, 0, 1.3 - 0.25 * H(i + 7), 0.05, 0.088, 0.006);
                        m.Pop();
                    }
                    break;
                case DungeonDetail.Keg:
                {
                    bool lying = H(2) > 0.72;
                    m.Push(0, lying ? 0.17 : 0, 0.25, lying ? 82 : H(3) * 90, lying ? 90 : 0);
                    if (lying) m.Push(0, -0.24, 0);
                    m.Lathe("bois_sombre", 14, false, (0.142, 0), (0.172, 0.12), (0.185, 0.24), (0.172, 0.36), (0.142, 0.48), (0.13, 0.48), (0.128, 0.455), (0, 0.455));
                    foreach (double y in new[] { 0.035, 0.13, 0.35, 0.445 })
                    {
                        double r = 0.148 + 0.038 * Math.Sin(Math.PI * y / 0.48);
                        m.Lathe("fer", 14, true, (r - 0.002, y - 0.014), (r + 0.005, y - 0.012), (r + 0.005, y + 0.012), (r - 0.002, y + 0.014));
                    }
                    if (lying) m.Pop();
                    m.Pop();
                    break;
                }
                case DungeonDetail.Mushrooms:
                {
                    int n = 6 + (int)(H(1) * 5);
                    for (int i = 0; i < n; i++)
                    {
                        double x = (H(i + 20) - 0.5) * 0.56, z = 0.08 + 0.29 * H(i + 40), k = 0.55 + 0.75 * H(i + 60), h = (0.07 + 0.13 * H(i + 80)) * k, cap = 0.052 * k;
                        m.Push(x, 0, z, H(i) * 360, 9 * H(i + 3));
                        m.Rod("creme", 2, 5, t => new P(0.01 * Math.Sin(t * 3), h * t, 0), t => (0.013 * k * (1.2 - 0.4 * t), 0.013 * k * (1.2 - 0.4 * t)), new P(1, 0, 0));
                        m.Shine = 0.2;
                        m.Lathe(variant % 2 == 0 ? "eclat" : "verre_vert", 9, false, (0.004, h * 0.96), (cap * 1.02, h * 0.93), (cap, h * 0.99), (cap * 0.72, h + cap * 0.5), (0, h + cap * 0.72));
                        m.Shine = 0;
                        m.Pop();
                    }
                    break;
                }
                case DungeonDetail.Pebbles:
                    for (int i = 0; i < 13; i++)
                    {
                        double z = 0.075 + 0.6 * Sq(H(i + 20)), k = (0.022 + 0.05 * H(i + 3)) * (1 - 0.5 * z);
                        m.Rock(H(i + 9) > 0.55 ? "pierre" : "pierre_sombre", (H(i + 40) - 0.5) * 0.92, k * 0.45, z, k * 1.15, k * 0.8, k, i + variant * 3, 0.24, 6, 0);
                    }
                    break;
                case DungeonDetail.Bones:
                    for (int i = 0; i < 6; i++)
                    {
                        m.Push((H(i) - 0.5) * 0.6, 0.018, 0.15 + 0.4 * H(i + 10), H(i + 20) * 180);
                        Bone(m, 0.13 + 0.12 * H(i + 30));
                        m.Pop();
                    }
                    m.Push(0.05, 0.0, 0.2, 30 + 200 * H(5));   // une cage de côtes à plat
                    for (int i = 0; i < 4; i++)
                        m.Rod("os", 6, 4, t => new P((i - 1.5) * 0.045, 0.012 + 0.075 * Math.Sin(Math.PI * t), 0.11 * Math.Cos(Math.PI * t)), _ => (0.006, 0.005), new P(1, 0, 0));
                    m.Pop();
                    break;
                case DungeonDetail.Skulls:
                    for (int i = 0; i < 4; i++)
                    {
                        double x = i == 3 ? 0.02 : (i - 1) * 0.185, y = i == 3 ? 0.145 : 0, z = 0.13 + (i == 3 ? 0.02 : 0.05 * H(i));
                        m.Push(x, y, z, (H(i + 4) - 0.5) * 70, 0, (H(i + 7) - 0.5) * 14);
                        Skull(m);
                        m.Pop();
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        m.Push((i - 1) * 0.14, 0.018, 0.33, 70 + 40 * H(i + 12));
                        Bone(m, 0.24);
                        m.Pop();
                    }
                    break;
                case DungeonDetail.Candles:
                    m.Push(0, 0, 0.2);
                    DungeonShapes.Candles(m, variant, 6);
                    m.Pop();
                    break;
                case DungeonDetail.Urn:
                    m.Push(0, 0, 0.23, H(1) * 360);
                    m.Lathe(H(2) > 0.5 ? "terre_cuite" : "pierre", 14, false, (0, 0), (0.09, 0), (0.095, 0.02), (0.07, 0.045), (0.165, 0.2), (0.175, 0.29), (0.12, 0.41), (0.075, 0.45), (0.1, 0.48), (0.095, 0.49), (0.06, 0.46), (0, 0.45));
                    m.Lathe(H(2) > 0.5 ? "terre_cuite" : "pierre", 12, false, (0.098, 0.488), (0.09, 0.51), (0.03, 0.535), (0.028, 0.555), (0, 0.565));
                    m.Ring("pierre_sombre", 0, 0.3, 0, 0.173, 0.007, 16, 4);
                    m.Pop();
                    break;
                case DungeonDetail.BrokenUrn:
                    m.Push(-0.14, 0.165, 0.2, 72 + 26 * H(1), 94);
                    m.Lathe("terre_cuite", 13, false, (0, -0.02), (0.08, -0.02), (0.135, 0.08), (0.145, 0.17), (0.1, 0.27), (0.092, 0.27), (0.132, 0.17), (0.12, 0.09), (0, 0.0));
                    m.Pop();
                    for (int i = 0; i < 6; i++)
                    {
                        m.Push((H(i) - 0.35) * 0.5, 0.012, 0.09 + 0.3 * H(i + 5), H(i + 9) * 360, 0, 12 * (H(i + 2) - 0.5));
                        m.Plate("terre_cuite", 0.012, (-0.045, -0.02), (0.03, -0.04), (0.055, 0.02), (-0.01, 0.05));
                        m.Pop();
                    }
                    m.Push(0.2, 0, 0.21);
                    m.Lathe("charbon", 9, false, (0.13, 0.001), (0.07, 0.022), (0, 0.03));   // les cendres
                    m.Pop();
                    break;
                case DungeonDetail.Books:
                    for (int i = 0; i < 3; i++)
                    {
                        double y = i * 0.048;
                        m.Push(0.02 * (H(i) - 0.5), y, 0.2, (H(i + 4) - 0.5) * 60);
                        string cover = i == 0 ? "cuir" : i == 1 ? "velours" : "laine";
                        m.Beveled(cover, 0, 0, 0, 0.2, 0.007, 0.27, 0.002);
                        m.Beveled("parchemin", 0.004, 0.007, 0, 0.184, 0.034, 0.254, 0.002);
                        m.Beveled(cover, 0, 0.04, 0, 0.2, 0.007, 0.27, 0.002);
                        m.Beveled(cover, -0.1, 0.002, 0, 0.012, 0.044, 0.27, 0.005);
                        m.Pop();
                    }
                    m.Push(0.02, 0.145, 0.2, 20);
                    m.Rod("parchemin", 1, 8, t => new P((t - 0.5) * 0.24, 0.016, 0), _ => (0.016, 0.016), up);
                    m.Pop();
                    break;
                case DungeonDetail.Bottles:
                    for (int i = 0; i < 4; i++)
                    {
                        bool down = i == 3;
                        string glass = i % 2 == 0 ? "verre_vert" : i == 1 ? "verre_ambre" : "verre_gris";
                        double s = 0.85 + 0.3 * H(i + 2);
                        m.Push(down ? -0.14 : (i - 1) * 0.16, down ? 0.042 * s : 0, down ? 0.3 : 0.08 + 0.1 * H(i), down ? 84 + 12 * H(8) : H(i + 5) * 360, down ? 90 : 0);
                        m.Lathe(glass, 10, false, (0, 0), (0.038 * s, 0), (0.042 * s, 0.01), (0.042 * s, 0.13 * s), (0.016, 0.19 * s), (0.015, 0.25 * s), (0.02, 0.255 * s), (0.02, 0.268 * s), (0, 0.268 * s));
                        if (H(i + 8) > 0.4) m.Lathe("liege", 7, true, (0.013, 0.262 * s), (0.013, 0.29 * s), (0, 0.29 * s));
                        m.Pop();
                    }
                    break;
                case DungeonDetail.SmallCrate:
                    m.Push(0, 0, 0.23, (H(1) - 0.5) * 8);
                    m.Beveled("planches", 0, 0.012, 0, 0.5, 0.31, 0.36, 0.008);
                    foreach (int s in new[] { -1, 1 })
                    {
                        foreach (int t in new[] { -1, 1 }) m.Beveled("bois_sombre", s * 0.235, 0, t * 0.17, 0.045, 0.335, 0.045, 0.006);
                        m.Beveled("bois_sombre", 0, 0.028, s * 0.186, 0.43, 0.05, 0.016, 0.004);
                        m.Beveled("bois_sombre", 0, 0.255, s * 0.186, 0.43, 0.05, 0.016, 0.004);
                    }
                    m.Push(0.03, 0.332, 0, 9);
                    m.Beveled("planches", 0, 0, 0, 0.51, 0.02, 0.17, 0.005);
                    m.Pop();
                    m.Pop();
                    break;
                case DungeonDetail.Pipe:
                    m.Push(0, 0.115, 0.15, 90 + 6 * (H(1) - 0.5), 90);
                    m.Lathe("terre_cuite", 14, false, (0.088, -0.5), (0.105, -0.5), (0.105, -0.05), (0.09, -0.04), (0.09, 0.3 + 0.12 * H(2)), (0.074, 0.3 + 0.12 * H(2)), (0.072, -0.45));
                    m.Pop();
                    m.Rock("terre_cuite", 0.45, 0.03, 0.12, 0.06, 0.04, 0.05, variant, 0.3, 6, 0);
                    break;
                case DungeonDetail.Shards:
                    for (int i = 0; i < 6; i++)
                    {
                        double a = (i - 2.5) * 22 + 10 * (H(i) - 0.5), h = (i % 2 == 0 ? 0.34 : 0.2) * (0.75 + 0.6 * H(i + 4)), r = 0.028 + 0.026 * H(i + 7);
                        m.Push((i - 2.5) * 0.085, -0.02, 0.13 + 0.09 * (i % 2), H(i) * 60, 12 + 14 * H(i + 2), -a * 0.55);
                        m.Shine = 0.1;
                        m.Lathe("fleur", 6, true, (r * 0.75, 0), (r, h * 0.35), (r * 0.9, h * 0.72), (0, h));
                        m.Shine = 0;
                        m.Pop();
                    }
                    for (int i = 0; i < 5; i++) m.Rock("pierre_sombre", (i - 2) * 0.11, 0.02, 0.13 + 0.07 * H(i), 0.07, 0.04, 0.06, i + variant, 0.25, 6, 0);
                    break;
                case DungeonDetail.RuneStone:
                    m.Push(0, 0, 0.17, (H(1) - 0.5) * 14, -7);
                    m.Beveled("pierre_sombre", 0, 0, 0, 0.36, 0.52 + 0.12 * H(2), 0.15, 0.035, 0.72);
                    m.Shine = 0.3;
                    m.Push(0, 0.3, 0.063, 0, 90);
                    DungeonShapes.Rune(m, variant, 0, 0.0015, 0, 0.08, 0.013);
                    m.Pop();
                    m.Shine = 0;
                    m.Pop();
                    break;
                case DungeonDetail.Feathers:
                    for (int i = 0; i < 5; i++)
                    {
                        m.Push((H(i) - 0.5) * 0.5, 0.012 + 0.006 * i, 0.15 + 0.46 * H(i + 6), H(i + 12) * 360);
                        double l = 0.13 + 0.09 * H(i + 3);
                        m.Surface(i % 2 == 0 ? "charbon" : "lin", 2, 6, (u, v) => new P((u - 0.5) * 0.05 * Math.Sin(Math.PI * Math.Min(1, 0.1 + v)), 0.018 * Math.Sin(v * Math.PI) + 0.006 * Math.Abs(u - 0.5), (v - 0.5) * l), false);
                        m.Stick("os", new P(0, 0.002, -l * 0.62), new P(0, 0.003, l * 0.4), 0.0025, 0.001, 4);
                        m.Pop();
                    }
                    break;
                case DungeonDetail.Net:
                    // Un filet en tas, ses mailles et ses flotteurs de liège.
                    m.Surface("osier", 14, 7, (u, v) =>
                    {
                        double a = (u >= 1 ? 0 : u) * 2 * Math.PI, r = v >= 1 ? 0 : (1 - v) * (0.9 + 0.14 * Math.Sin(a * 3 + variant) + 0.07 * Math.Sin(a * 7));
                        return new P(0.48 * r * Math.Sin(a), 0.3 * Math.Pow(v, 0.8) * (1 + 0.12 * Math.Sin(a * 5 + v * 7)), 0.235 + 0.21 * r * Math.Cos(a));
                    }, true, true);
                    for (int i = 0; i < 4; i++)
                        m.Rod("corde", 10, 4, t => new P((t - 0.5) * 0.9, 0.03 + 0.28 * Math.Sin(Math.PI * t) * (0.65 + 0.35 * H(i)), 0.09 + 0.085 * i + 0.04 * Math.Sin(t * 8 + i)), _ => (0.007, 0.007), up);
                    for (int i = 0; i < 5; i++)
                        m.Ball("liege", (H(i) - 0.5) * 0.7, 0.08 + 0.14 * H(i + 3), 0.33 + 0.05 * H(i + 6), 0.034, 0.028, 0.034, 7);
                    break;
                case DungeonDetail.Shells:
                    for (int i = 0; i < 7; i++) DungeonShapes.Shell(m, (H(i) - 0.5) * 0.9, 0.08 + 0.72 * H(i + 8), 0.035 + 0.035 * H(i + 16), H(i + 4) * 360);
                    m.Push(0.1 - 0.3 * H(1), 0.014, 0.3 + 0.2 * H(2), H(3) * 72);   // une étoile de mer
                    for (int i = 0; i < 5; i++)
                    {
                        double a = i * 2 * Math.PI / 5;
                        m.Rod("terre_cuite", 3, 5, t => new P(Math.Sin(a) * 0.075 * t, 0, Math.Cos(a) * 0.075 * t), t => (0.019 * (1.05 - 0.85 * t), 0.012 * (1.05 - 0.7 * t)), up);
                    }
                    m.Pop();
                    DungeonShapes.Weed(m, 0.2 * H(5), 0.35, 0.26, variant);
                    break;
                case DungeonDetail.Driftwood:
                    m.Rod("bois_clair", 9, 6, t => new P((t - 0.5) * 1.15, 0.05 + 0.05 * Math.Sin(t * 6 + variant), 0.17 + 0.06 * Math.Sin(t * 4)), t => (0.052 * (1.1 - 0.75 * t), 0.045 * (1.1 - 0.7 * t)), up);
                    m.Rod("bois_clair", 5, 5, t => new P(-0.1 + 0.24 * t, 0.07 + 0.15 * t, 0.17 + 0.1 * t * t), t => (0.024 * (1.15 - t), 0.022 * (1.15 - t)), new P(0, 0, 1));
                    m.Rod("bois_clair", 4, 5, t => new P(0.18 - 0.16 * t, 0.06 + 0.09 * t, 0.2 + 0.13 * t), t => (0.018 * (1.15 - t), 0.017 * (1.15 - t)), up);
                    break;
                default:
                    Cobweb(m, variant);
                    break;
            }
        }

        private static void Bone(StallMesh m, double length)
        {
            m.Rod("os", 4, 6, t => new P(0, 0, (t - 0.5) * length), t => (0.009 + 0.012 * Math.Pow(Math.Abs(2 * t - 1), 4), 0.009 + 0.006 * Math.Pow(Math.Abs(2 * t - 1), 4)), new P(0, 1, 0));
            foreach (int s in new[] { -1, 1 })
                foreach (int k in new[] { -1, 1 }) m.Ball("os", k * 0.011, 0, s * length * 0.5, 0.013, 0.012, 0.014, 5);
        }

        /// <summary>Un crâne posé sur sa mâchoire, face à +z.</summary>
        private static void Skull(StallMesh m)
        {
            m.Ball("os", 0, 0.092, -0.012, 0.064, 0.062, 0.082, 10);
            m.Beveled("os", 0, 0.012, 0.045, 0.074, 0.06, 0.05, 0.014, 0.95);
            foreach (int s in new[] { -1, 1 })
            {
                m.Ball("noir", s * 0.026, 0.083, 0.056, 0.0165, 0.0165, 0.014, 5);
                m.Ball("os", s * 0.045, 0.062, 0.04, 0.018, 0.012, 0.026, 6);
            }
            m.Push(0, 0.058, 0.0705);
            m.Plate("noir", 0.004, (-0.008, -0.008), (0.008, -0.008), (0, 0.012));
            m.Pop();
            for (int i = 0; i < 6; i++) m.Box("noir", (i - 2.5) * 0.0105, 0.026, 0.0702, 0.0018, 0.018, 0.002);
        }

        /// <summary>
        /// Une toile d'araignée tendue en travers d'un coin (l'origine est l'arête du coin, +z la bissectrice), du haut du mur vers le bas : des fils plats, sans
        /// transparence à trier.
        /// </summary>
        private static void Cobweb(StallMesh m, int variant)
        {
            const int spokes = 7, rings = 6;
            P Out(int i, double t)
            {
                // En éventail depuis l'arête, à 1,75 m : d'un mur à l'autre.
                double a = (i / (double)(spokes - 1) - 0.5) * 78 * Math.PI / 180, r = 0.72 * t * (0.86 + 0.14 * StallMesh.Hash(variant + i * 3.7));
                return new P(Math.Sin(a) * r, 1.78 - 0.62 * t * (0.45 + 0.55 * Math.Abs(Math.Cos(a * 1.4))), Math.Cos(a) * r);
            }
            void Thread(P a, P b, double w)
            {
                P side = P.Cross((b - a).Unit, new P(0, 0.35, 1).Unit).Unit * (w / 2), inside = (a + b) * 0.5;
                m.Facet("sucre", inside + new P(0, -0.35, -1), a - side, b - side, b + side, a + side);
                m.Facet("sucre", inside + new P(0, 0.35, 1), a - side, b - side, b + side, a + side);
            }
            for (int i = 0; i < spokes; i++) Thread(Out(i, 0.02), Out(i, 1), 0.0035);
            for (int k = 1; k <= rings; k++)
                for (int i = 0; i + 1 < spokes; i++)
                {
                    double t = k / (rings + 0.4);
                    if (StallMesh.Hash(variant * 3.1 + k * 7.7 + i * 1.9) < 0.1) continue;   // un fil rompu
                    P a = Out(i, t), b = Out(i + 1, t), mid = (a + b) * 0.5 + new P(0, -0.02 * t, 0) * 1 + (Out(3, 0) - (a + b) * 0.5) * 0.06;
                    Thread(a, mid, 0.0028);
                    Thread(mid, b, 0.0028);
                }
        }
    }
}
