using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.03, chargement par zone (accord de Damien du 4 décembre 2026 ; rapport du catalogue du même jour : 4,9 Go, dont la 5e vague 2,0 Go,
    /// les bâtiments 0,37 Go, les intérieurs 0,31 Go, le lot C 0,26 Go, le décor de l'atelier 0,21 Go, les icônes 0,16 Go, les fêtes 0,11 Go) :
    /// « étagères » du catalogue de style. Dans le jeu construit, les modèles de ces familles ne sont plus référencés par le catalogue (lu en
    /// entier au lancement) : chacun est rangé à part dans les ressources (<see cref="Path"/>) et lu au premier usage. Sans Unity.
    /// </summary>
    public static class StyleShelves
    {
        /// <summary>Dossier des étagères dans les ressources du jeu construit.</summary>
        public const string Folder = "EdsEtageres";

        /// <summary>
        /// Familles rangées sur des étagères (noms des champs du catalogue). Les autres (arbres, humains, personnages, sols, sons) servent dès la
        /// première zone et restent lues avec le catalogue.
        /// </summary>
        public static readonly IReadOnlyList<string> Families = new[]
        {
            "Wave5", "Buildings", "Furniture", "LotC", "OwnDecor", "ItemIcons", "Feasts", "Caravans", "Corruption",
        };

        /// <summary>Le champ <paramref name="family"/> du catalogue est-il rangé sur des étagères ?</summary>
        public static bool IsShelved(string family)
        {
            foreach (string f in Families)
                if (string.Equals(f, family, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Chemin (ressources) de l'étagère de l'élément <paramref name="index"/> de <paramref name="family"/> (« EdsEtageres/Wave5/12 »).</summary>
        public static string Path(string family, int index)
        {
            if (!IsShelved(family)) throw new ArgumentException("Famille sans étagères : " + family, nameof(family));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            return Folder + "/" + family + "/" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
