using System;
using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte ») : essai de la crue et de l'incendie. <b>En mode Jeu</b>, donne au cœur une date d'essai à la place
    /// de l'heure réelle (la crue des gués ne vient qu'au printemps, l'incendie des champs qu'en été, d'après la date réelle) : printemps
    /// (15 avril), été (15 juillet), ou retour à l'heure réelle. Avec les sauvegardes d'essai « crue » et « incendie » (eds essai-sauvegarde).
    /// Rien n'est sauvegardé ; hors du mode Jeu : rien (lancer le jeu d'abord).
    /// </summary>
    public static class EdsMeteoTrial
    {
        [MenuItem("Éclats du Seuil/Essais/Météo/Printemps (crue des gués)", false, 320)]
        private static void Spring() => Force(new DateTimeOffset(2027, 4, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), "printemps (15 avril 2027) : la crue des gués peut venir");

        [MenuItem("Éclats du Seuil/Essais/Météo/Été (incendie des champs)", false, 321)]
        private static void Summer() => Force(new DateTimeOffset(2027, 7, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), "été (15 juillet 2027) : l'incendie des champs peut venir");

        [MenuItem("Éclats du Seuil/Essais/Météo/Date réelle (ne plus forcer)", false, 322)]
        private static void Real() => Force(null, "date réelle");

        private static void Force(long? utc, string what)
        {
            if (!EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Essai de la météo", "Lance d'abord le mode Jeu (avec la sauvegarde d'essai « crue » ou « incendie »), puis choisis la date.", "OK");
                return;
            }
            SeasonView.SetTrialUtc(utc);
            EditorUtility.DisplayDialog("Essai de la météo", "Date donnée au jeu : " + what + ". Menu « Essais → Météo → Date réelle » pour revenir.", "OK");
        }
    }
}
