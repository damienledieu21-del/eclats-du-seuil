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
        /// V3.15.4 : le kit de la vallée, de la cascade et de la forêt des Loups (<see cref="ValleyLooks.AssetFolder"/>, reconnu par
        /// <see cref="ValleyLooks.NameOf"/> : falaises, cabanes du pêcheur et du bûcheron, pont suspendu, tanière, pierres des druides,
        /// souche, tronc couché) : même traitement que les kits des dessous (une matière URP par modèle, d'après « &lt;nom&gt;_couleur » et
        /// « &lt;nom&gt;_normale »). Sans dossier : rien, sans erreur (chaque lieu garde son habit d'avant).
        /// </summary>
        private static void ValleyPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(ValleyLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { ValleyLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => ValleyLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                // Relecture indépendante de la PR #355 : les modèles posés par dizaines (pans de falaise, souches, troncs…) sont instanciés,
                // comme les pièces du Bourg.
                string name = ValleyLooks.NameOf(path);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");
                if (material != null && ValleyLooks.Instanced(name)) material.enableInstancing = true;
            }
            if (paths.Count > 0) notes.Add("Vallée et forêt : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(ValleyLooks.NameOf)) + ").");
        }
    }
}
