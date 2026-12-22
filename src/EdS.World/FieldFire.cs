using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026 ; règles et valeurs proposées par Claude) : un champ qui
    /// brûle, état de la partie (jamais dans le moteur de combat ni dans la sauvegarde : le registre des événements garde l'issue). Le temps
    /// avance minute du monde par minute du monde (<see cref="AdvanceTo"/>), dans un ordre fixe : les cases en feu depuis
    /// <see cref="WorldEventFire.BurnMinutes"/> sont perdues ; toutes les <see cref="WorldEventFire.SpreadMinutes"/> minutes, le feu gagne une
    /// case de blé voisine d'une case en feu, tirée par un <see cref="Pcg32"/> sur la clé de l'occurrence et du pas
    /// (<c>zone.vallons/fire/incendie_champ/12/3</c>) ; toutes les <see cref="WorldEventFire.FarmerMinutes"/> minutes, les fermiers éteignent
    /// la première case en feu. Le joueur puise un seau, le jette sur une case en feu ou fauche une case de blé voisine du feu. L'issue : le
    /// feu éteint avec moins de <see cref="WorldEventFire.LostCells"/> cases perdues, réussi ; ces cases perdues, ou le feu encore là à la
    /// fin, manqué. Déterministe : la même occurrence et les mêmes gestes donnent toujours le même champ.
    /// </summary>
    public sealed class FieldFire
    {
        private readonly FireCellState[] _cells;
        private readonly long[] _ignited;
        private readonly string _zone;

        public WorldEventDefinition Event { get; }
        public WorldEventFire Field { get; }
        public EventOccurrence Occurrence { get; }

        /// <summary>Dernière minute absolue du monde jouée.</summary>
        public long Minute { get; private set; }

        /// <summary>Le joueur porte un seau plein.</summary>
        public bool Bucket { get; private set; }

        /// <summary>La case que le dernier seau du joueur a éteinte (-1 : aucun jeté) ; jamais une case éteinte par les fermiers. Affichage seulement.</summary>
        public int LastThrown { get; private set; } = -1;

        /// <summary>Issue (réussi ou manqué) dès que le feu est éteint ou perdu ; null tant qu'il brûle.</summary>
        public EventOutcome? Outcome { get; private set; }

        /// <summary>
        /// Le joueur a fait au moins un geste (seau jeté, case fauchée) : il était là pour de bon. Relecture indépendante de la PR #409 : sans
        /// geste, un feu éteint l'est par les fermiers (<see cref="Settlement"/>).
        /// </summary>
        public bool Helped { get; private set; }

        /// <summary>
        /// Relecture indépendante de la PR #409 : comment se règle une issue jouée dans la partie : <b>réussi</b> seulement si le joueur a fait
        /// au moins un geste (récompense, remerciements) ; éteint sans geste du joueur : les fermiers l'ont éteint sans lui (sans issue, sans
        /// récompense, annonce « passée ») ; manqué : manqué, le joueur présent dans la zone.
        /// </summary>
        public static (EventOutcome Outcome, WorldEventNoticeKind? Notice) Settlement(EventOutcome outcome, bool helped) => outcome switch
        {
            EventOutcome.Won when helped => (EventOutcome.Won, null),
            EventOutcome.Won => (EventOutcome.None, WorldEventNoticeKind.Escaped),
            EventOutcome.Lost => (EventOutcome.Lost, WorldEventNoticeKind.Lost),
            _ => (EventOutcome.None, null),
        };

        public FieldFire(string zone, WorldEventDefinition e, EventOccurrence occurrence)
        {
            _zone = zone ?? throw new ArgumentNullException(nameof(zone));
            Event = e ?? throw new ArgumentNullException(nameof(e));
            Occurrence = occurrence ?? throw new ArgumentNullException(nameof(occurrence));
            Field = e.Fire ?? throw new ArgumentException("Événement sans champ qui brûle.", nameof(e));
            _cells = new FireCellState[Field.Cells];
            _ignited = new long[Field.Cells];
            int start = occurrence.Group.Position is EdS.Domain.Space.GroundVector at ? Field.CellAt(at) : 0;
            if (start < 0) start = 0;
            _cells[start] = FireCellState.Burning;
            _ignited[start] = occurrence.StartAt;
            Minute = occurrence.StartAt;
        }

        public int Cells => _cells.Length;

        public FireCellState CellState(int index) => _cells[index];

        /// <summary>Minute absolue du monde où la case <paramref name="index"/> a pris feu (0 : jamais) ; affichage seulement (depuis quand elle brûle).</summary>
        public long IgnitedAt(int index) => _ignited[index];

        public int Count(FireCellState state)
        {
            int n = 0;
            foreach (FireCellState c in _cells) if (c == state) n++;
            return n;
        }

        /// <summary>Clé du tirage du pas <paramref name="step"/> de l'occurrence (la case que le feu gagne).</summary>
        public static string StepKey(string zone, string eventId, long day, long step) =>
            zone + "/fire/" + eventId + "/" + day.ToString(CultureInfo.InvariantCulture) + "/" + step.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Sans le joueur dans la zone, les fermiers sauvent seuls le champ de l'occurrence <paramref name="o"/> (tirage fixe :
        /// <see cref="WorldEventFire.FarmersPercent"/> fois sur cent).
        /// </summary>
        public static bool FarmersSave(string zone, WorldEventDefinition e, EventOccurrence o)
        {
            if (e?.Fire is null) throw new ArgumentException("Événement sans champ qui brûle.", nameof(e));
            if (o is null) throw new ArgumentNullException(nameof(o));
            var random = new Pcg32(Loot.Fnv1a(StepKey(zone, e.Id, o.Day, -1) + "/farmers"), Loot.Fnv1a("fire:" + e.Id));
            return random.NextBounded(100) < (uint)e.Fire.FarmersPercent;
        }

        /// <summary>Joue les minutes du monde jusqu'à <paramref name="minute"/> (au plus jusqu'à la fin de l'occurrence) ; rien une fois l'issue connue.</summary>
        public void AdvanceTo(long minute)
        {
            long until = Math.Min(minute, Occurrence.EndAt);
            while (Outcome is null && Minute < until)
            {
                Minute = checked(Minute + 1);
                StepMinute(Minute);
            }
        }

        private void StepMinute(long m)
        {
            long elapsed = checked(m - Occurrence.StartAt);
            for (int i = 0; i < _cells.Length; i++)
                if (_cells[i] == FireCellState.Burning && checked(_ignited[i] + Field.BurnMinutes) <= m) _cells[i] = FireCellState.Burnt;
            if (elapsed % Field.SpreadMinutes == 0)
            {
                var candidates = new List<int>();
                for (int i = 0; i < _cells.Length; i++)
                    if (_cells[i] == FireCellState.Green && NextToFire(i)) candidates.Add(i);
                if (candidates.Count > 0)
                {
                    var random = new Pcg32(Loot.Fnv1a(StepKey(_zone, Event.Id, Occurrence.Day, elapsed / Field.SpreadMinutes)), Loot.Fnv1a("fire:" + Event.Id));
                    int pick = candidates[(int)random.NextBounded((uint)candidates.Count)];
                    _cells[pick] = FireCellState.Burning;
                    _ignited[pick] = m;
                }
            }
            if (Field.FarmerMinutes > 0 && elapsed % Field.FarmerMinutes == 0)
                for (int i = 0; i < _cells.Length; i++)
                    if (_cells[i] == FireCellState.Burning)
                    {
                        _cells[i] = FireCellState.Doused;
                        break;
                    }
            Judge(m >= Occurrence.EndAt);
        }

        /// <summary>La case <paramref name="index"/> touche une case en feu.</summary>
        public bool NextToFire(int index)
        {
            foreach (int n in Field.Neighbours(index)) if (_cells[n] == FireCellState.Burning) return true;
            return false;
        }

        private void Judge(bool ended)
        {
            if (Outcome != null) return;
            int burnt = Count(FireCellState.Burnt), burning = Count(FireCellState.Burning);
            if (burnt >= Field.LostCells) Outcome = EventOutcome.Lost;
            else if (burning == 0) Outcome = EventOutcome.Won;
            else if (ended) Outcome = EventOutcome.Lost;
        }

        /// <summary>Puise un seau (le joueur est au puits, vérifié par la partie). Faux, sans rien changer, s'il en porte déjà un ou si c'est fini.</summary>
        internal bool Fill()
        {
            if (Outcome != null || Bucket) return false;
            Bucket = true;
            return true;
        }

        /// <summary>Jette le seau sur la case <paramref name="index"/> en feu : elle est éteinte. Faux, sans rien changer, sans seau ou case pas en feu.</summary>
        internal bool Douse(int index)
        {
            if (Outcome != null || !Bucket || index < 0 || index >= _cells.Length || _cells[index] != FireCellState.Burning) return false;
            _cells[index] = FireCellState.Doused;
            LastThrown = index;
            Bucket = false;
            Helped = true;
            Judge(false);
            return true;
        }

        /// <summary>Fauche la case de blé <paramref name="index"/> voisine du feu (coupe-feu). Faux, sans rien changer, sinon.</summary>
        internal bool Mow(int index)
        {
            if (Outcome != null || index < 0 || index >= _cells.Length || _cells[index] != FireCellState.Green || !NextToFire(index)) return false;
            _cells[index] = FireCellState.Cut;
            Helped = true;
            return true;
        }
    }
}
