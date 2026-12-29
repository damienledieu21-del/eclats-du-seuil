using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.26.2 : rendu des tons du dehors, de la famille « AgX » (principe public : rapprocher un peu les couleurs du gris, passer chaque composante dans une
    /// courbe en S sur la lumière en diaphragmes, puis rendre une partie de la couleur ; code et nombres écrits pour ce jeu). Une couleur très claire pâlit au
    /// lieu de virer : la flamme d'une lanterne reste ambrée sur ses bords, la neige garde son relief près du blanc.
    /// <para>
    /// Le calcul est fait une fois, dans une table (<see cref="Lookup"/>) que le post-traitement d'URP lit après son rendu « Neutral » (« Color Lookup » :
    /// table de l'écran, bornée à 1). La table défait donc d'abord ce rendu (<see cref="FromNeutral"/>), dont le blanc est à <see cref="White"/>. Sans la
    /// table, il reste « Neutral », comme avant.
    /// </para>
    /// </summary>
    public static class SceneTones
    {
        // Courbe « Neutral » d'URP (Color.hlsl, NeutralTonemap) : les constantes sont celles qu'il faut défaire.
        private const double A = 0.2, B = 0.29, C = 0.24, D = 0.272, E = 0.02, F = 0.3, WhiteLevel = 5.3;

        private static readonly double WhiteScale = 1 / Hable(WhiteLevel);

        /// <summary>Lumière qui devient le blanc de l'écran : ce que « Neutral » porte à 1.</summary>
        public static readonly double White = WhiteLevel / WhiteScale;

        /// <summary>Le gris moyen garde sa clarté.</summary>
        public const double Grey = 0.18;

        /// <summary>Contraste au gris moyen, douceur du haut et du bas de la courbe, noir (diaphragmes sous le gris).</summary>
        private const double Slope = 1.08, Shoulder = 3, Toe = 1.5, Black = 10;

        /// <summary>Part de gris mêlée avant la courbe, et part retirée après.</summary>
        private const double Inset = 0.18, Outset = 0.15;

        private static double Hable(double x) => (x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F) - E / F;

        /// <summary>Le rendu « Neutral » d'URP d'une composante de lumière.</summary>
        public static double Neutral(double light) => Math.Min(1, Hable(Math.Max(0, light) * WhiteScale) * WhiteScale);

        /// <summary>L'inverse de <see cref="Neutral"/>, de 0 à <see cref="White"/>.</summary>
        public static double FromNeutral(double shown)
        {
            shown = Math.Max(0, Math.Min(1, shown));
            double k = shown / WhiteScale + E / F;
            double a = A * (1 - k), b = B * (C - k), c = D * E - k * D * F;
            return Math.Max(0, (-b + Math.Sqrt(Math.Max(0, b * b - 4 * a * c))) / (2 * a) / WhiteScale);
        }

        /// <summary>La courbe en S d'une composante : de la lumière à l'écran (0 à 1).</summary>
        public static double Curve(double light)
        {
            double mid = Math.Pow(Grey, 1 / 2.2), slope = mid * Math.Log(2) * Slope / 2.2;
            double stops = Math.Log(Math.Max(light, 1e-9) / Grey, 2), top = Math.Log(White / Grey, 2);
            return stops >= 0 ? mid + Bend(slope * stops, slope * top, 1 - mid, Shoulder) : mid - Bend(-slope * stops, slope * Black, mid, Toe);
        }

        /// <summary>Droite de pente 1 à l'origine qui se courbe pour passer par (<paramref name="end"/>, <paramref name="limit"/>), plate au-delà.</summary>
        private static double Bend(double x, double end, double limit, double power)
        {
            x = Math.Min(x, end);
            double k = (Math.Pow(end / limit, power) - 1) / Math.Pow(end, power);
            return x / Math.Pow(1 + k * Math.Pow(x, power), 1 / power);
        }

        /// <summary>Couleur d'écran (0 à 1) de la lumière <paramref name="light"/> (exposition comprise).</summary>
        public static StyleTint Shown(StyleTint light)
        {
            double r = Math.Max(0, Math.Min(White, light.R)), g = Math.Max(0, Math.Min(White, light.G)), b = Math.Max(0, Math.Min(White, light.B));
            double grey = (r + g + b) / 3;
            r = Curve(r + (grey - r) * Inset);
            g = Curve(g + (grey - g) * Inset);
            b = Curve(b + (grey - b) * Inset);
            grey = (r + g + b) / 3;
            return new StyleTint(Back(r, grey), Back(g, grey), Back(b, grey));
        }

        private static double Back(double value, double grey) => Math.Max(0, Math.Min(1, grey + (value - grey) / (1 - Outset)));

        /// <summary>
        /// La table de « Color Lookup » : <paramref name="size"/> tranches de bleu côte à côte, rouge en largeur, vert de bas en haut ; trois nombres par
        /// point. Entrée et sortie en couleurs d'écran.
        /// </summary>
        public static float[] Lookup(int size)
        {
            if (size < 2 || size > 128) throw new ArgumentOutOfRangeException(nameof(size));
            var light = new double[size];
            for (int i = 0; i < size; i++) light[i] = FromNeutral(LinearColor.ToLinear(i / (size - 1.0)));
            var table = new float[size * size * size * 3];
            int at = 0;
            for (int g = 0; g < size; g++)
                for (int b = 0; b < size; b++)
                    for (int r = 0; r < size; r++)
                    {
                        StyleTint shown = Shown(new StyleTint(light[r], light[g], light[b]));
                        table[at++] = (float)shown.R;
                        table[at++] = (float)shown.G;
                        table[at++] = (float)shown.B;
                    }
            return table;
        }
    }
}
