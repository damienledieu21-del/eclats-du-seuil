using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// V3.26.3 : réglage d'import des images des façades (<see cref="FacadeLooks.KindOf"/>) : des nombres, pas des couleurs. Comme <see cref="EdsSharpTextures"/> :
    /// à l'ouverture de l'éditeur et avant toute construction, seules celles dont le réglage change sont réimportées (31 petites images, une fois ; quelques
    /// secondes). Jamais par un <c>AssetPostprocessor</c>, qui ferait réimporter toutes les images du projet. Tant que ce n'est pas fait, le jeu garde
    /// l'ancienne matière (<c>SpaceView.FacadeLook</c>).
    /// </summary>
    [InitializeOnLoad]
    public static class EdsFacadeTextures
    {
        static EdsFacadeTextures()
        {
            EditorApplication.delayCall += () => Sort();
        }

        /// <summary>Règle les images des façades qui ne le sont pas encore.</summary>
        public static void Sort()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(FacadeLooks.AssetFolder)) return;
            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FacadeLooks.AssetFolder }) ?? new string[0])
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    FacadeImage kind = FacadeLooks.KindOf(path);
                    if (kind == FacadeImage.None || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    if (!Set(importer, kind)) continue;
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            if (changed > 0) Debug.Log("Images des façades : " + changed + " réglage(s) changé(s).");
        }

        /// <summary>Vrai si un réglage a changé.</summary>
        private static bool Set(TextureImporter importer, FacadeImage kind)
        {
            var now = new TextureImporterSettings();
            importer.ReadTextureSettings(now);
            var wanted = new TextureImporterSettings();
            importer.ReadTextureSettings(wanted);
            bool matter = kind == FacadeImage.Matter, detail = kind == FacadeImage.Detail;
            wanted.textureType = matter ? TextureImporterType.SingleChannel : TextureImporterType.Default;
            if (matter) wanted.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            wanted.sRGBTexture = false;
            wanted.alphaIsTransparency = false;
            wanted.mipmapEnabled = !matter;
            wanted.ignoreMipmapLimit = true;                  // nettes même quand les textures du décor sont au quart : c'est tout leur intérêt
            wanted.streamingMipmaps = false;
            wanted.readable = false;
            wanted.filterMode = matter ? FilterMode.Point : detail ? FilterMode.Trilinear : FilterMode.Bilinear;
            wanted.wrapMode = detail ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            wanted.aniso = detail ? 4 : 1;
            wanted.npotScale = TextureImporterNPOTScale.None;
            TextureImporterCompression compression = kind == FacadeImage.Mask ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            bool same = TextureImporterSettings.Equal(now, wanted) && importer.textureCompression == compression && importer.maxTextureSize == 1024;
            if (same) return false;
            importer.SetTextureSettings(wanted);
            importer.textureCompression = compression;
            importer.maxTextureSize = 1024;
            return true;
        }
    }
}
