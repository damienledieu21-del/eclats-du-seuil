using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Domain.Stats;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.20 (forge poussée) : une pièce que l'écran de la forge peut travailler (portée ou dans le sac).</summary>
    public sealed class ForgePieceLine
    {
        /// <summary>Place portée, ou null pour une pièce du sac.</summary>
        public string? Slot { get; }

        /// <summary>Place dans le sac (−1 pour une pièce portée).</summary>
        public int Place { get; }

        public ItemStack Stack { get; }
        public string Name { get; }
        public int Sockets { get; }
        public bool TakesRune { get; }

        internal ForgePieceLine(string? slot, int place, ItemStack stack, string name, int sockets, bool takesRune)
        {
            Slot = slot;
            Place = place;
            Stack = stack;
            Name = name;
            Sockets = sockets;
            TakesRune = takesRune;
        }

        /// <summary>Même pièce (même place, même instance) ?</summary>
        public bool Same(ForgePieceLine? other) => other != null && other.Slot == Slot && other.Place == Place && ReferenceEquals(other.Stack, Stack);
    }

    /// <summary>
    /// V3.20 (forge poussée) : la forge vue par le client : les pièces à travailler, ce que coûte et risque une amélioration, les pierres et
    /// les runes du sac, et chaque opération avec son message (réussite, échec, refus). Le cœur (<see cref="WorldSession"/>) reste seul juge et
    /// fait seul les tirages. Un échec qui ferait perdre un niveau n'est jamais tenté sans l'accord du joueur (l'écran le demande d'abord).
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>On peut améliorer et sertir ici (la forge de Maëlle, hors combat).</summary>
        public bool AtForgeAnvil => World.CanForgeHere() == ForgeRefusal.None;

        /// <summary>On peut graver et effacer une rune ici (chez Ysarn dans les hautes pierres, au cœur du Seuil, hors combat).</summary>
        public bool AtEngraver => World.CanEngraveHere() == ForgeRefusal.None;

        /// <summary>L'écran de la forge poussée peut s'ouvrir ici.</summary>
        public bool CanOpenForge => AtForgeAnvil || AtEngraver;

        /// <summary>Prix de la pose d'une pierre et d'une gravure, en texte.</summary>
        public string SocketPriceText => MoneyText(World.Forge.SocketMoney);
        public string RunePriceText => MoneyText(World.Forge.RuneMoney);

        /// <summary>Pièces qui se forgent : les pièces portées dans l'ordre des places, puis celles du sac dans l'ordre.</summary>
        public IReadOnlyList<ForgePieceLine> ForgePieces
        {
            get
            {
                var lines = new List<ForgePieceLine>();
                foreach (string slot in World.Inventory.Places())
                    if (World.Inventory.WornInstanceAt(slot) is ItemStack worn && Line(slot, -1, worn) is ForgePieceLine l) lines.Add(l);
                for (int i = 0; i < World.Inventory.Stacks.Count; i++)
                    if (Line(null, i, World.Inventory.Stacks[i]) is ForgePieceLine l) lines.Add(l);
                return lines;
            }
        }

        private ForgePieceLine? Line(string? slot, int place, ItemStack stack)
        {
            if (!_items.TryGetItem(stack.Item, out ItemDefinition item) || !_items.Forgeable(item)) return null;
            return new ForgePieceLine(slot, place, stack, PieceName(stack), _items.Sockets(item, stack.Quality), _items.TakesRune(item));
        }

        /// <summary>
        /// V3.20 (revue Codex de la PR #367) : la pièce à garder choisie après une opération (<paramref name="worked"/> : elle a réussi) ou à
        /// chaque image : l'instance travaillée, sinon l'instance choisie, reconnue par son identité (<see cref="ForgeSelection"/>) ; jamais un
        /// autre exemplaire du même objet. Null si elle n'est plus là. <paramref name="lines"/> : les lignes de <see cref="ForgePieces"/> déjà
        /// lues pour cette image (sinon relues).
        /// </summary>
        public ForgePieceLine? Reselect(ForgePieceLine? chosen, bool worked, IReadOnlyList<ForgePieceLine>? lines = null)
        {
            if (chosen is null) return null;
            lines ??= ForgePieces;
            var pieces = new List<ItemStack>(lines.Count);
            foreach (ForgePieceLine l in lines) pieces.Add(l.Stack);
            int i = ForgeSelection.Find(pieces, worked && World.LastWorked != null ? World.LastWorked : chosen.Stack);
            return i >= 0 ? lines[i] : null;
        }

        /// <summary>Nom d'une pièce avec son amélioration (« Épée de garde +3 »).</summary>
        public string PieceName(ItemStack stack) =>
            (stack ?? throw new ArgumentNullException(nameof(stack))).Upgrade > 0
                ? ItemName(stack.Item) + " +" + stack.Upgrade.ToString(CultureInfo.InvariantCulture) : ItemName(stack.Item);

        /// <summary>Ce que coûterait et risquerait la prochaine amélioration de la pièce avec ces aides (null : au plus haut palier).</summary>
        public UpgradePlan? ForgePlan(ForgePieceLine piece, IReadOnlyDictionary<string, int>? aids) =>
            World.PlanUpgrade((piece ?? throw new ArgumentNullException(nameof(piece))).Slot, piece.Place, aids);

        /// <summary>Prix d'un plan, en texte.</summary>
        public string PriceText(UpgradePlan plan) => MoneyText((plan ?? throw new ArgumentNullException(nameof(plan))).Money);

        /// <summary>Aides de la forge : objet, nom, chance par exemplaire, exemplaires au plus, exemplaires dans le sac.</summary>
        public IReadOnlyList<(string Item, string Name, int ChancePercent, int Max, int Have)> ForgeAids =>
            World.Forge.Aids.Select(a => (a.Item, ItemName(a.Item), a.ChancePercent, a.Max, World.Inventory.BaseAvailable(a.Item))).ToList();

        /// <summary>Nom affiché d'un objet (pour les lignes de matériaux).</summary>
        public string ItemNameOf(string item) => ItemName(item);

        /// <summary>
        /// Améliore la pièce (le cœur tire) ; un message dit la réussite, l'échec (et ce qui revient) ou le refus. <paramref name="acceptLoss"/> :
        /// le joueur a vu et accepté le risque de perdre un niveau (sinon le cœur refuse sans rien changer).
        /// </summary>
        public ForgeRefusal UpgradePiece(ForgePieceLine piece, IReadOnlyDictionary<string, int>? aids, bool acceptLoss)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            UpgradePlan? plan = World.PlanUpgrade(piece.Slot, piece.Place, aids);
            ForgeRefusal refusal = World.Upgrade(piece.Slot, piece.Place, aids, acceptLoss, out ForgeLogEntry? done);
            if (refusal != ForgeRefusal.None || done is null) { ForgeRefused(refusal); return refusal; }
            _dirty = true;
            string name = ItemName(piece.Stack.Item);
            if (done.Success) Say("text.ui.forge.upgraded", name, done.To);
            else if (done.To < done.From) Say("text.ui.forge.failed_lost", name, done.To);
            else Say("text.ui.forge.failed", name, done.To);
            if (!done.Success && plan != null && plan.Refund.Count > 0)
                Say("text.ui.forge.refund", string.Join(", ", plan.Refund.Select(r => r.Count.ToString(CultureInfo.InvariantCulture) + " " + ItemName(r.Item))));
            return refusal;
        }

        /// <summary>Pierres à sertir du sac (copies de base) qui vont à la pièce : objet, nom et bonus, exemplaires.</summary>
        public IReadOnlyList<(string Item, string Text, int Count)> GemsFor(ForgePieceLine piece)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            ItemDefinition item = _items.Item(piece.Stack.Item);
            return World.Forge.Gems.Where(g => g.FitsKind(item.Slot) && World.Inventory.BaseAvailable(g.Item) > 0)
                .Select(g => (g.Item, GemText(g.Item), World.Inventory.BaseAvailable(g.Item))).ToList();
        }

        /// <summary>Runes du sac (copies de base) : objet, nom et effet, exemplaires.</summary>
        public IReadOnlyList<(string Item, string Text, int Count)> RunesInBag =>
            World.Forge.Runes.Where(r => World.Inventory.BaseAvailable(r.Item) > 0)
                .Select(r => (r.Item, RuneText(r.Item), World.Inventory.BaseAvailable(r.Item))).ToList();

        /// <summary>« Grenat taillé : +5 puissance physique ».</summary>
        public string GemText(string gem)
        {
            if (!World.Forge.TryGetGem(gem, out GemDefinition g)) return ItemName(gem);
            var parts = new List<string>();
            for (int i = 0; i < GearBonus.Fields.Count; i++)
                if (g.Bonus[i] > 0) parts.Add("+" + g.Bonus[i].ToString(CultureInfo.InvariantCulture) + " " + ItemComparison.BonusLabels[i].ToLowerInvariant());
            return ItemName(gem) + " : " + string.Join(", ", parts);
        }

        /// <summary>« Rune d'aube : Gravée : les coups infligent 4 % de dégâts en plus. ».</summary>
        public string RuneText(string rune) => World.Forge.TryGetRune(rune, out RuneDefinition r) ? ItemName(rune) + " : " + r.Text : ItemName(rune);

        /// <summary>Prix pour retirer intacte la pierre <paramref name="gem"/>, en texte.</summary>
        public string RemovePriceText(string gem) => MoneyText(World.Forge.TryGetGem(gem, out GemDefinition g) ? g.RemoveMoney : 0);

        /// <summary>
        /// V3.23.10 (essai en jeu du 15 décembre 2026) : le texte du bouton « Retirer » d'une pierre sertie, sur deux lignes : le mot, puis le
        /// prix abrégé (« Retirer\n1 ar 80 cu ») ; il tient dans le bouton (<see cref="ForgeLayout"/>).
        /// </summary>
        public string RemoveButtonText(string gem) =>
            Format("text.ui.forge.remove_button", ForgeLayout.ShortPrice(World.Forge.TryGetGem(gem, out GemDefinition g) ? g.RemoveMoney : 0,
                Text("text.ui.money.short.gold"), Text("text.ui.money.short.silver"), Text("text.ui.money.short.copper")));

        /// <summary>Runes actives de l'équipement porté et accords atteints, en texte (une ligne chacun).</summary>
        public IReadOnlyList<string> ActiveRuneLines
        {
            get
            {
                IReadOnlyList<string> active = World.Inventory.ActiveRunes();
                var lines = active.Select(RuneText).ToList();
                lines.AddRange(World.Inventory.ActiveAccords(active).Select(a => a.Name + " : " + a.Text));
                return lines;
            }
        }

        /// <summary>Sertit la pierre dans le premier emplacement libre de la pièce ; un message dit le prix payé ou le refus.</summary>
        public ForgeRefusal SocketGem(ForgePieceLine piece, string gem)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            ForgeRefusal refusal = World.Socket(piece.Slot, piece.Place, gem, out long paid);
            if (refusal != ForgeRefusal.None) ForgeRefused(refusal);
            else
            {
                _dirty = true;
                Say("text.ui.forge.socketed", ItemName(gem), ItemName(piece.Stack.Item), MoneyText(paid));
            }
            return refusal;
        }

        /// <summary>Retire la pierre de l'emplacement <paramref name="index"/> : intacte contre son prix (<paramref name="keep"/>), ou brisée.</summary>
        public ForgeRefusal UnsocketGem(ForgePieceLine piece, int index, bool keep)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            string gem = index >= 0 && index < piece.Stack.Gems.Count ? piece.Stack.Gems[index] : "";
            ForgeRefusal refusal = World.Unsocket(piece.Slot, piece.Place, index, keep, out long paid);
            if (refusal != ForgeRefusal.None) ForgeRefused(refusal);
            else
            {
                _dirty = true;
                if (keep) Say("text.ui.forge.unsocketed", ItemName(gem), MoneyText(paid));
                else Say("text.ui.forge.broken", ItemName(gem));
            }
            return refusal;
        }

        /// <summary>Grave la rune sur la pièce (<paramref name="replace"/> : l'ancienne rune, s'il y en a une, est effacée et perdue).</summary>
        public ForgeRefusal EngraveRune(ForgePieceLine piece, string rune, bool replace)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            ForgeRefusal refusal = World.Engrave(piece.Slot, piece.Place, rune, replace, out long paid);
            if (refusal != ForgeRefusal.None) ForgeRefused(refusal);
            else
            {
                _dirty = true;
                Say("text.ui.forge.engraved", ItemName(rune), ItemName(piece.Stack.Item), MoneyText(paid));
            }
            return refusal;
        }

        /// <summary>Efface la rune de la pièce (elle est perdue).</summary>
        public ForgeRefusal EraseRune(ForgePieceLine piece)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            string? rune = piece.Stack.Rune;
            ForgeRefusal refusal = World.Erase(piece.Slot, piece.Place);
            if (refusal != ForgeRefusal.None) ForgeRefused(refusal);
            else
            {
                _dirty = true;
                Say("text.ui.forge.erased", ItemName(rune ?? ""));
            }
            return refusal;
        }

        private void ForgeRefused(ForgeRefusal refusal) => Say("text.ui.forge.refusal." + refusal.ToString().ToLowerInvariant());
    }
}
