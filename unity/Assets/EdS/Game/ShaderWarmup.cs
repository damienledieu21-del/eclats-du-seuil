using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.02 (3/n), chargement à la demande (relevé du jeu construit du 4 décembre 2026 : 2,8 s d'une image figée à la première image du monde,
    /// quand le titre apparaît) : préchauffe les variantes de shaders relevées en jouant (<see cref="ResourceName"/>, faite par l'éditeur :
    /// menu « Éclats du Seuil → Shaders : … »), par petits paquets, au plus <see cref="BudgetMs"/> ms par image, derrière l'écran titre et
    /// pendant que la partie se lit. Sans relevé : rien (comme avant).
    /// </summary>
    public static class ShaderWarmup
    {
        /// <summary>Relevé des variantes (dans un dossier <c>Resources</c>, fait sur le PC par l'éditeur).</summary>
        public const string ResourceName = "EdsShaders";

        /// <summary>Temps de préchauffage par image (ms), pour que l'écran titre continue de s'animer.</summary>
        public const double BudgetMs = 40;

        /// <summary>Morceaux du préchauffage (une image chacun) ; rend le nombre de variantes préchauffées dans <see cref="Warmed"/>.</summary>
        public static IEnumerable<bool> Steps()
        {
            ShaderVariantCollection variants = Resources.Load<ShaderVariantCollection>(ResourceName);
            // V3.03 : dit dans le journal pourquoi rien n'est préchauffé.
            UnityEngine.Debug.Log("Shaders : relevé " + (variants == null ? "absent" : variants.shaderCount + " shaders, " + variants.variantCount + " variantes"
                + (variants.isWarmedUp ? ", déjà préchauffé" : "")));
            if (variants == null || variants.variantCount == 0 || variants.isWarmedUp) yield break;
            var watch = new Stopwatch();
            bool done = false;
            while (!done)
            {
                watch.Restart();
                while (!done && watch.Elapsed.TotalMilliseconds < BudgetMs) done = variants.WarmUpProgressively(1);
                Warmed = variants.warmedUpVariantCount;
                yield return true;
            }
        }

        /// <summary>Variantes préchauffées (pour le journal).</summary>
        public static int Warmed { get; private set; }
    }
}
