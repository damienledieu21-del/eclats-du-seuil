using System;
using System.Collections.Generic;
using EdS.Data.Saves;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.20 (revue Codex de la PR #367) : quelle pièce l'écran de la forge garde choisie, en règle pure (testée). La pièce se suit par son
    /// <b>identité</b> : l'instance travaillée par la dernière opération réussie, sinon l'instance choisie (inchangée après un refus, qui ne
    /// touche à rien) ; jamais un autre exemplaire du même objet, même quand une pile de matériaux épuisée a décalé les places du sac.
    /// </summary>
    public static class ForgeSelection
    {
        /// <summary>
        /// Indice dans <paramref name="pieces"/> (les instances des lignes de la forge, dans leur ordre) de l'instance <paramref name="target"/>,
        /// reconnue par sa référence (deux exemplaires égaux en valeur restent distincts) ; −1 si elle n'y est plus ou si rien n'est visé.
        /// </summary>
        public static int Find(IReadOnlyList<ItemStack> pieces, ItemStack? target)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            if (target is null) return -1;
            for (int i = 0; i < pieces.Count; i++)
                if (ReferenceEquals(pieces[i], target)) return i;
            return -1;
        }
    }
}
