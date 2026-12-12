using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Saves;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.20 : action de la forge poussée qui peut faire perdre quelque chose, et demande donc un second clic.</summary>
    public enum ForgeRiskAction
    {
        /// <summary>Amélioration risquée (paliers +8 à +10 : un échec fait perdre un niveau).</summary>
        Upgrade,
        /// <summary>Briser une pierre sertie (elle est perdue).</summary>
        Break,
        /// <summary>Graver une rune à la place de celle de la pièce (l'ancienne est perdue).</summary>
        Replace,
        /// <summary>Effacer la rune de la pièce (elle est perdue).</summary>
        Erase,
    }

    /// <summary>
    /// V3.20 (revue Codex de la PR #367) : une confirmation en attente de l'écran de la forge, liée à l'<b>état exact présenté</b> au joueur
    /// quand il a armé l'action : l'instance de la pièce (par identité), son niveau d'amélioration, et ce qui est visé (la pierre à sa place,
    /// la rune gravée et la rune qui la remplace, le palier, la chance et les aides de l'amélioration). Règle pure, testée : le second clic ne
    /// confirme que si tout est encore identique ; sinon il arme la nouvelle action (premier clic). L'écran l'annule aussi après toute
    /// opération et à tout changement de pièce, de page ou d'aides.
    /// </summary>
    public sealed class ForgeConfirmation
    {
        private ForgeConfirmation(ForgeRiskAction action, ItemStack piece, string target)
        {
            Action = action;
            Piece = piece ?? throw new ArgumentNullException(nameof(piece));
            Level = piece.Upgrade;
            Target = target;
        }

        /// <summary>L'action armée.</summary>
        public ForgeRiskAction Action { get; }

        /// <summary>L'instance de la pièce présentée (comparée par identité, jamais par valeur).</summary>
        public ItemStack Piece { get; }

        /// <summary>Le niveau d'amélioration de la pièce quand l'action a été armée.</summary>
        public int Level { get; }

        /// <summary>Ce qui est visé, sous une forme stable (place et pierre, runes, palier et aides).</summary>
        public string Target { get; }

        /// <summary>Amélioration risquée selon le plan présenté (palier, chance, repli) avec ces aides.</summary>
        public static ForgeConfirmation Upgrade(ItemStack piece, UpgradePlan plan, IReadOnlyDictionary<string, int>? aids)
        {
            if (plan is null) throw new ArgumentNullException(nameof(plan));
            string used = aids is null ? "" : string.Join(",", aids.Where(a => a.Value > 0).OrderBy(a => a.Key, StringComparer.Ordinal)
                .Select(a => a.Key + "=" + a.Value.ToString(CultureInfo.InvariantCulture)));
            return new ForgeConfirmation(ForgeRiskAction.Upgrade, piece,
                FormattableString.Invariant($"{plan.From}>{plan.To}|{plan.OnFailure}|{plan.ChancePercent}|{used}"));
        }

        /// <summary>Briser la pierre sertie à la place <paramref name="index"/> (la pierre visée fait partie de l'état).</summary>
        public static ForgeConfirmation Break(ItemStack piece, int index)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            string gem = index >= 0 && index < piece.Gems.Count ? piece.Gems[index] : "";
            return new ForgeConfirmation(ForgeRiskAction.Break, piece, index.ToString(CultureInfo.InvariantCulture) + ":" + gem);
        }

        /// <summary>Remplacer la rune gravée de la pièce par <paramref name="rune"/>.</summary>
        public static ForgeConfirmation Replace(ItemStack piece, string rune)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            return new ForgeConfirmation(ForgeRiskAction.Replace, piece, (piece.Rune ?? "") + ">" + (rune ?? throw new ArgumentNullException(nameof(rune))));
        }

        /// <summary>Effacer la rune gravée de la pièce.</summary>
        public static ForgeConfirmation Erase(ItemStack piece)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            return new ForgeConfirmation(ForgeRiskAction.Erase, piece, piece.Rune ?? "");
        }

        /// <summary>Même action, même instance (identité), même niveau, même cible.</summary>
        public bool Same(ForgeConfirmation? other) =>
            other != null && other.Action == Action && ReferenceEquals(other.Piece, Piece) && other.Level == Level && other.Target == Target;

        /// <summary>Vrai si cette confirmation vaut encore pour la pièce présentée (même instance, même niveau).</summary>
        public bool StillFor(ItemStack? piece) => piece != null && ReferenceEquals(piece, Piece) && piece.Upgrade == Level;

        /// <summary>
        /// Second clic : vrai (et rien n'est plus armé) si <paramref name="armed"/> est exactement <paramref name="asked"/> ; sinon
        /// <paramref name="asked"/> devient l'action armée et rien ne se fait (premier clic).
        /// </summary>
        public static bool Confirm(ref ForgeConfirmation? armed, ForgeConfirmation asked)
        {
            if (asked is null) throw new ArgumentNullException(nameof(asked));
            if (asked.Same(armed))
            {
                armed = null;
                return true;
            }
            armed = asked;
            return false;
        }

        /// <summary>L'action armée, si elle vaut encore pour la pièce présentée ; sinon null (toute confirmation en attente tombe).</summary>
        public static ForgeConfirmation? Keep(ForgeConfirmation? armed, ItemStack? piece) => armed != null && armed.StillFor(piece) ? armed : null;
    }
}
