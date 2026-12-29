using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.25.7 (essai du 29 décembre 2026, 22 h : « le verre des lanternes est un petit rectangle blanc ») : les couleurs de lumière du soir, calculées pour
    /// le projet en espace **linéaire** : une lueur (HDR) s'ajoute telle quelle, sans conversion ; une forte lueur sur trois canaux sort donc blanche. Ici, le rouge
    /// seul touche le maximum : le verre reste ambré. Sans Unity.
    /// </summary>
    public static class LampGlow
    {
        /// <summary>
        /// Lueur linéaire du verre, multipliée par l'image des étals (case « lanterne », jaune pâle). <paramref name="lamps"/> : 0 le jour, 1 la nuit.
        /// </summary>
        public static (double R, double G, double B) Glass(double lamps)
        {
            double k = Math.Max(0, Math.Min(1, lamps));
            return (1.15 * k, 0.56 * k, 0.2 * k);
        }

        /// <summary>Teinte moyenne de la case « lanterne » de l'image des étals, en linéaire (vérifiée par un test).</summary>
        public static readonly (double R, double G, double B) PaneTint = (0.93, 0.67, 0.22);

        /// <summary>Couleur (linéaire) des halos et des taches au sol, et leur force à la nuit pleine.</summary>
        public static readonly (double R, double G, double B) Warm = (1.0, 0.47, 0.13);

        public const double Halo = 0.55, Pool = 0.3;

        /// <summary>Ce qu'affiche l'écran (sRGB, 0 à 1) d'une composante linéaire.</summary>
        public static double Shown(double linear)
        {
            double c = Math.Max(0, Math.Min(1, linear));
            return c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
        }
    }
}
