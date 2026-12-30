using System;

namespace EdS.Runtime
{
    /// <summary>V3.29.2 : les formes de la campagne : arbres, buissons, haies, murets, rochers, meules, bruyères.</summary>
    public sealed partial class CountryMesh
    {
        /// <summary>Le port d'une essence : pied du houppier (part de la hauteur), bouquets, demi-côté (m) de ses rameaux, rameaux de près et de loin.</summary>
        private static (double Foot, int Puffs, double Card, int Near, int Second, int Far) Habit(CountrySpecies species) => species switch
        {
            CountrySpecies.Beech => (0.15, 9, 0.80, CountryImages.Rounded, CountryImages.Small, CountryImages.FarBroad),
            CountrySpecies.Birch => (0.17, 8, 0.62, CountryImages.Small, CountryImages.Rounded, CountryImages.FarSmall),
            CountrySpecies.Willow => (0.24, 7, 0.72, CountryImages.Small, CountryImages.Small, CountryImages.FarSmall),
            CountrySpecies.Alder => (0.12, 8, 0.76, CountryImages.Rounded, CountryImages.Rounded, CountryImages.FarBroad),
            CountrySpecies.Hawthorn => (0.14, 7, 0.55, CountryImages.Small, CountryImages.Rounded, CountryImages.FarSmall),
            CountrySpecies.Pine => (0.46, 7, 0.78, CountryImages.Tuft, CountryImages.Tuft, CountryImages.FarSmall),
            _ => (0.19, 10, 0.80, CountryImages.Broad, CountryImages.Rounded, CountryImages.FarBroad),
        };

