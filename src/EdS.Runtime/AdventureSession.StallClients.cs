using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.30.0 : la visite d'un client à l'étal, pour l'affichage : qui, depuis quand, ce qu'il dit, et quand son affaire est finie.</summary>
    public sealed class StallVisit
    {
        public string Stall { get; }

        /// <summary>Tick du monde où il arrive.</summary>
        public long Tick { get; }

        public StallClient Client { get; }

        /// <summary>Ce qu'il dit, guillemets compris, ou null ; et sa bulle, sur deux lignes si c'est long (la chaîne ne change qu'avec ses paroles).</summary>
        public string? Words { get; private set; }

        public string? Bubble { get; private set; }

        /// <summary>Son séjour devant la table (<see cref="StallClients.At(StallClient, StallPaths, double, StallStay)"/>).</summary>
        public StallStay Stay { get; internal set; }

        /// <summary>Il marchande encore.</summary>
        public bool Haggling => double.IsPositiveInfinity(Stay.Leaves);

        internal StallVisit(string stall, long tick, StallClient client, StallStay stay, string? words)
        {
            Stall = stall;
            Tick = tick;
            Client = client;
            Stay = stay;
            Say(words);
        }

        internal void Say(string? words)
        {
            Words = string.IsNullOrEmpty(words) ? null : "« " + words + " »";
            Bubble = Words is null ? null : StallTalk.Fold(Words);
        }
    }

    /// <summary>V3.30.0 : le marchandage tel que l'écran de l'étal le montre (textes prêts ; refait seulement quand l'offre ou ta contre-offre change).</summary>
    public sealed class StallHaggleView
    {
        /// <summary>« Ligier, le puisatier, la bourse serrée ».</summary>
        public string Title { get; internal set; } = string.Empty;

        /// <summary>Ce dont il se souvient, ou null ; et ce qu'il dit.</summary>
        public string? Memory { get; internal set; }

        public string Words { get; internal set; } = string.Empty;

        /// <summary>La pièce et son prix affiché ; son prix à lui ; ce que dit sa tête.</summary>
        public string Piece { get; internal set; } = string.Empty;

        public string Offer { get; internal set; } = string.Empty;
        public string Mood { get; internal set; } = string.Empty;

        public string Accept { get; internal set; } = string.Empty;
        public string Hold { get; internal set; } = string.Empty;

        /// <summary>« Proposer 13 », ou null : plus de contre-offre (une fois par client, et pas si le plafond du jour l'empêche).</summary>
        public string? Counter { get; internal set; }

        /// <summary>Ta contre-offre peut encore baisser, monter.</summary>
        public bool CanLower { get; internal set; }

        public bool CanRaise { get; internal set; }

        internal StallScene? Scene { get; set; }
        internal long Price { get; set; }
        internal long Lowest { get; set; }
        internal long Highest { get; set; }
        internal long Step { get; set; }
    }

    /// <summary>
    /// V3.30.0 (clients de l'étal qui négocient, décision de Damien du 1er janvier 2027) : les clients pour l'affichage : leur visite et leurs bulles, l'invite
    /// discrète, et la scène du marchandage dans l'écran de l'étal. Chaque réponse est une commande du moteur (<see cref="WorldSession.AnswerStall"/>) qui
    /// recalcule le prix ; fermer l'écran ou ne rien faire laisse le client payer le prix affiché.
    /// </summary>
    public sealed partial class AdventureSession
    {
        private StallTalk? _stallTalk;
        private StallHaggleView? _stallHaggle;
        private StallVisit? _stallHaggler;
        private (StallScene Scene, SavedStall Stall)? _stallHaggled;   // sa scène, et l'étal à son arrivée
        private StallAnswer? _stallAnswering;
        private string? _stallHint;
        private string? _stallMemory;

        private StallTalk Talk => _stallTalk ??= new StallTalk(Texts);

        /// <summary>V3.30.1 : d'où viennent les rumeurs que les clients glissent parfois (<see cref="IStallGossip"/>) : celles du joueur, si le catalogue en a ; null : aucune.</summary>
        public IStallGossip? StallGossip { get; set; }

        /// <summary>Le dernier mot du client et le compte (« Vendu : … »), montrés après la scène dans l'écran de l'étal ; null : rien à montrer.</summary>
        public (string Words, string Result)? StallOutcome { get; private set; }

        /// <summary>« Revenir à l'étal » : le dernier mot du client est lu.</summary>
        public void DismissStallOutcome() => StallOutcome = null;

        /// <summary>Le client qui marchande à l'étal ouvert, ou null.</summary>
        public StallHaggleView? StallHaggle
        {
            get
            {
                if (!(World?.StallHaggle is StallScene scene) || scene.Stall != StallOpen) return null;
                if (!ReferenceEquals(_stallHaggle?.Scene, scene)) _stallHaggle = HaggleView(scene);
                return _stallHaggle!;
            }
        }

        private StallHaggleView HaggleView(StallScene scene)
        {
            string temper = StallClientsValidator.Tempers[(int)scene.Visitor.Temper];
            var v = new StallHaggleView
            {
                Scene = scene,
                // Un passant n'a que son caractère pour nom ; un habitué a les deux.
                Title = scene.Visitor.Regular is null ? VisitorName(scene.Visitor, false)
                    : string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.title"), VisitorName(scene.Visitor, false), Text("text.v330.caractere." + temper)),
                Memory = scene.Last ? null : _stallMemory,
                Words = _stallHaggler?.Words ?? string.Empty,
                Piece = string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.piece"), PieceName(scene.Item, scene.Quality, scene.Signed), scene.Count, scene.Posted),
                Offer = string.Format(CultureInfo.InvariantCulture, Text(scene.Last ? "text.v330.clients.last" : "text.v330.clients.offer"), scene.Offer),
                Mood = Text("text.v330.clients.mood." + (scene.Mood == StallMood.Tight ? "tight" : scene.Mood == StallMood.Keen ? "keen" : "fair")),
                Accept = string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.accept"), scene.Offer),
                Hold = string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.hold"), scene.Posted),
                Lowest = scene.Offer + 1,
                Highest = scene.MaxCounter,
                Step = Math.Max(1, scene.Posted / 40),
            };
            if (scene.Last || v.Lowest > v.Highest) return v;
            // Pour commencer : à mi-chemin du prix affiché (ou de ce qu'il peut donner de plus).
            SetCounter(v, (scene.Offer + (scene.Gift ? scene.MaxCounter : scene.Posted) + 1) / 2);
            return v;
        }

        private void SetCounter(StallHaggleView v, long price)
        {
            v.Price = Math.Max(v.Lowest, Math.Min(v.Highest, price));
            v.Counter = string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.counter"), v.Price);
            v.CanLower = v.Price > v.Lowest;
            v.CanRaise = v.Price < v.Highest;
        }

        /// <summary>Ta contre-offre, un cran de moins ou de plus (<paramref name="way"/> : −1 ou 1).</summary>
        public void NudgeStallCounter(int way)
        {
            if (StallHaggle is StallHaggleView v && v.Counter != null) SetCounter(v, v.Price + Math.Sign(way) * v.Step);
        }

        /// <summary>
        /// Répond au client qui marchande : son prix, le prix affiché, ou ta contre-offre affichée. Faux, et le motif s'affiche, si le moteur refuse (rien n'a
        /// changé).
        /// </summary>
        public bool AnswerStall(StallAnswer answer)
        {
            if (!(StallHaggle is StallHaggleView v) || !(OpenStallDef is ArtisanStall s) || (answer == StallAnswer.Counter && v.Counter is null)) return false;
            StallRefusal refusal = World.AnswerStall(s.Id, v.Scene!.Ticket, answer, answer == StallAnswer.Counter ? v.Price : 0, out StallNotice? notice);
            bool ok = StallDone(refusal);
            _stallAnswering = answer;
            StallMessages(World);
            _stallAnswering = null;
            if (ok && notice != null && notice.Kind != StallNoticeKind.Haggle)
                StallOutcome = (_stallHaggler?.Words ?? string.Empty, notice.Kind == StallNoticeKind.Left ? Text("text.v330.clients.gone")
                    : string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.sold"), notice.Copper, notice.Scene!.Posted, notice.Reputation));
            return ok;
        }

        /// <summary>Touches 1 à 4 de l'écran de l'étal (0 à 3) : accepter, tenir le prix, proposer, laisser réfléchir (l'écran se referme).</summary>
        public void AnswerStallKey(int digit)
        {
            if (StallHaggle is null) return;
            if (digit >= 0 && digit <= 2) AnswerStall((StallAnswer)digit);
            else if (digit == 3) CloseStall();
        }

        /// <summary>L'invite de la touche d'action quand un client marchande à l'étal à portée, ou null.</summary>
        private string? StallClientHint => World.StallHaggle is StallScene scene && _stallHint != null && StallHere?.Id == scene.Stall ? _stallHint : null;

        /// <summary>« Pernelle, la lavandière » (<paramref name="shorter"/> : « Pernelle ») ou « Quelqu'un de pressé ».</summary>
        private string VisitorName(StallVisitor visitor, bool shorter)
        {
            string name = Text(visitor.Regular?.Name ?? "text.v330.passant." + StallClientsValidator.Tempers[(int)visitor.Temper]);
            int comma = shorter ? name.IndexOf(',') : -1;
            return comma > 0 ? name.Substring(0, comma) : name;
        }

        /// <summary>
        /// Une nouvelle d'un client qui a un caractère (<see cref="StallNotice.Visitor"/>) : sa visite, ses paroles, et l'annonce. Faux : la nouvelle s'annonce
        /// comme avant (commis, catalogue sans clients qui négocient).
        /// </summary>
        private bool VisitorNews(WorldSession world, StallNotice n)
        {
            if (!(n.Visitor is StallVisitor visitor)) return false;
            string temper = StallClientsValidator.Tempers[(int)visitor.Temper], piece = PieceName(n.Item ?? "", n.Quality, false), name = VisitorName(visitor, true);
            uint seed = visitor.Seed;
            bool met = n.Scene != null && _stallHaggler != null && _stallHaggler.Haggling && _stallHaggler.Tick == n.Scene.Tick && _stallHaggler.Stall == n.Stall;
            switch (n.Kind)
            {
                case StallNoticeKind.Haggle:
                    StallScene scene = n.Scene!;
                    bool content = scene.Memory?.Deal == StallDeal.Less;   // il te rend ton bon prix
                    string asks = Talk.Say(content ? scene.Last ? "loyal.split" : "content" : temper + (scene.Last ? ".split" : scene.Gift ? ".gift" : ".ask"), seed, scene.Offer, piece);
                    if (scene.Last && met) { _stallHaggler!.Say(asks); return true; }
                    _stallHaggled = world.StallsState.Of(n.Stall) is SavedStall now ? (scene, now) : ((StallScene, SavedStall)?)null;
                    _stallMemory = content ? null : MemoryWords(scene.Memory, seed);   // content : ses mots disent déjà le souvenir
                    _stallHint = string.Format(CultureInfo.InvariantCulture, Text("text.v330.clients.hint"), name);
                    AddVisit(_stallHaggler = new StallVisit(n.Stall, scene.Tick, StallClients.Of(n.Stall, scene.Tick, visitor), StallStay.Haggling(double.PositiveInfinity), asks));
                    return true;
                case StallNoticeKind.Left:
                    if (met) Finish(_stallHaggler!, n.Tick, Talk.Say(temper + ".leave", seed));
                    Say("text.v330.clients.left", name);
                    return true;
                case StallNoticeKind.Passed:
                    if (met) Finish(_stallHaggler!, n.Tick, null);
                    Say("text.v330.clients.passed", name);
                    return true;
                case StallNoticeKind.Sale:
                    if (met)
                        Finish(_stallHaggler!, n.Tick, Talk.Say(temper + (_stallAnswering is null ? ".wait" : _stallAnswering == StallAnswer.Hold ? ".firm" : ".deal"), seed));
                    else
                        AddVisit(new StallVisit(n.Stall, n.Tick, StallClients.Of(n.Stall, n.Tick, visitor),
                            visitor.Temper == StallTemper.Picky || visitor.Temper == StallTemper.Stingy || visitor.Temper == StallTemper.Child ? StallStay.Wavering : StallStay.Plain,
                            SaleWords(world, n, visitor, temper)));
                    if (n.Scene != null && n.Copper != n.Scene.Posted) Say("text.v330.clients.sale_deal", name, n.Count, piece, n.Copper, n.Scene.Posted, n.Reputation);
                    else Say("text.v330.clients.sale", name, n.Count, piece, n.Copper, n.Reputation);
                    return true;
                default:
                    return false;
            }
        }

        private void AddVisit(StallVisit visit)
        {
            _stallVisits.Add(visit);
            if (_stallVisits.Count > MaxStallVisits) _stallVisits.RemoveAt(0);
        }

        private static void Finish(StallVisit visit, long tick, string? words)
        {
            if (words != null) visit.Say(words);
            visit.Stay = StallStay.Haggling(Math.Max(0.05, (tick - visit.Tick) / 20.0));   // tick logique de 50 ms
        }

        /// <summary>
        /// La scène a disparu sans nouvelle (partie rouverte ailleurs, en voyage) : la sauvegarde l'a finie au prix affiché ; la vente s'annonce, son client s'en va.
        /// </summary>
        private void DropStallHaggler(WorldSession world)
        {
            if (_stallHaggler is null || !_stallHaggler.Haggling || world.StallHaggle != null) return;
            Finish(_stallHaggler, Math.Max(_stallHaggler.Tick, world.Zone.WorldTick), null);
            if (_stallHaggled is (StallScene scene, SavedStall before) && world.StallsState.Of(scene.Stall) is SavedStall after && after.Day == before.Day
                && after.Sold == before.Sold + scene.Count)
                Say("text.v330.clients.sale", VisitorName(scene.Visitor, true), scene.Count, PieceName(scene.Item, scene.Quality, false), scene.Posted, after.Reputation - before.Reputation);
        }

        private string? MemoryWords(SavedRegular? memory, uint seed) => memory is null ? null
            : "« " + Talk.Say(memory.Deal == StallDeal.Less ? "less" : memory.Deal == StallDeal.More ? "more" : memory.Deal == StallDeal.Refused ? "refused" : "bought", seed, 0,
                ItemName(memory.Item)) + " »";

        /// <summary>
        /// Ce que dit un client qui achète au prix affiché : une rumeur si on en a une (<see cref="StallGossip"/>) ; sinon, une fois sur deux, son souvenir (un
        /// habitué), la pièce, le jour ou toi ; sinon une phrase de son caractère.
        /// </summary>
        private string SaleWords(WorldSession world, StallNotice n, StallVisitor visitor, string temper)
        {
            string? rumour = StallGossip?.Line(new StallGossipContext(n.Stall, visitor.Regular?.Id, temper, n.Item ?? "", world.WorldDay, n.Tick, visitor.Seed));
            if (!string.IsNullOrEmpty(rumour)) return rumour!;
            uint seed = visitor.Seed;
            if (n.Memory is SavedRegular memory && seed % 5 < 3)
                return Talk.Say(memory.Deal == StallDeal.Less ? "less" : memory.Deal == StallDeal.More ? "more" : memory.Deal == StallDeal.Refused ? "refused" : "bought", seed, 0, ItemName(memory.Item));
            if (seed / 5 % 2 == 0) return Talk.Say(temper + ".look", seed);
            var about = new List<string>();
            if (n.Quality == ItemQuality.Masterwork) about.Add("masterwork");
            else if (n.Quality == ItemQuality.Superior) about.Add("superior");
            if (n.Signed) about.Add("signed");
            if (n.Fresh) about.Add("fresh");
            if (n.Item != visitor.Customer.Wish) about.Add("fallback");
            StallCrowd day = world.StallCrowdToday;
            if (day.Festive) about.Add("festive");
            if (day.Weather == WeatherMood.Stormy) about.Add("storm");
            else if (day.Weather == WeatherMood.Rainy) about.Add("rain");
            if (_stallsBook?.Stall(n.Stall) is ArtisanStall def && world.StallsState.Of(n.Stall) is SavedStall state)
            {
                if (def.TierIndex(state.Reputation) == def.Tiers.Count - 1) about.Add("famous");
                if (state.Orders > 0) about.Add("orders");
            }
            return about.Count == 0 ? Talk.Say(temper + ".look", seed) : Talk.Say(about[(int)(seed / 10 % (uint)about.Count)], seed);
        }
    }
}
