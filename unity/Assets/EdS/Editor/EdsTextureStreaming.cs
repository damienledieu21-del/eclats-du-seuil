using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// V3.02 (1/n), chargement à la demande (accord de Damien du 4 décembre 2026) : marque pour le chargement progressif des mipmaps
    /// (<c>TextureImporter.streamingMipmaps</c>) les textures des modèles du jeu, c'est-à-dire celles que le catalogue (<c>StyleCatalog</c>) et
    /// les modèles des dossiers <c>Resources</c> utilisent par leurs matériaux. Règle : <see cref="TextureStreaming.Streams"/> (les textures
    /// posées directement par le code, l'interface et les icônes restent lues en entier). Le jeu active le chargement progressif au lancement
    /// (<c>DeviceQuality.Apply</c>). Fait par « Construire le jeu pour ce PC » avant la construction, ou par le menu ; seules les textures dont
    /// le réglage change sont réimportées (la première fois, beaucoup : une question est posée avant). Pas d'<c>AssetPostprocessor</c> (il
    /// ferait réimporter toutes les textures du projet).
    /// </summary>
    public static class EdsTextureStreaming
    {
        private const string Title = "Éclats du Seuil : chargement progressif des textures";

        [MenuItem("Éclats du Seuil/Textures : chargement progressif (lancement plus court)", false, 27)]
        private static void FromMenu() => Prepare(true, true);

        /// <summary>
        /// Préférence de l'éditeur : état du projet au dernier passage complet (date du catalogue, nombre de modèles des ressources). La
        /// recherche des dépendances prend plusieurs minutes sur le PC de Damien : « Construire le jeu pour ce PC » la saute si rien n'a changé.
        /// </summary>
        private const string StampKey = "EdS.TextureStreaming.Stamp";

        /// <summary>
        /// Marque les textures qui doivent l'être. <paramref name="ask"/> : demande avant une longue réimportation. Rend false seulement si la
        /// réimportation a été refusée (le jeu se construit quand même, comme avant).
        /// </summary>
        public static bool Prepare(bool ask, bool force = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            string stamp = Stamp(out string catalog, out string[] models);
            if (catalog == null)
            {
                Debug.LogWarning("Textures : pas de catalogue de style (StyleCatalog) ; rien n'est marqué.");
                return true;
            }
            if (!force && EditorPrefs.GetString(StampKey, "") == stamp) return true;
            List<TextureImporter> pending = Pending(catalog, models, out int streamed, out int kept);
            if (pending.Count == 0)
            {
                EditorPrefs.SetString(StampKey, stamp);
                Debug.Log("Textures : " + streamed + " en chargement progressif, " + kept + " lues en entier ; rien à changer.");
                return true;
            }
            if (ask && pending.Count > 20 && !EditorUtility.DisplayDialog(Title, pending.Count + " textures passent au chargement progressif : le "
                + "lancement du jeu sera bien plus court. Unity doit les réimporter une fois (de quelques minutes à plus d'une heure sur ce PC).",
                "Réimporter maintenant", "Plus tard")) return false;
            int done = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (TextureImporter importer in pending)
                {
                    if (done % 25 == 0) EditorUtility.DisplayProgressBar(Title, importer.assetPath, done / (float)pending.Count);
                    importer.streamingMipmaps = !importer.streamingMipmaps;
                    importer.SaveAndReimport();
                    done++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }
            EditorPrefs.SetString(StampKey, stamp);
            Debug.Log("Textures : " + streamed + " en chargement progressif, " + kept + " lues en entier ; " + done + " réglage(s) changé(s).");
            return true;
        }

        /// <summary>Catalogue, modèles des ressources (chargés par leur chemin) et état du projet qui en découle.</summary>
        private static string Stamp(out string catalog, out string[] models)
        {
            catalog = (AssetDatabase.FindAssets("t:StyleCatalog", null) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => !string.IsNullOrEmpty(p));
            // Modèles chargés par leur chemin (Resources.Load : mine, crypte, grottes, créatures de l'Envers).
            models = (AssetDatabase.FindAssets("t:GameObject", null) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p != null && p.Replace('\\', '/').Contains("/Resources/")).ToArray();
            if (catalog == null) return "";
            // Relecture indépendante, puis revue Codex de la PR #319 : l'état couvre le catalogue, tous les modèles, matériaux et textures
            // du projet, avec la date de chaque fichier et de son « .meta » (un matériau qui prend une autre texture, un réglage d'importation
            // changé, un fichier ajouté ou retiré la changent). Quelques secondes, contre plusieurs minutes pour les dépendances.
            var files = new List<(string, long, long)> { Dated(catalog) };
            foreach (string filter in new[] { "t:GameObject", "t:Material", "t:Texture2D" })
                foreach (string guid in AssetDatabase.FindAssets(filter, null) ?? new string[0])
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(path)) files.Add(Dated(path));
                }
            return catalog + "|" + TextureStreaming.Stamp(files);
        }

        private static (string, long, long) Dated(string path) =>
            (path, Written(path), Written(path + ".meta"));

        private static long Written(string path)
        {
            try
            {
                return System.IO.File.Exists(path) ? System.IO.File.GetLastWriteTimeUtc(path).Ticks : 0;
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                return -1;
            }
        }

        /// <summary>Importateurs dont le réglage doit changer ; <paramref name="streamed"/> et <paramref name="kept"/> : bilan voulu.</summary>
        private static List<TextureImporter> Pending(string catalog, string[] models, out int streamed, out int kept)
        {
            streamed = 0;
            kept = 0;
            var pending = new List<TextureImporter>();
            var roots = new List<string> { catalog };
            roots.AddRange(models);
            var used = new HashSet<string>(AssetDatabase.GetDependencies(roots.Distinct().ToArray(), true) ?? new string[0]);
            var direct = new HashSet<string>(AssetDatabase.GetDependencies(catalog, false) ?? new string[0]);
            foreach (string path in used)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                TextureStreaming.Kind kind = importer.textureType == TextureImporterType.Default ? TextureStreaming.Kind.Default
                    : importer.textureType == TextureImporterType.NormalMap ? TextureStreaming.Kind.Normal : TextureStreaming.Kind.Other;
                bool wanted = TextureStreaming.Streams(path, kind, true, direct.Contains(path), importer.mipmapEnabled, importer.isReadable);
                if (wanted) streamed++;
                else kept++;
                if (importer.streamingMipmaps != wanted) pending.Add(importer);
            }
            return pending;
        }
    }
}
