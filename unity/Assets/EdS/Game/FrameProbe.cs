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

        /// <summary>V3.00 : images encore à décrire dans le journal du jeu (<see cref="Watch"/>).</summary>
        private static int _watched;

        /// <summary>
        /// V3.00 (essai sur le PC du 3 décembre 2026 : une image de 49 à 60 s au lancement du jeu construit, dont 30 à 41 s hors du code du
        /// jeu) : une étape du démarrage, écrite dans le journal du jeu (<c>Player.log</c>, ou la console de l'éditeur) avec l'heure depuis le
        /// lancement, les ramassages de la mémoire et la mémoire gérée. Seulement au démarrage et à la fermeture de l'écran titre.
        /// </summary>
        public static void Mark(string stage)
        {
            UnityEngine.Debug.Log("Démarrage : " + stage + " · " + Time.realtimeSinceStartup.ToString("0.0") + " s · " + GC.CollectionCount(0)
                + " ramassages · " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " Mo gérés");
        }

        /// <summary>V3.02 : textures du chargement progressif (nombre, mémoire voulue et prise, budget) dans le journal du jeu.</summary>
        public static void Textures()
        {
            const float mb = 1024f * 1024f;
            UnityEngine.Debug.Log("Textures : progressif " + (QualitySettings.streamingMipmapsActive ? "actif" : "inactif") + ", "
                + Texture.streamingTextureCount + " progressives, " + Texture.nonStreamingTextureCount + " entières ; mémoire "
                + (Texture.currentTextureMemory / mb).ToString("0") + " Mo (voulue " + (Texture.desiredTextureMemory / mb).ToString("0")
                + ", entières " + (Texture.nonStreamingTextureMemory / mb).ToString("0") + ", totale " + (Texture.totalTextureMemory / mb).ToString("0")
                + ") ; budget " + QualitySettings.streamingMipmapsMemoryBudget.ToString("0") + " Mo");
        }

        /// <summary>V3.03 (7/n) : temps depuis le début de l'image précédente.</summary>
        private static readonly System.Diagnostics.Stopwatch FrameClock = new System.Diagnostics.Stopwatch();

        /// <summary>V3.00 : décrit aussi les <paramref name="frames"/> prochaines images dans le journal (durée, ramassages, mémoire).</summary>
        public static void Watch(int frames) => _watched = Math.Max(_watched, frames);

        /// <summary>Début d'une image : écrit la saccade de l'image précédente, s'il y en a une, puis repart.</summary>
        public static void Frame()
        {
            // V3.03 (7/n) (relevé du Profiler du 4 décembre 2026) : la durée de l'image est mesurée d'un début d'image au suivant, comme les
            // morceaux (Lap) qu'elle contient. Time.unscaledDeltaTime arrivait une image en retard : la durée d'une étape longue (le sol,
            // 1,6 à 4,9 s) était écrite sur l'image suivante, en « reste (rendu…) », comme une première image du sol figée.
            float frame = FrameClock.IsRunning ? (float)FrameClock.Elapsed.TotalSeconds : 0f;
            FrameClock.Restart();
            FrameTimingManager.CaptureFrameTimings();   // V3.10 : temps vus par Unity (processeur, fil du rendu, carte graphique)
            if (_watched > 0)
            {
                _watched--;
                Mark("image de " + (frame * 1000f).ToString("0") + " ms");
            }
            int collections = GC.CollectionCount(0);
            string when = frame > HitchLog.HitchSeconds ? DateTime.Now.ToString("HH:mm:ss.f") : "";   // l'heure n'est écrite qu'à une saccade
            string line = Log.Close(frame, collections - _collections, Place, when);
            _collections = collections;
            // Relecture indépendante de la PR #303 : une image sans le focus (éditeur en arrière-plan, point d'arrêt) n'est pas une saccade du jeu.
            if (line != null && Application.isFocused) Write(line + Details());
            Clock.Restart();
        }

        private static readonly FrameTiming[] Timings = new FrameTiming[1];

        /// <summary>
        /// V3.10 (chantier des performances, défaut 6) : ce qui s'ajoute à une ligne de saccade : les temps relevés par Unity pour une image
        /// récente (quelques images de retard, le temps que la carte graphique rende les siens) et la mémoire du PC (<see cref="PcMemory"/>).
        /// </summary>
        private static string Details()
        {
            var text = new System.Text.StringBuilder();
            if (FrameTimingManager.IsFeatureEnabled() && FrameTimingManager.GetLatestTimings(1, Timings) > 0)
            {
                FrameTiming t = Timings[0];
                text.Append(" · Unity (image récente) : processeur ").Append(t.cpuMainThreadFrameTime.ToString("0")).Append(" ms dont attente de l'affichage ")
                    .Append(t.cpuMainThreadPresentWaitTime.ToString("0")).Append(" ms, fil du rendu ").Append(t.cpuRenderThreadFrameTime.ToString("0"))
                    .Append(" ms, carte graphique ").Append(t.gpuFrameTime.ToString("0")).Append(" ms");
            }
            string memory = PcMemory.Text();
            if (memory != null) text.Append(" · ").Append(memory);
            if (PaintedMap.Painting) text.Append(" · carte en peinture");   // V3.11.2 (défaut 8 de l'essai joué du 9 décembre 2026)
            return text.ToString();
        }

        /// <summary>Clôt le morceau <paramref name="name"/> (une chaîne fixe : rien n'est alloué) : le temps depuis le morceau précédent.</summary>
        public static void Lap(string name)
        {
            double ms = Clock.Elapsed.TotalMilliseconds;
            Log.Lap(name, ms);
            if (_trace != null)   // V3.05 (2e partie) : relevé cumulé d'un changement de zone
            {
                _trace.TryGetValue(name, out double sum);
                _trace[name] = sum + ms;
            }
            Clock.Restart();
        }

        private static System.Collections.Generic.Dictionary<string, double> _trace;
        private static System.Collections.Generic.Dictionary<string, int> _waits;

        /// <summary>V3.05 (2e partie) : une image passée à attendre <paramref name="what"/> (relevé cumulé d'un changement de zone).</summary>
        public static void Wait(string what)
        {
            if (_waits == null) return;
            _waits.TryGetValue(what, out int n);
            _waits[what] = n + 1;
        }

        /// <summary>V3.05 (7e partie) : un relevé cumulé est-il en cours (changement de zone) ?</summary>
        public static bool Tracing => _trace != null;

        /// <summary>V3.05 (2e partie) : commence à cumuler les morceaux (un changement de zone, sur plusieurs images).</summary>
        public static void BeginTrace()
        {
            _trace = new System.Collections.Generic.Dictionary<string, double>();
            _waits = new System.Collections.Generic.Dictionary<string, int>();
        }

        /// <summary>V3.05 (2e partie) : arrête le cumul ; rend les <paramref name="count"/> morceaux les plus longs (« nom 123 ms, … »).</summary>
        public static string EndTrace(int count)
        {
            if (_trace == null) return "";
            var all = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, double>>(_trace);
            var waits = _waits;
            _trace = null;
            _waits = null;
            all.Sort((x, y) => y.Value.CompareTo(x.Value));
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < all.Count && i < count; i++)
                text.Append(i == 0 ? "" : ", ").Append(all[i].Key).Append(' ').Append(all[i].Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" ms");
            if (waits != null)
                foreach (System.Collections.Generic.KeyValuePair<string, int> w in waits)
                    text.Append(" ; attente ").Append(w.Key).Append(" : ").Append(w.Value).Append(" images");
            return text.ToString();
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
