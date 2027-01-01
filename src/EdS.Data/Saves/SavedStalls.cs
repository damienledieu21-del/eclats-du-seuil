using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.24.6 (sauvegarde v46) : pièces « de ta main » d'un objet et d'une qualité, pas encore posées à l'étal : le compte de ce que le
    /// personnage a fabriqué ou récolté (sans marque : une pièce signée porte déjà la sienne). Une pièce posée à l'étal en prend une ; reprise
    /// de l'étal, elle la rend. C'est la règle « seules les pièces fabriquées par le joueur se vendent » (décision de Damien du 19 décembre
    /// 2026) : on ne pose jamais plus de pièces d'un objet qu'on n'en a fait, donc acheter puis revendre ne rapporte rien.
    /// </summary>
    public sealed class SavedMade
    {
        public string Item { get; }

        /// <summary>Qualité normale ou supérieure (un chef-d'œuvre est toujours signé : il ne se compte pas ici).</summary>
        public ItemQuality Quality { get; }

        public int Count { get; }

        /// <summary>
        /// V3.24.6d (version 48) : parmi <see cref="Count"/>, les pièces prises le jour du monde <see cref="FreshDay"/> (poissons : fraîches ce
        /// jour-là seulement) ; 0 : aucune.
        /// </summary>
        public int Fresh { get; }

        /// <summary>Jour du monde de la prise des pièces fraîches, ou −1 sans pièce fraîche.</summary>
        public long FreshDay { get; }

        public SavedMade(string item, ItemQuality quality, int count, int fresh = 0, long freshDay = -1)
        {
            if (!SaveValidator.IsItemId(item)) throw new ArgumentException($"Objet « {item} » hors du format des sauvegardes.", nameof(item));
            if (quality == ItemQuality.Masterwork) throw new ArgumentException("Un chef-d'œuvre est signé : il ne se compte pas parmi les pièces sans marque.", nameof(quality));
            if (count < 1 || count > SavedStalls.MaxMade) throw new ArgumentOutOfRangeException(nameof(count), $"De 1 à {SavedStalls.MaxMade} pièces.");
            if (fresh < 0 || fresh > count) throw new ArgumentOutOfRangeException(nameof(fresh), "Pièces fraîches : de 0 au nombre de pièces.");
            if (fresh == 0 ? freshDay != -1 : freshDay < 0 || freshDay > SavedEvent.MaxDay)
                throw new ArgumentOutOfRangeException(nameof(freshDay), $"Jour de la prise hors de [0, {SavedEvent.MaxDay}], ou donné sans pièce fraîche.");
            Item = item;
            Quality = quality;
            Count = count;
            Fresh = fresh;
            FreshDay = freshDay;
        }
    }

    /// <summary>V3.24.6 : une case de l'étal : des pièces du même objet, de la même qualité, signées de la main du joueur ou non.</summary>
    public sealed class SavedStallSlot
    {
        public string Item { get; }
        public ItemQuality Quality { get; }

        /// <summary>Pièces signées du personnage (pâtisserie de concours, chef-d'œuvre) : elles lui reviennent signées.</summary>
        public bool Signed { get; }

        public int Count { get; }

        /// <summary>V3.24.6d (version 48) : jour du monde de la prise de ces pièces, encore fraîches ce jour-là (poissons) ; −1 : sans fraîcheur.</summary>
        public long FreshDay { get; }

        public SavedStallSlot(string item, ItemQuality quality, bool signed, int count, long freshDay = -1)
        {
            if (!SaveValidator.IsItemId(item)) throw new ArgumentException($"Objet « {item} » hors du format des sauvegardes.", nameof(item));
            if (quality == ItemQuality.Masterwork && !signed) throw new ArgumentException("Un chef-d'œuvre est toujours signé.", nameof(signed));
            if (count < 1 || count > SavedStalls.MaxSlotCount) throw new ArgumentOutOfRangeException(nameof(count), $"De 1 à {SavedStalls.MaxSlotCount} pièces par case.");
            if (freshDay < -1 || freshDay > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(freshDay), $"Jour de la prise hors de [0, {SavedEvent.MaxDay}].");
            FreshDay = freshDay;
            Item = item;
            Quality = quality;
            Signed = signed;
            Count = count;
        }

        /// <summary>Même case, avec <paramref name="count"/> pièces.</summary>
        public SavedStallSlot WithCount(int count) => new SavedStallSlot(Item, Quality, Signed, count, FreshDay);

        /// <summary>Mêmes pièces (objet, qualité, marque, et jour de la prise pour des pièces fraîches).</summary>
        public bool SameAs(string item, ItemQuality quality, bool signed, long freshDay = -1) =>
            Item == item && Quality == quality && Signed == signed && FreshDay == freshDay;
    }

    /// <summary>V3.24.6 : la commande spéciale acceptée d'une échoppe et le dernier jour du monde où elle se livre.</summary>
    public sealed class SavedStallOrder
    {
        public string Id { get; }
        public long Due { get; }

        public SavedStallOrder(string id, long due)
        {
            if (!SavedRebuild.IsLocalId(id)) throw new ArgumentException($"Commande « {id} » hors du format des sauvegardes.", nameof(id));
            if (due < 0 || due > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(due), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            Id = id;
            Due = due;
        }
    }

    /// <summary>V3.30.0 (sauvegarde v49) : comment s'est fini le dernier passage d'un habitué à l'étal.</summary>
    public enum StallDeal
    {
        /// <summary>Il a payé le prix affiché.</summary>
        Posted = 0,

        /// <summary>Il a payé moins (un bon prix).</summary>
        Less = 1,

        /// <summary>Il a payé plus.</summary>
        More = 2,

        /// <summary>Il est reparti sans rien après avoir marchandé.</summary>
        Refused = 3,
    }

    /// <summary>
    /// V3.30.0 (sauvegarde v49) : ce dont se souvient un habitué d'une échoppe : le jour du monde de son dernier passage en personne, la pièce et
    /// comment il l'a eue (ou pas). Rien d'autre n'est gardé d'un client : son caractère et ses envies se recalculent.
    /// </summary>
    public sealed class SavedRegular
    {
        /// <summary>Noms écrits dans la sauvegarde, dans l'ordre de <see cref="StallDeal"/>.</summary>
        public static readonly IReadOnlyList<string> DealNames = new[] { "posted", "less", "more", "refused" };

        public string Id { get; }
        public long Day { get; }
        public string Item { get; }
        public StallDeal Deal { get; }

        public SavedRegular(string id, long day, string item, StallDeal deal)
        {
            if (!SavedRebuild.IsLocalId(id)) throw new ArgumentException($"Habitué « {id} » hors du format des sauvegardes.", nameof(id));
            if (day < 0 || day > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            if (!SaveValidator.IsItemId(item)) throw new ArgumentException($"Objet « {item} » hors du format des sauvegardes.", nameof(item));
            if (deal < StallDeal.Posted || deal > StallDeal.Refused) throw new ArgumentOutOfRangeException(nameof(deal));
            Id = id;
            Day = day;
            Item = item;
            Deal = deal;
        }
    }

    /// <summary>
    /// V3.24.6 (sauvegarde v46) : une échoppe louée par le personnage : sa réputation de métier (0 à <see cref="SavedStalls.MaxReputation"/>),
    /// ses cases, la journée en cours (<see cref="Day"/> : clients passés, pièces vendues en personne et par le commis, cuivre gagné, jour tenu),
    /// la commande acceptée, le jour où la dernière commande a été prise, les commandes livrées et la dernière édition de chaque fête dont la
    /// commande a été prise.
    /// </summary>
    public sealed class SavedStall
    {
        public string Id { get; }
        public int Reputation { get; }
        public IReadOnlyList<SavedStallSlot> Slots { get; }

        /// <summary>Jour du monde de la journée en cours de l'échoppe.</summary>
        public long Day { get; }

        /// <summary>Clients du jour déjà passés (servis ou non), dans l'ordre de leur venue.</summary>
        public int Served { get; }

        /// <summary>Pièces vendues en personne ce jour-là.</summary>
        public int Sold { get; }

        /// <summary>Pièces vendues par le commis ce jour-là (au plus le nombre de l'échoppe : trois pour Firmin).</summary>
        public int Clerk { get; }

        /// <summary>Cuivre gagné ce jour-là (ventes en personne et du commis), sous le plafond du jour de l'échoppe.</summary>
        public long Earned { get; }

        /// <summary>Le jour de marché a été tenu (une vente en personne) : les villageois l'ont déjà compté.</summary>
        public bool Held { get; }

        public SavedStallOrder? Order { get; }

        /// <summary>Jour du monde où la dernière commande a été prise (−1 : jamais) : l'offre de ce jour-là n'est plus faite.</summary>
        public long Taken { get; }

        /// <summary>Commandes livrées en tout.</summary>
        public int Orders { get; }

        /// <summary>Par fête d'Orsédia, l'édition dont la commande de fête a été prise (une par fête et par édition).</summary>
        public IReadOnlyDictionary<string, long> Feasts { get; }

        /// <summary>V3.30.0 (version 49) : ce dont se souviennent ses habitués (ordre ordinal, au plus <see cref="SavedStalls.MaxRegulars"/>).</summary>
        public IReadOnlyList<SavedRegular> Regulars { get; }

        public SavedStall(string id, int reputation, IEnumerable<SavedStallSlot> slots, long day, int served, int sold, int clerk, long earned, bool held,
            SavedStallOrder? order = null, long taken = -1, int orders = 0, IEnumerable<KeyValuePair<string, long>>? feasts = null, IEnumerable<SavedRegular>? regulars = null)
        {
            List<SavedRegular> known = (regulars ?? Array.Empty<SavedRegular>()).ToList();
            if (known.Any(x => x is null)) throw new ArgumentNullException(nameof(regulars));
            if (known.Count > SavedStalls.MaxRegulars) throw new ArgumentException($"Au plus {SavedStalls.MaxRegulars} habitués.", nameof(regulars));
            if (known.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != known.Count) throw new ArgumentException("Habitué en double.", nameof(regulars));
            Regulars = known.OrderBy(x => x.Id, StringComparer.Ordinal).ToList().AsReadOnly();
            if (!SavedRebuild.IsLocalId(id)) throw new ArgumentException($"Échoppe « {id} » hors du format des sauvegardes.", nameof(id));
            if (reputation < 0 || reputation > SavedStalls.MaxReputation) throw new ArgumentOutOfRangeException(nameof(reputation), $"Réputation de 0 à {SavedStalls.MaxReputation}.");
            List<SavedStallSlot> list = (slots ?? throw new ArgumentNullException(nameof(slots))).ToList();
            if (list.Count > SavedStalls.MaxSlots) throw new ArgumentException($"Au plus {SavedStalls.MaxSlots} cases.", nameof(slots));
            if (list.Any(s => s is null)) throw new ArgumentNullException(nameof(slots));
            if (day < 0 || day > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            if (served < 0 || served > SavedStalls.MaxClients) throw new ArgumentOutOfRangeException(nameof(served), $"De 0 à {SavedStalls.MaxClients} clients.");
            if (sold < 0 || sold > SavedStalls.MaxDaySales) throw new ArgumentOutOfRangeException(nameof(sold), $"De 0 à {SavedStalls.MaxDaySales} pièces.");
            if (clerk < 0 || clerk > SavedStalls.MaxDaySales) throw new ArgumentOutOfRangeException(nameof(clerk), $"De 0 à {SavedStalls.MaxDaySales} pièces.");
            if (earned < 0 || earned > SavedStalls.MaxEarned) throw new ArgumentOutOfRangeException(nameof(earned), $"De 0 à {SavedStalls.MaxEarned} cuivre.");
            if (taken < -1 || taken > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(taken), $"Jour hors de [−1, {SavedEvent.MaxDay}].");
            if (orders < 0 || orders > SavedStalls.MaxOrders) throw new ArgumentOutOfRangeException(nameof(orders), $"De 0 à {SavedStalls.MaxOrders} commandes.");
            var map = new SortedDictionary<string, long>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, long> f in feasts ?? Array.Empty<KeyValuePair<string, long>>())
            {
                if (f.Key is null || f.Key.Length > 200 || !f.Key.StartsWith("festival.", StringComparison.Ordinal))
                    throw new ArgumentException($"Fête « {f.Key} » hors du format des sauvegardes.", nameof(feasts));
                if (f.Value < 0 || f.Value > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(feasts), "Édition hors des bornes.");
                if (map.ContainsKey(f.Key)) throw new ArgumentException($"Fête « {f.Key} » en double.", nameof(feasts));
                map[f.Key] = f.Value;
            }
            if (map.Count > SavedStalls.MaxFeasts) throw new ArgumentException($"Au plus {SavedStalls.MaxFeasts} fêtes.", nameof(feasts));
            Id = id;
            Reputation = reputation;
            Slots = list.AsReadOnly();
            Day = day;
            Served = served;
            Sold = sold;
            Clerk = clerk;
            Earned = earned;
            Held = held;
            Order = order;
            Taken = taken;
            Orders = orders;
            Feasts = new System.Collections.ObjectModel.ReadOnlyDictionary<string, long>(new Dictionary<string, long>(map, StringComparer.Ordinal));
        }

        /// <summary>Échoppe tout juste louée, le jour <paramref name="day"/>, <paramref name="served"/> clients du jour déjà passés.</summary>
        public static SavedStall Rented(string id, long day, int served) => new SavedStall(id, 0, Array.Empty<SavedStallSlot>(), day, served, 0, 0, 0, false);

        public SavedStall WithSlots(IEnumerable<SavedStallSlot> slots) =>
            new SavedStall(Id, Reputation, slots, Day, Served, Sold, Clerk, Earned, Held, Order, Taken, Orders, Feasts, Regulars);

        public SavedStall WithReputation(int reputation) =>
            new SavedStall(Id, reputation, Slots, Day, Served, Sold, Clerk, Earned, Held, Order, Taken, Orders, Feasts, Regulars);

        /// <summary>Même échoppe, à la journée donnée.</summary>
        public SavedStall WithDay(long day, int served, int sold, int clerk, long earned, bool held) =>
            new SavedStall(Id, Reputation, Slots, day, served, sold, clerk, earned, held, Order, Taken, Orders, Feasts, Regulars);

        public SavedStall WithOrder(SavedStallOrder? order, long taken, int orders, IEnumerable<KeyValuePair<string, long>> feasts) =>
            new SavedStall(Id, Reputation, Slots, Day, Served, Sold, Clerk, Earned, Held, order, taken, orders, feasts, Regulars);

        /// <summary>V3.30.0 : même échoppe, l'habitué <paramref name="regular"/> se souvient de ce passage (le précédent est oublié).</summary>
        public SavedStall WithRegular(SavedRegular regular) =>
            new SavedStall(Id, Reputation, Slots, Day, Served, Sold, Clerk, Earned, Held, Order, Taken, Orders, Feasts,
                Regulars.Where(x => x.Id != (regular ?? throw new ArgumentNullException(nameof(regular))).Id).Concat(new[] { regular }));

        /// <summary>V3.30.0 : ce dont se souvient l'habitué <paramref name="id"/>, ou null (jamais venu).</summary>
        public SavedRegular? Regular(string? id)
        {
            for (int i = 0; i < Regulars.Count; i++) if (Regulars[i].Id == id) return Regulars[i];
            return null;
        }

        /// <summary>Pièces posées à l'étal en tout.</summary>
        public int Pieces => Slots.Sum(s => s.Count);
    }

    /// <summary>
    /// V3.24.6d (sauvegarde v48, décision 10 de Damien du 19 décembre 2026) : les commandes croisées du personnage : celle en cours et son
    /// dernier jour, le jour où la dernière a été prise (−1 : jamais) et combien il en a livré.
    /// </summary>
    public sealed class SavedCrossOrders
    {
        public static readonly SavedCrossOrders Empty = new SavedCrossOrders(null, -1, 0);

        public SavedStallOrder? Order { get; }
        public long Taken { get; }
        public int Done { get; }

        public bool IsEmpty => Order is null && Taken < 0 && Done == 0;

        public SavedCrossOrders(SavedStallOrder? order, long taken, int done)
        {
            if (taken < -1 || taken > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(taken), $"Jour hors de [−1, {SavedEvent.MaxDay}].");
            if (done < 0 || done > SavedStalls.MaxOrders) throw new ArgumentOutOfRangeException(nameof(done), $"De 0 à {SavedStalls.MaxOrders} commandes.");
            if (taken < 0 && (order != null || done > 0)) throw new ArgumentException("Une commande croisée en cours ou livrée a un jour où elle a été prise.", nameof(taken));
            Order = order;
            Taken = taken;
            Done = done;
        }
    }

    /// <summary>
    /// V3.24.6 (sauvegarde v46, décisions de Damien du 19 décembre 2026, 20 h 30) : les échoppes du personnage (<c>character.stalls</c>, à part
    /// des boutiques des marchands) : les pièces de sa main pas encore posées (<see cref="Made"/>, par objet et qualité, ordre ordinal) et les
    /// échoppes louées (<see cref="Rented"/>, ordre ordinal de leur identifiant). V3.24.6d (v48) : les commandes croisées (<see cref="Cross"/>).
    /// </summary>
    public sealed class SavedStalls
    {
        /// <summary>Bornes techniques.</summary>
        public const int MaxStalls = 16, MaxSlots = 16, MaxSlotCount = 999, MaxMade = 9_999, MaxMadeEntries = 256, MaxReputation = 1000,
            MaxClients = 64, MaxDaySales = 999, MaxOrders = 1_000_000, MaxFeasts = 32, MaxRegulars = 32;

        /// <summary>Cuivre gagné en un jour au plus (borne technique, au-dessus de tout plafond d'échoppe).</summary>
        public const long MaxEarned = 1_000_000;

        public static readonly SavedStalls Empty = new SavedStalls(Array.Empty<SavedMade>(), Array.Empty<SavedStall>());

        public IReadOnlyList<SavedMade> Made { get; }
        public IReadOnlyList<SavedStall> Rented { get; }

        /// <summary>V3.24.6d (version 48) : commandes croisées entre métiers.</summary>
        public SavedCrossOrders Cross { get; }

        public bool IsEmpty => Made.Count == 0 && Rented.Count == 0 && Cross.IsEmpty;

        /// <exception cref="ArgumentException">Doublon, trop d'entrées.</exception>
        public SavedStalls(IEnumerable<SavedMade> made, IEnumerable<SavedStall> rented, SavedCrossOrders? cross = null)
        {
            Cross = cross ?? SavedCrossOrders.Empty;
            List<SavedMade> m = (made ?? throw new ArgumentNullException(nameof(made))).ToList();
            List<SavedStall> s = (rented ?? throw new ArgumentNullException(nameof(rented))).ToList();
            if (m.Any(x => x is null) || s.Any(x => x is null)) throw new ArgumentNullException(nameof(made));
            if (m.Count > MaxMadeEntries) throw new ArgumentException($"Au plus {MaxMadeEntries} pièces de ta main.", nameof(made));
            if (s.Count > MaxStalls) throw new ArgumentException($"Au plus {MaxStalls} échoppes.", nameof(rented));
            if (m.Select(x => (x.Item, x.Quality)).Distinct().Count() != m.Count) throw new ArgumentException("Pièces de ta main en double.", nameof(made));
            if (s.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != s.Count) throw new ArgumentException("Échoppe en double.", nameof(rented));
            Made = m.OrderBy(x => x.Item, StringComparer.Ordinal).ThenBy(x => x.Quality).ToList().AsReadOnly();
            Rented = s.OrderBy(x => x.Id, StringComparer.Ordinal).ToList().AsReadOnly();
        }

        /// <summary>Pièces de ta main de <paramref name="item"/> à la qualité <paramref name="quality"/>, pas encore posées.</summary>
        public int MadeOf(string item, ItemQuality quality)
        {
            for (int i = 0; i < Made.Count; i++) if (Made[i].Item == item && Made[i].Quality == quality) return Made[i].Count;
            return 0;
        }

        /// <summary>L'échoppe louée <paramref name="id"/>, ou null.</summary>
        public SavedStall? Of(string id)
        {
            for (int i = 0; i < Rented.Count; i++) if (Rented[i].Id == id) return Rented[i];
            return null;
        }

        /// <summary>V3.24.6d : parmi elles, celles prises le jour <paramref name="day"/> (fraîches ce jour-là).</summary>
        public int FreshOf(string item, ItemQuality quality, long day)
        {
            for (int i = 0; i < Made.Count; i++) if (Made[i].Item == item && Made[i].Quality == quality) return Made[i].FreshDay == day ? Made[i].Fresh : 0;
            return 0;
        }

        /// <summary>
        /// Mêmes échoppes, avec <paramref name="count"/> pièces de ta main de cet objet à cette qualité (0 : l'entrée disparaît). V3.24.6d : les
        /// pièces qui partent sont d'abord les moins fraîches (les fraîches gardées, au plus <paramref name="count"/>).
        /// </summary>
        public SavedStalls WithMade(string item, ItemQuality quality, int count)
        {
            SavedMade? old = Made.FirstOrDefault(x => x.Item == item && x.Quality == quality);
            return WithMade(item, quality, count, Math.Min(Math.Max(0, count), old?.Fresh ?? 0), old?.FreshDay ?? -1);
        }

        /// <summary>V3.24.6d : de même, dont <paramref name="fresh"/> prises le jour <paramref name="freshDay"/> (sans effet si 0).</summary>
        public SavedStalls WithMade(string item, ItemQuality quality, int count, int fresh, long freshDay)
        {
            var list = Made.Where(x => !(x.Item == item && x.Quality == quality)).ToList();
            if (count > 0) list.Add(new SavedMade(item, quality, count, fresh, fresh > 0 ? freshDay : -1));
            return new SavedStalls(list, Rented, Cross);
        }

        /// <summary>Mêmes pièces de ta main, avec l'échoppe <paramref name="stall"/> (remplacée ou ajoutée).</summary>
        public SavedStalls With(SavedStall stall) =>
            new SavedStalls(Made, Rented.Where(x => x.Id != (stall ?? throw new ArgumentNullException(nameof(stall))).Id).Concat(new[] { stall }), Cross);

        /// <summary>V3.24.6d : mêmes pièces et échoppes, avec les commandes croisées <paramref name="cross"/>.</summary>
        public SavedStalls WithCross(SavedCrossOrders cross) => new SavedStalls(Made, Rented, cross ?? throw new ArgumentNullException(nameof(cross)));
    }
}
