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

        /// <summary>
        /// V3.01 (essai du jeu construit, 4 décembre 2026 : la caméra au nord de l'auvent, le joueur au sud, le toit remplissait le bas de
        /// l'écran) : le toit s'efface aussi quand la ligne de vue caméra-joueur passe au-dessus de lui, c'est-à-dire quand le segment
        /// caméra-joueur (plan horizontal) passe à moins de 1 m de son emprise (retour à 1,5 m). <paramref name="sightDistance"/> :
        /// <see cref="SegmentDistance"/> (null : pas de caméra).
        /// </summary>
        public static bool ShouldHide(bool hidden, double playerDistance, double? cameraDistance, double? sightDistance)
        {
            if (sightDistance is double s && (double.IsNaN(s) || s < 0)) throw new ArgumentOutOfRangeException(nameof(sightDistance));
            bool sightOver = sightDistance is double v && v < (hidden ? CameraShowMeters : CameraHideMeters);
            return ShouldHide(hidden, playerDistance, cameraDistance) || sightOver;
        }

        /// <summary>
        /// V3.01 : distance (plan horizontal) du segment (ax, az)-(bx, bz) à l'emprise ; 0 s'il la touche ou la traverse. Valeurs finies exigées.
        /// </summary>
        public static double SegmentDistance(double minX, double maxX, double minZ, double maxZ, double ax, double az, double bx, double bz)
        {
            double fromA = Distance(minX, maxX, minZ, maxZ, ax, az), fromB = Distance(minX, maxX, minZ, maxZ, bx, bz);
            if (fromA == 0.0 || fromB == 0.0 || Crosses(minX, maxX, minZ, maxZ, ax, az, bx, bz)) return 0.0;
            double best = Math.Min(fromA, fromB);
            best = Math.Min(best, PointToSegment(minX, minZ, ax, az, bx, bz));
            best = Math.Min(best, PointToSegment(minX, maxZ, ax, az, bx, bz));
            best = Math.Min(best, PointToSegment(maxX, minZ, ax, az, bx, bz));
            best = Math.Min(best, PointToSegment(maxX, maxZ, ax, az, bx, bz));
            return best;
        }

        /// <summary>Le segment traverse-t-il le rectangle (découpage de Liang-Barsky) ?</summary>
        private static bool Crosses(double minX, double maxX, double minZ, double maxZ, double ax, double az, double bx, double bz)
        {
            double t0 = 0.0, t1 = 1.0, dx = bx - ax, dz = bz - az;
            return Clip(-dx, ax - minX, ref t0, ref t1) && Clip(dx, maxX - ax, ref t0, ref t1)
                && Clip(-dz, az - minZ, ref t0, ref t1) && Clip(dz, maxZ - az, ref t0, ref t1);
        }

        private static bool Clip(double p, double q, ref double t0, ref double t1)
        {
            if (p == 0.0) return q >= 0.0;
            double r = q / p;
            if (p < 0.0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }

        private static double PointToSegment(double px, double pz, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, length = dx * dx + dz * dz;
            double t = length == 0.0 ? 0.0 : Math.Max(0.0, Math.Min(1.0, ((px - ax) * dx + (pz - az) * dz) / length));
            double ex = ax + t * dx - px, ez = az + t * dz - pz;
            return Math.Sqrt(ex * ex + ez * ez);
        }
    }
}
