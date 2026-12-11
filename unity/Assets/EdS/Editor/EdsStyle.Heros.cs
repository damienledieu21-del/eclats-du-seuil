using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    public static partial class EdsStyle
    {
        /// <summary>
        /// V3.15.3 : le kit du héros (<see cref="HeroKit.AssetFolder"/>, reconnu par <see cref="HeroKit.NameOf"/> : cape, masse, hache,
        /// marteau, rondache, et leurs versions légères) : même traitement que les autres kits de l'atelier (une matière URP par modèle,
        /// d'après « &lt;nom&gt;_couleur » et « &lt;nom&gt;_normale ») ; la version légère prend la matière de la pleine. En plus, l'acier :
        /// le masque « &lt;nom&gt;_metal » (métal dans le rouge, lissé dans l'alpha) est posé sur la matière. Sans dossier : rien.
        /// </summary>
        private static void HeroPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(HeroKit.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { HeroKit.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => HeroKit.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                string name = HeroKit.NameOf(path), textures = HeroKit.Base(name);
                OwnMaterial(path, notes, textures == name ? null : textures);
                HeroMetal(textures);
            }
            if (paths.Count > 0) notes.Add("Kit du héros : " + paths.Count + " modèles (" + string.Join(", ", paths.Select(HeroKit.NameOf)) + ").");
        }

        /// <summary>
        /// Le masque de métal et de lissé de <paramref name="name"/> (importé sans correction de couleur) sur sa matière « Generated » :
        /// l'acier brille, le bois et le cuir restent mats. Sans masque (la cape) ou sans matière : rien.
        /// </summary>
        private static void HeroMetal(string name)
        {
            string map = HeroKit.AssetFolder + "/" + name + "_metal.png";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");
            if (material == null || !(AssetImporter.GetAtPath(map) is TextureImporter importer)) return;
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            Texture2D mask = Texture2DAt(map);
            if (mask == null) return;
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", (float)HeroKit.MetalSmoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);   // le lissé vient de l'alpha du masque
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
        }
    }
}
