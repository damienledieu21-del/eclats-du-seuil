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
        /// V3.15.5 : le kit des coteaux, des hautes collines et de l'autel de l'Aube (<see cref="CoteauxLooks.AssetFolder"/>, reconnu par
        /// <see cref="CoteauxLooks.NameOf"/> : château viticole et sa tour, pressoir, chai, cuve, charrette de vendange, bergerie, enclos de
        /// pierre, cairn, mouton, chèvre, autel) : même traitement que les kits des dessous (une matière URP par modèle, d'après
        /// « &lt;nom&gt;_couleur » et « &lt;nom&gt;_normale »). Sans dossier : rien, sans erreur (chaque lieu garde son habit d'avant).
        /// </summary>
        private static void CoteauxPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(CoteauxLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { CoteauxLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => CoteauxLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                // Les modèles posés par dizaines (pans de l'enclos, cairns, cuves, charrettes, bêtes) sont instanciés, comme les pièces du Bourg.
                string name = CoteauxLooks.NameOf(path);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/" + name + ".mat");
                if (material != null && CoteauxLooks.Instanced(name)) material.enableInstancing = true;
            }
            if (paths.Count > 0) notes.Add("Coteaux et collines : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(CoteauxLooks.NameOf)) + ").");
        }
    }
}
