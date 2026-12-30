using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026, défaut 7 : « un banc, une table ou un tonneau entre la caméra et le héros bouche la vue ») : les petits
    /// objets du décor passent en fondu comme les murs (<see cref="OccluderRules"/>), mais plus rarement : un banc derrière lequel on se tient ne cache que
    /// des tibias, il reste. Affichage seulement ; ni rayon physique ni allocation.
    /// </summary>
    public static class PropFade
    {
        /// <summary>Hauteur (m) sous laquelle un objet ne cache rien (vaisselle, galets, pétales), et au-dessus de laquelle il est un bâtiment ou un mât.</summary>
        public const double LeastHeight = 0.3, MostHeight = 2.5;

        /// <summary>Plus grand côté au sol (m) d'un petit objet : la table du banquet en fait 3,6 ; un mur ou une palissade, plus.</summary>
        public const double MostLength = 4.6;

        /// <summary>Distance (m) de la caméra à l'objet sous laquelle il remplit le bas de l'écran : cacher les jambes suffit alors à l'effacer.</summary>
        public const double NearEye = 3.0;

        /// <summary>Un objet de <paramref name="width"/> × <paramref name="height"/> × <paramref name="depth"/> m est-il un petit décor qui s'efface ?</summary>
        public static bool Small(double width, double height, double depth) =>
            height >= LeastHeight && height <= MostHeight && width <= MostLength && depth <= MostLength;

        /// <summary>
        /// L'objet cache-t-il le héros ? Son buste ou sa tête : toujours. Ses jambes seules : si l'objet est tout près de la caméra
        /// (<see cref="NearEye"/>). <paramref name="body"/> est le milieu du corps affiché, comme pour <see cref="OccluderRules.MasksBody"/>.
        /// </summary>
        public static bool Masks((double X, double Y, double Z) camera, (double X, double Y, double Z) body, (double X, double Y, double Z) min,
            (double X, double Y, double Z) max)
        {
            for (int i = OccluderRules.BodyPoints.Count - 1; i > 0; i--)
                if (OccluderRules.SegmentHitsBox(camera, (body.X, body.Y + OccluderRules.BodyPoints[i], body.Z), min, max)) return true;
            return OccluderRules.DistanceToBox(camera, min, max) < NearEye
                && OccluderRules.SegmentHitsBox(camera, (body.X, body.Y + OccluderRules.BodyPoints[0], body.Z), min, max);
        }
    }
}
