using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Feasts;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>V3.24.6 : motif d'un refus à l'échoppe (rien n'a changé).</summary>
    public enum StallRefusal
    {
        None = 0,

        /// <summary>Partie sans catalogue des échoppes.</summary>
        NoStalls = 1,

        /// <summary>Échoppe inconnue du catalogue.</summary>
        Unknown = 2,

        /// <summary>Le personnage ne se tient pas à son étal (présent, vivant, à portée, hors combat).</summary>
        TooFar = 3,

        /// <summary>L'échoppe n'est pas louée.</summary>
        NotRented = 4,

        /// <summary>L'échoppe est déjà louée.</summary>
        AlreadyRented = 5,

        /// <summary>Pas assez de cuivre pour le loyer.</summary>
        NotEnoughMoney = 6,

        /// <summary>Place du sac ou case de l'étal vide, ou quantité hors de ce qu'elle contient.</summary>
        NothingThere = 7,

        /// <summary>Cette pièce ne se vend pas à cette échoppe (ou elle a des propriétés, de l'usure ou un travail de forge).</summary>
        NotSellable = 8,

        /// <summary>Pièce signée d'un autre : seules les pièces de ta main se vendent.</summary>
        NotYours = 9,

        /// <summary>Pas assez de pièces de ta main sans marque (achetées ou trouvées : elles ne se vendent pas à l'étal).</summary>
        NotMade = 10,

        /// <summary>Plus de place à l'étal (cases du palier toutes prises).</summary>
        StallFull = 11,

        /// <summary>Le sac ne peut pas reprendre ces pièces.</summary>
        BagFull = 12,

        /// <summary>Hors des heures du marché de l'échoppe (ou journée de l'échoppe pas encore à jour : avant le premier tick d'une session).</summary>
        Closed = 13,

        /// <summary>Plus aucun client aujourd'hui.</summary>
        NoCustomer = 14,

        /// <summary>Aucune commande offerte aujourd'hui (ou plus de commande en cours à livrer).</summary>
        NoOrder = 15,

        /// <summary>Une commande est déjà en cours.</summary>
        OrderPending = 16,

        /// <summary>Pas assez de pièces de ta main, de la qualité voulue, pour la commande.</summary>
        Missing = 17,

        /// <summary>La bourse ne peut pas recevoir ce cuivre.</summary>
        PurseFull = 18,

        /// <summary>Rien sur l'étal à montrer au client.</summary>
        Empty = 19,

        /// <summary>Le plafond de gains du jour de l'échoppe est atteint.</summary>
        CapReached = 20,

        /// <summary>
        /// Ces pièces sont emportées pour le combat de cette sortie (copies réservées à l'ouverture de la session) : elles se poseront après
        /// une halte (les pièces de ta main ne partent jamais au combat).
        /// </summary>
        Carried = 21,

        /// <summary>
        /// V3.24.6b (décision de Damien du 20 décembre 2026) : les étals se louent auprès du prévôt du marché (présent, vivant, à portée de
        /// parole de lui, hors combat), pas à l'étal.
        /// </summary>
        SeeProvost = 22,
    }

    /// <summary>V3.24.6 : sorte d'une nouvelle de l'échoppe.</summary>
    public enum StallNoticeKind
    {
        /// <summary>Un client a acheté, en personne.</summary>
        Sale = 0,

        /// <summary>Le commis a vendu en ton absence.</summary>
        ClerkSale = 1,

        /// <summary>Un client n'a rien trouvé à son goût (ou l'étal a atteint son plafond du jour).</summary>
        Passed = 2,

        /// <summary>La commande en cours n'a pas été livrée à temps : elle est perdue.</summary>
        OrderExpired = 3,

        /// <summary>La réputation de métier passe un palier.</summary>
        TierUp = 4,
    }

    /// <summary>V3.24.6 : une nouvelle de l'échoppe (vente, vente du commis, commande perdue, palier).</summary>
    public sealed class StallNotice
    {
        public StallNoticeKind Kind { get; }
        public string Stall { get; }
        public string? Item { get; }
        public ItemQuality Quality { get; }
        public int Count { get; }
        public long Copper { get; }

        /// <summary>Réputation de métier gagnée (vente en personne), ou palier atteint (<see cref="StallNoticeKind.TierUp"/>).</summary>
        public int Reputation { get; }

        /// <summary>Commande perdue (<see cref="StallNoticeKind.OrderExpired"/>), ou null.</summary>
        public string? Order { get; }

        /// <summary>Tick du monde de la nouvelle.</summary>
        public long Tick { get; }

        internal StallNotice(StallNoticeKind kind, string stall, string? item, ItemQuality quality, int count, long copper, int reputation, string? order, long tick)
        {
            Kind = kind;
            Stall = stall;
            Item = item;
            Quality = quality;
            Count = count;
            Copper = copper;
            Reputation = reputation;
            Order = order;
            Tick = tick;
        }
    }

    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30 ; sauvegarde v46) : les échoppes
    /// d'artisan du joueur en jeu, un seul moteur pour toutes, réglé par <c>stalls.json</c>. Distinctes des boutiques des marchands
    /// (<see cref="Market"/>, <c>ShopRules</c>) : l'échoppe est un étal du marché que le joueur loue une fois.
    /// <list type="bullet">
    /// <item><b>Pièces de ta main</b> : seules se posent les pièces que le personnage a fabriquées ou récoltées : une pièce signée de sa main,
    /// ou une pièce sans marque comptée parmi ses pièces faites (<see cref="SavedStalls.Made"/>, crédit pris à la pose, rendu à la reprise,
    /// toujours borné à ce que le sac en contient : <see cref="ClampMade"/>) : on ne pose jamais plus de pièces d'un objet qu'on n'en a fait
    /// et qu'on n'a pas encore laissées partir, donc acheter puis revendre ne rapporte rien.</item>
    /// <item><b>Clients</b> : la demande du jour (<see cref="StallRules.Customers"/>) passe aux heures du marché ; le joueur présent à son étal
    /// sert chacun (réputation de métier, les villageois une fois par jour tenu) ; il peut aussi héler les passants (le client suivant vient
    /// tout de suite). Absent, le commis vend au plus <see cref="ArtisanStall.ClerkDaily"/> pièces par jour, sans réputation.</item>
    /// <item><b>Plafond</b> : les ventes d'un jour (en personne et du commis) ne dépassent jamais le plafond de l'échoppe.</item>
    /// <item><b>Commandes</b> : une offre par jour au plus, une commande en cours au plus ; livrée à temps, cuivre, réputation de métier et,
    /// pendant sa fête, la monnaie de la fête ; ratée, rien n'est perdu sinon la commande.</item>
    /// </list>
    /// Tout refus est atomique (rien ne change) ; aucune puissance n'est gagnée.
    /// </summary>
    public sealed partial class WorldSession
    {
        private StallsBook? _stallsBook;
        private readonly List<StallNotice> _stallNotices = new List<StallNotice>();
        private readonly Dictionary<string, (long Day, IReadOnlyList<StallCustomer> Customers)> _stallCustomers =
            new Dictionary<string, (long, IReadOnlyList<StallCustomer>)>(StringComparer.Ordinal);

        /// <summary>Le catalogue des échoppes en jeu, ou null.</summary>
        public StallsBook? StallsBook => _stallsBook;

        /// <summary>Les échoppes du personnage (pièces de sa main, échoppes louées).</summary>
        public SavedStalls StallsState => _character.Stalls;

        /// <summary>Met le catalogue des échoppes en jeu (null : aucun).</summary>
        public void UseStalls(StallsBook? book)
        {
            _stallsBook = book;
            _stallCustomers.Clear();
        }

        /// <summary>Nouvelles des échoppes depuis le dernier appel, dans l'ordre ; la file est vidée.</summary>
        public IReadOnlyList<StallNotice> DrainStallNotices()
        {
            if (_stallNotices.Count == 0) return Array.Empty<StallNotice>();
            StallNotice[] drained = _stallNotices.ToArray();
            _stallNotices.Clear();
            return drained;
        }

        /// <summary>
        /// Pièces de ta main sans marque de <paramref name="item"/> à la qualité <paramref name="quality"/>, pas encore posées : le compte gardé,
        /// jamais plus que ce que le sac contient de ces pièces (relecture indépendante de la PR #408).
        /// </summary>
        public int MadeOf(string item, ItemQuality quality) => Math.Min(_character.Stalls.MadeOf(item, quality), UnsignedInBag(item, quality));

        /// <summary>L'échoppe dont le personnage tient l'étal (présent, vivant, à portée de son étal, dans sa zone), ou null.</summary>
        public ArtisanStall? StallInReach()
        {
            if (!(_stallsBook is StallsBook book) || Definition is null) return null;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p)) return null;
            foreach (ArtisanStall s in book.Stalls)
                if (s.Zone == Definition.Id && !ZonePopulations.Beyond(p, Fixed.Zero, s.At, Fixed.Zero, StallsValidator.HoldRange)) return s;
            return null;
        }

        /// <summary>Le personnage tient l'étal de <paramref name="stall"/> : à portée, et pas en combat.</summary>
        public bool HoldsStall(ArtisanStall stall) => ReferenceEquals(StallInReach(), stall) && !InCombat;

        /// <summary>
        /// V3.24.6b (décision de Damien du 20 décembre 2026) : le prévôt du marché du catalogue est à portée : histoire en jeu, PNJ connu,
        /// personnage présent et vivant dans la zone du prévôt, à <see cref="Narrative.TalkRange"/> de lui, hors combat. Faux sans prévôt.
        /// </summary>
        public bool ProvostInReach()
        {
            if (!(_stallsBook?.Provost is string provost) || !(Narrative is Narrative n) || !n.Book.HasNpc(provost) || InCombat) return false;
            Npc npc = n.Book.Npc(provost);
            if (!(((INarrativeWorld)this).PlayerPositionIn(NpcZone(npc)) is GroundVector p)) return false;
            return !ZonePopulations.Beyond(p, Fixed.Zero, NpcPosition(npc), Fixed.Zero, Narrative.TalkRange);
        }

        /// <summary>Prix d'une pièce à l'étal de <paramref name="stall"/>, au palier des villageois d'aujourd'hui.</summary>
        public long StallPrice(ArtisanStall stall, string item, ItemQuality quality)
        {
            StallsBook book = _stallsBook ?? throw new InvalidOperationException("Partie sans échoppes.");
            StallGood good = stall.Good(item) ?? throw new ArgumentException($"« {item} » ne se vend pas à l'échoppe « {stall.Id} ».", nameof(item));
            return StallRules.Price(book, good, quality, VillagersSellPercent);
        }

        /// <summary>Pour cent payés par les villageois selon leur palier (les mêmes que les marchands, <c>sellPrices</c> ; 100 sans histoire).</summary>
        private int VillagersSellPercent => Narrative is Narrative n ? n.Book.Reputation.SellPercent(n.StandingIndex("villagers")) : 100;

        /// <summary>Les clients d'aujourd'hui de <paramref name="stall"/>, dans l'ordre de leur venue (gardés pour la journée).</summary>
        public IReadOnlyList<StallCustomer> StallCustomers(ArtisanStall stall) => CustomersOn(stall, WorldDay);

        private IReadOnlyList<StallCustomer> CustomersOn(ArtisanStall stall, long day)
        {
            if (_stallCustomers.TryGetValue(stall.Id, out var cached) && cached.Day == day) return cached.Customers;
            bool market = MarketFestivalOn(day) != null;
            EdS.Domain.Time.CivilDate? civil = CivilDateOfDay(day);
            IReadOnlyList<string> marketFestivals = MarketDay?.Festivals ?? (IReadOnlyList<string>)Array.Empty<string>();
            bool festival = Narrative is Narrative n && n.Book.Festivals.Any(f => !marketFestivals.Contains(f.Id) && f.OnDay(day, civil));
            // La saison du jour : celle de sa date réelle si l'hôte la fournit, sinon celle du calendrier du jeu (comme SeasonIndex).
            string season = WorldCalendar.Seasons[civil is EdS.Domain.Time.CivilDate c ? (int)EdS.Domain.Time.SeasonCalendar.SeasonOf(c) : WorldCalendar.SeasonIndexOf(day)];
            WeatherMood mood = WorldWeather.Day(_storyZone ?? Zone.Id, day).Mood;
            IReadOnlyList<StallCustomer> list = StallRules.Customers(stall, stall.Zone, day, season, market, festival, mood);
            _stallCustomers[stall.Id] = (day, list);
            return list;
        }

        /// <summary>La commande que <paramref name="stall"/> offre maintenant (louée, aucune commande en cours, pas encore prise aujourd'hui), ou null.</summary>
        public StallOrder? StallOffer(ArtisanStall stall)
        {
            if (!(_character.Stalls.Of(stall.Id) is SavedStall s) || s.Order != null || s.Taken == WorldDay) return null;
            return StallRules.Offer(stall, stall.Zone, WorldDay, Season, f => FeastDay(f) is (long edition, long _) ? edition : (long?)null, s.Feasts, HasFact);
        }

        private void SetStall(SavedStall stall) => _character = _character.WithStalls(_character.Stalls.With(stall));

        // --- Pièces de ta main --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Une fabrication ou une récolte réussie : ses pièces sans marque d'un objet que vend une échoppe comptent parmi les pièces de ta main
        /// (au plus <see cref="SavedStalls.MaxMade"/>). Une pièce signée (pâtisserie de concours, chef-d'œuvre) porte déjà sa marque.
        /// </summary>
        private void StallMade(CraftEvent done, bool signed)
        {
            if (!(_stallsBook is StallsBook book) || signed || done.Count < 1 || done.Quality == ItemQuality.Masterwork) return;
            if (book.SellerOf(done.Item) is null) return;
            int had = _character.Stalls.MadeOf(done.Item, done.Quality);   // déjà bornée au sac d'avant la fabrication (Craft, Gather)
            int now = (int)Math.Min(SavedStalls.MaxMade, (long)had + done.Count);
            if (now != had) _character = _character.WithStalls(_character.Stalls.WithMade(done.Item, done.Quality, now));
        }

        /// <summary>
        /// Relecture indépendante de la PR #408 : pièces sans marque de <paramref name="item"/> à la qualité <paramref name="quality"/> dans
        /// le sac (réservées comprises), sans propriété, usure ni travail de forge.
        /// </summary>
        private int UnsignedInBag(string item, ItemQuality quality)
        {
            long total = 0;
            IReadOnlyList<ItemStack> stacks = Inventory.Stacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                ItemStack x = stacks[i];
                if (x.Item == item && x.SignedBy is null && x.Quality == quality && !x.IsRolled && x.Wear is null && !x.IsForged) total += x.Count;
            }
            return (int)Math.Min(int.MaxValue, total);
        }

        /// <summary>
        /// Relecture indépendante de la PR #408 : les pièces de ta main ne dépassent jamais ce que le sac contient de ces pièces sans marque.
        /// Une pièce sortie du sac autrement que posée à l'étal ou livrée (mangée, vendue au marchand, rangée au coffre, donnée, jetée) perd
        /// sa marque de fabrication pour de bon : racheter ensuite la même pièce ne la rend pas. Bornées à l'ouverture de la session et à chaque
        /// tick ; entre deux ticks, chaque lecture est bornée (<see cref="MadeOf"/>) et chaque geste accepté qui fait entrer des pièces (achat,
        /// rachat, coffre, dialogue, fabrication, récolte) garde le compte borné au sac d'avant l'entrée (<see cref="ClampedStalls"/>,
        /// <see cref="KeepMade"/>) ; un refus ne change rien (revue Codex de la PR #408) ; la sauvegarde écrit ce minimum.
        /// </summary>
        internal void ClampMade()
        {
            SavedStalls next = ClampedStalls();
            if (!ReferenceEquals(next, _character.Stalls)) _character = _character.WithStalls(next);
        }

        /// <summary>
        /// Revue Codex de la PR #408 : les échoppes avec les pièces de ta main bornées au sac d'à présent, sans rien changer (la même instance
        /// si rien n'est à borner). Un geste qui fait entrer des pièces (achat, rachat, coffre, dialogue, fabrication) la calcule avant l'entrée
        /// et ne la garde (<see cref="KeepMade"/>) que s'il est accepté : un refus ne change rien.
        /// </summary>
        private SavedStalls ClampedStalls()
        {
            SavedStalls stalls = _character.Stalls;
            SavedStalls next = stalls;
            foreach (SavedMade m in stalls.Made)
            {
                int bag = UnsignedInBag(m.Item, m.Quality);
                if (bag < m.Count) next = next.WithMade(m.Item, m.Quality, bag);
            }
            return next;
        }

        /// <summary>Garde les pièces de ta main de <paramref name="clamped"/> (calculées par <see cref="ClampedStalls"/>), sans toucher aux échoppes louées.</summary>
        private void KeepMade(SavedStalls clamped)
        {
            if (ReferenceEquals(clamped.Made, _character.Stalls.Made)) return;
            _character = _character.WithStalls(new SavedStalls(clamped.Made, _character.Stalls.Rented));
        }

        // --- Louer, poser, reprendre --------------------------------------------------------------------------------------------------

        /// <summary>
        /// Contrôles communs d'un geste à l'échoppe : catalogue, échoppe connue, louée ou non, journée à jour, tenue (à portée, hors combat).
        /// Revue Codex de la PR #408 : rien n'est rattrapé ni borné ici (un refus, ici ou plus loin dans le geste, ne change rien). La journée
        /// de l'échoppe est tenue à jour par chaque tick (le temps du monde n'avance qu'avec lui) ; une échoppe dont la journée n'est pas encore
        /// celle du monde (avant le premier tick d'une session) refuse le geste (<see cref="StallRefusal.Closed"/>). Les gestes lisent les
        /// pièces de ta main bornées au sac (<see cref="MadeOf"/>), sans les écrire avant d'être acceptés.
        /// </summary>
        private StallRefusal Need(string stall, bool rented, out ArtisanStall? def, out SavedStall? state)
        {
            def = null;
            state = null;
            if (!(_stallsBook is StallsBook book)) return StallRefusal.NoStalls;
            if (!(book.Stall(stall) is ArtisanStall s)) return StallRefusal.Unknown;
            def = s;
            state = _character.Stalls.Of(s.Id);
            if (rented && state is null) return StallRefusal.NotRented;
            if (!rented && state != null) return StallRefusal.AlreadyRented;
            if (state != null && state.Day != WorldDay) return StallRefusal.Closed;
            if (!HoldsStall(s)) return StallRefusal.TooFar;
            return StallRefusal.None;
        }

        /// <summary>
        /// Loue l'échoppe <paramref name="stall"/> (une fois pour toutes) : le loyer est payé, l'étal est vide, la journée commence avec les
        /// clients déjà passés aujourd'hui. V3.24.6b (décision de Damien du 20 décembre 2026) : avec un prévôt du marché au catalogue
        /// (version 2), la location se fait auprès de lui (<see cref="ProvostInReach"/>, sinon <see cref="StallRefusal.SeeProvost"/>), pour
        /// toutes les échoppes ; sans prévôt (catalogue de version 1), à l'étal, comme en V3.24.6. Une échoppe déjà louée (une sauvegarde
        /// d'avant le prévôt qui a loué la boulangerie à l'étal) le reste, telle quelle. Refus : rien ne change.
        /// </summary>
        public StallRefusal RentStall(string stall)
        {
            if (!(_stallsBook is StallsBook book)) return StallRefusal.NoStalls;
            if (!(book.Stall(stall) is ArtisanStall def)) return StallRefusal.Unknown;
            if (_character.Stalls.Of(def.Id) != null) return StallRefusal.AlreadyRented;
            if (book.Provost != null) { if (!ProvostInReach()) return StallRefusal.SeeProvost; }
            else if (!HoldsStall(def)) return StallRefusal.TooFar;
            if (_character.Money < def.Rent) return StallRefusal.NotEnoughMoney;
            int minute = Zone.Time.Minute;
            int passed = CustomersOn(def, WorldDay).Count(c => c.Minute <= minute);
            _character = _character.WithMoney(checked(_character.Money - def.Rent)).WithStalls(_character.Stalls.With(SavedStall.Rented(def.Id, WorldDay, passed)));
            return StallRefusal.None;
        }

        /// <summary>
        /// Pose <paramref name="count"/> pièces de la place <paramref name="place"/> du sac à l'étal de <paramref name="stall"/> : une pièce que
        /// l'échoppe vend, sans propriété, usure ni travail de forge ; signée de ta main, ou sans marque et comptée parmi tes pièces faites
        /// (le compte baisse d'autant). Elles rejoignent une case des mêmes pièces qui a de la place, puis des cases libres du palier ; tout doit
        /// tenir. Refus : rien ne change.
        /// </summary>
        public StallRefusal PlaceOnStall(string stall, int place, int count)
        {
            StallRefusal refusal = Need(stall, true, out ArtisanStall? def, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            if (place < 0 || place >= Inventory.Stacks.Count || count < 1) return StallRefusal.NothingThere;
            ItemStack stack = Inventory.Stacks[place];
            if (count > stack.Count) return StallRefusal.NothingThere;
            if (def!.Good(stack.Item) is null || stack.IsRolled || stack.Wear != null || stack.IsForged || !_items.TryGetItem(stack.Item, out ItemDefinition item))
                return StallRefusal.NotSellable;
            bool signed = stack.SignedBy != null;
            if (signed && stack.SignedBy != _character.Id) return StallRefusal.NotYours;
            if (!signed && stack.Quality == ItemQuality.Masterwork) return StallRefusal.NotYours;
            int made = signed ? 0 : MadeOf(stack.Item, stack.Quality);   // bornées au sac (revue Codex de la PR #408)
            if (!signed && made < count) return StallRefusal.NotMade;
            if (count > Inventory.AvailableAt(place)) return StallRefusal.Carried;
            List<SavedStallSlot>? slots = Fill(state!.Slots, def.TierOf(state.Reputation).Slots, stack.Item, stack.Quality, signed, count, Math.Max(1, item.Stack));
            if (slots is null) return StallRefusal.StallFull;
            Inventory trial = Inventory.Clone();
            if (trial.RemoveAt(place, count, out _) != InventoryRefusal.None) return StallRefusal.NothingThere;
            Inventory.CopyFrom(trial);
            SavedStalls next = _character.Stalls.With(state.WithSlots(slots));
            if (!signed) next = next.WithMade(stack.Item, stack.Quality, made - count);
            _character = _character.WithStalls(next);
            return StallRefusal.None;
        }

        /// <summary>Cases après la pose, ou null si tout ne tient pas (cases des mêmes pièces d'abord, dans l'ordre, puis cases libres).</summary>
        private static List<SavedStallSlot>? Fill(IReadOnlyList<SavedStallSlot> slots, int max, string item, ItemQuality quality, bool signed, int count, int perSlot)
        {
            var next = slots.ToList();
            int left = count;
            for (int i = 0; i < next.Count && left > 0; i++)
                if (next[i].SameAs(item, quality, signed) && next[i].Count < perSlot)
                {
                    int put = Math.Min(left, perSlot - next[i].Count);
                    next[i] = next[i].WithCount(next[i].Count + put);
                    left -= put;
                }
            while (left > 0 && next.Count < max)
            {
                int put = Math.Min(left, perSlot);
                next.Add(new SavedStallSlot(item, quality, signed, put));
                left -= put;
            }
            return left > 0 ? null : next;
        }

        /// <summary>
        /// Reprend toutes les pièces de la case <paramref name="slot"/> de l'étal : elles reviennent au sac (signées de ta main si elles
        /// l'étaient), et les pièces sans marque rejoignent tes pièces faites. Tout doit tenir dans le sac. Refus : rien ne change.
        /// </summary>
        public StallRefusal TakeFromStall(string stall, int slot)
        {
            StallRefusal refusal = Need(stall, true, out _, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            if (slot < 0 || slot >= state!.Slots.Count) return StallRefusal.NothingThere;
            SavedStallSlot s = state.Slots[slot];
            if (!_items.TryGetItem(s.Item, out _)) return StallRefusal.NotSellable;
            int madeBefore = s.Signed ? 0 : MadeOf(s.Item, s.Quality);   // bornées au sac d'avant la reprise (revue Codex de la PR #408)
            Inventory trial = Inventory.Clone();
            if (s.Signed || s.Quality != ItemQuality.Normal)
            {
                for (int i = 0; i < s.Count; i++)
                    if (trial.Add(new ItemStack(s.Item, 1, null, s.Quality, s.Signed ? _character.Id : null)) != InventoryRefusal.None) return StallRefusal.BagFull;
            }
            else if (trial.Add(s.Item, s.Count) != InventoryRefusal.None) return StallRefusal.BagFull;
            Inventory.CopyFrom(trial);
            SavedStalls next = _character.Stalls.With(state.WithSlots(state.Slots.Where((_, i) => i != slot)));
            if (!s.Signed)
                next = next.WithMade(s.Item, s.Quality, (int)Math.Min(SavedStalls.MaxMade, (long)madeBefore + s.Count));
            _character = _character.WithStalls(next);
            return StallRefusal.None;
        }

        // --- Clients ------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Hèle les passants : le client suivant du jour vient tout de suite à l'étal, que le joueur tient (aux heures du marché, quelque chose
        /// sur l'étal, plafond du jour pas atteint). Il achète ou passe son chemin (<paramref name="notice"/>). Refus : rien ne change.
        /// </summary>
        public StallRefusal CallCustomer(string stall, out StallNotice? notice)
        {
            notice = null;
            StallRefusal refusal = Need(stall, true, out ArtisanStall? def, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            int minute = Zone.Time.Minute;
            if (minute < def!.Open || minute >= def.Close) return StallRefusal.Closed;
            IReadOnlyList<StallCustomer> customers = CustomersOn(def, state!.Day);
            if (state.Served >= customers.Count) return StallRefusal.NoCustomer;
            if (state.Slots.Count == 0) return StallRefusal.Empty;
            if (state.Earned >= def.DailyCap) return StallRefusal.CapReached;
            int before = _stallNotices.Count;
            SetStall(Serve(def, state, customers[state.Served], true));
            notice = _stallNotices.Count > before ? _stallNotices[_stallNotices.Count - 1] : null;
            return StallRefusal.None;
        }

        /// <summary>
        /// Un client passe à l'étal : il prend la pièce qu'il voulait (la première case qui en a), sinon, selon son tirage, la première pièce de
        /// l'étal ; une ou deux, au prix de l'étal, sous le plafond du jour ; en ton absence, le commis vend (au plus ses pièces du jour), sans
        /// réputation. Rend l'échoppe après son passage (le client compte comme passé, qu'il achète ou non).
        /// </summary>
        private SavedStall Serve(ArtisanStall def, SavedStall state, StallCustomer customer, bool present)
        {
            SavedStall passed = state.WithDay(state.Day, Math.Min(SavedStalls.MaxClients, state.Served + 1), state.Sold, state.Clerk, state.Earned, state.Held);
            if (!present && state.Clerk >= def.ClerkDaily) return passed;
            int index = -1;
            for (int i = 0; i < state.Slots.Count && index < 0; i++) if (state.Slots[i].Item == customer.Wish && def.Good(state.Slots[i].Item) != null) index = i;
            if (index < 0 && customer.FallbackRoll < def.Demand.FallbackPercent)
                for (int i = 0; i < state.Slots.Count && index < 0; i++) if (def.Good(state.Slots[i].Item) != null) index = i;
            if (index < 0)
            {
                if (present) Notice(StallNoticeKind.Passed, def, customer.Wish, ItemQuality.Normal, 0, 0, 0);
                return passed;
            }
            SavedStallSlot slot = state.Slots[index];
            int count = Math.Min(customer.Count, slot.Count);
            if (!present) count = Math.Min(count, def.ClerkDaily - state.Clerk);
            long unit = StallPrice(def, slot.Item, slot.Quality);
            while (count > 0 && checked(state.Earned + unit * count) > def.DailyCap) count--;
            long copper = checked(unit * count);
            if (count == 0 || !Coins.TryAdd(_character.Money, copper, out long money))
            {
                if (present) Notice(StallNoticeKind.Passed, def, slot.Item, slot.Quality, 0, 0, 0);
                return passed;
            }
            var slots = state.Slots.ToList();
            if (slot.Count == count) slots.RemoveAt(index);
            else slots[index] = slot.WithCount(slot.Count - count);
            int gained = present ? (int)Math.Min(SavedStalls.MaxReputation, (long)def.SaleReputation * count) : 0;
            int reputation = StallRules.Gain(state.Reputation, gained);
            bool held = state.Held;
            if (present && !held)
            {
                held = true;
                // Les villageois : +1 par jour de marché tenu (proposition du plan). V3.24.6b : une fois par jour, quelle que soit l'échoppe
                // tenue (plusieurs échoppes tenues le même jour ne le comptent pas plusieurs fois).
                bool another = false;
                foreach (SavedStall other in _character.Stalls.Rented)
                    if (other.Id != def.Id && other.Held && other.Day == state.Day) another = true;
                if (!another) Narrative?.StallDayHeld(def.VillagersReputation);
            }
            _character = _character.WithMoney(money);
            SavedStall next = passed.WithSlots(slots).WithReputation(reputation)
                .WithDay(state.Day, passed.Served, present ? Math.Min(SavedStalls.MaxDaySales, state.Sold + count) : state.Sold,
                    present ? state.Clerk : state.Clerk + count, Math.Min(SavedStalls.MaxEarned, state.Earned + copper), held);
            Notice(present ? StallNoticeKind.Sale : StallNoticeKind.ClerkSale, def, slot.Item, slot.Quality, count, copper, reputation - state.Reputation);
            TierNotice(def, state.Reputation, reputation);
            return next;
        }

        private void Notice(StallNoticeKind kind, ArtisanStall def, string? item, ItemQuality quality, int count, long copper, int reputation, string? order = null) =>
            _stallNotices.Add(new StallNotice(kind, def.Id, item, quality, count, copper, reputation, order, Zone.WorldTick));

        private void TierNotice(ArtisanStall def, int before, int after)
        {
            int was = def.TierIndex(before), now = def.TierIndex(after);
            if (now > was) Notice(StallNoticeKind.TierUp, def, null, ItemQuality.Normal, 0, 0, now);
        }

        /// <summary>
        /// À chaque tick : pour chaque échoppe louée, la journée passée se finit (ses derniers clients, en ton absence : le commis), la nouvelle
        /// commence ; les clients dont l'heure est venue passent (servis par toi si tu tiens l'étal, sinon par le commis) ; une commande dont
        /// le dernier jour est passé est perdue. Rien d'autre ne change ; au plus les clients d'une journée par tick.
        /// </summary>
        private void StepStalls()
        {
            ClampMade();   // relecture indépendante de la PR #408 : les pièces de ta main bornées au sac, à chaque tick
            if (!(_stallsBook is StallsBook book) || _character.Stalls.Rented.Count == 0) return;
            long today = WorldDay;
            int minute = Zone.Time.Minute;
            foreach (SavedStall saved in _character.Stalls.Rented)
            {
                if (!(book.Stall(saved.Id) is ArtisanStall def)) continue;   // échoppe que le catalogue n'a plus : gardée telle quelle
                SavedStall s = saved;
                bool? present = null;
                if (s.Day < today)
                {
                    IReadOnlyList<StallCustomer> old = CustomersOn(def, s.Day);
                    while (s.Served < old.Count) s = Serve(def, s, old[s.Served], false);
                    s = s.WithDay(today, 0, 0, 0, 0, false);
                }
                if (s.Day == today)
                {
                    IReadOnlyList<StallCustomer> customers = CustomersOn(def, today);
                    while (s.Served < customers.Count && customers[s.Served].Minute <= minute)
                    {
                        present ??= HoldsStall(def);
                        s = Serve(def, s, customers[s.Served], present.Value);
                    }
                }
                if (s.Order is SavedStallOrder o && o.Due < today)
                {
                    Notice(StallNoticeKind.OrderExpired, def, def.Order(o.Id)?.Item, ItemQuality.Normal, 0, 0, 0, o.Id);
                    s = s.WithOrder(null, s.Taken, s.Orders, s.Feasts);
                }
                if (!ReferenceEquals(s, saved)) SetStall(s);
            }
        }

        // --- Commandes ----------------------------------------------------------------------------------------------------------------

        /// <summary>Prend la commande que l'échoppe offre aujourd'hui (une en cours au plus). Refus : rien ne change.</summary>
        public StallRefusal TakeOrder(string stall)
        {
            StallRefusal refusal = Need(stall, true, out ArtisanStall? def, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            if (state!.Order != null) return StallRefusal.OrderPending;
            if (!(StallOffer(def!) is StallOrder offer)) return StallRefusal.NoOrder;
            var feasts = state.Feasts.ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);
            if (offer.Festival != null && FeastDay(offer.Festival) is (long edition, long _)) feasts[offer.Festival] = edition;
            long due = Math.Min(SavedEvent.MaxDay, WorldDay + offer.Days);
            SetStall(state.WithOrder(new SavedStallOrder(offer.Id, due), WorldDay, state.Orders, feasts));
            return StallRefusal.None;
        }

        /// <summary>
        /// Pièces de ta main qui peuvent servir à la commande <paramref name="order"/>, dans l'ordre où elles partent : d'abord les cases de
        /// l'étal, puis le sac (pièces signées de ta main, puis pièces sans marque, au plus tes pièces faites de chaque qualité), chacune de la
        /// qualité voulue au moins.
        /// </summary>
        public int OrderPiecesAt(ArtisanStall stall, StallOrder order)
        {
            if (!(_character.Stalls.Of(stall.Id) is SavedStall s)) return 0;
            long total = s.Slots.Where(x => x.Item == order.Item && x.Quality >= order.Quality).Sum(x => (long)x.Count);
            total += Inventory.Stacks.Where((x, i) => x.Item == order.Item && x.SignedBy == _character.Id && x.Quality >= order.Quality).Sum(x => (long)x.Count);
            foreach (ItemQuality q in new[] { ItemQuality.Normal, ItemQuality.Superior })
                if (q >= order.Quality)
                    total += Math.Min(MadeOf(order.Item, q), UnsignedAvailable(order.Item, q));
            return (int)Math.Min(int.MaxValue, total);
        }

        /// <summary>Pièces sans marque de <paramref name="item"/> à la qualité <paramref name="quality"/> que le sac peut donner (hors réserve).</summary>
        private int UnsignedAvailable(string item, ItemQuality quality)
        {
            int total = 0;
            for (int i = 0; i < Inventory.Stacks.Count; i++)
            {
                ItemStack x = Inventory.Stacks[i];
                if (x.Item == item && x.SignedBy is null && x.Quality == quality && !x.IsRolled && x.Wear is null && !x.IsForged)
                    total = checked(total + Inventory.AvailableAt(i));
            }
            return total;
        }

        /// <summary>
        /// Livre la commande en cours à l'étal de <paramref name="stall"/> avec des pièces de ta main (<see cref="OrderPiecesAt"/>) : cuivre,
        /// réputation de métier et, si c'est la commande d'une fête qui a lieu, la monnaie de son activité (une fois par jour de fête, comme
        /// les autres activités ; <paramref name="events"/>). Refus : rien ne change.
        /// </summary>
        public StallRefusal DeliverOrder(string stall, out long reward, out IReadOnlyList<StoryEvent> events)
        {
            reward = 0;
            var news = new List<StoryEvent>();
            events = news;
            StallRefusal refusal = Need(stall, true, out ArtisanStall? def, out SavedStall? state);
            if (refusal != StallRefusal.None) return refusal;
            if (!(state!.Order is SavedStallOrder current) || !(def!.Order(current.Id) is StallOrder order)) return StallRefusal.NoOrder;
            if (OrderPiecesAt(def, order) < order.Count) return StallRefusal.Missing;
            if (!Coins.TryAdd(_character.Money, order.Reward, out long money)) return StallRefusal.PurseFull;
            // Les pièces partent : cases de l'étal d'abord, puis le sac (signées de ta main, puis sans marque, au plus tes pièces faites).
            int left = order.Count;
            var slots = state.Slots.ToList();
            for (int i = 0; i < slots.Count && left > 0;)
            {
                if (slots[i].Item == order.Item && slots[i].Quality >= order.Quality)
                {
                    int take = Math.Min(left, slots[i].Count);
                    left -= take;
                    if (take == slots[i].Count) { slots.RemoveAt(i); continue; }
                    slots[i] = slots[i].WithCount(slots[i].Count - take);
                }
                i++;
            }
            Inventory trial = Inventory.Clone();
            for (int i = trial.Stacks.Count - 1; i >= 0 && left > 0; i--)
            {
                ItemStack x = trial.Stacks[i];
                if (x.Item != order.Item || x.SignedBy != _character.Id || x.Quality < order.Quality) continue;
                int take = Math.Min(left, trial.AvailableAt(i));
                if (take > 0 && trial.RemoveAt(i, take, out _) == InventoryRefusal.None) left -= take;
            }
            SavedStalls made = _character.Stalls;
            foreach (ItemQuality q in new[] { ItemQuality.Normal, ItemQuality.Superior })
            {
                if (q < order.Quality || left == 0) continue;
                int credit = Math.Min(made.MadeOf(order.Item, q), UnsignedInBag(order.Item, q));   // bornées au sac (revue Codex de la PR #408)
                for (int i = trial.Stacks.Count - 1; i >= 0 && left > 0 && credit > 0; i--)
                {
                    ItemStack x = trial.Stacks[i];
                    if (x.Item != order.Item || x.SignedBy != null || x.Quality != q || x.IsRolled || x.Wear != null || x.IsForged) continue;
                    int take = Math.Min(Math.Min(left, credit), trial.AvailableAt(i));
                    if (take < 1 || trial.RemoveAt(i, take, out _) != InventoryRefusal.None) continue;
                    left -= take;
                    credit -= take;
                }
                made = made.WithMade(order.Item, q, credit);
            }
            if (left > 0) return StallRefusal.Missing;   // déjà compté plus haut : ne devrait pas arriver ; rien n'a changé
            Inventory.CopyFrom(trial);
            int reputation = StallRules.Gain(state.Reputation, order.Reputation);
            SavedStall next = state.WithSlots(slots).WithReputation(reputation)
                .WithOrder(null, state.Taken, Math.Min(SavedStalls.MaxOrders, state.Orders + 1), state.Feasts);
            _character = _character.WithMoney(money).WithStalls(made.With(next));
            reward = order.Reward;
            TierNotice(def, state.Reputation, reputation);
            // Commande de fête, pendant sa fête : la monnaie de son activité (une activité de fête de plus, règles du 17 novembre 2026).
            if (order.Festival != null && order.Activity != null && _feasts is FeastBook feasts && feasts.Of(order.Festival) is Feast feast
                && feast.Activity(order.Activity) is FeastActivity activity && FeastDay(order.Festival) is (long edition, long day)
                && FeastRules.Earn(_character.Feasts, feasts, order.Festival, activity.Id, edition, day, out SavedFeasts after, out FeastGain gain) == FeastRefusal.None)
            {
                SetFeasts(after);
                FeastNews(feast, activity, gain, edition, news);
            }
            return StallRefusal.None;
        }
    }
}
