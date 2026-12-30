using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.2 : les couleurs de la campagne, en lumière (espace Linéaire) : une par essence et par saison. Le feuillage n'a pas d'autre couleur que celle-ci, de près
    /// comme de loin (l'image <see cref="CountryImages"/> ne porte que des clartés) : elle ne saute donc pas d'un niveau de détail à l'autre. Accordées aux arbres de
    /// l'atelier et au pré (<c>SolTeinte.hlsl</c>).
    /// </summary>
    public static class CountryPalette
    {
        public const int Species = 13;

        /// <summary>Printemps, été, automne, hiver ; puis la part de cartes nues (rameaux sans feuilles) dans chaque saison.</summary>
        private static readonly double[][] Rows =
        {
            Row(0.118, 0.165, 0.036, 0.066, 0.112, 0.030, 0.215, 0.118, 0.028, 0.125, 0.100, 0.076, 0.10, 0, 0, 1),      // chêne
            Row(0.112, 0.180, 0.040, 0.060, 0.118, 0.028, 0.330, 0.150, 0.030, 0.150, 0.118, 0.090, 0, 0, 0, 1),         // hêtre
            Row(0.130, 0.185, 0.046, 0.095, 0.145, 0.038, 0.400, 0.275, 0.040, 0.165, 0.128, 0.105, 0, 0, 0.1, 1),       // bouleau
            Row(0.150, 0.185, 0.062, 0.108, 0.142, 0.052, 0.310, 0.245, 0.050, 0.235, 0.165, 0.060, 0, 0, 0.1, 1),       // saule
            Row(0.085, 0.140, 0.036, 0.048, 0.092, 0.028, 0.105, 0.115, 0.032, 0.120, 0.098, 0.080, 0, 0, 0, 1),         // aulne
            Row(0.120, 0.170, 0.044, 0.062, 0.102, 0.030, 0.190, 0.105, 0.032, 0.118, 0.092, 0.070, 0.05, 0, 0.1, 1),    // aubépine et ronce
            Row(0.050, 0.080, 0.034, 0.046, 0.076, 0.034, 0.048, 0.074, 0.032, 0.044, 0.068, 0.034, 0, 0, 0, 0),         // pin
            Row(0.034, 0.068, 0.026, 0.028, 0.056, 0.024, 0.028, 0.054, 0.024, 0.026, 0.050, 0.024, 0, 0, 0, 0),         // épicéa
            Row(0.200, 0.190, 0.030, 0.080, 0.118, 0.030, 0.092, 0.104, 0.034, 0.080, 0.088, 0.036, 0, 0, 0, 0),         // genêt (en fleur au printemps)
            Row(0.086, 0.076, 0.044, 0.138, 0.078, 0.106, 0.120, 0.068, 0.052, 0.090, 0.066, 0.048, 0, 0, 0, 0),         // bruyère (en fleur l'été)
            Row(0.190, 0.176, 0.156, 0.190, 0.176, 0.156, 0.190, 0.176, 0.156, 0.190, 0.176, 0.156, 0, 0, 0, 0),         // arbre mort
            Row(0.120, 0.160, 0.050, 0.110, 0.140, 0.048, 0.230, 0.180, 0.075, 0.260, 0.210, 0.110, 0, 0, 0, 0),         // roseau
            Row(0.330, 0.250, 0.098, 0.330, 0.250, 0.098, 0.300, 0.222, 0.086, 0.270, 0.200, 0.080, 0, 0, 0, 0),         // paille, foin
        };

        private static double[] Row(params double[] values) => values;

        /// <summary>La couleur d'une essence dans une saison (0 printemps à 3 hiver), et sa part de rameaux nus.</summary>
        public static (double R, double G, double B, double Bare) Of(CountrySpecies species, int season)
        {
            double[] row = Rows[(int)species];
            int s = Math.Max(0, Math.Min(3, season));
            return (row[3 * s], row[3 * s + 1], row[3 * s + 2], row[12 + s]);
        }

        /// <summary>
        /// Remplit <paramref name="into"/> (quatre nombres par essence, gardé par l'appelant) : les couleurs de <paramref name="season"/>, fondues depuis la saison
        /// d'avant pendant la transition (<paramref name="blend"/> de 0 à 1).
        /// </summary>
        public static void Fill(float[] into, int season, double blend)
        {
            if (into is null) throw new ArgumentNullException(nameof(into));
            if (into.Length < Species * 4) throw new ArgumentException("Tableau trop court.", nameof(into));
            double t = Math.Max(0, Math.Min(1, blend));
            int before = (Math.Max(0, Math.Min(3, season)) + 3) % 4;
            for (int i = 0; i < Species; i++)
            {
                var a = Of((CountrySpecies)i, before);
                var b = Of((CountrySpecies)i, season);
                into[4 * i] = (float)(a.R + (b.R - a.R) * t);
                into[4 * i + 1] = (float)(a.G + (b.G - a.G) * t);
                into[4 * i + 2] = (float)(a.B + (b.B - a.B) * t);
                into[4 * i + 3] = (float)(a.Bare + (b.Bare - a.Bare) * t);
            }
        }
    }
}
