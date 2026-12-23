using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 23 décembre 2026 (« de grandes plaques d'herbe verte aux bords anguleux percent la neige » sur la place du Bourg) : la nappe de neige
    /// du sol peint. L'ancienne prenait une hauteur tous les 2,4 m environ (<c>TerrainSnowStep</c>), 3 cm au-dessus du sol, qui en a une tous les
    /// 0,9 m ou moins : partout où il est bombé, le sol passait au travers, et la coupe des deux maillages faisait ces facettes. Celle-ci prend
    /// <b>les points mêmes du sol</b> : une grande maille là où elle le suit à <see cref="Tolerance"/> près, toutes ses petites mailles ailleurs, sans
    /// fente entre les deux ; elle passe toujours par la plus haute des deux diagonales d'une maille : elle n'est jamais sous le sol, à la tolérance
    /// près, que <see cref="Lift"/> couvre. Sans Unity, sur n'importe quel fil. Affichage seulement.
    /// </summary>
    public sealed class SnowSheet
    {
        /// <summary>Écart (m) au sol permis à une grande maille.</summary>
        public const double Tolerance = 0.035;

        /// <summary>Hauteur (m) de la neige au-dessus du sol, ajoutée par le shader : plus que la tolérance et que les pas de la carte des hauteurs (13 mm).</summary>
        public const double Lift = 0.05;

        /// <summary>
        /// Au loin, Unity simplifie le sol jusqu'à <c>heightmapPixelError</c> pixels d'écart : le shader lève la neige de cette part de l'écart permis, et
        /// de <see cref="FarLiftMost"/> m au plus.
        /// </summary>
        public const double FarLiftShare = 0.6, FarLiftMost = 0.3;

        /// <summary>Petites mailles par côté d'une grande.</summary>
        public const int Block = 4;

        private SnowSheet(float[] positions, float[] normals, int[] triangles, int fine, int blocks)
        {
            Positions = positions;
            Normals = normals;
            Triangles = triangles;
            FineBlocks = fine;
            Blocks = blocks;
        }

        /// <summary>Sommets (x, y, z), depuis le coin du terrain (m) ; normales, prises sur le sol fin (aucune facette dans la lumière).</summary>
        public float[] Positions { get; }

        public float[] Normals { get; }

        /// <summary>Triangles, face vers le haut (Unity).</summary>
        public int[] Triangles { get; }

        public int VertexCount => Positions.Length / 3;

        /// <summary>Grandes mailles dessinées finement, sur <see cref="Blocks"/>.</summary>
        public int FineBlocks { get; }

        public int Blocks { get; }

        /// <summary>
        /// La nappe d'un sol dont <paramref name="heights"/> donne les hauteurs (rangée selon z, colonne selon x ; 0 à 1 de <paramref name="height"/> m,
        /// comme <c>TerrainData.GetHeights</c>), large de <paramref name="width"/> et profond de <paramref name="depth"/> m.
        /// </summary>
        public static SnowSheet Build(float[,] heights, double width, double depth, double height)
        {
            if (heights is null) throw new ArgumentNullException(nameof(heights));
            int rows = heights.GetLength(0) - 1, columns = heights.GetLength(1) - 1;
            if (rows < 1 || columns < 1) throw new ArgumentException("Au moins deux points par côté.", nameof(heights));
            double dx = width / columns, dz = depth / rows;
            int br = (rows + Block - 1) / Block, bc = (columns + Block - 1) / Block;
            double Y(int r, int c) => heights[r, c] * height;
            int End(int b, int most) => Math.Min(most, (b + 1) * Block);

            // Une grande maille suit-elle le sol ? Comparée à chaque point, avec la diagonale qu'elle prendra, et avec le milieu d'un éventail.
            bool Far(int i, int j)
            {
                int r0 = i * Block, r1 = End(i, rows), c0 = j * Block, c1 = End(j, columns);
                double a = Y(r0, c0), b = Y(r0, c1), d = Y(r1, c0), e = Y(r1, c1), centre = Y((r0 + r1) / 2, (c0 + c1) / 2);
                bool main = a + e >= b + d;
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        double v = (r - r0) / (double)(r1 - r0), u = (c - c0) / (double)(c1 - c0), here = Y(r, c);
                        double flat = main ? (u >= v ? a + (b - a) * u + (e - b) * v : a + (d - a) * v + (e - d) * u)
                            : (u + v <= 1 ? a + (b - a) * u + (d - a) * v : e + (d - e) * (1 - u) + (b - e) * (1 - v));
                        if (Math.Abs(here - flat) > Tolerance || Math.Abs(here - FanAt(u, v, a, b, d, e, centre)) > Tolerance) return true;
                    }
                return false;
            }
            var fine = new bool[br, bc];
            int count = 0;
            for (int i = 0; i < br; i++)
                for (int j = 0; j < bc; j++)
                    if (Far(i, j))
                    {
                        fine[i, j] = true;
                        count++;
                    }
            bool Fine(int i, int j) => i >= 0 && j >= 0 && i < br && j < bc && fine[i, j];

            var index = new int[checked((rows + 1) * (columns + 1))];   // 0 : pas encore pris ; sinon rang + 1
            var positions = new List<float>();
            var normals = new List<float>();
            var triangles = new List<int>();
            int Vertex(int r, int c)
            {
                int key = r * (columns + 1) + c;
                if (index[key] > 0) return index[key] - 1;
                int at = positions.Count / 3;
                index[key] = at + 1;
                positions.Add((float)(c * dx));
                positions.Add((float)Y(r, c));
                positions.Add((float)(r * dz));
                int w = Math.Max(0, c - 1), o = Math.Min(columns, c + 1), s = Math.Max(0, r - 1), n = Math.Min(rows, r + 1);
                double gx = (Y(r, o) - Y(r, w)) / ((o - w) * dx), gz = (Y(n, c) - Y(s, c)) / ((n - s) * dz), l = Math.Sqrt(gx * gx + gz * gz + 1);
                normals.Add((float)(-gx / l));
                normals.Add((float)(1 / l));
                normals.Add((float)(-gz / l));
                return at;
            }
            void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            // a (r0, c0), b (r0, c1), d (r1, c0), e (r1, c1) : la diagonale la plus haute.
            void Quad(int r0, int c0, int r1, int c1)
            {
                int a = Vertex(r0, c0), b = Vertex(r0, c1), d = Vertex(r1, c0), e = Vertex(r1, c1);
                if (Y(r0, c0) + Y(r1, c1) >= Y(r0, c1) + Y(r1, c0))
                {
                    Triangle(a, e, b);
                    Triangle(a, d, e);
                }
                else
                {
                    Triangle(a, d, b);
                    Triangle(b, d, e);
                }
            }
            var ring = new List<int>();
            for (int i = 0; i < br; i++)
                for (int j = 0; j < bc; j++)
                {
                    int r0 = i * Block, r1 = End(i, rows), c0 = j * Block, c1 = End(j, columns);
                    if (fine[i, j])
                    {
                        for (int r = r0; r < r1; r++)
                            for (int c = c0; c < c1; c++) Quad(r, c, r + 1, c + 1);
                        continue;
                    }
                    bool south = Fine(i - 1, j), north = Fine(i + 1, j), west = Fine(i, j - 1), east = Fine(i, j + 1);
                    if (!south && !north && !west && !east)
                    {
                        Quad(r0, c0, r1, c1);
                        continue;
                    }
                    // À côté d'une maille fine : un éventail dont le bord prend tous les points de la voisine (aucune fente).
                    ring.Clear();
                    for (int r = r0; r < r1; r += west ? 1 : r1 - r0) ring.Add(Vertex(r, c0));
                    for (int c = c0; c < c1; c += north ? 1 : c1 - c0) ring.Add(Vertex(r1, c));
                    for (int r = r1; r > r0; r -= east ? 1 : r1 - r0) ring.Add(Vertex(r, c1));
                    for (int c = c1; c > c0; c -= south ? 1 : c1 - c0) ring.Add(Vertex(r0, c));
                    int middle = Vertex((r0 + r1) / 2, (c0 + c1) / 2);
                    for (int k = 0; k < ring.Count; k++)
                        if (ring[k] != middle && ring[(k + 1) % ring.Count] != middle) Triangle(middle, ring[k], ring[(k + 1) % ring.Count]);
                }
            return new SnowSheet(positions.ToArray(), normals.ToArray(), triangles.ToArray(), count, br * bc);
        }

        /// <summary>Hauteur d'un éventail (quatre coins et un milieu) en (u, v) de 0 à 1.</summary>
        private static double FanAt(double u, double v, double a, double b, double d, double e, double centre)
        {
            double x = u - 0.5, z = v - 0.5, t = 2 * Math.Max(Math.Abs(x), Math.Abs(z));
            if (t < 1e-9) return centre;
            bool acrossX = Math.Abs(x) >= Math.Abs(z);
            double side = 0.5 + (acrossX ? z : x) / t;
            double rim = acrossX ? (x < 0 ? a + (d - a) * side : b + (e - b) * side) : (z < 0 ? a + (b - a) * side : d + (e - d) * side);
            return centre + (rim - centre) * t;
        }
    }
}
