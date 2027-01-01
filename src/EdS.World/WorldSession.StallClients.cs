using System;
using System.Collections.Generic;
using EdS.Data.Saves;
using EdS.Data.Stalls;

namespace EdS.World
{
    /// <summary>
    /// V3.30.0 (clients de l'étal qui négocient, décision de Damien du 1er janvier 2027) : en jeu, qui vient à l'étal et le marchandage. Un client servi
    /// en personne peut s'arrêter et proposer un prix (<see cref="StallHaggle"/>) ; le joueur répond par <see cref="AnswerStall"/>, commande vérifiée ici :
    /// le prix est toujours celui du moteur, un refus ne change rien, une offre ne sert qu'une fois. Sans réponse, si le joueur s'éloigne, s'il
    /// combat ou si la partie est sauvegardée, la vente se fait au prix affiché, exactement comme avant. Rien de la scène n'est sauvegardé ; seul
    /// le dernier passage d'un habitué l'est (<see cref="SavedStall.Regulars"/>). En ton absence, le commis vend comme avant, sans marchander.
    /// </summary>
    public sealed partial class WorldSession
    {
        private readonly Dictionary<string, (long Day, IReadOnlyList<StallVisitor> Visitors)> _stallVisitors =
            new Dictionary<string, (long, IReadOnlyList<StallVisitor>)>(StringComparer.Ordinal);

        private StallScene? _stallScene;
        private int _stallTicket;

        /// <summary>Le marchandage en cours (un seul à la fois : on ne tient qu'un étal), ou null.</summary>
        public StallScene? StallHaggle => _stallScene;

        /// <summary>Qui sont les clients d'aujourd'hui de <paramref name="stall"/>, dans l'ordre de leur venue ; vide sans clients qui négocient.</summary>
        public IReadOnlyList<StallVisitor> StallVisitors(ArtisanStall stall) => VisitorsOn(stall ?? throw new ArgumentNullException(nameof(stall)), WorldDay);

        private IReadOnlyList<StallVisitor> VisitorsOn(ArtisanStall stall, long day)
        {
            if (!(_stallsBook?.Clients is StallClientBook clients)) return Array.Empty<StallVisitor>();
            if (_stallVisitors.TryGetValue(stall.Id, out var cached) && cached.Day == day) return cached.Visitors;
            IReadOnlyList<StallVisitor> list = StallHaggleRules.Visitors(clients, stall, stall.Zone, day, CustomersOn(stall, day));
            _stallVisitors[stall.Id] = (day, list);
            return list;
        }

        /// <summary>Fête ou grand marché, et temps du jour, vus de l'étal (pour ce qu'en disent les clients).</summary>
        public StallCrowd StallCrowdToday
        {
            get
            {
                (_, bool market, bool festival, WeatherMood mood) = StallDay(WorldDay);
                return new StallCrowd(market || festival, mood, 0);
            }
        }

        private StallVisitor? VisitorOf(ArtisanStall stall, long day, int rank)
        {
            IReadOnlyList<StallVisitor> list = VisitorsOn(stall, day);
            return rank >= 0 && rank < list.Count ? list[rank] : null;
        }

        private static SavedStall Remember(SavedStall state, StallRegular who, string item, StallDeal deal) =>
            state.Regulars.Count >= SavedStalls.MaxRegulars && state.Regular(who.Id) is null ? state : state.WithRegular(new SavedRegular(who.Id, state.Day, item, deal));

        /// <summary>Un client arrive : s'il marchande et qu'on le sert en personne, la scène s'ouvre (il n'est pas encore passé) ; sinon il achète comme avant.</summary>
        private SavedStall Meet(ArtisanStall def, SavedStall state, StallCustomer customer, bool present)
        {
            if (present && _stallScene is null && _stallsBook?.Clients is StallClientBook clients && VisitorOf(def, state.Day, state.Served) is StallVisitor visitor
                && Pick(def, state, customer, true, out int index, out int count, out long unit))
            {
                SavedStallSlot slot = state.Slots[index];
                (_, bool market, bool festival, WeatherMood mood) = StallDay(state.Day);
                var crowd = new StallCrowd(market || festival, mood, CustomersOn(def, state.Day).Count - def.Demand.Base);
                bool fresh = slot.FreshDay == state.Day;
                StallScene? scene = StallHaggleRules.Open(clients, visitor, slot, fresh, count, checked(unit * count), def.DailyCap - state.Earned, crowd,
                    def.TierIndex(state.Reputation), state.Regular(visitor.Regular?.Id));
                if (scene != null)
                {
                    scene.Stall = def.Id;
                    scene.Day = state.Day;
                    scene.Tick = Zone.WorldTick;
                    scene.Until = Patience(clients);
                    scene.Ticket = ++_stallTicket;
                    _stallScene = scene;
                    StallNotice notice = Notice(StallNoticeKind.Haggle, def, slot.Item, slot.Quality, count, scene.Offer, 0);
                    notice.Visitor = visitor;
                    notice.Scene = scene;
                    return state;
                }
            }
            return Serve(def, state, customer, present);
        }

