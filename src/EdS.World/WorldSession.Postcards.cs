using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.World
{
    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : dans une session, le mode photo s'ouvre hors combat
    /// seulement, et une photo prise à un point de vue caché (<see cref="Postcards"/>), dans le bon sens et aux bonnes conditions, met sa
    /// carte postale à l'album (<see cref="SavedExploration.Postcards"/>, sauvegarde v42). Refus atomiques : refusée, une photo ne change rien.
    /// La photo elle-même (l'image) est affaire de l'affichage : le cœur ne la lit pas.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Le mode photo peut s'ouvrir maintenant (héros présent et vivant, hors combat), sinon le motif.</summary>
        public PostcardRefusal PhotoModeRefusal
        {
            get
            {
                if (!(Standing() is GroundVector)) return PostcardRefusal.Unavailable;
                return InCombat ? PostcardRefusal.InCombat : PostcardRefusal.None;
            }
        }

        /// <summary>Le point de vue où se tient le héros (zone de la partie), ou null.</summary>
        public PostcardSpot? PostcardSpotHere =>
            Standing() is GroundVector at && Definition is ZoneDefinition zone ? Postcards.At(zone.Id, at) : null;

        /// <summary>La carte postale du point de vue <paramref name="viewpoint"/> est à l'album.</summary>
        public bool HasPostcard(string viewpoint) => _character.Exploration.HasPostcard(viewpoint);

        /// <summary>
        /// Une photo prise maintenant, la vue tournée vers <paramref name="aim"/> (direction au sol, sa longueur ne compte pas). Rend le motif
        /// qui manque, ou <see cref="PostcardRefusal.None"/> : la photo vaut la carte du point de vue <paramref name="spot"/>
        /// (<paramref name="added"/> : elle vient d'entrer à l'album ; faux si elle y était déjà). En combat, rien ne se prend.
        /// </summary>
        public PostcardRefusal TakePostcard(GroundVector aim, out PostcardSpot? spot, out bool added)
        {
            spot = null;
            added = false;
            PostcardRefusal open = PhotoModeRefusal;
            if (open != PostcardRefusal.None) return open;
            if (!(Standing() is GroundVector at) || !(Definition is ZoneDefinition zone)) return PostcardRefusal.Unavailable;
            spot = Postcards.At(zone.Id, at);
            if (spot is null) return PostcardRefusal.NoViewpoint;
            PostcardRefusal why = Postcards.Check(spot, at, aim, Zone.Time.Phase, Weather.Kind, SeasonIndex, zone.Sheltered);
            if (why != PostcardRefusal.None) return why;
            if (_character.Exploration.HasPostcard(spot.Id)) return PostcardRefusal.None;
            if (!_character.Exploration.RoomForPostcard(spot.Id)) return PostcardRefusal.AlbumFull;   // avant toute mutation
            _character = _character.WithExploration(_character.Exploration.WithPostcard(spot.Id));
            added = true;
            return PostcardRefusal.None;
        }
    }
}
