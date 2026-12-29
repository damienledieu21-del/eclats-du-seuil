using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.26.2 : la lumière de la place du Bourg, pour l'essai (mode Jeu) : les photos de contrôle (<see cref="LightTour"/>, dossier daté de
    /// <c>Logs/Vitrine</c>) et les deux ambiances de référence, à l'affichage seulement.
    /// </summary>
    public static class EdsLightTour
    {
        [MenuItem("Éclats du Seuil/Essais/Lumière/Photos de la place", false, 312)]
        private static void Take() => Say(LightTour.Take(System.DateTime.Now.ToString("yyyyMMdd-HHmmss")));

        [MenuItem("Éclats du Seuil/Essais/Lumière/Montrer midi", false, 313)]
        private static void Noon() => Say(LightTuning.ShowMinute(12 * 60));

        [MenuItem("Éclats du Seuil/Essais/Lumière/Montrer le soir (20 h 30)", false, 314)]
        private static void Evening() => Say(LightTuning.ShowMinute(EdS.Runtime.DayCycle.EveningMinute));

        [MenuItem("Éclats du Seuil/Essais/Lumière/Table et heure du monde", false, 315)]
        private static void World() => Say(LightTuning.ResetAll());

        private static void Say(string text) => UnityEngine.Debug.Log(text);
    }
}
