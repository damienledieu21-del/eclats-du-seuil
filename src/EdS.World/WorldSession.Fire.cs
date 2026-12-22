using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>V3.24.5 : ce que fait la touche d'action au champ qui brûle.</summary>
    public enum FireAction
    {
        /// <summary>Puiser un seau au puits.</summary>
        Fill = 0,

        /// <summary>Jeter le seau sur une case en feu.</summary>
        Douse = 1,

        /// <summary>Faucher une case de blé voisine du feu (coupe-feu).</summary>
        Mow = 2,
    }

    /// <summary>V3.24.5 : refus d'un geste au champ qui brûle (refus atomique : rien ne change).</summary>
    public enum FireRefusal
    {
        None = 0,

        /// <summary>Aucun champ en feu dans la partie.</summary>
        NoFire = 1,

        /// <summary>Ni puits, ni case en feu, ni blé à faucher à portée.</summary>
        TooFar = 2,

        /// <summary>Une case en feu à portée, mais pas de seau : aller au puits.</summary>
        NoBucket = 3,

        /// <summary>Au puits avec un seau déjà plein.</summary>
        BucketFull = 4,

        /// <summary>Personnage vaincu ou absent de la session.</summary>
        Unable = 5,
    }

    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026) : l'incendie d'un champ dans la partie. L'occurrence vient
    /// du calendrier des événements (<see cref="WorldEventSchedule"/> : chance, jour, heure, temps clair au départ), et n'a lieu qu'aux saisons
    /// du champ (date réelle fournie par l'hôte ; sans date : jamais), pour un personnage du niveau voulu et qui remplit ses conditions de faits.
    /// Dehors, dans la zone de l'histoire, le feu vit dans la partie (<see cref="FieldFire"/>) ; arrivé en cours, il est rejoué depuis son départ,
    /// les fermiers seuls. Sans le joueur (une occurrence finie qu'aucune partie n'a suivie), les fermiers le sauvent seuls
    /// <see cref="WorldEventFire.FarmersPercent"/> fois sur cent : réglée sans issue (« Escaped ») ; sinon manquée pendant l'absence. Le
    /// registre des événements garde l'issue (sauvegarde inchangée) : récompense une fois, remerciements ensuite ; manqué : le champ brûlé
    /// se voit (<see cref="Aftermath"/>) et la farine coûte plus cher (contrecoup du marché, <c>merchants.json</c>). Rien du joueur n'est
    /// jamais détruit.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>V3.24.5 : portée du puits (m).</summary>
        public static readonly Fixed WellReach = Fixed.FromInt(3);

        /// <summary>V3.24.5 : portée d'une case au-delà de son demi-côté (m).</summary>
        public static readonly Fixed CellReachMargin = Fixed.FromRatio(3, 2);

        private FieldFire? _fire;
        private bool _fireOpened;
        private readonly HashSet<string> _fireTried = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _fireAnnounced = new HashSet<string>(StringComparer.Ordinal);
        private bool _fireWaitingSaid;
        private long _fireMinute = -1;

        /// <summary>V3.24.5 : le champ qui brûle en ce moment dans la partie, ou null.</summary>
        public FieldFire? FieldFireNow => _fire;

        /// <summary>V3.24.5 : l'incendie de la zone (le premier événement « fire »), ou null.</summary>
        public WorldEventDefinition? FireEvent => Definition?.Events.FirstOrDefault(e => e.Kind == WorldEventKind.Fire);

        /// <summary>
        /// V3.24.5 : le jour du monde <paramref name="day"/> est dans une saison de l'incendie <paramref name="e"/> (date réelle de ce jour,
        /// projetée de la date fournie par l'hôte ; sans date : non).
        /// </summary>
        public bool FireSeasonOn(WorldEventDefinition e, long day) =>
            e?.Fire is WorldEventFire f && CivilDateOfDay(day) is CivilDate d && f.Seasons.Contains(SeasonCalendar.Id(SeasonCalendar.SeasonOf(d)));

        private bool FireFor(WorldEventDefinition e, EventOccurrence o) => FireSeasonOn(e, o.Day) && Level >= e.MinLevel && EventAllowed(e);

        /// <summary>Après les autres événements : l'incendie (sorte « fire »), ses annonces et son issue.</summary>
        private void StepFire(List<WorldEventNotice> notices)
        {
            if (!(Definition is ZoneDefinition zone) || zone.Indoor || !InStoryZone || !(FireEvent is WorldEventDefinition e)) return;
            long now = WorldEventSchedule.Absolute(Zone.Time);
            string weatherZone = _storyZone ?? zone.Id;
            if (!_fireOpened)
            {
                _fireOpened = true;
                EventOccurrence? last = WorldEventSchedule.LastEnded(zone.Id, weatherZone, e, now);
                if (!HasEventEntry(e)) SetEventEntry(e, new SavedEvent(WorldEventSchedule.RegistryKey(zone.Id, e.Id), 0, 0, last?.Day ?? -1, EventOutcome.None));
                else if (last != null && last.Day > EventEntry(e).Last && FireSeasonOn(e, last.Day)) SettleAbsent(e, last, notices);
            }
            if (_fire is FieldFire run)
            {
                run.AdvanceTo(now);
                if (run.Outcome is EventOutcome outcome)
                {
                    _fire = null;
                    // Relecture indépendante de la PR #409 : réussi grâce au joueur seulement s'il a fait au moins un geste ; sinon les fermiers
                    // l'ont éteint sans lui (réglé sans issue, sans récompense).
                    (EventOutcome settled, WorldEventNoticeKind? kind) = FieldFire.Settlement(outcome, run.Helped);
                    SettleEvent(e, run.Occurrence, settled, kind, notices);
                }
            }
            else if (now != _fireMinute)   // une fois par minute du monde, comme les autres événements
                foreach (EventOccurrence o in WorldEventSchedule.AllAround(zone.Id, weatherZone, e, now))
                {
                    string key = e.Id + "/" + o.Day;
                    if (o.Day <= EventEntry(e).Last || _fireTried.Contains(key)) continue;
                    if (!FireFor(e, o))
                    {
                        // Hors saison, sans date, sous le niveau ou sans les faits : l'occurrence n'a pas lieu pour ce personnage. Revue Codex de
                        // la PR #409 (P2) : dès qu'elle prend, elle est notée au registre sans issue, durablement (comme les autres événements,
                        // choix de Damien du 7 novembre 2026) : un rechargement plus tard, même au niveau voulu, ne la juge jamais « manquée ».
                        if (now >= o.StartAt)
                        {
                            _fireTried.Add(key);
                            SettleEvent(e, o, EventOutcome.None, null, notices);
                        }
                        continue;
                    }
                    if (now < o.StartAt)
                    {
                        if (_fireAnnounced.Add(key)) notices.Add(new WorldEventNotice(WorldEventNoticeKind.Announced, e.Id, o.Group.Id, o.Day));
                        continue;
                    }
                    _fireTried.Add(key);
                    var fire = new FieldFire(zone.Id, e, o);
                    fire.AdvanceTo(now);   // arrivé en cours : rejoué depuis le départ, les fermiers seuls
                    if (fire.Outcome != null) { SettleAbsent(e, o, notices); continue; }
                    _fire = fire;
                    notices.Add(new WorldEventNotice(WorldEventNoticeKind.Started, e.Id, o.Group.Id, o.Day));
                    break;
                }
            _fireMinute = now;
            // Récompense due (sac plein à la réussite) : donnée dès qu'elle tient.
            if (HasEventEntry(e) && EventEntry(e).Owed)
            {
                if (GiveEventReward(e, notices)) _fireWaitingSaid = false;
                else if (!_fireWaitingSaid)
                {
                    _fireWaitingSaid = true;
                    notices.Add(new WorldEventNotice(WorldEventNoticeKind.RewardWaiting, e.Id, string.Empty, EventEntry(e).Last));
                }
            }
        }

        /// <summary>Sans le joueur : les fermiers le sauvent seuls (tirage fixe : réglée sans issue), sinon manquée pendant l'absence.</summary>
        private void SettleAbsent(WorldEventDefinition e, EventOccurrence o, List<WorldEventNotice> notices)
        {
            if (!FireFor(e, o)) { SettleEvent(e, o, EventOutcome.None, null, notices); return; }
            if (FieldFire.FarmersSave(Definition!.Id, e, o)) SettleEvent(e, o, EventOutcome.None, WorldEventNoticeKind.Escaped, notices);
            else SettleEvent(e, o, EventOutcome.Lost, WorldEventNoticeKind.Missed, notices);
        }

        /// <summary>Essai du 21 décembre 2026 : le personnage porte un seau plein vers l'incendie en cours.</summary>
        public bool CarriesBucket => _fire is FieldFire carried && carried.Outcome is null && carried.Bucket && !IsDefeated;

        /// <summary>
        /// V3.24.5 (relecture indépendante de la PR #409) : un champ brûle, le joueur n'a pas de seau, n'est pas au puits, et une case en feu
        /// est à sa portée : la touche d'action dit d'aller au puits. Hors de ce cas et sans geste possible (<see cref="FireActionHere"/>), la
        /// touche sert au reste (portes, coffres, PNJ).
        /// </summary>
        public bool FireNeedsBucket =>
            _fire is FieldFire run && run.Outcome is null && !run.Bucket && !IsDefeated && ((INarrativeWorld)this).PlayerPosition is GroundVector at
            && !AtWell(run.Field, at) && NearestCell(run, at, FireCellState.Burning, false) >= 0;

        /// <summary>V3.24.5 : ce que ferait la touche d'action au champ qui brûle maintenant (puits, case en feu, blé à faucher), ou null.</summary>
        public FireAction? FireActionHere => FireTarget(out _);

        private static bool AtWell(WorldEventFire f, GroundVector at)
        {
            long reach = checked(WellReach.Raw * WellReach.Raw);
            for (int i = 0; i < f.Wells.Count; i++)
            {
                GroundVector w = f.Wells[i];
                if (Planar.LengthSquared(checked(w.X.Raw - at.X.Raw), checked(w.Z.Raw - at.Z.Raw)) <= reach) return true;
            }
            return false;
        }

        /// <summary>Case à portée la plus proche dans l'état <paramref name="state"/> (et voisine du feu si <paramref name="nextToFire"/>), ou -1.</summary>
        private static int NearestCell(FieldFire run, GroundVector at, FireCellState state, bool nextToFire)
        {
            WorldEventFire f = run.Field;
            long reach = checked(f.Cell.Raw / 2 + CellReachMargin.Raw);
            long limit = checked(reach * reach);
            int best = -1;
            long bestD = long.MaxValue;
            for (int i = 0; i < run.Cells; i++)
            {
                if (run.CellState(i) != state || (nextToFire && !run.NextToFire(i))) continue;
                GroundVector c = f.CenterOf(i);
                long d = Planar.LengthSquared(checked(c.X.Raw - at.X.Raw), checked(c.Z.Raw - at.Z.Raw));
                if (d <= limit && d < bestD) { best = i; bestD = d; }
            }
            return best;
        }

        private FireAction? FireTarget(out int cell)
        {
            cell = -1;
            if (!(_fire is FieldFire run) || run.Outcome != null || IsDefeated || !(((INarrativeWorld)this).PlayerPosition is GroundVector at)) return null;
            if (run.Bucket && (cell = NearestCell(run, at, FireCellState.Burning, false)) >= 0) return FireAction.Douse;
            if (!run.Bucket && AtWell(run.Field, at)) return FireAction.Fill;
            if ((cell = NearestCell(run, at, FireCellState.Green, true)) >= 0) return FireAction.Mow;
            cell = -1;
            return null;
        }

        /// <summary>
        /// V3.24.5 : le geste au champ qui brûle (touche d'action) : jeter le seau sur la case en feu la plus proche, puiser au puits, ou faucher
        /// la case de blé voisine du feu la plus proche. Refus atomique ; sans geste, dit pourquoi (pas de seau près d'une case en feu, seau déjà
        /// plein au puits, trop loin). La réussite est réglée au tick suivant.
        /// </summary>
        public FireRefusal ActOnFire()
        {
            if (!(_fire is FieldFire run) || run.Outcome != null) return FireRefusal.NoFire;
            if (IsDefeated || !(((INarrativeWorld)this).PlayerPosition is GroundVector at)) return FireRefusal.Unable;
            switch (FireTarget(out int cell))
            {
                case FireAction.Douse: return run.Douse(cell) ? FireRefusal.None : FireRefusal.TooFar;
                case FireAction.Fill: return run.Fill() ? FireRefusal.None : FireRefusal.BucketFull;
                case FireAction.Mow: return run.Mow(cell) ? FireRefusal.None : FireRefusal.TooFar;
            }
            if (FireNeedsBucket) return FireRefusal.NoBucket;
            if (run.Bucket && AtWell(run.Field, at)) return FireRefusal.BucketFull;
            return FireRefusal.TooFar;
        }
    }
}