        private long Patience(StallClientBook clients) => checked(Zone.WorldTick + clients.Seconds * 1000L / Zone.Clock.TickMilliseconds);

        /// <summary>
        /// Au début du tick de l'échoppe : la scène de cet étal se finit au prix affiché si sa patience est passée, si le joueur ne tient plus l'étal,
        /// si la pièce n'y est plus (il en prend alors une autre, ou passe) ou si le jour a changé.
        /// </summary>
        private SavedStall StepStallScene(ArtisanStall def, SavedStall state, long today)
        {
            if (!(_stallScene is StallScene scene) || scene.Stall != def.Id) return state;
            if (state.Day == today && Zone.WorldTick < scene.Until && StillThere(def, state, scene, out _) && HoldsStall(def)) return state;
            return Settle(def, state, scene);
        }

        /// <summary>La même vente qu'avant : le client de la scène, en personne, au prix affiché.</summary>
        private SavedStall Settle(ArtisanStall def, SavedStall state, StallScene scene)
        {
            _stallScene = null;
            if (state.Day != scene.Day || !(Waiting(def, state, scene) is StallCustomer customer)) return state;
            int before = _stallNotices.Count;
            state = Serve(def, state, customer, true);
            for (int i = before; i < _stallNotices.Count; i++)
                if (_stallNotices[i].Kind == StallNoticeKind.Sale || _stallNotices[i].Kind == StallNoticeKind.Passed) _stallNotices[i].Scene = scene;
            return state;
        }

        /// <summary>Le client de la scène est toujours le suivant à passer.</summary>
        private StallCustomer? Waiting(ArtisanStall def, SavedStall state, StallScene scene)
        {
            IReadOnlyList<StallCustomer> customers = CustomersOn(def, state.Day);
            return state.Served < customers.Count && customers[state.Served].Index == scene.Visitor.Customer.Index ? customers[state.Served] : (StallCustomer?)null;
        }

        /// <summary>Les pièces de la scène sont toujours celles que prendrait ce client, au même prix affiché ; <paramref name="index"/> : leur case.</summary>
        private bool StillThere(ArtisanStall def, SavedStall state, StallScene scene, out int index)
        {
            index = -1;
            if (state.Day != scene.Day || !(Waiting(def, state, scene) is StallCustomer customer)) return false;
            return Pick(def, state, customer, true, out index, out int count, out long unit) && count == scene.Count && checked(unit * count) == scene.Posted
                && state.Slots[index].Item == scene.Item && state.Slots[index].Quality == scene.Quality && state.Slots[index].Signed == scene.Signed;
        }

