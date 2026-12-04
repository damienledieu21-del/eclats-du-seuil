using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.02 (1/n), chargement à la demande (accord de Damien du 4 décembre 2026 ; relevé du jeu construit du même jour : une image figée de
    /// 16,7 s à la fin de la lecture du catalogue, qui référence 4,5 Go dont 4,1 Go de textures) : règle partagée, sans Unity, du chargement
    /// progressif des mipmaps (« mipmap streaming »). Une texture des modèles n'est plus lue en entier au lancement : Unity n'en lit d'abord que
    /// les petits niveaux (<see cref="StartupReduction"/> crans de moins), puis les grands niveaux d'après la distance des objets à la caméra,
    /// dans un budget de mémoire (<see cref="BudgetMb"/>). Affichage seulement.
    /// </summary>
    public static class TextureStreaming
    {
        /// <summary>
        /// Crans de mipmaps lus au plus bas au lancement (3 : une texture de 4 096 px est d'abord lue en 512 px, 64 fois moins de données).
        /// Unity monte ensuite les niveaux utiles dans le budget.
        /// </summary>
        public const int StartupReduction = 3;

        /// <summary>Budget (Mo) d'un téléphone (sa mémoire vidéo est partagée et mal rapportée).</summary>
        public const int PhoneBudgetMb = 384;

        /// <summary>Bornes du budget (Mo) d'un ordinateur.</summary>
        public const int MinBudgetMb = 256, MaxBudgetMb = 2048;

        /// <summary>
        /// Budget de mémoire des textures (Mo), textures non progressives comprises : sur un ordinateur, 3/8 de la mémoire vidéo rapportée, borné
        /// (GTX 470 à 1 224 Mo : 459 Mo ; le reste va aux maillages et aux images de rendu) ; 384 Mo sur un téléphone.
        /// </summary>
        public static int BudgetMb(int vramMb, bool phone)
        {
            if (phone) return PhoneBudgetMb;
            long share = Math.Max(0L, (long)vramMb) * 3L / 8L;
            return (int)Math.Min(MaxBudgetMb, Math.Max(MinBudgetMb, share));
        }

        /// <summary>
        /// Dossiers dont les textures restent lues en entier : interface, icônes, écrans (dessinées sans objet dans la scène, Unity ne saurait
        /// pas quel niveau lire et les laisserait floues).
        /// </summary>
        public static readonly string[] KeptFolders =
        {
            "Assets/EdS/Resources/EdsInterface/", "Assets/Resources/EdsInterface/", "Assets/Fantasy RPG Icons Pack/", "Assets/Fantasy Wooden GUI  Free/",
            "Assets/TextMesh Pro/",
        };

        /// <summary>
        /// V3.02 (revue Codex de la PR #319) : empreinte de l'état des fichiers (chemin, date du fichier et de son « .meta ») : l'éditeur ne
        /// refait la longue recherche des dépendances que si elle change (un matériau qui prend une autre texture change sa date). L'ordre des
        /// fichiers ne compte pas. FNV-1a 64 bits, en hexadécimal.
        /// </summary>
        public static string Stamp(System.Collections.Generic.IEnumerable<(string Path, long Written, long MetaWritten)> files)
        {
            if (files == null) throw new ArgumentNullException(nameof(files));
            var lines = new System.Collections.Generic.List<string>();
            foreach ((string path, long written, long meta) in files)
                lines.Add((path ?? "").Replace('\\', '/') + "|" + written + "|" + meta);
            lines.Sort(StringComparer.Ordinal);
            ulong hash = 14695981039346656037UL;
            foreach (string line in lines)
            {
                foreach (byte b in System.Text.Encoding.UTF8.GetBytes(line + "\n"))
                {
                    hash ^= b;
                    unchecked { hash *= 1099511628211UL; }
                }
            }
            return lines.Count + ":" + hash.ToString("x16");
        }

        /// <summary>Genre d'importation d'une texture, vu de la règle (le reste de Unity : <see cref="Other"/>).</summary>
        public enum Kind
        {
            /// <summary>Texture ordinaire (couleur, masque).</summary>
            Default = 0,

            /// <summary>Relief.</summary>
            Normal = 1,

            /// <summary>Lutin, curseur, lumière, carte de reflets, interface…</summary>
            Other = 2,
        }

        /// <summary>
        /// La texture <paramref name="path"/> se charge-t-elle progressivement ? Oui seulement pour une texture des modèles et de leurs matériaux
        /// (<paramref name="usedByModels"/> : dans les dépendances du catalogue ou d'un modèle des ressources), qui a des mipmaps, n'est pas lue
        /// par le code (<paramref name="readable"/>), est ordinaire ou de relief, n'est pas référencée directement par le catalogue
        /// (<paramref name="direct"/> : sols, feuillages, imposteurs, icônes, peaux de l'interface, posées par le code) et n'est pas d'un dossier
        /// gardé (<see cref="KeptFolders"/>).
        /// </summary>
        public static bool Streams(string path, Kind kind, bool usedByModels, bool direct, bool mipmaps, bool readable)
        {
            if (!usedByModels || direct || !mipmaps || readable || kind == Kind.Other) return false;
            string p = (path ?? "").Replace('\\', '/');
            if (p.Length == 0) return false;
            foreach (string folder in KeptFolders)
                if (p.StartsWith(folder, StringComparison.Ordinal)) return false;
            return true;
        }
    }
}