        private void NearTree(CountryItem t, double y, double detail)
        {
            if (t.Species == CountrySpecies.Dead)
            {
                Dead(t, y, false);
                return;
            }
            if (t.Species == CountrySpecies.Spruce)
            {
                Spruce(t, y, t.Forest ? 0.4 * detail : detail);
                return;
            }
            var habit = Habit(t.Species);
            double h = t.Height, w = t.Width / 2, foot = y - 0.25;
            double low = h * habit.Foot, half = (h - low) / 2;
            var bark = Bark(t.Species);
            var tint = Own();
            var root = new V3(t.X, foot, t.Z);
            var heart = new V3(t.X + 0.05 * h * Spread(), y + low + half, t.Z + 0.05 * h * Spread());
            double girth = (t.Species == CountrySpecies.Birch ? 0.011 : 0.018) * h + 0.04;
            Limb(root, new V3((root.X + heart.X) / 2, y + low * 1.1, (root.Z + heart.Z) / 2), girth * 1.45, girth, t.Forest ? 5 : 7, bark, 0.7, 0);
            Limb(new V3((root.X + heart.X) / 2, y + low * 1.1, (root.Z + heart.Z) / 2), heart + Up * (half * 0.5), girth, girth * 0.35, t.Forest ? 4 : 6, bark, 0.5, low);
            double count = t.Forest ? 0.5 * detail : detail, card = habit.Card * (t.Forest ? 1.55 : 0.86 + 0.14 / Math.Max(0.4, detail));
            int puffs = t.Forest ? 5 : habit.Puffs;
            for (int k = 0; k <= puffs; k++)
            {
                // Les bouquets tournent autour du cœur en spirale, du bas vers le haut ; le dernier coiffe l'arbre.
                double up = k == puffs ? 0.92 : -0.62 + 1.35 * (k + 0.5) / puffs, a = t.Yaw + k * 2.39996, ring = Math.Sqrt(Math.Max(0, 1 - up * up)) * (0.60 + 0.10 * Spread());
                if (k == puffs) ring *= 0.4;
                var at = new V3(heart.X + Math.Cos(a) * ring * w, heart.Y + up * half * 0.62, heart.Z + Math.Sin(a) * ring * w);
                double r = w * (0.46 + 0.10 * Next()) * (up > 0.5 ? 0.86 : 1), ry = r * Math.Min(1.15, half / w * 0.92);
                if (!t.Forest) Limb(heart - Up * (half * (0.55 - 0.25 * up)), at, girth * 0.42, girth * 0.12, 4, bark, 0.45, low);
                int cards = Math.Max(5, (int)Math.Round(count * 4.6 * r * ry / (card * card) + 3));
                for (int c = 0; c < cards; c++)
                {
                    double q = 1 - 2 * (c + 0.5) / cards, f = c * 2.39996 + k, s = Math.Sqrt(1 - q * q);
                    var d = (new V3(Math.Cos(f) * s, q, Math.Sin(f) * s) + Any() * 0.22).Unit;
                    var out1 = new V3((at.X - heart.X) / w, (at.Y - heart.Y) / half, (at.Z - heart.Z) / w);
                    // Ce qui regarde le cœur de l'arbre est caché par les autres bouquets.
                    if (d.Dot(out1.Unit) < -0.35 && k < puffs) continue;
                    double deep = 0.72 + 0.26 * Next();
                    var p = new V3(at.X + d.X * r * deep, at.Y + d.Y * ry * deep, at.Z + d.Z * r * deep);
                    var shell = new V3((p.X - heart.X) / (w * w), (p.Y - heart.Y) / (half * half), (p.Z - heart.Z) / (w * w)).Unit;
                    V3 n = d * 0.55 + shell * 0.65 + Up * 0.12;
                    double rise = Unit((p.Y - (y + low)) / (2 * half)), open = Unit(0.24 + 0.40 * rise + 0.34 * (deep - 0.72) / 0.26 * (0.5 + 0.5 * d.Y) + 0.12 * d.Y + 0.10 * Next());
                    int tile = Next() < 0.7 ? habit.Near : habit.Second;
                    if (t.Forest) tile = t.Species == CountrySpecies.Pine ? CountryImages.Tuft : habit.Far;
                    double size = card * (0.82 + 0.36 * Next());
                    if (t.Species == CountrySpecies.Willow && d.Y < 0.55)
                    {
                        // Le saule pleure : de longs rideaux, du houppier vers le sol.
                        double drop = Math.Min(h * 0.26, Math.Max(0.6, (p.Y - y) * 0.48)) * (0.8 + 0.3 * Next());
                        Leafy(p - Up * (drop * 0.75), new V3(d.X, 0, d.Z) + Any() * 0.35, Up, size * 0.95, drop, n, t.Species, CountryImages.Strands, tint, open, 0.8, p.Y - y);
                        continue;
                    }
                    Leafy(p, d + Any() * 0.75, d * 0.8 + Up * 0.55 + Any() * 0.4, size, size, n, t.Species, tile, tint, open, 0.35 + 0.35 * rise, p.Y - y);
                }
            }
        }

