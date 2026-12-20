using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.24.6 (sauvegarde v45) : pièces « de ta main » d'un objet et d'une qualité, pas encore posées à l'étal : le compte de ce que le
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

        public SavedMade(string item, ItemQuality quality, int count)
        {
            if (!SaveValidator.IsItemId(item)) throw new ArgumentException($"Objet « {item} » hors du format des sauvegardes.", nameof(item));
            if (quality == ItemQuality.Masterwork) throw new ArgumentException("Un chef-d'œuvre est signé : il ne se compte pas parmi les pièces sans marque.", nameof(quality));
            if (count < 1 || count > SavedStalls.MaxMade) throw new ArgumentOutOfRangeException(nameof(count), $"De 1 à {SavedStalls.MaxMade} pièces.");
            Item = item;
            Quality = quality;
            Count = count;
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

        public SavedStallSlot(string item, ItemQuality quality, bool signed, int count)
        {
            if (!SaveValidator.IsItemId(item)) throw new ArgumentException($"Objet « {item} » hors du format des sauvegardes.", nameof(item));
            if (quality == ItemQuality.Masterwork && !signed) throw new ArgumentException("Un chef-d'œuvre est toujours signé.", nameof(signed));
            if (count < 1 || count > SavedStalls.MaxSlotCount) throw new ArgumentOutOfRangeException(nameof(count), $"De 1 à {SavedStalls.MaxSlotCount} pièces par case.");
            Item = item;
            Quality = quality;
            Signed = signed;
            Count = count;
        }

        /// <summary>Même case, avec <paramref name="count"/> pièces.</summary>
        public SavedStallSlot WithCount(int count) => new SavedStallSlot(Item, Quality, Signed, count);

        /// <summary>Mêmes pièces (objet, qualité, marque).</summary>
        public bool SameAs(string item, ItemQuality quality, bool signed) => Item == item && Quality == quality && Signed == signed;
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

    /// <summary>
    /// V3.24.6 (sauvegarde v45) : une échoppe louée par le personnage : sa réputation de métier (0 à <see cref="SavedStalls.MaxReputation"/>),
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

        public SavedStall(string id, int reputation, IEnumerable<SavedStallSlot> slots, long day, int served, int sold, int clerk, long earned, bool held,
            SavedStallOrder? order = null, long taken = -1, int orders = 0, IEnumerable<KeyValuePair<string, long>>? feasts = null)
        {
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
            new SavedStall(Id, Reputation, slots, Day, Served, Sold, Clerk, Earned, Held, Order, Taken, Orders, Feasts);

        public SavedStall WithReputation(int reputation) =>
            new SavedStall(Id, reputation, Slots, Day, Served, Sold, Clerk, Earned, Held, Order, Taken, Orders, Feasts);

        /// <summary>Même échoppe, à la journée donnée.</summary>
        public SavedStall WithDay(long day, int served, int sold, int clerk, long earned, bool held) =>
            new SavedStall(Id, Reputation, Slots, day, served, sold, clerk, earned, held, Order, Taken, Orders, Feasts);

        public SavedStall WithOrder(SavedStallOrder? order, long taken, int orders, IEnumerable<KeyValuePair<string, long>> feasts) =>
            new SavedStall(Id, Reputation, Slots, Day, Served, Sold, Clerk, Earned, Held, order, taken, orders, feasts);

        /// <summary>Pièces posées à l'étal en tout.</summary>
        public int Pieces => Slots.Sum(s => s.Count);
    }

    /// <summary>
    /// V3.24.6 (sauvegarde v45, décisions de Damien du 19 décembre 2026, 20 h 30) : les échoppes du personnage (<c>character.stalls</c>, à part
    /// des boutiques des marchands) : les pièces de sa main pas encore posées (<see cref="Made"/>, par objet et qualité, ordre ordinal) et les
    /// échoppes louées (<see cref="Rented"/>, ordre ordinal de leur identifiant).
    /// </summary>
    public sealed class SavedStalls
    {
        /// <summary>Bornes techniques.</summary>
        public const int MaxStalls = 16, MaxSlots = 16, MaxSlotCount = 999, MaxMade = 9_999, MaxMadeEntries = 256, MaxReputation = 1000,
            MaxClients = 64, MaxDaySales = 999, MaxOrders = 1_000_000, MaxFeasts = 32;

        /// <summary>Cuivre gagné en un jour au plus (borne technique, au-dessus de tout plafond d'échoppe).</summary>
        public const long MaxEarned = 1_000_000;

        public static readonly SavedStalls Empty = new SavedStalls(Array.Empty<SavedMade>(), Array.Empty<SavedStall>());

        public IReadOnlyList<SavedMade> Made { get; }
        public IReadOnlyList<SavedStall> Rented { get; }

        public bool IsEmpty => Made.Count == 0 && Rented.Count == 0;

        /// <exception cref="ArgumentException">Doublon, trop d'entrées.</exception>
        public SavedStalls(IEnumerable<SavedMade> made, IEnumerable<SavedStall> rented)
        {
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

        /// <summary>Mêmes échoppes, avec <paramref name="count"/> pièces de ta main de cet objet à cette qualité (0 : l'entrée disparaît).</summary>
        public SavedStalls WithMade(string item, ItemQuality quality, int count)
        {
            var list = Made.Where(x => !(x.Item == item && x.Quality == quality)).ToList();
            if (count > 0) list.Add(new SavedMade(item, quality, count));
            return new SavedStalls(list, Rented);
        }

        /// <summary>Mêmes pièces de ta main, avec l'échoppe <paramref name="stall"/> (remplacée ou ajoutée).</summary>
        public SavedStalls With(SavedStall stall) =>
            new SavedStalls(Made, Rented.Where(x => x.Id != (stall ?? throw new ArgumentNullException(nameof(stall))).Id).Concat(new[] { stall }));
    }
}
