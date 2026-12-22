using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.8 (les Échos qui racontent) : règles pures de l'affichage des Échos-souvenirs (testées sans Unity) : taille de la silhouette
    /// selon le témoin, teinte (blanc bleuté, plus pâle une fois regardé ; la voix d'en face, violette), transparence, et le rythme de la scène
    /// (fondu de chaque page). Affichage seulement : rien ne revient vers le cœur. Formes simples, aucun modèle acheté.
    /// </summary>
    public static class MemoryEchoLooks
    {
        /// <summary>Taille de la silhouette (largeur, profondeur, hauteur en mètres) selon le témoin.</summary>
        public static (double Length, double Width, double Height) Size(string? look) => look switch
        {
            "vieille_reine" => (0.8, 0.6, 1.05),   // agenouillée devant sa pierre
            "pecheuse" => (0.7, 0.55, 1.3),        // assise dans sa barque, la lanterne à la proue
            "mineur" => (0.65, 0.5, 1.6),          // courbé sous la roche
            "voix" => (0.9, 0.9, 1.9),             // une forme sans visage, plus haute qu'un homme
            "garde" => (0.6, 0.45, 1.7),           // un garçon de seize ans, la lance plus haute que lui
            _ => (0.6, 0.45, 1.75),
        };

        /// <summary>Hauteur de la lance du garde, de la lanterne du passeur et de la gardienne (m), ou 0 sans objet porté.</summary>
        public static double Prop(string? look) => look switch
        {
            "garde" => 2.3,
            "passeur" => 1.1,
            "pecheuse" => 1.1,
            "crieur" => 1.2,
            _ => 0,
        };

        /// <summary>Teinte de la silhouette : blanc bleuté (regardé : plus pâle et plus gris) ; la voix d'en face, violette.</summary>
        public static (double R, double G, double B) Tint(string? look, bool seen)
        {
            if (look == "voix") return seen ? (0.52, 0.36, 0.7) : (0.7, 0.45, 0.95);
            if (look == "vieille_reine" || look == "reine") return seen ? (0.7, 0.68, 0.74) : (0.92, 0.88, 1.0);   // la reine : un blanc de linceul
            return seen ? (0.6, 0.66, 0.78) : (0.78, 0.86, 1.0);
        }

        /// <summary>Opacité de la silhouette (0 à 1) : un souvenir, jamais un corps ; regardé, il s'efface un peu (essai du 21 décembre 2026 : à 0,28, il ne se voyait presque plus sur la neige).</summary>
        public static double Alpha(bool seen) => seen ? 0.42 : 0.56;

        /// <summary>
        /// Lueur de la silhouette à l'instant <paramref name="seconds"/> (0,7 à 1) : elle respire lentement, chaque Écho à son rythme
        /// (<paramref name="order"/>, sa place au livre), pour que deux Échos voisins ne battent pas ensemble.
        /// </summary>
        public static double Breath(double seconds, int order)
        {
            double period = 3.2 + (order % 5) * 0.35;
            return 0.85 + 0.15 * Math.Sin(seconds * 2 * Math.PI / period + order);
        }

        /// <summary>Durée du fondu d'une page de la scène (secondes) ; une page s'affiche d'abord en fondu, la touche passe ensuite à la suivante.</summary>
        public const double PageFade = 0.6;

        /// <summary>Opacité d'une page de la scène <paramref name="seconds"/> secondes après son ouverture (0 à 1).</summary>
        public static double PageAlpha(double seconds) => seconds <= 0 ? 0 : seconds >= PageFade ? 1 : seconds / PageFade;
    }
}
