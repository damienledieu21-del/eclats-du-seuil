using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V2.94 (essai joué du 2 décembre 2026, défaut 18 : vaches, cerfs, loups, épouvantail, lame de l'épée, four à pain… tout blancs) : les
    /// modèles Sketchfab convertis de GLB en FBX gardent leurs images dans le fichier, nommées « Image_0 » sans extension ; l'import d'Unity
    /// ne les reconnaît pas et laisse les matériaux sans texture (relevé <c>materiaux.txt</c> de l'essai automatique : « AUCUNE TEXTURE »).
    /// Pour chaque FBX de <c>Assets/Style</c> dans ce cas : les images (couleur de base et relief) sont écrites dans un dossier
    /// <c>&lt;modèle&gt;_textures</c> à côté du modèle (taille gardée jusqu'à 1024 : mémoire graphique des PC modestes), un matériau URP par
    /// matériau du FBX les porte (découpe de la transparence si l'image en a une), et l'import du modèle est redirigé vers ces matériaux.
    /// Fait seul au chargement de l'éditeur (un FBX déjà vu, de même taille et même date, n'est pas relu : registre dans <c>Library</c>),
    /// ou par le menu « Éclats du Seuil → Textures intégrées des modèles » (tout est refait). Le fichier FBX n'est jamais modifié.
    /// </summary>
    [InitializeOnLoad]
    public static class EdsEmbeddedTextures
    {
        private const string Scope = "Assets/Style";
        private const string FolderSuffix = "_textures";

        /// <summary>Taille maximale des images extraites (px).</summary>
        public const int MaxSize = 1024;

        private static string Ledger => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "EdS_textures_integrees.txt");

        static EdsEmbeddedTextures()
        {
            EditorApplication.delayCall += () => Repair(false);
        }

        [MenuItem("Éclats du Seuil/Textures intégrées des modèles (Sketchfab)")]
        private static void RepairAll() => Repair(true);

        private sealed class Pending
        {
            public string Model;
            public string Folder;
            public readonly Dictionary<string, (string Base, string Normal)> Materials = new Dictionary<string, (string, string)>();
        }

        private static void Repair(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(Scope)) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            HashSet<string> seen = force ? new HashSet<string>() : ReadLedger();
            var ledger = new List<string>();
            var pending = new List<Pending>();
            int images = 0;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { Scope }) ?? Array.Empty<string>();
            foreach (string path in guids.Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal))
            {
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                string full = Path.GetFullPath(path);
                FileInfo info;
                try { info = new FileInfo(full); }
                catch (ArgumentException) { continue; }
                if (!info.Exists) continue;
                string key = path + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
                if (seen.Contains(key)) { ledger.Add(key); continue; }
                IReadOnlyList<FbxEmbeddedImage> found;
                try { found = FbxEmbeddedMedia.Read(File.ReadAllBytes(full)); }
                catch (IOException) { continue; }   // fichier occupé : relu au prochain chargement
                ledger.Add(key);
                var usable = found.Where(i => i.UnreadableByUnity && i.Extension != null && (i.IsBase || i.IsNormal)).ToList();
                if (usable.Count == 0) continue;
                var job = new Pending { Model = path, Folder = path.Substring(0, path.Length - 4) + FolderSuffix };
                if (!AssetDatabase.IsValidFolder(job.Folder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(job.Folder));
                foreach (FbxEmbeddedImage image in usable)
                {
                    job.Materials.TryGetValue(image.Material, out var maps);
                    if (image.IsBase ? maps.Base != null : maps.Normal != null) continue;   // une seule image par rôle
                    string file = job.Folder + "/" + Safe(image.Material) + (image.IsBase ? "_couleur" : "_relief") + image.Extension;
                    try { File.WriteAllBytes(Path.GetFullPath(file), image.Content); }
                    catch (IOException) { continue; }
                    images++;
                    job.Materials[image.Material] = image.IsBase ? (file, maps.Normal) : (maps.Base, file);
                }
                if (job.Materials.Count > 0) pending.Add(job);
            }
            if (pending.Count > 0)
            {
                AssetDatabase.Refresh();
                foreach (Pending job in pending)
                    foreach (var maps in job.Materials.Values)
                    {
                        Prepare(maps.Base, false);
                        Prepare(maps.Normal, true);
                    }
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (Pending job in pending)
                    {
                        if (!(AssetImporter.GetAtPath(job.Model) is ModelImporter importer)) continue;
                        foreach (KeyValuePair<string, (string Base, string Normal)> m in job.Materials)
                        {
                            Material material = MaterialFor(job.Folder + "/" + Safe(m.Key) + ".mat", lit, m.Value.Base, m.Value.Normal);
                            if (material != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), material);
                        }
                        importer.SaveAndReimport();
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }
                AssetDatabase.SaveAssets();
                Debug.Log("Textures intégrées (V2.94) : " + pending.Count + " modèle(s) réparé(s), " + images + " image(s) extraite(s) — "
                    + string.Join(", ", pending.Select(p => Path.GetFileNameWithoutExtension(p.Model))));
            }
            else if (force) Debug.Log("Textures intégrées (V2.94) : aucun modèle à réparer.");
            WriteLedger(ledger);
        }

        /// <summary>Réglages d'import d'une image extraite : relief marqué comme tel, taille plafonnée.</summary>
        private static void Prepare(string path, bool normal)
        {
            if (path == null || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            bool changed = false;
            if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
            if (importer.maxTextureSize > MaxSize) { importer.maxTextureSize = MaxSize; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>Le matériau URP d'un matériau du FBX (créé ou mis à jour) : couleur de base, relief, découpe de la transparence.</summary>
        private static Material MaterialFor(string path, Shader lit, string basePath, string normalPath)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            if (created) material = new Material(lit);
            else material.shader = lit;
            material.SetColor("_BaseColor", Color.white);
            Texture2D baseMap = basePath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(basePath) : null;
            if (baseMap != null)
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTexture("_MainTex", baseMap);
                if (AssetImporter.GetAtPath(basePath) is TextureImporter t && t.DoesSourceTextureHaveAlpha())
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cutoff", 0.5f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = 2450;   // AlphaTest
                }
            }
            Texture2D normalMap = normalPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;
            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.EnableKeyword("_NORMALMAP");
            }
            if (created) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Nom de fichier sûr (lettres, chiffres, tiret, soulignés).</summary>
        internal static string Safe(string name)
        {
            var s = new StringBuilder();
            foreach (char c in name ?? "") s.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
            return s.Length == 0 ? "materiau" : s.ToString();
        }

        private static HashSet<string> ReadLedger()
        {
            try { return File.Exists(Ledger) ? new HashSet<string>(File.ReadAllLines(Ledger)) : new HashSet<string>(); }
            catch (IOException) { return new HashSet<string>(); }
        }

        private static void WriteLedger(List<string> lines)
        {
            try { File.WriteAllLines(Ledger, lines, new UTF8Encoding(false)); }
            catch (IOException) { }
        }
    }
}
