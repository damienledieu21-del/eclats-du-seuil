using EdS.Domain.Numerics;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>
    /// V3.16 (décision de Damien du 11 décembre 2026 : « les points de vie remontent lentement hors combat ») : le monde compte le temps
    /// sans combat du personnage et veut le repos (<see cref="RestWanted"/>) quand ce temps atteint <c>combat.rest.delayMs</c> des règles
    /// (6 s livrées, provisoire) ; le pont l'envoie au moteur (commande <c>rest</c>), qui rend alors <c>combat.rest.healthPerMille</c> pour
    /// mille des PV maximaux à chaque seconde pleine (2 %, provisoire), jusqu'à <c>restEnd</c>.
    /// <para>Combat, pour le repos : un coup donné ou reçu (dégâts, coup porté, coup absorbé, bloqué ou paré, garde brisée), ou un ennemi
    /// engagé (à moins de <see cref="CombatRange"/> de lui, ou qui le vise à sa laisse : la règle de <see cref="InCombat"/> sans les ennemis
    /// calmes, qui ne l'empêchent pas). Mort ou absent : pas de repos. Pendant l'étape « boire » du réveil, pas de repos non plus : le joueur
    /// doit pouvoir boire sa potion (le moteur refuse une potion à PV pleins). Rien n'est sauvegardé : une session nouvelle (porte, halte,
    /// voyage, reprise) recommence à compter.</para>
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Tick du monde (<see cref="SectorsTick"/>) à partir duquel le personnage est hors combat ; null avant le premier tick de la session.</summary>
        private long? _restQuietSince;

        // Dernier relevé des compteurs de combat du personnage (somme), et la session et l'identité relevées : un passage de secteur ou une
        // session renouvelée repart d'un combattant nouveau, compteurs à zéro, sans que ce soit un coup.
        private long _restSeenSum;
        private Zone? _restSeenZone;
        private string? _restSeenId;

        /// <summary>
        /// V3.16 : le personnage doit se reposer avant le prochain tick : vivant, présent, blessé, hors combat depuis au moins
        /// <c>combat.rest.delayMs</c>, et pas à l'étape « boire » du réveil. Lu par le pont avant chaque tick simulé.
        /// </summary>
        public bool RestWanted
        {
            get
            {
                if (_defeated || !(_restQuietSince is long since)) return false;
                if (HealingForbidden) return false;   // V3.24.4 : « Sans soins » (course héroïque) : pas de repos hors combat, partout tant qu'elle dure
                if (Narrative != null && Narrative.WantsPractice("drink")) return false;
                CombatantView me = Zone.Engine.View(CombatantId);
                if (!me.IsPresent || me.IsDead || !(me.Health is long health) || !(me.MaxHealth is long max) || health >= max) return false;
                return checked(SectorsTick - since) >= RestDelayTicks;
            }
        }

        /// <summary>V3.16 : ticks de <c>combat.rest.delayMs</c> (règles de la session).</summary>
        public long RestDelayTicks => Zone.Setup.Combat.RestDelayMs / Zone.Engine.TickMilliseconds;

        /// <summary>
        /// V3.16 : ticks passés hors combat depuis le dernier coup ou le dernier ennemi engagé (0 en combat, avant le premier tick ou mort) ;
        /// affichage (indicateur de repos) et tests.
        /// </summary>
        public long QuietTicks => _restQuietSince is long since && !_defeated ? System.Math.Max(0, checked(SectorsTick - since)) : 0;

        /// <summary>
        /// V3.16 : relevé fait à la fin de chaque tick (<see cref="Step"/>) : un coup donné ou reçu, un ennemi engagé, la mort ou l'absence
        /// remettent le compte à zéro (le premier tick hors combat est le suivant).
        /// </summary>
        private void TrackRest(CombatantView me)
        {
            long next = SectorsTick;
            CombatantCounters c = me.Counters;
            long sum = checked(c.DamageTaken + c.DamageDealt + c.DamageAbsorbed + c.Hits + c.Blocks + c.PerfectParries + c.FailedParries + c.GuardBreaks);
            bool same = ReferenceEquals(_restSeenZone, Zone) && _restSeenId == CombatantId;
            bool fighting = (same && sum != _restSeenSum) || !me.IsPresent || me.IsDead || Threat(Fixed.Zero, CombatRange, calmCounts: false) != null;
            _restSeenSum = sum;
            _restSeenZone = Zone;
            _restSeenId = CombatantId;
            if (fighting || _restQuietSince is null) _restQuietSince = next;
        }
    }
}
