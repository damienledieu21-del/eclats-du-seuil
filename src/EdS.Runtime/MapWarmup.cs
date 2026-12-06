using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.03 (9/n), chargement par zone (relevé du jeu construit du 4 décembre 2026, deuxième lancement : 1,2 s d'une image figée pour
    /// « repères et PNJ », 1,5 s avant le sol) : calcule d'avance, sur le fil de calcul qui lit la partie, ce que le fil du jeu calculait à
    /// l'ouverture de l'aventure sans rien demander à Unity : la carte de la zone, l'habillage du Bourg et les champs de l'aire entière (gardés
    /// par la carte) et le relief d'affichage de l'aire entière (rendu, à reprendre par le fil du jeu). Rien d'autre ne touche la partie
    /// pendant ce temps (elle n'est pas encore prise par le jeu).
    /// </summary>
    public static class MapWarmup
    {
        /// <summary>Relief préparé pour la carte de l'aire entière <see cref="Whole"/> (à reprendre seulement pour cette même carte).</summary>
        public sealed class Prepared
        {
            public Prepared(AdventureMap whole, GroundRelief relief)
            {
                Whole = whole ?? throw new ArgumentNullException(nameof(whole));
                Relief = relief ?? throw new ArgumentNullException(nameof(relief));
            }

            /// <summary>Carte de l'aire entière pour laquelle le relief a été calculé.</summary>
            public AdventureMap Whole { get; }

            /// <summary>Relief d'affichage de <see cref="Whole"/> (<see cref="GroundRelief.For"/>).</summary>
            public GroundRelief Relief { get; }

            /// <summary>Le relief vaut-il pour la carte <paramref name="map"/> (même carte de l'aire entière, pas une carte recalculée) ?</summary>
            public bool Fits(AdventureMap? map) => map != null && ReferenceEquals(map.Whole, Whole);
        }

        /// <summary>
        /// Prépare la carte de la zone de <paramref name="session"/> (gardée par la session), son Bourg et ses champs (gardés par la carte de
        /// l'aire entière) et rend son relief. Mêmes calculs que ceux du fil du jeu, dans le même ordre de données : le résultat est le même.
        /// </summary>
        public static Prepared Prepare(AdventureSession session) => Prepare(session, null);

        /// <summary>
        /// V3.05 (2e partie) (essai automatique du 6 décembre 2026 : 7 à 12 s pour revenir dans les Vallons, surtout cette préparation) :
        /// comme <see cref="Prepare(AdventureSession)"/>, en reprenant le relief, le Bourg et les champs d'une visite précédente de même
        /// signature parmi <paramref name="earlier"/> (null : aucune). Même résultat, calculé une seule fois.
        /// </summary>
        public static Prepared Prepare(AdventureSession session, IReadOnlyList<Prepared>? earlier)
        {
            if (session is null) throw new ArgumentNullException(nameof(session));
            return Prepare(session.Map, earlier);
        }

        /// <summary>
        /// V3.05 (3e partie) : comme <see cref="Prepare(AdventureSession, IReadOnlyList{Prepared})"/>, pour une carte déjà faite (la carte
        /// d'arrivée d'une porte, <see cref="AdventureSession.ArrivalMap"/>) : rien d'autre que cette carte n'est lu, sur n'importe quel fil,
        /// tant que personne d'autre ne la touche.
        /// </summary>
        public static Prepared Prepare(AdventureMap map, IReadOnlyList<Prepared>? earlier)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            AdventureMap whole = map.Whole;
            Prepared? same = null;
            if (earlier != null)
                foreach (Prepared p in earlier)
                    if (p != null && whole.SameContent(p.Whole))
                    {
                        same = p;
                        break;
                    }
            if (same != null && !ReferenceEquals(same.Whole, whole)) whole.Adopt(same.Whole);
            _ = whole.Bourg;
            _ = map.WindowFields(map.Roads).Count();
            return new Prepared(whole, same != null ? same.Relief : GroundRelief.For(whole));
        }
    }
}
