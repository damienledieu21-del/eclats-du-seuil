using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// Étals d'artisan (essai du 22 décembre 2026) : maillage fait par le code, sans Unity (points, normales, coordonnées de l'image commune
    /// <see cref="StallAtlas"/>, triangles) : <c>StallView</c> le montre d'un bloc, et l'atelier en tire sa planche de contrôle. Repère de
    /// Unity (x à droite, y en haut, z devant ; triangles dans le sens des aiguilles d'une montre vus de face). Toute surface a sa normale vers
    /// l'extérieur, et une toile a ses deux faces : aucune face noire ni invisible (vérifié par les tests).
    /// </summary>
    public sealed class StallMesh
    {
        /// <summary>Un point ou une direction (m).</summary>
        public readonly struct P
        {
            public P(double x, double y, double z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public double X { get; }
            public double Y { get; }
            public double Z { get; }

            public static P operator +(P a, P b) => new P(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static P operator -(P a, P b) => new P(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static P operator *(P a, double k) => new P(a.X * k, a.Y * k, a.Z * k);
            public static double Dot(P a, P b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static P Cross(P a, P b) => new P(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
            public double Length => Math.Sqrt(Dot(this, this));
            public P Unit => Length > 1e-12 ? this * (1 / Length) : new P(0, 1, 0);
        }

        private readonly struct Frame
        {
            public Frame(P o, P x, P y, P z)
            {
                O = o;
                X = x;
                Y = y;
                Z = z;
            }

            public readonly P O, X, Y, Z;

            public P At(P p) => O + X * p.X + Y * p.Y + Z * p.Z;
            public P Turn(P p) => X * p.X + Y * p.Y + Z * p.Z;
        }

        private Frame _frame = new Frame(new P(0, 0, 0), new P(1, 0, 0), new P(0, 1, 0), new P(0, 0, 1));
        private readonly Stack<Frame> _frames = new Stack<Frame>();
        private readonly List<P> _points = new List<P>(), _normals = new List<P>();
        private readonly List<(double U, double V)> _uvs = new List<(double, double)>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<double> _shines = new List<double>();

        /// <summary>V3.28.1 : lueur (0 à 1) des surfaces dessinées à partir d'ici (champignons, cristaux, braises) ; 0 : aucune, comme les étals.</summary>
        public double Shine { get; set; }

        /// <summary>V3.28.1 : lueur de chaque point (<see cref="Shine"/>).</summary>
        public IReadOnlyList<double> Shines => _shines;

        public IReadOnlyList<P> Points => _points;
        public IReadOnlyList<P> Normals => _normals;
        public IReadOnlyList<(double U, double V)> Uvs => _uvs;
        public IReadOnlyList<int> Triangles => _triangles;
        public int TriangleCount => _triangles.Count / 3;
        public bool Empty => _triangles.Count == 0;

        /// <summary>
        /// Repère local posé en (x, y, z), tourné comme <c>Quaternion.Euler(pitch, yaw, roll)</c> de Unity (degrés), à l'échelle
        /// <paramref name="scale"/> ; tout ce qui suit s'y dessine jusqu'à <see cref="Pop"/>.
        /// </summary>
        public StallMesh Push(double x, double y, double z, double yaw = 0, double pitch = 0, double roll = 0, double scale = 1)
        {
            _frames.Push(_frame);
            P Axis(P p)
            {
                double a = roll * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                p = new P(p.X * c - p.Y * s, p.X * s + p.Y * c, p.Z);
                a = pitch * Math.PI / 180;
                c = Math.Cos(a);
                s = Math.Sin(a);
                p = new P(p.X, p.Y * c - p.Z * s, p.Y * s + p.Z * c);
                a = yaw * Math.PI / 180;
                c = Math.Cos(a);
                s = Math.Sin(a);
                p = new P(p.X * c + p.Z * s, p.Y, -p.X * s + p.Z * c);
                return _frame.Turn(p) * scale;
            }
            _frame = new Frame(_frame.At(new P(x, y, z)), Axis(new P(1, 0, 0)), Axis(new P(0, 1, 0)), Axis(new P(0, 0, 1)));
            return this;
        }

        public StallMesh Pop()
        {
            _frame = _frames.Pop();
            return this;
        }

        private int Add(P world, P normal, (double, double) uv)
        {
            _points.Add(world);
            _normals.Add(normal.Unit);
            _uvs.Add(uv);
            _shines.Add(Shine);
            return _points.Count - 1;
        }

        // --- Boîtes et plaques ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Boîte centrée en (cx, cy, cz). Une matière qui a un fil (<see cref="StallCell.MetersU"/>) suit le grand côté de chaque face, à
        /// l'échelle, décalée d'une boîte à l'autre : les planches ne se répètent pas.
        /// </summary>
        public void Box(string cell, double cx, double cy, double cz, double sx, double sy, double sz)
        {
            StallCell c = StallAtlas.Cell(cell);
            double shift = Hash(cx * 7.3 + cy * 3.1 + cz * 5.7 + sx);
            void Face(P n, P up, double w, double h, double depth)
            {
                P right = P.Cross(up, n * -1);   // à droite pour qui regarde la face
                P o = new P(cx, cy, cz) + n * (depth / 2);
                shift = Hash(shift * 91.7 + 0.37);
                Quad(c, o, right * (w / 2), up * (h / 2), n, w, h, shift);
            }
            Face(new P(0, 0, 1), new P(0, 1, 0), sx, sy, sz);
            Face(new P(0, 0, -1), new P(0, 1, 0), sx, sy, sz);
            Face(new P(1, 0, 0), new P(0, 1, 0), sz, sy, sx);
            Face(new P(-1, 0, 0), new P(0, 1, 0), sz, sy, sx);
            Face(new P(0, 1, 0), new P(0, 0, 1), sx, sz, sy);
            Face(new P(0, -1, 0), new P(0, 0, 1), sx, sz, sy);
        }

        private void Quad(StallCell c, P o, P right, P up, P n, double w, double h, double shift)
        {
            double u0 = 0, u1 = 1, v0 = 0, v1 = 1;
            bool turned = false;
            if (c.MetersU > 0)
            {
                turned = h > w;
                double lu = Math.Min(1, (turned ? h : w) / c.MetersU), lv = Math.Min(1, (turned ? w : h) / c.MetersV);
                u0 = (1 - lu) * shift;
                u1 = u0 + lu;
                v0 = (1 - lv) * Hash(shift * 13.7);
                v1 = v0 + lv;
            }
            (double, double) At(double a, double b) => turned ? StallAtlas.Uv(c, u0 + (u1 - u0) * b, v0 + (v1 - v0) * a) : StallAtlas.Uv(c, u0 + (u1 - u0) * a, v0 + (v1 - v0) * b);
            P normal = _frame.Turn(n);
            int i = Add(_frame.At(o - right - up), normal, At(0, 0));
            Add(_frame.At(o - right + up), normal, At(0, 1));
            Add(_frame.At(o + right + up), normal, At(1, 1));
            Add(_frame.At(o + right - up), normal, At(1, 0));
            _triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>Image entière d'une case sur un rectangle centré en (cx, cy, cz), qui regarde +z (ou −z : <paramref name="back"/>).</summary>
        public void Picture(string cell, double cx, double cy, double cz, double w, double h, bool back = false)
        {
            P n = new P(0, 0, back ? -1 : 1), up = new P(0, 1, 0);
            Quad(StallAtlas.Cell(cell), new P(cx, cy, cz), P.Cross(up, n * -1) * (w / 2), up * (h / 2), n, 0, 0, 0);
        }

        // --- Surfaces ------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Surface paramétrée (<paramref name="nu"/> × <paramref name="nv"/> mailles). <paramref name="solid"/> : fermée, tournée vers
        /// l'extérieur d'après son volume signé ; sinon une toile, dessinée des deux côtés. <paramref name="flat"/> : facettes nettes.
        /// </summary>
        public void Surface(string cell, int nu, int nv, Func<double, double, P> shape, bool solid, bool flat = false, Func<double, double, (double U, double V)>? uv = null)
        {
            StallCell c = StallAtlas.Cell(cell);
            var at = new P[(nu + 1) * (nv + 1)];
            var tex = new (double, double)[at.Length];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    double u = i / (double)nu, v = j / (double)nv;
                    at[j * (nu + 1) + i] = _frame.At(shape(u, v));
                    (double tu, double tv) = uv != null ? uv(u, v) : (u, v);
                    tex[j * (nu + 1) + i] = StallAtlas.Uv(c, tu, tv);
                }
            var faces = new List<(int A, int B, int C)>();
            double volume = 0;
            P o = at[0];
            void Face(int a, int b, int d)
            {
                P n = P.Cross(at[b] - at[a], at[d] - at[a]);
                if (n.Length < 1e-12) return;   // pôle d'une boule, pointe d'un cône
                faces.Add((a, b, d));
                volume += P.Dot(at[a] - o, P.Cross(at[b] - o, at[d] - o));
            }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * (nu + 1) + i, b = a + 1, d = a + nu + 1, e = d + 1;
                    Face(a, d, e);
                    Face(a, e, b);
                }
            Emit(at, tex, faces, solid && volume < 0, flat);
            if (!solid) Emit(at, tex, faces, true, flat);
        }

        /// <summary>V3.25.7 : nappe vue d'en haut, avec ses propres coordonnées d'image (hors de l'image commune des étals).</summary>
        public void Sheet(int nu, int nv, Func<double, double, P> shape, Func<double, double, (double U, double V)> uv)
        {
            int first = _points.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++) Add(_frame.At(shape(i / (double)nu, j / (double)nv)), new P(0, 1, 0), uv(i / (double)nu, j / (double)nv));
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = first + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    bool up = P.Cross(_points[c] - _points[a], _points[d] - _points[a]).Y > 0;
                    _triangles.AddRange(up ? new[] { a, c, d, a, d, b } : new[] { a, d, c, a, b, d });
                }
        }

        private void Emit(P[] at, (double, double)[] tex, List<(int A, int B, int C)> faces, bool flip, bool flat)
        {
            P Normal((int A, int B, int C) f) => P.Cross(at[f.B] - at[f.A], at[f.C] - at[f.A]) * (flip ? -1 : 1);
            if (flat)
            {
                foreach ((int A, int B, int C) f in faces)
                {
                    P n = Normal(f);
                    int i = Add(at[f.A], n, tex[f.A]);
                    Add(at[flip ? f.C : f.B], n, tex[flip ? f.C : f.B]);
                    Add(at[flip ? f.B : f.C], n, tex[flip ? f.B : f.C]);
                    _triangles.AddRange(new[] { i, i + 1, i + 2 });
                }
                return;
            }
            // Normales lissées : les points confondus (couture d'un tour, pôle) partagent la leur.
            var sums = new Dictionary<(long, long, long), P>();
            (long, long, long) Weld(P p) => ((long)Math.Round(p.X * 1e5), (long)Math.Round(p.Y * 1e5), (long)Math.Round(p.Z * 1e5));
            foreach ((int A, int B, int C) f in faces)
            {
                P n = Normal(f);
                foreach (int k in new[] { f.A, f.B, f.C })
                {
                    (long, long, long) key = Weld(at[k]);
                    sums[key] = sums.TryGetValue(key, out P s) ? s + n : n;
                }
            }
            var index = new int[at.Length];
            for (int k = 0; k < at.Length; k++) index[k] = sums.TryGetValue(Weld(at[k]), out P n) ? Add(at[k], n, tex[k]) : -1;
            foreach ((int A, int B, int C) f in faces)
                _triangles.AddRange(new[] { index[f.A], index[flip ? f.C : f.B], index[flip ? f.B : f.C] });
        }

        /// <summary>
        /// Pièce tournée autour de y : <paramref name="profile"/> (rayon, hauteur), fermé sur l'axe (le premier et le dernier rayon à 0 ferment
        /// le fond et le dessus). <paramref name="sharp"/> : arêtes nettes entre les tranches du profil.
        /// </summary>
        public void Lathe(string cell, int sides, bool sharp, params (double R, double Y)[] profile) => Lathe(cell, sides, sharp, false, profile);

        /// <summary>Comme <see cref="Lathe(string, int, bool, ValueTuple{double, double}[])"/> ; <paramref name="top"/> : l'image est vue d'en haut (galette, tarte, miche).</summary>
        public void Lathe(string cell, int sides, bool sharp, bool top, params (double R, double Y)[] profile)
        {
            double widest = 1e-9, total = 0;
            var along = new double[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                widest = Math.Max(widest, profile[i].R);
                if (i > 0) total += Math.Sqrt(Sq(profile[i].R - profile[i - 1].R) + Sq(profile[i].Y - profile[i - 1].Y));
                along[i] = total;
            }
            // Profil doublé aux arêtes vives : chaque tranche garde sa normale.
            int bands = profile.Length - 1;
            for (int b = 0; b < (sharp ? bands : 1); b++)
            {
                int first = sharp ? b : 0, count = sharp ? 1 : bands;
                P Shape(double u, double v)
                {
                    (double r, double y) = profile[first + (int)Math.Round(v * count)];
                    double a = Math.Round(u * sides) % sides * 2 * Math.PI / sides;
                    return new P(r * Math.Sin(a), y, r * Math.Cos(a));
                }
                (double, double) Tex(double u, double v)
                {
                    int k = first + (int)Math.Round(v * count);
                    double a = u * 2 * Math.PI;
                    return top ? (0.5 + 0.49 * profile[k].R / widest * Math.Sin(a), 0.5 + 0.49 * profile[k].R / widest * Math.Cos(a)) : (u, along[k] / Math.Max(total, 1e-9));
                }
                Oriented(cell, sides, count, Shape, Tex);
            }
        }

        /// <summary>Surface de révolution dont l'extérieur est connu : profil de bas en haut, normale vers le dehors (intérieur d'un bol : de haut en bas).</summary>
        private void Oriented(string cell, int nu, int nv, Func<double, double, P> shape, Func<double, double, (double, double)> uv)
        {
            StallCell c = StallAtlas.Cell(cell);
            var at = new P[(nu + 1) * (nv + 1)];
            var tex = new (double, double)[at.Length];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    at[j * (nu + 1) + i] = _frame.At(shape(i / (double)nu, j / (double)nv));
                    (double u, double v) = uv(i / (double)nu, j / (double)nv);
                    tex[j * (nu + 1) + i] = StallAtlas.Uv(c, u, v);
                }
            var faces = new List<(int, int, int)>();
            void Face(int a, int b, int d)
            {
                if (P.Cross(at[b] - at[a], at[d] - at[a]).Length >= 1e-12) faces.Add((a, b, d));
            }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * (nu + 1) + i, b = a + 1, d = a + nu + 1, e = d + 1;
                    // Angle croissant de +z vers +x : vu du dehors, il avance vers la gauche ; b, puis e et d, tournent dans le sens des aiguilles.
                    Face(b, e, d);
                    Face(b, d, a);
                }
            Emit(at, tex, faces, false, false);
        }

        /// <summary>Boule écrasée ou allongée, centrée en (cx, cy, cz), demi-axes (rx, ry, rz).</summary>
        public void Ball(string cell, double cx, double cy, double cz, double rx, double ry, double rz, int sides = 10, bool top = false)
        {
            Surface(cell, sides, Math.Max(4, sides / 2), (u, v) =>
            {
                double a = u >= 1 ? 0 : u * 2 * Math.PI, b = (v - 0.5) * Math.PI, r = v <= 0 || v >= 1 ? 0 : Math.Cos(b);
                return new P(cx + rx * r * Math.Sin(a), cy + ry * Math.Sin(b), cz + rz * r * Math.Cos(a));
            }, true, false, top
                ? (u, v) => (0.5 + 0.49 * Math.Cos((v - 0.5) * Math.PI) * Math.Sin(u * 2 * Math.PI), 0.5 + 0.49 * Math.Cos((v - 0.5) * Math.PI) * Math.Cos(u * 2 * Math.PI))
                : (Func<double, double, (double, double)>?)null);
        }

        /// <summary>
        /// Tige le long de <paramref name="path"/> (t de 0 à 1) : section ovale (demi-largeur dans le plan, demi-épaisseur selon
        /// <paramref name="up"/>), fermée aux deux bouts, ou en anneau (<paramref name="loop"/>).
        /// </summary>
        public void Rod(string cell, int steps, int sides, Func<double, P> path, Func<double, (double Half, double Thick)> section, P up, bool loop = false, bool flat = false)
        {
            int nv = loop ? steps : steps + 2;
            Surface(cell, sides, nv, (u, v) =>
            {
                int k = (int)Math.Round(v * nv);
                double t = loop ? k % steps / (double)steps : Math.Max(0, Math.Min(1, (k - 1) / (double)steps));
                bool cap = !loop && (k == 0 || k == nv);
                const double e = 1e-3;
                P way = (loop ? path((t + e) % 1) - path((t - e + 1) % 1) : path(Math.Min(1, t + e)) - path(Math.Max(0, t - e))).Unit;
                P side = P.Cross(up, way).Unit, over = P.Cross(way, side).Unit;
                (double half, double thick) = cap ? (0, 0) : section(t);
                double a = u >= 1 ? 0 : u * 2 * Math.PI;
                return path(t) + side * (half * Math.Cos(a)) + over * (thick * Math.Sin(a));
            }, true, flat, (u, v) => (v, u));
        }

        /// <summary>Bâton droit de a à b, rayon r (rb au bout, r par défaut).</summary>
        public void Stick(string cell, P a, P b, double r, double rb = -1, int sides = 6)
        {
            P way = (b - a).Unit;
            P up = Math.Abs(way.Y) > 0.9 ? new P(0, 0, 1) : new P(0, 1, 0);
            Rod(cell, 1, sides, t => a + (b - a) * t, t => { double q = rb < 0 ? r : r + (rb - r) * t; return (q, q); }, up);
        }

        /// <summary>Anneau de rayon R et d'épaisseur r, à plat en (cx, cy, cz).</summary>
        public void Ring(string cell, double cx, double cy, double cz, double radius, double r, int steps = 14, int sides = 6, double thick = -1) =>
            Rod(cell, steps, sides, t => new P(cx + radius * Math.Sin(t * 2 * Math.PI), cy, cz + radius * Math.Cos(t * 2 * Math.PI)), _ => (r, thick < 0 ? r : thick), new P(0, 1, 0), true);

        /// <summary>
        /// Plaque découpée : contour étoilé autour de (0, 0) dans le plan x, y (la forme tient de son centre), épaisseur <paramref name="depth"/>
        /// selon z.
        /// </summary>
        public void Plate(string cell, double depth, params (double X, double Y)[] outline)
        {
            int n = outline.Length;
            double w = 1e-9;
            foreach ((double x, double y) in outline) w = Math.Max(w, Math.Max(Math.Abs(x), Math.Abs(y)));
            Surface(cell, n, 3, (u, v) =>
            {
                int k = (int)Math.Round(u * n) % n, layer = (int)Math.Round(v * 3);
                double inside = layer == 0 || layer == 3 ? 0 : 1;
                return new P(outline[k].X * inside, outline[k].Y * inside, layer <= 1 ? -depth / 2 : depth / 2);
            }, true, true, (u, v) =>
            {
                int k = (int)Math.Round(u * n) % n, layer = (int)Math.Round(v * 3);
                double inside = layer == 0 || layer == 3 ? 0 : 1;
                return (0.5 + 0.49 * outline[k].X / w * inside, 0.5 + 0.49 * outline[k].Y / w * inside);
            });
        }

        // --- V3.28.1 : pièces à arêtes abattues (objets des dessous) ----------------------------------------------------------------------------

        /// <summary>
        /// V3.28.1 : facette plate à 3 sommets ou plus, tournée vers le dehors (à l'opposé de <paramref name="inside"/>). Une matière qui a un fil le garde à
        /// l'échelle, le long du plus grand côté ; les autres montrent un morceau de leur case à la mesure de la facette, jamais étiré.
        /// </summary>
        public void Facet(string cell, P inside, params P[] corners)
        {
            StallCell c = StallAtlas.Cell(cell);
            P n = P.Cross(corners[1] - corners[0], corners[2] - corners[0]);
            if (n.Length < 1e-12) return;
            n = n.Unit;
            bool flip = P.Dot(n, corners[0] - inside) < 0;
            if (flip) n = n * -1;
            P along = corners[1] - corners[0], other = corners[corners.Length - 1] - corners[0];
            P right = (other.Length > along.Length ? other : along).Unit, up = P.Cross(n, right).Unit;
            double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;
            foreach (P p in corners)
            {
                double u = P.Dot(p, right), v = P.Dot(p, up);
                u0 = Math.Min(u0, u);
                u1 = Math.Max(u1, u);
                v0 = Math.Min(v0, v);
                v1 = Math.Max(v1, v);
            }
            double wideU = c.MetersU > 0 ? c.MetersU : 0.5, wideV = c.MetersV > 0 ? c.MetersV : 0.5;
            double lu = Math.Min(1, (u1 - u0) / wideU), lv = Math.Min(1, (v1 - v0) / wideV);
            double shift = Hash(corners[0].X * 7.3 + corners[0].Y * 3.1 + corners[0].Z * 5.7 + n.X * 2.3 + n.Y);
            double su = (1 - lu) * shift, sv = (1 - lv) * Hash(shift * 13.7);
            P normal = _frame.Turn(n);
            int first = _points.Count;
            foreach (P p in corners)
                Add(_frame.At(p), normal, StallAtlas.Uv(c, su + lu * (P.Dot(p, right) - u0) / Math.Max(1e-9, u1 - u0), sv + lv * (P.Dot(p, up) - v0) / Math.Max(1e-9, v1 - v0)));
            for (int i = 1; i + 1 < corners.Length; i++) _triangles.AddRange(flip ? new[] { first, first + i + 1, first + i } : new[] { first, first + i, first + i + 1 });
        }

        /// <summary>
        /// V3.28.1 : boîte aux arêtes abattues de <paramref name="bevel"/> m, posée sur (cx, cz), de <paramref name="y0"/> à <paramref name="y0"/> +
        /// <paramref name="sy"/> ; <paramref name="top"/> : largeur du dessus en part de celle du bas (fruit d'une pierre taillée). Le dessous n'est pas dessiné.
        /// </summary>
        public void Beveled(string cell, double cx, double y0, double cz, double sx, double sy, double sz, double bevel, double top = 1, string? edge = null)
        {
            double b = Math.Max(1e-4, Math.Min(bevel, 0.49 * Math.Min(sx, Math.Min(sy, sz)))), hx = sx / 2, hz = sz / 2;
            P o = new P(cx, y0 + sy / 2, cz);
            // Quatre coins par étage : bas, haut du flanc, bord du dessus ; chaque coin du flanc est coupé en deux points.
            P[] Ring(double y, double k, double cut, double shrink)
            {
                double x = hx * k - shrink, z = hz * k - shrink;
                return new[]
                {
                    new P(cx - x + cut, y, cz - z), new P(cx + x - cut, y, cz - z), new P(cx + x, y, cz - z + cut), new P(cx + x, y, cz + z - cut),
                    new P(cx + x - cut, y, cz + z), new P(cx - x + cut, y, cz + z), new P(cx - x, y, cz + z - cut), new P(cx - x, y, cz - z + cut),
                };
            }
            P[] low = Ring(y0, 1, b, 0), side = Ring(y0 + sy - b, top, b, 0), lid = Ring(y0 + sy, top, b * 0.4, b);
            for (int i = 0; i < 8; i++)
            {
                int j = (i + 1) % 8;
                bool corner = i % 2 == 1;
                Facet(corner && edge != null ? edge : cell, o, low[i], low[j], side[j], side[i]);
                Facet(edge ?? cell, o, side[i], side[j], lid[j], lid[i]);
            }
            Facet(cell, o, lid);
        }

        /// <summary>V3.28.1 : caillou à facettes : une boule cabossée par <paramref name="seed"/>, demi-axes (rx, ry, rz), coupée au sol y = <paramref name="ground"/>.</summary>
        public void Rock(string cell, double cx, double cy, double cz, double rx, double ry, double rz, double seed, double rough = 0.22, int sides = 8, double ground = double.MinValue)
        {
            Surface(cell, sides, Math.Max(3, sides / 2), (u, v) =>
            {
                int i = (int)Math.Round(u * sides) % sides, j = (int)Math.Round(v * Math.Max(3, sides / 2));
                bool pole = j == 0 || j == Math.Max(3, sides / 2);
                double a = i * 2 * Math.PI / sides, b = (v - 0.5) * Math.PI, r = pole ? 0 : Math.Cos(b);
                double k = 1 + rough * (2 * Hash(seed * 17.3 + (pole ? 0 : i) * 3.7 + j * 11.9) - 1);
                return new P(cx + rx * r * k * Math.Sin(a), Math.Max(ground, cy + ry * k * Math.Sin(b)), cz + rz * r * k * Math.Cos(a));
            }, true, true);
        }

        private static double Sq(double a) => a * a;

        /// <summary>Nombre stable entre 0 et 1 (variantes de matière et de pose : toujours les mêmes).</summary>
        public static double Hash(double a)
        {
            double s = Math.Sin(a * 12.9898 + 4.1414) * 43758.5453;
            return s - Math.Floor(s);
        }
    }
}
