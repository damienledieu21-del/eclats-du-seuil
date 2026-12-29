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

        // V3.26.3 : les façades des bâtiments de l'atelier (FacadeTuning).
        [MenuItem("Éclats du Seuil/Essais/Façades/Sans le détail de près", false, 316)]
        private static void Plain()
        {
            FacadeTuning.Set("nettete", 0);
            Say(FacadeTuning.Set("detail", 0));
        }

        [MenuItem("Éclats du Seuil/Essais/Façades/Détail renforcé", false, 317)]
        private static void Strong() => Say(FacadeTuning.Set("detail", 1.6));

        [MenuItem("Éclats du Seuil/Essais/Façades/Toutes les fenêtres allumées (la nuit)", false, 318)]
        private static void AllWindows() => Say(FacadeTuning.Set("fenetres.part", 1));

        [MenuItem("Éclats du Seuil/Essais/Façades/Réglages du jeu", false, 319)]
        private static void Facades() => Say(FacadeTuning.ResetAll() + "\n" + FacadeTuning.Names());

        // V3.26.5 : le sol de la place et l'herbe (SolTuning).
        [MenuItem("Éclats du Seuil/Essais/Sol/Sol trempé, sans pluie", false, 320)]
        private static void Soaked() => Say(SolTuning.Set("mouille", 1));

        [MenuItem("Éclats du Seuil/Essais/Sol/Relief renforcé", false, 321)]
        private static void Bumpy()
        {
            SolTuning.Set("neige.relief", 1.6);
            Say(SolTuning.Set("relief", 1.6));
        }

        [MenuItem("Éclats du Seuil/Essais/Sol/Sans usure ni bords irréguliers", false, 322)]
        private static void New()
        {
            SolTuning.Set("usure", 0);
            SolTuning.Set("neige.traces", 0);
            Say(SolTuning.Set("bords", 0));
        }

        [MenuItem("Éclats du Seuil/Essais/Sol/Réglages du jeu", false, 323)]
        private static void Ground() => Say(SolTuning.ResetAll() + "\n" + SolTuning.Names());

        private static void Say(string text) => UnityEngine.Debug.Log(text);
    }
}
