using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;

namespace EdS.Game
{
    /// <summary>
    /// V3.10 (chantier des performances, défaut 7 de l'essai joué du 8 décembre 2026, soir : les premières images dans la zone, 0,8 à 1,4 s,
    /// dont le monde 0,06 à 0,46 s) : le jeu construit pour PC tourne sous Mono, qui compile chaque méthode à son premier appel. Les
    /// premières images d'une partie payaient la compilation de tout le code du monde (règles, combat, créatures, quêtes) d'un coup. Ici, le
    /// code des projets portables (aucun appel à Unity : leurs initialisations statiques peuvent tourner sur un autre fil) est compilé
    /// d'avance sur un fil de calcul en priorité basse, pendant le logo et l'écran titre. Les types et méthodes génériques ouverts, les
    /// méthodes abstraites, natives ou fournies par le moteur sont laissés (compilés à leur premier appel, comme avant).
    /// </summary>
    public static class CodeWarmup
    {
        /// <summary>
        /// Projets compilés d'avance : les projets portables du cœur (aucune dépendance à Unity), dans l'ordre : d'abord ce qui fait avancer
        /// le monde à chaque image (règles du combat, partie, monde), puis la lecture des données (déjà en partie compilée par la lecture
        /// de la partie au lancement) et le réseau. Environ 19 000 méthodes (relevé du 9 décembre 2026).
        /// </summary>
        public static readonly string[] Assemblies = { "EdS.Simulation", "EdS.Runtime", "EdS.World", "EdS.Domain", "EdS.Data", "EdS.Data.Json", "EdS.Net" };

        private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static Thread _thread;

        /// <summary>Compilation d'avance terminée (ou abandonnée sur une erreur).</summary>
        public static bool Done => _done;
        private static volatile bool _done;

        /// <summary>Lance la compilation d'avance (une seule fois par lancement du jeu).</summary>
        public static void Start()
        {
            if (_thread != null) return;
            _thread = new Thread(Run) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "EdS : code compilé d'avance" };
            _thread.Start();
        }

        private static void Run()
        {
            var clock = Stopwatch.StartNew();
            int methods = 0, refused = 0;
            try
            {
                foreach (string name in Assemblies)
                {
                    Assembly assembly = Load(name);
                    if (assembly == null) continue;
                    foreach (Type type in TypesOf(assembly))
                    {
                        if (type == null || type.ContainsGenericParameters) continue;
                        foreach (MethodInfo method in type.GetMethods(Declared)) Prepare(method, ref methods, ref refused);
                        foreach (ConstructorInfo constructor in type.GetConstructors(Declared)) Prepare(constructor, ref methods, ref refused);
                    }
                }
                UnityEngine.Debug.Log("Code compilé d'avance (V3.10) : " + methods + " méthodes en " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s"
                    + (refused > 0 ? " (" + refused + " laissées)" : ""));
            }
            catch (Exception e)   // jamais le jeu : la compilation se fera au premier appel, comme avant
            {
                UnityEngine.Debug.LogWarning("Code compilé d'avance (V3.10) : arrêté après " + methods + " méthodes (" + e.Message + ")");
            }
            finally
            {
                _done = true;
            }
        }

        /// <summary>Une méthode compilable d'avance : un corps en code intermédiaire, sans paramètre de type ouvert.</summary>
        public static bool Wanted(MethodBase method) =>
            method != null && !method.IsAbstract && !method.ContainsGenericParameters
            && (method.Attributes & MethodAttributes.PinvokeImpl) == 0
            && (method.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0;

        private static void Prepare(MethodBase method, ref int methods, ref int refused)
        {
            if (!Wanted(method)) return;
            try
            {
                method.MethodHandle.GetFunctionPointer();   // Mono compile la méthode (sans l'exécuter)
                methods++;
            }
            catch (Exception)
            {
                refused++;
            }
        }

        private static Assembly Load(string name)
        {
            try
            {
                return Assembly.Load(name);   // déjà chargé, ou lu dans le dossier du jeu
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Type[] TypesOf(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types;
            }
        }
    }
}
