using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23 (pêche à l'écran) : règles d'affichage de la canne, de la ligne et du bouchon, sans Unity (testées dans le cœur). Le bouchon se pose
    /// à <see cref="CastDistance"/> devant le joueur au lancer, vole sur un arc pendant <see cref="CastSeconds"/>, flotte (petites oscillations
    /// et deux touches pour rien), plonge quand ça mord, reste immobile si la touche est passée. Affichage seulement : la pêche (délais, touche,
    /// prise) est réglée par le monde.
    /// </summary>
    public static class FishingLook
    {
        /// <summary>Distance (m) du bouchon devant le joueur.</summary>
        public const double CastDistance = 6.0;

        /// <summary>Durée (s) du vol du bouchon au lancer.</summary>
        public const double CastSeconds = 0.8;

        /// <summary>Hauteur (m) de la cime de l'arc du lancer au-dessus de la ligne droite.</summary>
        public const double CastArc = 2.2;

        /// <summary>Longueur (m) de la canne.</summary>
        public const double RodLength = 2.6;

        /// <summary>Enfoncement (m) du bouchon quand ça mord, et amplitude de son flottement.</summary>
        public const double BiteDip = 0.14, FloatAmplitude = 0.018;

        /// <summary>Durée (s) du poisson qui sort de l'eau jusqu'à la main après une prise.</summary>
        public const double CatchSeconds = 0.9;

        /// <summary>Point d'eau du bouchon : <see cref="CastDistance"/> devant (<paramref name="fx"/>, <paramref name="fz"/>, normalisé ici).</summary>
        public static (double X, double Z) BobberPoint(double px, double pz, double fx, double fz)
        {
            double n = Math.Sqrt(fx * fx + fz * fz);
            if (!(n > 1e-6)) { fx = 0; fz = 1; n = 1; }
            return (px + fx / n * CastDistance, pz + fz / n * CastDistance);
        }

        /// <summary>Avancée du vol du bouchon (0 au lancer, 1 posé), d'après le temps écoulé depuis le lancer.</summary>
        public static double CastProgress(double seconds) => seconds <= 0 ? 0 : seconds >= CastSeconds ? 1 : seconds / CastSeconds;

        /// <summary>Hauteur au-dessus de la droite du lancer, à l'avancée <paramref name="k"/> (parabole, nulle aux deux bouts).</summary>
        public static double ArcHeight(double k) => k <= 0 || k >= 1 ? 0 : 4 * CastArc * k * (1 - k);

        /// <summary>
        /// Décalage vertical (m) du bouchon posé, à l'instant <paramref name="t"/> (s), selon l'état de la ligne : flottement, deux petites
        /// touches pour rien toutes les 4,5 s, plongée et secousses quand ça mord, immobile si la touche est passée.
        /// </summary>
        public static double BobberDrop(FishingLineState state, double t)
        {
            switch (state)
            {
                case FishingLineState.Biting:
                    return -BiteDip + 0.03 * Math.Sin(t * 31.0);
                case FishingLineState.Missed:
                    return 0;
                case FishingLineState.Waiting:
                {
                    double drift = FloatAmplitude * Math.Sin(t * 2 * Math.PI / 1.6);
                    double phase = t % 4.5;
                    double nibble = phase < 0.25 ? -0.04 * Math.Sin(phase / 0.25 * Math.PI) : 0;
                    return drift + nibble;
                }
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Inclinaison (degrés au-dessus de l'horizontale) de la canne : levée au lancer puis abaissée en fouettant, posée en attente, qui
        /// tremble quand ça mord, relevée d'un coup après la prise.
        /// </summary>
        public static double RodPitch(FishingLineState state, double castProgress, double t, double sinceCatch = double.PositiveInfinity)
        {
            if (sinceCatch < CatchSeconds) return 30 + 45 * Math.Sin(Math.Min(1, sinceCatch / 0.25) * Math.PI / 2);
            if (state == FishingLineState.None) return 70;
            if (castProgress < 1) return castProgress < 0.25 ? 70 + 20 * (castProgress / 0.25) : 90 - 60 * ((castProgress - 0.25) / 0.75);
            if (state == FishingLineState.Biting) return 22 + 6 * Math.Sin(t * 27.0);
            return 30 + 1.5 * Math.Sin(t * 1.3);
        }

        /// <summary>Courbure (m) du milieu de la ligne sous la droite canne-bouchon : détendue en attente, tendue quand ça mord.</summary>
        public static double LineSag(FishingLineState state, double castProgress) =>
            castProgress < 1 ? 0.05 : state == FishingLineState.Biting ? 0.02 : state == FishingLineState.Missed ? 0.45 : 0.3;

        /// <summary>Point de la ligne à l'avancée <paramref name="k"/> (0 : bout de la canne, 1 : bouchon), creusée de <paramref name="sag"/>.</summary>
        public static double LineDrop(double k, double sag) => -sag * 4 * k * (1 - k);
    }
}
