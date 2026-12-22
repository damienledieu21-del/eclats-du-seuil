using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.10 (décision de Damien du 21 décembre 2026, 21 h 16 : un modèle Tripo pour le « Cadre des Vallons ») : les meubles de la maison
    /// qui ont leur propre modèle dans <c>Resources/Maison</c>, chargé par son nom et préparé avant toute construction, sans passer par le
    /// catalogue du lot C. Le modèle du catalogue (<see cref="LotCModels.ForItem"/>, le socle des trophées pour le cadre) reste le repli :
    /// sans le fichier ou sans sa matière, rien ne change par rapport à la V3.24.9. Affichage seulement.
    /// </summary>
    public static class HomeModels
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Maison/&lt;nom&gt;</c>) et dans le projet.</summary>
        public const string Folder = "Maison/";

        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Maison";

        /// <summary>Le Cadre des Vallons (<c>.fbx</c>, <c>_couleur.jpg</c>, <c>_normale.png</c>), fiche K01 de <c>scripts/atelier/cadre</c>.</summary>
        public const string ValleyFrame = "cadre_des_vallons";

        /// <summary>
        /// Taille du Cadre des Vallons fini (largeur, profondeur, hauteur ; m), mesurée par l'atelier (<c>scripts/atelier/cadre/mesures.json</c>) :
        /// il tient dans l'emprise du catalogue de la maison (1 m × 0,25 m) sans être étiré.
        /// </summary>
        public static readonly (double Width, double Depth, double Height) ValleyFrameSize = (0.886, 0.162, 1.2);

        /// <summary>Objet du meuble, et le nom de son modèle.</summary>
        private static readonly Dictionary<string, string> ByItem = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["item.meuble_cadre_des_vallons"] = ValleyFrame,
        };

        /// <summary>Le modèle propre au meuble de l'objet <paramref name="item"/>, ou null (le modèle du catalogue sert alors).</summary>
        public static string? Of(string? item) => item != null && ByItem.TryGetValue(item, out string? name) ? name : null;

        /// <summary>
        /// Le nom du modèle du fichier <paramref name="path"/> (<c>Assets/EdS/Modeles/Resources/Maison/cadre_des_vallons.fbx</c>, casse de
        /// l'extension ignorée), ou null : autre dossier, sous-dossier, modèle qu'aucun meuble ne porte.
        /// </summary>
        public static string? NameOf(string? path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path!.Replace('\\', '/');
            if (!p.StartsWith(AssetFolder + "/", StringComparison.Ordinal)) return null;
            string file = p.Substring(AssetFolder.Length + 1);
            if (file.IndexOf('/') >= 0 || !file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return null;
            string name = file.Substring(0, file.Length - 4);
            return ByItem.ContainsValue(name) ? name : null;
        }
    }
}
