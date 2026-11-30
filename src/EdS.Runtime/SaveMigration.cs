using System;
using System.IO;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.74 (essai joué du 30 novembre 2026, point 25) : le jeu s'appelait « DefaultCompany / unity » pour Windows (dossier des sauvegardes
    /// <c>AppData/LocalLow/DefaultCompany/unity</c>). Il s'appelle maintenant « Éclats du Seuil / Éclats du Seuil » : les sauvegardes du
    /// dossier d'avant sont copiées dans le nouveau, une seule fois, sans jamais écraser une sauvegarde déjà là et sans rien supprimer.
    /// Revue Codex de la PR #288 : la copie elle-même (<see cref="Copy"/>) est ici, testée sur de vrais dossiers ; le jeu Unity lui donne les
    /// chemins et écrit le résultat dans son journal.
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

        /// <summary>Sous-dossier des sauvegardes et marqueur de reprise faite.</summary>
        public const string Folder = "sauvegardes", Marker = "reprise-faite.txt";

        /// <summary>Fichiers repris : la sauvegarde et sa copie de secours, rien d'autre.</summary>
        public static readonly string[] Names = { "vallons.json", "vallons.json.bak" };

        /// <summary>
        /// Copie les sauvegardes de <paramref name="legacyRoot"/>/sauvegardes vers <paramref name="currentRoot"/>/sauvegardes, une seule fois :
        /// rien si le marqueur existe ; chaque fichier de <see cref="Names"/> seulement s'il manque à l'arrivée, copié vers un <c>.tmp</c> puis
        /// renommé (pas de fichier partiel) ; le marqueur n'est écrit qu'une fois tout passé (une reprise interrompue se complète au lancement
        /// suivant). Rien n'est écrasé ni supprimé. Rend les noms copiés. Les erreurs de disque remontent (le jeu les écrit et continue).
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<string> Copy(string legacyRoot, string currentRoot)
        {
            string from = Path.Combine(legacyRoot, Folder), to = Path.Combine(currentRoot, Folder);
            string marker = Path.Combine(to, Marker);
            var copied = new System.Collections.Generic.List<string>();
            if (File.Exists(marker)) return copied;
            Directory.CreateDirectory(to);
            if (Directory.Exists(from))
            {
                foreach (string name in Names)
                {
                    string source = Path.Combine(from, name), target = Path.Combine(to, name), temp = target + ".tmp";
                    if (!ShouldCopy(File.Exists(source), File.Exists(target))) continue;
                    File.Copy(source, temp, true);
                    File.Move(temp, target);
                    copied.Add(name);
                }
            }
            File.WriteAllText(marker, "Reprise des sauvegardes de l'ancien dossier faite.");
            return copied;
        }
    }
}
