using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Collections;
using EdS.Data.Homes;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Stats;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>V3.17 : motif d'un refus des collections (rien n'a changé).</summary>
    public enum CollectionRefusal
    {
        None = 0,

        /// <summary>Pas de catalogue des collections en jeu.</summary>
        NoCatalog = 1,

        /// <summary>L'objet n'est pas un livre à lire.</summary>
        NotBook = 2,

        /// <summary>Aucun exemplaire du livre dans l'inventaire.</summary>
        NothingThere = 3,

        /// <summary>Livre déjà dans la bibliothèque (on le relit depuis la bibliothèque).</summary>
        AlreadyRead = 4,

        /// <summary>Personnage absent ou tombé.</summary>
        Unavailable = 5,

        /// <summary>En plein combat : on lit au calme.</summary>
        InCombat = 6,

        /// <summary>Titre inconnu ou pas encore gagné.</summary>
        TitleNotWon = 7,
    }

    /// <summary>V3.17 : sorte d'annonce des collections (pour les notifications de l'interface).</summary>
    public enum CollectionEventKind
    {
        /// <summary>Première victoire sur une espèce : sa fiche s'ouvre au bestiaire (<see cref="CollectionEvent.Id"/> : l'espèce).</summary>
        SpeciesDiscovered = 0,

        /// <summary>Palier du bestiaire atteint (<see cref="CollectionEvent.Value"/> : 1 points faibles, 2 butin, 3 maîtrise).</summary>
        SpeciesTier = 1,

        /// <summary>Haut fait obtenu (<see cref="CollectionEvent.Value"/> : ses points).</summary>
        ExploitUnlocked = 2,

        /// <summary>Palier de points atteint (<see cref="CollectionEvent.Value"/> : ses points).</summary>
        PointTier = 3,

        /// <summary>Trophée remis (<see cref="CollectionEvent.Extra"/> : la pièce à exposer, ou null si c'est l'objet déjà possédé).</summary>
        TrophyGiven = 4,

        /// <summary>Trophée gagné mais sa pièce attend une place dans l'inventaire (annoncé une fois par session).</summary>
        TrophyWaiting = 5,

        /// <summary>Livre lu et rangé dans la bibliothèque.</summary>
        BookRead = 6,

        /// <summary>Titre gagné (<see cref="CollectionEvent.Id"/> : le titre).</summary>
        TitleEarned = 7,

        /// <summary>Apparence débloquée (<see cref="CollectionEvent.Id"/> : l'apparence).</summary>
        LookEarned = 8,

        /// <summary>
        /// V3.24.9 : un haut fait est gagné mais son meuble attend une place dans l'inventaire (<see cref="CollectionEvent.Id"/> : le haut fait ;
        /// annoncé une fois par session). Le haut fait n'est inscrit qu'avec son meuble : rien n'est perdu ni donné en double.
        /// </summary>
        ExploitPieceWaiting = 9,
    }

    /// <summary>V3.17 : une annonce des collections.</summary>
    public sealed class CollectionEvent
    {
        public CollectionEventKind Kind { get; }
        public string Id { get; }
        public long Value { get; }
        public string? Extra { get; }

        internal CollectionEvent(CollectionEventKind kind, string id, long value = 0, string? extra = null)
        {
            Kind = kind;
            Id = id;
            Value = value;
            Extra = extra;
        }

        public override string ToString() => $"{Kind} {Id} {Value}{(Extra != null ? " " + Extra : "")}";
    }

    /// <summary>
    /// V3.17 (chantier « Collections » des Vallons, sauvegarde v34) : le catalogue des collections en jeu et ce que le personnage a rassemblé
    /// (<see cref="SavedCharacter.Collections"/>).
    /// <list type="bullet">
    /// <item><b>Bestiaire</b> : chaque créature vaincue par le personnage (mêmes règles que l'expérience : présent, vivant, et l'ayant frappée)
    /// compte pour son espèce ; la première victoire ouvre la fiche ; 10, 100 puis 1 000 victoires révèlent les points faibles, le butin, puis
    /// la maîtrise (sujet 4). Un <b>petit bonus</b> contre l'espèce (<see cref="CollectionsBook.BonusFor"/>, au plus 10 %) s'ajoute à la puissance
    /// quand la cible actuelle du personnage est de cette espèce, par un bonus modifié du moteur (commande <c>gear</c>, comme les bonus actifs) :
    /// rien ne change dans le moteur ni dans ses journaux.</item>
    /// <item><b>Hauts faits</b> (sujet 53) : vérifiés chaque seconde de jeu (et après chaque action des collections) contre l'état gardé ; un haut
    /// fait obtenu ne se perd jamais ; ses points montent le score, qui atteint des paliers ; titres, apparences et places de personnage,
    /// jamais de puissance.</item>
    /// <item><b>Trophées</b> : gagnés par le fait de la victoire d'un chef (ou l'objet du Grand Solitaire) ; la pièce à exposer est remise une
    /// fois, en entier ou pas du tout (inventaire plein : elle attend, annoncé une fois par session).</item>
    /// <item><b>Livres</b> : lire un livre de l'inventaire le range dans la bibliothèque (un matériau quitte l'inventaire, un équipement reste
    /// porté) ; on le relit depuis la bibliothèque.</item>
    /// </list>
    /// Toute opération refusée ne change rien. Tout est déterministe (aucune horloge, ordre du catalogue).
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Ticks entre deux vérifications des hauts faits et des trophées (une seconde de jeu).</summary>
        public const int CollectionsCheckTicks = 20;

        /// <summary>Ticks entre deux relevés du registre du monde (points sûrs) pour les hauts faits (dix secondes de jeu).</summary>
        public const int RegistryCheckTicks = 200;

        private CollectionsBook? _collections;
        private readonly List<CollectionEvent> _collectionEvents = new List<CollectionEvent>();
        private long _collectionsTicks;
        private bool _collectionsDirty = true;
        private bool _trophyWaitingAnnounced, _exploitPieceWaitingAnnounced;
        private long _safePointsSeen = -1;
        private Species? _baneSpecies;

        /// <summary>Le catalogue des collections en jeu, ou null.</summary>
        public CollectionsBook? CollectionsBook => _collections;

        /// <summary>Ce que le personnage a rassemblé.</summary>
        public SavedCollections CollectionsState => _character.Collections;

        /// <summary>Notes de l'accord des collections gardées au catalogue actuel (entrées retirées), vide si rien n'a changé.</summary>
        public IReadOnlyList<string> CollectionNotes { get; private set; } = Array.Empty<string>();

        /// <summary>
        /// Met le catalogue des collections en jeu (null : aucun). Les entrées gardées que le catalogue n'a plus sont retirées
        /// (<see cref="CollectionNotes"/>) : un réglage du catalogue ne rend jamais une partie illisible. Les hauts faits et trophées sont
        /// vérifiés au prochain tick.
        /// </summary>
        public void UseCollections(CollectionsBook? book)
        {
            _collections = book;
            _collectionsDirty = true;
            _baneSpecies = null;
            if (book is null) return;
            SavedCollections kept = _character.Collections.Filtered(book.Knows);
            var notes = new List<string>();
            if (!ReferenceEquals(kept, _character.Collections))
            {
                SavedCollections old = _character.Collections;
                notes.AddRange(old.Bestiary.Keys.Concat(old.Exploits).Concat(old.Books).Concat(old.Trophies).Where(id => !book.Knows(id))
                    .Select(id => $"« {id} » n'est plus au catalogue des collections : retiré."));
                if (old.Shown != null && kept.Shown is null) notes.Add($"titre « {old.Shown} » inconnu : plus affiché.");
            }
            // Un titre affiché doit rester gagné (un réglage du catalogue a pu changer ce qui le donne).
            if (kept.Shown != null && !EarnedTitles(book, kept).Contains(kept.Shown))
            {
                notes.Add($"titre « {kept.Shown} » plus gagné : plus affiché.");
                kept = kept.WithShown(null);
            }
            _character = _character.WithCollections(kept);
            CollectionNotes = notes;
        }

        /// <summary>Annonces des collections depuis le dernier appel, dans l'ordre ; la file est vidée.</summary>
        public IReadOnlyList<CollectionEvent> DrainCollectionEvents()
        {
            if (_collectionEvents.Count == 0) return Array.Empty<CollectionEvent>();
            CollectionEvent[] drained = _collectionEvents.ToArray();
            _collectionEvents.Clear();
            return drained;
        }

        // --- Bestiaire ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Une victoire du personnage sur <paramref name="model"/> (population, ou modèle d'une créature d'événement), ou sur le combattant
        /// <paramref name="combatant"/> sans population : compte pour son espèce (rien si elle n'est pas au bestiaire). Annonces : fiche ouverte,
        /// palier atteint, titre gagné au dernier palier.
        /// </summary>
        private void CountVictory(Population? model, string combatant)
        {
            if (!(_collections is CollectionsBook book) || !(book.SpeciesOf(model?.Creature ?? combatant) is Species species)) return;
            SavedCollections before = _character.Collections;
            long wins = before.WinsOf(species.Id);
            if (wins >= SavedCollections.MaxWins) return;
            _character = _character.WithCollections(before.WithWin(species.Id));
            _collectionsDirty = true;
            if (wins == 0) _collectionEvents.Add(new CollectionEvent(CollectionEventKind.SpeciesDiscovered, species.Id, 1));
            int tierBefore = book.TierOf(species, wins), tierAfter = book.TierOf(species, wins + 1);   // V3.22 : paliers propres d'une rare
            if (tierAfter > tierBefore)
            {
                _collectionEvents.Add(new CollectionEvent(CollectionEventKind.SpeciesTier, species.Id, tierAfter));
                if (tierAfter == book.ThresholdsOf(species).Count && species.Title != null) TitleEarnedIfNew(book, before, species.Title);
                if (ReferenceEquals(_baneSpecies, species)) SyncCombatGear();   // le bonus grandit pendant le combat contre elle
            }
        }

        /// <summary>Bonus contre l'espèce <paramref name="species"/>, en pour mille (0 sans catalogue ou sous le palier du bonus).</summary>
        public int BanePermille(string species) => _collections is CollectionsBook book ? book.BonusFor(species, _character.Collections.WinsOf(species)) : 0;

        /// <summary>
        /// Bonus d'équipement du bestiaire : <see cref="BanePermille"/> de l'espèce visée, appliqué à chaque puissance du personnage (attributs
        /// et bonus <paramref name="gear"/> compris), arrondi en dessous ; nul sans cible du bestiaire.
        /// </summary>
        private GearBonus BaneGear(GearBonus gear)
        {
            if (!(_baneSpecies is Species s) || _statRules is null) return GearBonus.None;
            int permille = BanePermille(s.Id);
            if (permille <= 0) return GearBonus.None;
            DerivedStats stats = DerivedStats.Calculate(_statRules, Build.Attributes, gear.IsNone ? null : new[] { gear.ToContributions() });
            int Part(EdS.Domain.Numerics.Fixed power) => (int)Math.Min(GearBonus.MaxValue, Math.Max(0L, checked(power.Raw * permille) / 1000 / EdS.Domain.Numerics.Fixed.Scale));
            return new GearBonus(physicalPower: Part(stats.PhysicalPower), agilePower: Part(stats.AgilePower), magicPower: Part(stats.MagicPower));
        }

        /// <summary>Ticks entre deux recherches de l'espèce qui combat le personnage (un quart de seconde).</summary>
        public const int BaneCheckTicks = 5;

        /// <summary>
        /// Espèce du bestiaire qui combat le personnage maintenant : celle de la créature engagée qui le vise, la plus proche (à égalité, la
        /// première dans l'ordre stable du moteur), si le personnage a un bonus contre elle ; null sinon. Le moteur ne connaît pas l'espèce
        /// d'une créature : le bonus suit donc la bête la plus proche qui attaque, pas chaque coup (limite connue, voir docs/MONDE.md).
        /// </summary>
        private Species? TargetSpecies()
        {
            if (!(_collections is CollectionsBook book) || !_character.Collections.Bestiary.Any(e => book.BonusFor(e.Key, e.Value) > 0)) return null;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is EdS.Domain.Space.GroundVector p)) return null;
            var attackers = new List<(long Distance2, Species? Species)>();
            foreach (string id in Zone.Engine.CombatantIds)
            {
                if (id == CombatantId) continue;
                CombatantView v = Zone.Engine.View(id);
                if (v.Kind != CombatantKind.Assailant || !v.IsPresent || v.IsDead || !v.Engaged || v.CurrentTarget != CombatantId) continue;
                if (EdS.Data.Dungeons.DungeonValidator.IsTrapTeam(v.Team)) continue;   // V3.21 : un piège n'a pas d'espèce
                if (!(v.Position is EdS.Domain.Space.GroundVector q)) continue;
                long d2 = checked((q.X.Raw - p.X.Raw) * (q.X.Raw - p.X.Raw) + (q.Z.Raw - p.Z.Raw) * (q.Z.Raw - p.Z.Raw));
                Population? model = PopulationOf(id) ?? _events?.Of(id);
                attackers.Add((d2, book.SpeciesOf(model?.Creature ?? id)));
            }
            return NearestWithBonus(attackers, s => BanePermille(s.Id) > 0);
        }

        /// <summary>
        /// Remarque Codex (PR #363) : l'attaquant le plus proche est choisi d'abord (à égalité, le premier dans l'ordre stable du moteur),
        /// puis son espèce n'est rendue que si elle donne un bonus ; un attaquant plus proche sans bonus (chef hors bestiaire, espèce non
        /// maîtrisée) masque donc une espèce maîtrisée plus loin. Null si personne n'attaque.
        /// </summary>
        internal static Species? NearestWithBonus(IEnumerable<(long Distance2, Species? Species)> attackers, Func<Species, bool> hasBonus)
        {
            bool found = false;
            long bestD2 = 0;
            Species? nearest = null;
            foreach ((long d2, Species? species) in attackers)
            {
                if (found && d2 >= bestD2) continue;
                found = true;
                bestD2 = d2;
                nearest = species;
            }
            return nearest is Species s && hasBonus(s) ? s : null;
        }

        // --- Hauts faits, trophées, titres ------------------------------------------------------------------------------------------

        /// <summary>
        /// À chaque tick, après les quêtes : le bonus contre la cible actuelle suit la cible ; chaque seconde de jeu (ou après une action des
        /// collections), les trophées et les hauts faits sont vérifiés.
        /// </summary>
        private void StepCollections()
        {
            if (!(_collections is CollectionsBook book)) return;
            _collectionsTicks++;
            if (_collectionsTicks % BaneCheckTicks == 0)
            {
                Species? target = TargetSpecies();
                if (!ReferenceEquals(target, _baneSpecies))
                {
                    _baneSpecies = target;
                    SyncCombatGear();
                }
            }
            if (!_collectionsDirty && _collectionsTicks % CollectionsCheckTicks != 0) return;
            _collectionsDirty = false;
            CheckTrophies(book);
            CheckExploits(book);
        }

        /// <summary>Vérifie tout de suite les trophées et les hauts faits (par exemple après une action hors du tick).</summary>
        public void CheckCollectionsNow()
        {
            if (!(_collections is CollectionsBook book)) return;
            CheckTrophies(book);
            CheckExploits(book);
        }

        private void CheckTrophies(CollectionsBook book)
        {
            foreach (Trophy t in book.Trophies)
            {
                SavedCollections state = _character.Collections;
                if (state.Trophies.Contains(t.Id) || !TrophyWon(t)) continue;
                // La pièce à exposer, en entier ou pas du tout ; l'objet du trophée lui-même (Grand Solitaire) est déjà possédé.
                bool owned = t.Item != null && t.Item == t.Piece;
                if (!owned)
                {
                    if (Inventory.Add(t.Piece, 1) != InventoryRefusal.None)
                    {
                        if (!_trophyWaitingAnnounced) _collectionEvents.Add(new CollectionEvent(CollectionEventKind.TrophyWaiting, t.Id));
                        _trophyWaitingAnnounced = true;
                        continue;
                    }
                }
                _character = _character.WithCollections(state.WithTrophy(t.Id));
                _collectionEvents.Add(new CollectionEvent(CollectionEventKind.TrophyGiven, t.Id, 1, owned ? null : t.Piece));
                if (t.Title != null) TitleEarnedIfNew(book, state, t.Title);
            }
        }

        /// <summary>Le trophée est gagné : le fait de la victoire est connu, ou l'objet du trophée est possédé (inventaire, coffre, maison).</summary>
        private bool TrophyWon(Trophy t)
        {
            if (t.Fact != null) return HasFact(t.Fact);
            string item = t.Item!;
            if (Inventory.Count(item) > 0) return true;
            if (_character.Home is SavedHome home)
            {
                if (home.Chest.Any(s => s.Item == item)) return true;
                if (_home != null && home.Placed.Any(p => _home.Piece(p.Piece) is HomePiece piece && piece.Item == item)) return true;
            }
            return false;
        }

        private bool HasFact(string fact) =>
            Narrative?.Knows(fact) ?? (_character.Story.Facts.Contains(fact) || _pendingFacts.Contains(fact));

        private bool QuestDone(string quest)
        {
            if (Narrative != null) return Narrative.IsDone(quest);
            return _character.Story.Quests.TryGetValue(quest, out QuestProgress q) && q.IsDone;
        }

        private void CheckExploits(CollectionsBook book)
        {
            var memo = new Dictionary<CollectionMetric, long>();
            // Jusqu'à ce que rien ne change : un haut fait obtenu peut en ouvrir un autre (nombre de hauts faits, titres).
            for (int pass = 0; pass < 4; pass++)
            {
                bool changed = false;
                foreach (Exploit e in book.Exploits)
                {
                    SavedCollections state = _character.Collections;
                    if (state.Exploits.Contains(e.Id) || !Meets(e.When, book, memo)) continue;
                    // V3.24.9 : le meuble d'un haut fait (le cadre des Vallons) est remis avec lui, en entier ou pas du tout : sac plein, le
                    // haut fait attend (annoncé une fois par session) et se retente à la vérification suivante.
                    if (e.Reward?.Piece is string piece && Inventory.Add(piece, 1) != InventoryRefusal.None)
                    {
                        if (!_exploitPieceWaitingAnnounced) _collectionEvents.Add(new CollectionEvent(CollectionEventKind.ExploitPieceWaiting, e.Id));
                        _exploitPieceWaitingAnnounced = true;
                        continue;
                    }
                    int pointsBefore = Points(book, state);
                    _character = _character.WithCollections(state.WithExploit(e.Id));
                    changed = true;
                    memo.Remove(CollectionMetric.Exploits);
                    _collectionEvents.Add(new CollectionEvent(CollectionEventKind.ExploitUnlocked, e.Id, e.Points, e.Reward?.Piece));
                    if (e.Reward != null) Rewarded(book, state, e.Reward);
                    int pointsAfter = checked(pointsBefore + e.Points);
                    foreach (PointTier tier in book.Tiers)
                        if (tier.Points > pointsBefore && tier.Points <= pointsAfter)
                        {
                            _collectionEvents.Add(new CollectionEvent(CollectionEventKind.PointTier, "tier." + tier.Points, tier.Points));
                            Rewarded(book, state, tier.Reward);
                        }
                }
                if (!changed) break;
            }
        }

        private void Rewarded(CollectionsBook book, SavedCollections before, CollectionReward reward)
        {
            if (reward.Title != null) TitleEarnedIfNew(book, before, reward.Title);
            if (reward.Look != null && !EarnedLooks(book, before).Contains(reward.Look))
                _collectionEvents.Add(new CollectionEvent(CollectionEventKind.LookEarned, reward.Look));
        }

        private void TitleEarnedIfNew(CollectionsBook book, SavedCollections before, string title)
        {
            if (!EarnedTitles(book, before).Contains(title)) _collectionEvents.Add(new CollectionEvent(CollectionEventKind.TitleEarned, title));
        }

        private bool Meets(ExploitCondition c, CollectionsBook book, Dictionary<CollectionMetric, long> memo)
        {
            if (c.Facts.Count > 0) return c.Facts.All(HasFact);
            if (c.Quests.Count > 0) return c.Quests.All(QuestDone);
            if (c.Species != null) return _character.Collections.WinsOf(c.Species) >= c.AtLeast;
            if (c.Profession != null) return Workshop != null && Workshop.Level(c.Profession) >= c.AtLeast;
            if (c.Trophy != null) return _character.Collections.Trophies.Contains(c.Trophy);
            if (c.Book != null) return _character.Collections.Books.Contains(c.Book);
            if (c.Metric is CollectionMetric m)
            {
                if (!memo.TryGetValue(m, out long value)) memo[m] = value = Metric(m);
                return value >= c.AtLeast;
            }
            return false;
        }

        /// <summary>Valeur actuelle d'une grandeur des hauts faits (pour leur condition et leur barre d'avancement).</summary>
        public long Metric(CollectionMetric metric)
        {
            CollectionsBook? book = _collections;
            SavedCollections k = _character.Collections;
            long Percent(long part, int whole) => whole == 0 ? 0 : part * 100 / whole;
            switch (metric)
            {
                case CollectionMetric.Level: return Level;
                case CollectionMetric.Money: return _character.Money;
                case CollectionMetric.Kills: return k.Bestiary.Values.Sum();
                case CollectionMetric.Species: return book is null ? 0 : k.Bestiary.Keys.Count(book.Knows);
                case CollectionMetric.SpeciesRevealed: return book is null ? 0 : k.Bestiary.Count(e => book.TierOf(e.Key, e.Value) >= 1);
                case CollectionMetric.SpeciesMastered: return book is null ? 0 : k.Bestiary.Count(e => book.TierOf(e.Key, e.Value) >= book.ThresholdsOf(e.Key).Count);
                case CollectionMetric.SpeciesPercent: return book is null ? 0 : Percent(k.Bestiary.Keys.Count(book.Knows), book.Species.Count);
                case CollectionMetric.Quests: return QuestsDone(false);
                case CollectionMetric.SideQuests: return QuestsDone(true);
                case CollectionMetric.SafePoints: return SafePointsFound();
                case CollectionMetric.Explored: return Explored?.Count ?? 0;
                case CollectionMetric.Secrets: return (Narrative?.Facts ?? (IEnumerable<string>)_character.Story.Facts).Count(f => f.StartsWith(StoryValidator.SecretFactPrefix, StringComparison.Ordinal));
                case CollectionMetric.Fish: return _character.Fishing.Log.Sum(c => c.Count);
                case CollectionMetric.FishSpecies: return _character.Fishing.Log.Count;
                case CollectionMetric.FishBest: return _character.Fishing.Log.Count == 0 ? 0 : _character.Fishing.Log.Max(c => c.BestCm);
                case CollectionMetric.CardWins: return _character.Cards?.Wins ?? 0;
                case CollectionMetric.FeastTitles: return FeastTitles.Count;
                case CollectionMetric.Crafts: return _character.Crafts;
                case CollectionMetric.Rebuilds: return _character.Rebuilds.Entries.Count(r => r.Done);
                case CollectionMetric.Altars: return _character.Corruption.Purified.Count;
                case CollectionMetric.HomeStage: return _character.Home is SavedHome h ? h.Stage + 1L : 0;
                case CollectionMetric.HomePieces: return _character.Home?.Placed.Count ?? 0;
                case CollectionMetric.Companions: return _character.Companions.Recruited.Count;
                case CollectionMetric.GuildRank: return Narrative != null ? Narrative.GuildRankIndex + 1 : _character.Story.Guild is null ? 0 : 1;
                case CollectionMetric.GuildContracts: return Narrative?.ContractsDone ?? _character.Story.Guild?.Contracts ?? 0;
                case CollectionMetric.Books: return book is null ? 0 : k.Books.Count(book.Knows);
                case CollectionMetric.BooksPercent: return book is null ? 0 : Percent(k.Books.Count(book.Knows), book.Books.Count);
                case CollectionMetric.Trophies: return book is null ? 0 : k.Trophies.Count(book.Knows);
                case CollectionMetric.TrophiesPercent: return book is null ? 0 : Percent(k.Trophies.Count(book.Knows), book.Trophies.Count);
                case CollectionMetric.Hunted: return Narrative?.Hunted.Count ?? _character.Story.Hunted.Count;
                case CollectionMetric.Discoveries: return Narrative?.Discoveries.Count ?? _character.Story.Discoveries.Count;
                case CollectionMetric.Bags: return Inventory.Bags.Count;
                case CollectionMetric.Exploits: return book is null ? 0 : k.Exploits.Count(book.Knows);
                // V3.19 : l'exploration récompensée (découvertes du catalogue seulement, comme le rang d'explorateur).
                case CollectionMetric.Treasures: return ExplorationCount(EdS.Data.Exploration.DiscoveryKind.Treasure);
                // V3.22 : rares nommées (faits appris, catalogue chargé) et arène du camp.
                case CollectionMetric.Rares: return RaresSlain();
                case CollectionMetric.ArenaChallenges: return ArenaCleared();
                case CollectionMetric.ArenaDuels: return ArenaCleared(duelsOnly: true);
                case CollectionMetric.ArenaWins: return _character.Arena.TotalWins;
                case CollectionMetric.Stones: return ExplorationCount(EdS.Data.Exploration.DiscoveryKind.Stone);
                case CollectionMetric.TreasureMaps: return ExplorationCount(EdS.Data.Exploration.DiscoveryKind.Map);
                case CollectionMetric.Puzzles: return ExplorationCount(EdS.Data.Exploration.DiscoveryKind.Puzzle);
                case CollectionMetric.HuntsDone: return ExplorationCount(EdS.Data.Exploration.DiscoveryKind.Hunt);
                case CollectionMetric.Exploration: return DiscoveriesDone;
                // V3.24.9 : l'album du mode photo (les cartes du catalogue seulement : une carte d'un ancien catalogue ne compte pas).
                case CollectionMetric.Postcards: return _character.Exploration.Postcards.Count(id => Postcards.Of(id) != null);
                case CollectionMetric.MasterStalls: return MasterStalls;   // V3.24.6d : titre « Maître artisan des Vallons »
                default: return 0;
            }
        }

        private long QuestsDone(bool sideOnly)
        {
            if (Narrative is { } n)
                return n.Book.Quests.Count(q => (!sideOnly || q.Category == QuestCategory.Side) && n.IsDone(q.Id));
            return _character.Story.Quests.Count(q => q.Value.IsDone);
        }

        /// <summary>Points sûrs découverts (registre du monde), relevés toutes les <see cref="RegistryCheckTicks"/> ticks.</summary>
        private long SafePointsFound()
        {
            if (_safePointsSeen < 0 || _collectionsTicks % RegistryCheckTicks == 0)
                _safePointsSeen = (_host?.Consumed ?? Zone.Consumed).Count(key => key.IndexOf("/safe/", StringComparison.Ordinal) > 0);
            return _safePointsSeen;
        }

        /// <summary>Score des hauts faits : la somme des points des hauts faits obtenus.</summary>
        public int ExploitPoints => _collections is CollectionsBook book ? Points(book, _character.Collections) : 0;

        private static int Points(CollectionsBook book, SavedCollections state) =>
            book.Exploits.Where(e => state.Exploits.Contains(e.Id)).Sum(e => e.Points);

        /// <summary>Titres des collections gagnés, dans l'ordre du catalogue (aucun sans catalogue).</summary>
        public IReadOnlyList<string> CollectionTitles => _collections is CollectionsBook book ? EarnedTitles(book, _character.Collections) : Array.Empty<string>();

        /// <summary>Apparences débloquées, dans l'ordre du catalogue (aucune sans catalogue).</summary>
        public IReadOnlyList<string> CollectionLooks => _collections is CollectionsBook book ? EarnedLooks(book, _character.Collections) : Array.Empty<string>();

        /// <summary>Places de personnage offertes par les hauts faits et les paliers (gardées pour le choix des personnages, qui viendra).</summary>
        public int CharacterSlotsEarned => _collections is CollectionsBook book ? Rewards(book, _character.Collections).Sum(r => r.Slots) : 0;

        private static IEnumerable<CollectionReward> Rewards(CollectionsBook book, SavedCollections state)
        {
            int points = Points(book, state);
            return book.Exploits.Where(e => e.Reward != null && state.Exploits.Contains(e.Id)).Select(e => e.Reward!)
                .Concat(book.Tiers.Where(t => t.Points <= points).Select(t => t.Reward));
        }

        /// <summary>Titres gagnés : espèces maîtrisées, trophées remis, hauts faits et paliers de points ; ordre du catalogue.</summary>
        public static IReadOnlyList<string> EarnedTitles(CollectionsBook book, SavedCollections state)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (state is null) throw new ArgumentNullException(nameof(state));
            var won = new HashSet<string>(StringComparer.Ordinal);
            foreach (Species s in book.Species)
                if (s.Title != null && book.TierOf(s, state.WinsOf(s.Id)) >= book.ThresholdsOf(s).Count) won.Add(s.Title);
            foreach (Trophy t in book.Trophies)
                if (t.Title != null && state.Trophies.Contains(t.Id)) won.Add(t.Title);
            foreach (CollectionReward r in Rewards(book, state))
                if (r.Title != null) won.Add(r.Title);
            return book.Titles.Where(t => won.Contains(t.Id)).Select(t => t.Id).ToList();
        }

        /// <summary>Apparences débloquées par les hauts faits et les paliers ; ordre du catalogue.</summary>
        public static IReadOnlyList<string> EarnedLooks(CollectionsBook book, SavedCollections state)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            var won = new HashSet<string>(Rewards(book, state).Where(r => r.Look != null).Select(r => r.Look!), StringComparer.Ordinal);
            return book.Looks.Where(l => won.Contains(l.Id)).Select(l => l.Id).ToList();
        }

        /// <summary>Le titre <paramref name="title"/> est-il un titre des collections ?</summary>
        public bool IsCollectionTitle(string? title) => title != null && _collections?.Title(title) != null;

        /// <summary>
        /// Affiche le titre des collections <paramref name="title"/> (gagné) sous le nom : les autres titres affichés (guilde, cartes, fête)
        /// s'effacent. Refusé sans rien changer s'il n'est pas gagné.
        /// </summary>
        private CollectionRefusal ShowCollectionTitle(string title, List<StoryEvent> events)
        {
            if (_collections is null) return CollectionRefusal.NoCatalog;
            if (!CollectionTitles.Contains(title)) return CollectionRefusal.TitleNotWon;
            if (_character.Collections.Shown == title) return CollectionRefusal.None;
            if (Narrative?.ShownTitle != null) Narrative.ShowTitle(null, new List<StoryEvent>());   // le titre de guilde s'efface sans annonce
            if (_character.Cards is SavedCards cards && cards.Shown) _character = _character.WithCards(cards.WithShown(false));
            HideFeastTitle();
            _character = _character.WithCollections(_character.Collections.WithShown(title));
            events.Add(new StoryEvent(StoryEventKind.TitleShown, title));
            return CollectionRefusal.None;
        }

        /// <summary>Efface le titre des collections affiché (sans annonce), s'il y en a un.</summary>
        private void HideCollectionTitle()
        {
            if (_character.Collections.Shown != null) _character = _character.WithCollections(_character.Collections.WithShown(null));
        }

        // --- Sacs -------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// V3.17 : porte le sac de la place <paramref name="place"/> de l'inventaire (dans la place de sacs <paramref name="slot"/>, ou la première
        /// libre) ; voir <see cref="Inventory.EquipBag"/>. Relecture indépendante de la PR #363 : comme tout l'équipement, pas en combat
        /// (<see cref="InCombatForGear"/>, <see cref="InventoryRefusal.InCombat"/>). Les objets emportés au combat (réservés) restent réservés.
        /// Refusé : rien ne change.
        /// </summary>
        public InventoryRefusal EquipBag(int place, int? slot = null)
        {
            if (InCombatForGear) return InventoryRefusal.InCombat;
            InventoryRefusal refusal = Inventory.EquipBag(place, slot);
            if (refusal == InventoryRefusal.None) _collectionsDirty = true;
            return refusal;
        }

        /// <summary>V3.17 : ôte le sac de la place de sacs <paramref name="slot"/> ; voir <see cref="Inventory.UnequipBag"/>. Pas en combat
        /// (<see cref="InventoryRefusal.InCombat"/>) ; refusé : rien ne change.</summary>
        public InventoryRefusal UnequipBag(int slot) => InCombatForGear ? InventoryRefusal.InCombat : Inventory.UnequipBag(slot);

        // --- Bibliothèque ---------------------------------------------------------------------------------------------------------

        /// <summary>Refus qu'aurait <see cref="ReadBook"/> maintenant (rien ne change).</summary>
        public CollectionRefusal CanReadBook(string item)
        {
            if (!(_collections is CollectionsBook book)) return CollectionRefusal.NoCatalog;
            if (item is null || !(book.BookOfItem(item) is ReadableBook b)) return CollectionRefusal.NotBook;
            bool worn = Inventory.Equipped.Values.Contains(item);
            if (Inventory.Available(item) < 1 && !worn) return CollectionRefusal.NothingThere;
            if (_character.Collections.Books.Contains(b.Id)) return CollectionRefusal.AlreadyRead;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (_defeated || !me.IsPresent || me.IsDead) return CollectionRefusal.Unavailable;
            return InCombat ? CollectionRefusal.InCombat : CollectionRefusal.None;
        }

        /// <summary>
        /// Lit le livre <paramref name="item"/> (dans l'inventaire, ou porté) et le range dans la bibliothèque : un matériau quitte
        /// l'inventaire (une place se libère), un équipement (le livre de contes, relique) reste où il est. Refusé (<see cref="CanReadBook"/>) :
        /// rien ne change.
        /// </summary>
        public CollectionRefusal ReadBook(string item)
        {
            CollectionRefusal refusal = CanReadBook(item);
            if (refusal != CollectionRefusal.None) return refusal;
            ReadableBook b = _collections!.BookOfItem(item)!;
            ItemDefinition def = _items.Item(item);
            if (def.Type != ItemType.Equipment && Inventory.Available(item) > 0 && Inventory.Remove(item, 1) != InventoryRefusal.None) return CollectionRefusal.NothingThere;
            _character = _character.WithCollections(_character.Collections.WithBook(b.Id));
            _collectionEvents.Add(new CollectionEvent(CollectionEventKind.BookRead, b.Id));
            CheckCollectionsNow();
            return CollectionRefusal.None;
        }
    }
}
