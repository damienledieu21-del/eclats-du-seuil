using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Items;
using EdS.Data.Merchants;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.24.6 : une case de l'étal, telle que la fenêtre de l'échoppe la montre (textes déjà traduits).</summary>
    public sealed class StallSlotLine
    {
        public int Index { get; }
        public string Item { get; }
        public string Icon { get; }
        public int Count { get; }
        public ItemQuality Quality { get; }
        public bool Signed { get; }

        /// <summary>« Pain de campagne ×5 · 14 cuivre la pièce ».</summary>
        public string Text { get; }

        /// <summary>
        /// Essai du 23 décembre 2026 (« le prix n'est plus visible côté étal » : la ligne passait sur deux lignes, la seconde coupée) : la pièce
        /// (« Tarte renversée aux pommes (supérieure), de ta main ×1 ») et son prix (« 112 cuivre »), que la fenêtre met dans deux colonnes.
        /// </summary>
        public string Name { get; }

        public string Price { get; }

        internal StallSlotLine(int index, string item, string icon, int count, ItemQuality quality, bool signed, string text, string name, string price)
        {
            Name = name;
            Price = price;
            Index = index;
            Item = item;
            Icon = icon;
            Count = count;
            Quality = quality;
            Signed = signed;
            Text = text;
        }
    }

    /// <summary>V3.24.6 : une place du sac qui porte une pièce que l'échoppe vend, et combien de pièces de ta main on peut en poser.</summary>
    public sealed class StallBagLine
    {
        public int Place { get; }
        public string Item { get; }
        public string Icon { get; }

        /// <summary>Pièces que l'on peut poser depuis cette place (0 : aucune n'est de ta main).</summary>
        public int Placeable { get; }

        /// <summary>« Pain de campagne ×7 (de ta main : 5) ».</summary>
        public string Text { get; }

        internal StallBagLine(int place, string item, string icon, int placeable, string text)
        {
            Place = place;
            Item = item;
            Icon = icon;
            Placeable = placeable;
            Text = text;
        }
    }

    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30) : les échoppes d'artisan pour
    /// l'affichage. Au marché du Bourg, la touche d'action à l'étal ouvre la fenêtre de l'échoppe (louer, poser et reprendre les pièces de ta
    /// main, héler les passants, prendre et livrer une commande) ; les ventes en personne et celles du commis s'annoncent. Tout passe par le
    /// cœur (<see cref="WorldSession"/> : refus atomiques) ; rien ici ne décide d'une règle.
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Ventes en personne gardées pour l'affichage (un client qui s'arrête à l'étal).</summary>
        public const int MaxStallVisits = 4;

        private StallsBook? _stallsBook;
        private readonly List<StallVisit> _stallVisits = new List<StallVisit>();

        public StallsBook? StallsBook => _stallsBook;

        /// <summary>Met le catalogue des échoppes en jeu (aussi dans la session en cours) ; null : aucun.</summary>
        public void UseStallsBook(StallsBook? book)
        {
            _stallsBook = book;
            World?.UseStalls(book);
        }

        /// <summary>L'échoppe dont l'étal est à portée (touche d'action), ou null.</summary>
        public ArtisanStall? StallHere => World?.StallInReach();

        /// <summary>L'échoppe dont la fenêtre est ouverte, ou null.</summary>
        public string? StallOpen { get; private set; }

        private ArtisanStall? OpenStallDef => StallOpen is string id ? _stallsBook?.Stall(id) : null;

        /// <summary>Invite de la touche d'action devant un étal (« F : ta boulangerie »), ou null.</summary>
        public string? StallHint
        {
            get
            {
                if (StallOpen != null || !(StallHere is ArtisanStall s)) return null;
                if (StallClientHint is string client) return client;   // V3.30.0 : un client marchande
                if (World.StallsState.Of(s.Id) != null) return string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.hint"), Text(s.Name));
                // V3.24.6b : avec un prévôt du marché, l'étal se loue auprès de lui (la fenêtre dit où le trouver).
                return StallRentByProvost
                    ? string.Format(CultureInfo.InvariantCulture, Text("text.v3246b.stall.hint_provost"), Text(s.Name), s.Rent, ShortName(_stallsBook!.Provost!))
                    : string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.hint_rent"), Text(s.Name), s.Rent);
            }
        }

        /// <summary>Ouvre la fenêtre de l'échoppe à portée ; faux sinon.</summary>
        public bool OpenStall()
        {
            if (!(StallHere is ArtisanStall s)) return false;
            StallOpen = s.Id;
            _dirty = true;
            return true;
        }

        /// <summary>Referme la fenêtre de l'échoppe.</summary>
        public void CloseStall()
        {
            StallOpen = null;
            StallOutcome = null;
            _dirty = true;
        }

        /// <summary>L'échoppe ouverte est louée.</summary>
        public bool StallRented => OpenStallDef is ArtisanStall s && World.StallsState.Of(s.Id) != null;

        public string StallTitle => OpenStallDef is ArtisanStall s ? Text(s.Name) : string.Empty;

        /// <summary>
        /// V3.24.6b (décision de Damien du 20 décembre 2026) : les étals se louent auprès du prévôt du marché (catalogue de version 2) ; faux
        /// sans prévôt (on loue à l'étal, bouton « Louer » de la fenêtre).
        /// </summary>
        public bool StallRentByProvost => _stallsBook?.Provost != null;

        /// <summary>Le loyer de l'échoppe ouverte, et ce qu'il donne (avant la location) ; V3.24.6b : et le prévôt qui la loue.</summary>
        public string StallRentText => OpenStallDef is ArtisanStall s
            ? StallRentByProvost
                ? string.Format(CultureInfo.InvariantCulture, Text("text.v3246b.stall.rent_provost"), s.Rent, Text(s.Name), ClerkName(s), ShortName(_stallsBook!.Provost!))
                : string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.rent_info"), s.Rent, Text(s.Name), ClerkName(s))
            : string.Empty;

        /// <summary>« Louer (150 cuivre) ».</summary>
        public string StallRentButton => OpenStallDef is ArtisanStall s ? string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.rent"), s.Rent) : string.Empty;

        /// <summary>Le nom court du commis (« Firmin » : le nom avant la virgule de « Firmin, le boulanger »).</summary>
        private string ClerkName(ArtisanStall s) => ShortName(s.Clerk);

        /// <summary>Le nom court d'un PNJ (le nom avant la virgule : « Maître Eudes » de « Maître Eudes, le prévôt du marché »).</summary>
        private string ShortName(string npc)
        {
            if (!_story.HasNpc(npc)) return npc;
            string name = Text(_story.Npc(npc).Name);
            int comma = name.IndexOf(',');
            return comma > 0 ? name.Substring(0, comma) : name;
        }

        // --- Le prévôt du marché (V3.24.6b) -----------------------------------------------------------------------------------------

        /// <summary>V3.24.6d : menu ouvert dans le dialogue du prévôt : le principal, les étals à louer ou le registre.</summary>
        private enum ProvostPage { Main, Rent, Ledger, Grand }   // V3.25.3 : la grande commande

        private ProvostPage _provostPage;
        private int _provostFirst;

        /// <summary>V3.24.6d (essai en jeu du 21 décembre 2026) : réponses affichées au plus par le prévôt, quel que soit le nombre d'échoppes.</summary>
        public const int MaxProvostAnswers = 6;

        /// <summary>
        /// V3.24.6d (essai en jeu du 21 décembre 2026 : avec une ligne par échoppe, la fenêtre touchait le bas de l'écran) : tout ce que propose le
        /// prévôt du marché, dans l'ordre, et ce que fait chaque réponse. Au principal : ses questions, la commande croisée, « Louer un étal… »,
        /// « Mon registre… », puis « Au revoir ». Dans un menu : les échoppes (« [Étal] Louer l'étal … » ou « [Registre] … »), par pages de
        /// trois au-delà de quatre, « La suite… », « Revenir », puis « Au revoir ». Jamais plus de <see cref="MaxProvostAnswers"/> réponses. Null pour
        /// un autre PNJ, ou sans prévôt.
        /// </summary>
        private IReadOnlyList<(string Label, Func<DialogueRefusal> Do)>? ProvostMenu
        {
            get
            {
                if (!(Dialogue is DialogueView d) || !(_stallsBook is StallsBook book) || book.Provost is null || d.Npc != book.Provost || d.Options.Count == 0) return null;
                var list = new List<(string Label, Func<DialogueRefusal> Do)>();
                List<ArtisanStall> free = book.Stalls.Where(s => World.StallsState.Of(s.Id) is null).ToList(), mine = book.Stalls.Where(s => World.StallsState.Of(s.Id) != null).ToList();
                IReadOnlyList<(StallGrandOrder Order, StallGrandPart Part)> awaited = World.GrandAwaited();
                // Une ligne par échoppe à louer, au registre, ou qui a sa part dans la grande commande (V3.25.3).
                List<(string Label, Func<DialogueRefusal> Do)> shown = _provostPage switch
                {
                    ProvostPage.Rent => free.Select(s => (string.Format(CultureInfo.InvariantCulture, Text("text.v3246b.provost.rent_answer"), Text(s.Name), s.Rent),
                        (Func<DialogueRefusal>)(() => Did(() => RentAtProvost(s))))).ToList(),
                    ProvostPage.Ledger => mine.Select(s => (string.Format(CultureInfo.InvariantCulture, Text("text.v3246b.provost.ledger_answer"), Text(s.Name)),
                        (Func<DialogueRefusal>)(() => Did(() => Say("text.v3246b.provost.ledger", Text(s.Name), StallStanding(s)))))).ToList(),
                    ProvostPage.Grand => awaited.Select(x => (GrandAnswer(x.Part), (Func<DialogueRefusal>)(() => Did(() => GiveGrandPart(x.Order, x.Part))))).ToList(),
                    _ => new List<(string, Func<DialogueRefusal>)>(),
                };
                DialogueOption bye = d.Options[d.Options.Count - 1];   // « Au revoir » : toujours la dernière réponse d'un nœud du prévôt
                if (shown.Count > 0)
                {
                    int room = MaxProvostAnswers - 2, per = shown.Count <= room ? room : room - 1;
                    int first = shown.Count > per && _provostFirst < shown.Count ? _provostFirst : 0;   // tout tient sur une page : depuis le début
                    list.AddRange(shown.Skip(first).Take(per));
                    if (shown.Count > per) list.Add((Text("text.v3246d.provost.more"), () => Turn(_provostPage, first + per < shown.Count ? first + per : 0)));
                    list.Add((Text("text.v3246d.provost.back"), () => Turn(ProvostPage.Main, 0)));
                }
                else
                {
                    foreach (DialogueOption o in d.Options.Take(d.Options.Count - 1)) list.Add((Text(o.Text), () => ChooseOption(o)));
                    if (awaited.Count > 0)   // V3.25.3 : les grandes commandes ouvertes à qui il manque une part, une seule ligne
                    {
                        List<StallGrandOrder> lacking = awaited.Select(x => x.Order).Distinct().ToList();
                        int parts = lacking.Sum(o => o.Parts.Count);
                        list.Add((string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.menu"), string.Join(" ; ", lacking.Select(o => Text(o.From))), parts - awaited.Count, parts),
                            () => Turn(ProvostPage.Grand, 0)));
                    }
                    // Décision 10 de Damien : la commande croisée, celle en cours (livrer) ou celle du jour (prendre).
                    if (World.CrossOrder is StallCrossOrder running)
                        list.Add((string.Format(CultureInfo.InvariantCulture, Text("text.v3246d.cross.deliver_answer"), Text(running.From),
                            string.Join(", ", running.Parts.Select(p => string.Format(CultureInfo.InvariantCulture, Text("text.v3246d.cross.part_ready"), ItemName(p.Item),
                                Math.Min(p.Count, World.CrossPiecesAt(p)), p.Count))), World.StallsState.Cross.Order!.Due), () => Did(() => DeliverCrossOrder())));
                    else if (World.CrossOffer() is StallCrossOrder offer)
                        list.Add((string.Format(CultureInfo.InvariantCulture, Text("text.v3246d.cross.offer_answer"), Text(offer.From), CrossParts(offer), offer.Days, offer.Reward),
                            () => Did(() => TakeCrossOrder())));
                    if (free.Count > 0) list.Add((Text("text.v3246d.provost.rent_menu"), () => Turn(ProvostPage.Rent, 0)));
                    if (mine.Count > 0) list.Add((Text("text.v3246d.provost.ledger_menu"), () => Turn(ProvostPage.Ledger, 0)));
                    // V3.25.3 : jamais plus de six réponses : au-delà, le principal aussi va par pages (« La suite… »), rien ne disparaît.
                    if (list.Count > MaxProvostAnswers - 1)
                    {
                        int all = list.Count, per = MaxProvostAnswers - 2, first = _provostPage == ProvostPage.Main && _provostFirst < all ? _provostFirst : 0;
                        list = list.Skip(first).Take(per).ToList();
                        list.Add((Text("text.v3246d.provost.more"), () => Turn(ProvostPage.Main, first + per < all ? first + per : 0)));
                    }
                }
                list.Add((Text(bye.Text), () => { Turn(ProvostPage.Main, 0); return ChooseOption(bye); }));
                return list;
            }
        }

        private static DialogueRefusal Did(Action action)
        {
            action();
            return DialogueRefusal.None;
        }

        private DialogueRefusal Turn(ProvostPage page, int first)
        {
            _provostPage = page;
            _provostFirst = first;
            _dirty = true;
            return DialogueRefusal.None;
        }

        /// <summary>Loue l'échoppe <paramref name="stall"/> auprès du prévôt (à portée) ; le motif s'affiche si c'est refusé.</summary>
        public bool RentAtProvost(ArtisanStall stall) =>
            stall != null && StallDone(World.RentStall(stall.Id), "text.v3246b.provost.rented", Text(stall.Name), stall.Rent, ClerkName(stall));

        /// <summary>« Pièce montée ×1, Lit ×1, Alliance au cristal ×2 ».</summary>
        private string CrossParts(StallCrossOrder order) => string.Join(", ", order.Parts.Select(p =>
            string.Format(CultureInfo.InvariantCulture, Text("text.v3246d.cross.part"), ItemName(p.Item), p.Count)));

        /// <summary>V3.24.6d : prend la commande croisée du jour auprès du prévôt ; le motif s'affiche si c'est refusé.</summary>
        public bool TakeCrossOrder()
        {
            StallRefusal refusal = World.TakeCrossOrder();
            return World.CrossOrder is StallCrossOrder o && refusal == StallRefusal.None
                ? StallDone(refusal, "text.v3246d.cross.taken", CrossParts(o), World.StallsState.Cross.Order!.Due, ShortName(_stallsBook!.Provost!))
                : StallDone(refusal);
        }

        /// <summary>V3.24.6d : livre d'un coup la commande croisée en cours (cuivre, réputation dans chaque métier concerné).</summary>
        public bool DeliverCrossOrder()
        {
            StallCrossOrder? order = World.CrossOrder;
            StallRefusal refusal = World.DeliverCrossOrder(out long reward);
            bool ok = order is null ? StallDone(refusal)
                : StallDone(refusal, "text.v3246d.cross.delivered", reward, order.Reputation,
                    string.Join(", ", order.Parts.Select(p => _stallsBook?.Stall(p.Stall) is ArtisanStall s ? Text(s.Name) : p.Stall)));
            StallMessages(World);
            return ok;
        }

        // --- La grande commande (V3.25.3) ----------------------------------------------------------------------------------------------

        /// <summary>
        /// La réponse d'une part attendue : la donner si tes pièces sont prêtes (« Donner Banc ×2, de ta main · 500 cuivre »), sinon la commander à
        /// l'artisan (« Commander Banc ×2 à l'artisan · 320 cuivre (de ta main : 1/2) »).
        /// </summary>
        private string GrandAnswer(StallGrandPart p) => World.GrandPiecesAt(p) >= p.Count
            ? string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.give_answer"), ItemName(p.Item), p.Count, p.Reward)
            : string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.buy_answer"), ItemName(p.Item), p.Count, p.Price, World.GrandPiecesAt(p), GrandKind(p));

        private string GrandKind(StallGrandPart p) => Text(p.Needed ? "text.v3253.grand.needed" : "text.v3253.grand.extra");

        /// <summary>La part de l'échoppe ouverte attendue par une grande commande (la première du catalogue), ou null (aucune, ou déjà là).</summary>
        private (StallGrandOrder Order, StallGrandPart Part)? StallGrandPartHere
        {
            get
            {
                if (OpenStallDef is ArtisanStall s)
                    foreach ((StallGrandOrder Order, StallGrandPart Part) x in World.GrandAwaited()) if (x.Part.Stall == s.Id) return x;
                return null;
            }
        }

        /// <summary>Fenêtre de l'échoppe, louée ou non : ce que la grande commande attend d'elle, ou null.</summary>
        public string? StallGrandText => StallGrandPartHere is (StallGrandOrder o, StallGrandPart p)
            ? string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.stall"), Text(o.From), ItemName(p.Item), p.Count, GrandKind(p), World.GrandPiecesAt(p))
            : null;

        /// <summary>« Donner (500) » si tes pièces sont prêtes, sinon « À l'artisan (320) ».</summary>
        public string StallGrandButton => !(StallGrandPartHere is (_, StallGrandPart p)) ? string.Empty
            : World.GrandPiecesAt(p) >= p.Count ? string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.give"), p.Reward)
            : string.Format(CultureInfo.InvariantCulture, Text("text.v3253.grand.buy"), p.Price);

        /// <summary>Le bouton de la grande commande, dans la fenêtre de l'échoppe.</summary>
        public bool GiveStallGrandPart() => StallGrandPartHere is (StallGrandOrder o, StallGrandPart p) && GiveGrandPart(o, p);

        /// <summary>Remet la part <paramref name="part"/> à la grande commande <paramref name="order"/> : de ta main si tes pièces sont prêtes, sinon par l'artisan ; le motif s'affiche si c'est refusé.</summary>
        public bool GiveGrandPart(StallGrandOrder order, StallGrandPart part)
        {
            if (order is null) throw new ArgumentNullException(nameof(order));
            if (part is null) throw new ArgumentNullException(nameof(part));
            bool hand = World.GrandPiecesAt(part) >= part.Count;
            long copper;
            StallRefusal refusal = hand ? World.DeliverGrandPart(order.Id, part.Stall, out copper) : World.BuyGrandPart(order.Id, part.Stall, out copper);
            bool ok = StallDone(refusal, hand ? "text.v3253.grand.given" : "text.v3253.grand.bought", ItemName(part.Item), part.Count, copper);
            StallMessages(World);
            return ok;
        }

        /// <summary>Le palier d'une échoppe louée et le suivant, tels que le prévôt les lit dans son registre.</summary>
        private string StallStanding(ArtisanStall s)
        {
            if (!(World.StallsState.Of(s.Id) is SavedStall st)) return string.Empty;
            int tier = s.TierIndex(st.Reputation);
            string text = string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.tier"), Text(s.Tiers[tier].Name), st.Reputation, SavedStalls.MaxReputation,
                s.Tiers[tier].Slots);
            return tier + 1 < s.Tiers.Count
                ? text + string.Format(CultureInfo.InvariantCulture, Text("text.v3246b.provost.next"), Text(s.Tiers[tier + 1].Name), s.Tiers[tier + 1].Floor, s.Tiers[tier + 1].Slots)
                : text + Text("text.v3246b.provost.top");
        }

        /// <summary>Palier et réputation de métier de l'échoppe ouverte, et le palier suivant (« Mitron · réputation de métier 120 / 1000 … »).</summary>
        public string StallTierText
        {
            get
            {
                if (!(OpenStallDef is ArtisanStall s) || !(World.StallsState.Of(s.Id) is SavedStall st)) return string.Empty;
                int tier = s.TierIndex(st.Reputation);
                string text = string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.tier"), Text(s.Tiers[tier].Name), st.Reputation, SavedStalls.MaxReputation,
                    s.Tiers[tier].Slots);
                if (tier + 1 < s.Tiers.Count)
                    text += string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.next_tier"), Text(s.Tiers[tier + 1].Name), s.Tiers[tier + 1].Floor);
                return text;
            }
        }

        /// <summary>La journée de l'échoppe ouverte : heures du marché, cuivre gagné sur le plafond, clients passés, ventes du commis.</summary>
        public string StallDayText
        {
            get
            {
                if (!(OpenStallDef is ArtisanStall s) || !(World.StallsState.Of(s.Id) is SavedStall st)) return string.Empty;
                int clients = World.StallCustomers(s).Count;
                return string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.day"), ShopRules.Clock(s.Open), ShopRules.Clock(s.Close),
                    st.Earned, s.DailyCap, Math.Min(st.Served, clients), clients, ClerkName(s), st.Clerk, s.ClerkDaily);
            }
        }

        /// <summary>Cases de l'étal de l'échoppe ouverte (cases prises, sur celles du palier).</summary>
        public string StallSlotsTitle =>
            OpenStallDef is ArtisanStall s && World.StallsState.Of(s.Id) is SavedStall st
                ? string.Format(CultureInfo.InvariantCulture, Text(st.Slots.Count <= 1 ? "text.v3246d.stall.slots_one" : "text.v3246.stall.slots"), st.Slots.Count, s.TierOf(st.Reputation).Slots)
                : string.Empty;

        /// <summary>Les cases de l'étal ouvert, dans l'ordre, avec leur prix d'aujourd'hui.</summary>
        public IReadOnlyList<StallSlotLine> StallSlots()
        {
            var lines = new List<StallSlotLine>();
            if (!(OpenStallDef is ArtisanStall s) || !(World.StallsState.Of(s.Id) is SavedStall st)) return lines;
            for (int i = 0; i < st.Slots.Count; i++)
            {
                SavedStallSlot slot = st.Slots[i];
                bool fresh = World.IsFresh(slot) && s.Good(slot.Item)?.Freshens == true;   // V3.24.6d : un poisson du jour
                string name = PieceName(slot.Item, slot.Quality, slot.Signed) + (fresh ? Text("text.v3246d.stall.fresh") : string.Empty);
                string price = s.Good(slot.Item) != null ? World.StallPrice(s, slot.Item, slot.Quality, fresh).ToString(CultureInfo.InvariantCulture) : "—";
                lines.Add(new StallSlotLine(i, slot.Item, IconOf(slot.Item), slot.Count, slot.Quality, slot.Signed,
                    string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.slot"), name, slot.Count, price),
                    name + " ×" + slot.Count.ToString(CultureInfo.InvariantCulture), string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.price"), price)));
            }
            return lines;
        }

        /// <summary>
        /// Les places du sac qui portent une pièce que l'échoppe ouverte vend, dans l'ordre du sac, avec combien on peut en poser : une pièce
        /// signée de ta main (une), ou des pièces sans marque, au plus tes pièces faites de cette qualité ; une pièce signée d'un autre ou
        /// achetée : 0.
        /// </summary>
        public IReadOnlyList<StallBagLine> StallBag()
        {
            var lines = new List<StallBagLine>();
            if (!(OpenStallDef is ArtisanStall s)) return lines;
            IReadOnlyList<ItemStack> stacks = World.Inventory.Stacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                ItemStack x = stacks[i];
                if (s.Good(x.Item) is null) continue;
                int available = World.Inventory.AvailableAt(i);
                bool clean = !x.IsRolled && x.Wear is null && !x.IsForged;
                int placeable = !clean ? 0 : x.SignedBy != null ? (x.SignedBy == World.Character.Id ? available : 0)
                    : Math.Min(available, World.MadeOf(x.Item, x.Quality));
                string name = PieceName(x.Item, x.Quality, false);   // la ligne dit déjà « de ta main » ou « pas de ta main » (essai du 23 décembre 2026)
                string text = x.SignedBy != null
                    ? string.Format(CultureInfo.InvariantCulture, Text(x.SignedBy == World.Character.Id ? "text.v3246.stall.bag_signed" : "text.v3246.stall.bag_other"), name, x.Count)
                    : string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.bag_line"), name, x.Count, World.MadeOf(x.Item, x.Quality));
                if (x.SignedBy is null && World.FreshOf(x.Item, x.Quality) is int today && today > 0)   // V3.24.6d
                    text += string.Format(CultureInfo.InvariantCulture, Text("text.v3246d.stall.bag_fresh"), today);
                lines.Add(new StallBagLine(i, x.Item, IconOf(x.Item), placeable, text));
            }
            return lines;
        }

        /// <summary>La commande offerte aujourd'hui par l'échoppe ouverte (texte), ou null.</summary>
        public string? StallOfferText =>
            OpenStallDef is ArtisanStall s && World.StallOffer(s) is StallOrder o
                ? string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.offer"), Text(o.From), o.Count, ItemName(o.Item), QualityNote(o.Quality), o.Days, o.Reward,
                    o.Reputation)
                : null;

        /// <summary>La commande en cours de l'échoppe ouverte (texte, pièces prêtes), ou null.</summary>
        public string? StallOrderText
        {
            get
            {
                if (!(OpenStallDef is ArtisanStall s) || !(World.StallsState.Of(s.Id)?.Order is SavedStallOrder current) || !(s.Order(current.Id) is StallOrder o)) return null;
                return string.Format(CultureInfo.InvariantCulture, Text("text.v3246.stall.order"), Text(o.From), o.Count, ItemName(o.Item), QualityNote(o.Quality), current.Due,
                    Math.Min(o.Count, World.OrderPiecesAt(s, o)));
            }
        }

        /// <summary>La commande en cours de l'échoppe ouverte peut se livrer (assez de pièces de ta main).</summary>
        public bool StallOrderReady =>
            OpenStallDef is ArtisanStall s && World.StallsState.Of(s.Id)?.Order is SavedStallOrder current && s.Order(current.Id) is StallOrder o
            && World.OrderPiecesAt(s, o) >= o.Count;

        /// <summary>On peut héler les passants (heures du marché, un client à venir, quelque chose sur l'étal, plafond pas atteint).</summary>
        public bool StallCanCall
        {
            get
            {
                if (!(OpenStallDef is ArtisanStall s) || !(World.StallsState.Of(s.Id) is SavedStall st)) return false;
                int minute = World.Zone.Time.Minute;
                return minute >= s.Open && minute < s.Close && st.Served < World.StallCustomers(s).Count && st.Slots.Count > 0 && st.Earned < s.DailyCap;
            }
        }

        /// <summary>Clients récents, les plus anciens d'abord : un client s'arrête à l'étal (V3.30.0 : qui, ce qu'il dit, s'il marchande encore).</summary>
        public IReadOnlyList<StallVisit> StallVisits => _stallVisits;

        private string QualityNote(ItemQuality quality) => quality == ItemQuality.Superior ? Text("text.v3246.stall.superior") : string.Empty;

        private string PieceName(string item, ItemQuality quality, bool signed)
        {
            string name = ItemName(item);
            if (quality == ItemQuality.Superior) name += Text("text.v3246.stall.q.superior");
            else if (quality == ItemQuality.Masterwork) name += Text("text.v3246.stall.q.masterwork");
            if (signed) name += Text("text.v3246.stall.q.signed");
            return name;
        }

        private string IconOf(string item) => _items.TryGetItem(item, out ItemDefinition d) ? d.Icon : item;

        // --- Gestes ---------------------------------------------------------------------------------------------------------------

        private bool StallDone(StallRefusal refusal, string? okKey = null, params object[] args)
        {
            _dirty = true;
            if (refusal != StallRefusal.None)
            {
                Say("text.v3246.stall.refused", Text("text.v3246.stall.why." + refusal.ToString().ToLowerInvariant()));
                return false;
            }
            if (okKey != null) Say(okKey, args);
            return true;
        }

        /// <summary>Loue l'échoppe ouverte ; le motif s'affiche si c'est refusé.</summary>
        public bool RentStall() => OpenStallDef is ArtisanStall s && StallDone(World.RentStall(s.Id), "text.v3246.stall.rented", Text(s.Name));

        /// <summary>Pose <paramref name="count"/> pièces de la place <paramref name="place"/> du sac à l'étal ouvert.</summary>
        public bool PlaceOnStall(int place, int count) => OpenStallDef is ArtisanStall s && StallDone(World.PlaceOnStall(s.Id, place, count));

        /// <summary>Reprend la case <paramref name="slot"/> de l'étal ouvert.</summary>
        public bool TakeFromStall(int slot) => OpenStallDef is ArtisanStall s && StallDone(World.TakeFromStall(s.Id, slot));

        /// <summary>Hèle les passants à l'étal ouvert : le client suivant vient tout de suite (sa vente s'annonce).</summary>
        public bool CallCustomer()
        {
            if (!(OpenStallDef is ArtisanStall s)) return false;
            bool ok = StallDone(World.CallCustomer(s.Id, out _));
            StallMessages(World);
            return ok;
        }

        /// <summary>Prend la commande du jour de l'échoppe ouverte.</summary>
        public bool TakeStallOrder()
        {
            if (!(OpenStallDef is ArtisanStall s)) return false;
            StallOrder? offer = World.StallOffer(s);
            StallRefusal refusal = World.TakeOrder(s.Id);
            return offer is null ? StallDone(refusal)
                : StallDone(refusal, "text.v3246.stall.order_taken", offer.Count, ItemName(offer.Item), World.StallsState.Of(s.Id)?.Order?.Due ?? 0);
        }

        /// <summary>Livre la commande en cours de l'échoppe ouverte (cuivre, réputation de métier, monnaie de la fête).</summary>
        public bool DeliverStallOrder()
        {
            if (!(OpenStallDef is ArtisanStall s)) return false;
            StallOrder? order = World.StallsState.Of(s.Id)?.Order is SavedStallOrder o ? s.Order(o.Id) : null;
            StallRefusal refusal = World.DeliverOrder(s.Id, out long reward, out IReadOnlyList<StoryEvent> events);
            bool ok = StallDone(refusal, "text.v3246.stall.delivered", reward, order?.Reputation ?? 0);
            foreach (StoryEvent e in events) Story(e);
            StallMessages(World);
            return ok;
        }

        /// <summary>Les nouvelles des échoppes pendant le tick : ventes, ventes du commis, clients qui passent, commandes perdues, paliers.</summary>
        private void StallMessages(WorldSession world)
        {
            IReadOnlyList<StallNotice> notices = world.DrainStallNotices();
            if (notices.Count == 0)
            {
                DropStallHaggler(world);   // V3.30.0
                return;
            }
            _dirty = true;
            foreach (StallNotice n in notices)
            {
                ArtisanStall? s = _stallsBook?.Stall(n.Stall);
                if (VisitorNews(world, n)) continue;   // V3.30.0 : un client qui a un caractère
                switch (n.Kind)
                {
                    case StallNoticeKind.Sale:
                        Say("text.v3246.stall.sale", n.Count, PieceName(n.Item ?? "", n.Quality, false), n.Copper, n.Reputation);
                        AddVisit(new StallVisit(n.Stall, n.Tick, StallClients.Of(n.Stall, n.Tick), StallStay.Plain, null));
                        break;
                    case StallNoticeKind.ClerkSale:
                        Say("text.v3246.stall.clerk_sale", s is null ? n.Stall : ClerkName(s), n.Count, PieceName(n.Item ?? "", n.Quality, false), n.Copper);
                        break;
                    case StallNoticeKind.Passed:
                        Say("text.v3246.stall.passed");
                        break;
                    case StallNoticeKind.OrderExpired:
                        Say("text.v3246.stall.order_expired", s?.Order(n.Order)?.From is string from ? Text(from) : n.Order ?? "", n.Item is string item ? ItemName(item) : "");
                        break;
                    case StallNoticeKind.CrossExpired:   // V3.24.6d
                        Say("text.v3246d.cross.expired", _stallsBook?.CrossOrder(n.Order)?.From is string couple ? Text(couple) : n.Order ?? "");
                        break;
                    case StallNoticeKind.VillageBrought:   // V3.25.3
                        Say("text.v3253.grand.village", n.Count, _stallsBook?.GrandOrder(n.Order)?.From is string who ? Text(who) : n.Order ?? "");
                        break;
                    case StallNoticeKind.TierUp:
                        if (s != null && n.Reputation < s.Tiers.Count)
                            Say("text.v3246.stall.tier_up", Text(s.Tiers[n.Reputation].Name), s.Tiers[n.Reputation].Slots, Text(s.Name));
                        break;
                }
            }
            DropStallHaggler(world);
        }
    }
}
