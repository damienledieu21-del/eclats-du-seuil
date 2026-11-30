using System;
using System.IO;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.74 (essai joué du 30 novembre 2026, point 25) : le jeu s'appelait « DefaultCompany / unity » pour Windows (dossier des sauvegardes
    /// <c>AppData/LocalLow/DefaultCompany/unity</c>). Il s'appelle maintenant « Éclats du Seuil / Éclats du Seuil » : les sauvegardes du
    /// dossier d'avant sont copiées dans le nouveau, une seule fois, sans jamais écraser une sauvegarde déjà là et sans rien supprimer.
    /// Règles pures ; l'accès aux fichiers est fait par le jeu Unity.
    /// </summary>
    public static class SaveMigration
    {
        /// <summary>Société et produit réglés à la construction du jeu (<c>PlayerSettings</c>).</summary>
        public const string Company = "Éclats du Seuil", Product = "Éclats du Seuil";

        /// <summary>Société et produit d'avant (valeurs par défaut de Unity).</summary>
        public const string LegacyCompany = "DefaultCompany", LegacyProduct = "unity";

        /// <summary>
        /// Dossier des données de l'ancien nom, à côté du dossier actuel : <paramref name="persistentDataPath"/> est
        /// « …/LocalLow/&lt;société&gt;/&lt;produit&gt; » ; l'ancien est « …/LocalLow/DefaultCompany/unity ». Null si le chemin n'a pas cette forme.
        /// </summary>
        public static string? LegacyFolder(string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath)) return null;
            string trimmed = persistentDataPath.TrimEnd('/', '\\');
            string? company = Path.GetDirectoryName(trimmed);
            string? root = company == null ? null : Path.GetDirectoryName(company);
            if (company == null || root == null) return null;
            string folder = Path.Combine(root, LegacyCompany, LegacyProduct);
            return string.Equals(Path.GetFullPath(folder), Path.GetFullPath(trimmed), StringComparison.OrdinalIgnoreCase) ? null : folder;
        }

        /// <summary>Copier ? Oui seulement si l'ancienne sauvegarde existe et que la nouvelle n'existe pas encore (jamais d'écrasement).</summary>
        public static bool ShouldCopy(bool legacyExists, bool currentExists) => legacyExists && !currentExists;
    }
}