        private void FarTree(CountryItem t, double y)
        {
            if (t.Species == CountrySpecies.Dead)
            {
                Dead(t, y, true);
                return;
            }
            var tint = Own();
            if (t.Species == CountrySpecies.Spruce)
            {
                for (int k = 0; k < 3; k++)
                {
                    double a = t.Yaw + k * Math.PI / 3;
                    var side = new V3(Math.Cos(a), 0, Math.Sin(a));
                    Card(new V3(t.X, y + t.Height * 0.50, t.Z), side * (t.Width * 0.60), Up * (t.Height * 0.52), new V3(-side.Z * 0.3, 0.9, side.X * 0.3).Unit, t.Species, CountryImages.FarNeedles, tint, 0.62, 0.2, t.Height * 0.5);
                }
                return;
            }
            var habit = Habit(t.Species);
            double h = t.Height, w = t.Width / 2, low = h * habit.Foot, half = (h - low) / 2;
            var heart = new V3(t.X, y + low + half, t.Z);
            if (!t.Forest)
            {
                // Un fût en croix : au loin, l'arbre ne flotte pas.
                double g = 0.024 * h + 0.06;
                Limb(new V3(t.X, y - 0.3, t.Z), new V3(t.X, y + low + half * 0.5, t.Z), g * 1.3, g * 0.8, 3, Bark(t.Species), 0.6, 0);
            }
            int cards = t.Forest ? 7 : 12;
            double size = Math.Max(w, half) * (t.Forest ? 0.78 : 0.64);
            for (int c = 0; c < cards; c++)
            {
                double q = c == cards - 1 ? 0.95 : -0.55 + 1.35 * (c + 0.5) / cards, f = t.Yaw + c * 2.39996, s = Math.Sqrt(Math.Max(0, 1 - q * q));
                var d = new V3(Math.Cos(f) * s, q, Math.Sin(f) * s);
                // Des lobes, jamais une boule : chaque bouquet a son écart et sa taille.
                double reach = 0.44 + 0.36 * Next(), lobe = size * (0.74 + 0.46 * Next());
                var p = new V3(heart.X + d.X * w * reach, heart.Y + d.Y * half * (reach + 0.04), heart.Z + d.Z * w * reach);
                double rise = 0.5 + 0.5 * q;
                bool weep = t.Species == CountrySpecies.Willow && q < 0.4;
                Leafy(p, d + Any() * 0.25, Up + d * 0.3 + Any() * 0.2, lobe, lobe * (weep ? 1.15 : 0.95), d + Up * 0.12, t.Species, weep ? CountryImages.Strands : habit.Far, tint, 0.30 + 0.46 * rise + 0.10 * Next(), 0.25, p.Y - y);
            }
        }

        private void Spruce(CountryItem t, double y, double detail)
        {
            double h = t.Height, w = t.Width / 2;
            var tint = Own();
            Limb(new V3(t.X, y - 0.25, t.Z), new V3(t.X, y + h * 0.94, t.Z), 0.017 * h + 0.05, 0.03, t.Forest ? 4 : 6, Bark(t.Species), 0.5, 0);
            int tiers = Math.Max(8, (int)Math.Round(7 + 9 * detail)), around = detail < 0.45 ? 5 : 7;
            for (int k = 0; k < tiers; k++)
            {
                double v = (k + 0.3) / tiers, reach = w * Math.Pow(1 - v, 0.85) * (0.92 + 0.16 * Next()) + 0.25, at = y + h * (0.10 + 0.84 * v);
                int n = Math.Max(3, (int)Math.Round(around * (1 - 0.45 * v)));
                for (int i = 0; i < n; i++)
                {
                    double a = t.Yaw + k * 1.3 + (i + 0.3 * Spread()) * Math.PI * 2 / n;
                    var o = new V3(Math.Cos(a), 0, Math.Sin(a));
                    // Une branche qui retombe, vue de dessus et de côté.
                    V3 along = (o - Up * (0.42 - 0.35 * v)).Unit, side = new V3(-o.Z, 0, o.X);
                    Card(new V3(t.X, at, t.Z) + along * (reach * 0.52), (side + Up * (0.35 * Spread())).Unit * (reach * 0.66), along * (reach * 0.56), (o * 0.55 + Up * 0.75).Unit, t.Species,
                        CountryImages.Spray, tint, 0.34 + 0.40 * v + 0.14 * Next(), 0.25, at - y);
                }
            }
            // La flèche.
            for (int k = 0; k < 2; k++)
            {
                double a = t.Yaw + k * Math.PI / 2;
                Card(new V3(t.X, y + h * 0.86, t.Z), new V3(Math.Cos(a), 0, Math.Sin(a)) * (w * 0.34), Up * (h * 0.14), new V3(0, 1, 0), t.Species, CountryImages.Spray, tint, 0.85, 0.3, h * 0.86);
            }
        }

