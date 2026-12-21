using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;

namespace EdS.Game.Editor
{
    public static partial class EdsStyle
    {
        /// <summary>
        /// V3.24.10 : les meubles de la maison à modèle propre (<see cref="HomeModels.AssetFolder"/>, reconnus par
        /// <see cref="HomeModels.NameOf"/> : le Cadre des Vallons) : même traitement que les kits (une matière URP par modèle, d'après
        /// « &lt;nom&gt;_couleur » et « &lt;nom&gt;_normale »). Sans dossier : rien, sans erreur (le meuble garde le socle des trophées).
        /// </summary>
        private static void HomePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(HomeModels.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { HomeModels.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => HomeModels.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Meubles de la maison : " + string.Join(", ", paths.Select(HomeModels.NameOf)) + ".");
        }
    }
}
