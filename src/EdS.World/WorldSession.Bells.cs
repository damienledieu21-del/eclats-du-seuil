using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Exploration;
using EdS.Data.Saves;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>Monture à appeler (V3.24.1) : le choix refusé, ou accepté.</summary>
    public enum MountChoice
    {
        None = 0,

        /// <summary>Monture inconnue.</summary>
        Unknown,

        /// <summary>Le personnage n'a pas cette monture.</summary>
        NotOwned,

        /// <summary>C'est déjà elle.</summary>
        Already,

        /// <summary>En plein combat.</summary>
        InCombat,
    }

    /// <summary>
    /// V3.24.1 (plan « Les Vallons, encore plus loin », idée 6 ; décision de Damien du 19 décembre 2026) : la chasse aux sept cloches des
    /// Sept Couronnes dans une session. Une cloche se trouve (visible dans son moment : la cloche du col sous la neige, l'hiver seulement),
    /// se sonne à la touche d'action (une fois comptée, puis resonnée à volonté), peut être muette tant qu'une énigme toute proche n'est pas
    /// résolue, ou gardée par une créature de sa zone tant que celle-ci est là, vivante, à moins de
    /// <see cref="ExplorationValidator.GuardianRadius"/> m. La septième sonnée réveille le Cerf d'Aube et ouvre la salle cachée des Sept
    /// Couronnes (un trésor du catalogue qui requiert toutes les cloches) ; ouvrir la salle donne le Cerf d'Aube, monture légendaire, même
    /// vitesse que le cheval (<see cref="SaveValidator.StagMount"/>). Chaque opération est un refus atomique ; les cloches sonnées sont des
    /// découvertes faites (sauvegarde v42, « bell.… »).
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>V3.24.1 : fait appris à la septième cloche sonnée (hauts faits, histoire).</summary>
        public const string BellsFact = "fact.v3241.sept_cloches";

        /// <summary>V3.24.1 : fait appris à l'ouverture de la salle cachée (le Cerf d'Aube est au personnage).</summary>
        public const string StagFact = "fact.v3241.cerf_d_aube";

        /// <summary>V3.24.1 : cloches de la zone de la partie (toutes, visibles ou non).</summary>
        public IReadOnlyList<Bell> BellsHere => HereOf(_exploration?.Bells).ToList();

        /// <summary>
        /// V3.24.1 : la cloche se voit maintenant : déjà sonnée, ou son moment (saison, moment du jour, temps) tient. Les découvertes qu'elle
        /// requiert ne la cachent pas : elle se voit, muette (<see cref="DiscoveryRefusal.Silent"/>).
        /// </summary>
        public bool BellShown(Bell b) =>
            b != null && b.Zone == Definition?.Id && (Discovered(b.Key)
                || Discoveries.Hold(b.Conditions, Zone.Time.Phase, Weather.Kind, SeasonIndex, Definition?.Sheltered ?? false, _character.Exploration, requires: false));

        /// <summary>V3.24.1 : cloches visibles de la zone de la partie (sonnées comprises).</summary>
        public IReadOnlyList<Bell> BellsShown => HereOf(_exploration?.Bells).Where(BellShown).ToList();

        /// <summary>V3.24.1 : cloches sonnées qui sont au catalogue.</summary>
        public int BellsRung => _exploration is ExplorationBook book ? book.Bells.Count(b => Discovered(b.Key)) : 0;

        /// <summary>V3.24.1 : toutes les cloches du catalogue ont sonné (au moins une au catalogue) : le Cerf d'Aube est descendu.</summary>
        public bool CrownsAwake => _exploration is ExplorationBook book && book.Bells.Count > 0 && book.Bells.All(b => Discovered(b.Key));

        /// <summary>V3.24.1 : la salle cachée est ouverte (le Cerf d'Aube est au personnage).</summary>
        public bool HallOpened => _exploration?.Crowns is CrownsHall c && Discovered(c.Hall.Key);

        /// <summary>V3.24.1 : cloche visible à portée du personnage vivant (sonnée ou non : elle se resonne), la plus proche, ou null.</summary>
        public Bell? BellInReach => Standing() is GroundVector p
            ? HereOf(_exploration?.Bells).Where(b => Within(p, b.Position, Discoveries.Reach) && BellShown(b))
                .OrderBy(b => Distance2(p, b.Position)).ThenBy(b => b.Id, StringComparer.Ordinal).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.24.1 : indice d'une cloche pas encore sonnée, visible, à moins de <see cref="Discoveries.ClueRadius"/> m (« Le vent porte un
        /// tintement… ») : la clé de son texte, ou null.
        /// </summary>
        public string? BellClueNearby => Standing() is GroundVector p
            ? HereOf(_exploration?.Bells).Where(b => b.Clue != null && !Discovered(b.Key) && Within(p, b.Position, Discoveries.ClueRadius) && BellShown(b))
                .OrderBy(b => Distance2(p, b.Position)).Select(b => b.Clue).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.24.1 : le gardien de la cloche (identifiant du combattant) s'il est là, vivant, à moins de
        /// <see cref="ExplorationValidator.GuardianRadius"/> m d'elle ; null sinon (sans gardien, vaincu, pas encore revenu, ailleurs).
        /// </summary>
        public string? GuardianOf(Bell b)
        {
            if (b?.Guardian is null) return null;
            foreach (string id in Zone.Engine.CombatantIds)
            {
                if (id == CombatantId || (PopulationOf(id)?.Creature ?? id) != b.Guardian) continue;
                CombatantView v = Zone.Engine.View(id);
                if (v.IsPresent && !v.IsDead && v.Position is GroundVector at && Within(at, b.Position, ExplorationValidator.GuardianRadius)) return id;
            }
            return null;
        }

        /// <summary>
        /// V3.24.1 : sonne la cloche <paramref name="id"/>, à portée. Déjà sonnée : elle sonne encore (<see cref="DiscoveryNoticeKind.BellRerung"/>,
        /// rien ne change). Sinon, dans l'ordre : hors de son moment (<see cref="DiscoveryRefusal.Hidden"/>), hors de portée, muette
        /// (<see cref="DiscoveryRefusal.Silent"/> : une découverte requise manque), gardée (<see cref="DiscoveryRefusal.GuardianNear"/>, avant
        /// « en combat » : le gardien est souvent celui qui attaque), en combat, puis
        /// ses récompenses en entier ou pas du tout (sac, bourse, registre) : elle compte. La dernière cloche sonnée réveille les Sept
        /// Couronnes (fait <see cref="BellsFact"/>, annonce <see cref="DiscoveryNoticeKind.CrownsAwakened"/> au tick suivant). Rien ne change
        /// sur un refus.
        /// </summary>
        public DiscoveryRefusal RingBell(string id, out DiscoveryNotice? notice)
        {
            notice = null;
            if (!(_exploration?.BellOf(id ?? string.Empty) is Bell b) || b.Zone != Definition?.Id) return DiscoveryRefusal.Unknown;
            if (!BellShown(b)) return DiscoveryRefusal.Hidden;
            if (!(Standing() is GroundVector p)) return DiscoveryRefusal.Unavailable;
            if (!Within(p, b.Position, Discoveries.Reach)) return DiscoveryRefusal.OutOfReach;
            if (Discovered(b.Key))
            {
                if (InCombat) return DiscoveryRefusal.InCombat;
                notice = new DiscoveryNotice(DiscoveryNoticeKind.BellRerung, b.Key);
                return DiscoveryRefusal.None;
            }
            if (!ConditionsHold(b.Conditions)) return DiscoveryRefusal.Silent;
            // Le gardien d'abord : c'est souvent lui qui engage le combat ; le dire vaut mieux que « en plein combat ».
            if (GuardianOf(b) != null) return DiscoveryRefusal.GuardianNear;
            if (InCombat) return DiscoveryRefusal.InCombat;
            DiscoveryRefusal granted = Grant(b, null, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.BellRung, b.Key, b.Text, b.Rewards.Items, b.Rewards.Money, xp);
            if (CrownsAwake && _exploration!.Crowns is CrownsHall crowns)
            {
                LearnBellFact(BellsFact);
                _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.CrownsAwakened, crowns.Hall.Key, crowns.Text));
            }
            return DiscoveryRefusal.None;
        }

        /// <summary>V3.24.1 : un fait des cloches, appris tout de suite (annoncé au tick suivant) ; sans histoire, gardé pour la sauvegarde.</summary>
        private void LearnBellFact(string fact)
        {
            if (Narrative != null) Narrative.LearnQueued(fact);
            else if (!_pendingFacts.Contains(fact)) _pendingFacts.Add(fact);
        }

        /// <summary>
        /// V3.24.1 : après l'ouverture d'un trésor : si c'est la salle cachée des Sept Couronnes, le Cerf d'Aube devient la monture appelée
        /// (le cheval reste au personnage : <see cref="ChooseMount"/>), le fait <see cref="StagFact"/> est appris et l'annonce
        /// <see cref="DiscoveryNoticeKind.StagTamed"/> part au tick suivant. Ne peut pas échouer (le trésor est déjà donné).
        /// </summary>
        private void AfterTreasureOpened(Treasure t)
        {
            if (!(_exploration?.Crowns is CrownsHall crowns) || crowns.Hall.Id != t.Id) return;
            _character = _character.WithMount(SaveValidator.StagMount);
            LearnBellFact(StagFact);
            _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.StagTamed, crowns.Hall.Key));
        }

        // --- Montures --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// V3.24.1 : le personnage a le cheval des Vallons : monture appelée, quête du cheval finie, ou fait du cheval déjà gardé
        /// (<see cref="PlayerCharacters.MountFact"/> : un cheval donné par la fin du chapitre 1 avant la quête du cheval, V2.28d (2b)).
        /// </summary>
        public bool OwnsHorse =>
            _character.Mount == PlayerCharacters.Horse
            || (Narrative?.IsDone(PlayerCharacters.HorseQuest) ?? (_character.Story.Quests.TryGetValue(PlayerCharacters.HorseQuest, out QuestProgress q) && q.IsDone))
            || (Narrative?.Knows(PlayerCharacters.MountFact) ?? _character.Story.Facts.Contains(PlayerCharacters.MountFact));

        /// <summary>V3.24.1 : le personnage a le Cerf d'Aube (salle cachée ouverte, ou Cerf déjà monture).</summary>
        public bool OwnsStag => _character.Mount == SaveValidator.StagMount || HallOpened;

        /// <summary>V3.24.1 : la monture appelée (<see cref="PlayerCharacters.Horse"/>, <see cref="SaveValidator.StagMount"/>), ou null.</summary>
        public string? MountId => _character.Mount;

        /// <summary>
        /// V3.24.1 : choisit la monture appelée, parmi celles du personnage (le cheval, le Cerf d'Aube), hors combat. Les deux vont au même
        /// pas (décision de Damien : le Cerf, même vitesse que le cheval) : rien ne change dans le combat en cours, seulement celle qui répond
        /// au sifflet. Refus atomique.
        /// </summary>
        public MountChoice ChooseMount(string mount)
        {
            bool owned = mount switch
            {
                PlayerCharacters.Horse => OwnsHorse,
                SaveValidator.StagMount => OwnsStag,
                _ => false,
            };
            if (mount != PlayerCharacters.Horse && mount != SaveValidator.StagMount) return MountChoice.Unknown;
            if (!owned) return MountChoice.NotOwned;
            if (_character.Mount == mount) return MountChoice.Already;
            if (InCombat) return MountChoice.InCombat;
            _character = _character.WithMount(mount);
            return MountChoice.None;
        }
    }
}