        private void Dead(CountryItem t, double y, bool far)
        {
            double h = t.Height;
            var bark = Bark(CountrySpecies.Dead);
            var lean = new V3(0.10 * h * Spread(), h * 0.62, 0.10 * h * Spread());
            var root = new V3(t.X, y - 0.25, t.Z);
            Limb(root, root + lean, 0.030 * h + 0.06, 0.012 * h + 0.03, far ? 3 : 6, bark, 0.8, 0);
            for (int k = 0; k < (far ? 2 : 5); k++)
            {
                double a = t.Yaw + k * (far ? Math.PI / 2 : 2.4), v = far ? 0.5 : 0.35 + 0.13 * k;
                var o = new V3(Math.Cos(a), 0, Math.Sin(a));
                double s = h * (far ? 0.36 : 0.20 + 0.06 * Next());
                V3 grow = (far ? Up : (o * 0.8 + Up * 0.8).Unit), at = root + lean * v;
                if (!far) Limb(at, at + grow * (s * 1.3), 0.010 * h + 0.02, 0.015, 4, bark, 0.8, h * v);
                Card(at + grow * s, new V3(-o.Z, 0, o.X) * (s * 0.9), grow * s, (o * 0.4 + Up).Unit, CountrySpecies.Dead, CountryImages.Snag, (0.5, 0.5, 0.5), 0.85, 0.2, h * v);
            }
        }

        private void Bush(CountryItem b, double y, bool far, double detail)
        {
            double h = b.Height, w = b.Width / 2;
            var tint = Own(0.12);
            bool broom = b.Species == CountrySpecies.Broom || b.Species == CountrySpecies.Heather;
            if (far)
            {
                if (h < 0.9) return;
                for (int k = 0; k < 3; k++)
                {
                    double a = b.Yaw + k * 2.1;
                    var o = new V3(Math.Cos(a), 0, Math.Sin(a));
                    Leafy(new V3(b.X, y + h * 0.48, b.Z) + o * (w * 0.35), o + Up * 0.55, Up, w * 0.95, h * 0.62, o * 0.5 + Up * 0.8, b.Species, CountryImages.FarSmall, tint, 0.55, 0.1, h * 0.5);
                }
                return;
            }
            double size = Math.Max(0.34, h * 0.38);
            int cards = Math.Max(7, (int)Math.Round((broom ? 13 : 24) * (0.5 + 0.5 * detail) * Math.Min(1.4, h)));
            for (int c = 0; c < cards; c++)
            {
                double q = (c + 0.5) / cards, f = b.Yaw + c * 2.39996, s = Math.Sqrt(1 - q * q);
                var d = new V3(Math.Cos(f) * s, q, Math.Sin(f) * s);
                var p = new V3(b.X + d.X * w * 0.72, y + 0.12 * h + d.Y * h * 0.70, b.Z + d.Z * w * 0.72);
                int tile = broom ? CountryImages.Stems : c % 3 == 0 ? CountryImages.Rounded : CountryImages.Small;
                Leafy(p, d + Any() * 0.7, broom ? Up + d * 0.5 : d * 0.6 + Up * 0.8, size * (0.85 + 0.3 * Next()), size, d * 0.8 + Up * 0.35, b.Species, tile, tint, 0.34 + 0.55 * q, 0.15 + 0.2 * q, p.Y - y);
            }
        }

        private void Hedge(CountryItem g, bool far, double detail)
        {
            double cx = Math.Cos(g.Yaw), cz = Math.Sin(g.Yaw), h = g.Height, w = g.Width / 2;
            var tint = Own(0.10);
            if (far)
            {
                // Une carte par tronçon, couchée d'un côté puis de l'autre : la haie a un dessus, vue de haut.
                double side = (g.Seed & 1) == 0 ? 1 : -1, y = _relief.Height(g.X, g.Z);
                var o = new V3(-cz * side, 0, cx * side);
                V3 lie = (Up * 0.85 - o * 0.5).Unit;
                Card(new V3(g.X, y + h * 0.46, g.Z) + o * (w * 0.35), new V3(cx, 0, cz) * 2.35, lie * (h * 0.66), (o * 0.5 + Up * 0.8).Unit, g.Species, CountryImages.FarSmall, tint, 0.58, 0.05, h * 0.5);
                return;
            }
            int cards = Math.Max(9, (int)Math.Round(18 * (0.45 + 0.55 * detail)));
            for (int c = 0; c < cards; c++)
            {
                double along = ((c + Next()) / cards - 0.5) * 2.5, turn = c * 2.39996 + g.Yaw, across = Math.Cos(turn), up = 0.5 + 0.5 * Math.Sin(turn * 1.7 + 0.6);
                double x = g.X + cx * along - cz * across * w * 0.72, z = g.Z + cz * along + cx * across * w * 0.72, y = _relief.Height(x, z), size = 0.50 + 0.16 * Next();
                var o = new V3(-cz * across, 0, cx * across);
                V3 d = (o + Up * (up * 1.2 - 0.2)).Unit;
                Leafy(new V3(x, y + 0.20 + up * (h - 0.45), z), d + Any() * 0.7, Up * 0.9 + o * 0.5 + Any() * 0.4, size, size, o * 0.75 + Up * (0.25 + 0.55 * up), g.Species,
                    c % 4 == 0 ? CountryImages.Rounded : CountryImages.Small, tint, 0.26 + 0.60 * up, 0.12 * up, up * h);
            }
        }

