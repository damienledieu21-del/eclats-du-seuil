using EdS.Domain.Time;

namespace EdS.Runtime
{
    public sealed partial class AdventureSession
    {
        /// <summary>
        /// V3.23.15 (essai du 17 décembre 2026 : à la grotte de la cascade, rien n'était gelé) : la glace de la saison <b>du dehors</b>, de 0
        /// à 1 (celle du lac : elle se forme du 1er au 7 décembre, prise du 8 décembre à fin février), même à l'abri : le rideau d'eau vu de
        /// dedans la grotte est la chute de la cascade, qui gèle avec elle. <see cref="SeasonShown"/> garde sa règle (ni neige ni glace dans un
        /// dessous). 0 sans date fournie et dans l'Envers (sans saisons). Affichage seulement.
        /// </summary>
        public float OutsideIce
        {
            get
            {
                if (World.Definition?.Envers == true || !(World.CivilSeason is SeasonState s)) return 0f;
                return SeasonLook.Of(s).Ice;
            }
        }
    }
}
