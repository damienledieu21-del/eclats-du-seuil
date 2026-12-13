using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.22 (relecture indépendante de la PR #372) : teinte des rares nommées et des champions de l'arène sur le modèle de leur créature
    /// d'origine, par des matières partagées : une copie teintée par rare et par matière d'origine (<see cref="StyleLook.Retint"/>), jamais une
    /// par créature ni par apparition. Tout est rendu par <see cref="Release"/>, avec la vue du combat.
    /// </summary>
    public static class RareCreatureLook
    {
        private static readonly Dictionary<string, Dictionary<Material, Material>> Tinted = new Dictionary<string, Dictionary<Material, Material>>();
        private static readonly List<Material> Owned = new List<Material>();

        /// <summary>Teinte <paramref name="look"/> à la couleur de <paramref name="rare"/>, par des matières partagées.</summary>
        public static void Tint(GameObject look, RareLook rare)
        {
            if (look == null || rare == null || !rare.Tinted) return;
            if (!Tinted.TryGetValue(rare.Prefix, out Dictionary<Material, Material> cache))
            {
                cache = new Dictionary<Material, Material>();
                Tinted[rare.Prefix] = cache;
            }
            StyleLook.Retint(look, new Color((float)rare.Tint.R, (float)rare.Tint.G, (float)rare.Tint.B), cache, Owned, rare.Prefix + ", V3.22");
        }

        /// <summary>Détruit les matières faites ici (appelé quand la vue du combat est détruite) ; elles sont refaites à la demande.</summary>
        public static void Release()
        {
            foreach (Material material in Owned)
                if (material != null) Object.Destroy(material);
            Owned.Clear();
            Tinted.Clear();
        }
    }
}
