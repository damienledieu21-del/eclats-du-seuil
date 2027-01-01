using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Fishing;
using EdS.Data.Saves;
using EdS.Domain.Space;
using EdS.Data.Rumors;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.23 : une ligne du carnet de pêche (une espèce de la pêche, prise ou non).</summary>
    public sealed class FishingNote
    {
        public string Item { get; }
        public string Name { get; }
        public long Count { get; }
        public int BestCm { get; }

        internal FishingNote(string item, string name, long count, int bestCm)
        {
            Item = item;
            Name = name;
            Count = count;
            BestCm = bestCm;
        }
    }

    /// <summary>
    /// V3.23 : le carnet de pêche tel que l'affiche Unity (calculé dans le cœur, testé sans Unity) : lancers et prises, chaque espèce de la pêche
    /// (prises, plus belle taille ; celles jamais prises aussi), les postes (et ceux de la glace), et le concours du lac.
    /// </summary>
    public sealed class FishingJournal
    {
        public long Casts { get; }
        public long Catches { get; }
        public IReadOnlyList<FishingNote> Notes { get; }

        /// <summary>Noms des postes, ceux de la glace marqués « l'hiver, sur la glace ».</summary>
        public IReadOnlyList<string> Spots { get; }

        /// <summary>Lignes du concours (prochain concours, en cours, classement), vide sans concours.</summary>
        public IReadOnlyList<string> Contest { get; }

        internal FishingJournal(long casts, long catches, IReadOnlyList<FishingNote> notes, IReadOnlyList<string> spots, IReadOnlyList<string> contest)
        {
            Casts = casts;
            Catches = catches;
            Notes = notes;
            Spots = spots;
            Contest = contest;
        }
    }

    /// <summary>V3.23 : où en est la ligne, pour l'affichage (canne, ligne et bouchon dans Unity).</summary>
    public enum FishingLineState
    {
        /// <summary>Aucune ligne à l'eau.</summary>
        None = 0,

        /// <summary>Ligne à l'eau, le bouchon flotte (on attend la touche).</summary>
        Waiting = 1,

        /// <summary>Ça mord : le bouchon plonge, il faut ferrer.</summary>
        Biting = 2,

        /// <summary>La touche est passée sans ferrer (le poisson a filé) : la ligne reste jusqu'au ferrage ou au départ.</summary>
        Missed = 3,
    }

    public sealed partial class AdventureSession
    {
        private long _contestOpenDay = -1, _contestOverDay = -1;

        /// <summary>V3.23 : la ligne du joueur (état et poste), pour la canne et le bouchon de Unity.</summary>
        public FishingLineState LineState
        {
            get
            {
                if (World.CastSpot is null) return FishingLineState.None;
                if (World.IsBiting) return FishingLineState.Biting;
                return World.BiteTick is long bite && World.Zone.WorldTick > bite ? FishingLineState.Missed : FishingLineState.Waiting;
            }
        }

        /// <summary>V3.23 : place du poste d'où la ligne est lancée (null sans ligne).</summary>
        public GroundVector? LineSpot => World.CastSpot?.Position;

        /// <summary>V3.23 : ticks du monde depuis le lancer (pour l'animation du lancer), 0 sans ligne.</summary>
        public long LineAgeTicks => World.CastSpot != null && World.BiteTick is long bite ? Math.Max(0, World.Zone.WorldTick - (bite - _castWaitTicks)) : 0;

        private long _castWaitTicks;

        /// <summary>V3.23 : un poste sur la glace et la glace fermée : on le dit (une fois par refus).</summary>
        private void SayClosedSpot() => Say("text.ui.fishing.closed");

        /// <summary>V3.23 : invite de la touche d'action pour la pêche (lancer, ferrer, ramener) ou le juge du concours ; null sinon.</summary>
        public string? FishingHint
        {
            get
            {
                // Relecture indépendante de la PR #369 : lue à chaque image ; calculée une fois par tick de la session (poste le plus proche,
                // classement du concours, texte formaté), comme l'indication de l'exploration.
                long tick = World.Zone.Engine.CurrentTick;
                if (!ReferenceEquals(_fishingHint.World, World) || _fishingHint.Tick != tick) _fishingHint = (World, tick, ComputeFishingHint());
                return _fishingHint.Hint;
            }
        }

        private (WorldSession? World, long Tick, string? Hint) _fishingHint;

        private string? ComputeFishingHint()
        {
            {
                if (World.CastSpot != null && World.CastInReach)
                    return Text(World.IsBiting ? "text.ui.fishing.hint.strike" : World.BitePassed ? "text.ui.fishing.hint.gone" : "text.ui.fishing.hint.wait");
                if (World.InStoryZone && World.NearContestJudge && World.FishingContestNow is FishingContestView c && c.Over && !c.Claimed && c.BestCm > 0)
                    return Text("text.ui.fishing.contest.judge");
                if (JudgeNote() is string note) return note;   // V3.23.10 : le juge parle aussi avant la fin, ou une fois le prix remis
                if (FishingSpotInReach is FishingSpot spot && NodeInReach is null)
                    return World.BaitInBag is string bait
                        ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.fishing.hint.cast"), Text(spot.Name), ItemName(bait), World.Inventory.Count(bait))
                        : Text("text.ui.fishing.hint.nobait");
                return null;
            }
        }

        /// <summary>
        /// V3.23.10 (essai en jeu du 15 décembre 2026 : aucun juge visible ni invite le jour du concours) : à la table du juge, le jour du
        /// concours, ce qu'il dit quand il n'y a pas de prix à demander (concours à venir ou en cours, prix déjà remis, aucune prise) ; null
        /// ailleurs, un autre jour, ou quand le prix attend (l'invite « F : prix du concours » passe avant).
        /// </summary>
        public string? JudgeNote()
        {
            if (!World.InStoryZone || !World.NearContestJudge || !(World.FishingContestNow is FishingContestView c) || !c.Today) return null;
            if (!c.Over)
                return Format("text.v32310.contest.judge_open", Clock(c.Contest.FromMinute), Clock(c.Contest.ToMinute));
            if (c.Claimed) return Text("text.v32310.contest.judge_claimed");
            return c.BestCm > 0 ? null : Text("text.v32310.contest.judge_nothing");
        }

        private static string Clock(int minute) =>
            (minute / 60).ToString("00", CultureInfo.InvariantCulture) + " h " + (minute % 60).ToString("00", CultureInfo.InvariantCulture);

        /// <summary>V3.23 : demande le prix au juge du concours (touche d'action à sa portée) ; un message dit la place et le prix, ou le refus.</summary>
        public bool ClaimFishingContest()
        {
            ContestRefusal refusal = World.ClaimContest(out FishingContestView? view);
            switch (refusal)
            {
                case ContestRefusal.None:
                    _dirty = true;
                    Happened(view!.Prize is null ? RumorMoment.LakeLost : RumorMoment.LakeWon, null);   // V3.30.1 : on en parlera
                    Say("text.ui.fishing.contest.rank", view!.Rank.ToString(CultureInfo.InvariantCulture), view.Standings.Count.ToString(CultureInfo.InvariantCulture),
                        view.BestCm.ToString(CultureInfo.InvariantCulture));
                    if (view.Prize is FishingPrize prize)
                        Say("text.ui.fishing.contest.prize", prize.Money.ToString(CultureInfo.InvariantCulture),
                            string.Concat(prize.Items.Select(i => ", " + i.Value.ToString(CultureInfo.InvariantCulture) + " × " + ItemName(i.Key))));
                    else Say("text.ui.fishing.contest.noprize");
                    return true;
                case ContestRefusal.NotOver:
                    Say("text.ui.fishing.contest.notover", (view!.Contest.ToMinute / 60).ToString(CultureInfo.InvariantCulture));
                    return false;
                case ContestRefusal.AlreadyClaimed: Say("text.ui.fishing.contest.claimed"); return false;
                case ContestRefusal.NoCatch: Say("text.ui.fishing.contest.nocatch"); return false;
                case ContestRefusal.Full: Say("text.ui.fishing.contest.full"); return false;
                default: return false;
            }
        }

        /// <summary>V3.23 : annonces du concours du lac (ouverture, fin), une fois par jour, dans la zone de l'histoire.</summary>
        private void AnnounceFishingContest()
        {
            if (!World.InStoryZone || !(World.FishingContestNow is FishingContestView c) || !c.Today) return;
            if (c.Open && _contestOpenDay != c.Day)
            {
                _contestOpenDay = c.Day;
                Say("text.ui.fishing.contest.open", (c.Contest.ToMinute / 60).ToString(CultureInfo.InvariantCulture));
            }
            if (c.Over && _contestOverDay != c.Day && _contestOpenDay == c.Day)
            {
                _contestOverDay = c.Day;
                Say("text.ui.fishing.contest.over");
            }
        }

        /// <summary>V3.23 : le carnet de pêche (null sans pêche).</summary>
        public FishingJournal? FishingNotes()
        {
            if (!(World.FishingBook is FishingBook book)) return null;
            SavedFishing f = World.Fishing;
            var notes = book.Fish.Select(k => f.Of(k.Item) is SavedCatch c
                ? new FishingNote(k.Item, ItemName(k.Item), c.Count, c.BestCm)
                : new FishingNote(k.Item, ItemName(k.Item), 0, 0)).ToList();
            var spots = book.Spots.Select(s => s.Passage is null ? Text(s.Name) : Text(s.Name) + " " + Text("text.ui.fishing.journal.ice")).ToList();
            var contest = new List<string>();
            if (World.FishingContestNow is FishingContestView v)
            {
                string from = (v.Contest.FromMinute / 60).ToString(CultureInfo.InvariantCulture), to = (v.Contest.ToMinute / 60).ToString(CultureInfo.InvariantCulture);
                if (v.Over)
                {
                    contest.Add(string.Format(CultureInfo.InvariantCulture, Text("text.ui.fishing.journal.contest.over"),
                        v.Rank > 0 ? v.Rank.ToString(CultureInfo.InvariantCulture) + " / " + v.Standings.Count.ToString(CultureInfo.InvariantCulture) : "—"));
                    for (int i = 0; i < v.Standings.Count; i++)
                    {
                        FishingStanding s = v.Standings[i];
                        contest.Add(string.Format(CultureInfo.InvariantCulture, Text("text.ui.fishing.journal.contest.place"), i + 1,
                            s.IsPlayer ? Text("text.ui.fishing.journal.contest.you") : Text(s.Name!), s.Cm));
                    }
                }
                else if (v.Today) contest.Add(string.Format(CultureInfo.InvariantCulture, Text("text.ui.fishing.journal.contest.today"), from, to, v.BestCm));
                if (!v.Today || v.Over)
                    contest.Add(string.Format(CultureInfo.InvariantCulture, Text("text.ui.fishing.journal.contest.next"), v.NextDay - v.Day, from, to));
            }
            return new FishingJournal(f.Casts, f.Log.Sum(c => c.Count), notes, spots, contest);
        }
    }
}