        // --- Pierre ------------------------------------------------------------------------------------------------------------------------------------

        private static (double R, double G, double B) Stone(double light) => Root(0.265 * light, 0.245 * light, 0.205 * light);

        private void Wall(CountryItem m, bool far)
        {
            double cx = Math.Cos(m.Yaw), cz = Math.Sin(m.Yaw), length = Countryside.WallPiece * 1.03;
            int n = far ? 1 : 5;
            ushort draw = Half(Next());
            var color = Stone(0.85 + 0.3 * Next());
            var mid = new V3(m.X, _relief.Height(m.X, m.Z), m.Z);
            int before = -1;
            for (int k = 0; k <= n; k++)
            {
                double t = k / (double)n, along = (t - 0.5) * length, x = m.X + cx * along, z = m.Z + cz * along, y = _relief.Height(x, z);
                double h = far ? m.Height : m.Height * (0.86 + 0.24 * Next()) - (k == 0 || k == n ? 0.05 : 0), foot = m.Width / 2, top = foot * 0.72;
                var o = new V3(-cz, 0, cx);
                var b = new V3(x, y, z);
                V3 p0 = b - o * foot - Up * 0.25, p1 = b - o * top + Up * h, p2 = b + o * top + Up * h, p3 = b + o * foot - Up * 0.25;
                double u = along;
                int at = VertexCount;
                int kind = Solid + (int)CountrySolid.Stones;
                V3 left = (o * -1 + Up * 0.15).Unit, right = (o + Up * 0.15).Unit;
                Vertex(p0, left, 0, color, 0.62, u, 0, kind, draw, p0 - mid, 0);
                Vertex(p1, left, 0, color, 1, u, h, kind, draw, p1 - mid, h);
                Vertex(p1, Up, 0, color, 1, u, h, kind, draw, p1 - mid, h);
                Vertex(p2, Up, 0, color, 1, u, h + 2 * top, kind, draw, p2 - mid, h);
                Vertex(p2, right, 0, color, 1, u, h, kind, draw, p2 - mid, h);
                Vertex(p3, right, 0, color, 0.62, u, 0, kind, draw, p3 - mid, 0);
                if (before >= 0)
                    for (int s = 0; s < 6; s += 2)
                    {
                        Triangle(before + s, before + s + 1, at + s);
                        Triangle(at + s, before + s + 1, at + s + 1);
                    }
                if (!far && (k == 0 || k == n))
                {
                    // Le bout, visible aux trouées.
                    V3 face = new V3(cx, 0, cz) * (k == 0 ? -1 : 1);
                    int e = Vertex(p0, face, 0, color, 0.42, 0, 0, kind, draw, p0 - mid, 0);
                    Vertex(p1, face, 0, color, 0.9, 0.1, h, kind, draw, p1 - mid, h);
                    Vertex(p2, face, 0, color, 0.9, 0.5, h, kind, draw, p2 - mid, h);
                    Vertex(p3, face, 0, color, 0.42, 0.6, 0, kind, draw, p3 - mid, 0);
                    if (k == 0)
                    {
                        Triangle(e, e + 2, e + 1);
                        Triangle(e, e + 3, e + 2);
                    }
                    else
                    {
                        Triangle(e, e + 1, e + 2);
                        Triangle(e, e + 2, e + 3);
                    }
                }
                before = at;
            }
        }

