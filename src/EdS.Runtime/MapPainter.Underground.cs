using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>V3.27.1 : de quoi est fait un obstacle d'un dessous, vu de dessus.</summary>
    public enum UnderMatter
    {
        /// <summary>Paroi, mur, pilier : la roche ou la pierre du lieu, haute.</summary>
        Wall,

        /// <summary>Bloc de roche ou de pierre au sol (éboulis, stalagmite, sarcophage, autel).</summary>
        Stone,

        /// <summary>Bois (étai, caisses, wagonnet, coffre, épave, repaire).</summary>
        Wood,

        /// <summary>Fer (grille, tuyau, candélabre, ancre).</summary>
        Iron,

        /// <summary>Rails sur leurs traverses.</summary>
        Rails,

        /// <summary>Eau (rivière, canal, bassin).</summary>
        Water,

        /// <summary>Un trou.</summary>
        Chasm,

        /// <summary>Cristaux du Seuil.</summary>
        Crystal,

        /// <summary>Filon dans la roche.</summary>
        Vein,

        /// <summary>Algues, au ras du sol.</summary>
        Weed,
    }

    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : dans la mine, la petite carte montrait de l'herbe et des buissons) : la carte peinte d'un dessous (grotte, mine,
    /// crypte, égouts, galeries, grottes noyées), avec le sol, la roche et les murs du lieu ; autour, la roche pleine. Aucune saison n'y passe.
    /// </summary>
    public static partial class MapPainter
    {
        /// <summary>Les couleurs d'un dessous : son sol, ses joints, sa roche.</summary>
        private sealed class UnderLook
        {
            public double[] Floor = Array.Empty<double>(), Rock = Array.Empty<double>(), Seam = Array.Empty<double>();

            /// <summary>Dalles (m de côté ; 0 : sol nu), et la part de leur longueur sur leur largeur.</summary>
            public double Slab, Long = 1;
        }

        private static readonly UnderLook MineGround = new UnderLook { Floor = new[] { 0.41, 0.33, 0.24 }, Rock = new[] { 0.36, 0.31, 0.27 }, Seam = new[] { 0.24, 0.18, 0.12 } },
            CaveGround = new UnderLook { Floor = new[] { 0.40, 0.37, 0.33 }, Rock = new[] { 0.33, 0.31, 0.30 }, Seam = new[] { 0.26, 0.24, 0.22 } },
            CryptGround = new UnderLook { Floor = new[] { 0.50, 0.48, 0.44 }, Rock = new[] { 0.37, 0.36, 0.35 }, Seam = new[] { 0.28, 0.27, 0.25 }, Slab = 1.1, Long = 1.5 },
            SewerGround = new UnderLook { Floor = new[] { 0.45, 0.33, 0.27 }, Rock = new[] { 0.36, 0.25, 0.21 }, Seam = new[] { 0.25, 0.18, 0.15 }, Slab = 0.5, Long = 2.2 },
            DrownedGround = new UnderLook { Floor = new[] { 0.35, 0.40, 0.39 }, Rock = new[] { 0.28, 0.33, 0.33 }, Seam = new[] { 0.20, 0.26, 0.27 } },
            GalleryGround = new UnderLook { Floor = new[] { 0.34, 0.31, 0.40 }, Rock = new[] { 0.23, 0.21, 0.29 }, Seam = new[] { 0.17, 0.15, 0.23 } };

        private static readonly double[] Abyss = { 0.035, 0.025, 0.055 }, Daylight = { 0.86, 0.84, 0.74 }, Iron = { 0.24, 0.23, 0.23 }, Copper = { 0.62, 0.36, 0.2 },
            Weeds = { 0.18, 0.3, 0.2 };

        /// <summary>Débuts d'identifiants des obstacles des dessous, et ce qu'ils sont.</summary>
        private static readonly (string Prefix, UnderMatter Matter)[] UnderPrefixes =
        {
            ("paroi", UnderMatter.Wall), ("mur", UnderMatter.Wall), ("pilier", UnderMatter.Wall), ("voute", UnderMatter.Wall),
            ("riviere", UnderMatter.Water), ("canal", UnderMatter.Water), ("bassin", UnderMatter.Water), ("gouffre", UnderMatter.Chasm), ("rails", UnderMatter.Rails),
            ("etai", UnderMatter.Wood), ("caisses", UnderMatter.Wood), ("wagonnet", UnderMatter.Wood), ("coffre", UnderMatter.Wood), ("epave", UnderMatter.Wood),
            ("repaire", UnderMatter.Wood), ("grille", UnderMatter.Iron), ("tuyau", UnderMatter.Iron), ("candelabre", UnderMatter.Iron), ("ancre", UnderMatter.Iron),
            ("bougies", UnderMatter.Iron), ("cristaux", UnderMatter.Crystal), ("amas_cristal", UnderMatter.Crystal), ("eclat", UnderMatter.Crystal), ("filon", UnderMatter.Vein),
            ("algues", UnderMatter.Weed), ("stalagmite", UnderMatter.Stone), ("effondrement", UnderMatter.Stone), ("eboulis", UnderMatter.Stone), ("rocher", UnderMatter.Stone),
            ("gisant", UnderMatter.Stone), ("sarcophage", UnderMatter.Stone), ("ossuaire", UnderMatter.Stone), ("autel", UnderMatter.Stone), ("tombeau", UnderMatter.Stone),
            ("deversoir", UnderMatter.Stone),
        };

        /// <summary>Ce qu'est l'obstacle <paramref name="id"/> d'un dessous ; null pour une sorte inconnue (peinte comme un bloc de pierre, ou de l'eau s'il est bas).</summary>
        public static UnderMatter? UnderMatterOf(string id)
        {
            foreach ((string prefix, UnderMatter matter) in UnderPrefixes)
                if (id.StartsWith(prefix, StringComparison.Ordinal)) return matter;
            return null;
        }

        private static UnderLook LookOf(AdventureMap map) => MineLooks.IsMine(map.Obstacles) ? MineGround : CryptLooks.IsCrypt(map.Obstacles) ? CryptGround
            : SewerLooks.IsSewer(map.Obstacles) ? SewerGround : GalleryLooks.IsGallery(map.Obstacles) ? GalleryGround : DrownedLooks.IsDrowned(map.Obstacles) ? DrownedGround : CaveGround;

        private static byte[] PaintUnderground(AdventureMap map, int width, int height, double margin, System.Threading.CancellationToken cancel, int threads)
        {
            double x0 = map.MinX - margin, z0 = map.MinZ - margin, w = map.Width + 2 * margin, d = map.Depth + 2 * margin;
            UnderLook look = LookOf(map);
            var things = map.Obstacles.Select(o =>
            {
                (double X, double Z)[] p = o.Points.Select(q => (q.X.Raw / 10000.0, q.Z.Raw / 10000.0)).ToArray();
                return (Points: p, Matter: UnderMatterOf(o.Id) ?? (o.Low ? UnderMatter.Water : UnderMatter.Stone), MinX: p.Min(q => q.X), MinZ: p.Min(q => q.Z), MaxX: p.Max(q => q.X),
                    MaxZ: p.Max(q => q.Z));
            }).OrderBy(o => Tall(o.Matter)).ToList();   // ce qui dépasse se peint par-dessus l'eau et les rails
            (double X, double Z)[] ways = map.Doors.Where(o => o.Outside).Select(o => (o.X, o.Z)).ToArray();
            // Le bord de l'aire ondule un peu : une grotte n'a pas de murs droits ; une crypte ou un égout, si.
            double wave = look.Slab > 0 ? 0 : 0.9;
            var pixels = new byte[checked(width * height * 4)];
            For(height, threads, cancel, row =>
            {
                var c = new double[3];
                double z = z0 + (row + 0.5) * d / height;
                for (int col = 0; col < width; col++)
                {
                    double x = x0 + (col + 0.5) * w / width, grain = 0.86 + 0.28 * StyleRules.Noise(x * 1.7 + 11, z * 1.7 - 5) + 0.05 * (Hash(col, row) - 0.5);
                    double inside = Math.Min(Math.Min(x - map.MinX, map.MaxX - x), Math.Min(z - map.MinZ, map.MaxZ - z));
                    double edge = inside - wave * StyleRules.Noise(x * 0.45 + 31, z * 0.45 + 17);
                    if (edge < 0)
                    {
                        // La roche pleine : une lèvre claire au bord, puis de plus en plus sombre.
                        double deep = Math.Min(1, -edge / 5);
                        Set(c, look.Rock, (1.12 - 0.72 * Math.Sqrt(deep)) * grain);
                        if (edge > -0.18) Darken(c, 0.5);
                    }
                    else
                    {
                        Set(c, look.Floor, grain);
                        double patch = StyleRules.Noise(x * 0.35 - 8, z * 0.35 + 3);
                        if (look.Slab > 0) Slabs(c, look, x, z);
                        else if (patch > 0.6) Blend(c, look.Seam, 0.5 * (patch - 0.6) / 0.4);   // terre foulée, flaques d'ombre
                        Darken(c, 0.45 * Math.Max(0, 1 - edge / 1.4));   // l'ombre au pied des parois
                    }
                    foreach ((double wx, double wz) in ways)   // le jour qui entre par la porte du dehors
                    {
                        double far = Math.Sqrt((x - wx) * (x - wx) + (z - wz) * (z - wz));
                        if (far < 5 && edge > -1.2) Blend(c, Daylight, 0.6 * (1 - far / 5) * (1 - far / 5));
                    }
                    foreach (var o in things)
                    {
                        const double shadow = 0.5;
                        if (x < o.MinX - shadow || x > o.MaxX + shadow || z < o.MinZ - shadow || z > o.MaxZ + shadow) continue;
                        double within = StyleRules.InsideDistance(x, z, o.Points);
                        if (within < 0)
                        {
                            if (Tall(o.Matter) && StyleRules.InsideDistance(x - shadow * 0.7, z + shadow * 0.6, o.Points) >= 0) Darken(c, 0.4);
                            continue;
                        }
                        Matter(c, look, o.Matter, x, z, within, o.MaxX - o.MinX >= o.MaxZ - o.MinZ, grain);
                    }
                    int at = (row * width + col) * 4;
                    pixels[at] = ToByte(c[0]);
                    pixels[at + 1] = ToByte(c[1]);
                    pixels[at + 2] = ToByte(c[2]);
                    pixels[at + 3] = 255;
                }
            });
            return pixels;
        }

        private static bool Tall(UnderMatter m) => m != UnderMatter.Water && m != UnderMatter.Chasm && m != UnderMatter.Rails && m != UnderMatter.Weed;

        /// <summary>Dalles d'une crypte, briques d'un égout : rangs décalés, joints sombres, chacune sa nuance.</summary>
        private static void Slabs(double[] c, UnderLook look, double x, double z)
        {
            int line = (int)Math.Floor(z / look.Slab);
            double along = x / (look.Slab * look.Long) + (line % 2 == 0 ? 0 : 0.5), cell = Math.Floor(along);
            double tone = 0.9 + 0.2 * Hash((int)cell, line);
            for (int k = 0; k < 3; k++) c[k] *= tone;
            if (z / look.Slab - line < 0.07 || along - cell < 0.07 / look.Long) Blend(c, look.Seam, 0.7);
        }

        private static void Matter(double[] c, UnderLook look, UnderMatter matter, double x, double z, double within, bool alongX, double grain)
        {
            double rim = Math.Min(1, within / 0.3), along = alongX ? x : z;
            switch (matter)
            {
                case UnderMatter.Wall:
                    Set(c, look.Rock, (0.95 + 0.35 * rim) * grain);
                    if (within < 0.12) Darken(c, 0.45);
                    break;
                case UnderMatter.Water:
                    for (int k = 0; k < 3; k++) c[k] = WaterEdge[k] + (WaterDeep[k] - WaterEdge[k]) * Math.Min(1, within / 1.1);
                    if (StyleRules.Noise(x * 2.7, z * 1.3) > 0.8) Lighten(c, 0.1);
                    break;
                case UnderMatter.Chasm:
                    Set(c, Abyss, 1);
                    if (within < 0.5) Blend(c, look.Rock, 0.8 * (1 - within / 0.5));
                    break;
                case UnderMatter.Rails:
                    double tie = along / 0.7 - Math.Floor(along / 0.7);
                    if (tie < 0.38) Set(c, Log, 0.8 * grain);
                    if (within > 0.12 && within < 0.3) Set(c, Iron, 1.5);
                    break;
                case UnderMatter.Wood:
                    Set(c, Plank, (0.75 + 0.3 * rim) * (0.92 + 0.16 * Hash((int)Math.Floor(along / 0.25), 5)));
                    if (within < 0.08) Darken(c, 0.5);
                    break;
                case UnderMatter.Iron:
                    Set(c, Iron, 0.9 + 0.5 * rim);
                    break;
                case UnderMatter.Crystal:
                    Set(c, Glow, (0.62 + 0.45 * rim) * grain);
                    break;
                case UnderMatter.Vein:
                    Set(c, look.Rock, 1.15 * grain);
                    if (StyleRules.Noise(x * 2.4 + 9, z * 2.4) > 0.52) Blend(c, Copper, 0.75);
                    break;
                case UnderMatter.Weed:
                    Blend(c, Weeds, 0.7);
                    break;
                default:
                    Set(c, Stone, (0.72 + 0.4 * rim) * grain);
                    if (within < 0.1) Darken(c, 0.4);
                    break;
            }
        }
    }
}
