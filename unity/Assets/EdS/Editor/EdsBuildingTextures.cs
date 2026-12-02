using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// V2.87 (essai joué du 1er décembre 2026, défaut 12 : murs des maisons pixelisés en qualité « Basse ») : range les textures des
    /// bâtiments et du décor du bourg (<see cref="MachineTier.BuildingFolders"/>) : celles d'au plus <see cref="MachineTier.BuildingSharpSize"/>
    /// px ignorent la limite des textures, les plus grandes vont dans le groupe <see cref="MachineTier.BuildingGroup"/> (un cran de moins
    /// que la limite globale, posé au lancement par <c>DeviceQuality.Apply</c>). Fait à chaque ouverture de l'éditeur, après la compilation :
    /// seules les textures dont le réglage change sont réimportées (la première fois, celles des bâtiments ; ensuite, aucune). Pas de
    /// <c>AssetPostprocessor</c> : en ajouter un ferait réimporter toutes les textures du projet. Menu pour le refaire à la main.
    /// </summary>
    [InitializeOnLoad]
    public static class EdsBuildingTextures
    {
        static EdsBuildingTextures()
        {
            EditorApplication.delayCall += () => Sort(false);
        }

        [MenuItem("Éclats du Seuil/Textures des bâtiments (netteté en qualité Basse)")]
        private static void SortFromMenu() => Sort(true);

        /// <summary>V2.92 : dossier des sols du kit du Bourg (dalles de la place, bordure, rue pavée, ruelle).</summary>
        private const string GroundFolder = "Assets/EdS/Modeles/Decor/bourg_rues/";

        /// <summary>Crée le groupe s'il manque et règle les textures des bâtiments ; <paramref name="report"/> : écrit le bilan dans la console.</summary>
        private static void Sort(bool report)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!TextureMipmapLimitGroups.HasGroup(MachineTier.BuildingGroup))
            {
                TextureMipmapLimitGroups.CreateGroup(MachineTier.BuildingGroup);
                AssetDatabase.SaveAssets();   // relecture indépendante de la PR #301 : le groupe est écrit dans les réglages du projet tout de suite
            }
            int sharp = 0, grouped = 0, changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/EdS/Modeles" }) ?? new string[0])
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!MachineTier.IsBuildingTexture(path) || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    if (width <= 0 || height <= 0) continue;   // pas encore importée : réglée à la prochaine ouverture (pas de double réimport)
                    (bool ignore, string group) = MachineTier.BuildingImport(Mathf.Max(width, height));
                    if (ignore) sharp++;
                    else grouped++;
                    if (importer.ignoreMipmapLimit == ignore && (importer.mipmapLimitGroupName ?? "") == group) continue;
                    importer.ignoreMipmapLimit = ignore;
                    importer.mipmapLimitGroupName = group;
                    importer.SaveAndReimport();
                    changed++;
                }
                // V2.92 : les sols du kit du Bourg sont posés sommet par sommet sur le sol affiché (SpaceView.Drape) : leurs maillages doivent
                // être lisibles dans le jeu construit (dans l'éditeur, ils le sont toujours).
                foreach (string piece in new[] { BourgModels.Paving, BourgModels.Curb, BourgModels.Street, BourgModels.Lane })
                {
                    if (!(AssetImporter.GetAtPath(GroundFolder + "bourg_" + piece + ".fbx") is ModelImporter model))
                    {
                        // Relecture indépendante de la PR #307 : sans lui, le jeu construit poserait ce sol sur sa pente (dalles qui flottent).
                        Debug.LogWarning("Sol du kit du Bourg introuvable : " + GroundFolder + "bourg_" + piece + ".fbx (posé sur sa pente dans le jeu construit).");
                        continue;
                    }
                    if (model.isReadable) continue;
                    model.isReadable = true;
                    model.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            if (report || changed > 0)
                Debug.Log("Textures des bâtiments : " + sharp + " petites gardées nettes, " + grouped + " grandes dans le groupe « " + MachineTier.BuildingGroup
                    + " » ; " + changed + " réglage(s) changé(s).");
        }
    }
}
