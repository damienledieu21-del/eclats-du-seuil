using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.20 (essai en jeu du 18 décembre 2026 : un nom collé en haut au milieu de l'écran, sur la ligne de l'état du monde, comme celui
    /// d'un personnage hors champ ou derrière la caméra) : une étiquette posée au-dessus d'un personnage ou d'un repère de la scène n'est
    /// montrée que si son point d'ancrage est vraiment devant la caméra et dans l'écran, sans Unity. Rien n'est collé au bord : hors de
    /// l'écran, rien. Affichage seulement : aucune règle de jeu ne passe par ici.
    /// </summary>
    public static class WorldLabels
    {
        /// <summary>
        /// Profondeur minimale (m, devant la caméra) d'un point d'ancrage : plus près (ou derrière), sa projection part très loin et n'a plus
        /// de sens (le plan proche de la caméra du jeu est à 0,1 m).
        /// </summary>
        public const double MinDepth = 0.3;

        /// <summary>
        /// Le point d'ancrage projeté (<paramref name="x"/>, <paramref name="y"/> en pixels de l'écran, <paramref name="depth"/> en mètres
        /// devant la caméra, comme le rend <c>Camera.WorldToScreenPoint</c>) est-il devant la caméra et dans l'écran de
        /// <paramref name="screenWidth"/> × <paramref name="screenHeight"/> pixels (bords compris) ? Faux pour un NaN ou un infini.
        /// </summary>
        public static bool OnScreen(double x, double y, double depth, double screenWidth, double screenHeight)
        {
            if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(depth) || double.IsInfinity(x) || double.IsInfinity(y)) return false;
            if (!(screenWidth > 0) || !(screenHeight > 0) || depth < MinDepth) return false;
            return x >= 0 && x <= screenWidth && y >= 0 && y <= screenHeight;
        }
    }
}
