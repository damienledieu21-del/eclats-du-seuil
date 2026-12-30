using System;

namespace EdS.Runtime
{
    /// <summary>Tirage stable (le même à chaque lancement et sur chaque machine) d'après un identifiant : les pierres faites par le code.</summary>
    public sealed class StoneDice
    {
        private uint _state;

        public StoneDice(string id)
        {
            _state = unchecked((uint)StyleRules.Variant(id ?? string.Empty, int.MaxValue) * 2654435761u) | 1u;
            for (int i = 0; i < 4; i++) Next();
        }

        /// <summary>Un nombre de 0 (compris) à 1 (non compris).</summary>
        public double Next()
        {
            unchecked
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
            }
            return (_state >> 8) / 16777216.0;
        }

        public double Range(double min, double max) => min + (max - min) * Next();
    }

    /// <summary>
    /// V3.29.0 (campagne des Vallons) : les deux pierres dont sont faits les blocs de la carrière, les murs en ruine et les éboulis : un bloc taillé
    /// (arêtes abattues, faces bossues) et un rocher à facettes. Formes pures, en mètres, sans Unity, ajoutées à un maillage commun : une pile, un
    /// front de taille ou les rochers d'une case ne font qu'un dessin. Sommets propres à chaque facette (ombre nette, comme de la pierre cassée).
    /// </summary>
    public static class StoneShapes
    {
        /// <summary>Faces d'un bloc à faire : gauche et droite (x), dessous et dessus (y), arrière et avant (z).</summary>
        [Flags]
        public enum Faces { Left = 1, Right = 2, Bottom = 4, Top = 8, Back = 16, Front = 32, All = 63, Resting = 59 }

        /// <summary>
        /// Un bloc taillé centré en <paramref name="center"/>, de demi-axes <paramref name="ax"/>, <paramref name="ay"/>, <paramref name="az"/> :
        /// arêtes abattues de <paramref name="bevel"/> m, faces bombées ou creusées d'au plus <paramref name="bump"/> m, coins déplacés d'au plus
        /// <paramref name="wobble"/> m vers le dedans (le bloc ne sort jamais de ses axes, à la bosse près ; son dessous reste à plat). Texture en mètres / <paramref name="tile"/>.
        /// </summary>
        public static void Block(StyleMesh mesh, StoneDice dice, StyleVector center, StyleVector ax, StyleVector ay, StyleVector az, double bevel, double bump, double wobble,
            double tile, Faces faces = Faces.Resting)
        {
            if (mesh is null) throw new ArgumentNullException(nameof(mesh));
            if (dice is null) throw new ArgumentNullException(nameof(dice));
            double lx = Length(ax), ly = Length(ay), lz = Length(az);
            if (lx < 1e-4 || ly < 1e-4 || lz < 1e-4) return;
            StyleVector ux = ax * (1 / lx), uy = ay * (1 / ly), uz = az * (1 / lz);
            bevel = Math.Min(bevel, 0.45 * Math.Min(lx, Math.Min(ly, lz)));
            double scale = 1 / Math.Max(0.1, tile), du = dice.Next(), dv = dice.Next();
            bool On(Faces f) => (faces & f) != 0;
            bool left = On(Faces.Left), right = On(Faces.Right), bottom = On(Faces.Bottom), top = On(Faces.Top), back = On(Faces.Back), front = On(Faces.Front);
            var px = new StyleVector[8];
            var py = new StyleVector[8];
            var pz = new StyleVector[8];
            for (int k = 0; k < 8; k++)
            {
                double sx = (k & 1) == 0 ? -1 : 1, sy = (k & 2) == 0 ? -1 : 1, sz = (k & 4) == 0 ? -1 : 1;
                StyleVector corner = center + ax * sx + ay * sy + az * sz
                    + ux * (-sx * dice.Next() * wobble) + uy * (-sy * dice.Next() * wobble * (sy < 0 ? 0 : 0.45)) + uz * (-sz * dice.Next() * wobble);
                // Pas d'arête abattue vers une face absente (celle sur laquelle le bloc repose) : les faces voisines vont jusqu'au bout, sans jour dessous.
                double bx = (sx < 0 ? left : right) ? bevel : 0, by = (sy < 0 ? bottom : top) ? bevel : 0, bz = (sz < 0 ? back : front) ? bevel : 0;
                px[k] = corner + uy * (-sy * by) + uz * (-sz * bz);
                py[k] = corner + ux * (-sx * bx) + uz * (-sz * bz);
                pz[k] = corner + ux * (-sx * bx) + uy * (-sy * by);
            }
            (double, double) Uv(StyleVector p, int axis)
            {
                StyleVector d = p - center;
                double a = StyleVector.Dot(d, ux), b = StyleVector.Dot(d, uy), c = StyleVector.Dot(d, uz);
                return axis == 0 ? (c * scale + du, b * scale + dv) : axis == 1 ? (a * scale + du, c * scale + dv) : (a * scale + du, b * scale + dv);
            }
            void Face(StyleVector a, StyleVector b, StyleVector c, StyleVector d, StyleVector outward, int axis)
            {
                // Le creux ou la bosse n'est pas au milieu : une cassure, pas une pointe de diamant.
                double s = dice.Range(0.3, 0.7), r = dice.Range(0.3, 0.7);
                StyleVector middle = (a * (1 - s) + b * s) * (1 - r) + (d * (1 - s) + c * s) * r + outward * dice.Range(-bump, bump * 0.6);
                mesh.Triangle(a, b, middle, Uv(a, axis), Uv(b, axis), Uv(middle, axis), outward);
                mesh.Triangle(b, c, middle, Uv(b, axis), Uv(c, axis), Uv(middle, axis), outward);
                mesh.Triangle(c, d, middle, Uv(c, axis), Uv(d, axis), Uv(middle, axis), outward);
                mesh.Triangle(d, a, middle, Uv(d, axis), Uv(a, axis), Uv(middle, axis), outward);
            }
            if (left) Face(px[0], px[2], px[6], px[4], -ux, 0);
            if (right) Face(px[1], px[3], px[7], px[5], ux, 0);
            if (bottom) Face(py[0], py[1], py[5], py[4], -uy, 1);
            if (top) Face(py[2], py[3], py[7], py[6], uy, 1);
            if (back) Face(pz[0], pz[1], pz[3], pz[2], -uz, 2);
            if (front) Face(pz[4], pz[5], pz[7], pz[6], uz, 2);
            if (bevel < 1e-4) return;
            // Une arête se fait entre deux faces présentes ; un coin, entre trois.
            void Edge(bool made, StyleVector a, StyleVector b, StyleVector c, StyleVector d, StyleVector outward, int axis)
            {
                if (made) mesh.Quad(a, b, c, d, Uv(a, axis), Uv(b, axis), Uv(c, axis), Uv(d, axis), outward);
            }
            for (int s = 0; s < 4; s++)
            {
                bool one = (s & 1) != 0, two = (s & 2) != 0;
                double p = one ? 1 : -1, q = two ? 1 : -1;
                int xy = (one ? 1 : 0) | (two ? 2 : 0), xz = (one ? 1 : 0) | (two ? 4 : 0), yz = (one ? 2 : 0) | (two ? 4 : 0);
                Edge((one ? right : left) && (two ? top : bottom), px[xy], px[xy | 4], py[xy | 4], py[xy], ux * p + uy * q, 0);
                Edge((one ? right : left) && (two ? front : back), px[xz], px[xz | 2], pz[xz | 2], pz[xz], ux * p + uz * q, 0);
                Edge((one ? top : bottom) && (two ? front : back), py[yz], py[yz | 1], pz[yz | 1], pz[yz], uy * p + uz * q, 1);
            }
            for (int k = 0; k < 8; k++)
            {
                bool x = (k & 1) != 0, y = (k & 2) != 0, z = (k & 4) != 0;
                if ((x ? right : left) && (y ? top : bottom) && (z ? front : back))
                    mesh.Triangle(px[k], py[k], pz[k], Uv(px[k], 0), Uv(py[k], 0), Uv(pz[k], 0), ux * (x ? 1 : -1) + uy * (y ? 1 : -1) + uz * (z ? 1 : -1));
            }
        }

        /// <summary>
        /// Un rocher à facettes posé en <paramref name="foot"/> (son point au sol), de demi-longueur <paramref name="rx"/>, demi-largeur
        /// <paramref name="rz"/> et de <paramref name="height"/> m de haut, tourné de <paramref name="yaw"/> degrés, enterré de
        /// <paramref name="sink"/> m : des pans plats d'inclinaisons inégales, un sommet désaxé. Reste dans l'ovale (rx, rz).
        /// </summary>
        public static void Boulder(StyleMesh mesh, StoneDice dice, StyleVector foot, double rx, double rz, double height, double yaw, double sink, double tile)
        {
            if (mesh is null) throw new ArgumentNullException(nameof(mesh));
            if (dice is null) throw new ArgumentNullException(nameof(dice));
            if (!(rx > 0) || !(rz > 0) || !(height > 0)) return;
            int around = Math.Max(rx, rz) < 0.35 ? 5 : 7;
            double cos = Math.Cos(yaw * Math.PI / 180), sin = Math.Sin(yaw * Math.PI / 180), turn = dice.Range(0, 2 * Math.PI / around), scale = 1 / Math.Max(0.1, tile);
            double leanX = dice.Range(-0.22, 0.22) * rx, leanZ = dice.Range(-0.22, 0.22) * rz, du = dice.Next(), dv = dice.Next();
            // Anneaux : le pied (enterré), le ventre, l'épaule ; le dessus est un pan incliné.
            var rings = new StyleVector[3, around];
            double[] out0 = { 0.92, 1.0, 0.62 }, up = { -sink, height * 0.42, height * 0.86 };
            for (int r = 0; r < 3; r++)
                for (int i = 0; i < around; i++)
                {
                    double a = turn + 2 * Math.PI * (i + dice.Range(-0.18, 0.18)) / around, k = out0[r] * dice.Range(0.76, 1.0), part = r / 2.0;
                    double x = Math.Cos(a) * rx * k + leanX * part, z = Math.Sin(a) * rz * k + leanZ * part, y = r == 0 ? up[0] : up[r] + dice.Range(-0.13, 0.14) * height;
                    rings[r, i] = foot + new StyleVector(x * cos + z * sin, y, z * cos - x * sin);
                }
            var top = foot + new StyleVector((leanX * cos + leanZ * sin) * 1.1, height * dice.Range(0.93, 1.0), (leanZ * cos - leanX * sin) * 1.1);
            StyleVector heart = foot + new StyleVector(0, height * 0.35, 0);
            void Facet(StyleVector a, StyleVector b, StyleVector c)
            {
                StyleVector outward = (a + b + c) * (1 / 3.0) - heart, n = StyleVector.Cross(b - a, c - a);
                bool flat = Math.Abs(n.Y) > Math.Abs(n.X) + Math.Abs(n.Z);
                (double, double) Uv(StyleVector p) => flat ? (p.X * scale + du, p.Z * scale + dv) : ((Math.Abs(n.X) > Math.Abs(n.Z) ? p.Z : p.X) * scale + du, p.Y * scale + dv);
                mesh.Triangle(a, b, c, Uv(a), Uv(b), Uv(c), outward);
            }
            for (int i = 0; i < around; i++)
            {
                int j = (i + 1) % around;
                for (int r = 0; r < 2; r++)
                {
                    // La diagonale change d'un pan à l'autre : des facettes, pas un tonneau.
                    if (((i + r) & 1) == 0)
                    {
                        Facet(rings[r, i], rings[r, j], rings[r + 1, i]);
                        Facet(rings[r, j], rings[r + 1, j], rings[r + 1, i]);
                    }
                    else
                    {
                        Facet(rings[r, i], rings[r, j], rings[r + 1, j]);
                        Facet(rings[r, i], rings[r + 1, j], rings[r + 1, i]);
                    }
                }
                Facet(rings[2, i], rings[2, j], top);
            }
        }

        private static double Length(StyleVector v) => Math.Sqrt(StyleVector.Dot(v, v));
    }
}
