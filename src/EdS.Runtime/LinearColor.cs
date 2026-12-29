using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.26.2 : passage d'une couleur d'écran (sRGB, celle des tables et des réglages) à la lumière (espace Linéaire du projet) et retour. Unity convertit
    /// lui-même les <c>Color</c> de la lumière, de l'ambiance, de la brume et des propriétés « Color » d'une matière ; il ne convertit ni les
    /// <c>Vector4</c>, ni les globales, ni les couleurs [HDR], ni les nombres écrits dans un shader : ceux-là passent par ici.
    /// </summary>
    public static class LinearColor
    {
        /// <summary>Lumière d'une composante d'écran <paramref name="screen"/> (au-dessus de 1, la même courbe continue).</summary>
        public static double ToLinear(double screen) =>
            !(screen > 0) ? 0 : screen <= 0.04045 ? screen / 12.92 : Math.Pow((screen + 0.055) / 1.055, 2.4);

        /// <summary>Composante d'écran d'une lumière <paramref name="linear"/>.</summary>
        public static double ToScreen(double linear) =>
            !(linear > 0) ? 0 : linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;

        public static StyleTint ToLinear(StyleTint screen) => new StyleTint(ToLinear(screen.R), ToLinear(screen.G), ToLinear(screen.B));

        /// <summary>Clarté d'une lumière.</summary>
        public static double Light(StyleTint linear) => 0.2126 * linear.R + 0.7152 * linear.G + 0.0722 * linear.B;

        /// <summary>Teinte seule d'une couleur d'écran : en lumière, de clarté 1 (elle colore sans éclaircir ni assombrir).</summary>
        public static StyleTint Hue(StyleTint screen)
        {
            StyleTint l = ToLinear(screen);
            double light = Light(l);
            return light > 0 ? new StyleTint(l.R / light, l.G / light, l.B / light) : StyleTint.White;
        }

        /// <summary>
        /// Teinte de saison pour <c>_EdsSeasonTint</c> : les shaders multiplient par deux fois la valeur (0,5 : rien ne change). Le facteur, réglé sur des
        /// couleurs d'écran, est porté en lumière ; envoyé tel quel, il serait trop faible, et converti comme une couleur, le gris neutre assombrirait tout.
        /// </summary>
        public static StyleTint SeasonFactor(double r, double g, double b) => new StyleTint(ToLinear(2 * r) / 2, ToLinear(2 * g) / 2, ToLinear(2 * b) / 2);
    }
}
