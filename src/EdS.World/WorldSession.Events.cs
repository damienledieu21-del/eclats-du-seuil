using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.World
{
    public sealed partial class WorldSession
    {
        /// <summary>Sous-lot V2.5 : événements du monde de la zone (null sans événement).</summary>
        private WorldEvents? _events;

        /// <summary>Relecture de la PR #107 : les événements de la session (tests : places réservées).</summary>
        internal WorldEvents? EventsRuntime => _events;

        /// <summary>Sous-lot V2.5 : annonces et faits des événements nés hors d'un tick (faille refermée), rendus au tick suivant.</summary>
        private readonly List<WorldEventNotice> _queuedNotices = new List<WorldEventNotice>();
        private readonly List<string> _eventFacts = new List<string>();

        private void OpenEvents()
        {
            // Sous-lot V2.28b (2c), décision de Damien du 14 novembre 2026 (« AAA », 3) : chaque événement joue dans le secteur de son lieu.
            if (Definition is { } zone && zone.Events.Count > 0 && InStoryZone)
                _events = new WorldEvents(zone, _storyZone ?? zone.Id, _host is null ? (Func<WorldEventDefinition, string?>?)null : e => _host.Map.OwnerOf(PlaceOf(e)));
        }

        /// <summary>Sous-lot V2.28b (2c) : lieu d'un événement : la place de sa première variante, sinon de sa première créature.</summary>
        internal static GroundVector PlaceOf(WorldEventDefinition e) => e.Groups[0].Position ?? e.Groups[0].Creatures[0].Position;

        /// <summary>Sous-lot V2.28b (2c) : session du secteur <paramref name="sector"/> (null : la session de la partie ; secteur fermé : null).</summary>
        private Zone? SessionOfSector(string? sector) => sector is null ? Zone : _host!.SectorZone(sector);

        /// <summary>Sous-lot V2.28b (2c) : formes de chefs à venir dans le secteur <paramref name="sector"/> (null : toutes).</summary>
        private int FormsIn(string? sector)
        {
            if (sector is null) return FormsToCome;
            int n = 0;
            foreach (BossFight f in _fights)
                if (f.Sector == sector && f.Session != null) n = checked(n + f.FormsToCome);
            return n;
        }

        /// <summary>Sous-lot V2.5 : événements suivis dans la session (annoncés, en cours, qui finissent), pour l'affichage.</summary>
        public IReadOnlyList<WorldEventView> WorldEvents => _events?.Views(Zone) ?? (IReadOnlyList<WorldEventView>)Array.Empty<WorldEventView>();

        /// <summary>Sous-lot V2.5 : registre des événements du personnage (sauvegarde v13).</summary>
        public IReadOnlyList<SavedEvent> EventRegistry => _character.Events;

        /// <summary>Sous-lot V2.5 : la créature <paramref name="combatant"/> vient d'un événement du monde.</summary>
        public bool IsEventCreature(string combatant) => _events?.Of(combatant) != null;

        /// <summary>Formes de chef encore à venir (places gardées).</summary>
        // Relecture indépendante de la PR #159 : comme ReservedIn, seulement les combats qui ont une session (pas un chef absent).
        private int FormsToCome => _fights.Where(f => f.Session != null).Sum(f => f.FormsToCome);

        /// <summary>
        /// Revue Codex de la PR #107 (tour 2) : places de combattants gardées pour des arrivées déjà décidées : les formes de chef à venir et
        /// les créatures d'événement réservées pas encore arrivées (<see cref="World.WorldEvents.PendingPlaces"/>). Une seule source : les
        /// populations la reçoivent, et les événements comptent les mêmes deux nombres (<see cref="World.WorldEvents.Fits"/>) ; aucune
        /// arrivée de population ne prend la place d'une créature d'événement réservée.
        /// </summary>
        internal int ReservedPlaces => checked(FormsToCome + (_events?.PendingPlaces ?? 0));

        /// <summary>
        /// Sous-lot V2.28b (2c) : places gardées dans la session du secteur <paramref name="sector"/> : formes à venir des chefs de ce secteur
        /// (combats en cours), et celles des événements du monde dans le secteur du personnage (une zone qui en a reste d'un seul secteur).
        /// Avec le seul secteur du cœur, exactement <see cref="ReservedPlaces"/>.
        /// </summary>
        private Func<string?, Zone?>? _sessionOf;
        private Func<string?, int>? _formsIn;

        internal int ReservedIn(string sector)
        {
            int forms = 0;
            foreach (BossFight f in _fights)
                if (f.Sector == sector && f.Session != null) forms = checked(forms + f.FormsToCome);
            return checked(forms + (_events?.PendingIn(sector) ?? 0));   // sous-lot V2.28b (2c) : les événements de ce secteur
        }

        private Population? PopulationOfCombatant(string combatant) => PopulationOf(combatant) ?? _events?.Of(combatant);

        internal Population PopulationFor(string creature) =>
            Definition?.PopulationOf(creature) ?? throw new InvalidOperationException($"Population « {creature} » absente de la zone.");

        /// <summary>
        /// Sous-lot V2.5 : conséquences visibles de l'événement <paramref name="eventId"/> : la dernière occurrence réglée pour le personnage
        /// a été manquée, et elle a fini il y a moins de <see cref="WorldEventDefinition.AftermathMinutes"/> minutes du monde (le hameau
        /// pillé : fumée, caisses brisées, villageois qui réparent). Recalculé du registre et du temps du monde.
        /// <para>V3.24.5 (revue Codex de la PR #409) : un incendie (sorte « fire ») peut être perdu avant sa fin prévue (cases perdues) : son
        /// champ noir se voit dès que l'échec est réglé au registre (au plus tôt au départ du feu), jusqu'à la même borne (fin prévue +
        /// <see cref="WorldEventDefinition.AftermathMinutes"/>) : au moins trois jours du monde, sans rien de plus dans la sauvegarde (l'issue
        /// et le jour de l'occurrence y sont déjà).</para>
        /// </summary>
        public bool Aftermath(string eventId)
        {
            if (Definition?.EventOf(eventId) is not WorldEventDefinition e || e.AftermathMinutes == 0 || !HasEventEntry(e)) return false;
            SavedEvent entry = EventEntry(e);
            if (entry.Outcome != EventOutcome.Lost) return false;
            if (!(WorldEventSchedule.OnDay(Definition!.Id, _storyZone ?? Definition.Id, e, entry.Last) is EventOccurrence o)) return false;
            long now = WorldEventSchedule.Absolute(Zone.Time);
            long from = e.Kind == WorldEventKind.Fire ? o.StartAt : o.EndAt;
            return now >= from && now < checked(o.EndAt + e.AftermathMinutes);
        }

        /// <summary>
        /// Sous-lot V2.5 : referme la faille ouverte de l'événement <paramref name="eventId"/> (voir <see cref="World.WorldEvents.CloseRift"/>) ;
        /// la réussite et sa récompense sont annoncées au tick suivant. Refus atomique.
        /// </summary>
        public RiftRefusal CloseRift(string eventId)
        {
            if (_events is null) return RiftRefusal.NoRift;
            // Sous-lot V2.28b (2c) : la faille se referme dans la session du secteur de son événement, où doit être le personnage.
            if (_events.SectorOf(eventId ?? throw new ArgumentNullException(nameof(eventId))) is string sector && !ReferenceEquals(_host!.SectorZone(sector), Zone))
                return _events.RiftOpenAnywhere(eventId) ? RiftRefusal.TooFar : RiftRefusal.NoRift;
            var notices = new List<WorldEventNotice>();
            RiftRefusal refusal = _events.CloseRift(this, Zone, eventId ?? throw new ArgumentNullException(nameof(eventId)), CombatantId, notices);
            _queuedNotices.AddRange(notices);
            return refusal;
        }

        internal bool HasEventEntry(WorldEventDefinition e) => _character.Events.Any(x => x.Id == WorldEventSchedule.RegistryKey(Definition!.Id, e.Id));

        /// <summary>Ligne du registre de l'événement (une ligne vide s'il n'en a pas encore).</summary>
        internal SavedEvent EventEntry(WorldEventDefinition e)
        {
            string key = WorldEventSchedule.RegistryKey(Definition!.Id, e.Id);
            return _character.Events.FirstOrDefault(x => x.Id == key) ?? new SavedEvent(key, 0, 0, -1, EventOutcome.None);
        }

        /// <summary>Relecture de la PR #107 : le registre a une ligne pour l'événement, ou la place d'en ajouter une.</summary>
        internal bool HasEventRoom(WorldEventDefinition e) => HasEventEntry(e) || _character.Events.Count < SavedEvent.MaxEntries;

        /// <summary>Écrit la ligne du registre ; faux, sans rien changer, si le registre est plein (borne technique).</summary>
        internal bool SetEventEntry(WorldEventDefinition e, SavedEvent entry)
        {
            if (!HasEventRoom(e)) return false;
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != entry.Id).Concat(new[] { entry }));
            return true;
        }

        /// <summary>
        /// Règle l'occurrence <paramref name="o"/> pour le personnage, une seule fois (rien si son jour est déjà réglé) : compteurs, issue,
        /// faits ; à la première réussite, la récompense (ou, sac plein, elle est due) ; aux suivantes, les remerciements seulement.
        /// </summary>
        internal void SettleEvent(WorldEventDefinition e, EventOccurrence o, EventOutcome outcome, WorldEventNoticeKind? lostKind, List<WorldEventNotice> notices)
        {
            SavedEvent entry = EventEntry(e);
            // Relecture de la PR #107 : réglée une seule fois, et seulement si le registre peut la garder : sinon rien (ni annonce, ni fait,
            // ni récompense), refus atomique.
            if (o.Day <= entry.Last || !HasEventRoom(e)) return;
            // Sous-lot V2.41.1 : une caravane attaquée pendant l'absence du joueur passe quand même si ses gardes l'emportent (tirage fixe par
            // occurrence) : réglée sans issue, ni pillage ni contrecoup. Décision de Damien du 21 novembre 2026 : le joueur présent qui perd
            // (bandits encore debout à la fin) la laisse piller, sans tirage.
            if (outcome == EventOutcome.Lost && lostKind == WorldEventNoticeKind.Missed && e.Kind == WorldEventKind.Caravan
                && CaravanSchedule.GuardsHold(Definition!.Id, e, o))
            {
                outcome = EventOutcome.None;
                lostKind = WorldEventNoticeKind.Escaped;
            }
            bool first = outcome == EventOutcome.Won && entry.Won == 0;
            long won = outcome == EventOutcome.Won ? Math.Min(SavedEvent.MaxCount, checked(entry.Won + 1)) : entry.Won;
            long lost = outcome == EventOutcome.Lost ? Math.Min(SavedEvent.MaxCount, checked(entry.Lost + 1)) : entry.Lost;
            // Revue Codex de la PR #240 (sauvegarde v30) : le jour du dernier échec est gardé à part (contrecoup d'un pillage sur ses jours).
            long day = Math.Min(SavedEvent.MaxDay, o.Day);
            // Sous-lot V2.41.3 : un nouveau pillage remet les coffres au fort (quête de reprise de ce pillage, à zéro).
            if (!SetEventEntry(e, new SavedEvent(entry.Id, won, lost, day, outcome, entry.Owed || first, outcome == EventOutcome.Lost ? day : entry.LostDay,
                outcome == EventOutcome.Lost ? 0 : entry.Recovered, entry.RecoveredOnce))) return;
            if (lostKind == WorldEventNoticeKind.Escaped) notices.Add(new WorldEventNotice(WorldEventNoticeKind.Escaped, e.Id, o.Group.Id, o.Day));
            // Sous-lot V2.7 : la réputation suit l'issue (le hameau défendu, la faille refermée), une fois par occurrence réglée.
            if (outcome == EventOutcome.Won || outcome == EventOutcome.Lost) Narrative?.EventSettled(e.Id, outcome == EventOutcome.Won, lostKind == WorldEventNoticeKind.Missed);   // pendant l'absence : plus faible
            if (outcome == EventOutcome.Won)
            {
                notices.Add(new WorldEventNotice(WorldEventNoticeKind.Won, e.Id, o.Group.Id, o.Day));
                if (e.Reward?.Fact is string fact) _eventFacts.Add(fact);
                if (!first)
                {
                    notices.Add(new WorldEventNotice(WorldEventNoticeKind.Thanks, e.Id, o.Group.Id, o.Day));
                    // Sous-lot V2.41.1 : la prime d'une caravane sauvée, à chaque fois (si elle tient dans la bourse ; sinon rien).
                    if (e.Reward is { Bounty: > 0 } b && Coins.TryAdd(_character.Money, b.Bounty, out long purse))
                    {
                        _character = _character.WithMoney(purse);
                        notices.Add(new WorldEventNotice(WorldEventNoticeKind.Rewarded, e.Id, string.Empty, o.Day, 0, 0, b.Bounty, Array.Empty<(string, int)>()));
                    }
                }
                // La première récompense est donnée tout de suite si elle tient ; sinon elle reste due (owed) jusqu'à ce qu'elle tienne.
                else GiveEventReward(e, notices);   // sac plein : due, annoncée par le tick (WorldEvents.Step)
                // Sous-lot V2.6 : une faille refermée fait reculer la cicatrice qui est à sa place, et arrête les autres de grandir.
                if (e.Kind == WorldEventKind.Rift) ScarRecede(e, o.Group.Id, o.Day, notices);
            }
            else if (outcome == EventOutcome.Lost)
            {
                notices.Add(new WorldEventNotice(lostKind ?? WorldEventNoticeKind.Lost, e.Id, o.Group.Id, o.Day));
                if (e.LostFact is string fact) _eventFacts.Add(fact);
                RecoveryOpened(e, o, notices);   // sous-lot V2.41.3 : quête de reprise au fort
                // Sous-lot V2.6 : une faille restée ouverte laisse une cicatrice (ou creuse celle qui est déjà là).
                if (e.Kind == WorldEventKind.Rift) ScarFromLost(e, o, notices);
            }
        }

        /// <summary>
        /// Donne la récompense due de l'événement <paramref name="e"/>, en entier ou pas du tout (objets dans le sac, pièces dans la bourse,
        /// expérience sous le plafond) : réservé sur une copie de l'inventaire avant toute mutation. Faux, sans rien changer, si elle ne tient pas.
        /// </summary>
        internal bool GiveEventReward(WorldEventDefinition e, List<WorldEventNotice> notices)
        {
            SavedEvent entry = EventEntry(e);
            if (!entry.Owed || !(e.Reward is WorldEventReward r)) return false;
            Inventory trial = Inventory.Clone();
            foreach ((string item, int count) in r.Items)
                if (trial.Add(item, count) != InventoryRefusal.None) return false;
            if (!Coins.TryAdd(_character.Money, r.Money, out long money)) return false;
            long xp = Math.Min(SaveValidator.MaxXp, checked(_character.Xp + r.Xp));
            long gained = xp - _character.Xp;
            Inventory.CopyFrom(trial);
            _character = _character.WithMoney(money).WithXp(xp);
            SetEventEntry(e, new SavedEvent(entry.Id, entry.Won, entry.Lost, entry.Last, entry.Outcome, lostDay: entry.LostDay, recovered: entry.Recovered, recoveredOnce: entry.RecoveredOnce));
            notices.Add(new WorldEventNotice(WorldEventNoticeKind.Rewarded, e.Id, string.Empty, entry.Last, 0, gained, r.Money, r.Items));
            return true;
        }

        /// <summary>Après les populations : événements du monde, puis faits appris (avant l'histoire du tick).</summary>
        private IReadOnlyList<WorldEventNotice> StepEvents(List<StoryEvent> story)
        {
            var notices = new List<WorldEventNotice>(_queuedNotices);
            _queuedNotices.Clear();
            if (_events != null) notices.AddRange(_host is null ? _events.Step(this, Zone, FormsToCome) : _events.Step(this, Zone, _sessionOf ??= SessionOfSector, _formsIn ??= FormsIn));
            if (_events != null) StepScars(notices);   // sous-lot V2.6 : paliers gagnés avec les jours, fait « profonde »
            StepFire(notices);   // V3.24.5 : l'incendie d'un champ (sans créature, suivi à part)
            foreach (string fact in _eventFacts)
                if (Narrative != null) Narrative.Learn(fact, story);
                else if (!_pendingFacts.Contains(fact)) _pendingFacts.Add(fact);
            _eventFacts.Clear();
            return notices;
        }

        /// <summary>Sous-lot V2.5 : place de refuge du PNJ pendant une attaque, ou null.</summary>
        private GroundVector? RefugeOf(string npc) => _events?.RefugeOf(npc);
    
        /// <summary>
        /// V3.24.2 (zones en schéma 20) : l'événement <paramref name="e"/> peut avoir lieu pour ce personnage : il connaît tous ses faits et
        /// aucun de ses faits refusés (sans histoire en jeu : seulement un événement sans condition).
        /// </summary>
        public bool EventAllowed(WorldEventDefinition e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            for (int i = 0; i < e.Facts.Count; i++) if (!KnowsEventFact(e.Facts[i])) return false;
            for (int i = 0; i < e.NotFacts.Count; i++) if (KnowsEventFact(e.NotFacts[i])) return false;
            return true;
        }

        /// <summary>V3.24.2 : le personnage connaît le fait <paramref name="fact"/> (histoire en jeu, ou faits gardés sans elle).</summary>
        public bool KnowsEventFact(string fact) =>
            Narrative != null ? Narrative.Knows(fact) : _character.Story.Facts.Contains(fact) || _pendingFacts.Contains(fact);
}
}
