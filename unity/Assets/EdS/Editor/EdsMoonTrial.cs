using System;
using EdS.Domain.Time;
using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue ») : essai de la Nuit Rouge. <b>En mode Jeu</b>, donne au cœur une date d'essai à la place de l'heure
    /// réelle (la Nuit Rouge ne vient qu'une fois par mois, d'après la date réelle) : dix minutes après le début de la prochaine Nuit Rouge,
    /// trois heures avant (la veille : la lune rosit), ou retour à l'heure réelle. Avec la sauvegarde d'essai « lune » (eds essai-sauvegarde) :
    /// la Nuit Rouge tombe à 22 h du monde. Rien n'est sauvegardé ; hors du mode Jeu : rien (lancer le jeu d'abord).
    /// </summary>
    public static class EdsMoonTrial
    {
        private static RedNight Next => LunarCalendar.NextRedNight(DateTimeOffset.UtcNow.ToUnixTimeSeconds()) ?? LunarCalendar.RedNightOf(2027, 1);

        [MenuItem("Éclats du Seuil/Essais/Lune fendue/Nuit Rouge", false, 330)]
        private static void Red() => Force(Next.StartUtc + 600, "la prochaine Nuit Rouge (dix minutes après son début) : elle tombe à la prochaine nuit du monde");

        [MenuItem("Éclats du Seuil/Essais/Lune fendue/Veille (la lune rosit)", false, 331)]
        private static void Omen() => Force(Next.StartUtc - 3 * 3600, "la veille de la prochaine Nuit Rouge (trois heures avant) : la lune rosit, les villageois s'inquiètent");

        [MenuItem("Éclats du Seuil/Essais/Lune fendue/Date réelle (ne plus forcer)", false, 332)]
        private static void Real() => Force(null, "date réelle");

        private static void Force(long? utc, string what)
        {
            if (!EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Essai de la lune fendue", "Lance d'abord le mode Jeu (avec la sauvegarde d'essai « lune »), puis choisis la date.", "OK");
                return;
            }
            SeasonView.SetTrialUtc(utc);
            EditorUtility.DisplayDialog("Essai de la lune fendue", "Date donnée au jeu : " + what + ". Menu « Essais → Lune fendue → Date réelle » pour revenir.", "OK");
        }
    }
}
