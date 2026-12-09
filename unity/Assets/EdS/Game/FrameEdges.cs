using System.Collections;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.10 (chantier des performances, défaut 6 de l'essai joué du 8 décembre 2026, soir : l'écran titre à 100 à 250 ms par image, dont 2 à
    /// 8 ms de scripts, le reste « hors des scripts ») : le relevé des saccades découpe aussi ce reste. Avant tout autre script de l'image,
    /// « entre deux images » (affichage de l'image précédente, attente de la carte graphique, physique, entrées) ; à la fin de l'image, après
    /// le rendu des caméras (<c>EdsGame.OnGUI</c> pose « rendu des caméras »), « OnGUI » (écran titre, écrans dessinés). Mesure seulement.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class FrameEdges : MonoBehaviour
    {
        private static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        private IEnumerator Start()
        {
            while (true)
            {
                yield return EndOfFrame;
                FrameProbe.Lap("fin de l'image : OnGUI (écran titre, écrans dessinés)");
            }
        }

        private void Update()
        {
            FrameProbe.Lap("entre deux images : affichage, carte graphique, physique, entrées");
            FrameProbe.Frame();   // V3.10 : l'image commence ici, avant tout autre script (EdsGame.Update y posait le début avant)
        }
    }
}
