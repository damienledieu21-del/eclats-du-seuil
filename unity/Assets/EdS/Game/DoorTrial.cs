using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.05 (3e partie) : essai des portes dans le jeu construit (l'essai automatique, lui, ne tourne que dans l'éditeur). Si le fichier
    /// <see cref="TriggerName"/> est dans le dossier des données du jeu à l'ouverture de l'aventure (une ligne : le parcours, « sombres » par
    /// défaut), il est effacé (un seul essai) et le jeu passe seul les portes du parcours (<see cref="EssaiRoutes"/>), une à la fois, la
    /// construction finie et 3 s après. Pour chaque porte : la ligne « Changement de zone » du journal du jeu, la pire image et les images
    /// longues jusqu'à la porte suivante ; le tout dans <see cref="ReportName"/>. Mesure seulement : la partie est sauvegardée à chaque porte
    /// comme en jouant (à remettre après l'essai).
    /// </summary>
    public sealed class DoorTrial
    {
        /// <summary>Fichier qui demande l'essai (dossier des données du jeu).</summary>
        public const string TriggerName = "essai-portes.txt";

        /// <summary>Rapport de l'essai (dossier des données du jeu).</summary>
        public const string ReportName = "essai-portes-rapport.txt";

        /// <summary>Attente après une construction avant la porte suivante (s).</summary>
        public const float PauseSeconds = 3f;

        /// <summary>Image longue (s).</summary>
        public const float LongSeconds = 0.25f;

        private readonly AdventureSession _adventure;
        private readonly List<string> _doors;
        private readonly MethodInfo _pass;
        private readonly FieldInfo _zone;
        private readonly StringBuilder _report = new StringBuilder();
        private readonly string _path;
        private int _index;
        private float _readyAt;
        private string _door;
        private float _worst;
        private int _long;
        private int _frames;
        private readonly Func<string, bool> _ready;
        private readonly Func<string> _prepared;
        private string _next;
        private float _prepareFrom;

        /// <summary>V3.05 (3e partie) : attente au plus de la zone préparée avant de passer la porte (s).</summary>
        public const float PrepareSeconds = 60f;

        private DoorTrial(AdventureSession adventure, List<string> doors, MethodInfo pass, FieldInfo zone, string path, Func<string, bool> ready,
            Func<string> prepared)
        {
            _adventure = adventure;
            _ready = ready;
            _prepared = prepared;
            _doors = doors;
            _pass = pass;
            _zone = zone;
            _path = path;
            _readyAt = Time.realtimeSinceStartup + 10f;   // le monde s'installe d'abord
            Application.logMessageReceived += OnLog;
        }

        /// <summary>L'essai est-il fini ?</summary>
        public bool Done { get; private set; }

        /// <summary>
        /// L'essai demandé par le fichier <see cref="TriggerName"/>, ou null (pas de fichier, pas dans les Vallons, ou code du jeu changé : le
        /// motif va au rapport).
        /// </summary>
        /// <param name="ready">V3.05 (3e partie) : prépare la zone derrière une porte (comme en s'en approchant) et dit si c'est fini ; null : rien.</param>
        /// <param name="prepared">Ce que la dernière préparation a donné (rapport).</param>
        public static DoorTrial Requested(AdventureSession adventure, Func<string, bool> ready = null, Func<string> prepared = null)
        {
            if (adventure == null || Application.isEditor) return null;
            string folder = Application.persistentDataPath, trigger = Path.Combine(folder, TriggerName), path = Path.Combine(folder, ReportName);
            try
            {
                if (!File.Exists(trigger)) return null;
                string route = File.ReadAllText(trigger).Trim();
                File.Delete(trigger);
                if (route.Length == 0) route = "sombres";
                Type type = typeof(AdventureSession);
                MethodInfo pass = type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(m => m.Name == "Pass" && m.GetParameters().Length == 1);
                FieldInfo zone = type.GetField("_zone", BindingFlags.Instance | BindingFlags.NonPublic);
                if (pass == null || zone == null || adventure.CurrentZone != EssaiRoutes.Start)
                {
                    File.WriteAllText(path, "Essai des portes refusé : " + (pass == null || zone == null ? "code du jeu changé" : "le héros n'est pas dans les Vallons") + "\n");
                    return null;
                }
                List<string> doors = EssaiRoutes.Route(route).Where(s => s.Door != null).Select(s => s.Door).ToList();
                var trial = new DoorTrial(adventure, doors, pass, zone, path, ready, prepared);
                trial._report.AppendLine("Essai des portes dans le jeu construit (parcours " + route + ") — " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
                trial._report.AppendLine(SystemInfo.graphicsDeviceName + " · " + SystemInfo.processorType + " · " + SystemInfo.systemMemorySize + " Mo · "
                    + Screen.width + "×" + Screen.height);
                trial.Flush();
                return trial;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Essai des portes : " + e.Message);
                return null;
            }
        }

        /// <summary>Une image : relève, puis passe la porte suivante quand la zone est construite et la pause finie.</summary>
        public void Frame(bool building)
        {
            if (Done) return;
            float dt = Time.unscaledDeltaTime;
            if (_door != null)
            {
                _frames++;
                if (dt > _worst) _worst = dt;
                if (dt > LongSeconds) _long++;
            }
            if (building)
            {
                _readyAt = Time.realtimeSinceStartup + PauseSeconds;
                return;
            }
            if (Time.realtimeSinceStartup < _readyAt) return;
            if (_next == null)
            {
                if (_door != null)
                    _report.AppendLine("   porte « " + _door + " » : pire image " + (_worst * 1000f).ToString("0") + " ms, images de plus de "
                        + (LongSeconds * 1000f).ToString("0") + " ms : " + _long + " sur " + _frames);
                _door = null;
                if (_index >= _doors.Count)
                {
                    Finish("Fin : terminé");
                    return;
                }
                _next = _doors[_index++];
                _prepareFrom = Time.realtimeSinceStartup;
            }
            // V3.05 (3e partie) : la zone derrière la porte se prépare d'abord, comme quand le personnage s'en approche.
            if (_ready != null)
            {
                bool done = _ready(_next);
                if (!done && Time.realtimeSinceStartup - _prepareFrom < PrepareSeconds) return;
                _report.AppendLine("   préparée en approchant : " + (done ? _prepared?.Invoke() ?? "oui" : "pas finie après " + PrepareSeconds.ToString("0") + " s"));
            }
            string door = _next;
            _next = null;
            object zone = _zone.GetValue(_adventure);
            object found = zone?.GetType().GetMethod("DoorOf")?.Invoke(zone, new object[] { door });
            if (found == null)
            {
                Finish("Fin : arrêté, porte « " + door + " » introuvable dans " + _adventure.CurrentZone);
                return;
            }
            try
            {
                // Relecture indépendante de la PR #324 : un passage refusé (sauvegarde ratée) arrête l'essai.
                if (_pass.Invoke(_adventure, new[] { found }) is bool passed && !passed)
                {
                    Finish("Fin : arrêté, passage de « " + door + " » refusé");
                    return;
                }
            }
            catch (Exception e)
            {
                Finish("Fin : arrêté, passage de « " + door + " » en erreur (" + (e.InnerException ?? e).Message + ")");
                return;
            }
            _door = door;
            _worst = 0f;
            _long = 0;
            _frames = 0;
            _readyAt = Time.realtimeSinceStartup + PauseSeconds;
            Flush();
        }

        /// <summary>Arrête l'essai (aventure quittée) ; le rapport le dit.</summary>
        public void Stop()
        {
            if (!Done) Finish("Fin : arrêté, aventure quittée");
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (message != null && message.StartsWith("Changement de zone", StringComparison.Ordinal)) _report.AppendLine("   " + message.Split('\n')[0]);
        }

        private void Finish(string why)
        {
            Done = true;
            Application.logMessageReceived -= OnLog;
            _report.AppendLine(why);
            Flush();
        }

        private void Flush()
        {
            try
            {
                File.WriteAllText(_path, _report.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Essai des portes : rapport non écrit (" + e.Message + ")");
            }
        }
    }
}
