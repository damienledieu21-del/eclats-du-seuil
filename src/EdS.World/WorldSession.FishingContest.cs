using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Fishing;
using EdS.Data.Saves;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>V3.23 : refus de la remise du prix du concours de pêche (un refus ne change rien).</summary>
    public enum ContestRefusal
    {
        None = 0,

        /// <summary>Pas de concours dans cette partie, ou pas de concours aujourd'hui.</summary>
        NoContest = 1,

        /// <summary>Le concours n'est pas fini (le juge donne les prix après l'heure de fin).</summary>
        NotOver = 2,

        /// <summary>Trop loin du juge.</summary>
        NotHere = 3,

        /// <summary>Le prix de ce concours est déjà donné.</summary>
        AlreadyClaimed = 4,

        /// <summary>Aucune prise au concours : pas de place.</summary>
        NoCatch = 5,

        /// <summary>Le sac ne peut pas recevoir le prix (ou la bourse est pleine) : rien n'est donné, on revient après avoir fait de la place.</summary>
        Full = 6,
    }

    /// <summary>V3.23 : une place du classement du concours de pêche.</summary>
    public sealed class FishingStanding
    {
        /// <summary>Clé du nom du pêcheur ; null pour le joueur.</summary>
        public string? Name { get; }
        public int Cm { get; }
        public bool IsPlayer => Name is null;

        internal FishingStanding(string? name, int cm)
        {
            Name = name;
            Cm = cm;
        }
    }

    /// <summary>
    /// V3.23 : le concours de pêche du jour, vu par le joueur : jour de concours ou non, en cours, fini, sa plus belle prise, le classement (une
    /// fois fini), sa place et son prix, et si le prix est déjà donné.
    /// </summary>
    public sealed class FishingContestView
    {
        public FishingContest Contest { get; }
        public long Day { get; }

        /// <summary>Aujourd'hui est un jour de concours.</summary>
        public bool Today { get; }

        /// <summary>Le concours bat son plein (jour et heures du concours).</summary>
        public bool Open { get; }

        /// <summary>Le concours du jour est fini (après l'heure de fin, le même jour).</summary>
        public bool Over { get; }

        /// <summary>Plus belle prise du joueur au concours du jour (cm), 0 sans prise.</summary>
        public int BestCm { get; }

        public bool Claimed { get; }

        /// <summary>Classement, de la plus belle prise à la plus petite (le joueur à égalité passe après les rivaux) ; vide avant la fin.</summary>
        public IReadOnlyList<FishingStanding> Standings { get; }

        /// <summary>Place du joueur (1 : premier), 0 sans prise ou avant la fin.</summary>
        public int Rank { get; }

        /// <summary>Prix de cette place, ou null (pas de prix au-delà des places primées).</summary>
        public FishingPrize? Prize => Rank >= 1 && Rank <= Contest.Prizes.Count ? Contest.Prizes[Rank - 1] : null;

        /// <summary>Prochain jour de concours (aujourd'hui s'il n'est pas fini).</summary>
        public long NextDay { get; }

        internal FishingContestView(FishingContest contest, long day, bool today, bool open, bool over, int bestCm, bool claimed,
            IReadOnlyList<FishingStanding> standings, int rank, long nextDay)
        {
            Contest = contest;
            Day = day;
            Today = today;
            Open = open;
            Over = over;
            BestCm = bestCm;
            Claimed = claimed;
            Standings = standings;
            Rank = rank;
            NextDay = nextDay;
        }
    }

    /// <summary>
    /// V3.23 (concours de pêche du lac ; proposition de Claude, valeurs à régler par Damien) : les jours de concours, de l'heure de début à
    /// l'heure de fin du monde, la plus belle prise faite à un poste du concours compte ; les pêcheurs rivaux tirent la leur (Pcg32 initialisé
    /// par la clé du concours : personnage, concours, jour du monde) ; après la fin, le juge donne le prix de la place, une seule fois. Aucun
    /// format ne change : la plus belle prise et le prix donné sont gardés dans une ligne du registre des événements de la sauvegarde
    /// (<c>zone.…/fishing.&lt;concours&gt;</c> : <c>last</c> le jour du concours, <c>won</c> la plus belle prise en cm, issue <c>won</c> une
    /// fois le prix donné). Registre plein : la prise n'est pas gardée (pas de place au concours).
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Clé de la ligne du registre du concours (« zone.…/fishing.… »).</summary>
        public string ContestKey(FishingContest contest) =>
            $"{(Definition?.Id ?? _storyZone)}/fishing.{(contest ?? throw new ArgumentNullException(nameof(contest))).Id}";

        private SavedEvent? ContestLine(FishingContest contest)
        {
            string key = ContestKey(contest);
            return _character.Events.FirstOrDefault(e => e.Id == key);
        }

        private bool ContestOpenNow(FishingContest c) =>
            c.IsContestDay(Zone.Time.Day) && Zone.Time.Minute >= c.FromMinute && Zone.Time.Minute < c.ToMinute;

        /// <summary>Une prise faite au poste <paramref name="spot"/> compte pour le concours en cours (la plus belle seulement).</summary>
        private void NoteContestCatch(FishingSpot spot, int cm)
        {
            if (!(_fishing?.Contest is FishingContest c) || !c.Spots.Contains(spot.Id) || !ContestOpenNow(c)) return;
            long day = Zone.Time.Day;
            if (day > SavedEvent.MaxDay || cm > SavedEvent.MaxCount) return;
            SavedEvent? line = ContestLine(c);
            if (line is null && _character.Events.Count >= SavedEvent.MaxEntries) return;   // registre plein : la prise ne compte pas
            if (line != null && line.Last == day && line.Won >= cm) return;
            var next = new SavedEvent(ContestKey(c), cm, 0, day, EventOutcome.None);
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != next.Id).Concat(new[] { next }));
        }

        /// <summary>Le concours de pêche vu aujourd'hui, ou null sans concours.</summary>
        public FishingContestView? FishingContestNow
        {
            get
            {
                if (!(_fishing?.Contest is FishingContest c)) return null;
                long day = Zone.Time.Day;
                int minute = Zone.Time.Minute;
                bool today = c.IsContestDay(day);
                bool open = today && minute >= c.FromMinute && minute < c.ToMinute;
                bool over = today && minute >= c.ToMinute;
                SavedEvent? line = ContestLine(c);
                bool mine = line != null && line.Last == day;
                int best = mine ? (int)line!.Won : 0;
                bool claimed = mine && line!.Outcome == EventOutcome.Won;
                IReadOnlyList<FishingStanding> standings = Array.Empty<FishingStanding>();
                int rank = 0;
                if (over)
                {
                    standings = Standings(c, day, best);
                    rank = best > 0 ? standings.TakeWhile(s => !s.IsPlayer).Count() + 1 : 0;
                }
                long next = today && !over ? day : NextContestDay(c, day + 1);
                return new FishingContestView(c, day, today, open, over, best, claimed, standings, rank, next);
            }
        }

        private static long NextContestDay(FishingContest c, long from)
        {
            long r = from % c.EveryDays;
            return checked(from + (c.Day - r + c.EveryDays) % c.EveryDays);
        }

        /// <summary>
        /// Classement du concours du jour <paramref name="day"/> : les rivaux (tirés par la clé du concours) et le joueur s'il a pris quelque
        /// chose ; à égalité, le rival passe devant.
        /// </summary>
        private IReadOnlyList<FishingStanding> Standings(FishingContest c, long day, int best)
        {
            var random = new Pcg32(Loot.Fnv1a($"fishing.contest:{_character.Id}:{c.Id}:{day}"), Loot.Fnv1a("fishing.contest"));
            var list = new List<FishingStanding>();
            foreach (FishingRival rival in c.Rivals)
                list.Add(new FishingStanding(rival.Name, rival.MinCm + (int)random.NextBounded((uint)(rival.MaxCm - rival.MinCm + 1))));
            // Tri stable : à taille égale, l'ordre des données (les rivaux avant le joueur, ajouté en dernier).
            if (best > 0) list.Add(new FishingStanding(null, best));
            return list.Select((s, k) => (s, k)).OrderByDescending(x => x.s.Cm).ThenBy(x => x.k).Select(x => x.s).ToList();
        }

        /// <summary>Le personnage est à portée du juge du concours (deux fois la distance d'un poste).</summary>
        public bool NearContestJudge => _fishing?.Contest is FishingContest c && ((INarrativeWorld)this).PlayerPosition is GroundVector p
            && !ZonePopulations.Beyond(p, Fixed.Zero, c.Judge, Fixed.Zero, Fixed.FromRaw(checked(_fishing.Range.Raw * 2)));

        /// <summary>
        /// Demande le prix du concours du jour au juge : après la fin, à portée du juge, une seule fois, avec une prise au concours. Une place
        /// sans prix est aussi réglée (le juge annonce la place). Tout ou rien : un objet qui ne rentre pas, ou une bourse pleine, et rien n'est
        /// donné. Rend la vue du concours après la remise.
        /// </summary>
        public ContestRefusal ClaimContest(out FishingContestView? view)
        {
            view = FishingContestNow;
            if (view is null || !view.Today) return ContestRefusal.NoContest;
            if (!view.Over) return ContestRefusal.NotOver;
            if (!NearContestJudge) return ContestRefusal.NotHere;
            if (view.Claimed) return ContestRefusal.AlreadyClaimed;
            if (view.BestCm <= 0) return ContestRefusal.NoCatch;
            FishingPrize? prize = view.Prize;
            long purse = _character.Money;
            if (prize != null && prize.Money > 0 && !Coins.TryAdd(_character.Money, prize.Money, out purse)) return ContestRefusal.Full;
            // Revue Codex de la PR #369 (P1) : tout le prix est essayé sur une copie du sac ; il n'est appliqué que si tout tient (un retrait
            // après un ajout refusé ne remettait pas les piles comme avant).
            if (prize != null && prize.Items.Count > 0)
            {
                Inventory trial = Inventory.Clone();
                foreach (KeyValuePair<string, int> item in prize.Items)
                    if (trial.Add(item.Key, item.Value) != InventoryRefusal.None) return ContestRefusal.Full;
                Inventory.CopyFrom(trial);
            }
            SavedEvent line = ContestLine(view.Contest)!;
            var done = new SavedEvent(line.Id, line.Won, line.Lost, line.Last, EventOutcome.Won);
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != done.Id).Concat(new[] { done })).WithMoney(purse);
            view = FishingContestNow;
            return ContestRefusal.None;
        }
    }
}
