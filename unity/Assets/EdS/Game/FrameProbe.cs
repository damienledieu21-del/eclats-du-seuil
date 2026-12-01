using System;
using System.Diagnostics;
using System.IO;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.89 (essais automatiques du 29 novembre au 1er décembre 2026 : dehors, une image de plus de 100 ms environ toutes les 2,0 s, cause
    /// inconnue) : chronomètre des grands morceaux de la boucle du jeu. <see cref="Lap"/> clôt un morceau (le temps depuis le précédent) ;
    /// <see cref="Frame"/>, au début de chaque image, écrit la saccade de l'image d'avant dans <c>Logs/EssaiAuto/saccades.txt</c> (éditeur)
    /// ou <c>saccades.txt</c> du dossier des données (jeu construit) : la durée, ce qu'a pris le jeu, ses morceaux les plus longs et le reste
    /// (rendu, éditeur, autre). Aucune allocation sans saccade. Mesure seulement.
    /// </summary>
    public static class FrameProbe
    {
        private static readonly HitchLog Log = new HitchLog();
        private static readonly Stopwatch Clock = new Stopwatch();
        private static int _collections;
        private static string _path;
        private static bool _broken;
        private static int _written;

        /// <summary>Relecture indépendante de la PR #303 : lignes écrites au plus par lancement (le fichier ne grossit pas sans fin).</summary>
        public const int MaxLines = 500;

        /// <summary>Le lieu affiché (posé par le jeu), écrit avec chaque saccade.</summary>
        public static string Place { get; set; } = "";

        /// <summary>Début d'une image : écrit la saccade de l'image précédente, s'il y en a une, puis repart.</summary>
        public static void Frame()
        {
            int collections = GC.CollectionCount(0);
            float frame = Time.unscaledDeltaTime;
            string when = frame > HitchLog.HitchSeconds ? DateTime.Now.ToString("HH:mm:ss.f") : "";   // l'heure n'est écrite qu'à une saccade
            string line = Log.Close(frame, collections - _collections, Place, when);
            _collections = collections;
            // Relecture indépendante de la PR #303 : une image sans le focus (éditeur en arrière-plan, point d'arrêt) n'est pas une saccade du jeu.
            if (line != null && Application.isFocused) Write(line);
            Clock.Restart();
        }

        /// <summary>Clôt le morceau <paramref name="name"/> (une chaîne fixe : rien n'est alloué) : le temps depuis le morceau précédent.</summary>
        public static void Lap(string name)
        {
            Log.Lap(name, Clock.Elapsed.TotalMilliseconds);
            Clock.Restart();
        }

        private static void Write(string line)
        {
            if (_broken || _written >= MaxLines) return;
            try
            {
                if (_path == null)
                {
                    string folder = Application.isEditor ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "EssaiAuto")
                        : Application.persistentDataPath;
                    Directory.CreateDirectory(folder);
                    _path = Path.Combine(folder, "saccades.txt");
                    // Un séparateur par lancement : les lignes de deux essais ne se mélangent pas.
                    File.AppendAllText(_path, Environment.NewLine + "--- lancement du " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + " ---" + Environment.NewLine);
                }
                _written++;
                File.AppendAllText(_path, line + Environment.NewLine + (_written == MaxLines ? "(relevé arrêté : " + MaxLines + " lignes)" + Environment.NewLine : ""));
            }
            catch (Exception e)   // relecture indépendante de la PR #303 : toute erreur arrête le relevé, jamais le jeu
            {
                _broken = true;   // disque plein ou dossier interdit : on cesse d'écrire, le jeu continue
                UnityEngine.Debug.LogWarning("Relevé des saccades arrêté : " + e.Message);
            }
        }
    }
}
