using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : « F : parler à Gaspard, le vieux garde » affiché sans arrêt en promenade, parce qu'il suit le héros) :
    /// quand l'invite d'un compagnon, et son nom, se montrent. Il faut que le héros soit arrêté depuis <see cref="StillSeconds"/>, hors combat, et tourné
    /// vers lui ou tout près ; dès qu'il repart, plus rien. Ce que fait la touche ne change pas (<see cref="AdventureSession.TroopNpcInReach"/>). Sans Unity ;
    /// rien d'alloué. Affichage seulement.
    /// </summary>
    public sealed class CompanionPrompt
    {
        /// <summary>Le héros est arrêté depuis tant de secondes.</summary>
        public const float StillSeconds = 1.5f;

        /// <summary>Tout près (m) : même sans le regarder.</summary>
        public const double CloseMetres = 2.0;

        /// <summary>Ouverture du regard (degrés, des deux côtés) : le même cône que le choix de l'interlocuteur (<see cref="Interlocutors.FacingArcDegrees"/>).</summary>
        public const double FacingDegrees = Interlocutors.FacingArcDegrees / 2.0;

        /// <summary>Un écart plus petit (m) n'est pas un pas : la place montrée tremble un peu d'une image à l'autre.</summary>
        public const double StepMetres = 0.12;

        private double _x = double.NaN, _z = double.NaN;
        private float _still;

        /// <summary>L'invite du compagnon à portée se montre à cette image.</summary>
        public bool Shown { get; private set; }

        /// <summary>
        /// Une image de <paramref name="seconds"/> s : le héros en (<paramref name="x"/>, <paramref name="z"/>) regarde vers <paramref name="yaw"/> (degrés, 0 au nord) ;
        /// <paramref name="moving"/> : il marche ; <paramref name="companion"/> : où est le compagnon à qui la touche parlerait, ou null.
        /// </summary>
        public bool Update(double x, double z, double yaw, bool moving, bool fighting, (double X, double Z)? companion, float seconds)
        {
            double dx = x - _x, dz = z - _z;
            bool stepped = !(dx * dx + dz * dz <= StepMetres * StepMetres);   // première image, ou place inconnue : il vient d'arriver
            if (stepped)
            {
                _x = x;
                _z = z;
            }
            _still = moving || stepped || fighting ? 0f : _still + (seconds > 0f ? Math.Min(seconds, HudPresence.LongestStep) : 0f);
            return Shown = _still >= StillSeconds && companion is (double cx, double cz) && Faces(cx - x, cz - z, yaw);
        }

        /// <summary>Une autre partie ou une autre zone : l'attente repart.</summary>
        public void Reset()
        {
            _x = _z = double.NaN;
            _still = 0f;
            Shown = false;
        }

        /// <summary>Le compagnon, à (<paramref name="dx"/>, <paramref name="dz"/>) m du héros, est tout près, ou devant son regard.</summary>
        private static bool Faces(double dx, double dz, double yaw)
        {
            double d = Math.Sqrt(dx * dx + dz * dz);
            if (d <= CloseMetres) return true;
            double a = yaw * Math.PI / 180;
            return (dx * Math.Sin(a) + dz * Math.Cos(a)) / d >= Math.Cos(FacingDegrees * Math.PI / 180);
        }
    }
}
