using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : un sommet de l'enveloppe, avant et après la cuisson de la lumière.</summary>
    internal struct ShellVertex
    {
        internal float X, Y, Z, Nx, Ny, Nz;
        /// <summary>Le sens de <see cref="U"/> (longueur 1) sur une maçonnerie ; nul sur la roche, peinte par trois projections.</summary>
        internal float Tx, Ty, Tz;
        /// <summary>De quel côté monte <see cref="V"/> : +1 ou −1 fois (normale × sens de U) ; posé par <see cref="ShellBuilder.Frames"/>.</summary>
        internal float Tw;
        internal float U, V;
        /// <summary>Humidité, lueur propre (fissure, minerai, algues), part du sol, part du bois (ou du fer), salissure ou mousse, nuance.</summary>
        internal float Wet, Glow, Floor, Wood, Dirt, Tint;
        /// <summary>Lumière cuite (R, G, B), part du jour, sens moyen d'où elle vient, ombre de contact.</summary>
        internal float R, G, B, Day, Dx, Dy, Dz, Shade;
    }

    /// <summary>
    /// V3.28.0 : un morceau de l'enveloppe, prêt pour Unity. Tableaux à plat : places et normales (3 par sommet), sens (4), couleurs (4 octets : racine de
    /// la lumière cuite sur <see cref="LightMost"/>, puis ombre de contact), et trois jeux de coordonnées (4 par sommet) :
    /// (u, v, jour, humidité), (sens de la lumière cuite, lueur), (sol, bois, salissure, nuance).
    /// </summary>
    public sealed class ShellPiece
    {
        /// <summary>La plus forte lumière cuite que les couleurs savent écrire (Dessous.hlsl : DESSOUS_LUMIERE).</summary>
        public const double LightMost = 6.0;

        internal ShellPiece(string name, string? obstacle, IReadOnlyList<ShellVertex> v, int[] triangles)
        {
            Name = name;
            Obstacle = obstacle;
            Triangles = triangles;
            int n = v.Count;
            Positions = new float[n * 3];
            Normals = new float[n * 3];
            Tangents = new float[n * 4];
            Colors = new byte[n * 4];
            Uv0 = new float[n * 4];
            Uv1 = new float[n * 4];
            Uv2 = new float[n * 4];
            Min = (double.MaxValue, double.MaxValue, double.MaxValue);
            Max = (double.MinValue, double.MinValue, double.MinValue);
            for (int i = 0; i < n; i++)
            {
                ShellVertex s = v[i];
                int a = i * 3, b = i * 4;
                Positions[a] = s.X;
                Positions[a + 1] = s.Y;
                Positions[a + 2] = s.Z;
                Normals[a] = s.Nx;
                Normals[a + 1] = s.Ny;
                Normals[a + 2] = s.Nz;
                Tangents[b] = s.Tx;
                Tangents[b + 1] = s.Ty;
                Tangents[b + 2] = s.Tz;
                Tangents[b + 3] = s.Tw < 0 ? -1f : 1f;
                Colors[b] = Code(s.R);
                Colors[b + 1] = Code(s.G);
                Colors[b + 2] = Code(s.B);
                Colors[b + 3] = (byte)Math.Round(255 * DungeonNoise.Clamp01(s.Shade));
                Uv0[b] = s.U;
                Uv0[b + 1] = s.V;
                Uv0[b + 2] = s.Day;
                Uv0[b + 3] = s.Wet;
                Uv1[b] = s.Dx;
                Uv1[b + 1] = s.Dy;
                Uv1[b + 2] = s.Dz;
                Uv1[b + 3] = s.Glow;
                Uv2[b] = s.Floor;
                Uv2[b + 1] = s.Wood;
                Uv2[b + 2] = s.Dirt;
                Uv2[b + 3] = s.Tint;
                Min = (Math.Min(Min.X, s.X), Math.Min(Min.Y, s.Y), Math.Min(Min.Z, s.Z));
                Max = (Math.Max(Max.X, s.X), Math.Max(Max.Y, s.Y), Math.Max(Max.Z, s.Z));
            }
        }

        private static byte Code(float light) => (byte)Math.Round(255 * Math.Sqrt(DungeonNoise.Clamp01(light / LightMost)));

        public string Name { get; }
        /// <summary>L'obstacle (pilier mince) que ce morceau dessine seul, pour s'effacer quand il cache le héros ; null : un carré de l'enveloppe.</summary>
        public string? Obstacle { get; }
        public int VertexCount => Positions.Length / 3;
        public float[] Positions { get; }
        public float[] Normals { get; }
        public float[] Tangents { get; }
        public byte[] Colors { get; }
        public float[] Uv0 { get; }
        public float[] Uv1 { get; }
        public float[] Uv2 { get; }
        public int[] Triangles { get; }
        public (double X, double Y, double Z) Min { get; }
        public (double X, double Y, double Z) Max { get; }
    }

    /// <summary>V3.28.0 : les sommets et les triangles en cours de fabrication.</summary>
    internal sealed class ShellBuilder
    {
        internal readonly List<ShellVertex> Vertices = new List<ShellVertex>(60000);
        internal readonly List<int> Triangles = new List<int>(200000);

        internal int Add(in ShellVertex v)
        {
            Vertices.Add(v);
            return Vertices.Count - 1;
        }

        /// <summary>Un triangle ; retourné s'il regarde à l'opposé de ses normales ; ignoré s'il n'a pas de surface.</summary>
        internal void Triangle(int a, int b, int c)
        {
            if (a == b || b == c || a == c) return;
            ShellVertex p = Vertices[a], q = Vertices[b], r = Vertices[c];
            double ux = q.X - p.X, uy = q.Y - p.Y, uz = q.Z - p.Z, vx = r.X - p.X, vy = r.Y - p.Y, vz = r.Z - p.Z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            if (x * x + y * y + z * z < 1e-13) return;
            bool turned = x * (p.Nx + q.Nx + r.Nx) + y * (p.Ny + q.Ny + r.Ny) + z * (p.Nz + q.Nz + r.Nz) < 0;
            Triangles.Add(a);
            Triangles.Add(turned ? c : b);
            Triangles.Add(turned ? b : c);
        }

        internal void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>Un quadrilatère dont on connaît le devant (x, y, z), quelles que soient ses normales adoucies.</summary>
        internal void Facing(int a, int b, int c, int d, double x, double y, double z)
        {
            ShellVertex p = Vertices[a], q = Vertices[b], r = Vertices[c], s = Vertices[d];
            double ux = r.X - p.X, uy = r.Y - p.Y, uz = r.Z - p.Z, vx = s.X - q.X, vy = s.Y - q.Y, vz = s.Z - q.Z;
            bool turned = (uy * vz - uz * vy) * x + (uz * vx - ux * vz) * y + (ux * vy - uy * vx) * z < 0;
            if (turned) (b, d) = (d, b);
            One(a, b, c);
            One(a, c, d);
        }

        private void One(int a, int b, int c)
        {
            ShellVertex p = Vertices[a], q = Vertices[b], r = Vertices[c];
            double ux = q.X - p.X, uy = q.Y - p.Y, uz = q.Z - p.Z, vx = r.X - p.X, vy = r.Y - p.Y, vz = r.Z - p.Z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            if (a == b || b == c || a == c || x * x + y * y + z * z < 1e-13) return;
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>Une fois tous les triangles posés : de quel côté monte V sur chaque sommet d'une maçonnerie.</summary>
        internal void Frames()
        {
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                ShellVertex a = Vertices[Triangles[t]], b = Vertices[Triangles[t + 1]], c = Vertices[Triangles[t + 2]];
                if (a.Tx == 0 && a.Ty == 0 && a.Tz == 0) continue;
                double u1 = b.U - a.U, v1 = b.V - a.V, u2 = c.U - a.U, v2 = c.V - a.V, det = u1 * v2 - u2 * v1;
                if (Math.Abs(det) < 1e-12) continue;
                // Sens où V grandit, porté sur normale × sens de U.
                double x = (u1 * (c.X - a.X) - u2 * (b.X - a.X)) / det, y = (u1 * (c.Y - a.Y) - u2 * (b.Y - a.Y)) / det, z = (u1 * (c.Z - a.Z) - u2 * (b.Z - a.Z)) / det;
                double way = x * (a.Ny * a.Tz - a.Nz * a.Ty) + y * (a.Nz * a.Tx - a.Nx * a.Tz) + z * (a.Nx * a.Ty - a.Ny * a.Tx);
                for (int k = 0; k < 3; k++)
                {
                    ShellVertex v = Vertices[Triangles[t + k]];
                    v.Tw = way < 0 ? -1 : 1;
                    Vertices[Triangles[t + k]] = v;
                }
            }
        }

        /// <summary>
        /// Les morceaux : un carré de <paramref name="side"/> m par morceau, chaque triangle dans celui de son milieu, les sommets partagés recopiés.
        /// </summary>
        internal List<ShellPiece> Split(double x0, double z0, double side)
        {
            Frames();
            var parts = new SortedDictionary<(int, int), List<int>>();
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                ShellVertex a = Vertices[Triangles[t]], b = Vertices[Triangles[t + 1]], c = Vertices[Triangles[t + 2]];
                var key = (DungeonNoise.Floor(((a.Z + b.Z + c.Z) / 3 - z0) / side), DungeonNoise.Floor(((a.X + b.X + c.X) / 3 - x0) / side));
                if (!parts.TryGetValue(key, out List<int>? list)) parts[key] = list = new List<int>();
                list.Add(Triangles[t]);
                list.Add(Triangles[t + 1]);
                list.Add(Triangles[t + 2]);
            }
            var pieces = new List<ShellPiece>();
            var at = new int[Vertices.Count];
            var stamp = new int[Vertices.Count];
            int turn = 0;
            foreach (KeyValuePair<(int, int), List<int>> part in parts)
            {
                turn++;
                var kept = new List<ShellVertex>();
                var triangles = new int[part.Value.Count];
                for (int i = 0; i < triangles.Length; i++)
                {
                    int v = part.Value[i];
                    if (stamp[v] != turn)
                    {
                        stamp[v] = turn;
                        at[v] = kept.Count;
                        kept.Add(Vertices[v]);
                    }
                    triangles[i] = at[v];
                }
                pieces.Add(new ShellPiece("Enveloppe " + part.Key.Item2 + "-" + part.Key.Item1, null, kept, triangles));
            }
            return pieces;
        }

        internal ShellPiece Whole(string name, string obstacle)
        {
            Frames();
            return new ShellPiece(name, obstacle, Vertices, Triangles.ToArray());
        }
    }
}
