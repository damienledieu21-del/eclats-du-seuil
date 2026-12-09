using System;
using System.IO;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.10 (chantier des performances) : les trois préparations de la V3.10 sont actives par défaut ; pour mesurer ce que chacune apporte
    /// dans le jeu construit, un fichier <c>essai-perf.txt</c> du dossier des données (à côté de <c>saccades.txt</c>) peut en couper :
    /// « sans-code » (code compilé d'avance, <see cref="CodeWarmup"/>), « sans-repetition » (premières images répétées sous l'écran titre
    /// ou de chargement) et « sans-liberation » (mémoire rendue en revenant à l'écran titre). Lu une fois au lancement ; mesure seulement.
    /// </summary>
    public static class PerfTrial
    {
        public const string FileName = "essai-perf.txt";

        /// <summary>Code des projets portables compilé d'avance (<see cref="CodeWarmup"/>).</summary>
        public static bool Code { get; private set; } = true;

        /// <summary>Premières images d'une zone répétées sous l'écran titre ou l'écran de chargement (repères, PNJ, décor, rendu).</summary>
        public static bool Rehearsal { get; private set; } = true;

        /// <summary>Modèles, textures et mémoire de la partie quittée rendus avant de la relire (retour à l'écran titre).</summary>
        public static bool Release { get; private set; } = true;

        /// <summary>Les mots du fichier : rend (code, répétition, libération).</summary>
        public static (bool Code, bool Rehearsal, bool Release) Parse(string text)
        {
            string t = text ?? "";
            return (t.IndexOf("sans-code", StringComparison.OrdinalIgnoreCase) < 0,
                t.IndexOf("sans-repetition", StringComparison.OrdinalIgnoreCase) < 0,
                t.IndexOf("sans-liberation", StringComparison.OrdinalIgnoreCase) < 0);
        }

        /// <summary>Lit le fichier s'il existe et écrit dans le journal du jeu ce qui est actif.</summary>
        public static void Read()
        {
            try
            {
                string path = Path.Combine(Application.persistentDataPath, FileName);
                if (!File.Exists(path)) return;
                (Code, Rehearsal, Release) = Parse(File.ReadAllText(path));
                Debug.Log("Essai des performances (" + FileName + ") : code compilé d'avance " + (Code ? "oui" : "non") + ", premières images répétées "
                    + (Rehearsal ? "oui" : "non") + ", mémoire rendue " + (Release ? "oui" : "non"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Essai des performances : " + FileName + " illisible (" + e.Message + ")");
            }
        }
    }
}
