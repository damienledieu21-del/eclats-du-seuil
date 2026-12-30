using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : à quoi sert un anneau au sol.</summary>
    public enum RingKind
    {
        /// <summary>Point sûr (bleu).</summary>
        Safe = 0,

        /// <summary>Seuil d'une porte ou d'un passage (or).</summary>
        Door,

        /// <summary>Sous la cible.</summary>
        Target,

        /// <summary>Sous l'allié visé.</summary>
        Ally,

        /// <summary>Zone de danger d'un piège remarqué : la plus nette, son bord est la portée exacte.</summary>
        Danger,
    }

    /// <summary>V3.28.1 : forme d'un anneau de rayon 0,5 à plat : points, couleurs linéaires (opacité en dernier), triangles vus d'en haut.</summary>
    public sealed class RingShape
    {
        internal RingShape(IReadOnlyList<(double X, double Z)> points, IReadOnlyList<(double R, double G, double B, double A)> colors, IReadOnlyList<int> triangles)
        {
            Points = points;
            Colors = colors;
            Triangles = triangles;
        }

        public IReadOnlyList<(double X, double Z)> Points { get; }
        public IReadOnlyList<(double R, double G, double B, double A)> Colors { get; }
        public IReadOnlyList<int> Triangles { get; }
    }

    /// <summary>
    /// V3.28.1 : anneaux au sol, à la place des disques unis. Du dehors vers le dedans : un liseré sombre qui le détache d'un sol clair, un filet clair, une lueur
    /// qui s'éteint, puis le sol nu.
    /// </summary>
    public static class RingLooks
    {
        /// <summary>Côtés de l'anneau.</summary>
        public const int Sides = 56;

        /// <summary>Opacité la plus forte du fond (au milieu) : un anneau n'est jamais un pavé de couleur.</summary>
        public const double MostFill = 0.12;

        /// <summary>Couleur linéaire du filet, et opacité du fond au milieu.</summary>
        public static ((double R, double G, double B) Color, double Fill) Of(RingKind kind) => kind switch
        {
            RingKind.Safe => ((0.22, 0.46, 0.95), 0.0),
            RingKind.Door => ((0.95, 0.60, 0.20), 0.0),
            RingKind.Target => ((1.0, 0.70, 0.22), 0.0),
            RingKind.Ally => ((0.30, 0.92, 0.82), 0.0),
            _ => ((0.95, 0.13, 0.07), 0.10),
        };

        /// <summary>L'anneau de <paramref name="kind"/>, au rayon 0,5 (son filet touche le bord).</summary>
        public static RingShape Shape(RingKind kind)
        {
            ((double r, double g, double b), double fill) = Of(kind);
            bool danger = kind == RingKind.Danger;
            double line = danger ? 0.012 : 0.030, glow = danger ? 0.10 : 0.17;
            // Rayon (part de 0,5), part de couleur (0 : ombre), opacité.
            (double Radius, double Tint, double Alpha)[] bands =
            {
                (1.0, 0, 0.0), (1.0 - line * 0.9, 0, danger ? 0.45 : 0.34), (1.0 - line * 1.3, 1, danger ? 0.95 : 0.80), (1.0 - line * 2.3, 1, danger ? 0.95 : 0.80), (1.0 - line * 3.4, 1, danger ? 0.34 : 0.24),
                (1.0 - line * 3.4 - glow, 1, fill > 0 ? fill : 0.05), (0.42, 1, fill * 0.6), (0, 1, fill * 0.6),
            };
            var points = new List<(double, double)>();
            var colors = new List<(double, double, double, double)>();
            var triangles = new List<int>();
            for (int k = 0; k < bands.Length; k++)
                for (int i = 0; i < Sides; i++)
                {
                    double a = i * 2 * Math.PI / Sides, q = bands[k].Radius * 0.5, t = bands[k].Tint, alpha = bands[k].Alpha;
                    // Quatre repères plus vifs sous une cible, et les hachures d'un danger : le filet n'est pas le même partout.
                    if (kind == RingKind.Target && k >= 2 && k <= 4) alpha *= Math.Abs(Math.Sin(2 * a)) > 0.93 ? 1.0 : 0.62;
                    points.Add((q * Math.Sin(a), q * Math.Cos(a)));
                    colors.Add((r * t, g * t, b * t, alpha));
                }
            for (int k = 0; k + 1 < bands.Length; k++)
                for (int i = 0; i < Sides; i++)
                {
                    int a = k * Sides + i, b2 = k * Sides + (i + 1) % Sides, c = a + Sides, d = b2 + Sides;
                    triangles.AddRange(new[] { a, b2, d });
                    if (k + 2 < bands.Length) triangles.AddRange(new[] { a, d, c });
                }
            return new RingShape(points, colors, triangles);
        }
    }
}
