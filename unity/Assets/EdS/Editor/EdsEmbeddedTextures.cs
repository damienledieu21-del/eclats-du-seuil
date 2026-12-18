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

        [MenuItem("Éclats du Seuil/Textures intégrées des modèles (Sketchfab)", false, 25)]
        private static void RepairAll() => Repair(true);

        private sealed class Maps
        {
            public string Base;
            public string Normal;
            public bool Cutout;
        }

        private sealed class Pending
        {
            public string Model;
            public string Folder;
            public string Key;
            public bool Failed;
            public readonly Dictionary<string, Maps> Materials = new Dictionary<string, Maps>();
            public readonly Dictionary<string, string> Names = new Dictionary<string, string>();
            public readonly HashSet<string> Taken = new HashSet<string>();

            /// <summary>Relecture indépendante : nom de fichier propre à chaque matériau, même si deux noms se ressemblent une fois nettoyés.</summary>
            public string NameOf(string material)
            {
                if (Names.TryGetValue(material, out string known)) return known;
                string safe = Safe(material), name = safe;
                for (int n = 2; !Taken.Add(name); n++) name = safe + "_" + n;
                Names[material] = name;
                return name;
            }
        }

        /// <summary>Part des pixels transparents (alpha &lt; 128) entre lesquelles l'image est découpée (feuilles, toiles, franges).</summary>
        private const double CutoutMin = 0.005, CutoutMax = 0.95;

        private static void Repair(bool force)
        {
            // Relecture indépendante : jamais pendant une compilation, une mise à jour des ressources ou une construction sans fenêtre.
            if (Application.isBatchMode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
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
                var usable = found.Where(i => i.UnreadableByUnity && i.Extension != null && (i.IsBase || i.IsNormal)).ToList();
                if (usable.Count == 0)
                {
                    ledger.Add(key);   // rien à réparer : plus relu
                    continue;
                }
                var job = new Pending { Model = path, Folder = path.Substring(0, path.Length - 4) + FolderSuffix, Key = key };
                if (!AssetDatabase.IsValidFolder(job.Folder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(job.Folder));
                foreach (FbxEmbeddedImage image in usable)
                {
                    if (!job.Materials.TryGetValue(image.Material, out Maps maps)) job.Materials[image.Material] = maps = new Maps();
                    if (image.IsBase ? maps.Base != null : maps.Normal != null) continue;   // une seule image par rôle
                    string file = job.Folder + "/" + job.NameOf(image.Material) + (image.IsBase ? "_couleur" : "_relief") + image.Extension;
                    try { File.WriteAllBytes(Path.GetFullPath(file), image.Content); }
                    catch (IOException)
                    {
                        job.Failed = true;   // relecture indépendante : le modèle sera repris au prochain chargement
                        continue;
                    }
                    images++;
                    if (image.IsBase)
                    {
                        maps.Base = file;
                        maps.Cutout = HasCutout(image.Content);
                    }
                    else maps.Normal = file;
                }
                if (job.Materials.Values.Any(m => m.Base != null || m.Normal != null)) pending.Add(job);
            }
            if (pending.Count > 0)
            {
                AssetDatabase.Refresh();
                foreach (Pending job in pending)
                    foreach (Maps maps in job.Materials.Values)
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
                        foreach (KeyValuePair<string, Maps> m in job.Materials)
                        {
                            Material material = MaterialFor(job.Folder + "/" + job.NameOf(m.Key) + ".mat", lit, m.Value.Base, m.Value.Normal, m.Value.Cutout);
                            if (material != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), material);
                        }
                        importer.SaveAndReimport();
                        if (!job.Failed) ledger.Add(job.Key);   // relecture indépendante : inscrit seulement une fois le modèle refait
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
        private static Material MaterialFor(string path, Shader lit, string basePath, string normalPath, bool cutout)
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
                if (cutout)   // relecture indépendante : seulement une vraie transparence (pas un canal alpha plein ou vide)
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cutoff", 0.5f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = 2450;   // AlphaTest
                }
                else
                {
                    // Un matériau refait (menu) perd une découpe posée avant la relecture.
                    material.SetFloat("_AlphaClip", 0f);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.renderQueue = -1;   // celle du shader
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

        /// <summary>
        /// Relecture indépendante : l'image a-t-elle une vraie transparence à découper (entre 0,5 % et 95 % de pixels transparents) ? Un
        /// canal alpha plein, ou presque vide (fréquent après une conversion), ne découpe rien : le modèle reste visible.
        /// </summary>
        private static bool HasCutout(byte[] content)
        {
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(probe, content)) return false;
                Color32[] pixels = probe.GetPixels32();
                if (pixels == null || pixels.Length == 0) return false;
                int clear = 0;
                foreach (Color32 p in pixels) if (p.a < 128) clear++;
                double share = clear / (double)pixels.Length;
                return share > CutoutMin && share < CutoutMax;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
            }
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
