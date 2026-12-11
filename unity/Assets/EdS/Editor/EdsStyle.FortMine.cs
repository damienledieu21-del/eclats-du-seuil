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
        /// V3.15.6 : le kit de la mine, du fort des bandits, des terres corrompues et des passages (<see cref="FortMineLooks.AssetFolder"/>,
        /// reconnu par <see cref="FortMineLooks.NameOf"/>) : même traitement que les kits des dessous et de l'abbaye (une matière URP par
        /// modèle, d'après « &lt;nom&gt;_couleur » et « &lt;nom&gt;_normale »). Les modèles posés plusieurs fois (rails, tronçons de faille,
        /// pierres levées, éclats, tentes, tours d'angle, maisons) ont leur matière instanciée, comme les pièces du Bourg. Sans dossier :
        /// rien, sans erreur (chaque lieu garde son habit d'avant).
        /// </summary>
        private static void FortMinePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(FortMineLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { FortMineLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => FortMineLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                string name = FortMineLooks.NameOf(path);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");
                if (material != null && FortMineLooks.Instanced(name)) material.enableInstancing = true;
            }
            if (paths.Count > 0) notes.Add("Mine, fort, terres corrompues et passages : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(FortMineLooks.NameOf)) + ").");
        }
    }
}