        /// <summary>
        /// Répond au client qui marchande à l'étal <paramref name="stall"/>. <paramref name="ticket"/> : l'offre à laquelle on répond
        /// (<see cref="StallScene.Ticket"/>) ; <paramref name="counter"/> : le prix d'une contre-offre, au-dessus de son offre et au plus
        /// <see cref="StallScene.MaxCounter"/>. Tout est recalculé ici ; <paramref name="notice"/> : vendu, parti, ou sa dernière offre. Refus : rien ne change.
        /// </summary>
        public StallRefusal AnswerStall(string stall, int ticket, StallAnswer answer, long counter, out StallNotice? notice)
        {
            notice = null;
            StallRefusal refusal = Need(stall, true, out ArtisanStall? def, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            if (!(_stallScene is StallScene scene) || scene.Stall != def!.Id || scene.Ticket != ticket || !StillThere(def, state!, scene, out int index)) return StallRefusal.NoHaggle;
            if (answer < StallAnswer.Accept || answer > StallAnswer.Counter) return StallRefusal.NoHaggle;
            if (answer == StallAnswer.Counter && (scene.Last || counter <= scene.Offer || counter > scene.MaxCounter)) return StallRefusal.BadPrice;
            StallReply reply = StallHaggleRules.Reply(scene, answer, counter);
            switch (reply.Kind)
            {
                case StallReplyKind.LastOffer:
                    _stallScene = scene.With(reply.Copper, ++_stallTicket, Patience(_stallsBook!.Clients!));
                    notice = Notice(StallNoticeKind.Haggle, def, scene.Item, scene.Quality, scene.Count, reply.Copper, 0);
                    notice.Visitor = scene.Visitor;
                    notice.Scene = _stallScene;
                    return StallRefusal.None;
                case StallReplyKind.Left:
                    _stallScene = null;
                    SavedStall left = Passed(state!);
                    if (scene.Visitor.Regular is StallRegular known) left = Remember(left, known, scene.Item, StallDeal.Refused);
                    SetStall(left);
                    notice = Notice(StallNoticeKind.Left, def, scene.Item, scene.Quality, 0, 0, 0);
                    notice.Visitor = scene.Visitor;
                    notice.Scene = scene;
                    return StallRefusal.None;
                default:
                    if (!Sale(def, state!, index, scene.Count, reply.Copper, true, scene.Visitor, StallHaggleRules.DealOf(scene.Posted, reply.Copper), out SavedStall next, out long money)) return StallRefusal.PurseFull;
                    _stallScene = null;
                    int first = _stallNotices.Count;
                    SetStall(Sold(def, state!, next, money, index, scene.Count, reply.Copper, true, scene.Visitor, scene));
                    notice = _stallNotices[first];
                    return StallRefusal.None;
            }
        }

        /// <summary>Le client qui marchandait est servi tout de suite, au prix affiché (on hèle le suivant).</summary>
        private StallRefusal EndStallScene(out StallNotice? notice)
        {
            StallScene scene = _stallScene!;
            ArtisanStall def = _stallsBook!.Stall(scene.Stall)!;
            int before = _stallNotices.Count;
            SetStall(Settle(def, _character.Stalls.Of(def.Id)!, scene));
            notice = _stallNotices.Count > before ? _stallNotices[before] : null;
            return StallRefusal.None;
        }

        /// <summary>
        /// Relecture indépendante de la PR #452 : le jour tenu dû par une sauvegarde faite pendant un marchandage. Une vente en personne tient toujours le jour
        /// (<see cref="Sold"/>) : des pièces vendues en personne sans jour tenu ne viennent que de là. Compté une seule fois, au premier tick, avant que la
        /// journée ne tourne.
        /// </summary>
        private void HoldDaysDue(StallsBook book)
        {
            IReadOnlyList<SavedStall> rented = _character.Stalls.Rented;
            for (int i = 0; i < rented.Count; i++)
                if (rented[i].Sold > 0 && !rented[i].Held && book.Stall(rented[i].Id) is ArtisanStall def) SetStall(HoldDay(def, rented[i]));
        }

        /// <summary>
        /// La sauvegarde d'un marchandage en cours : <paramref name="character"/> tel que le client vient de payer le prix affiché, sans rien changer à la
        /// partie (la scène continue). Si c'est la première vente en personne du jour, le jour tenu reste dû : la partie rouverte le compte
        /// (<see cref="HoldDaysDue"/>).
        /// </summary>
        private SavedCharacter WithStallSceneSettled(SavedCharacter character)
        {
            StallScene scene = _stallScene!;
            if (!(_stallsBook?.Stall(scene.Stall) is ArtisanStall def) || !(character.Stalls.Of(def.Id) is SavedStall state) || state.Day != scene.Day
                || !(Waiting(def, state, scene) is StallCustomer customer)) return character;
            if (!Pick(def, state, customer, true, out int index, out int count, out long unit)
                || !Sale(def, state, index, count, checked(unit * count), true, scene.Visitor, StallDeal.Posted, out SavedStall next, out long money))
                return character.WithStalls(character.Stalls.With(Passed(state)));
            return character.WithMoney(money).WithStalls(character.Stalls.With(next));
        }
    }
}
