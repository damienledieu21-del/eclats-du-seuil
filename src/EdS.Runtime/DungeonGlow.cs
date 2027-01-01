using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : genre d'un élément qui brille ou flotte (le même ordre que Lueurs.hlsl).</summary>
    public enum DungeonGlint
    {
        Flame = 0,
        Halo,
        Ember,
        Mote,
        Drop,
        Shaft,
        Twinkle,
        Mist,
        Smoke,
        /// <summary>V3.28.2 : le rideau d'eau d'une porte, vu de dedans.</summary>
        Curtain,
    }

    /// <summary>V3.28.1 : un élément du maillage des lueurs : sa place, son tirage, sa taille (largeur, hauteur, course), l'axe d'un rai, sa couleur linéaire.</summary>
    public readonly struct GlintQuad
    {
        public GlintQuad(DungeonGlint kind, double x, double y, double z, double seed, double width, double height, double rise, (double R, double G, double B) color, (double X, double Y, double Z) axis = default)
        {
            Kind = kind;
            X = x;
            Y = y;
            Z = z;
            Seed = seed;
            Width = width;
            Height = height;
            Rise = rise;
            Color = color;
            Axis = axis;
        }

        public DungeonGlint Kind { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double Seed { get; }
        public double Width { get; }
        public double Height { get; }
        public double Rise { get; }
        public (double R, double G, double B) Color { get; }
        public (double X, double Y, double Z) Axis { get; }
    }

    /// <summary>
    /// V3.28.1 : l'ambiance d'un dessous d'après ses lampes (<see cref="DungeonLamps"/>) et son thème : flammes, halos, braises, fumée fine, poussière près des
    /// sources, rais du jour aux portes, gouttes, brume basse, éclats des cristaux ; et le choix des quelques lampes rendues par une vraie lumière. Sans
    /// Unity, sans hasard.
    /// </summary>
    public static class DungeonGlow
    {
        /// <summary>Éléments au plus à quantité pleine (deux triangles chacun, un seul dessin pour tous).</summary>
        public const int MaxQuads = 900;

        /// <summary>Lampes au plus données au shader des objets (Objet.hlsl, OBJET_LAMPES).</summary>
        public const int MaxLamps = 40;

        /// <summary>Vraies lumières au plus (en plus de la lanterne du héros) : un objet en reçoit huit au plus avec ce rendu.</summary>
        public static int Lights(DeviceTier tier) => tier == DeviceTier.Phone ? 1 : tier == DeviceTier.Modest ? 3 : 5;

        /// <summary>Mèches des bougies dans la boîte de leur modèle (−1 à 1 sur le sol, 0 à 1 en hauteur), relevées sur les modèles du kit.</summary>
        private static readonly (double X, double Y, double Z)[] CandelabraWicks = { (0, 1, 0), (-0.32, 0.9, -0.71), (0.48, 0.9, 0.64), (-0.61, 0.9, 0.53), (0.71, 0.89, -0.03) },
            CandlesWicks = { (-0.12, 1, 0.23), (-0.5, 0.86, -0.11), (0.25, 0.83, 0.64), (0.27, 0.8, 0.09), (-0.1, 0.73, -0.5), (-0.52, 0.53, 0.65) };

        /// <summary>Vacillement d'une flamme (autour de 0,9) : le même calcul que <c>LueurVacille</c> (Lueurs.hlsl), pour que la lumière suive sa flamme.</summary>
        public static double Flicker(double seed, double time)
        {
            double t = time + seed * 37.0, dip = Math.Max(0, Math.Min(1, Math.Sin(t * 0.83) * 6.0 - 5.2));
            return 0.90 + 0.055 * Math.Sin(t * 7.3) + 0.035 * Math.Sin(t * 13.1 + 1.7) + 0.05 * Math.Sin(t * 2.1 + seed * 9.0) - 0.10 * dip;
        }

        /// <summary>Le tirage (0 à 1) d'une lampe : le même pour sa flamme et sa lumière.</summary>
        public static double SeedOf(in DungeonLamp lamp) => DungeonLamps.Hash(lamp.X, lamp.Z, 281);

        /// <summary>Couleur d'écran (<c>Light.color</c>) vers couleur linéaire.</summary>
        public static double Linear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Part du remplissage froid de <see cref="CaveLooks"/> qui reste loin de toute lampe ; part de la lumière des lampes proches qui s'y ajoute, et son plafond.</summary>
        public const double FillFar = 0.42, FillNear = 0.4, FillMost = 0.55;

        /// <summary>
        /// V3.28.2 : part du remplissage rendue de tous côtés (lumière d'ambiance), et part gardée par la lumière dirigée (<see cref="Side"/>) : à contre-jour, un
        /// personnage reste lisible, jamais noir.
        /// </summary>
        public const double FillRound = 0.32, FillAimed = 0.85;

        /// <summary>V3.28.2 : la lumière d'ambiance (linéaire) d'un dessous dont le remplissage ici est (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>).</summary>
        public static (double R, double G, double B) Around(double r, double g, double b) =>
            (Linear(CaveLooks.Ambient.R) + r * FillRound, Linear(CaveLooks.Ambient.G) + g * FillRound, Linear(CaveLooks.Ambient.B) + b * FillRound);

        /// <summary>
        /// V3.28.2 : teinte du remplissage loin des lampes, par thème : bleu partout, il donnait aux personnages un gris froid au milieu d'une mine ou d'une crypte aux
        /// lumières chaudes.
        /// </summary>
        private static (double R, double G, double B) FarTint(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Mine => (1.22, 0.98, 0.66),
            DungeonTheme.Crypt => (1.16, 0.98, 0.72),
            DungeonTheme.Sewer => (1.08, 1.03, 0.68),
            DungeonTheme.Gallery => (1.02, 0.96, 0.98),
            _ => (1.0, 1.0, 0.92),
        };

        /// <summary>
        /// La lumière sans source autour du point (<paramref name="x"/>, <paramref name="z"/>), linéaire. L'enveloppe porte la lumière cuite de ses lampes, les personnages
        /// non : avec le même remplissage froid partout, ils étaient blêmes dans le noir et gris près d'une torche. Il baisse donc loin des lampes et prend leur
        /// couleur auprès d'elles. <paramref name="day"/> : la part du jour (0 à 1).
        /// </summary>
        public static (double R, double G, double B) Ambience(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps, double x, double z, double day)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < lamps.Count; i++)
            {
                DungeonLamp l = lamps[i];
                if (l.Tide) continue;
                double dx = l.X - x, dy = l.Height - 1.2, dz = l.Z - z, d2 = dx * dx + dy * dy + dz * dz, range = l.Range * l.Range;
                if (d2 >= range || !plan.Sees(l.X + l.Nx * 0.4, l.Z + l.Nz * 0.4, x, z)) continue;
                double left = 1 - d2 * d2 / (range * range), force = l.Power * left * left / (d2 + 1.5) * (l.Kind == DungeonLampKind.Day ? day : 1);
                r += Linear(l.Color.R) * force;
                g += Linear(l.Color.G) * force;
                b += Linear(l.Color.B) * force;
            }
            double most = Math.Max(r, Math.Max(g, b)) * FillNear, keep = most > FillMost ? FillNear * FillMost / most : FillNear, far = CaveLooks.FillIntensity * FillFar;
            (double tr, double tg, double tb) = FarTint(plan.Theme);
            return (Linear(CaveLooks.FillColor.R) * far * tr + r * keep, Linear(CaveLooks.FillColor.G) * far * tg + g * keep, Linear(CaveLooks.FillColor.B) * far * tb + b * keep);
        }

        private static (double R, double G, double B) Lit(in DungeonLamp lamp, double k) => (Linear(lamp.Color.R) * k, Linear(lamp.Color.G) * k, Linear(lamp.Color.B) * k);

        /// <summary>
        /// Les éléments du dessous <paramref name="plan"/>, à <paramref name="share"/> de la quantité pleine (<c>SceneLoad.Particles</c>). Une flamme et son halo
        /// sont toujours là ; le reste (braises, poussière, gouttes, brume, fumée) est compté.
        /// </summary>
        public static IReadOnlyList<GlintQuad> Quads(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps, double share)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            share = Math.Max(0, Math.Min(1, share));
            var kept = new List<GlintQuad>();
            var extra = new List<GlintQuad>();
            foreach (DungeonLamp lamp in lamps) Around(plan, lamp, kept, extra);
            Weather(plan, extra);
            // Ce qui se compte : un élément sur deux, puis sur trois… réparti partout, jamais un coin plein et l'autre vide.
            int room = Math.Max(0, Math.Min((int)(extra.Count * share), (int)(MaxQuads * share) - kept.Count));
            for (int i = 0; i < room; i++) kept.Add(extra[(int)((long)i * extra.Count / room)]);
            return kept;
        }

        private static void Around(DungeonPlan plan, DungeonLamp lamp, List<GlintQuad> kept, List<GlintQuad> extra)
        {
            double seed = SeedOf(lamp), x = lamp.X, y = lamp.Height, z = lamp.Z;
            double H(int k) => DungeonLamps.Hash(lamp.X, lamp.Z, 300 + k);
            void Motes(int count, double radius, double k, double up = 0)
            {
                for (int i = 0; i < count; i++)
                    extra.Add(new GlintQuad(DungeonGlint.Mote, x + (H(i) - 0.5) * radius * 1.6, Math.Max(0.4, y + up + (H(i + 40) - 0.55) * radius), z + (H(i + 80) - 0.5) * radius * 1.6, H(i + 120),
                        0.007 + 0.006 * H(i + 160), 0, 0.7 + 0.8 * H(i + 200), Lit(lamp, k)));
            }
            void Embers(int count, double rise)
            {
                for (int i = 0; i < count; i++) extra.Add(new GlintQuad(DungeonGlint.Ember, x, y + 0.08, z, H(i + 240), 0.011, 0, rise * (0.6 + 0.6 * H(i + 260)), (3.0, 0.9, 0.16)));
            }
            switch (lamp.Kind)
            {
                case DungeonLampKind.Torch:
                    kept.Add(new GlintQuad(DungeonGlint.Flame, x, y, z, seed, 0.2, 0.46, 0, (2.6, 0.95, 0.20)));
                    kept.Add(new GlintQuad(DungeonGlint.Halo, x, y + 0.08, z, seed, 1.3, 0, 0, Lit(lamp, 0.30)));
                    Embers(4, 1.1);
                    for (int i = 0; i < 2; i++) extra.Add(new GlintQuad(DungeonGlint.Smoke, x, y + 0.3, z, (seed + i * 0.5) % 1, 0.24, 0, 1.3, (0.030, 0.026, 0.023)));
                    Motes(6, 2.2, 0.55);
                    break;
                case DungeonLampKind.Brazier:
                    for (int i = 0; i < 2; i++) kept.Add(new GlintQuad(DungeonGlint.Flame, x + (i - 0.5) * 0.16, y, z + (H(i) - 0.5) * 0.16, (seed + i * 0.43) % 1, 0.34, 0.62 - 0.12 * i, 0, (2.6, 0.95, 0.20)));
                    kept.Add(new GlintQuad(DungeonGlint.Halo, x, y + 0.1, z, seed, 1.8, 0, 0, Lit(lamp, 0.30)));
                    Embers(7, 1.5);
                    extra.Add(new GlintQuad(DungeonGlint.Smoke, x, y + 0.4, z, seed, 0.34, 0, 1.5, (0.030, 0.026, 0.023)));
                    Motes(6, 2.4, 0.55);
                    break;
                case DungeonLampKind.Lantern:
                    kept.Add(new GlintQuad(DungeonGlint.Halo, x, y, z, seed, 0.85, 0, 0, Lit(lamp, 0.26)));
                    kept.Add(new GlintQuad(DungeonGlint.Flame, x, y, z, seed, 0.06, 0.12, 0, (2.2, 1.05, 0.32)));
                    Motes(6, 2.0, 0.5, -0.4);
                    break;
                case DungeonLampKind.Candle:
                {
                    DungeonBox box = plan.Boxes.FirstOrDefault(b => b.Id == lamp.Id);
                    bool tall = CryptLooks.PieceFor(lamp.Id) == CryptPiece.Candelabra;
                    double top = CryptLooks.HeightOf(tall ? CryptPiece.Candelabra : CryptPiece.Candles);
                    foreach ((double wx, double wy, double wz) in tall ? CandelabraWicks : CandlesWicks)
                        kept.Add(new GlintQuad(DungeonGlint.Flame, box.X + wx * box.Width / 2, top * wy + 0.015, box.Z + wz * box.Depth / 2, DungeonLamps.Hash(lamp.X + wx, lamp.Z + wz, 7), 0.045, 0.10, 0, (2.0, 0.95, 0.30)));
                    kept.Add(new GlintQuad(DungeonGlint.Halo, box.X, top * 0.92, box.Z, seed, tall ? 1.1 : 0.8, 0, 0, Lit(lamp, 0.26)));
                    Motes(tall ? 5 : 3, 1.7, 0.45);
                    break;
                }
                case DungeonLampKind.Crystal:
                    kept.Add(new GlintQuad(DungeonGlint.Halo, x, y, z, seed, 2.6, 0, 0, Lit(lamp, 0.09)));
                    for (int i = 0; i < 5; i++)
                        extra.Add(new GlintQuad(DungeonGlint.Twinkle, x + (H(i + 10) - 0.5) * 1.3, Math.Max(0.25, y + (H(i + 20) - 0.6) * 1.1), z + (H(i + 30) - 0.5) * 1.3, H(i + 50), 0.10 + 0.08 * H(i + 60), 0, 0, Lit(lamp, 1.6)));
                    Motes(5, 2.0, 0.8);
                    break;
                case DungeonLampKind.Glow:
                    if (lamp.Tide) break;   // une lueur de marée va et vient : pas de halo qui resterait seul
                    if (y > 0) kept.Add(new GlintQuad(DungeonGlint.Halo, x, y, z, seed, 2.0, 0, 0, Lit(lamp, 0.07)));
                    Motes(6, 2.4, 0.8, y < 0 ? 1.2 : 0.2);
                    break;
                case DungeonLampKind.Day:
                {
                    DungeonDoor door = plan.Doors.FirstOrDefault(d => d.Door.Id == lamp.Id);
                    // Trois rais qui descendent de la bouche vers la salle, en éventail ; la poussière danse dedans.
                    double inX = -door.OutX, inZ = -door.OutZ, sideX = door.OutZ, sideZ = -door.OutX;
                    for (int i = 0; i < 3; i++)
                    {
                        double spread = (i - 1) * 0.9;
                        kept.Add(new GlintQuad(DungeonGlint.Shaft, x + sideX * spread * 0.5, y + 0.9, z + sideZ * spread * 0.5, H(i), 0.95 - 0.15 * Math.Abs(i - 1), 0, 0, Lit(lamp, 0.075 - 0.015 * Math.Abs(i - 1)),
                            (inX * (4.6 + 0.5 * i) + sideX * spread * 0.8, -y - 0.5, inZ * (4.6 + 0.5 * i) + sideZ * spread * 0.8)));
                    }
                    for (int i = 0; i < 22; i++)
                    {
                        double t = H(i + 10) * 4.8, s = (H(i + 40) - 0.5) * 2.4;
                        extra.Add(new GlintQuad(DungeonGlint.Mote, x + inX * t + sideX * s, 0.35 + H(i + 70) * Math.Max(0.4, y - 0.4 * t), z + inZ * t + sideZ * s, H(i + 100), 0.007 + 0.005 * H(i + 130), 0, 1.1, Lit(lamp, 0.5)));
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// V3.28.2 : le rideau d'eau d'une porte du dehors, large de <paramref name="width"/> m et haut de <paramref name="height"/> m, debout à l'origine ;
        /// (<paramref name="inX"/>, <paramref name="inZ"/>) : vers la salle. Un voile qui laisse voir à travers, jamais un mur blanc ; il s'efface quand la caméra s'en
        /// approche ou passe derrière (Lueurs.hlsl).
        /// </summary>
        public static IReadOnlyList<GlintQuad> Curtain(double width, double height, double inX, double inZ) => new[]
        {
            new GlintQuad(DungeonGlint.Curtain, 0, -0.1, 0, 0.37, width, height, 0, (0.20, 0.26, 0.31), (inX, 0, inZ)),
            new GlintQuad(DungeonGlint.Curtain, -inX * 0.35, -0.1, -inZ * 0.35, 0.81, width * 0.94, height, 0, (0.13, 0.18, 0.23), (inX, 0, inZ)),
        };

        /// <summary>V3.28.2 : hauteur la plus basse (sinus) d'où vient la lumière sans source : jamais rasante.</summary>
        public const double SideLeast = 0.5;

        /// <summary>
        /// V3.28.2 : d'où vient la lumière sans source au point (<paramref name="x"/>, <paramref name="z"/>) : d'en haut loin des lampes, comme avant ; du côté des lampes vues
        /// d'ici auprès d'elles. Les personnages y gagnent une face éclairée, une face dans l'ombre et un liseré à contre-jour, sans lumière de plus. Rend la
        /// direction vers la lumière, de longueur 1.
        /// </summary>
        public static (double X, double Y, double Z) Side(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps, double x, double z, double day)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            double pitch = CaveLooks.FillPitch * Math.PI / 180, yaw = CaveLooks.FillYaw * Math.PI / 180, calm = 0.055;
            double sx = -Math.Cos(pitch) * Math.Sin(yaw) * calm, sy = Math.Sin(pitch) * calm, sz = -Math.Cos(pitch) * Math.Cos(yaw) * calm;
            for (int i = 0; i < lamps.Count; i++)
            {
                DungeonLamp l = lamps[i];
                if (l.Tide) continue;
                double dx = l.X - x, dy = Math.Max(0.4, l.Height - 1.2), dz = l.Z - z, d2 = dx * dx + dy * dy + dz * dz, reach = 3.2 * l.Range * l.Range;   // on la voit de plus loin qu'elle n'éclaire
                if (d2 >= reach || !plan.Sees(l.X + l.Nx * 0.4, l.Z + l.Nz * 0.4, x, z)) continue;
                double left = 1 - d2 / reach, force = l.Power * left / (d2 + 1.5) * (l.Kind == DungeonLampKind.Day ? day : 1) / Math.Sqrt(d2);
                sx += dx * force;
                sy += dy * force;
                sz += dz * force;
            }
            double flat = Math.Sqrt(sx * sx + sz * sz), all = Math.Sqrt(flat * flat + sy * sy);
            if (sy >= SideLeast * all) return (sx / all, sy / all, sz / all);
            double k = Math.Sqrt(1 - SideLeast * SideLeast) / flat;
            return (sx * k, SideLeast, sz * k);
        }

        /// <summary>La vapeur d'une bouche de gaz armée, autour de l'origine : des bouffées verdâtres qui montent, une nappe au sol.</summary>
        public static IReadOnlyList<GlintQuad> Vapor()
        {
            var quads = new List<GlintQuad>();
            for (int i = 0; i < 9; i++)
            {
                double a = i * 2.4, r = 0.05 + 0.02 * i;
                quads.Add(new GlintQuad(DungeonGlint.Smoke, r * Math.Cos(a), 0.22, r * Math.Sin(a), i / 9.0, 0.5, 0, 1.5, (0.045, 0.085, 0.020)));
            }
            quads.Add(new GlintQuad(DungeonGlint.Mist, 0, 0.12, 0, 0.4, 2.6, 2.6, 0, (0.030, 0.055, 0.014)));
            return quads;
        }

        /// <summary>Le feu d'un brasero posé à l'origine, sa vasque à <paramref name="height"/> m.</summary>
        public static IReadOnlyList<GlintQuad> Blaze(double height)
        {
            var quads = new List<GlintQuad> { new GlintQuad(DungeonGlint.Halo, 0, height + 0.2, 0, 0.3, 2.0, 0, 0, (0.42, 0.14, 0.03)), new GlintQuad(DungeonGlint.Smoke, 0, height + 0.5, 0, 0.6, 0.34, 0, 1.5, (0.030, 0.026, 0.023)) };
            for (int i = 0; i < 3; i++) quads.Add(new GlintQuad(DungeonGlint.Flame, 0.13 * Math.Cos(i * 2.1), height + 0.02, 0.13 * Math.Sin(i * 2.1), (i * 0.37 + 0.1) % 1, 0.30, 0.58 - 0.08 * i, 0, (2.6, 0.95, 0.20)));
            for (int i = 0; i < 6; i++) quads.Add(new GlintQuad(DungeonGlint.Ember, 0, height + 0.1, 0, i / 6.0, 0.012, 0, 1.3, (3.0, 0.9, 0.16)));
            return quads;
        }

        /// <summary>La voûte qui s'effrite au-dessus d'un éboulis armé, autour de l'origine : filets de poussière et grains qui tombent.</summary>
        public static IReadOnlyList<GlintQuad> Trickle(double side)
        {
            var quads = new List<GlintQuad>();
            for (int i = 0; i < 8; i++)
            {
                double a = i * 2.4, r = side * 0.55 * Math.Sqrt((i + 0.5) / 8);
                quads.Add(new GlintQuad(DungeonGlint.Drop, r * Math.Cos(a), 3.4, r * Math.Sin(a), StallMesh.Hash(i * 3.3), 0.012 + 0.01 * (i % 3), 0.22, 3.3, (0.10, 0.085, 0.065)));
            }
            quads.Add(new GlintQuad(DungeonGlint.Mist, 0, 0.10, 0, 0.7, side * 2.2, side * 2.2, 0, (0.022, 0.019, 0.015)));
            return quads;
        }

        /// <summary>Gouttes et brume basse de tout le lieu, sur une grille décalée : jamais dans une paroi.</summary>
        private static void Weather(DungeonPlan plan, List<GlintQuad> extra)
        {
            (double drops, double mist, (double R, double G, double B) fog) = plan.Theme switch
            {
                DungeonTheme.Cave => (0.5, 0.55, (0.0055, 0.0070, 0.0090)),
                DungeonTheme.Drowned => (0.75, 0.75, (0.0050, 0.0095, 0.0095)),
                DungeonTheme.Sewer => (0.55, 0.6, (0.0065, 0.0080, 0.0042)),
                DungeonTheme.Crypt => (0.1, 0.6, (0.0068, 0.0068, 0.0080)),
                DungeonTheme.Mine => (0.15, 0.3, (0.0070, 0.0060, 0.0050)),
                DungeonTheme.Gallery => (0.0, 0.5, (0.0068, 0.0048, 0.0105)),
                _ => (0.0, 0.0, (0.0, 0.0, 0.0)),
            };
            const double cell = 6;
            for (double gx = plan.X0; gx < plan.X1; gx += cell)
                for (double gz = plan.Z0; gz < plan.Z1; gz += cell)
                {
                    double x = gx + cell * DungeonLamps.Hash(gx, gz, 31), z = gz + cell * DungeonLamps.Hash(gx, gz, 32);
                    if (x < plan.X1 - 0.4 && z < plan.Z1 - 0.4 && plan.Rock(x, z) < -0.5 && DungeonLamps.Hash(gx, gz, 33) < drops)
                        extra.Add(new GlintQuad(DungeonGlint.Drop, x, 3.6, z, DungeonLamps.Hash(gx, gz, 34), 0.006, 0.09, 3.55, (0.28, 0.32, 0.36)));
                    double mx = gx + cell * DungeonLamps.Hash(gx, gz, 41), mz = gz + cell * DungeonLamps.Hash(gx, gz, 42);
                    if (plan.Rock(mx, mz) < -2.2 && DungeonLamps.Hash(gx, gz, 43) < mist)
                        extra.Add(new GlintQuad(DungeonGlint.Mist, mx, 0.16 + 0.22 * DungeonLamps.Hash(gx, gz, 44), mz, DungeonLamps.Hash(gx, gz, 45), 7 + 4 * DungeonLamps.Hash(gx, gz, 46), 7 + 4 * DungeonLamps.Hash(gx, gz, 47), 0, fog));
                }
        }

        /// <summary>Teinte de la crasse d'un thème (multiplie la couleur, linéaire) et son humidité (0 à 1), pour Objet.hlsl.</summary>
        public static ((double R, double G, double B) Dirt, double Wet) Grime(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Mine => ((0.50, 0.41, 0.33), 0.12),
            DungeonTheme.Crypt => ((0.50, 0.48, 0.44), 0.15),
            DungeonTheme.Sewer => ((0.34, 0.38, 0.24), 0.65),
            DungeonTheme.Gallery => ((0.44, 0.40, 0.50), 0.10),
            DungeonTheme.Drowned => ((0.32, 0.42, 0.36), 0.85),
            _ => ((0.48, 0.45, 0.40), 0.50),
        };
    }

    /// <summary>
    /// V3.28.1 : quelles lampes éclairent quoi. Toutes celles que le héros peut voir (aucune paroi entre elles et lui) éclairent les objets par le shader ; les
    /// quelques plus proches sont de vraies lumières, qui éclairent aussi les personnages : leur part au shader baisse d'autant, un objet n'est jamais éclairé
    /// deux fois. Tout passe en fondu. Aucune allocation une fois construit.
    /// </summary>
    public sealed class DungeonLampRig
    {
        /// <summary>Distance (m) au-delà de laquelle une lampe ne prend pas de vraie lumière ; avance (m) à prendre pour chasser celle qui l'a.</summary>
        public const double Reach = 16, Lead = 1.5;

        /// <summary>Durée (s) d'un fondu.</summary>
        public const double Fade = 0.6;

        private readonly DungeonPlan _plan;
        private readonly IReadOnlyList<DungeonLamp> _lamps;
        private readonly double[] _seen, _live, _wanted;
        private readonly int[] _slots;
        private readonly bool[] _leaving;

        public DungeonLampRig(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps, int lights)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _lamps = lamps ?? throw new ArgumentNullException(nameof(lamps));
            _seen = new double[lamps.Count];
            _live = new double[lamps.Count];
            _wanted = new double[lamps.Count];
            _slots = new int[Math.Max(0, lights)];
            _leaving = new bool[_slots.Length];
            for (int i = 0; i < _slots.Length; i++) _slots[i] = -1;
        }

        public int Slots => _slots.Length;

        /// <summary>La lampe de la vraie lumière <paramref name="slot"/>, −1 : éteinte.</summary>
        public int LampOf(int slot) => _slots[slot];

        /// <summary>Force (0 à 1) de la vraie lumière <paramref name="slot"/>.</summary>
        public double ForceOf(int slot) => _slots[slot] < 0 ? 0 : _live[_slots[slot]];

        /// <summary>Part (0 à 1) de la lampe <paramref name="lamp"/> rendue par le shader des objets.</summary>
        public double ShareOf(int lamp) => _seen[lamp] * (1 - _live[lamp]);

        /// <summary>Plusieurs fois par seconde : ce que voit le héros placé en (<paramref name="x"/>, <paramref name="z"/>) et les lampes à servir.</summary>
        public void Choose(double x, double z)
        {
            for (int i = 0; i < _lamps.Count; i++)
            {
                DungeonLamp l = _lamps[i];
                double d2 = (l.X - x) * (l.X - x) + (l.Z - z) * (l.Z - z);
                _wanted[i] = !l.Tide && (d2 < 9 || _plan.Sees(x, z, l.X + l.Nx * 0.4, l.Z + l.Nz * 0.4, 0.15)) ? 1 : 0;   // une lueur de marée : la vraie lumière du décor, qui va et vient avec l'eau
            }
            for (int s = 0; s < _slots.Length; s++)
                if (_slots[s] >= 0) _leaving[s] = _wanted[_slots[s]] <= 0 || Far(_slots[s], x, z) > Reach + 1;
            // Les lampes les plus proches qui attendent : une place libre, sinon celle de la plus lointaine, si elle l'est franchement plus.
            for (int turn = 0; turn < _slots.Length; turn++)
            {
                int best = -1;
                double near = Reach;
                for (int i = 0; i < _lamps.Count; i++)
                {
                    if (_wanted[i] <= 0 || _lamps[i].Power <= 0 || Held(i)) continue;
                    double d = Far(i, x, z);
                    if (d < near)
                    {
                        near = d;
                        best = i;
                    }
                }
                if (best < 0) return;
                int place = -1, last = -1;
                double far = near + Lead;
                for (int s = 0; s < _slots.Length; s++)
                {
                    if (_slots[s] < 0)
                    {
                        place = s;
                        break;
                    }
                    if (_leaving[s]) continue;
                    double d = Far(_slots[s], x, z);
                    if (d > far)
                    {
                        far = d;
                        last = s;
                    }
                }
                if (place >= 0)
                {
                    _slots[place] = best;
                    _leaving[place] = false;
                    continue;
                }
                if (last < 0) return;
                _leaving[last] = true;   // elle s'efface d'abord ; sa place se libère au prochain choix
                return;
            }
        }

        private double Far(int lamp, double x, double z) => Math.Sqrt((_lamps[lamp].X - x) * (_lamps[lamp].X - x) + (_lamps[lamp].Z - z) * (_lamps[lamp].Z - z));

        private bool Held(int lamp)
        {
            for (int s = 0; s < _slots.Length; s++)
                if (_slots[s] == lamp) return true;
            return false;
        }

        /// <summary>À chaque image : avance les fondus de <paramref name="deltaTime"/> s.</summary>
        public void Step(double deltaTime)
        {
            double step = Math.Max(0, deltaTime) / Fade;
            for (int i = 0; i < _lamps.Count; i++) _seen[i] = Toward(_seen[i], _wanted[i], step);
            for (int s = 0; s < _slots.Length; s++)
            {
                int lamp = _slots[s];
                if (lamp < 0) continue;
                _live[lamp] = Toward(_live[lamp], _leaving[s] ? 0 : 1, step);
                if (_leaving[s] && _live[lamp] <= 0) _slots[s] = -1;
            }
        }

        private static double Toward(double value, double target, double step) => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
    }
}
