using System.Collections.Generic;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot 10.3 : ce que l'affichage (Unity) attend d'un combat en cours, qu'il soit joué seul (<see cref="RealtimeCombat"/>, le moteur
    /// tourne sur place) ou en réseau (client du lot 10, le moteur rejoue les commandes du serveur). Le même écran sert aux deux.
    /// </summary>
    public interface ICombatClient
    {
        /// <summary>Personnage du joueur.</summary>
        string PlayerId { get; }

        /// <summary>Cible des compétences à cible ennemie unique ; null s'il n'y a plus d'ennemi vivant.</summary>
        string? TargetId { get; }

        bool IsFinished { get; }

        /// <summary>Résultat du combat une fois terminé ; null avant (ou si le combat a été arrêté avant sa fin).</summary>
        CombatResult? Result { get; }

        /// <summary>Prochain tick à simuler (affiché).</summary>
        long Tick { get; }

        double TickSeconds { get; }

        long DurationMs { get; }

        /// <summary>Fraction (0 à 1) du tick en cours déjà écoulée, pour interpoler l'affichage.</summary>
        double TickProgress { get; }

        bool GuardHeld { get; }

        void SetGuard(bool held);

        void Parry();

        /// <summary>
        /// Esquive au prochain tick (décision de Damien du 14 novembre 2026) : bond dans la direction de marche voulue, ou vers l'arrière au
        /// repos ; sans effet hors combat positionné.
        /// </summary>
        void Dodge();

        /// <summary>Compétence d'un emplacement (0 à 7 : actives, <see cref="RealtimeCombat.UltimateSlot"/> : ultime) au prochain tick.</summary>
        bool UseSlot(int slot);

        void NextTarget();

        void SelectTarget(string id);

        /// <summary>Avance du temps réel écoulé ; rend le nombre de ticks simulés.</summary>
        int Advance(double seconds);

        /// <summary>Retours apparus depuis le dernier appel.</summary>
        IReadOnlyList<CombatFeedback> DrainFeedback();

        /// <summary>
        /// V3.27.0 : coups portés depuis le dernier appel, versés dans <paramref name="into"/> (vidée d'abord) : qui a frappé qui, d'où, et avec
        /// quel effet. Affichage seulement.
        /// </summary>
        void DrainImpacts(List<Impact> into);

        PlayerState Player();

        IReadOnlyList<OtherState> Others();

        /// <summary>Sous-lot 11.6 : aire et décor d'un combat positionné ; null sans espace (positions purement visuelles).</summary>
        CombatSpace? Space { get; }

        /// <summary>
        /// Sous-lot 11.6 : direction de marche voulue, dans le repère du sol (x vers l'est, z vers le nord) ; sous la zone morte de
        /// <see cref="MoveInput"/>, arrêt. Sans espace, sans effet. Le déplacement est simulé par le moteur (commandes <c>move</c> et
        /// <c>stop</c>, envoyées seulement quand le cap change).
        /// </summary>
        /// <remarks>Sous-lot 11.9 : <paramref name="backward"/>, à reculons (le personnage garde son orientation ; vue 2, touche arrière).</remarks>
        void SetMove(double x, double z, bool backward = false);

        /// <summary>Sous-lot 11.6 : attaques annoncées en cours (formes au sol, impact à venir), pour l'affichage.</summary>
        IReadOnlyList<AnnouncedAttack> Announced();

        /// <summary>
        /// Sous-lot 11.7 : place du joueur à afficher (en mètres) quand elle est prédite (réseau, <see cref="MovementPrediction"/>) ; null :
        /// la place du moteur, glissée entre deux ticks (combat joué seul, ou sans espace).
        /// </summary>
        (double X, double Z)? PredictedPosition();
    }
}
