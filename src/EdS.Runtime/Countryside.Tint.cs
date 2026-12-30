using System;
using System.Collections.Generic;
using System.Threading;

namespace EdS.Runtime
{
    /// <summary>V3.29.2 : la teinte du sol de la campagne (parcelles, landes, creux et crêtes, ombre des bosquets), lue par le sol et par l'herbe.</summary>
    public sealed partial class Countryside
    {
        /// <summary>Points de l'image de teinte : 2,67 m par point sur les 4 096 × 3 072 m des Vallons.</summary>
        public const int TintWidth = 1536, TintHeight = 1152;

        /// <summary>
        /// Facteurs de lumière (rouge, vert, bleu) d'une culture sur la couleur du pré : chaume doré, foin coupé pâle, jachère terne, terre labourée, trèfle sombre, lande.
        /// </summary>
        public static (double R, double G, double B) FactorOf(CountryCrop crop) => crop switch
        {
            CountryCrop.Stubble => (2.35, 1.42, 1.75),
            CountryCrop.Hay => (1.62, 1.30, 1.42),
            CountryCrop.Fallow => (1.22, 0.92, 1.18),
            CountryCrop.Plough => (1.14, 0.74, 1.12),
            CountryCrop.Clover => (0.68, 0.90, 0.82),
            CountryCrop.Moor => (1.20, 0.80, 1.30),
            _ => (1, 1, 1),
        };

        /// <summary>
        /// La teinte du sol en (x, z) : un facteur de lumière par couleur, et ce qui reste des taches du pré (<c>SolTeinte.hlsl</c>) : une parcelle cultivée est plus unie.
        /// Sans l'ombre des arbres (<see cref="Shade"/>).
        /// </summary>
        public (double R, double G, double B, double Spots) TintAt(double x, double z)
        {
            CountryCharacter land = CharacterAt(x, z);
            (long i, long j, double edge) = ParcelAt(x, z);
            CountryCrop crop = CropOf(i, j);
            return TintAt(x, z, land, i, j, edge, crop);
        }

        private (double R, double G, double B, double Spots) TintAt(double x, double z, CountryCharacter land, long i, long j, double edge, CountryCrop crop)
        {
            // Un bord irrégulier et une bande d'herbe au pied des haies.
            double inside = GroundRelief.Smooth((edge - 1.2 - 2.6 * Noise(x / 9, z / 9, 301)) / 2.4), road = RoadEdge(x, z);
            if (road < 8) inside *= GroundRelief.Smooth((road - 2) / 5);
            if (InBuilt(x, z, 2)) inside = 0;
            var f = FactorOf(crop);
            double own = 0.93 + 0.14 * Part(i, j, 303), warm = 1 + 0.10 * (Part(i, j, 305) - 0.5);
            double r = 1 + (f.R * own * warm - 1) * inside, g = 1 + (f.G * own - 1) * inside, b = 1 + (f.B * own * (2 - warm) - 1) * inside;
            double spots = crop == CountryCrop.Meadow || crop == CountryCrop.Moor ? 1 : 1 - 0.6 * inside;
            // Des nuances bien plus larges que les taches du pré, qui se répètent tous les 67 m.
            double wide = Noise(x / 410, z / 410, 307) * 0.6 + Noise(x / 173, z / 173, 309) * 0.4 - 0.5, tone = Noise(x / 620, z / 620, 311) - 0.5;
            r *= 1 + 0.44 * wide + 0.20 * tone;
            g *= 1 + 0.24 * wide;
            b *= 1 + 0.30 * wide - 0.24 * tone;
            // La lande : roussie, mauve par nappes (la bruyère), claire dans la rocaille.
            double heath = land.Heath * GroundRelief.Smooth((Noise(x / 58, z / 58, 201) - 0.30) / 0.3);
            Toward(ref r, ref g, ref b, 1.38, 0.82, 1.50, 0.75 * heath * (1 - land.Grey));
            Toward(ref r, ref g, ref b, 1.18, 0.86, 1.75, 0.80 * land.Grey);
            if (_water[Land(x, z)] < 30 + LandMeters)
            {
                double water = _relief.Water(x, z);
                double wet = 1 - GroundRelief.Smooth((water - 3) / 26);
                Toward(ref r, ref g, ref b, 0.74, 0.98, 0.78, 0.6 * wet);
            }
            return (r, g, b, spots);
        }

