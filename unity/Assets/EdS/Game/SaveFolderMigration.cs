using System;
using System.IO;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.74 : au lancement, copie les sauvegardes de l'ancien dossier (« DefaultCompany/unity », <see cref="SaveMigration"/>) dans le dossier
    /// actuel quand elles n'y sont pas encore. Rien n'est écrasé ni supprimé ; une erreur (disque, droits) est écrite dans le journal et le
    /// jeu continue.
    /// </summary>
    public static class SaveFolderMigration
    {
        private const string Folder = "sauvegardes";

        public static void Run()
        {
            try
            {
                string legacy = SaveMigration.LegacyFolder(Application.persistentDataPath);
                if (legacy == null) return;
                string from = Path.Combine(legacy, Folder), to = Path.Combine(Application.persistentDataPath, Folder);
                if (!Directory.Exists(from)) return;
                Directory.CreateDirectory(to);
                foreach (string file in Directory.GetFiles(from))
                {
                    string target = Path.Combine(to, Path.GetFileName(file));
                    if (!SaveMigration.ShouldCopy(true, File.Exists(target))) continue;
                    File.Copy(file, target, false);
                    Debug.Log("Sauvegarde reprise de l'ancien dossier : " + Path.GetFileName(file));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                Debug.LogWarning("Reprise des sauvegardes de l'ancien dossier impossible : " + e.Message);
            }
        }
    }
}
