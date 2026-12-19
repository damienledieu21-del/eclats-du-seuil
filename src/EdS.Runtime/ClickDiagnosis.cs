using System.Globalization;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.24 (essai en jeu du 19 décembre 2026, 14 h 30 : trois clics sur « Entrer dans la Fosse », en haut de la colonne de droite du
    /// livre, sans effet ni ligne au journal ; le 14 décembre déjà, des clics morts en haut à droite de l'écran venaient d'une fenêtre
    /// invisible d'une autre application, toujours au premier plan) : règles du relevé des clics qui n'arrivent pas au jeu. Sous Windows, le
    /// jeu regarde lui-même, à chaque appui du bouton gauche pendant qu'un écran est ouvert, quelle fenêtre est sous la souris ; si c'est la
    /// fenêtre d'un autre programme posée sur celle du jeu, la ligne écrite dans <c>Player.log</c> la nomme, et le livre le dit. Règles sans
    /// Unity, pour être testées ; mesure seulement, aucun effet sur la partie.
    /// </summary>
    public static class ClickDiagnosis
    {
        /// <summary>Longueur au plus du nom de la fenêtre écrit dans le livre (un titre plus long est coupé, avec « … »).</summary>
        public const int BookNameLength = 40;

        /// <summary>
        /// Le clic va à une autre fenêtre que le jeu, posée sur lui : le point (<paramref name="x"/>, <paramref name="y"/>, pixels de l'écran) est
        /// dans la fenêtre du jeu (bornes <paramref name="left"/> à <paramref name="right"/> exclue, <paramref name="top"/> à
        /// <paramref name="bottom"/> exclue), et la fenêtre sous la souris appartient à un autre programme (<paramref name="windowProcess"/>
        /// connu, différent de <paramref name="gameProcess"/>). Un clic hors de la fenêtre du jeu (barre des tâches, autre écran) ne compte pas.
        /// </summary>
        public static bool LostToOtherWindow(int gameProcess, int windowProcess, int left, int top, int right, int bottom, int x, int y) =>
            windowProcess != 0 && windowProcess != gameProcess && right > left && bottom > top && x >= left && x < right && y >= top && y < bottom;

        /// <summary>Ligne de <c>Player.log</c> : où, quelle fenêtre (titre, classe), quel programme.</summary>
        public static string LogLine(int x, int y, string? title, string? windowClass, string? process, int pid) =>
            string.Format(CultureInfo.InvariantCulture,
                "Clic hors du jeu à {0}, {1} (pixels de l'écran) : la fenêtre « {2} » (classe « {3} », programme « {4} », n° {5}) est posée sur celle du jeu et prend ce clic ; le jeu ne le reçoit pas.",
                x, y, Shown(title), Shown(windowClass), Shown(process), pid);

        /// <summary>Phrase du livre (quelques secondes, à la place du sous-titre) : le clic est allé à une autre fenêtre, nommée.</summary>
        public static string BookNote(string? title, string? process)
        {
            string name = !string.IsNullOrWhiteSpace(title) ? title!.Trim() : !string.IsNullOrWhiteSpace(process) ? process!.Trim() : "sans nom";
            if (name.Length > BookNameLength) name = name.Substring(0, BookNameLength - 1) + "…";
            return "Clic pris par une autre fenêtre, posée sur le jeu : « " + name + " »";
        }

        private static string Shown(string? value) => string.IsNullOrEmpty(value) ? "sans nom" : value!;
    }
}
