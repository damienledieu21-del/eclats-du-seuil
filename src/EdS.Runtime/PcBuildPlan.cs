using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>Sous-lot V2.64 : étape suivante des menus « Régler le projet pour ce PC » et « Construire le jeu pour ce PC ».</summary>
    public enum PcBuildStep
    {
        /// <summary>Déjà réglé pour Windows : rien à changer.</summary>
        AlreadyOnPc,
        /// <summary>Réglé pour une autre cible : demander s'il faut passer sur Windows.</summary>
        AskSwitch,
        /// <summary>Changement refusé par Damien : rien n'est fait.</summary>
        Cancelled,
        /// <summary>Unity n'a pas pu passer sur Windows (module « Windows Build Support » absent).</summary>
        SwitchFailed,
        /// <summary>Passé sur Windows : relancer la construction quand Unity a fini de réimporter.</summary>
        SwitchedRelaunch,
        /// <summary>Aucune scène à construire : lancer d'abord « Préparer l'essai de style ».</summary>
        NoScenes,
        /// <summary>Tout est prêt : construire.</summary>
        Build,
    }

    /// <summary>
    /// Sous-lot V2.64 (revue Codex de la PR #276 : parcours de construction testé) : décisions des menus de construction pour le PC, sans
    /// Unity. L'éditeur (<c>EdsPcBuild</c>) ne fait qu'appeler Unity et afficher les messages rendus ici.
    /// </summary>
    public static class PcBuildPlan
    {
        /// <summary>Jeu construit (relatif au dossier du projet Unity, non suivi par git).</summary>
        public const string Output = "Builds/PC/EclatsDuSeuil.exe";

        /// <summary>
        /// V3.03 (6/n) : jeu de mesure (construit « de développement », avec le relevé du Profiler de Unity écrit dans un fichier au lancement),
        /// à part du jeu normal.
        /// </summary>
        public const string ProfiledOutput = "Builds/PCMesure/EclatsDuSeuil.exe";

        /// <summary>Menu « Régler le projet pour ce PC » : première étape.</summary>
        public static PcBuildStep Switch(bool onWindows) => onWindows ? PcBuildStep.AlreadyOnPc : PcBuildStep.AskSwitch;

        /// <summary>Après la question : refusé, échec de Unity, ou passé sur Windows.</summary>
        public static PcBuildStep AfterSwitch(bool accepted, bool switched) =>
            !accepted ? PcBuildStep.Cancelled : switched ? PcBuildStep.SwitchedRelaunch : PcBuildStep.SwitchFailed;

        /// <summary>Menu « Construire le jeu pour ce PC » : régler d'abord la cible, puis vérifier qu'il y a des scènes.</summary>
        public static PcBuildStep Build(bool onWindows, int sceneCount) =>
            !onWindows ? PcBuildStep.AskSwitch : sceneCount <= 0 ? PcBuildStep.NoScenes : PcBuildStep.Build;

        /// <summary>Scènes à construire : celles qui sont cochées et ont un chemin, dans l'ordre des réglages de Unity.</summary>
        public static IReadOnlyList<string> Scenes(IEnumerable<(string? Path, bool Enabled)>? scenes) =>
            (scenes ?? Array.Empty<(string?, bool)>()).Where(s => s.Enabled && !string.IsNullOrEmpty(s.Path)).Select(s => s.Path!).ToList();

        /// <summary>Message à afficher pour une étape (null : aucun message).</summary>
        public static string? Message(PcBuildStep step)
        {
            switch (step)
            {
                case PcBuildStep.AlreadyOnPc: return "Le projet est déjà réglé pour ce PC (Windows).";
                case PcBuildStep.AskSwitch:
                    return "Le projet va être réglé pour Windows. Unity réimporte alors les textures (plusieurs minutes, une seule fois) ; "
                        + "ensuite le jeu prend moins de mémoire dans l'éditeur.\n\nPour reconstruire pour le téléphone plus tard, choisis Android "
                        + "dans « File → Build Profiles ».";
                case PcBuildStep.SwitchFailed:
                    return "Unity n'a pas pu passer le projet sur Windows. Vérifie dans Unity Hub que le module « Windows Build Support » est "
                        + "installé pour cette version, puis recommence.";
                case PcBuildStep.SwitchedRelaunch: return "Projet réglé pour ce PC. Relance « Construire le jeu pour ce PC » quand Unity a fini de réimporter.";
                case PcBuildStep.NoScenes: return "Aucune scène à construire : lance d'abord « Préparer l'essai de style ».";
                default: return null;
            }
        }

        /// <summary>Message de fin de construction.</summary>
        public static string Result(bool succeeded, string? result, ulong bytes, string output) =>
            succeeded
                ? "Jeu construit pour ce PC (" + (bytes / (1024UL * 1024UL)) + " Mo) : " + output
                : "La construction n'a pas abouti (" + (string.IsNullOrEmpty(result) ? "inconnu" : result) + "). Le détail est dans la console.";
    }
}
