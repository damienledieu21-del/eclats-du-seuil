using System;
using System.Collections.Generic;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.30.0 : qui est un client du jour (<see cref="StallCustomer"/>, inchangé : même heure, même envie) : un habitué ou un passant, son caractère,
    /// et s'il marchande. Tiré à part sur une clé stable : la même journée amène toujours les mêmes gens.
    /// </summary>
    public sealed class StallVisitor
    {
        public StallCustomer Customer { get; }

        /// <summary>L'habitué, ou null (un passant).</summary>
        public StallRegular? Regular { get; }

        public StallTemper Temper { get; }

        /// <summary>Il marchande si on le sert en personne (et si le prix s'y prête).</summary>
        public bool Haggles { get; }

        /// <summary>Tirages du marchandage : première offre (0 à 99) et humeur (−2 à 2).</summary>
        public int OpenRoll { get; }

        public int MoodRoll { get; }

        /// <summary>Graine de ses paroles et, pour un passant, de son allure : affichage seulement.</summary>
        public uint Seed { get; }

        internal StallVisitor(StallCustomer customer, StallRegular? regular, StallTemper temper, bool haggles, int openRoll, int moodRoll, uint seed)
        {
            Customer = customer;
            Regular = regular;
            Temper = temper;
            Haggles = haggles;
            OpenRoll = openRoll;
            MoodRoll = moodRoll;
            Seed = seed;
        }
    }

    /// <summary>V3.30.0 : ce que le joueur répond au client qui marchande.</summary>
    public enum StallAnswer
    {
        /// <summary>D'accord pour son prix.</summary>
        Accept = 0,

        /// <summary>« Le prix est le prix » : le prix affiché, ni plus ni moins. Il le paie toujours : refuser ne coûte jamais une vente.</summary>
        Hold = 1,

        /// <summary>Un autre prix (une fois par client).</summary>
        Counter = 2,
    }

    /// <summary>V3.30.0 : ce que l'on devine du client (jamais son dernier mot exact).</summary>
    public enum StallMood
    {
        /// <summary>Il ne veut pas payer le prix affiché.</summary>
        Tight = 0,

        /// <summary>Le prix affiché lui va, au fond.</summary>
        Fair = 1,

        /// <summary>Il en a très envie.</summary>
        Keen = 2,
    }

    /// <summary>V3.30.0 : issue d'une réponse : vendu à ce prix, parti sans rien, ou une dernière offre du client (la poire coupée en deux).</summary>
    public enum StallReplyKind { Sold = 0, Left = 1, LastOffer = 2 }

    public readonly struct StallReply
    {
        public StallReplyKind Kind { get; }
        public long Copper { get; }

        internal StallReply(StallReplyKind kind, long copper)
        {
            Kind = kind;
            Copper = copper;
        }
    }

    /// <summary>V3.30.0 : la journée à l'étal vue par les clients : fête ou grand marché, temps, et monde (−1 : peu, 0, 1 : plus que d'ordinaire).</summary>
    public readonly struct StallCrowd
    {
        public bool Festive { get; }
        public WeatherMood Weather { get; }
        public int Demand { get; }

        public StallCrowd(bool festive, WeatherMood weather, int demand)
        {
            Festive = festive;
            Weather = weather;
            Demand = Math.Sign(demand);
        }
    }

    /// <summary>
    /// V3.30.0 : un marchandage en cours à l'étal (immuable ; jamais sauvegardé). Tous les prix sont ceux du moteur, pour toutes les pièces demandées ;
    /// l'affichage répond avec <see cref="Ticket"/>, et un prix entre <see cref="Offer"/> et <see cref="MaxCounter"/>.
    /// </summary>
    public sealed class StallScene
    {
        public string Stall { get; internal set; } = string.Empty;
        public long Day { get; internal set; }
        public StallVisitor Visitor { get; internal set; } = null!;
        public string Item { get; internal set; } = string.Empty;
        public ItemQuality Quality { get; internal set; }
        public bool Signed { get; internal set; }
        public bool Fresh { get; internal set; }
        public int Count { get; internal set; }

        /// <summary>Prix affiché des pièces demandées, et ce que le client propose.</summary>
        public long Posted { get; internal set; }

        public long Offer { get; internal set; }

        /// <summary>Contre-offre au plus : le supplément permis, et jamais au-delà du plafond de gains du jour.</summary>
        public long MaxCounter { get; internal set; }

        /// <summary>Vrai après une contre-offre : c'est sa dernière offre (accepter, ou le prix affiché).</summary>
        public bool Last { get; internal set; }

        public StallMood Mood { get; internal set; }

        /// <summary>Le dernier passage de cet habitué, ou null.</summary>
        public SavedRegular? Memory { get; internal set; }

        /// <summary>Ticks du monde : son arrivée, et la fin de sa patience (il paie alors le prix affiché).</summary>
        public long Tick { get; internal set; }

        public long Until { get; internal set; }

        /// <summary>Numéro de l'offre : une réponse à une offre d'avant est refusée.</summary>
        public int Ticket { get; internal set; }

        /// <summary>Ce qu'il paierait au plus. Pour le moteur et les tests, jamais montré.</summary>
        public long Reserve { get; internal set; }

        /// <summary>Le client propose plus que le prix affiché.</summary>
        public bool Gift => Offer > Posted;

        internal StallScene With(long offer, int ticket, long until) => new StallScene
        {
            Stall = Stall, Day = Day, Visitor = Visitor, Item = Item, Quality = Quality, Signed = Signed, Fresh = Fresh, Count = Count, Posted = Posted,
            Offer = offer, MaxCounter = MaxCounter, Last = true, Mood = Mood, Memory = Memory, Tick = Tick, Until = until, Ticket = ticket, Reserve = Reserve,
        };
    }

    /// <summary>
    /// V3.30.0 (clients de l'étal qui négocient, décision de Damien du 1er janvier 2027 : jusqu'à 15 % de moins, jusqu'à 10 % de plus, plafond du jour
    /// inchangé) : règles pures, entiers seulement. Les prix s'arrondissent toujours <b>vers le prix affiché</b> : un rabais de 15 % n'en fait jamais
    /// perdre plus, un supplément de 10 % jamais gagner plus, et rien ne descend sous une pièce de cuivre.
    /// </summary>
    public static class StallHaggleRules
    {
        /// <summary>Un caractère : sa première offre (pour cent du prix affiché, de… à…), ce qu'il paie au plus, ce qu'il rallonge, et s'il peut partir.</summary>
        private readonly struct Traits
        {
            public readonly int OpenMin, OpenMax, Reserve, Split, Weight;
            public readonly bool Leaves;

            public Traits(int openMin, int openMax, int reserve, int split, bool leaves, int weight)
            {
                OpenMin = openMin;
                OpenMax = openMax;
                Reserve = reserve;
                Split = split;
                Leaves = leaves;
                Weight = weight;
            }
        }

        // Dans l'ordre de StallTemper. Weight : sa part parmi les passants (un fidèle est toujours un habitué).
        private static readonly Traits[] Table =
        {
            new Traits(92, 95, 101, 0, true, 20),    // pressé
            new Traits(85, 88, 94, 8, true, 18),     // radin
            new Traits(90, 93, 99, 14, false, 15),   // bavard
            new Traits(102, 105, 106, 4, false, 0),  // fidèle
            new Traits(88, 91, 97, 6, true, 14),     // difficile
            new Traits(104, 107, 108, 2, false, 9),  // généreux
            new Traits(85, 88, 88, 0, false, 12),    // enfant : il lui reste toujours une pièce quelque part
            new Traits(90, 93, 98, 8, true, 12),     // connaisseur (devant une pièce ordinaire)
        };

        /// <summary>Un connaisseur devant une belle pièce (supérieure, chef-d'œuvre ou signée).</summary>
        private static readonly Traits Delighted = new Traits(104, 108, 110, 0, false, 0);

        /// <summary>Un habitué à qui tu as fait un bon prix la dernière fois : il est content, et il te le rend, quel que soit son caractère.</summary>
        private static readonly Traits Content = new Traits(103, 106, 107, 4, false, 0);

        /// <summary>
        /// Qui sont les clients <paramref name="customers"/> du jour : pour chacun, avec la chance <see cref="StallClientBook.RegularPercent"/>, un habitué
        /// pas encore venu aujourd'hui dont la pièce voulue est la préférée ici (<see cref="Favourite"/>) ; sinon un passant au caractère tiré.
        /// </summary>
        public static IReadOnlyList<StallVisitor> Visitors(StallClientBook clients, ArtisanStall stall, string zone, long day, IReadOnlyList<StallCustomer> customers)
        {
            if (clients is null) throw new ArgumentNullException(nameof(clients));
            if (customers is null) throw new ArgumentNullException(nameof(customers));
            string key = StallRules.DayKey(zone, stall.Id, day) + "/clients";
            var random = new Pcg32(Loot.Fnv1a(key), Loot.Fnv1a("stall-clients:" + stall.Id));
            var favourites = new string[clients.Regulars.Count];
            for (int i = 0; i < favourites.Length; i++) favourites[i] = Favourite(stall, clients.Regulars[i]);
            var came = new bool[favourites.Length];
            uint weights = 0;
            foreach (Traits t in Table) weights += (uint)t.Weight;
            var list = new List<StallVisitor>(customers.Count);
            foreach (StallCustomer c in customers)
            {
                // Toujours autant de tirages par client : un habitué de plus dans les données ne change pas les passants.
                int known = (int)random.NextBounded(100);
                uint pick = random.NextBounded(1_000_000), temper = random.NextBounded(weights);
                bool haggles = (int)random.NextBounded(100) < clients.HagglePercent;
                int open = (int)random.NextBounded(100), mood = (int)random.NextBounded(5) - 2;
                uint seed = random.NextBounded(1_000_000_000);
                int free = 0, found = -1;
                for (int i = 0; i < favourites.Length; i++) if (!came[i] && favourites[i] == c.Wish) free++;
                if (known < clients.RegularPercent && free > 0)
                    for (int i = 0, skip = (int)(pick % (uint)free); i < favourites.Length && found < 0; i++)
                        if (!came[i] && favourites[i] == c.Wish && skip-- == 0) found = i;
                if (found >= 0) came[found] = true;
                StallRegular? regular = found >= 0 ? clients.Regulars[found] : null;
                int nature = 0;
                for (int acc = Table[0].Weight; temper >= acc; acc += Table[nature].Weight) nature++;
                list.Add(new StallVisitor(c, regular, regular?.Temper ?? (StallTemper)nature, haggles, open, mood, seed));
            }
            return list.AsReadOnly();
        }

        /// <summary>La pièce préférée d'un habitué à cette échoppe, toujours la même (tirée une fois selon les poids de la demande).</summary>
        public static string Favourite(ArtisanStall stall, StallRegular regular)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            if (regular is null) throw new ArgumentNullException(nameof(regular));
            int total = 0;
            foreach (StallGood g in stall.Goods) total += g.Weight;
            int roll = (int)new Pcg32(Loot.Fnv1a("stall-regular/" + stall.Id + "/" + regular.Id), Loot.Fnv1a("stall-regular")).NextBounded((uint)total);
            foreach (StallGood g in stall.Goods)
                if ((roll -= g.Weight) < 0) return g.Item;
            return stall.Goods[stall.Goods.Count - 1].Item;
        }

        /// <summary><paramref name="percent"/> pour cent du prix affiché, arrondi vers lui (un rabais vers le haut, un supplément vers le bas).</summary>
        public static long At(long posted, int percent)
        {
            if (posted < 1) throw new ArgumentOutOfRangeException(nameof(posted));
            if (percent < 1) throw new ArgumentOutOfRangeException(nameof(percent));
            long raw = checked(posted * percent);
            return percent < 100 ? (raw + 99) / 100 : raw / 100;
        }

        /// <summary>
        /// La scène du client <paramref name="visitor"/> devant ces pièces, ou null s'il n'y a rien à marchander (il ne marchande pas, ou l'arrondi
        /// ramène son offre au prix affiché). Un habitué content (un bon prix la dernière fois) s'arrête toujours, pour donner un peu plus. <paramref name="room"/> : ce que le plafond du jour laisse encore gagner (le prix affiché y tient).
        /// </summary>
        public static StallScene? Open(StallClientBook clients, StallVisitor visitor, SavedStallSlot slot, bool fresh, int count, long posted, long room, StallCrowd crowd,
            int tier, SavedRegular? memory)
        {
            if (clients is null) throw new ArgumentNullException(nameof(clients));
            if (visitor is null) throw new ArgumentNullException(nameof(visitor));
            if (slot is null) throw new ArgumentNullException(nameof(slot));
            bool content = memory?.Deal == StallDeal.Less;
            if (!(visitor.Haggles || content) || posted > room) return null;
            Traits t = TraitsOf(visitor.Temper, slot, memory);
            int lowest = 100 - clients.DiscountPercent, highest = 100 + clients.PremiumPercent;
            bool gift = t.OpenMin > 100;
            int open = t.OpenMin + visitor.OpenRoll * (t.OpenMax - t.OpenMin + 1) / 100;
            // Il se souvient : un refus lui a appris que tu tiens tes prix, il demande moins de rabais.
            if (memory?.Deal == StallDeal.Refused && !gift) open += 3;
            open = Math.Max(lowest, Math.Min(gift ? highest : 99, open));
            int reserve = Math.Max(open, Math.Min(highest, t.Reserve + (visitor.Temper == StallTemper.Child ? Math.Max(0, visitor.MoodRoll) : Mood(visitor, slot, crowd, tier))));
            long max = Math.Min(room, At(posted, highest));
            long offer = Math.Min(max, At(posted, open));
            if (offer == posted) return null;
            return new StallScene
            {
                Visitor = visitor, Item = slot.Item, Quality = slot.Quality, Signed = slot.Signed, Fresh = fresh, Count = count, Posted = posted, Offer = offer, MaxCounter = max,
                Reserve = Math.Min(max, At(posted, reserve)), Mood = reserve < 98 ? StallMood.Tight : reserve <= 102 ? StallMood.Fair : StallMood.Keen, Memory = memory,
            };
        }

        /// <summary>
        /// Ce qui fait bouger son dernier prix (en points de pour cent) : la pièce (le double pour qui regarde la qualité), ce qu'il voulait ou non, le
        /// monde du jour, la fête, le temps, ta réputation de métier, et son humeur.
        /// </summary>
        private static int Mood(StallVisitor visitor, SavedStallSlot slot, StallCrowd crowd, int tier)
        {
            bool eye = visitor.Temper == StallTemper.Picky || visitor.Temper == StallTemper.Connoisseur;
            int piece = (slot.Quality == ItemQuality.Masterwork ? 4 : slot.Quality == ItemQuality.Superior ? 2 : 0) + (slot.Signed ? 2 : 0);
            if (eye) piece = piece == 0 ? -2 : piece * 2;
            int points = piece + (slot.Item == visitor.Customer.Wish ? 1 : -2) + 2 * crowd.Demand + (crowd.Festive ? 2 : 0);
            points += crowd.Weather == WeatherMood.Stormy ? -2 : crowd.Weather == WeatherMood.Rainy ? -1 : 0;
            return points + Math.Min(3, Math.Max(0, tier)) + visitor.MoodRoll;
        }

        private static Traits TraitsOf(StallTemper temper, SavedStallSlot slot, SavedRegular? memory) =>
            memory?.Deal == StallDeal.Less ? Content
            : temper == StallTemper.Connoisseur && (slot.Signed || slot.Quality != ItemQuality.Normal) ? Delighted : Table[(int)temper];

        /// <summary>
        /// Ce que fait le client de la réponse <paramref name="answer"/> (<paramref name="counter"/> : le prix d'une contre-offre, déjà dans les bornes).
        /// Accepter : vendu à son prix. Tenir le prix affiché : il soupire et le paie, comme si tu n'avais rien dit. Contre-offre : il la paie si elle ne
        /// dépasse pas son dernier prix ; un peu au-dessus, il coupe la poire en deux ; trop haut, il part, ou redit son dernier prix s'il n'est pas de ceux
        /// qui partent. On ne perd donc une vente qu'en demandant trop.
        /// </summary>
        public static StallReply Reply(StallScene scene, StallAnswer answer, long counter = 0)
        {
            if (scene is null) throw new ArgumentNullException(nameof(scene));
            Traits t = TraitsOf(scene.Visitor.Temper, new SavedStallSlot(scene.Item, scene.Quality, scene.Signed, 1), scene.Memory);
            if (answer == StallAnswer.Accept) return new StallReply(StallReplyKind.Sold, scene.Offer);
            if (answer == StallAnswer.Hold) return new StallReply(StallReplyKind.Sold, scene.Posted);
            if (counter <= scene.Reserve) return new StallReply(StallReplyKind.Sold, counter);
            if (t.Split > 0 && counter <= scene.Reserve + scene.Posted * t.Split / 100)
                return new StallReply(StallReplyKind.LastOffer, Math.Max(scene.Offer + 1, (scene.Offer + counter) / 2));
            return t.Leaves ? new StallReply(StallReplyKind.Left, 0) : new StallReply(StallReplyKind.LastOffer, scene.Reserve);
        }

        /// <summary>Ce que retient un habitué d'une vente à <paramref name="copper"/> : un bon prix s'il a gagné 5 % au moins, pas pour une pièce de moins.</summary>
        public static StallDeal DealOf(long posted, long copper) =>
            copper > posted ? StallDeal.More : checked(copper * 100) <= checked(posted * 95) ? StallDeal.Less : StallDeal.Posted;

        /// <summary>Il peut repartir sans rien si on demande trop (l'affichage le laisse deviner par ses paroles).</summary>
        public static bool CanLeave(StallTemper temper) => Table[(int)temper].Leaves;
    }
}
