using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.24.6 : un client du jour d'une échoppe : son rang dans la journée, la minute où il passe à l'étal, la pièce qu'il veut, combien (une
    /// ou deux) et son tirage pour prendre autre chose s'il ne la trouve pas (0 à 99, comparé à <see cref="StallDemand.FallbackPercent"/>).
    /// </summary>
    public readonly struct StallCustomer
    {
        public int Index { get; }
        public int Minute { get; }
        public string Wish { get; }
        public int Count { get; }
        public int FallbackRoll { get; }

        internal StallCustomer(int index, int minute, string wish, int count, int fallbackRoll)
        {
            Index = index;
            Minute = minute;
            Wish = wish;
            Count = count;
            FallbackRoll = fallbackRoll;
        }
    }

    /// <summary>
    /// V3.24.6 (une échoppe pour chaque métier, décisions de Damien du 19 décembre 2026) : règles pures des échoppes d'artisan, les mêmes pour
    /// toutes (tout ce qui les distingue est dans <c>stalls.json</c>). La demande du jour et l'offre de commande sont tirées par
    /// <see cref="Pcg32"/> sur une clé stable (zone, échoppe, jour du monde) : la même journée donne toujours les mêmes clients, quel que soit
    /// le moment où on la regarde ; recharger une partie ne change rien. Entiers seulement.
    /// </summary>
    public static class StallRules
    {
        /// <summary>Clé du tirage du jour d'une échoppe (<c>zone.vallons/stall/boulangerie/12</c>).</summary>
        public static string DayKey(string zone, string stall, long day) =>
            (zone ?? throw new ArgumentNullException(nameof(zone))) + "/stall/" + (stall ?? throw new ArgumentNullException(nameof(stall))) + "/"
            + day.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Nombre de clients du jour : la base, plus le grand jour de marché et la fête, puis la saison et le temps du jour (pour cent, arrondis
        /// vers le bas), au plus <see cref="StallDemand.Max"/>.
        /// </summary>
        public static int ClientCount(ArtisanStall stall, string season, bool marketDay, bool festival, WeatherMood mood)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            StallDemand d = stall.Demand;
            long n = d.Base + (marketDay ? d.MarketDay : 0) + (festival ? d.Festival : 0);
            n = checked(n * d.SeasonPercent(season)) / 100;
            int weather = mood == WeatherMood.Stormy ? d.StormyPercent : mood == WeatherMood.Rainy ? d.RainyPercent : 100;
            n = checked(n * weather) / 100;
            return (int)Math.Min(d.Max, Math.Max(0, n));
        }

        /// <summary>
        /// Les clients du jour <paramref name="day"/>, dans l'ordre de leur venue (minute, puis rang du tirage) : chacun passe à une minute des
        /// heures du marché, veut une pièce tirée selon les poids, une ou deux, et tire sa chance de prendre autre chose. Même entrée, même liste.
        /// </summary>
        public static IReadOnlyList<StallCustomer> Customers(ArtisanStall stall, string zone, long day, string season, bool marketDay, bool festival, WeatherMood mood)
        {
            int n = ClientCount(stall, season, marketDay, festival, mood);
            if (n == 0) return Array.Empty<StallCustomer>();
            var random = new Pcg32(Loot.Fnv1a(DayKey(zone, stall.Id, day)), Loot.Fnv1a("stall:" + stall.Id));
            int total = stall.Goods.Sum(g => g.Weight);   // au plus 32 × 1 000
            uint span = (uint)(stall.Close - stall.Open);
            var list = new List<StallCustomer>(n);
            for (int i = 0; i < n; i++)
            {
                int minute = stall.Open + (int)random.NextBounded(span);
                int roll = (int)random.NextBounded((uint)total);
                string wish = stall.Goods[stall.Goods.Count - 1].Item;
                for (int g = 0, acc = 0; g < stall.Goods.Count; g++)
                {
                    acc += stall.Goods[g].Weight;
                    if (roll < acc) { wish = stall.Goods[g].Item; break; }
                }
                int count = (int)random.NextBounded(100) < stall.Demand.TwoPercent ? 2 : 1;
                int fallback = (int)random.NextBounded(100);
                list.Add(new StallCustomer(i, minute, wish, count, fallback));
            }
            return list.OrderBy(c => c.Minute).ThenBy(c => c.Index).ToList().AsReadOnly();
        }

        /// <summary>
        /// Prix d'une pièce à l'étal : le prix de la pièce, à sa qualité (pour cent du catalogue), au palier des villageois (les mêmes pour cent
        /// que ce que paient les marchands, <c>sellPrices</c>), arrondi au plus proche, une pièce de cuivre au moins. V3.24.6d :
        /// <paramref name="fresh"/>, une pièce prise le jour même (un poisson), à <see cref="StallGood.FreshPercent"/>.
        /// </summary>
        public static long Price(StallsBook book, StallGood good, ItemQuality quality, int villagersPercent, bool fresh = false)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (good is null) throw new ArgumentNullException(nameof(good));
            if (villagersPercent < 1) throw new ArgumentOutOfRangeException(nameof(villagersPercent));
            long raw = checked(good.Price * book.QualityPercent(quality) * villagersPercent * (fresh ? good.FreshPercent : 100));
            return Math.Max(1, checked(raw + 500_000) / 1_000_000);
        }

        /// <summary>
        /// La commande que l'échoppe offre le jour <paramref name="day"/>, sans regarder si une commande est déjà en cours : d'abord la commande
        /// d'une fête qui a lieu ce jour-là (<paramref name="feastEdition"/> : édition de la fête aujourd'hui, ou null) dont l'édition n'a pas
        /// encore eu sa commande (<paramref name="taken"/>), dans l'ordre des données ; sinon, avec la chance <see cref="ArtisanStall.OrderPercent"/>,
        /// une commande ordinaire de la saison, tirée selon les poids. Null : aucune. V3.24.6c : une commande qui veut des faits
        /// (<see cref="StallOrder.Facts"/>, une maison reconstruite) ne compte parmi elles que si <paramref name="knows"/> les connaît tous.
        /// </summary>
        public static StallOrder? Offer(ArtisanStall stall, string zone, long day, string season, Func<string, long?> feastEdition,
            IReadOnlyDictionary<string, long> taken, Func<string, bool>? knows = null,
            Func<string?, bool>? paused = null)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            if (feastEdition is null) throw new ArgumentNullException(nameof(feastEdition));
            if (taken is null) throw new ArgumentNullException(nameof(taken));
            foreach (StallOrder o in stall.Orders)
                if (o.Festival != null && o.InSeason(season) && o.Known(knows) && paused?.Invoke(o.PausedBy) != true && feastEdition(o.Festival) is long edition
                    && !(taken.TryGetValue(o.Festival, out long had) && had == edition))
                    return o;
            var random = new Pcg32(Loot.Fnv1a(DayKey(zone, stall.Id, day) + "/order"), Loot.Fnv1a("stall-order:" + stall.Id));
            if ((int)random.NextBounded(100) >= stall.OrderPercent) return null;
            List<StallOrder> ordinary = stall.Orders.Where(o => o.Festival is null && o.InSeason(season) && o.Known(knows) && paused?.Invoke(o.PausedBy) != true).ToList();
            if (ordinary.Count == 0) return null;
            int total = ordinary.Sum(o => o.Weight);
            int roll = (int)random.NextBounded((uint)total);
            for (int i = 0, acc = 0; i < ordinary.Count; i++)
            {
                acc += ordinary[i].Weight;
                if (roll < acc) return ordinary[i];
            }
            return ordinary[ordinary.Count - 1];
        }

        /// <summary>
        /// V3.24.6d (décision 10 de Damien) : la commande croisée offerte le jour <paramref name="day"/>, sans regarder si une autre est en cours :
        /// avec la chance <see cref="StallsBook.CrossPercent"/>, une de celles de la saison dont les échoppes sont toutes louées
        /// (<paramref name="rented"/>) et les faits connus, tirée selon les poids ; null : aucune. Même entrée, même offre.
        /// </summary>
        public static StallCrossOrder? CrossOffer(StallsBook book, string zone, long day, string season, Func<string, bool> rented, Func<string, bool>? knows = null,
            Func<string?, bool>? paused = null)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            List<StallCrossOrder> open = book.CrossOrders.Where(o => o.Open(season, rented, knows) && paused?.Invoke(o.PausedBy) != true).ToList();
            if (open.Count == 0) return null;
            var random = new Pcg32(Loot.Fnv1a(zone + "/stall-cross/" + day.ToString(System.Globalization.CultureInfo.InvariantCulture)), Loot.Fnv1a("stall-cross"));
            if ((int)random.NextBounded(100) >= book.CrossPercent) return null;
            int roll = (int)random.NextBounded((uint)open.Sum(o => o.Weight));
            for (int i = 0, acc = 0; i < open.Count; i++)
            {
                acc += open[i].Weight;
                if (roll < acc) return open[i];
            }
            return open[open.Count - 1];
        }

        /// <summary>
        /// V3.24.6d : les cases au matin du jour <paramref name="day"/> : une pièce prise un autre jour n'est plus fraîche et rejoint les mêmes
        /// pièces sans fraîcheur (cases pleines d'abord, au plus <paramref name="perSlot"/> par case). La même liste si rien ne change ; jamais plus de cases.
        /// </summary>
        public static IReadOnlyList<SavedStallSlot> Aged(IReadOnlyList<SavedStallSlot> slots, long day, Func<string, int> perSlot)
        {
            if (slots is null) throw new ArgumentNullException(nameof(slots));
            if (perSlot is null) throw new ArgumentNullException(nameof(perSlot));
            if (!slots.Any(s => s.FreshDay >= 0 && s.FreshDay != day)) return slots;
            var next = new List<SavedStallSlot>(slots.Count);
            foreach (SavedStallSlot s in slots)
            {
                if (s.FreshDay == day) { next.Add(s); continue; }   // revue Codex de la PR #419 : une case déjà ordinaire complète aussi celles d'avant
                int left = s.Count, max = Math.Max(1, perSlot(s.Item));
                for (int i = 0; i < next.Count && left > 0; i++)
                    if (next[i].SameAs(s.Item, s.Quality, s.Signed) && next[i].Count < max)
                    {
                        int put = Math.Min(left, max - next[i].Count);
                        next[i] = next[i].WithCount(next[i].Count + put);
                        left -= put;
                    }
                if (left > 0) next.Add(new SavedStallSlot(s.Item, s.Quality, s.Signed, left));
            }
            return next;
        }

        /// <summary>Réputation de métier après un gain de <paramref name="gain"/>, bornée à <see cref="SavedStalls.MaxReputation"/>.</summary>
        public static int Gain(int reputation, long gain) => (int)Math.Min(SavedStalls.MaxReputation, Math.Max(0, checked(reputation + gain)));
    }
}
