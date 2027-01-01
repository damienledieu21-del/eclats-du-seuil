using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>V3.28.2 : les photos de la campagne et sa vitesse, pour comparer avant et après (mode Jeu, sauvegarde d'essai) : <see cref="CountryTour"/>, dossier daté de <c>Logs/Vitrine</c>.</summary>
    public static class EdsCountryTour
    {
        [MenuItem("Éclats du Seuil/Essais/Campagne/Photos", false, 362)]
        private static void Take() => UnityEngine.Debug.Log(CountryTour.Take("campagne-" + Now(), false));

        [MenuItem("Éclats du Seuil/Essais/Campagne/Photos d'été", false, 363)]
        private static void Summer() => UnityEngine.Debug.Log(CountryTour.Take("campagne-ete-" + Now(), true));

        private static string Now() => System.DateTime.Now.ToString("yyyyMMdd-HHmmss");
    }
}