        private static void Toward(ref double r, ref double g, ref double b, double tr, double tg, double tb, double t)
        {
            r += (tr - r) * t;
            g += (tg - g) * t;
            b += (tb - b) * t;
        }

        /// <summary>
        /// L'image de teinte de toute la région : quatre octets par point, rang par rang vers +z : (facteur / 4) à la racine carrée (0,5 : rien ne change), puis la part
        /// des taches. <paramref name="cells"/> : ce que portent les carreaux déjà calculés (l'ombre au pied des arbres et des haies). Long : sur un fil de calcul.
        /// </summary>
        public byte[] Tint(IEnumerable<IReadOnlyList<CountryItem>>? cells = null, CancellationToken stop = default)
        {
            const int w = TintWidth, h = TintHeight;
            var pixels = new byte[w * h * 4];
            double sx = _grid.Columns * (double)CellMeters / w, sz = _grid.Rows * (double)CellMeters / h;
            var crops = new Dictionary<(long, long), CountryCrop>();   // une parcelle ne se tire qu'une fois
            for (int y = 0; y < h; y++)
            {
                stop.ThrowIfCancellationRequested();
                double z = _grid.OriginZ + (y + 0.5) * sz;
                for (int x = 0; x < w; x++)
                {
                    double wx = _grid.OriginX + (x + 0.5) * sx;
                    (long i, long j, double edge) = ParcelAt(wx, z);
                    if (!crops.TryGetValue((i, j), out CountryCrop crop)) crops.Add((i, j), crop = CropOf(i, j));
                    var t = TintAt(wx, z, CharacterAt(wx, z), i, j, edge, crop);
                    int at = (y * w + x) * 4;
                    pixels[at] = Encoded(t.R);
                    pixels[at + 1] = Encoded(t.G);
                    pixels[at + 2] = Encoded(t.B);
                    pixels[at + 3] = (byte)Math.Round(255 * Math.Max(0, Math.Min(1, t.Spots)));
                }
            }
            if (cells != null)
                foreach (IReadOnlyList<CountryItem> items in cells)
                {
                    stop.ThrowIfCancellationRequested();
                    Shade(pixels, items);
                }
            return pixels;
        }

        private static byte Encoded(double factor) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(Math.Sqrt(Math.Max(0, factor) / 4) * 255)));

        /// <summary>Assombrit le sol au pied de ce qui y pousse : au loin, où il n'y a plus d'ombres, un arbre tient au sol.</summary>
        public void Shade(byte[] pixels, IReadOnlyList<CountryItem> items)
        {
            const int w = TintWidth, h = TintHeight;
            double sx = _grid.Columns * (double)CellMeters / w, sz = _grid.Rows * (double)CellMeters / h;
            foreach (CountryItem item in items)
            {
                double radius, force;
                switch (item.Kind)
                {
                    case CountryKind.Tree: (radius, force) = (item.Width * 0.62, item.Species == CountrySpecies.Dead ? 0.15 : 0.42); break;
                    case CountryKind.Hedge: (radius, force) = (2.4, 0.20); break;
                    case CountryKind.Bush: (radius, force) = (item.Width * 0.8 + 0.8, 0.22); break;
                    case CountryKind.Wall: (radius, force) = (2.2, 0.12); break;
                    default: continue;
                }
                // Un peu au nord : le soleil des Vallons est au sud.
                double cx = (item.X - _grid.OriginX) / sx - 0.5 - 0.10 * item.Height / sx, cz = (item.Z - _grid.OriginZ) / sz - 0.5 + 0.16 * item.Height / sz, rx = radius / sx + 0.5, rz = radius / sz + 0.5;
                for (int y = Math.Max(0, (int)Math.Ceiling(cz - rz)); y <= Math.Min(h - 1, (int)Math.Floor(cz + rz)); y++)
                    for (int x = Math.Max(0, (int)Math.Ceiling(cx - rx)); x <= Math.Min(w - 1, (int)Math.Floor(cx + rx)); x++)
                    {
                        double d = ((x - cx) * (x - cx)) / (rx * rx) + ((y - cz) * (y - cz)) / (rz * rz);
                        if (d >= 1) continue;
                        double k = Math.Sqrt(1 - force * (1 - d));
                        int at = (y * w + x) * 4;
                        pixels[at] = (byte)(pixels[at] * k);
                        pixels[at + 1] = (byte)(pixels[at + 1] * k);
                        pixels[at + 2] = (byte)(pixels[at + 2] * k);
                    }
            }
        }
    }
}
