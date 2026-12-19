using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Exploration;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>
    /// V3.19 : l'exploration récompensée dans une session : trésors cachés (fouille, indice), pierres gravées, cartes au trésor (creuser),
    /// énigmes du Seuil et chasses avec pistage, d'après le catalogue (<see cref="UseExploration"/>) et l'état du personnage
    /// (<see cref="SavedCharacter.Exploration"/>, sauvegarde v35). Chaque opération est un refus atomique : refusée, elle ne change rien
    /// (ni inventaire, ni bourse, ni expérience, ni état de l'énigme). L'avancée d'une énigme et les trésors trouvés par la fouille vivent dans
    /// la session (ils ne se gardent pas : une partie rechargée repart de l'état de départ de l'énigme, et on refouille).
    /// </summary>
    public sealed partial class WorldSession
    {
        private ExplorationBook? _exploration;
        private readonly HashSet<string> _revealed = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, PuzzleState> _puzzles = new Dictionary<string, PuzzleState>(StringComparer.Ordinal);
        private readonly List<DiscoveryNotice> _queuedDiscoveries = new List<DiscoveryNotice>();
        private static readonly IReadOnlyList<DiscoveryNotice> NoDiscoveryNotices = new DiscoveryNotice[0];

        /// <summary>V3.19 : le catalogue de l'exploration (null : aucune ; toutes les zones, chaque découverte vaut dans la sienne).</summary>
        public void UseExploration(ExplorationBook? book) => _exploration = book;

        public ExplorationBook? ExplorationBook => _exploration;

        /// <summary>V3.19 : l'exploration du personnage (découvertes faites, chasses en cours).</summary>
        public SavedExploration ExplorationState => _character.Exploration;

        /// <summary>V3.19 : annonces nées pendant le dernier tick (bête d'une chasse vaincue), publiées au tick suivant.</summary>
        public IReadOnlyList<DiscoveryNotice> DiscoveryNotices { get; private set; } = NoDiscoveryNotices;

        /// <summary>V3.19, à chaque tick : publie les annonces gardées depuis le tick précédent.</summary>
        private void StepDiscoveries()
        {
            if (_queuedDiscoveries.Count == 0) { DiscoveryNotices = NoDiscoveryNotices; return; }
            DiscoveryNotices = _queuedDiscoveries.ToArray();
            _queuedDiscoveries.Clear();
        }

        /// <summary>V3.19 : découvertes faites qui sont au catalogue (le rang d'explorateur les compte).</summary>
        public int DiscoveriesDone => _exploration is ExplorationBook book ? Discoveries.DoneIn(book, _character.Exploration) : 0;

        /// <summary>V3.19 : découvertes faites d'un genre, au catalogue (grandeurs des hauts faits du V3.17).</summary>
        public int ExplorationCount(DiscoveryKind kind)
        {
            if (!(_exploration is ExplorationBook book)) return 0;
            int n = 0;
            foreach (string k in _character.Exploration.Done)
                if (book.Of(k) is Discovery d && d.Kind == kind) n++;
            return n;
        }

        /// <summary>V3.19 : rang d'explorateur atteint, ou null sans catalogue.</summary>
        public ExplorerRank? ExplorerRank => _exploration?.RankAt(DiscoveriesDone);

        /// <summary>La découverte de clé <paramref name="key"/> est faite.</summary>
        public bool Discovered(string key) => _character.Exploration.Has(key);

        /// <summary>
        /// V3.19 : <paramref name="item"/> est une carte au trésor dont ce personnage a déjà déterré le trésor : les marchands ne la proposent
        /// plus (ni en offre, ni en vitrine), elle ne s'achète donc plus (relecture indépendante de la PR #366).
        /// </summary>
        internal bool MapDug(string item) =>
            _character.Exploration.Done.Count > 0 && _exploration?.MapOfItem(item) is TreasureMap map && Discovered(map.Key);

        private IEnumerable<T> HereOf<T>(IEnumerable<T>? list) where T : Discovery =>
            list is null || !(Definition is ZoneDefinition zone) ? Enumerable.Empty<T>() : list.Where(d => d.Zone == zone.Id);

        /// <summary>Les conditions de moment, de temps, de saison et de découvertes requises tiennent maintenant.</summary>
        public bool ConditionsHold(DiscoveryConditions c) =>
            Discoveries.Hold(c, Zone.Time.Phase, Weather.Kind, SeasonIndex, Definition?.Sheltered ?? false, _character.Exploration);

        /// <summary>Place du personnage vivant et présent, ou null.</summary>
        private GroundVector? Standing()
        {
            if (_defeated) return null;
            CombatantView me = Zone.Engine.View(CombatantId);
            return !me.IsPresent || me.IsDead ? null : me.Position;
        }

        private static long Distance2(GroundVector a, GroundVector b)
        {
            long dx = checked(a.X.Raw - b.X.Raw), dz = checked(a.Z.Raw - b.Z.Raw);
            return checked(dx * dx + dz * dz);
        }

        private static bool Within(GroundVector a, GroundVector b, Fixed meters) => Distance2(a, b) <= checked(meters.Raw * meters.Raw);

        private static bool Within(GroundVector a, GroundVector b, int meters) => Within(a, b, Fixed.FromInt(meters));

        /// <summary>
        /// Donne les récompenses de <paramref name="d"/> et la marque faite, en entier ou pas du tout (l'objet <paramref name="consume"/>, une
        /// carte, est retiré du sac d'abord : sa place peut servir). Rien ne change si un refus est rendu.
        /// </summary>
        private DiscoveryRefusal Grant(Discovery d, string? consume, out long xpGained)
        {
            xpGained = 0;
            if (_character.Exploration.Has(d.Key)) return DiscoveryRefusal.AlreadyDone;
            if (!_character.Exploration.RoomFor(d.Key)) return DiscoveryRefusal.RegistryFull;   // revue Codex de la PR #366 : avant toute mutation
            Inventory trial = Inventory.Clone();
            if (consume != null && (trial.Available(consume) < 1 || trial.Remove(consume, 1) != InventoryRefusal.None)) return DiscoveryRefusal.NoMap;
            foreach ((string item, int count) in d.Rewards.Items)
                if (trial.Add(item, count) != InventoryRefusal.None) return DiscoveryRefusal.BagFull;
            long money = checked(_character.Money + d.Rewards.Money);
            if (!Coins.IsValid(money)) return DiscoveryRefusal.PurseFull;
            // Tout est vérifié : rien ne peut plus échouer.
            ExplorerRank? before = ExplorerRank;
            Inventory.CopyFrom(trial);
            long xp = Math.Min(SaveValidator.MaxXp, checked(_character.Xp + d.Rewards.Xp));
            xpGained = xp - _character.Xp;
            _character = _character.WithMoney(money).WithXp(xp).WithExploration(_character.Exploration.WithDone(d.Key));
            if (ExplorerRank is ExplorerRank after && after != before) _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.RankReached, after.Name, after.Name));
            _collectionsDirty = true;   // V3.19 : les hauts faits de l'exploration (V3.17) sont revus au tick suivant
            return DiscoveryRefusal.None;
        }

        private DiscoveryRefusal Ready(GroundVector? at, GroundVector target, int reach)
        {
            if (!(at is GroundVector p)) return DiscoveryRefusal.Unavailable;
            if (!Within(p, target, reach)) return DiscoveryRefusal.OutOfReach;
            if (InCombat) return DiscoveryRefusal.InCombat;
            return DiscoveryRefusal.None;
        }

        // --- Trésors cachés --------------------------------------------------------------------------------------------------

        /// <summary>V3.19 : le trésor est visible maintenant (ouvert, ou ses conditions tiennent et, s'il est caché par la fouille, fouillé).</summary>
        public bool TreasureShown(Treasure t) =>
            t != null && t.Zone == Definition?.Id && (Discovered(t.Key) || ConditionsHold(t.Conditions) && (!t.Conditions.Search || _revealed.Contains(t.Id)));

        /// <summary>V3.19 : trésors visibles de la zone de la partie (ouverts compris : on voit le coffre vide).</summary>
        public IReadOnlyList<Treasure> TreasuresShown => HereOf(_exploration?.Treasures).Where(TreasureShown).ToList();

        /// <summary>
        /// V3.19 : trésor à ouvrir à portée du personnage vivant (visible, pas encore ouvert), le plus proche, ou null. Un trésor déjà ouvert
        /// reste dessiné (<see cref="TreasuresShown"/>) mais ne prend plus la touche d'action (une récolte, une porte tout près restent à portée).
        /// </summary>
        public Treasure? TreasureInReach => Standing() is GroundVector p
            ? HereOf(_exploration?.Treasures).Where(t => Within(p, t.Position, Discoveries.Reach) && !Discovered(t.Key) && TreasureShown(t))
                .OrderBy(t => Distance2(p, t.Position)).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.19 : indice d'un trésor caché tout près (à moins de <see cref="Discoveries.ClueRadius"/> m), pas encore trouvé, ses conditions
        /// remplies (« Un merle picore toujours au pied du même rocher… ») : la clé de son texte, ou null.
        /// </summary>
        public string? ClueNearby => Standing() is GroundVector p
            ? HereOf(_exploration?.Treasures).Where(t => t.Clue != null && !Discovered(t.Key) && !(t.Conditions.Search && _revealed.Contains(t.Id))
                && Within(p, t.Position, Discoveries.ClueRadius) && ConditionsHold(t.Conditions))
                .OrderBy(t => Distance2(p, t.Position)).Select(t => t.Clue).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.19 : fouille les environs : les trésors cachés par la fouille à moins de <see cref="Discoveries.SearchRadius"/> m, leurs
        /// conditions remplies, deviennent visibles (pour la session). Rend ceux qui viennent d'être trouvés (aucun : rien ici).
        /// </summary>
        public IReadOnlyList<Treasure> Search()
        {
            if (!(Standing() is GroundVector p) || InCombat) return Array.Empty<Treasure>();
            var found = HereOf(_exploration?.Treasures).Where(t => t.Conditions.Search && !Discovered(t.Key) && !_revealed.Contains(t.Id)
                && Within(p, t.Position, Discoveries.SearchRadius) && ConditionsHold(t.Conditions)).OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
            foreach (Treasure t in found) _revealed.Add(t.Id);
            return found;
        }

        /// <summary>V3.19 : ouvre le trésor <paramref name="id"/> à portée : texte, objets, or et expérience, une seule fois par personnage.</summary>
        public DiscoveryRefusal OpenTreasure(string id, out DiscoveryNotice? notice)
        {
            notice = null;
            if (!(_exploration?.TreasureOf(id ?? string.Empty) is Treasure t) || t.Zone != Definition?.Id) return DiscoveryRefusal.Unknown;
            if (Discovered(t.Key)) return DiscoveryRefusal.AlreadyDone;
            if (!TreasureShown(t)) return DiscoveryRefusal.Hidden;
            DiscoveryRefusal ready = Ready(Standing(), t.Position, Discoveries.Reach);
            if (ready != DiscoveryRefusal.None) return ready;
            DiscoveryRefusal granted = Grant(t, null, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            _revealed.Remove(t.Id);
            notice = new DiscoveryNotice(DiscoveryNoticeKind.TreasureOpened, t.Key, t.Text, t.Rewards.Items, t.Rewards.Money, xp);
            AfterTreasureOpened(t);   // V3.24.1 : la salle cachée des Sept Couronnes donne le Cerf d'Aube
            return DiscoveryRefusal.None;
        }

        // --- Pierres gravées -------------------------------------------------------------------------------------------------

        /// <summary>V3.19 : pierres gravées de la zone de la partie (toujours visibles ; lisibles sous leurs conditions).</summary>
        public IReadOnlyList<EngravedStone> StonesHere => HereOf(_exploration?.Stones).ToList();

        public bool StoneLegible(EngravedStone s) => s != null && ConditionsHold(s.Conditions);

        /// <summary>V3.19 : pierre gravée à portée du personnage vivant, la plus proche, ou null.</summary>
        public EngravedStone? StoneInReach => Standing() is GroundVector p
            ? HereOf(_exploration?.Stones).Where(s => Within(p, s.Position, Discoveries.Reach))
                .OrderBy(s => Distance2(p, s.Position)).ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.19 : lit la pierre <paramref name="id"/> à portée : son texte ; la première lecture compte la découverte et donne ses récompenses
        /// (en entier ou pas du tout) ; une pierre déjà lue se relit. Illisible hors de ses conditions (<see cref="DiscoveryRefusal.Hidden"/>).
        /// </summary>
        public DiscoveryRefusal ReadStone(string id, out DiscoveryNotice? notice)
        {
            notice = null;
            if (!(_exploration?.StoneOf(id ?? string.Empty) is EngravedStone s) || s.Zone != Definition?.Id) return DiscoveryRefusal.Unknown;
            DiscoveryRefusal ready = Ready(Standing(), s.Position, Discoveries.Reach);
            if (ready != DiscoveryRefusal.None) return ready;
            if (Discovered(s.Key))
            {
                notice = new DiscoveryNotice(DiscoveryNoticeKind.StoneReread, s.Key, s.Text);
                return DiscoveryRefusal.None;
            }
            if (!StoneLegible(s)) return DiscoveryRefusal.Hidden;
            DiscoveryRefusal granted = Grant(s, null, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.StoneRead, s.Key, s.Text, s.Rewards.Items, s.Rewards.Money, xp);
            return DiscoveryRefusal.None;
        }

        // --- Cartes au trésor ------------------------------------------------------------------------------------------------

        /// <summary>V3.19 : cartes au trésor dans le sac, pas encore déterrées (toutes zones), dans l'ordre du catalogue.</summary>
        public IReadOnlyList<TreasureMap> MapsHeld =>
            _exploration is ExplorationBook book ? book.Maps.Where(m => !Discovered(m.Key) && Inventory.Count(m.Item) > 0).ToList() : (IReadOnlyList<TreasureMap>)Array.Empty<TreasureMap>();

        /// <summary>V3.19 : une carte du sac désigne un trésor de cette zone (creuser y a un sens).</summary>
        public bool MapHeldHere => MapsHeld.Any(m => m.Zone == Definition?.Id);

        /// <summary>
        /// V3.19 : creuse ici, une carte au trésor de cette zone dans le sac : à moins de son rayon (et sous ses conditions), le trésor sort
        /// de terre (la carte est rendue au passé : retirée du sac), une seule fois ; sinon <see cref="DiscoveryRefusal.WrongPlace"/> et un
        /// indice de distance (<paramref name="hint"/>) vers la cachette la plus proche. Rien ne change sur un refus.
        /// </summary>
        public DiscoveryRefusal Dig(out TreasureMap? map, out DigHint hint, out DiscoveryNotice? notice)
        {
            map = null;
            notice = null;
            hint = DigHint.Far;
            if (!(Standing() is GroundVector p)) return DiscoveryRefusal.Unavailable;
            var held = MapsHeld.Where(m => m.Zone == Definition?.Id).ToList();
            if (held.Count == 0) return DiscoveryRefusal.NoMap;
            if (InCombat) return DiscoveryRefusal.InCombat;
            TreasureMap best = held.OrderBy(m => Distance2(p, m.Position)).ThenBy(m => m.Id, StringComparer.Ordinal).First();
            map = best;
            if (!Within(p, best.Position, best.Radius))
            {
                hint = Within(p, best.Position, checked(best.Radius * 3)) ? DigHint.VeryNear : Within(p, best.Position, Discoveries.NearMeters) ? DigHint.Near : DigHint.Far;
                return DiscoveryRefusal.WrongPlace;
            }
            hint = DigHint.VeryNear;
            if (!ConditionsHold(best.Conditions)) return DiscoveryRefusal.Hidden;
            DiscoveryRefusal granted = Grant(best, best.Item, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.MapDug, best.Key, best.Text, best.Rewards.Items, best.Rewards.Money, xp);
            return DiscoveryRefusal.None;
        }

        // --- Énigmes du Seuil ------------------------------------------------------------------------------------------------

        /// <summary>V3.19 : énigmes de la zone de la partie là maintenant (pas résolues, leurs conditions remplies) ; résolues comprises si <paramref name="solved"/>.</summary>
        public IReadOnlyList<Puzzle> PuzzlesHere(bool solved = false) =>
            HereOf(_exploration?.Puzzles).Where(z => Discovered(z.Key) ? solved : ConditionsHold(z.Conditions)).ToList();

        /// <summary>V3.19 : état de l'énigme <paramref name="id"/> dans la session (l'état de départ si on n'y a pas touché).</summary>
        public PuzzleState? PuzzleStateOf(string id) =>
            _exploration?.PuzzleOf(id ?? string.Empty) is Puzzle z ? _puzzles.TryGetValue(z.Id, out PuzzleState s) ? s : PuzzleRules.Initial(z) : null;

        /// <summary>V3.19 : élément d'une énigme non résolue à portée du personnage vivant, le plus proche, ou null.</summary>
        public (Puzzle Puzzle, PuzzleElement Element)? PuzzleElementInReach
        {
            get
            {
                if (!(Standing() is GroundVector p)) return null;
                (Puzzle, PuzzleElement)? best = null;
                long bestD = long.MaxValue;
                foreach (Puzzle z in PuzzlesHere())
                    foreach (PuzzleElement e in z.Elements)
                    {
                        long d = Distance2(p, e.Position);
                        if (Within(p, e.Position, Discoveries.Reach) && d < bestD) { best = (z, e); bestD = d; }
                    }
                return best;
            }
        }

        /// <summary>
        /// V3.19 : joue l'élément <paramref name="element"/> de l'énigme <paramref name="id"/>, à portée. Le coup qui résout donne les
        /// récompenses (en entier ou pas du tout : sinon il est refusé, l'énigme reste où elle était) et marque l'énigme faite.
        /// </summary>
        public DiscoveryRefusal UsePuzzle(string id, string element, out PuzzleMove move, out DiscoveryNotice? notice)
        {
            move = PuzzleMove.Refused;
            notice = null;
            if (!(_exploration?.PuzzleOf(id ?? string.Empty) is Puzzle z) || z.Zone != Definition?.Id || !(z.ElementOf(element ?? string.Empty) is PuzzleElement e))
                return DiscoveryRefusal.Unknown;
            if (Discovered(z.Key)) return DiscoveryRefusal.AlreadyDone;
            if (!ConditionsHold(z.Conditions)) return DiscoveryRefusal.Hidden;
            DiscoveryRefusal ready = Ready(Standing(), e.Position, Discoveries.Reach);
            if (ready != DiscoveryRefusal.None) return ready;
            PuzzleState state = PuzzleStateOf(z.Id)!;
            PuzzleMove played = PuzzleRules.Apply(z, state, e.Index, out PuzzleState next);
            if (played == PuzzleMove.Refused) return DiscoveryRefusal.AlreadyDone;
            if (played == PuzzleMove.Solved)
            {
                DiscoveryRefusal granted = Grant(z, null, out long xp);
                if (granted != DiscoveryRefusal.None) return granted;   // l'énigme reste où elle était
                _puzzles.Remove(z.Id);
                move = played;
                notice = new DiscoveryNotice(DiscoveryNoticeKind.PuzzleSolved, z.Key, z.SolvedText, z.Rewards.Items, z.Rewards.Money, xp, played);
                return DiscoveryRefusal.None;
            }
            _puzzles[z.Id] = next;
            move = played;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.PuzzleMoved, z.Key, null, null, 0, 0, played);
            return DiscoveryRefusal.None;
        }

        /// <summary>V3.19 : remet l'énigme <paramref name="id"/> à son état de départ (faux : inconnue ici, ou déjà résolue).</summary>
        public bool ResetPuzzle(string id)
        {
            if (!(_exploration?.PuzzleOf(id ?? string.Empty) is Puzzle z) || z.Zone != Definition?.Id || Discovered(z.Key)) return false;
            _puzzles.Remove(z.Id);
            return true;
        }

        // --- Chasses avec pistage --------------------------------------------------------------------------------------------

        /// <summary>
        /// V3.19 : étape de la chasse <paramref name="hunt"/> (0 : pas commencée ; -1 : finie). L'étape sauvegardée est ramenée dans les bornes
        /// du catalogue (<see cref="Hunt.Bounded"/>) : une sauvegarde d'un autre catalogue ne fouille jamais une tanière sans sa bête.
        /// </summary>
        public int HuntStage(Hunt hunt) => Discovered(hunt.Key) ? -1 : hunt.Bounded(_character.Exploration.StageOf(hunt.Id));

        /// <summary>V3.19 : place à examiner ensuite (trace suivante, ou tanière), ou null (finie).</summary>
        public static HuntStep? NextHuntStep(Hunt hunt, int stage) =>
            stage < 0 ? null : stage < hunt.Traces ? hunt.Steps[stage] : hunt.Den;

        /// <summary>V3.19 : la trace suivante de la chasse se lit maintenant (ses conditions tiennent ; la tanière se trouve toujours).</summary>
        private bool TraceReadable(Hunt h, int stage) => stage >= h.Traces || ConditionsHold(h.Conditions);

        /// <summary>
        /// V3.19 : traces visibles de la zone de la partie : pour chaque chasse pas finie, la trace suivante (ou la tanière) si elle se lit et
        /// que le personnage est à moins de <see cref="Discoveries.TraceSight"/> m (une piste pas commencée se montre seulement tout près).
        /// </summary>
        public IReadOnlyList<(Hunt Hunt, int Stage, HuntStep Step)> TracesInSight
        {
            get
            {
                if (!(Standing() is GroundVector p)) return Array.Empty<(Hunt, int, HuntStep)>();
                var list = new List<(Hunt, int, HuntStep)>();
                foreach (Hunt h in HereOf(_exploration?.Hunts))
                {
                    int stage = HuntStage(h);
                    if (!(NextHuntStep(h, stage) is HuntStep step) || !TraceReadable(h, stage) || !Within(p, step.Position, Discoveries.TraceSight)) continue;
                    list.Add((h, stage, step));
                }
                return list;
            }
        }

        /// <summary>V3.19 : trace (ou tanière) à examiner à portée, la plus proche, ou null.</summary>
        public (Hunt Hunt, int Stage, HuntStep Step)? TraceInReach
        {
            get
            {
                if (!(Standing() is GroundVector p)) return null;
                (Hunt, int, HuntStep)? best = null;
                long bestD = long.MaxValue;
                foreach ((Hunt h, int stage, HuntStep step) in TracesInSight)
                {
                    long d = Distance2(p, step.Position);
                    if (Within(p, step.Position, Discoveries.Reach) && d < bestD) { best = (h, stage, step); bestD = d; }
                }
                return best;
            }
        }

        /// <summary>
        /// V3.19 : examine la trace suivante de la chasse <paramref name="id"/> (ou sa tanière), à portée. Une trace fait avancer la piste ;
        /// la tanière trouvée, la bête doit être vaincue (<see cref="DiscoveryRefusal.BeastAlive"/> d'ici là), puis la tanière se fouille :
        /// récompenses en entier ou pas du tout, chasse faite. Sans bête, la tanière se fouille tout de suite.
        /// </summary>
        public DiscoveryRefusal ExamineTrace(string id, out DiscoveryNotice? notice)
        {
            notice = null;
            if (!(_exploration?.HuntOf(id ?? string.Empty) is Hunt h) || h.Zone != Definition?.Id) return DiscoveryRefusal.Unknown;
            int stage = HuntStage(h);
            if (stage < 0) return DiscoveryRefusal.AlreadyDone;
            HuntStep step = NextHuntStep(h, stage)!;
            if (!TraceReadable(h, stage)) return DiscoveryRefusal.Hidden;
            DiscoveryRefusal ready = Ready(Standing(), step.Position, Discoveries.Reach);
            if (ready != DiscoveryRefusal.None) return ready;
            // Revue Codex de la PR #366 : une première trace ajoute une chasse en cours ; registre plein (clés d'un autre catalogue gardées
            // telles quelles), refusé avant toute mutation plutôt qu'une exception. Une chasse déjà en cours change d'étape sans place de plus.
            if (!_character.Exploration.RoomForHunt(h.Id)) return DiscoveryRefusal.RegistryFull;
            if (stage < h.Traces)
            {
                _character = _character.WithExploration(_character.Exploration.WithStage(h.Id, stage + 1));
                notice = new DiscoveryNotice(DiscoveryNoticeKind.TraceFound, h.Key, step.Text);
                return DiscoveryRefusal.None;
            }
            if (stage == h.DenFound) return DiscoveryRefusal.BeastAlive;
            if (stage == h.Traces && h.Beast != null)
            {
                _character = _character.WithExploration(_character.Exploration.WithStage(h.Id, h.DenFound));
                notice = new DiscoveryNotice(DiscoveryNoticeKind.DenFound, h.Key, step.Text);
                return DiscoveryRefusal.None;
            }
            DiscoveryRefusal granted = Grant(h, null, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.HuntDone, h.Key, h.Beast is null ? step.Text : null, h.Rewards.Items, h.Rewards.Money, xp);
            return DiscoveryRefusal.None;
        }

        /// <summary>
        /// V3.19 : une créature vaincue par le personnage (après les règles de <c>Reward</c> : il était là et l'a frappée). La bête d'une
        /// chasse dont la tanière est trouvée est alors vaincue : sa tanière se fouille (annoncé au tick suivant).
        /// </summary>
        internal void HuntDefeated(string creature)
        {
            if (_character.Exploration.Hunts.Count == 0) return;
            foreach (Hunt h in HereOf(_exploration?.Hunts))
                if (h.Beast == creature && HuntStage(h) == h.DenFound && _character.Exploration.RoomForHunt(h.Id))
                {
                    _character = _character.WithExploration(_character.Exploration.WithStage(h.Id, h.BeastSlain));
                    _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.BeastSlain, h.Key));
                }
        }

        /// <summary>
        /// V3.19 : une chasse dont la tanière est trouvée réclame sa bête : elle vient à coup sûr, comme pour une quête qui la demande (une bête
        /// de la nuit, comme le loup blanc, ne se fait plus attendre des nuits entières).
        /// </summary>
        private bool HuntWants(string creature)
        {
            // Appelé pour chaque population à chaque tick : rien à faire sans chasse en cours, et sans allocation.
            if (_character.Exploration.Hunts.Count == 0 || !(_exploration is ExplorationBook book) || !(Definition is ZoneDefinition zone)) return false;
            IReadOnlyList<Hunt> hunts = book.Hunts;
            for (int i = 0; i < hunts.Count; i++)
            {
                Hunt h = hunts[i];
                if (h.Beast == creature && h.Zone == zone.Id && h.Bounded(_character.Exploration.StageOf(h.Id)) == h.DenFound && !Discovered(h.Key)) return true;
            }
            return false;
        }
    }
}
