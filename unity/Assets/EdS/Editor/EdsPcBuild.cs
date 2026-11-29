using System.IO;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// Sous-lot V2.64 (PC de Damien : 4 Go de mémoire, GTX 470) : jouer hors de l'éditeur. L'éditeur de Unity prend à lui seul une bonne
    /// partie des 4 Go ; le jeu construit pour Windows ne prend que ce dont le jeu a besoin. Le menu « Construire le jeu pour ce PC » règle
    /// le projet pour Windows si besoin (une seule fois : Unity réimporte alors les textures), puis construit le jeu dans
    /// <c>unity/Builds/PC</c> (dossier non suivi) et l'ouvre dans l'explorateur.
    /// À l'ouverture du projet, un avertissement s'affiche si l'éditeur est réglé pour le téléphone sur un PC modeste
    /// (<see cref="MachineTier.PhoneTargetOnModestPc"/> : textures décompressées en mémoire).
    /// </summary>
    [InitializeOnLoad]
    public static class EdsPcBuild
    {
        /// <summary>Jeu construit (relatif au dossier du projet Unity, non suivi par git).</summary>
        public const string Output = "Builds/PC/EclatsDuSeuil.exe";

        private const string WarnedKey = "EdS.PcBuild.Warned";

        static EdsPcBuild()
        {
            if (SessionState.GetBool(WarnedKey, false)) return;
            SessionState.SetBool(WarnedKey, true);
            if (MachineTier.PhoneTargetOnModestPc(PhoneTarget, SystemInfo.systemMemorySize))
                Debug.LogWarning("Éclats du Seuil : le projet est réglé pour le téléphone. Sur ce PC, Unity décompresse alors les textures en "
                    + "mémoire (beaucoup plus lourdes) : menu « Éclats du Seuil → Régler le projet pour ce PC » (une seule fois, quelques minutes).");
        }

        private static bool PhoneTarget => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android
            || EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;

        private static bool OnWindows => EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64;

        [MenuItem("Éclats du Seuil/Régler le projet pour ce PC")]
        public static void SwitchToPc()
        {
            if (OnWindows)
            {
                EditorUtility.DisplayDialog("Éclats du Seuil", "Le projet est déjà réglé pour ce PC (Windows).", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Éclats du Seuil",
                "Le projet va être réglé pour Windows. Unity réimporte alors les textures (plusieurs minutes, une seule fois) ; "
                + "ensuite le jeu prend moins de mémoire dans l'éditeur.\n\nPour reconstruire pour le téléphone plus tard, choisis Android "
                + "dans « File → Build Profiles ».", "Régler pour ce PC", "Annuler")) return;
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                EditorUtility.DisplayDialog("Éclats du Seuil", "Unity n'a pas pu passer le projet sur Windows. Vérifie dans Unity Hub que le module "
                    + "« Windows Build Support » est installé pour cette version, puis recommence.", "OK");
        }

        [MenuItem("Éclats du Seuil/Construire le jeu pour ce PC")]
        public static void Build()
        {
            if (!OnWindows)
            {
                SwitchToPc();
                if (OnWindows)
                    EditorUtility.DisplayDialog("Éclats du Seuil", "Projet réglé pour ce PC. Relance « Construire le jeu pour ce PC » quand Unity a "
                        + "fini de réimporter.", "OK");
                return;
            }
            string[] scenes = (EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0])
                .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Éclats du Seuil", "Aucune scène à construire : lance d'abord « Préparer l'essai de style ».", "OK");
                return;
            }
            string output = Path.GetFullPath(Output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            if (report != null && report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("Éclats du Seuil : jeu construit pour ce PC (" + (report.summary.totalSize / (1024 * 1024)) + " Mo) : " + output);
                EditorUtility.RevealInFinder(output);
            }
            else
            {
                string result = report != null ? report.summary.result.ToString() : "inconnu";
                EditorUtility.DisplayDialog("Éclats du Seuil", "La construction n'a pas abouti (" + result + "). Le détail est dans la console.", "OK");
            }
        }
    }
}
