using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>Une finesse d'une tuile de neige : sommets (depuis le coin du terrain, m), normales prises sur le sol fin, triangles face vers le haut (Unity).</summary>
    public sealed class SnowMesh
    {
        internal SnowMesh(float[] positions, float[] normals, int[] triangles)
        {
            Positions = positions;
            Normals = normals;
            Triangles = triangles;
        }

        public float[] Positions { get; }
        public float[] Normals { get; }
        public int[] Triangles { get; }
        public int VertexCount => Positions.Length / 3;
    }

    /// <summary>Une tuile de la nappe : ses finesses (la plus fine d'abord ; mêmes bords pour toutes) et sa boîte (m, depuis le coin du terrain).</summary>
    public sealed class SnowTile
    {
        internal SnowTile(SnowMesh[] levels)
        {
            Levels = levels;
            float[] p = levels[0].Positions;
            MinX = MinY = MinZ = float.MaxValue;
            MaxX = MaxY = MaxZ = float.MinValue;
            for (int i = 0; i < p.Length; i += 3)
            {
                MinX = Math.Min(MinX, p[i]);
                MaxX = Math.Max(MaxX, p[i]);
                MinY = Math.Min(MinY, p[i + 1]);
                MaxY = Math.Max(MaxY, p[i + 1]);
                MinZ = Math.Min(MinZ, p[i + 2]);
                MaxZ = Math.Max(MaxZ, p[i + 2]);
            }
        }

        public IReadOnlyList<SnowMesh> Levels { get; }
        public float MinX { get; }
        public float MinY { get; }
        public float MinZ { get; }
        public float MaxX { get; }
        public float MaxY { get; }
        public float MaxZ { get; }

        /// <summary>Distance (m) du point (depuis le coin du terrain) à la boîte.</summary>
        public double Distance(double x, double y, double z)
        {
            double dx = Math.Max(0, Math.Max(MinX - x, x - MaxX)), dy = Math.Max(0, Math.Max(MinY - y, y - MaxY)), dz = Math.Max(0, Math.Max(MinZ - z, z - MaxZ));
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>
    /// Finesses de la nappe selon la machine : écart (m) au sol permis à une grande maille (<see cref="Tolerances"/>), à partir de quelle distance (m) de la
    /// caméra (<see cref="From"/>, 0 d'abord), et hauteur (m) de la neige près d'elle (<see cref="Lift"/>).
    /// </summary>
    public sealed class SnowDetail
    {
        private SnowDetail(double lift, double[] tolerances, double[] from)
        {
            Lift = lift;
            Tolerances = tolerances;
            From = from;
        }

        public double Lift { get; }
        public IReadOnlyList<double> Tolerances { get; }
        public IReadOnlyList<double> From { get; }

        private static readonly SnowDetail Computer = new SnowDetail(0.03, new[] { 0.012, 0.035, 0.12 }, new double[] { 0, 45, 90 });
        private static readonly SnowDetail Phone = new SnowDetail(0.05, new[] { 0.035, 0.07, 0.15 }, new double[] { 0, 45, 80 });

        public static SnowDetail For(DeviceTier tier) => tier == DeviceTier.Phone ? Phone : Computer;

        /// <summary>Finesse d'une tuile à <paramref name="distance"/> m ; <paramref name="shown"/> : celle qu'elle a (3 m de marge pour en prendre une plus grossière).</summary>
        public int LevelAt(double distance, int shown)
        {
            int level = 0;
            while (level + 1 < From.Count && distance >= From[level + 1] + (level + 1 > shown ? 3 : 0)) level++;
            return level;
        }
    }

    /// <summary>
    /// Essai du 23 décembre 2026 (« de grandes plaques d'herbe verte aux bords anguleux percent la neige » sur la place du Bourg) : la nappe de neige
    /// du sol peint. L'ancienne prenait une hauteur tous les 2,4 m environ, 3 cm au-dessus du sol, qui en a une tous les 0,9 m ou moins : partout où
    /// il est bombé, le sol passait au travers, et la coupe des deux maillages faisait ces facettes. Celle-ci prend <b>les points mêmes du sol</b> :
    /// une grande maille là où elle le suit d'assez près, toutes ses petites mailles ailleurs, sans fente entre les deux ; elle passe toujours par la plus
    /// haute des deux diagonales d'une maille : elle n'est jamais sous le sol, à la tolérance près, que sa hauteur (<see cref="LiftAt"/>) couvre.
    /// Relecture indépendante de la PR #429 : découpée en tuiles, que la caméra trie, chacune en trois finesses selon sa distance ; les mailles du bord d'une
    /// tuile sont les mêmes à toutes les finesses : aucune fente entre deux tuiles. Sans Unity, sur n'importe quel fil. Affichage seulement.
    /// </summary>
    public sealed class SnowSheet
    {
        /// <summary>Arrondi (m) de la carte des hauteurs de Unity (16 bits sur 420 m).</summary>
        public const double HeightStep = 0.013;

        /// <summary>
        /// Relecture indépendante de la PR #429 (la neige flottait de 9 à 12 cm dès 14 m) : la neige garde sa hauteur jusqu'à <see cref="FarFrom"/> m de la
        /// caméra ; ensuite elle monte de <see cref="FarSlope"/> m par mètre (ou de <see cref="FarLiftShare"/> de l'écart que Unity s'autorise en
        /// simplifiant le sol, s'il est plus grand), de <see cref="FarLiftMost"/> m au plus.
        /// </summary>
        public const double FarFrom = 28, FarSlope = 0.0035, FarLiftShare = 0.6, FarLiftMost = 0.3;

        /// <summary>Écart (pixels) laissé au sol de Unity tant qu'il neige : plus fin que d'ordinaire, la neige est tout près de lui.</summary>
        public const float GroundError = 1.5f;

        /// <summary>Petites mailles par côté d'une grande ; tuiles par côté de la nappe.</summary>
        public const int Block = 4, TilesPerSide = 8;

        private SnowSheet(SnowTile[] tiles) => Tiles = tiles;

        public IReadOnlyList<SnowTile> Tiles { get; }

        /// <summary>Hauteur (m) au moins de la neige au-dessus du sol à <paramref name="distance"/> m de la caméra (même calcul que <c>NeigeSol.hlsl</c>).</summary>
        public static double LiftAt(double lift, double distance) => lift + Math.Min(FarLiftMost, Math.Max(0, distance - FarFrom) * FarSlope);

        /// <summary>
        /// La nappe d'un sol dont <paramref name="heights"/> donne les hauteurs (rangée selon z, colonne selon x ; 0 à 1 de <paramref name="height"/> m,
        /// comme <c>TerrainData.GetHeights</c>), large de <paramref name="width"/> et profond de <paramref name="depth"/> m.
        /// </summary>
        public static SnowSheet Build(float[,] heights, double width, double depth, double height, SnowDetail detail)
        {
            if (detail is null) throw new ArgumentNullException(nameof(detail));
            if (heights is null) throw new ArgumentNullException(nameof(heights));
            int rows = heights.GetLength(0) - 1, columns = heights.GetLength(1) - 1;
            if (rows < 1 || columns < 1) throw new ArgumentException("Au moins deux points par côté.", nameof(heights));
            double dx = width / columns, dz = depth / rows;
            int br = (rows + Block - 1) / Block, bc = (columns + Block - 1) / Block;
            double Y(int r, int c) => heights[r, c] * height;
            int End(int b, int most) => Math.Min(most, (b + 1) * Block);

            int tile = Math.Max(1, (Math.Max(br, bc) + TilesPerSide - 1) / TilesPerSide);   // grandes mailles par côté d'une tuile

            // L'écart d'une grande maille au sol, comparée à chaque point, avec la diagonale qu'elle prendra, et avec le milieu d'un éventail.
            double Gap(int i, int j)
            {
                double worst = 0;
                int r0 = i * Block, r1 = End(i, rows), c0 = j * Block, c1 = End(j, columns);
                double a = Y(r0, c0), b = Y(r0, c1), d = Y(r1, c0), e = Y(r1, c1), centre = Y((r0 + r1) / 2, (c0 + c1) / 2);
                bool main = a + e >= b + d;
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        double v = (r - r0) / (double)(r1 - r0), u = (c - c0) / (double)(c1 - c0), here = Y(r, c);
                        double flat = main ? (u >= v ? a + (b - a) * u + (e - b) * v : a + (d - a) * v + (e - d) * u)
                            : (u + v <= 1 ? a + (b - a) * u + (d - a) * v : e + (d - e) * (1 - u) + (b - e) * (1 - v));
                        worst = Math.Max(worst, Math.Max(Math.Abs(here - flat), Math.Abs(here - FanAt(u, v, a, b, d, e, centre))));
                    }
                return worst;
            }
            var gaps = new double[br, bc];
            for (int i = 0; i < br; i++)
                for (int j = 0; j < bc; j++) gaps[i, j] = Gap(i, j);
            int level = 0;
            // Au bord de sa tuile, une maille garde la règle de la plus fine : deux tuiles voisines se touchent toujours aux mêmes points.
            bool Rim(int i, int most) => i % tile == 0 || i % tile == tile - 1 || i == most - 1;
            bool Fine(int i, int j) => i >= 0 && j >= 0 && i < br && j < bc && gaps[i, j] > detail.Tolerances[Rim(i, br) || Rim(j, bc) ? 0 : level];

            var index = new int[checked((rows + 1) * (columns + 1))];   // 0 : pas encore pris ; sinon rang + 1
            var keys = new List<int>();
            var positions = new List<float>();
            var normals = new List<float>();
            var triangles = new List<int>();
            int Vertex(int r, int c)
            {
                int key = r * (columns + 1) + c;
                if (index[key] > 0) return index[key] - 1;
                int at = positions.Count / 3;
                index[key] = at + 1;
                keys.Add(key);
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
            void Blocks(int i0, int j0)
            {
                for (int i = i0; i < Math.Min(br, i0 + tile); i++)
                    for (int j = j0; j < Math.Min(bc, j0 + tile); j++)
                    {
                        int r0 = i * Block, r1 = End(i, rows), c0 = j * Block, c1 = End(j, columns);
                        if (Fine(i, j))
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
            }
            var tiles = new List<SnowTile>();
            for (int i = 0; i < br; i += tile)
                for (int j = 0; j < bc; j += tile)
                {
                    var levels = new SnowMesh[detail.Tolerances.Count];
                    for (level = 0; level < levels.Length; level++)
                    {
                        Blocks(i, j);
                        levels[level] = new SnowMesh(positions.ToArray(), normals.ToArray(), triangles.ToArray());
                        foreach (int key in keys) index[key] = 0;
                        keys.Clear();
                        positions.Clear();
                        normals.Clear();
                        triangles.Clear();
                    }
                    tiles.Add(new SnowTile(levels));
                }
            return new SnowSheet(tiles.ToArray());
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
