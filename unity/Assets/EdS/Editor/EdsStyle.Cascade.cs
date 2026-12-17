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
        /// V3.23.17 : la cascade de glace sculptée (<see cref="IceFallLooks.AssetFolder"/>, reconnue par <see cref="IceFallLooks.NameOf"/>) :
        /// même traitement que les kits (une matière URP d'après « cascade_glace_couleur » et « cascade_glace_normale »), puis une glace
        /// polie (<see cref="FrozenFallLooks.Smoothness"/>). Sans dossier : rien, sans erreur (la chute gelée garde les formes simples).
        /// </summary>
        private static void IceFallPiece(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(IceFallLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { IceFallLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => IceFallLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + IceFallLooks.NameOf(path) + ".mat");
                if (material != null && material.HasProperty("_Smoothness"))
                {
                    material.SetFloat("_Smoothness", (float)FrozenFallLooks.Smoothness);
                    EditorUtility.SetDirty(material);
                }
            }
            if (paths.Count > 0) notes.Add("Cascade de glace sculptée : " + string.Join(", ", paths.Select(IceFallLooks.NameOf)) + ".");
        }
    }
}
