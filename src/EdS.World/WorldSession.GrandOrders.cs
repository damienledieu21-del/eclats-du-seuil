using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;

namespace EdS.World
{
    /// <summary>
    /// V3.25.3 (« un grand mariage au village », décisions de Damien du 28 décembre 2026) : la grande commande des sept métiers. Ouverte par des
    /// faits, sans délai ; chaque part se remet une seule fois, au prévôt du marché ou à l'étal de son échoppe, qu'elle soit louée ou non :
    /// <b>de ta main</b> (cuivre, réputation de métier si l'échoppe est louée) ou <b>par l'artisan</b> (son prix d'étal, sans récompense). Les parts
    /// nécessaires qui manquent après le délai, <b>le village</b> les apporte. Tout l'état est dans les faits de l'histoire : sauvegarde inchangée.
    /// Tout refus est atomique.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>La grande commande ouverte (la première du catalogue dont les faits conviennent), ou null.</summary>
        public StallGrandOrder? GrandOrder
        {
            get
            {
                if (!(_stallsBook is StallsBook book) || Narrative is null) return null;
                for (int i = 0; i < book.GrandOrders.Count; i++) if (GrandOpen(book.GrandOrders[i])) return book.GrandOrders[i];
                return null;
            }
        }

        private bool GrandOpen(StallGrandOrder order) => Narrative != null && order.When.Allows(Knowing);

        /// <summary>Une commande mise en pause par la grande commande <paramref name="id"/> (null : jamais) ne se propose pas pendant qu'elle est ouverte.</summary>
        private bool GrandPauses(string? id) => id != null && _stallsBook?.GrandOrder(id) is StallGrandOrder o && GrandOpen(o);

        /// <summary>La part est là (de ta main, par l'artisan ou par le village).</summary>
        public bool GrandDelivered(StallGrandPart part) => KnowsFact((part ?? throw new ArgumentNullException(nameof(part))).Fact);

        /// <summary>La part est de ta main.</summary>
        public bool GrandByHand(StallGrandPart part) => KnowsFact((part ?? throw new ArgumentNullException(nameof(part))).Hand);

        /// <summary>Pièces de ta main prêtes pour la part <paramref name="part"/> (à l'étal si l'échoppe est louée, et au sac).</summary>
        public int GrandPiecesAt(StallGrandPart part) =>
            PiecesFor((part ?? throw new ArgumentNullException(nameof(part))).Stall, part.Item, ItemQuality.Normal, false);

        /// <summary>
        /// Jour du monde où le village apporte les pièces nécessaires qui manquent à <paramref name="order"/>. Un jour jamais retenu (sauvegarde
        /// retouchée) ne bloque rien : le jour 0, donc tout de suite.
        /// </summary>
        public long GrandVillageDay(StallGrandOrder order)
        {
            if (order is null) throw new ArgumentNullException(nameof(order));
            long held = Narrative?.ContestDay(order.VillageKey) ?? -1;
            return held < 0 ? 0 : checked(held + order.VillageDays);
        }

        /// <summary>
        /// Remet la part de l'échoppe <paramref name="stall"/> avec des pièces de ta main (<see cref="GrandPiecesAt"/>) : cuivre, réputation de métier
        /// si l'échoppe est louée, et les faits de la part. Refus : rien ne change.
        /// </summary>
        public StallRefusal DeliverGrandPart(string stall, out long reward)
        {
            reward = 0;
            StallRefusal refusal = NeedGrand(stall, out StallGrandPart? part);
            if (refusal != StallRefusal.None) return refusal;
            SavedStall? state = _character.Stalls.Of(stall);
            if (state != null && state.Day != WorldDay) return StallRefusal.Closed;   // journée de l'échoppe pas encore à jour (avant le premier tick)
            if (GrandPiecesAt(part!) < part!.Count) return StallRefusal.Missing;
            if (!Coins.TryAdd(_character.Money, part.Reward, out long money)) return StallRefusal.PurseFull;
            Inventory trial = Inventory.Clone();
            SavedStalls next = _character.Stalls;
            if (!HandOver(state, part.Item, ItemQuality.Normal, part.Count, trial, ref next, out List<SavedStallSlot> slots)) return StallRefusal.Missing;
            int before = state?.Reputation ?? 0, after = StallRules.Gain(before, state is null ? 0 : part.Reputation);
            if (state != null) next = next.With(state.WithSlots(slots).WithReputation(after));
            Inventory.CopyFrom(trial);
            _character = _character.WithMoney(money).WithStalls(next);
            reward = part.Reward;
            Narrative!.LearnQueued(part.Fact);
            Narrative.LearnQueued(part.Hand);
            if (state != null) TierNotice(_stallsBook!.Stall(stall)!, before, after);
            return StallRefusal.None;
        }

        /// <summary>
        /// Commande la part de l'échoppe <paramref name="stall"/> à son artisan : tu paies le prix d'étal (<see cref="StallGrandPart.Price"/>), sans
        /// récompense ; seul le fait de la pièce est appris. Refus : rien ne change.
        /// </summary>
        public StallRefusal BuyGrandPart(string stall, out long paid)
        {
            paid = 0;
            StallRefusal refusal = NeedGrand(stall, out StallGrandPart? part);
            if (refusal != StallRefusal.None) return refusal;
            if (_character.Money < part!.Price) return StallRefusal.NotEnoughMoney;
            _character = _character.WithMoney(_character.Money - part.Price);
            paid = part.Price;
            Narrative!.LearnQueued(part.Fact);
            return StallRefusal.None;
        }

        /// <summary>La grande commande ouverte attend la part de cette échoppe, et le prévôt ou l'étal est à portée, hors combat.</summary>
        private StallRefusal NeedGrand(string stall, out StallGrandPart? part)
        {
            part = null;
            if (!(_stallsBook is StallsBook book)) return StallRefusal.NoStalls;
            if (!(book.Stall(stall) is ArtisanStall def)) return StallRefusal.Unknown;
            if (!ProvostInReach() && !HoldsStall(def)) return StallRefusal.TooFar;
            part = GrandOrder?.Part(stall);
            return part is null ? StallRefusal.NoOrder : GrandDelivered(part) ? StallRefusal.AlreadyThere : StallRefusal.None;
        }

        /// <summary>
        /// À chaque tick : le délai passé, le village apporte les pièces nécessaires qui manquent (leur fait, sans « de ta main »), une seule fois,
        /// où que soit le personnage. Rien s'il n'en manque aucune : son fait dit que la fête sera plus modeste.
        /// </summary>
        private void StepGrandOrders()
        {
            if (!(_stallsBook is StallsBook book) || book.GrandOrders.Count == 0 || Narrative is null) return;
            foreach (StallGrandOrder order in book.GrandOrders)
            {
                if (!GrandOpen(order) || WorldDay < GrandVillageDay(order)) continue;
                List<StallGrandPart> lacking = order.Parts.Where(p => p.Needed && !GrandDelivered(p)).ToList();
                if (lacking.Count == 0) continue;
                foreach (StallGrandPart p in lacking) Narrative.LearnQueued(p.Fact);
                Narrative.LearnQueued(order.VillageFact);
                _stallNotices.Add(new StallNotice(StallNoticeKind.VillageBrought, string.Empty, null, ItemQuality.Normal, lacking.Count, 0, 0, order.Id, Zone.WorldTick));
            }
        }
    }
}
