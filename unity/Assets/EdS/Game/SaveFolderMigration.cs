using System;
using System.IO;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.74 : au lancement, copie la sauvegarde de l'ancien dossier (« DefaultCompany/unity », <see cref="SaveMigration"/>) dans le dossier
    /// actuel, une seule fois (<see cref="SaveMigration.Copy"/> : marqueur, seulement <c>vallons.json</c> et son <c>.bak</c> s'ils manquent,
    /// copie par un <c>.tmp</c>, rien d'écrasé ni de supprimé). Une erreur (disque, droits) est écrite dans le journal et le jeu continue (sans
    /// marqueur : nouvel essai au prochain lancement).
    /// </summary>
    public static class SaveFolderMigration
    {
        public static void Run()
        {
            try
            {
                string legacy = SaveMigration.LegacyFolder(Application.persistentDataPath);
                if (legacy == null) return;
                foreach (string name in SaveMigration.Copy(legacy, Application.persistentDataPath))
                    Debug.Log("Sauvegarde reprise de l'ancien dossier : " + name);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                Debug.LogWarning("Reprise des sauvegardes de l'ancien dossier impossible : " + e.Message);
            }
        }
    }
}
