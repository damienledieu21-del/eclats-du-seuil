using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Arena;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>
    /// V3.22 : l'arène du camp dans une session de sa zone (<see cref="UseArena"/>). Auprès de son maître, on choisit une épreuve ouverte
    /// (faits d'ouverture connus, épreuve requise réussie), on paie le droit d'entrée, et ses vagues entrent l'une après l'autre aux places
    /// d'arrivée (combattants passagers : ni clé de mort, ni expérience, ni butin de créature, ni bestiaire, ni contrat). La manche est gagnée
    /// quand la dernière vague tombe ; perdue si le personnage tombe, si le temps imparti passe, s'il l'abandonne ou s'il quitte la session
    /// (porte, voyage : la manche, qui ne se sauvegarde pas, disparaît avec elle). À la victoire : la première fois, sa récompense en entier ou
    /// due (sac ou bourse pleins : à réclamer au maître, jamais deux fois) et le fait de l'épreuve ; ensuite, la récompense des victoires
    /// suivantes une fois par jour du monde ; toujours le temps (meilleur temps : classement personnel) et une victoire de plus. Chaque
    /// opération est un refus atomique : refusée, elle ne change rien.
    /// </summary>
    public sealed partial class WorldSession
    {
        private ArenaBook? _arena;
        private ArenaRun? _arenaRun;
        private readonly List<ArenaNotice> _queuedArena = new List<ArenaNotice>();
        private static readonly IReadOnlyList<ArenaNotice> NoArenaNotices = new ArenaNotice[0];
        private int _arenaSerial;

        private sealed class ArenaRun
        {
            public ArenaChallenge Challenge = null!;
            public Zone Session = null!;
            public int Wave;
            public long StartTick;
            public long? FightTick;
            public long? NextAt;
            public readonly List<string> Pending = new List<string>();
            public readonly List<string> Live = new List<string>();
        }

        /// <summary>V3.22 : l'arène du camp (null : aucune ; elle ne vaut que dans sa zone).</summary>
        public void UseArena(ArenaBook? book) => _arena = book;

        public ArenaBook? ArenaBook => _arena;

        /// <summary>V3.22 : l'arène du personnage (épreuves réussies, records, victoires, récompenses dues).</summary>
        public SavedArena ArenaState => _character.Arena;

        /// <summary>V3.22 : annonces nées pendant le dernier tick, publiées au tick suivant.</summary>
        public IReadOnlyList<ArenaNotice> ArenaNotices { get; private set; } = NoArenaNotices;

        /// <summary>V3.22 : la session est-elle celle de l'arène ?</summary>
        public bool InArena => _arena != null && Definition?.Id == _arena.Zone;

        /// <summary>
        /// V3.23.6 (essai en jeu du 15 décembre 2026 : « Premier sang » annoncée « niveau 14 », perdue au niveau 25) : niveau auquel les
        /// combattants de l'épreuve <paramref name="challenge"/> entrent maintenant, celui de l'épreuve ou du personnage moins la facilité
        /// s'il est plus fort (zones en mélange, la règle de la session) ; le panneau d'Edwige dit ce niveau-là.
        /// </summary>
        public int ArenaFighterLevel(ArenaChallenge challenge)
        {
            if (challenge is null) throw new ArgumentNullException(nameof(challenge));
            return Definition?.Scaling is ZoneScaling s ? s.CreatureLevel(challenge.Level, Level) : challenge.Level;
        }

        /// <summary>V3.22 : les épreuves sont ouvertes (faits d'ouverture connus).</summary>
        public bool ArenaUnlocked => _arena != null && _arena.Unlock.All(HasFact);

        /// <summary>V3.22 : la manche en cours, ou null.</summary>
        public ArenaRunView? ArenaNow
        {
            get
            {
                if (!(_arenaRun is ArenaRun run)) return null;
                long tickMs = Zone.Engine.TickMilliseconds;
                int remaining = run.Pending.Count + run.Live.Count(id => Zone.Engine.PresenceOf(id) is var v && !v.IsDead && !v.HasLeft);
                if (run.NextAt != null && run.Pending.Count == 0) remaining = run.Wave < run.Challenge.Waves.Count ? run.Challenge.Waves[run.Wave].Count : 0;
                return new ArenaRunView(run.Challenge.Id, Math.Min(run.Wave + 1, run.Challenge.Waves.Count), run.Challenge.Waves.Count, remaining,
                    checked((Zone.Engine.CurrentTick - run.StartTick) * tickMs), run.Challenge.LimitMs, run.NextAt != null);
            }
        }

        /// <summary>Le combattant <paramref name="combatant"/> est-il un combattant de l'arène (passager) ?</summary>
        public bool IsArenaFighter(string combatant) =>
            (_arenaRun is ArenaRun run && run.Live.Contains(combatant)) || _arenaStranded.Contains(combatant);

        /// <summary>
        /// Relecture indépendante de la PR #372 : combattants de l'arène restés dans la zone après la fin de leur manche (leur départ a été
        /// refusé) : toujours passagers, ils ne rapportent rien s'ils tombent (ni expérience, ni butin, ni bestiaire, ni contrat).
        /// </summary>
        private readonly HashSet<string> _arenaStranded = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Garde <paramref name="combatant"/> parmi les combattants de l'arène restés après leur manche.</summary>
        internal void StrandArenaFighter(string combatant) => _arenaStranded.Add(combatant ?? throw new ArgumentNullException(nameof(combatant)));

        /// <summary>Le maître de l'arène est à portée (arène chargée, personnage dans sa zone, présent et vivant, à portée de parole).</summary>
        public ArenaRefusal CanUseArena()
        {
            if (!(_arena is ArenaBook book) || !InArena || Narrative is null || !Narrative.Book.HasNpc(book.Master)) return ArenaRefusal.NoArena;
            Npc npc = Narrative.Book.Npc(book.Master);
            if (!(((INarrativeWorld)this).PlayerPositionIn(NpcZone(npc)) is GroundVector p) || ZonePopulations.Beyond(p, Fixed.Zero, NpcPosition(npc), Fixed.Zero, Narrative.TalkRange))
                return ArenaRefusal.TooFar;
            return ArenaRefusal.None;
        }

        /// <summary>Refus qu'aurait le départ de l'épreuve <paramref name="challenge"/> maintenant (rien ne change).</summary>
        public ArenaRefusal CanStartArena(string challenge)
        {
            ArenaRefusal open = CanUseArena();
            if (open != ArenaRefusal.None) return open;
            if (_arenaRun != null) return ArenaRefusal.Running;
            if (!ArenaUnlocked) return ArenaRefusal.Locked;
            if (!(_arena!.Challenge(challenge) is ArenaChallenge c)) return ArenaRefusal.UnknownChallenge;
            if (c.Requires != null && !_character.Arena.HasCleared(c.Requires)) return ArenaRefusal.NotOpened;
            if (!_character.Arena.RoomFor(c.Id)) return ArenaRefusal.RecordFull;
            if (InCombat) return ArenaRefusal.InCombat;
            if (_character.Money < c.Fee) return ArenaRefusal.NotEnoughMoney;
            if (Zone.Engine.IdentitiesLeft < checked(c.Fighters + ReservedPlaces + 1)) return ArenaRefusal.NoRoom;
            return ArenaRefusal.None;
        }

        /// <summary>Commence l'épreuve <paramref name="challenge"/> : le droit d'entrée est payé ; la première vague entre après la pause.</summary>
        public ArenaRefusal StartArena(string challenge)
        {
            ArenaRefusal can = CanStartArena(challenge);
            if (can != ArenaRefusal.None) return can;
            ArenaChallenge c = _arena!.Challenge(challenge)!;
            _character = _character.WithMoney(checked(_character.Money - c.Fee));
            long now = Zone.Engine.CurrentTick;
            _arenaRun = new ArenaRun { Challenge = c, Session = Zone, Wave = 0, StartTick = now, NextAt = checked(now + _arena.PauseMs / Zone.Engine.TickMilliseconds) };
            _arenaRun.Pending.AddRange(c.Waves[0]);
            _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.Started, c.Id, 1));
            return ArenaRefusal.None;
        }

        /// <summary>Abandonne la manche en cours (où que l'on soit dans l'arène) : ses combattants s'en vont ; rien n'est rendu.</summary>
        public ArenaRefusal AbandonArena()
        {
            if (!(_arenaRun is ArenaRun run)) return ArenaRefusal.NotRunning;
            EndArena(run, ArenaEnd.Abandoned);
            return ArenaRefusal.None;
        }

        /// <summary>Réclame au maître la récompense due de la première victoire de <paramref name="challenge"/>, en entier ou pas du tout.</summary>
        public ArenaRefusal ClaimArena(string challenge)
        {
            ArenaRefusal open = CanUseArena();
            if (open != ArenaRefusal.None) return open;
            if (!_character.Arena.IsOwed(challenge)) return ArenaRefusal.NothingOwed;
            if (!(_arena!.Challenge(challenge) is ArenaChallenge c)) return ArenaRefusal.UnknownChallenge;
            ArenaRefusal given = GiveArenaReward(c.First, out long _);
            if (given != ArenaRefusal.None) return given;
            _character = _character.WithArena(_character.Arena.WithClaimed(c.Id));
            _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.RewardGiven, c.Id));
            _collectionsDirty = true;
            return ArenaRefusal.None;
        }

        /// <summary>Donne <paramref name="reward"/> en entier ou pas du tout ; rien ne change si un refus est rendu.</summary>
        private ArenaRefusal GiveArenaReward(ArenaReward reward, out long xpGained)
        {
            xpGained = 0;
            Inventory trial = Inventory.Clone();
            foreach ((string item, int count) in reward.Items)
                if (trial.Add(item, count) != InventoryRefusal.None) return ArenaRefusal.BagFull;
            long money = checked(_character.Money + reward.Money);
            if (!Coins.IsValid(money)) return ArenaRefusal.PurseFull;
            Inventory.CopyFrom(trial);
            long xp = Math.Min(SaveValidator.MaxXp, checked(_character.Xp + reward.Xp));
            xpGained = xp - _character.Xp;
            _character = _character.WithMoney(money).WithXp(xp);
            return ArenaRefusal.None;
        }

        /// <summary>V3.22, à chaque tick : avance la manche en cours, puis publie les annonces gardées.</summary>
        private void StepArena()
        {
            if (_arenaLeaving.Count > 0) LeaveArenaFighters();   // revue Codex de la PR #372 : départ des combattants d'une manche finie
            if (_arenaRun is ArenaRun run) AdvanceArena(run);
            if (_queuedArena.Count == 0) { ArenaNotices = NoArenaNotices; return; }
            ArenaNotices = _queuedArena.ToArray();
            _queuedArena.Clear();
        }

        private void AdvanceArena(ArenaRun run)
        {
            if (!ReferenceEquals(run.Session, Zone)) { EndArena(run, ArenaEnd.Left); return; }
            CombatEngine engine = Zone.Engine;
            long now = engine.CurrentTick, tickMs = engine.TickMilliseconds;
            CombatantPresence me = engine.PresenceOf(CombatantId);
            if (me.IsDead || !me.IsPresent || engine.IsFinished) { EndArena(run, ArenaEnd.Fallen); return; }
            if (checked((now - run.StartTick) * tickMs) > run.Challenge.LimitMs) { EndArena(run, ArenaEnd.TimeOut); return; }
            if (run.NextAt is long at)
            {
                if (now < at) return;
                // Entrée de la vague : chaque combattant à sa place d'arrivée (une place prise : nouvel essai au tick suivant).
                for (int i = 0; i < run.Pending.Count;)
                {
                    if (JoinArenaFighter(run, run.Pending[i], run.Live.Count)) run.Pending.RemoveAt(i);
                    else i++;
                }
                if (run.Pending.Count > 0) return;
                run.NextAt = null;
                run.FightTick ??= now;
                _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.WaveArrived, run.Challenge.Id, run.Wave + 1));
                return;
            }
            foreach (string id in run.Live)
            {
                CombatantPresence v = engine.PresenceOf(id);
                if (!v.IsDead && !v.HasLeft) return;
            }
            // La vague est tombée.
            _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.WaveCleared, run.Challenge.Id, run.Wave + 1));
            run.Live.Clear();
            run.Wave++;
            if (run.Wave < run.Challenge.Waves.Count)
            {
                run.Pending.AddRange(run.Challenge.Waves[run.Wave]);
                run.NextAt = checked(now + _arena!.PauseMs / tickMs);
                return;
            }
            WinArena(run, checked((now - (run.FightTick ?? run.StartTick)) * tickMs));
        }

        /// <summary>Fait entrer un combattant de l'arène, monté au niveau de l'épreuve (ou du personnage, moins la facilité) ; faux si refusé.</summary>
        private bool JoinArenaFighter(ArenaRun run, string template, int rank)
        {
            ArenaBook book = _arena!;
            AssailantSetup t = book.Templates[template];
            if (Definition?.Scaling is ZoneScaling s) t = s.Scale(t, s.BaseLevel, ArenaFighterLevel(run.Challenge));
            GroundVector spot = book.Spots[rank % book.Spots.Count];
            Fixed radius = t.Placement?.Radius ?? Fixed.One;
            if (!(SectorWorld.FreeSpotOf(Zone, spot, radius, character: false) is GroundVector free)) return false;
            GroundVector me = Zone.Engine.PresenceOf(CombatantId).IsPresent && Zone.Engine.View(CombatantId).Position is GroundVector p ? p : free;
            var place = new CombatantPlacement(free, radius, Facing(free, me), t.Placement?.Speed);
            string id = $"{template}_v{checked(++_arenaSerial + 1)}";
            while (Zone.Engine.CombatantIds.Contains(id)) id = $"{template}_v{checked(++_arenaSerial + 1)}";
            var fighter = t.Copy(id, null, t.Attacks, t.Health, place, checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds), t.Behavior, null, null);
            try
            {
                Zone.Engine.Join(fighter);
            }
            catch (Exception x) when (x is ArgumentException || x is InvalidOperationException)
            {
                return false;   // place prise, file pleine : refus atomique, nouvel essai au tick suivant
            }
            Zone.Transient(id);   // aucune clé de mort : ni expérience, ni butin, ni bestiaire, ni contrat
            run.Live.Add(id);
            return true;
        }

        private void EndArena(ArenaRun run, ArenaEnd end)
        {
            _arenaRun = null;
            // Revue Codex de la PR #372 : chaque combattant de la manche garde son identité de combattant de l'arène (passager, sans
            // récompense) ; ceux qui sont là partent, et ceux qui sont encore en route (entrés au moteur, arrivée au tick suivant : abandon
            // juste après l'annonce d'une vague) partent dès leur arrivée (LeaveArenaFighters, à chaque tick).
            foreach (string id in run.Live)
            {
                StrandArenaFighter(id);
                if (ReferenceEquals(run.Session, Zone)) _arenaLeaving.Add((run.Session, id));
            }
            LeaveArenaFighters();
            _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.Defeat, run.Challenge.Id, run.Wave + 1, end: end));
        }

        /// <summary>Combattants d'une manche finie qui doivent encore quitter la zone (avec la session de leur manche).</summary>
        private readonly List<(Zone Session, string Id)> _arenaLeaving = new List<(Zone Session, string Id)>();

        /// <summary>
        /// Revue Codex de la PR #372 : fait partir les combattants d'une manche finie, dès qu'ils sont là ; un départ refusé (file pleine) est
        /// retenté au tick suivant ; ceux qui sont tombés, déjà partis ou d'une autre session sont oubliés. Ils restent passagers.
        /// </summary>
        private void LeaveArenaFighters()
        {
            for (int i = _arenaLeaving.Count - 1; i >= 0; i--)
            {
                (Zone session, string id) = _arenaLeaving[i];
                if (!ReferenceEquals(session, Zone) || !Zone.Engine.CombatantIds.Contains(id)) { _arenaLeaving.RemoveAt(i); continue; }
                CombatantPresence v = Zone.Engine.PresenceOf(id);
                if (v.IsDead || v.HasLeft) { _arenaLeaving.RemoveAt(i); continue; }
                if (!v.IsPresent) continue;   // encore en route : il part à son arrivée
                try
                {
                    Zone.Leave(id);
                    _arenaLeaving.RemoveAt(i);
                }
                catch (Exception x) when (x is ArgumentException || x is InvalidOperationException) { }   // file pleine : nouvel essai au tick suivant
            }
        }

        private void WinArena(ArenaRun run, long ms)
        {
            _arenaRun = null;
            ArenaChallenge c = run.Challenge;
            SavedArena before = _character.Arena;
            bool first = !before.HasCleared(c.Id);
            bool record = !first && before.BestOf(c.Id) is long best && ms < best;
            bool owed = false;
            long? paid = null;
            var notices = new List<ArenaNotice>();
            if (first)
            {
                if (GiveArenaReward(c.First, out long _) == ArenaRefusal.None) notices.Add(new ArenaNotice(ArenaNoticeKind.RewardGiven, c.Id));
                else
                {
                    owed = true;
                    notices.Add(new ArenaNotice(ArenaNoticeKind.RewardOwed, c.Id));
                }
                if (Narrative != null) Narrative.LearnQueued(c.Fact);
                else if (!_pendingFacts.Contains(c.Fact)) _pendingFacts.Add(c.Fact);
            }
            else if (!c.Again.IsEmpty && before.PaidOn(c.Id) != Day)
            {
                if (GiveArenaReward(c.Again, out long _) == ArenaRefusal.None)
                {
                    paid = Math.Min(SavedEvent.MaxDay, Day);
                    notices.Add(new ArenaNotice(ArenaNoticeKind.DailyReward, c.Id));
                }
                else notices.Add(new ArenaNotice(ArenaNoticeKind.DailyBlocked, c.Id));
            }
            _character = _character.WithArena(_character.Arena.WithVictory(c.Id, ms, owed || _character.Arena.IsOwed(c.Id), paid));
            _queuedArena.Add(new ArenaNotice(ArenaNoticeKind.Victory, c.Id, c.Waves.Count, ms, first, record));
            _queuedArena.AddRange(notices);
            _collectionsDirty = true;   // les hauts faits de l'arène sont revus au tick suivant
        }

        /// <summary>Épreuves réussies du catalogue (grandeur des hauts faits).</summary>
        public int ArenaCleared(bool duelsOnly = false) =>
            _arena is ArenaBook book ? book.Challenges.Count(c => (!duelsOnly || c.Kind == ChallengeKind.Duel) && _character.Arena.HasCleared(c.Id)) : _character.Arena.Cleared.Count;
    }
}
