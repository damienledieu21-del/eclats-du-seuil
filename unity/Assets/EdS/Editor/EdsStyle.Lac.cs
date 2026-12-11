using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;

namespace EdS.Game.Editor
{
    public static partial class EdsStyle
    {
        /// <summary>
        /// V3.15.2 : le kit du lac des Aubes et des marais (<see cref="LakeLooks.AssetFolder"/>, reconnu par <see cref="LakeLooks.NameOf"/> :
        /// pontons, barques, cabane sur pilotis, roselière, ruine de l'île, séchoir à filets, feu de camp de Gaspard) : même traitement que
        /// les kits des dessous (une matière URP par modèle, d'après « &lt;nom&gt;_couleur » et « &lt;nom&gt;_normale »). Sans dossier : rien.
        /// </summary>
        private static void LakePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(LakeLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { LakeLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => LakeLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Lac des Aubes : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(LakeLooks.NameOf)) + ").");
        }
    }
}
