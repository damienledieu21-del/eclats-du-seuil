using System;
using System.IO;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.74 : au lancement, copie la sauvegarde de l'ancien dossier (« DefaultCompany/unity », <see cref="SaveMigration"/>) dans le dossier
    /// actuel, une seule fois : un marqueur évite qu'une « Nouvelle partie » (qui met la sauvegarde de côté) ne la ramène. Seuls
    /// <c>vallons.json</c> et sa copie de secours <c>.bak</c> sont repris, chacun seulement s'il manque dans le nouveau dossier ; chaque fichier est
    /// copié vers un <c>.tmp</c> puis renommé (pas de fichier partiel). Rien n'est écrasé ni supprimé ; une erreur (disque, droits) est écrite
    /// dans le journal et le jeu continue (sans marqueur : nouvel essai au prochain lancement).
    /// </summary>
    public static class SaveFolderMigration
    {
        private const string Folder = "sauvegardes", Marker = "reprise-faite.txt";
        private static readonly string[] Names = { "vallons.json", "vallons.json.bak" };

        public static void Run()
        {
            try
            {
                string legacy = SaveMigration.LegacyFolder(Application.persistentDataPath);
                if (legacy == null) return;
                string from = Path.Combine(legacy, Folder), to = Path.Combine(Application.persistentDataPath, Folder);
                string marker = Path.Combine(to, Marker);
                if (File.Exists(marker)) return;
                Directory.CreateDirectory(to);
                // Chaque fichier est repris seul s'il manque dans le nouveau dossier : une reprise interrompue (le .bak qui échoue après le
                // fichier principal) est complétée au lancement suivant, le marqueur n'étant écrit qu'une fois tout passé.
                if (Directory.Exists(from))
                {
                    foreach (string name in Names)
                    {
                        string source = Path.Combine(from, name), target = Path.Combine(to, name), temp = target + ".tmp";
                        if (!SaveMigration.ShouldCopy(File.Exists(source), File.Exists(target))) continue;
                        File.Copy(source, temp, true);
                        File.Move(temp, target);
                        Debug.Log("Sauvegarde reprise de l'ancien dossier : " + name);
                    }
                }
                File.WriteAllText(marker, "Reprise des sauvegardes de l'ancien dossier faite.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                Debug.LogWarning("Reprise des sauvegardes de l'ancien dossier impossible : " + e.Message);
            }
        }
    }
}