        private static readonly (double X, double Y, double Z)[] Ico = BuildIco();
        private static readonly int[] IcoFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10,
            8, 6, 7, 9, 8, 1,
        };

        private static (double, double, double)[] BuildIco()
        {
            double t = (1 + Math.Sqrt(5)) / 2, l = Math.Sqrt(1 + t * t);
            var p = new[] { (-1.0, t, 0.0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1) };
            for (int i = 0; i < p.Length; i++) p[i] = (p[i].Item1 / l, p[i].Item2 / l, p[i].Item3 / l);
            return p;
        }

        private void Rock(double x, double y, double z, double wide, double tall, int fine)
        {
            var color = Stone(0.75 + 0.45 * Next());
            ushort draw = Half(Next());
            double a = Next() * 6.28, squash = 0.65 + 0.35 * Next(), seed = Next() * 100;
            V3 Shape(V3 d)
            {
                // Des pans : la direction est bosselée par trois plans tirés au sort.
                double r = 0.80 + 0.30 * Math.Sin(d.X * 2.7 + seed) * Math.Cos(d.Z * 3.1 + seed * 1.7) + 0.12 * Math.Sin(d.Y * 5 + seed);
                r = Math.Min(r, 0.98);
                double px = d.X * r * wide, pz = d.Z * r * wide * squash;
                return new V3(x + px * Math.Cos(a) - pz * Math.Sin(a), y + tall * 0.42 + d.Y * r * tall * 0.60, z + px * Math.Sin(a) + pz * Math.Cos(a));
            }
            var heart = new V3(x, y + tall * 0.3, z);
            void Face(V3 p, V3 q, V3 r)
            {
                V3 pa = Shape(p), pb = Shape(q), pc = Shape(r), flat = (pb - pa).Cross(pc - pa).Unit;
                if (flat.Dot(pa + pb + pc - heart * 3) < 0) flat = flat * -1;
                int at = VertexCount;
                Corner(pa);
                Corner(pb);
                Corner(pc);
                Triangle(at, at + 1, at + 2);

                void Corner(V3 v) => Vertex(v, (flat * 0.75 + (v - heart).Unit * 0.5).Unit, 0, color, Unit(0.5 + 0.6 * (v.Y - y) / tall), v.X - x + v.Z - z, v.Y - y,
                    Solid + (int)CountrySolid.Rock, draw, v - heart, v.Y - y);
            }
            for (int f = 0; f < IcoFaces.Length; f += 3)
            {
                V3 p = At(IcoFaces[f]), q = At(IcoFaces[f + 1]), r = At(IcoFaces[f + 2]);
                if (fine == 0)
                {
                    Face(p, q, r);
                    continue;
                }
                V3 pq = (p + q).Unit, qr = (q + r).Unit, rp = (r + p).Unit;
                Face(p, pq, rp);
                Face(pq, q, qr);
                Face(rp, qr, r);
                Face(pq, qr, rp);
            }
            static V3 At(int i) => new V3(Ico[i].X, Ico[i].Y, Ico[i].Z);
        }

        private void Scree(CountryItem s)
        {
            for (int k = 0; k < 7; k++)
            {
                double a = s.Yaw + k * 2.39996, r = s.Width / 2 * Math.Sqrt((k + 0.5) / 7) * (0.8 + 0.4 * Next()), x = s.X + Math.Cos(a) * r, z = s.Z + Math.Sin(a) * r, size = 0.10 + 0.14 * Next();
                Rock(x, _relief.Height(x, z) - 0.05, z, size, size * 1.1, 0);
            }
        }

