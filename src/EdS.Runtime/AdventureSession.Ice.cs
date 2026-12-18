using System.Collections.Generic;
using System.Linq;
using EdS.Data.Fishing;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    public sealed partial class AdventureSession
    {
        /// <summary>
        /// V3.23.14 (essai du 17 décembre 2026, sauvegarde « glace ») : les bandes de glace praticable de la zone de l'histoire (obstacles
        /// d'eau marqués <see cref="WinterLook.WalkableIceTag"/>), qu'elles soient ouvertes ou non, en mètres ; vide ailleurs. Affichage seulement.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<(double X, double Z)>> IceStrips()
        {
            if (!World.InStoryZone || World.Definition?.Setup.Space is null) return new List<IReadOnlyList<(double X, double Z)>>();
            return World.Definition.Setup.Space.Obstacles.Where(o => WinterLook.IceWater(o.Id))
                .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList()).ToList();
        }

        /// <summary>
        /// V3.23.14 : la glace du lac est praticable en ce moment (un poste de pêche sur la glace est ouvert : le passage saisonnier l'est) ;
        /// la nappe de glace et les trous se montrent alors.
        /// </summary>
        public bool IceOpen => World.InStoryZone && World.FishingBook is FishingBook book && book.Spots.Any(s => s.Passage != null && World.SpotOpen(s));
    }
}
