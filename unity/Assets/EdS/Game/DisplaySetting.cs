using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.73 (essai joué du 30 novembre 2026, point 10) : plein écran et résolution, choisis à l'écran titre et gardés dans les préférences du
    /// joueur comme la luminosité. Les règles (liste, pas, libellés) sont dans <see cref="DisplayRules"/>.
    /// </summary>
    public static class DisplaySetting
    {
        private const string KeyWidth = "eds.display.width", KeyHeight = "eds.display.height", KeyFull = "eds.display.full";

        /// <summary>Résolution actuelle de la fenêtre ou de l'écran.</summary>
        public static (int Width, int Height) Current => (Screen.width, Screen.height);

        /// <summary>Au démarrage : reprend le choix gardé (rien si le joueur n'en a pas fait).</summary>
        public static void Restore()
        {
            if (!PlayerPrefs.HasKey(KeyWidth)) return;
            Screen.SetResolution(PlayerPrefs.GetInt(KeyWidth, Screen.width), PlayerPrefs.GetInt(KeyHeight, Screen.height), PlayerPrefs.GetInt(KeyFull, 1) != 0);
        }

        public static void ToggleFullscreen()
        {
            bool full = !Screen.fullScreen;
            Screen.fullScreen = full;
            PlayerPrefs.SetInt(KeyFull, full ? 1 : 0);
            PlayerPrefs.SetInt(KeyWidth, Screen.width);
            PlayerPrefs.SetInt(KeyHeight, Screen.height);
            PlayerPrefs.Save();
        }

        /// <summary>Résolution suivante (1) ou précédente (-1) parmi celles de l'écran ; appliquée tout de suite, gardée.</summary>
        public static void StepResolution(int direction)
        {
            IReadOnlyList<(int Width, int Height)> list = DisplayRules.Distinct(Screen.resolutions.Select(r => (r.width, r.height)));
            int index = DisplayRules.Step(list, Current, direction);
            if (index < 0) return;
            Screen.SetResolution(list[index].Width, list[index].Height, Screen.fullScreen);
            PlayerPrefs.SetInt(KeyWidth, list[index].Width);
            PlayerPrefs.SetInt(KeyHeight, list[index].Height);
            PlayerPrefs.SetInt(KeyFull, Screen.fullScreen ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
