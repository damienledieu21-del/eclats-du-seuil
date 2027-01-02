using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>V3.28.1 : les photos des dessous, pour comparer avant et après (mode Jeu, sauvegarde d'essai) : <see cref="DungeonTour"/>, dossier daté de <c>Logs/Vitrine</c>.</summary>
    public static class EdsDungeonTour
    {
        [MenuItem("Éclats du Seuil/Essais/Dessous/Photos", false, 360)]
        private static void Take() => UnityEngine.Debug.Log(DungeonTour.Take("dessous-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss")));
    }
}
