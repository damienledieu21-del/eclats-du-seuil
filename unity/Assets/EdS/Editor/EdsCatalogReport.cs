using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.03 (chargement par zone) : rapport de ce que le catalogue de style fait charger, par champ du catalogue et par genre d'objet
    /// (mémoire de chaque objet dans l'éditeur, <c>Profiler.GetRuntimeMemorySizeLong</c>). Un objet partagé compte pour le premier champ qui
    /// le référence. Écrit dans <c>Logs/catalogue_tailles.txt</c> du projet Unity. Sert à choisir ce qui se charge à la demande.
    /// </summary>
    public static class EdsCatalogReport
    {
        public const string Output = "Logs/catalogue_tailles.txt";

        [MenuItem("Éclats du Seuil/Mesures/Rapport du catalogue (tailles par famille)", false, 42)]
        public static void Write()
        {
            StyleCatalog catalog = AssetDatabase.LoadAssetAtPath<StyleCatalog>(EdsStyle.CatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning("Rapport du catalogue : pas de catalogue (" + EdsStyle.CatalogPath + ").");
                return;
            }
            var seen = new HashSet<int>();
            var lines = new List<(string Field, long Bytes, int Count, string Kinds)>();
            long total = 0;
            foreach (FieldInfo field in typeof(StyleCatalog).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var roots = new List<UnityEngine.Object>();
                Collect(field.GetValue(catalog), roots, 0);
                if (roots.Count == 0) continue;
                long bytes = 0;
                int count = 0;
                var kinds = new Dictionary<string, long>();
                foreach (UnityEngine.Object o in EditorUtility.CollectDependencies(roots.ToArray()))
                {
                    if (o == null || !seen.Add(o.GetInstanceID())) continue;
                    long size = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o);
                    bytes += size;
                    count++;
                    string kind = o.GetType().Name;
                    kinds[kind] = (kinds.TryGetValue(kind, out long k) ? k : 0) + size;
                }
                total += bytes;
                lines.Add((field.Name, bytes, count, string.Join(", ", kinds.OrderByDescending(p => p.Value).Take(4)
                    .Select(p => p.Key + " " + Mb(p.Value)))));
            }
            var text = new StringBuilder();
            text.AppendLine("Catalogue de style : " + Mb(total) + " (mémoire dans l'éditeur), " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            foreach (var line in lines.OrderByDescending(l => l.Bytes))
                text.AppendLine(line.Field + " : " + Mb(line.Bytes) + " · " + line.Count + " objets · " + line.Kinds);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Output)));
            File.WriteAllText(Output, text.ToString());
            Debug.Log("Rapport du catalogue écrit : " + Path.GetFullPath(Output) + " (" + Mb(total) + ").");
        }

        private static string Mb(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("0.0") + " Mo";

        /// <summary>Objets Unity d'une valeur (champ, tableau, classe sérialisée), sur quelques niveaux.</summary>
        private static void Collect(object value, List<UnityEngine.Object> into, int depth)
        {
            if (value == null || depth > 4) return;
            if (value is UnityEngine.Object o)
            {
                if (o != null) into.Add(o);
                return;
            }
            if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum) return;
            if (value is IEnumerable items)
            {
                foreach (object item in items) Collect(item, into, depth + 1);
                return;
            }
            if (!value.GetType().IsSerializable && value.GetType().GetCustomAttribute<SerializableAttribute>() == null) return;
            foreach (FieldInfo f in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                Collect(f.GetValue(value), into, depth + 1);
        }
    }
}
