using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.2 : un sommet de la campagne, tel que la carte graphique le lit (36 octets) : place depuis le coin du carreau (m), normale (celle du houppier, pas celle de
    /// la carte) et balancement au vent, couleur (racine carrée de la lumière ; feuille : un facteur, 0,5 pour 1) et ouverture au ciel, puis en demi-nombres : place dans
    /// le rameau, genre (<see cref="CountryMesh.KindOf"/>) et tirage de la carte, écart au milieu de la carte (elle s'y replie) et hauteur au-dessus de son pied.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CountryVertex
    {
        public const int Bytes = 36;
        public float X, Y, Z;
        public sbyte Nx, Ny, Nz, Sway;
        public byte R, G, B, Open;
        public ushort U, V, Kind, Draw;
        public ushort Dx, Dy, Dz, Foot;
    }

    /// <summary>V3.29.2 : la matière d'une pièce pleine de la campagne.</summary>
    public enum CountrySolid { Bark = 0, Stones = 1, Rock = 2, Hay = 3 }

    /// <summary>
    /// V3.29.2 : le maillage d'un carreau de la campagne (<see cref="Countryside.Cell"/>), réuni en un seul dessin : de près, des houppiers en bouquets de rameaux autour
    /// de vraies branches ; de loin (<c>far</c>), les mêmes arbres en quelques grandes cartes, de la même matière, des mêmes couleurs et des mêmes normales. Les
    /// deux se relaient carte par carte dans le shader (tirage de chaque carte) : rien n'apparaît d'un coup. Sans Unity ; les tableaux se réemploient.
    /// </summary>
    public sealed partial class CountryMesh
    {
        /// <summary>Genre d'une feuille : essence + 16 × rameau ; d'une pièce pleine : <see cref="Solid"/> + matière.</summary>
        public const int Solid = 512;

        public static int KindOf(CountrySpecies species, int tile) => (int)species + 16 * tile;

        public CountryVertex[] Vertices { get; private set; } = new CountryVertex[4096];
        public int[] Indices { get; private set; } = new int[8192];
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }
        public int Triangles => IndexCount / 3;

        /// <summary>Hauteurs (m) du plus bas et du plus haut sommet.</summary>
        public float Low { get; private set; }
        public float High { get; private set; }

        private double _ox, _oz;
        private uint _state;
        private GroundRelief _relief = GroundRelief.Flat;

        /// <summary>Vide le maillage (les tableaux restent) ; son coin est (<paramref name="originX"/>, <paramref name="originZ"/>).</summary>
        public void Clear(double originX, double originZ)
        {
            VertexCount = IndexCount = 0;
            Low = float.MaxValue;
            High = float.MinValue;
            _ox = originX;
            _oz = originZ;
        }

        /// <summary>Ajoute les choses de <paramref name="items"/>, posées sur <paramref name="relief"/>. <paramref name="detail"/> : 1 sur un bon PC, moins ailleurs.</summary>
        public void Add(IReadOnlyList<CountryItem> items, GroundRelief relief, bool far, double detail = 1)
        {
            _relief = relief ?? throw new ArgumentNullException(nameof(relief));
            foreach (CountryItem item in items ?? throw new ArgumentNullException(nameof(items)))
            {
                _state = item.Seed | 1u;
                Next();
                double y = relief.Height(item.X, item.Z);
                switch (item.Kind)
                {
                    case CountryKind.Tree:
                        if (far) FarTree(item, y);
                        else NearTree(item, y, detail);
                        break;
                    case CountryKind.Bush: Bush(item, y, far, detail); break;
                    case CountryKind.Hedge: Hedge(item, far, detail); break;
                    case CountryKind.Wall: Wall(item, far); break;
                    case CountryKind.Rock: if (!far) Rock(item.X, y - 0.22 * item.Height, item.Z, item.Width / 2, item.Height * 1.2, item.Height > 0.42 ? 1 : 0); break;
                    case CountryKind.Scree: if (!far) Scree(item); break;
                    case CountryKind.Hay: Hay(item, y, far); break;
                    default: if (!far) Tussock(item, y); break;
                }
            }
        }

        // --- Outils ------------------------------------------------------------------------------------------------------------------------------

        private double Next()
        {
            unchecked
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state >> 8) / 16777216.0;
            }
        }

        private double Spread() => Next() * 2 - 1;

        private readonly struct V3
        {
            public readonly double X, Y, Z;

            public V3(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
            public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
            public V3 Cross(V3 b) => new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
            public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

            public V3 Unit
            {
                get
                {
                    double l = Length;
                    return l < 1e-9 ? new V3(0, 1, 0) : this * (1 / l);
                }
            }
        }

        private static readonly V3 Up = new V3(0, 1, 0);

        private V3 Any() => new V3(Spread(), Spread(), Spread());

        /// <summary>Un nombre en demi-précision (16 bits), arrondi au plus proche ; borné au plus grand demi-nombre fini.</summary>
        public static ushort Half(double value)
        {
            if (double.IsNaN(value)) return 0;
            int sign = value < 0 ? 0x8000 : 0;
            double v = Math.Min(65504, Math.Abs(value));
            if (v < 6.103515625e-5) return (ushort)(sign | (int)Math.Round(v / 5.9604644775390625e-8));
            int e = (int)Math.Floor(Math.Log(v) / Math.Log(2));
            double p = Math.Pow(2, e);
            if (v < p) p = Math.Pow(2, --e);
            else if (v >= 2 * p) p = Math.Pow(2, ++e);
            int m = (int)Math.Round((v / p - 1) * 1024);
            return (ushort)(sign | (((e + 15) << 10) + m));
        }

        private static sbyte Signed(double v) => (sbyte)Math.Max(-127, Math.Min(127, (int)Math.Round(v * 127)));

        private static byte Part(double v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v * 255)));

        private int Vertex(V3 p, V3 n, double sway, (double R, double G, double B) color, double open, double u, double v, int kind, ushort draw, V3 off, double foot)
        {
            if (VertexCount == Vertices.Length)
            {
                var more = new CountryVertex[Vertices.Length * 2];
                Array.Copy(Vertices, more, VertexCount);
                Vertices = more;
            }
            ref CountryVertex o = ref Vertices[VertexCount];
            o.X = (float)(p.X - _ox);
            o.Y = (float)p.Y;
            o.Z = (float)(p.Z - _oz);
            o.Nx = Signed(n.X);
            o.Ny = Signed(n.Y);
            o.Nz = Signed(n.Z);
            o.Sway = Signed(sway);
            o.R = Part(color.R);
            o.G = Part(color.G);
            o.B = Part(color.B);
            o.Open = Part(open);
            o.U = Half(u);
            o.V = Half(v);
            o.Kind = Half(kind);
            o.Draw = draw;
            o.Dx = Half(off.X);
            o.Dy = Half(off.Y);
            o.Dz = Half(off.Z);
            o.Foot = Half(foot);
            Low = Math.Min(Low, o.Y);
            High = Math.Max(High, o.Y);
            return VertexCount++;
        }

        private void Triangle(int a, int b, int c)
        {
            if (IndexCount + 3 > Indices.Length)
            {
                var more = new int[Indices.Length * 2];
                Array.Copy(Indices, more, IndexCount);
                Indices = more;
            }
            Indices[IndexCount++] = a;
            Indices[IndexCount++] = b;
            Indices[IndexCount++] = c;
        }

        /// <summary>Une carte de feuillage : milieu, demi-côtés (vers la droite, vers le bout du rameau), normale du houppier.</summary>
        private void Card(V3 c, V3 u, V3 v, V3 n, CountrySpecies species, int tile, (double R, double G, double B) tint, double open, double sway, double foot)
        {
            int kind = KindOf(species, tile);
            ushort draw = Half(Next());
            double flip = Next() < 0.5 ? 0 : 1;
            int a = Vertex(c - u - v, n, sway * 0.8, tint, open * 0.92, flip, 0, kind, draw, u * -1 - v, foot);
            Vertex(c + u - v, n, sway * 0.8, tint, open * 0.92, 1 - flip, 0, kind, draw, u - v, foot);
            Vertex(c - u + v, n, sway, tint, open, flip, 1, kind, draw, v - u, foot);
            Vertex(c + u + v, n, sway, tint, open, 1 - flip, 1, kind, draw, u + v, foot);
            Triangle(a, a + 2, a + 1);
            Triangle(a + 1, a + 2, a + 3);
        }

        /// <summary>Une carte tournée vers <paramref name="face"/>, son rameau poussant vers <paramref name="grow"/>.</summary>
        private void Leafy(V3 c, V3 face, V3 grow, double half, double tall, V3 n, CountrySpecies species, int tile, (double, double, double) tint, double open, double sway, double foot)
        {
            V3 f = face.Unit, v = (grow - f * grow.Dot(f)).Unit;
            V3 u = v.Cross(f).Unit;
            Card(c, u * half, v * tall, n.Unit, species, tile, tint, open, sway, foot);
        }

        /// <summary>Un tronc, une branche : un fût à <paramref name="sides"/> pans d'un point à l'autre.</summary>
        private void Limb(V3 a, V3 b, double ra, double rb, int sides, (double R, double G, double B) color, double open, double foot)
        {
            V3 d = (b - a).Unit, u = (Math.Abs(d.Y) < 0.9 ? Up : new V3(1, 0, 0)).Cross(d).Unit, v = d.Cross(u);
            ushort draw = Half(Next());
            double length = (b - a).Length, turn = Next();
            int start = VertexCount;
            for (int i = 0; i <= sides; i++)
            {
                double t = i * Math.PI * 2 / sides + turn;
                V3 n = u * Math.Cos(t) + v * Math.Sin(t);
                V3 p = a + n * ra, q = b + n * rb;
                // L'écart mène à l'axe : une branche qui se replie s'amincit, puis disparaît.
                Vertex(p, n, 0, color, open * 0.8, i / (double)sides * Math.PI * 2 * ra, 0, Solid + (int)CountrySolid.Bark, draw, n * ra, foot);
                Vertex(q, n, 0.35 * Math.Min(1, (b.Y - a.Y) / 6), color, open, i / (double)sides * Math.PI * 2 * ra, length, Solid + (int)CountrySolid.Bark, draw, n * rb, foot + (b.Y - a.Y));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = start + 2 * i;
                Triangle(k, k + 1, k + 2);
                Triangle(k + 2, k + 1, k + 3);
            }
        }

        private static (double R, double G, double B) Root(double r, double g, double b) => (Math.Sqrt(r), Math.Sqrt(g), Math.Sqrt(b));

        private static (double R, double G, double B) Bark(CountrySpecies species) => species switch
        {
            CountrySpecies.Birch => Root(0.46, 0.44, 0.40),
            CountrySpecies.Beech => Root(0.150, 0.142, 0.124),
            CountrySpecies.Pine => Root(0.104, 0.074, 0.053),
            CountrySpecies.Dead => Root(0.200, 0.186, 0.166),
            CountrySpecies.Willow => Root(0.120, 0.098, 0.070),
            _ => Root(0.088, 0.068, 0.049),
        };

        /// <summary>Teinte propre d'un arbre : un peu plus clair ou plus jaune que son voisin (0,5 : la couleur de l'essence).</summary>
        private (double R, double G, double B) Own(double wide = 0.09)
        {
            double light = 0.5 * (1 + wide * Spread()), warm = 1 + 0.6 * wide * Spread();
            return (light * warm, light, light * (2 - warm));
        }
    }
}
