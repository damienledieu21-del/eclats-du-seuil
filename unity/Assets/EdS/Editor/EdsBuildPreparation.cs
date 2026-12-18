using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.23.19 (essai de Damien du 18 décembre 2026, 14 h 40 : la cascade de glace sculptée ne recevait sa matière que par « Préparer l'essai
    /// de style », et le jeu construit gardait les formes simples) : toute construction prépare d'abord ce qui manque
    /// (<see cref="EdsStyle.PrepareForBuild"/>), sans relancer toute la préparation du style.
    /// <list type="bullet">
    /// <item>« Construire le jeu pour ce PC » et le jeu de mesure : appel direct dans <see cref="EdsPcBuild"/> ;</item>
    /// <item>bouton « Build » (ou « Build And Run ») de la fenêtre de construction de Unity, en particulier pour le téléphone : la préparation
    /// passe avant la construction par défaut (<see cref="BuildPlayerWindow.RegisterBuildPlayerHandler"/>) ;</item>
    /// <item>toute autre construction (script) : au début, une vérification sans rien changer avertit dans la Console si un modèle serait
    /// écarté (réimporter un modèle pendant la construction n'est pas sûr).</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    public sealed class EdsBuildPreparation : IPreprocessBuildWithReport
    {
        static EdsBuildPreparation()
        {
            BuildPlayerWindow.RegisterBuildPlayerHandler(BuildFromWindow);
        }

        /// <summary>Avant <see cref="EdsPhoneBuild"/> (5) : la vérification voit le catalogue tel qu'il est.</summary>
        public int callbackOrder => 0;

        private static void BuildFromWindow(BuildPlayerOptions options)
        {
            EdsStyle.PrepareForBuild();
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            List<string> missing = EdsStyle.MissingForBuild();
            if (missing.Count == 0) return;
            Debug.LogWarning("Éclats du Seuil : modèles encore sans matière, écartés par le jeu construit (formes simples) : " + string.Join(" ; ", missing)
                + ". Construis par le menu « Éclats du Seuil → Construire le jeu pour ce PC » ou par le bouton de la fenêtre de construction "
                + "(ils préparent ce qui manque), ou lance « Préparer l'essai de style ».");
        }
    }
}
