using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;
using static EdS.Runtime.DungeonNoise;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : un renfoncement de la roche derrière le bord de l'aire : galerie bouchée, alcôve, bouche d'une porte. En mètres.</summary>
    internal readonly struct DungeonNiche
    {
        internal DungeonNiche(double x, double z, double ox, double oz, double half, double depth, double height, bool mouth, bool day)
        {
            X = x;
            Z = z;
            Ox = ox;
            Oz = oz;
            Half = half;
            Depth = depth;
            Height = height;
            Mouth = mouth;
            Day = day;
        }

        /// <summary>Le milieu de l'ouverture, sur le bord de l'aire, et le sens vers la roche.</summary>
        internal readonly double X, Z, Ox, Oz, Half, Depth, Height;
        /// <summary>Devant une porte : ni gravats ni barrage. <see cref="Day"/> : la porte mène dehors, le jour est au fond.</summary>
        internal readonly bool Mouth, Day;

        internal (double Across, double Along) Local(double x, double z) => ((x - X) * Math.Abs(Oz) + (z - Z) * Math.Abs(Ox), (x - X) * Ox + (z - Z) * Oz);

        /// <summary>Distance signée au renfoncement (négative dedans), sur le plan ou à la hauteur <paramref name="y"/>.</summary>
        internal double Distance(double x, double y, double z)
        {
            (double a, double l) = Local(x, z);
            double w = Half * (1 - 0.12 * Clamp01(l / Depth));
            double side = Math.Abs(a) - w, end = l - Depth, start = -1.5 - l;
            double top = y - Height + 0.35 * Height * (a / w) * (a / w);
            return Math.Max(Math.Max(side, top), Math.Max(end, start));
        }
    }

    /// <summary>V3.28.0 : le sol en un point : hauteur (m), et ce qu'il porte.</summary>
    internal struct DungeonGround
    {
        internal double Height, Wet, Dirt, Tint, Floor;
    }

    /// <summary>
    /// V3.28.0 : la forme d'un dessous : ses murs, sa voûte, son sol et ses détails. Une classe par façon de bâtir : la roche (mine, grottes), la
    /// maçonnerie (crypte, égouts), les prismes (galeries).
    /// </summary>
    internal abstract class DungeonForm
    {
        /// <summary>Jusqu'où la roche recule derrière le bord de l'aire (m), et le pas du sol (m).</summary>
        internal const double Reach = 6.0, FloorStep = 0.5;

        protected readonly DungeonPlan Plan;
        protected readonly IReadOnlyList<DungeonLamp> Lamps;
        internal readonly List<DungeonNiche> Niches = new List<DungeonNiche>();
        internal readonly DungeonWays Ways;
        protected DungeonDice Dice;

        protected DungeonForm(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps)
        {
            Plan = plan;
            Lamps = lamps;
            Ways = new DungeonWays(plan);
            Dice = new DungeonDice((int)Math.Round(plan.X1 * 31 + plan.Z1 * 17 + plan.Boxes.Count * 7 + plan.X * 3));
        }

        internal static DungeonForm Of(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps) => plan.Theme switch
        {
            DungeonTheme.Crypt => new DungeonMasonry(plan, lamps),
            DungeonTheme.Sewer => new DungeonMasonry(plan, lamps),
            DungeonTheme.Gallery => new DungeonPrisms(plan, lamps),
            _ => new DungeonRock(plan, lamps),
        };

        /// <summary>Murs, voûte et détails (le sol est fait par <see cref="Pave"/>).</summary>
        internal abstract void Raise(ShellBuilder b);

        /// <summary>Un pilier mince, seul.</summary>
        internal abstract void Pillar(ShellBuilder b, DungeonBox pillar);

        /// <summary>Hauteur de la voûte (m) au-dessus d'un point.</summary>
        internal abstract double Ceiling(double x, double z);

        /// <summary>Distance signée au mur (m), à hauteur d'homme : négative dans le vide, positive dans la roche.</summary>
        internal abstract double Wall(double x, double z);

        internal abstract DungeonGround Ground(double x, double z);

        /// <summary>Distance (m) à la roche la plus proche, sol compris : pour l'ombre de contact.</summary>
        internal virtual double Open(double x, double y, double z) => Math.Min(-Wall(x, z), Math.Min(Ceiling(x, z) - y, y - Math.Min(0, 0)));

        /// <summary>Le sol fait-il un trou ici (gouffre) ?</summary>
        protected bool Hole(double x, double z)
        {
            foreach (DungeonBox c in Plan.Chasms)
                if (c.Distance(x, z) < -1e-6) return true;
            return false;
        }

        /// <summary>Le sol, en carreaux de <see cref="FloorStep"/> m calés sur l'aire : les bords des bassins tombent juste.</summary>
        internal virtual void Pave(ShellBuilder b, bool paved)
        {
            int nx = (int)Math.Round((Plan.X1 - Plan.X0 + 2 * Reach) / FloorStep) + 1, nz = (int)Math.Round((Plan.Z1 - Plan.Z0 + 2 * Reach) / FloorStep) + 1;
            double ox = Plan.X0 - Reach, oz = Plan.Z0 - Reach;
            var ground = new DungeonGround[nx * nz];
            var wall = new double[nx * nz];
            for (int k = 0; k < nz; k++)
                for (int i = 0; i < nx; i++)
                {
                    double x = ox + i * FloorStep, z = oz + k * FloorStep;
                    wall[k * nx + i] = Wall(x, z);
                    if (wall[k * nx + i] < 1.4) ground[k * nx + i] = Ground(x, z);
                }
            var at = new int[nx * nz];
            for (int i = 0; i < at.Length; i++) at[i] = -1;
            int Vertex(int i, int k)
            {
                int n = k * nx + i;
                if (at[n] >= 0) return at[n];
                DungeonGround g = ground[n];
                double H(int a, int c)
                {
                    a = Math.Max(0, Math.Min(nx - 1, a));
                    c = Math.Max(0, Math.Min(nz - 1, c));
                    return wall[c * nx + a] < 1.4 ? ground[c * nx + a].Height : g.Height;
                }
                double sx = (H(i + 1, k) - H(i - 1, k)) / (2 * FloorStep), sz = (H(i, k + 1) - H(i, k - 1)) / (2 * FloorStep), l = Math.Sqrt(sx * sx + sz * sz + 1);
                double x = ox + i * FloorStep, z = oz + k * FloorStep;
                return at[n] = b.Add(new ShellVertex
                {
                    X = (float)x, Y = (float)g.Height, Z = (float)z, Nx = (float)(-sx / l), Ny = (float)(1 / l), Nz = (float)(-sz / l), Tx = paved ? 1 : 0, U = (float)x, V = (float)z,
                    Wet = (float)g.Wet, Dirt = (float)g.Dirt, Tint = (float)g.Tint, Floor = (float)g.Floor,
                });
            }
            for (int k = 0; k + 1 < nz; k++)
                for (int i = 0; i + 1 < nx; i++)
                {
                    double least = Math.Min(Math.Min(wall[k * nx + i], wall[k * nx + i + 1]), Math.Min(wall[(k + 1) * nx + i], wall[(k + 1) * nx + i + 1]));
                    double most = Math.Max(Math.Max(wall[k * nx + i], wall[k * nx + i + 1]), Math.Max(wall[(k + 1) * nx + i], wall[(k + 1) * nx + i + 1]));
                    if (least > 0.55 || most >= 1.4 || Hole(ox + (i + 0.5) * FloorStep, oz + (k + 0.5) * FloorStep)) continue;
                    int a = Vertex(i, k), c = Vertex(i + 1, k), d = Vertex(i + 1, k + 1), e = Vertex(i, k + 1);
                    if ((i + k) % 2 == 0) b.Quad(a, c, d, e);
                    else b.Quad(c, d, e, a);
                }
        }

        /// <summary>
        /// Le sol ne monte pas plus haut (m) : les marques des pièges et les dalles, à 1 ou 2 cm du sol du cœur, restent entières (relecture indépendante de
        /// la PR #448).
        /// </summary>
        public const double MostRise = 0.006;

        /// <summary>
        /// Relief de l'aire (m), quelques centimètres au plus : bosses molles, un peu creusé sur les chemins ; et le lit des eaux basses.
        /// </summary>
        protected double Relief(double x, double z, double force, double bed)
        {
            double h = force * (Cloud(x / 2.6, z / 2.6, 3, 71) - 0.45) - 0.018 * Ways.Wear(x, z);
            foreach (DungeonBox w in Plan.Waters)
            {
                double d = w.Distance(x, z);
                if (d < 0) return -bed * Clamp01(-d / 0.5);
            }
            return Math.Max(-0.045, Math.Min(MostRise, h));
        }

        protected double Water(double x, double z)
        {
            double best = 1e9;
            foreach (DungeonBox w in Plan.Waters) best = Math.Min(best, w.Distance(x, z));
            return best;
        }

        /// <summary>
        /// Les renfoncements : la bouche de chaque porte du bord, puis des galeries bouchées tous les <paramref name="spacing"/> m environ, jamais près
        /// d'une porte.
        /// </summary>
        protected void Dig(double spacing, double half, double deep, double height)
        {
            foreach (DungeonDoor d in Plan.Doors)
            {
                double x = d.X + d.OutX * d.ToEdge, z = d.Z + d.OutZ * d.ToEdge;
                bool shaft = d.Door.Kind == DoorKind.Shaft;
                if (d.Door.Outside) Niches.Add(new DungeonNiche(x, z, d.OutX, d.OutZ, 2.4, 5.4, 3.7, true, true));
                else if (d.Door.Water != null) Niches.Add(new DungeonNiche(x, z, d.OutX, d.OutZ, 2.6, 2.2, 3.4, true, false));
                else Niches.Add(new DungeonNiche(x, z, d.OutX, d.OutZ, 2.7, 2.8, shaft ? 6.4 : 4.0, true, false));
            }
            foreach (DungeonEdge e in Plan.Edges)
            {
                if (!e.Outer || e.Length < 2 * half + 3) continue;
                int n = Math.Max(1, (int)Math.Round(e.Length / spacing));
                for (int i = 0; i < n; i++)
                {
                    double along = (i + 0.5 + 0.28 * (Dice.Next() - 0.5)) * e.Length / n;
                    along = Math.Max(half + 1.2, Math.Min(e.Length - half - 1.2, along));
                    (double x, double z) = e.At(along);
                    double w = half * Dice.Between(0.8, 1.25), depth = deep * Dice.Between(0.65, 1.0), h = height * Dice.Between(0.85, 1.15);
                    if (Niches.Any(o => Far(o.X, o.Z, x, z) < o.Half + w + 2.2)) continue;
                    if (Lamps.Any(l => l.Mounted && Far(l.X, l.Z, x, z) < w + 0.9)) continue;
                    Niches.Add(new DungeonNiche(x, z, -e.Nx, -e.Nz, w, depth, h, false, false));
                }
            }
        }

        protected static double Far(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

        // --- Pièces -------------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Une poutre de (ax, ay, az) à (bx, by, bz), de section <paramref name="wide"/> × <paramref name="high"/>, un peu irrégulière. <paramref name="wood"/> : 1
        /// bois, 0 la matière du mur.
        /// </summary>
        protected void Beam(ShellBuilder b, double ax, double ay, double az, double bx, double by, double bz, double wide, double high, float wood = 1, float dirt = 0.2f, float glow = 0)
        {
            double dx = bx - ax, dy = by - ay, dz = bz - az, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 0.02) return;
            dx /= l;
            dy /= l;
            dz /= l;
            // Côté : horizontal si possible ; dessus : à l'équerre des deux.
            double sx = dz, sy = 0, sz = -dx, sl = Math.Sqrt(sx * sx + sz * sz);
            if (sl < 1e-3) { sx = 1; sz = 0; sl = 1; }
            sx /= sl;
            sz /= sl;
            double ux = sy * dz - sz * dy, uy = sz * dx - sx * dz, uz = sx * dy - sy * dx;
            int n = Math.Max(1, (int)Math.Ceiling(l / 1.3));
            float tint = (float)(Dice.Next() * 2 - 1), shift = (float)(Dice.Next() * 7);
            var corner = new (double S, double U)[] { (-1, -1), (1, -1), (1, 1), (-1, 1) };
            var grow = new double[n + 1];
            for (int i = 0; i <= n; i++) grow[i] = 1 + 0.10 * (Dice.Next() - 0.5);
            if (wood >= 1 && Math.Min(wide, high) > 0.1)   // une planche garde ses quatre faces
            {
                Hewn(b, new[] { (ax, ay, az), (dx, dy, dz), (sx, sy, sz), (ux, uy, uz) }, l, wide, high, grow, dirt, tint, shift);
                return;
            }
            for (int f = 0; f < 4; f++)
            {
                (double s0, double u0) = corner[f];
                (double s1, double u1) = corner[(f + 1) % 4];
                double nx = sx * (s0 + s1) / 2 + ux * (u0 + u1) / 2, ny = sy * (s0 + s1) / 2 + uy * (u0 + u1) / 2, nz = sz * (s0 + s1) / 2 + uz * (u0 + u1) / 2;
                int before = -1, beforeB = -1;
                for (int i = 0; i <= n; i++)
                {
                    double t = l * i / n;
                    int P(double s, double u, double v) => b.Add(new ShellVertex
                    {
                        X = (float)(ax + dx * t + (sx * s * wide + ux * u * high) / 2 * grow[i]), Y = (float)(ay + dy * t + (sy * s * wide + uy * u * high) / 2 * grow[i]),
                        Z = (float)(az + dz * t + (sz * s * wide + uz * u * high) / 2 * grow[i]), Nx = (float)nx, Ny = (float)ny, Nz = (float)nz, Tx = (float)dx, Ty = (float)dy, Tz = (float)dz,
                        U = (float)(t + shift), V = (float)(v + f * 0.31 + shift), Wood = wood, Dirt = dirt, Tint = tint, Glow = glow,
                    });
                    int p = P(s0, u0, 0), q = P(s1, u1, f % 2 == 0 ? wide : high);
                    if (i > 0) b.Quad(before, p, q, beforeB);
                    before = p;
                    beforeB = q;
                }
            }
            for (int end = 0; end < 2; end++)
            {
                double t = end * l, g = grow[end * n], way = end == 0 ? -1 : 1;
                var c = new int[4];
                for (int k = 0; k < 4; k++)
                    c[k] = b.Add(new ShellVertex
                    {
                        X = (float)(ax + dx * t + (sx * corner[k].S * wide + ux * corner[k].U * high) / 2 * g), Y = (float)(ay + dy * t + (sy * corner[k].S * wide + uy * corner[k].U * high) / 2 * g),
                        Z = (float)(az + dz * t + (sz * corner[k].S * wide + uz * corner[k].U * high) / 2 * g), Nx = (float)(dx * way), Ny = (float)(dy * way), Nz = (float)(dz * way),
                        Tx = (float)sx, Ty = (float)sy, Tz = (float)sz, U = (float)(corner[k].S * wide / 2 + shift), V = (float)(corner[k].U * high / 2), Wood = wood, Dirt = dirt + 0.2f, Tint = tint - 0.3f, Glow = glow,
                    });
                b.Quad(c[0], c[1], c[2], c[3]);
            }
        }

        /// <summary>
        /// V3.28.2 : une pièce de bois équarrie. Ses arêtes sont abattues, d'une largeur qui change le long du fil, et plus claires, là où les mains et les outils
        /// passent ; ses bouts s'arrondissent et s'assombrissent. <paramref name="frame"/> : départ, sens, côté, dessus.
        /// </summary>
        private void Hewn(ShellBuilder b, (double X, double Y, double Z)[] frame, double length, double wide, double high, double[] grow, float dirt, float tint, float shift)
        {
            int n = grow.Length - 1;
            double thin = Math.Min(wide, high), most = Math.Min(0.034, 0.17 * thin);
            (double X, double Y, double Z) from = frame[0], d = frame[1], s = frame[2], u = frame[3];
            // Anneaux : les bouts (rentrés d'un chanfrein), puis les coupes du milieu.
            bool blunt = thin > 0.12;
            int seed = (int)(shift * 1e5);   // pas un tirage de Dice : la suite du lieu reste où elle était
            var rings = new List<(double T, double Grow, double Worn)>();
            for (int i = 0; i <= n; i++)
            {
                double worn = most * (0.55 + 0.9 * Hash(i, seed, 0, 7)), t = length * i / n;
                if (i == 0 && blunt) rings.Add((0, grow[0] * (1 - 1.5 * most / thin), worn));
                rings.Add((blunt && i == 0 ? most : blunt && i == n ? length - most : t, grow[i], worn));
                if (i == n && blunt) rings.Add((length, grow[n] * (1 - 1.5 * most / thin), worn));
            }
            double hw = wide / 2, hh = high / 2;
            // Huit côtés : face, arête, face… ; chacun va d'un coin abattu au suivant.
            (double S, double U)[] Section(double g, double w) => new[]
            {
                (-hw * g + w, -hh * g), (hw * g - w, -hh * g), (hw * g, -hh * g + w), (hw * g, hh * g - w), (hw * g - w, hh * g), (-hw * g + w, hh * g), (-hw * g, hh * g - w), (-hw * g, -hh * g + w),
            };
            var sections = rings.Select(r => Section(r.Grow, Math.Min(r.Worn, 0.4 * thin * r.Grow))).ToArray();
            var faces = new (double S, double U)[] { (0, -1), (0.7071, -0.7071), (1, 0), (0.7071, 0.7071), (0, 1), (-0.7071, 0.7071), (-1, 0), (-0.7071, -0.7071) };
            double across = 0;
            for (int f = 0; f < 8; f++)
            {
                bool edge = f % 2 == 1;
                double span = edge ? most * 1.4 : f % 4 == 0 ? wide : high;
                double nx = s.X * faces[f].S + u.X * faces[f].U, ny = s.Y * faces[f].S + u.Y * faces[f].U, nz = s.Z * faces[f].S + u.Z * faces[f].U;
                int before = -1, beforeB = -1;
                for (int i = 0; i < rings.Count; i++)
                {
                    bool tip = blunt && (i == 0 || i == rings.Count - 1);
                    int P((double S, double U) at, double v) => b.Add(new ShellVertex
                    {
                        X = (float)(from.X + d.X * rings[i].T + s.X * at.S + u.X * at.U), Y = (float)(from.Y + d.Y * rings[i].T + s.Y * at.S + u.Y * at.U), Z = (float)(from.Z + d.Z * rings[i].T + s.Z * at.S + u.Z * at.U),
                        Nx = (float)nx, Ny = (float)ny, Nz = (float)nz, Tx = (float)d.X, Ty = (float)d.Y, Tz = (float)d.Z, U = (float)(rings[i].T + shift), V = (float)(v + f * 0.155 + shift), Wood = 1,
                        Dirt = tip ? dirt + 0.25f : dirt, Tint = edge ? tint * 0.5f + 0.75f : tint,
                    });
                    int p = P(sections[i][f], across), q = P(sections[i][(f + 1) % 8], across + span);
                    if (i > 0) b.Quad(before, p, q, beforeB);
                    before = p;
                    beforeB = q;
                }
                across += span;
            }
            for (int end = 0; end < 2; end++)
            {
                int ring = end == 0 ? 0 : rings.Count - 1, way = end == 0 ? -1 : 1;
                double t = rings[ring].T;
                var c = new int[8];
                for (int k = 0; k < 8; k++)
                {
                    (double S, double U) at = sections[ring][k];
                    c[k] = b.Add(new ShellVertex
                    {
                        X = (float)(from.X + d.X * t + s.X * at.S + u.X * at.U), Y = (float)(from.Y + d.Y * t + s.Y * at.S + u.Y * at.U), Z = (float)(from.Z + d.Z * t + s.Z * at.S + u.Z * at.U),
                        Nx = (float)(d.X * way), Ny = (float)(d.Y * way), Nz = (float)(d.Z * way), Tx = (float)s.X, Ty = (float)s.Y, Tz = (float)s.Z, U = (float)(at.S * 0.5 + shift), V = (float)at.U, Wood = 1,
                        Dirt = dirt + 0.3f, Tint = tint - 0.4f,
                    });
                }
                for (int k = 1; k < 7; k++) b.Triangle(c[0], c[k], c[k + 1]);
            }
        }

        /// <summary>Un bloc de roche (vingt faces, bosselé), à moitié posé dans le sol.</summary>
        protected void Boulder(ShellBuilder b, double x, double y, double z, double radius, double flat, float dirt = 0.25f, float wet = 0, float floor = 0)
        {
            int seed = (int)(Dice.Next() * 1e6);
            double turn = Dice.Next() * 6.28;
            var at = new int[Icosa.Length];
            var p = new (double X, double Y, double Z)[Icosa.Length];
            for (int i = 0; i < Icosa.Length; i++)
            {
                (double ix, double iy, double iz) = Icosa[i];
                double r = radius * (0.72 + 0.5 * Hash(i, seed, 0, 5));
                double c = Math.Cos(turn), s = Math.Sin(turn);
                p[i] = ((ix * c - iz * s) * r * 1.15, iy * r * flat, (ix * s + iz * c) * r);
            }
            float tint = (float)(Dice.Next() * 2 - 1);
            for (int i = 0; i < p.Length; i++)
            {
                double l = Math.Sqrt(p[i].X * p[i].X + p[i].Y * p[i].Y / (flat * flat) + p[i].Z * p[i].Z);
                at[i] = b.Add(new ShellVertex
                {
                    X = (float)(x + p[i].X), Y = (float)(y + p[i].Y), Z = (float)(z + p[i].Z), Nx = (float)(p[i].X / l), Ny = (float)(p[i].Y / flat / l), Nz = (float)(p[i].Z / l), Dirt = dirt, Wet = wet,
                    Tint = tint, Floor = floor,
                });
            }
            for (int f = 0; f < IcosaFaces.Length; f += 3) b.Triangle(at[IcosaFaces[f]], at[IcosaFaces[f + 1]], at[IcosaFaces[f + 2]]);
        }

        private const double G = 0.5257311121, K = 0.8506508084;
        private static readonly (double, double, double)[] Icosa =
        {
            (-G, K, 0), (G, K, 0), (-G, -K, 0), (G, -K, 0), (0, -G, K), (0, G, K), (0, -G, -K), (0, G, -K), (K, 0, -G), (K, 0, G), (-K, 0, -G), (-K, 0, G),
        };
        private static readonly int[] IcosaFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        /// <summary>
        /// Une forme tournée autour de la verticale (stalactite, stalagmite, colonne, balustre) : anneaux (hauteur, rayon), de bas en haut.
        /// <paramref name="ragged"/> : bosses (part du rayon) ; <paramref name="square"/> : carrée (plinthe, tailloir).
        /// </summary>
        protected void Lathe(ShellBuilder b, double x, double z, IReadOnlyList<(double Y, double R)> rings, int sides, double ragged, bool carved, ShellVertex look, double leanX = 0, double leanZ = 0,
            bool closed = false, double turn = 0)
        {
            int seed = (int)(Dice.Next() * 1e6);
            double y0 = rings[0].Y, y1 = rings[rings.Count - 1].Y, span = Math.Max(1e-3, y1 - y0);
            var rows = new int[rings.Count, sides + 1];
            double along = 0;
            for (int r = 0; r < rings.Count; r++)
            {
                (double y, double radius) = rings[r];
                (double yb, double rb) = rings[Math.Max(0, r - 1)];
                (double ya, double ra) = rings[Math.Min(rings.Count - 1, r + 1)];
                if (r > 0) along += Math.Sqrt((y - yb) * (y - yb) + (radius - rb) * (radius - rb));
                double slope = -(ra - rb) / Math.Max(1e-3, ya - yb), l = Math.Sqrt(1 + slope * slope), t = (y - y0) / span;
                for (int s = 0; s <= sides; s++)
                {
                    double a = turn + s % sides * 2 * Math.PI / sides, c = Math.Cos(a), q = Math.Sin(a);
                    double bump = ragged > 0 ? 1 + ragged * (2 * Hash(s % sides, r, seed, 3) - 1) + 0.6 * ragged * (2 * Hash(s % sides, 0, seed, 9) - 1) : 1;
                    ShellVertex v = look;
                    v.X = (float)(x + c * radius * bump + leanX * t * t);
                    v.Y = (float)y;
                    v.Z = (float)(z + q * radius * bump + leanZ * t * t);
                    v.Nx = (float)(c / l);
                    v.Ny = (float)(slope / l);
                    v.Nz = (float)(q / l);
                    if (carved)
                    {
                        v.Tx = (float)-q;
                        v.Tz = (float)c;
                        v.U = (float)(s * 2 * Math.PI * Math.Max(0.3, rings[rings.Count / 2].R) / sides);
                        v.V = (float)(y0 + along);
                    }
                    rows[r, s] = b.Add(v);
                    if (r > 0 && s > 0) b.Quad(rows[r - 1, s - 1], rows[r, s - 1], rows[r, s], rows[r - 1, s]);
                }
            }
            if (!closed) return;
            foreach (int r in new[] { 0, rings.Count - 1 })
            {
                ShellVertex v = look;
                v.X = (float)(x + (r == 0 ? 0 : leanX));
                v.Y = (float)rings[r].Y;
                v.Z = (float)(z + (r == 0 ? 0 : leanZ));
                v.Ny = r == 0 ? -1 : 1;
                int middle = b.Add(v);
                for (int s = 0; s < sides; s++) b.Triangle(middle, rows[r, s], rows[r, s + 1]);
            }
        }

        /// <summary>Une stalactite (vers le bas) ou une stalagmite : un cône effilé, bosselé, un peu courbé.</summary>
        protected void Spike(ShellBuilder b, double x, double y, double z, double radius, double length, bool down, float wet, float tint)
        {
            var rings = new List<(double, double)>();
            const int n = 4;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, r = radius * (Math.Pow(1 - t, 1.25) * 0.94 + 0.05);
                rings.Add((down ? y - length * t : y + length * t, r));
            }
            if (down) rings.Reverse();
            double lean = length * 0.05;
            Lathe(b, x, z, rings, radius < 0.16 ? 5 : 7, 0.13, false, new ShellVertex { Wet = wet, Tint = tint, Dirt = 0.1f }, lean * (Dice.Next() - 0.5), lean * (Dice.Next() - 0.5));
        }

        /// <summary>Un cristal à six pans, de (x, y, z) dans le sens (dx, dy, dz) : le corps, puis la pointe ; ses arêtes sont vives.</summary>
        protected void Crystal(ShellBuilder b, double x, double y, double z, double dx, double dy, double dz, double radius, double length, float glow)
        {
            double l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            dx /= l;
            dy /= l;
            dz /= l;
            double sx = dz, sz = -dx, sl = Math.Sqrt(sx * sx + sz * sz);
            if (sl < 1e-3) { sx = 1; sz = 0; sl = 1; }
            sx /= sl;
            sz /= sl;
            double ux = -sz * dy, uy = sz * dx - sx * dz, uz = sx * dy, body = length * Dice.Between(0.62, 0.8), turn = Dice.Next();
            for (int s = 0; s < 6; s++)
            {
                (double X, double Y, double Z) P(double a, double r, double t) => (x + dx * t + (sx * Math.Cos(a) + ux * Math.Sin(a)) * r, y + dy * t + uy * Math.Sin(a) * r, z + dz * t + (sz * Math.Cos(a) + uz * Math.Sin(a)) * r);
                double a0 = (s + turn) * Math.PI / 3, a1 = a0 + Math.PI / 3, m = (a0 + a1) / 2;
                double nx = sx * Math.Cos(m) + ux * Math.Sin(m), ny = uy * Math.Sin(m), nz = sz * Math.Cos(m) + uz * Math.Sin(m), slope = radius / (length - body), sq = Math.Sqrt(1 + slope * slope);
                float tint = (float)(Hash(s, (int)(turn * 1000), 0, 3) * 2 - 1);
                int V((double X, double Y, double Z) p, double ax, double ay, double az, float g) => b.Add(new ShellVertex
                {
                    X = (float)p.X, Y = (float)p.Y, Z = (float)p.Z, Nx = (float)ax, Ny = (float)ay, Nz = (float)az, Wet = 0.8f, Glow = g, Tint = tint, V = 0.5f,
                });
                b.Quad(V(P(a0, radius * 0.86, 0), nx, ny, nz, glow * 0.55f), V(P(a1, radius * 0.86, 0), nx, ny, nz, glow * 0.55f), V(P(a1, radius, body), nx, ny, nz, glow * (0.9f + 0.25f * tint)),
                    V(P(a0, radius, body), nx, ny, nz, glow * (0.9f + 0.25f * tint)));
                double tx = (nx + dx * slope) / sq, ty = (ny + dy * slope) / sq, tz = (nz + dz * slope) / sq;
                b.Triangle(V(P(a0, radius, body), tx, ty, tz, glow * (1.0f + 0.3f * tint)), V(P(a1, radius, body), tx, ty, tz, glow * (1.0f + 0.3f * tint)), V(P(0, 0, length), tx, ty, tz, glow * 1.35f));
            }
        }

        /// <summary>Le support d'une lampe ajoutée au mur : torchère de fer et sa torche, ou potence et lanterne vitrée.</summary>
        protected void Support(ShellBuilder b, DungeonLamp lamp)
        {
            double x = lamp.X, y = lamp.Height, z = lamp.Z, nx = lamp.Nx, nz = lamp.Nz;
            const float iron = 0.5f;   // entre le mur et le bois : du fer (Dessous.hlsl)
            if (lamp.Kind == DungeonLampKind.Torch)
            {
                Beam(b, x - nx * 0.45, y - 0.42, z - nz * 0.45, x - nx * 0.02, y - 0.30, z - nz * 0.02, 0.04, 0.05, iron);
                Beam(b, x - nx * 0.10, y - 0.72, z - nz * 0.10, x, y - 0.06, z, 0.07, 0.07);
                Beam(b, x - nx * 0.02, y - 0.16, z - nz * 0.02, x, y - 0.02, z, 0.13, 0.13, iron, 0.6f);
            }
            else if (lamp.Kind == DungeonLampKind.Lantern)
            {
                Beam(b, x - nx * 0.5, y + 0.34, z - nz * 0.5, x + nx * 0.05, y + 0.34, z + nz * 0.05, 0.05, 0.05, iron);
                Beam(b, x - nx * 0.38, y - 0.02, z - nz * 0.38, x - nx * 0.06, y + 0.32, z - nz * 0.06, 0.035, 0.035, iron);
                Beam(b, x, y + 0.16, z, x, y + 0.34, z, 0.02, 0.02, iron);
                // V3.28.2 : une vraie lanterne : chapeau à deux étages, quatre montants devant le verre, un fond ; le verre ne brûle plus l'image.
                Beam(b, x, y + 0.18, z, x, y + 0.23, z, 0.11, 0.11, iron);
                Beam(b, x, y + 0.13, z, x, y + 0.18, z, 0.23, 0.23, iron);
                Beam(b, x, y - 0.13, z, x, y + 0.13, z, 0.145, 0.145, iron, 0, 0.45f);
                foreach ((double s, double t) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) })
                    Beam(b, x + 0.08 * s, y - 0.14, z + 0.08 * t, x + 0.08 * s, y + 0.14, z + 0.08 * t, 0.018, 0.018, iron);
                Beam(b, x, y - 0.175, z, x, y - 0.13, z, 0.21, 0.21, iron);
            }
        }
    }

    /// <summary>
    /// V3.28.0 : les chemins usés d'un dessous : le plus court passage de chaque porte aux autres portes et au milieu des lieux, sur une grille d'un
    /// mètre, en contournant murs, eaux et objets.
    /// </summary>
    internal sealed class DungeonWays
    {
        private readonly int _nx, _nz;
        private readonly double _x0, _z0;
        private readonly double[] _wear;

        internal DungeonWays(DungeonPlan plan)
        {
            _x0 = plan.X0;
            _z0 = plan.Z0;
            _nx = Math.Max(2, (int)Math.Round(plan.X1 - plan.X0) + 1);
            _nz = Math.Max(2, (int)Math.Round(plan.Z1 - plan.Z0) + 1);
            var cost = new double[_nx * _nz];
            for (int k = 0; k < _nz; k++)
                for (int i = 0; i < _nx; i++)
                {
                    double x = _x0 + i, z = _z0 + k, near = 9;
                    foreach (DungeonBox b in plan.Boxes) near = Math.Min(near, b.Distance(x, z));
                    near = Math.Min(near, Math.Min(Math.Min(x - plan.X0, plan.X1 - x), Math.Min(z - plan.Z0, plan.Z1 - z)));
                    cost[k * _nx + i] = near < 0.35 ? double.MaxValue : 1 + 2.2 * Math.Max(0, 1.8 - near) + 0.35 * Value(x / 6, z / 6, 5);
                }
            var stops = new List<int>();
            foreach (DungeonDoor d in plan.Doors) Stop(d.X, d.Z);
            foreach (MapPlace p in plan.Places) Stop(p.CenterX, p.CenterZ);
            void Stop(double x, double z)
            {
                int best = -1;
                double far = double.MaxValue;
                for (int n = 0; n < cost.Length; n++)
                {
                    if (cost[n] == double.MaxValue) continue;
                    double dx = _x0 + n % _nx - x, dz = _z0 + n / _nx - z, d = dx * dx + dz * dz;
                    if (d >= far) continue;
                    far = d;
                    best = n;
                }
                if (best >= 0) stops.Add(best);
            }
            var walked = new double[_nx * _nz];
            Stops = stops.Select(s => (_x0 + s % _nx, (double)(_z0 + s / _nx))).ToList();
            for (int s = 0; s < plan.Doors.Count && s < stops.Count; s++)
            {
                int[] from = Reach(stops[s], cost);
                for (int t = 0; t < stops.Count; t++)
                    if (t != s)
                        for (int n = stops[t], left = cost.Length; n >= 0 && left > 0; n = from[n], left--) walked[n] = 1;
            }
            // Adouci deux fois : un chemin d'environ deux mètres et demi.
            _wear = walked;
            for (int pass = 0; pass < 2; pass++)
            {
                var next = new double[_wear.Length];
                for (int k = 0; k < _nz; k++)
                    for (int i = 0; i < _nx; i++)
                    {
                        double sum = 0, weight = 0;
                        for (int a = -1; a <= 1; a++)
                            for (int c = -1; c <= 1; c++)
                            {
                                if (i + a < 0 || i + a >= _nx || k + c < 0 || k + c >= _nz) continue;
                                double w = a == 0 && c == 0 ? 2 : a == 0 || c == 0 ? 1 : 0.6;
                                sum += w * _wear[(k + c) * _nx + i + a];
                                weight += w;
                            }
                        next[k * _nx + i] = sum / weight;
                    }
                _wear = next;
            }
        }

        /// <summary>Les places praticables les plus proches des portes puis du milieu des lieux.</summary>
        internal IReadOnlyList<(double X, double Z)> Stops { get; }

        private int[] Reach(int start, double[] cost)
        {
            var best = new double[cost.Length];
            var from = new int[cost.Length];
            for (int i = 0; i < best.Length; i++)
            {
                best[i] = double.MaxValue;
                from[i] = -1;
            }
            best[start] = 0;
            var open = new SortedSet<(double Cost, int At)> { (0, start) };
            while (open.Count > 0)
            {
                (double c, int n) = open.Min;
                open.Remove(open.Min);
                int x = n % _nx, z = n / _nx;
                for (int a = -1; a <= 1; a++)
                    for (int d = -1; d <= 1; d++)
                    {
                        if ((a == 0 && d == 0) || x + a < 0 || x + a >= _nx || z + d < 0 || z + d >= _nz) continue;
                        int m = (z + d) * _nx + x + a;
                        if (cost[m] == double.MaxValue) continue;
                        double next = c + cost[m] * (a != 0 && d != 0 ? 1.4142 : 1);
                        if (next >= best[m] - 1e-9) continue;
                        open.Remove((best[m], m));
                        best[m] = next;
                        from[m] = n;
                        open.Add((next, m));
                    }
            }
            return from;
        }

        /// <summary>Usure du passage (0 : personne n'y marche, 1 : au milieu du chemin).</summary>
        internal double Wear(double x, double z)
        {
            double gx = Math.Max(0, Math.Min(_nx - 1.001, x - _x0)), gz = Math.Max(0, Math.Min(_nz - 1.001, z - _z0));
            int i = (int)gx, k = (int)gz;
            double fx = gx - i, fz = gz - k;
            double v = Mix(Mix(_wear[k * _nx + i], _wear[k * _nx + i + 1], fx), Mix(_wear[(k + 1) * _nx + i], _wear[(k + 1) * _nx + i + 1], fx), fz);
            return Clamp01(v * 1.9);
        }
    }
}
