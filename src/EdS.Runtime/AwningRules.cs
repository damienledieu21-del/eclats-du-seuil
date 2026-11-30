using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.72 (essai joué du 30 novembre 2026, point 8 ; revue Codex de la PR #286) : quand le toit de l'auvent de la forge s'efface. Règles pures
    /// (testées) ; le jeu Unity n'applique que la décision. Le toit s'efface dès que le joueur est à moins de 7 m de son emprise (la caméra,
    /// derrière lui, serait dans le toit) ou que la caméra est à moins de 1 m ; il ne revient que 1,5 m plus loin (8,5 m, 1,5 m) : pas de
    /// clignotement.
    /// </summary>
    public static class AwningRules
    {
        /// <summary>Distance du joueur sous laquelle le toit s'efface, et distance au-delà de laquelle il revient (hystérésis de 1,5 m).</summary>
        public const double PlayerHideMeters = 7.0, PlayerShowMeters = 8.5;

        /// <summary>Distance de la caméra sous laquelle le toit s'efface, et au-delà de laquelle il revient.</summary>
        public const double CameraHideMeters = 1.0, CameraShowMeters = 1.5;

        /// <summary>Distance (plan horizontal) d'un point à l'emprise d'une boîte ; 0 dedans. Valeurs finies exigées.</summary>
        public static double Distance(double minX, double maxX, double minZ, double maxZ, double x, double z)
        {
            foreach (double v in new[] { minX, maxX, minZ, maxZ, x, z })
                if (double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentOutOfRangeException(nameof(x), "valeur non finie");
            if (minX > maxX || minZ > maxZ) throw new ArgumentException("boîte à l'envers");
            double dx = Math.Max(0.0, Math.Max(minX - x, x - maxX));
            double dz = Math.Max(0.0, Math.Max(minZ - z, z - maxZ));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Le toit doit-il être caché ? <paramref name="hidden"/> : il l'est déjà (seuils de retour) ; <paramref name="cameraDistance"/> :
        /// distance de la caméra à l'emprise (null : pas de caméra).
        /// </summary>
        public static bool ShouldHide(bool hidden, double playerDistance, double? cameraDistance)
        {
            if (double.IsNaN(playerDistance) || playerDistance < 0) throw new ArgumentOutOfRangeException(nameof(playerDistance));
            if (cameraDistance is double c && (double.IsNaN(c) || c < 0)) throw new ArgumentOutOfRangeException(nameof(cameraDistance));
            bool playerNear = playerDistance < (hidden ? PlayerShowMeters : PlayerHideMeters);
            bool cameraIn = cameraDistance is double d && d < (hidden ? CameraShowMeters : CameraHideMeters);
            return playerNear || cameraIn;
        }
    }
}
