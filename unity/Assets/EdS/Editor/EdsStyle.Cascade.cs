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
                IceFallFinish(AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + IceFallLooks.NameOf(path) + ".mat"));
            }
            if (paths.Count > 0) notes.Add("Cascade de glace sculptée : " + string.Join(", ", paths.Select(IceFallLooks.NameOf)) + ".");
        }

        /// <summary>
        /// V3.23.21 (essai de Damien du 18 décembre 2026 : en jeu, la cascade paraissait blanc-gris plutôt que bleu pâle) : la glace polie
        /// (<see cref="FrozenFallLooks.Smoothness"/>) teintée d'un bleu glacé pâle (<see cref="IceFallLooks.Tint"/>, couleur de base
        /// multipliée par la texture). Vrai si la matière a changé ; rien si elle manque ou si elle est déjà ainsi.
        /// </summary>
        private static bool IceFallFinish(Material material)
        {
            if (material == null) return false;
            var tint = new Color((float)IceFallLooks.Tint.R, (float)IceFallLooks.Tint.G, (float)IceFallLooks.Tint.B, 1f);
            bool changed = false;
            foreach (string property in new[] { "_BaseColor", "_Color" })
            {
                if (!material.HasProperty(property)) continue;
                Color now = material.GetColor(property);
                if (Mathf.Abs(now.r - tint.r) < 0.002f && Mathf.Abs(now.g - tint.g) < 0.002f && Mathf.Abs(now.b - tint.b) < 0.002f && Mathf.Abs(now.a - 1f) < 0.002f) continue;
                material.SetColor(property, tint);
                changed = true;
            }
            if (material.HasProperty("_Smoothness") && Mathf.Abs(material.GetFloat("_Smoothness") - (float)FrozenFallLooks.Smoothness) > 0.002f)
            {
                material.SetFloat("_Smoothness", (float)FrozenFallLooks.Smoothness);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(material);
            return changed;
        }

        /// <summary>
        /// V3.23.21 : avant chaque construction (<see cref="PrepareForBuild"/>), la matière déjà faite de la cascade (V3.23.17, V3.23.19)
        /// reçoit la teinte bleu glacé si elle ne l'a pas encore, sans refaire toute l'étape (aucune nouvelle dépense Tripo : le même modèle,
        /// la même texture). Vrai si elle a changé.
        /// </summary>
        private static bool IceFallTintForBuild(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(IceFallLooks.AssetFolder)) return false;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + IceFallLooks.Model + ".mat");
            if (!IceFallFinish(material)) return false;
            notes.Add("Avant la construction : cascade de glace sculptée teintée de bleu glacé pâle.");
            return true;
        }
    }
}
