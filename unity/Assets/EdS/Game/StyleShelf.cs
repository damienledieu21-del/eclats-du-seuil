using System;
using System.Collections.Generic;
using System.Reflection;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.03 (chargement par zone) : une étagère du catalogue de style (<see cref="StyleShelves"/>) : les objets Unity (modèle, matériau,
    /// texture) d'un élément d'une famille, rangés à part dans le jeu construit par l'éditeur (<c>EdsShelves</c>) et lus au premier usage
    /// (<see cref="Fill"/>). Dans l'éditeur, le catalogue garde tout : rien n'est lu ici.
    /// </summary>
    public sealed class StyleShelf : ScriptableObject
    {
        /// <summary>Un champ de l'élément : son nom et ses valeurs (une seule hors tableau).</summary>
        [Serializable]
        public sealed class Slot
        {
            public string Field;
            public bool Array;
            public UnityEngine.Object[] Values = new UnityEngine.Object[0];
        }

        public Slot[] Slots = new Slot[0];

        /// <summary>Étagères déjà lues (ou absentes) : une seule lecture par élément.</summary>
        private static readonly HashSet<string> Read = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Lectures faites dans cette partie (journal).</summary>
        public static int Loads { get; private set; }

        /// <summary>
        /// Remplit l'élément <paramref name="element"/> (une classe du catalogue : <see cref="Wave5Look"/>, <see cref="BuildingLook"/>…) depuis
        /// son étagère <paramref name="index"/> de <paramref name="family"/>, une seule fois ; sans étagère (-1) : rien. Rend false si
        /// l'étagère manque (l'élément reste sans modèle, comme un modèle absent).
        /// </summary>
        public static bool Fill(object element, string family, int index)
        {
            if (element == null || index < 0) return true;
            string path = StyleShelves.Path(family, index);
            if (!Read.Add(path)) return true;
            StyleShelf shelf = Load(path);
            if (shelf == null) return false;
            foreach (Slot slot in shelf.Slots)
            {
                FieldInfo field = slot == null ? null : element.GetType().GetField(slot.Field ?? "", BindingFlags.Public | BindingFlags.Instance);
                if (field == null) continue;
                field.SetValue(element, slot.Array ? Typed(slot.Values, field.FieldType.GetElementType()) : (slot.Values.Length > 0 ? slot.Values[0] : null));
            }
            return true;
        }

        /// <summary>Le modèle <paramref name="index"/> d'une famille de modèles seuls (<c>GameObject[]</c> : lot C, fêtes…), lu au premier usage.</summary>
        public static GameObject Model(GameObject[] models, string family, int index)
        {
            if (models == null || index < 0 || index >= models.Length) return null;
            if (models[index] != null) return models[index];
            string path = StyleShelves.Path(family, index);
            if (!Read.Add(path)) return null;
            StyleShelf shelf = Load(path);
            GameObject model = shelf != null && shelf.Slots.Length > 0 && shelf.Slots[0] != null && shelf.Slots[0].Values.Length > 0
                ? shelf.Slots[0].Values[0] as GameObject : null;
            models[index] = model;
            return model;
        }

        private static StyleShelf Load(string path)
        {
            Used.Add(path);
            Loads++;
            // V3.03 (2/n) : une étagère lue d'avance (Preload) est reprise ; sinon lue tout de suite.
            StyleShelf shelf = Ahead.TryGetValue(path, out ResourceRequest ahead) ? ahead.asset as StyleShelf : Resources.Load<StyleShelf>(path);
            if (shelf != null && ahead != null) Hits++;
            if (shelf == null) Debug.LogWarning("Catalogue : étagère absente (" + path + ") ; reconstruire le jeu.");
            return shelf;
        }

        private static object Typed(UnityEngine.Object[] values, Type element)
        {
            if (element == null) return null;
            System.Array array = System.Array.CreateInstance(element, values.Length);
            for (int i = 0; i < values.Length; i++)
                if (values[i] == null || element.IsInstanceOfType(values[i])) array.SetValue(values[i], i);
            return array;
        }

        /// <summary>Oublie les étagères lues (nouvelle lecture du catalogue).</summary>
        public static void Forget() => Read.Clear();

        /// <summary>V3.03 (2/n) : étagères lues dans cette partie (gardées pour la lecture d'avance du prochain lancement).</summary>
        private static readonly HashSet<string> Used = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Revue Codex de la PR #320 (P2) : étagères venues de la liste des lancements précédents (utilisées alors) ; celles que
        /// <see cref="PreloadAll"/> demande sans liste ne sont pas gardées si ce lancement ne s'en sert pas.
        /// </summary>
        private static readonly HashSet<string> Listed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>V3.03 (2/n) : étagères demandées d'avance (en arrière-plan), par chemin.</summary>
        private static readonly Dictionary<string, ResourceRequest> Ahead = new Dictionary<string, ResourceRequest>(StringComparer.Ordinal);

        /// <summary>Étagères trouvées lues d'avance (journal).</summary>
        public static int Hits { get; private set; }

        /// <summary>Fichier des étagères utilisées aux lancements précédents (dossier « cache » des données du jeu).</summary>
        private static string ListPath => System.IO.Path.Combine(Application.persistentDataPath, "cache", "etageres.txt");

        /// <summary>
        /// V3.03 (2/n) (essai du 4 décembre 2026 : 131 étagères lues une à une pendant la construction de la zone, 30 s de plus et des images
        /// figées de plusieurs secondes) : demande en arrière-plan les étagères utilisées aux lancements précédents (jeu construit seulement),
        /// à la suite du catalogue. Unity les lit dans l'ordre ; <see cref="AheadDone"/> dit quand toutes sont lues : le jeu attend ce moment
        /// (l'écran titre s'anime) avant de construire la zone, sans quoi une lecture immédiate attendrait la fin de toutes.
        /// </summary>
        public static int Preload()
        {
            if (Application.isEditor || Ahead.Count > 0) return 0;
            string[] paths;
            try
            {
                paths = System.IO.File.Exists(ListPath) ? System.IO.File.ReadAllLines(ListPath) : new string[0];
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                return 0;
            }
            foreach (string line in paths)
            {
                string path = line.Trim();
                if (!path.StartsWith(StyleShelves.Folder + "/", StringComparison.Ordinal) || Ahead.ContainsKey(path)) continue;
                Ahead[path] = Resources.LoadAsync<StyleShelf>(path);
                Listed.Add(path);
            }
            return Ahead.Count;
        }

        /// <summary>
        /// V3.03 (3/n) (essai du 4 décembre 2026, 16 h 26 : sans liste, 131 étagères lues une à une, aventure ouverte à 56 s au lieu de 36) :
        /// sans liste des lancements précédents (premier lancement d'un jeu installé, cache effacé), toutes les étagères du catalogue
        /// <paramref name="catalog"/> sont demandées en arrière-plan, comme la V3.02 lisait tout : jamais plus lent qu'avant les étagères.
        /// Rend le nombre de demandes.
        /// </summary>
        public static int PreloadAll(StyleCatalog catalog)
        {
            if (catalog == null || Application.isEditor || Ahead.Count > 0) return 0;
            foreach (string family in StyleShelves.Families)
            {
                FieldInfo field = typeof(StyleCatalog).GetField(family, BindingFlags.Public | BindingFlags.Instance);
                if (!(field?.GetValue(catalog) is System.Array items)) continue;
                string[] names = catalog.ShelfNames(family);
                for (int i = 0; i < items.Length; i++)
                {
                    object element = items.GetValue(i);
                    int shelf = names != null ? (i < names.Length && names[i] != null && element == null ? i : -1)
                        : element != null && element.GetType().GetField("Shelf")?.GetValue(element) is int n ? n : -1;
                    if (shelf < 0) continue;
                    string path = StyleShelves.Path(family, shelf);
                    if (!Ahead.ContainsKey(path)) Ahead[path] = Resources.LoadAsync<StyleShelf>(path);
                }
            }
            return Ahead.Count;
        }

        /// <summary>V3.03 (2/n) : toutes les étagères demandées d'avance sont-elles lues ?</summary>
        public static bool AheadDone
        {
            get
            {
                foreach (ResourceRequest r in Ahead.Values)
                    if (r != null && !r.isDone) return false;
                return true;
            }
        }

        /// <summary>
        /// V3.03 (2/n) : garde la liste des étagères utilisées (celles de ce lancement et des précédents, au plus <see cref="KeptPaths"/>),
        /// pour les lire d'avance au prochain lancement. Jeu construit seulement ; écrit sur un fil de calcul.
        /// </summary>
        public static void SaveUsed() => SaveUsed(false);

        /// <summary>
        /// Revue Codex de la PR #320 (2e tour, P2) : aussi après chaque zone montée (porte, secteur) et en quittant le jeu
        /// (<paramref name="now"/> : écrit tout de suite, sur le fil du jeu) ; rien si aucune nouvelle étagère n'a servi depuis la dernière fois.
        /// </summary>
        public static void SaveUsed(bool now)
        {
            if (Application.isEditor || Used.Count == 0 || Used.Count == _savedUsed) return;
            _savedUsed = Used.Count;
            var all = new List<string>(Used);
            // Relecture indépendante de la PR #320 : seules les étagères qui existent dans ce jeu construit restent dans la liste. Revue Codex
            // (P2) : et seulement celles de la liste d'avant (utilisées à un lancement précédent), pas toutes celles de PreloadAll.
            foreach (KeyValuePair<string, ResourceRequest> known in Ahead)
                if (Listed.Contains(known.Key) && !Used.Contains(known.Key) && all.Count < KeptPaths && known.Value != null && known.Value.isDone
                    && known.Value.asset != null) all.Add(known.Key);
            string path = ListPath;
            void Write()
            {
                lock (WriteLock)   // deux écritures de suite (zone, puis départ) ne se mêlent pas
                {
                    try
                    {
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                        System.IO.File.WriteAllLines(path, all);
                    }
                    catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
                    {
                        Debug.LogWarning("Étagères non gardées : " + e.Message);
                    }
                }
            }
            if (now) Write();
            else System.Threading.Tasks.Task.Run(Write);
        }

        private static readonly object WriteLock = new object();

        /// <summary>Nombre d'étagères utilisées à la dernière liste gardée (-1 : aucune encore).</summary>
        private static int _savedUsed = -1;

        /// <summary>Étagères gardées au plus dans la liste.</summary>
        public const int KeptPaths = 2000;
    }
}
