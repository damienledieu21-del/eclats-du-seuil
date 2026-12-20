using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24 (décision de Damien du 19 décembre 2026, 20 h 33) : les modèles du kit des villageois (<see cref="VillagerKit"/>), pris dans
    /// <c>Resources/Villageois/&lt;fichier&gt;</c>. Un modèle absent, sans ses matières (avant « Préparer l'essai de style ») ou dont Unity n'a
    /// pas fait un avatar Humanoid n'est jamais posé : l'habitant garde le personnage de son métier (un avertissement le dit une fois).
    /// </summary>
    public static class VillagerKitLook
    {
        /// <summary>Modèles cherchés une seule fois (null : absent, sans matière ou sans avatar Humanoid).</summary>
        private static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();

        /// <summary>Le modèle de <paramref name="kit"/>, prêt à habiller un habitant, ou null.</summary>
        public static GameObject Prefab(VillagerModel kit)
        {
            if (kit == null) return null;
            if (Models.TryGetValue(kit.File, out GameObject found)) return found;
            found = SpaceView.Dressed(Resources.Load<GameObject>(VillagerKit.ResourceOf(kit)));
            if (found != null)
            {
                Animator animator = found.GetComponentInChildren<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                {
                    Debug.LogWarning("Villageois « " + kit.File + " » sans avatar Humanoid (relancer « Préparer l'essai de style ») : l'habitant garde le personnage de son métier.");
                    found = null;
                }
            }
            Models[kit.File] = found;
            return found;
        }

        /// <summary>Le graphe des animations n'a pas pu être fait sur ce modèle : il n'est plus essayé (repli pour tous ses habitants).</summary>
        public static void NotHuman(VillagerModel kit)
        {
            if (kit == null || Models.TryGetValue(kit.File, out GameObject known) && known == null) return;
            Debug.LogWarning("Villageois « " + kit.File + " » : animations humaines impossibles sur ce modèle : l'habitant garde le personnage de son métier.");
            Models[kit.File] = null;
        }
    }
}
