using System;
using System.IO;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 28 décembre 2026 : quand l'aventure ne peut pas s'ouvrir (données ou sauvegarde refusées), le jeu le dit sur un écran à part,
    /// avec « Réessayer » et « Quitter », au lieu d'ouvrir l'arène d'entraînement. Ici, ses textes (écrits dans le programme : les textes des
    /// données sont peut-être justement ce qui ne se lit pas) ; le détail technique va dans le journal du jeu seulement.
    /// </summary>
    public static class AdventureRefusal
    {
        public const string Title = "L'aventure ne peut pas s'ouvrir";

        public const string Untouched = "Ta sauvegarde n'a pas été modifiée.";

        public const string Retry = "Réessayer";

        public const string Quit = "Quitter";

        public const string SaveUnreadable = "Ta sauvegarde n'a pas pu être lue par cette version du jeu.";

        public const string DataRefused = "Les données du jeu n'ont pas pu être lues : le jeu est sans doute à reconstruire.";

        public const string FileBlocked = "Un fichier du jeu ou de la sauvegarde n'a pas pu être ouvert.";

        public const string Unexpected = "Une erreur a arrêté l'ouverture de l'aventure.";

        /// <summary>Préfixe des messages de sauvegarde refusée (<see cref="AdventureSession"/>).</summary>
        public const string SavePrefix = "Sauvegarde refusée";

        /// <summary>Ce qui ne va pas, en une phrase, d'après l'erreur <paramref name="error"/> de l'ouverture.</summary>
        public static string Sentence(Exception error)
        {
            if (error is null) throw new ArgumentNullException(nameof(error));
            if (error is InvalidDataException)
                return error.Message.StartsWith(SavePrefix, StringComparison.Ordinal) ? SaveUnreadable : DataRefused;
            if (error is IOException || error is UnauthorizedAccessException) return FileBlocked;
            return Unexpected;
        }

        /// <summary>
        /// Une sauvegarde présente mais illisible (ainsi que sa copie de secours, <see cref="AdventureSession.SaveProblem"/>) arrête l'ouverture :
        /// la nouvelle partie que le cœur préparerait finirait par écrire par-dessus.
        /// </summary>
        public static void RequireReadableSave(string? saveProblem)
        {
            if (saveProblem != null) throw new InvalidDataException(SavePrefix + " : " + saveProblem);
        }
    }
}
