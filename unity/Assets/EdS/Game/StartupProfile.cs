using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace EdS.Game
{
    /// <summary>
    /// V3.03 (6/n) : dans le jeu de mesure (construit « de développement », menu « Mesures → Construire le jeu de mesure »), le Profiler de Unity écrit
    /// son relevé de la construction de la zone dans <see cref="FileName"/> (données du jeu), jusqu'à quelques secondes après l'ouverture de
    /// l'aventure et <see cref="MaxSeconds"/> s au plus ; le menu
    /// « Mesures → Analyser le relevé du lancement » de l'éditeur en tire les images lentes. Rien dans le jeu normal.
    /// </summary>
    public static class StartupProfile
    {
        /// <summary>Fichier du relevé (Unity y ajoute « .raw »).</summary>
        public const string FileName = "profil-lancement";

        /// <summary>Secondes relevées après l'ouverture de l'aventure.</summary>
        public const float AfterOpen = 3f;

        /// <summary>
        /// Durée maximale du relevé (s), quoi qu'il arrive : essai du 4 décembre 2026, le relevé, jamais arrêté, avait écrit 17 Go (environ
        /// 20 Mo par seconde).
        /// </summary>
        public const float MaxSeconds = 40f;

        private static float _stopAt = -1f;

        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Commence le relevé (jeu de mesure seulement).</summary>
        public static void Begin()
        {
            if (!Debug.isDebugBuild || Application.isEditor || Profiler.enabled) return;
            try
            {
                if (File.Exists(Path + ".raw")) File.Delete(Path + ".raw");
            }
            catch (IOException)
            {
            }
            Profiler.maxUsedMemory = 256 * 1024 * 1024;
            Profiler.logFile = Path;
            Profiler.enableBinaryLog = true;
            Profiler.enabled = true;
            _stopAt = Time.realtimeSinceStartup + MaxSeconds;
            Debug.Log("Mesure : relevé du Profiler dans " + Path + ".raw");
        }

        /// <summary>L'aventure est ouverte : le relevé s'arrête <see cref="AfterOpen"/> s plus tard.</summary>
        public static void Opened()
        {
            if (Profiler.enabled && _stopAt >= 0f) _stopAt = Mathf.Min(_stopAt, Time.realtimeSinceStartup + AfterOpen);
        }

        /// <summary>À chaque image : arrête le relevé à l'heure dite.</summary>
        public static void Frame()
        {
            if (_stopAt < 0f || Time.realtimeSinceStartup < _stopAt) return;
            _stopAt = -1f;
            Profiler.enabled = false;
            Profiler.enableBinaryLog = false;
            Profiler.logFile = "";
            Debug.Log("Mesure : relevé du Profiler terminé.");
        }
    }
}
