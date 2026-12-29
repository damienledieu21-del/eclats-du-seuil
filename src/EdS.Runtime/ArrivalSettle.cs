namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026, défaut 9 : après « Continuer », en pleine fête, 13 images par seconde et des images à 350 ms pendant une
    /// dizaine de secondes) : ce qui se posait encore après l'écran titre (décor des noces, étals, habitants, maisons, créatures) se pose derrière lui,
    /// tant qu'il en reste et au plus <see cref="MostSeconds"/>, puis le monde est dessiné une fois dans chaque direction.
    /// </summary>
    public static class ArrivalSettle
    {
        /// <summary>Attente de plus (s), au plus, avant que « Continuer » réponde ; ce qui reste vient ensuite, comme avant.</summary>
        public const double MostSeconds = 4.0;

        /// <summary>Travail par image (ms) : l'écran titre continue de s'animer.</summary>
        public const double SliceMs = 50;

        /// <summary>
        /// Directions dessinées derrière l'écran : le premier rendu d'un shader, d'une texture ou d'un modèle coûte cher, et le joueur tourne la vue dès
        /// l'arrivée. Le ciel, le sol et les façades y passent avec les réglages exacts du moment, sans relevé de variantes.
        /// </summary>
        public const int Directions = 4;

        /// <summary>Encore une image de préparation, après <paramref name="seconds"/> s ?</summary>
        public static bool More(bool pending, double seconds) => pending && seconds < MostSeconds;

        /// <summary>Encore un morceau dans cette image, après <paramref name="elapsedMs"/> ms ?</summary>
        public static bool Slice(bool pending, double elapsedMs) => pending && elapsedMs < SliceMs;

        /// <summary>Écart de cap (degrés) de la vue pour la direction <paramref name="i"/>.</summary>
        public static float Turn(int i) => 360f / Directions * (i % Directions);
    }
}
