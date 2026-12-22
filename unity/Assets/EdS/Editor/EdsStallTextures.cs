using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// Essai du 22 décembre 2026 : réglages d'import de l'image commune des étals d'artisan (<c>Resources/EdsEtals</c>) : 2 048 px, mipmaps (les
    /// pancartes se lisent de loin sans scintiller), bords bloqués, compression normale. Aucun menu à lancer.
    /// </summary>
    public sealed class EdsStallTextures : AssetPostprocessor
    {
        /// <summary>Version des réglages : la changer fait réimporter l'image.</summary>
        public override uint GetVersion() => 1;

        public static bool IsStallImage(string path) => (path ?? "").Replace('\\', '/').Contains("/Resources/EdsEtals/");

        private void OnPreprocessTexture()
        {
            if (!IsStallImage(assetPath) || !(assetImporter is TextureImporter importer)) return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
