using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// Essai du 23 décembre 2026 (« images trop pixelisées » : logo et peinture de l'écran titre, enseigne des étals, au quart sur le PC de Damien) :
    /// ces quelques images échappent à la limite de textures (<see cref="MachineTier.SharpOf"/>). Comme <see cref="EdsBuildingTextures"/> : à
    /// l'ouverture de l'éditeur et avant toute construction, seules celles dont le réglage change sont réimportées (une soixantaine, une fois).
    /// <b>Jamais par un <c>AssetPostprocessor</c></b> : en ajouter un, ou changer sa version, fait réimporter toutes les images du projet (une heure
    /// sur le PC de Damien ; docs/UNITY.md).
    /// </summary>
    [InitializeOnLoad]
    public static class EdsSharpTextures
    {
        static EdsSharpTextures()
        {
            EditorApplication.delayCall += () => Sort();
        }

        /// <summary>Règle les images de l'interface qui doivent rester nettes.</summary>
        public static void Sort()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/EdS/Interface" }) ?? new string[0])
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    SharpImage sharp = MachineTier.SharpOf(path);
                    if (sharp == SharpImage.None || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    if (sharp == SharpImage.Plain)
                    {
                        if (!importer.mipmapEnabled && importer.npotScale == TextureImporterNPOTScale.None) continue;
                        importer.mipmapEnabled = false;
                        importer.npotScale = TextureImporterNPOTScale.None;   // 1 280 × 720 et 1 920 × 1 080 : à leur taille, pas ramenées à 1 024 × 512
                    }
                    else
                    {
                        if (importer.ignoreMipmapLimit) continue;
                        importer.ignoreMipmapLimit = true;
                    }
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            if (changed > 0) Debug.Log("Images nettes de l'interface : " + changed + " réglage(s) changé(s).");
        }
    }
}
