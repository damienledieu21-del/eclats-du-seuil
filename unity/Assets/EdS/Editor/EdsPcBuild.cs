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
        public const string Output = PcBuildPlan.Output;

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

        [MenuItem("Éclats du Seuil/Régler le projet pour ce PC", false, 1)]
        public static void SwitchToPc() => Show(SwitchStep());

        [MenuItem("Éclats du Seuil/Construire le jeu pour ce PC", false, 0)]
        public static void Build() => Build(false);

        /// <summary>
        /// V3.03 (6/n) : jeu de mesure, construit « de développement » dans <see cref="PcBuildPlan.ProfiledOutput"/> : au lancement, il écrit
        /// le relevé du Profiler (<c>StartupProfile</c>) ; le menu « Mesures → Analyser le relevé du lancement » le lit.
        /// </summary>
        [MenuItem("Éclats du Seuil/Mesures/Construire le jeu de mesure (Profiler)", false, 40)]
        public static void BuildProfiled() => Build(true);

        private static void Build(bool profiled)
        {
            string[] scenes = PcBuildPlan.Scenes((EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0])
                .Where(s => s != null).Select(s => (s.path, s.enabled))).ToArray();
            PcBuildStep step = PcBuildPlan.Build(OnWindows, scenes.Length);
            if (step == PcBuildStep.AskSwitch) step = SwitchStep();
            if (step != PcBuildStep.Build)
            {
                Show(step);
                return;
            }
            // V3.23.19 (essai du 18 décembre 2026 : cascade de glace sans matière, donc écartée) : ce qui manque aux modèles chargés par leur
            // nom (matières des kits, aurochs du catalogue) est préparé d'abord, sans relancer toute la préparation du style.
            EdsStyle.PrepareForBuild();
            // V3.02 (1/n) : textures des modèles en chargement progressif (une question avant la première, longue, réimportation).
            global::EdS.Editor.EdsTextureStreaming.Prepare(true);
            string output = Path.GetFullPath(profiled ? PcBuildPlan.ProfiledOutput : Output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            // V2.74 (essai joué du 30 novembre 2026, point 25) : le jeu construit porte son nom (dossier des sauvegardes et du journal) ; les
            // sauvegardes de l'ancien nom sont reprises au lancement (SaveMigration).
            PlayerSettings.companyName = SaveMigration.Company;
            PlayerSettings.productName = SaveMigration.Product;
            // V3.10 (chantier des performances) : les temps relevés par Unity (processeur, fil du rendu, carte graphique) dans le relevé des
            // saccades du jeu construit (FrameProbe).
            PlayerSettings.enableFrameTimingStats = true;
            BuildReport report;
            // V3.03 : familles lourdes du catalogue rangées sur des étagères le temps de la construction (lues au premier usage dans le jeu).
            try
            {
                EdsShelves.Shelve();   // relecture indépendante de la PR #320 : dans le try (une erreur en rangeant remet aussi l'original)
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = profiled ? BuildOptions.Development : BuildOptions.None,
                });
            }
            finally
            {
                EdsShelves.Restore();
            }
            bool ok = report != null && report.summary.result == BuildResult.Succeeded;
            string message = PcBuildPlan.Result(ok, report != null ? report.summary.result.ToString() : null, ok ? report.summary.totalSize : 0, output);
            if (ok)
            {
                Debug.Log("Éclats du Seuil : " + message);
                if (EdsBuildFog.Problem != null) EditorUtility.DisplayDialog("Éclats du Seuil", "Attention : " + EdsBuildFog.Problem, "OK");
                EditorUtility.RevealInFinder(output);
            }
            else EditorUtility.DisplayDialog("Éclats du Seuil", message, "OK");
        }

        /// <summary>Pose la question du changement de cible si besoin et rend l'étape obtenue (<see cref="PcBuildPlan"/>).</summary>
        private static PcBuildStep SwitchStep()
        {
            PcBuildStep step = PcBuildPlan.Switch(OnWindows);
            if (step != PcBuildStep.AskSwitch) return step;
            bool accepted = EditorUtility.DisplayDialog("Éclats du Seuil", PcBuildPlan.Message(step), "Régler pour ce PC", "Annuler");
            bool switched = accepted && EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            return PcBuildPlan.AfterSwitch(accepted, switched);
        }

        private static void Show(PcBuildStep step)
        {
            string message = PcBuildPlan.Message(step);
            if (message != null) EditorUtility.DisplayDialog("Éclats du Seuil", message, "OK");
        }
    }
}