        private void Hay(CountryItem m, double y, bool far)
        {
            int sides = far ? 6 : 10;
            var rings = far ? new[] { (1.0, -0.1), (0.82, 0.55), (0.0, 1.0) } : new[] { (0.90, -0.1), (1.0, 0.18), (0.93, 0.45), (0.62, 0.74), (0.24, 0.94), (0.0, 1.0) };
            var color = Root(0.285 + 0.05 * Next(), 0.215, 0.085);
            ushort draw = Half(Next());
            var heart = new V3(m.X, y + m.Height * 0.4, m.Z);
            int start = VertexCount;
            for (int k = 0; k < rings.Length; k++)
                for (int i = 0; i <= sides; i++)
                {
                    double a = m.Yaw + i * Math.PI * 2 / sides, r = rings[k].Item1 * m.Width / 2 * (1 + 0.07 * Math.Sin(3 * (i % sides) + 2.3 * k + m.Seed % 7));
                    var p = new V3(m.X + Math.Cos(a) * r, y + rings[k].Item2 * m.Height, m.Z + Math.Sin(a) * r);
                    double up = Unit(rings[k].Item2);
                    Vertex(p, new V3(Math.Cos(a) * (1.05 - up), 0.25 + up, Math.Sin(a) * (1.05 - up)).Unit, 0, color, 0.45 + 0.55 * up, a * m.Width / 2, rings[k].Item2 * m.Height, Solid + (int)CountrySolid.Hay, draw, p - heart, up * m.Height);
                }
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + k * (sides + 1) + i, b = a + sides + 1;
                    Triangle(a, b, a + 1);
                    if (k + 2 < rings.Length) Triangle(a + 1, b, b + 1);
                }
            if (far) return;
            // Le foin dépasse : des brins couchés tout autour, plus fournis au pied.
            for (int i = 0; i < 26; i++)
            {
                double a = i * 2.39996, up = i < 9 ? 0.06 : (i - 8) / 19.0 * 0.86, r = m.Width / 2 * Math.Sqrt(Math.Max(0.02, 1.03 - up * up * 1.05));
                var o = new V3(Math.Cos(a), 0, Math.Sin(a));
                V3 lie = (Up * (0.85 - up) - o * (0.25 + up) + new V3(-o.Z, 0, o.X) * (0.6 * Spread())).Unit;
                Leafy(new V3(m.X, y + up * m.Height, m.Z) + o * r, o + Up * up, lie * -1, 0.42, 0.34, o + Up * (0.3 + up), CountrySpecies.Straw, CountryImages.Reeds, (0.5, 0.5, 0.5), 0.55 + 0.45 * up, 0.05, up * m.Height);
            }
        }

        private void Tussock(CountryItem t, double y)
        {
            bool reed = t.Species == CountrySpecies.Reed;
            int n = reed ? 4 : 15;
            for (int k = 0; k < n; k++)
            {
                // Une touffe de roseaux ; ou une petite nappe de bruyère, brins mêlés, plus haute au milieu.
                var tint = Own(0.16);
                double a = t.Yaw + k * 2.39996, r = reed ? 0.3 * Next() : t.Width / 2 * Math.Sqrt(k / (double)n), turn = t.Yaw + k * 1.9;
                double x = t.X + Math.Cos(a) * r, z = t.Z + Math.Sin(a) * r, foot = _relief.Height(x, z), h = t.Height * (reed ? 0.8 + 0.35 * Next() : 1.45 - 0.60 * k / n);
                var side = new V3(Math.Cos(turn), 0, Math.Sin(turn));
                V3 grow = (Up + new V3(Spread(), 0, Spread()) * (reed ? 0.12 : 0.30)).Unit;
                Card(new V3(x, foot - 0.05, z) + grow * (h / 2), side * (reed ? t.Width * 0.42 : 0.52), grow * (h / 2), (Up + side * 0.2).Unit, t.Species, reed ? CountryImages.Reeds : CountryImages.Stems, tint, 0.7 + 0.3 * Next(), reed ? 0.5 : 0.10, h * 0.6);
            }
        }

        private static double Unit(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
