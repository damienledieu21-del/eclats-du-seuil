using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdS.Data.Json;
using EdS.Data.Saves;

namespace EdS.World
{
    /// <summary>Résultat d'une lecture de sauvegarde sur disque.</summary>
    public sealed class SaveReadResult
    {
        /// <summary>Sauvegarde lue ; null s'il n'y en a pas (nouvelle partie) ou si elle est illisible.</summary>
        public WorldSave? Save { get; }

        /// <summary>Le fichier existait mais il est illisible ou invalide (motif dans <see cref="Problem"/>), ainsi que sa copie.</summary>
        public bool Unreadable => Problem != null;

        public string? Problem { get; }

        /// <summary>La sauvegarde vient d'une version plus récente du jeu : rien n'est repris à sa place, rien n'est écrit.</summary>
        public bool FromNewer { get; private set; }

        internal static SaveReadResult Newer(string file) =>
            new SaveReadResult(null, "sauvegarde d'une version plus récente du jeu : " + Path.GetFileName(file), false) { FromNewer = true };

        /// <summary>La sauvegarde vient de la copie de secours (le fichier principal manquait ou était invalide).</summary>
        public bool FromBackup { get; }

        internal SaveReadResult(WorldSave? save, string? problem, bool fromBackup)
        {
            Save = save;
            Problem = problem;
            FromBackup = fromBackup;
        }
    }

    /// <summary>
    /// Sous-lot 12.1 (cadrage Q10, tranche : fichier local) : écriture atomique des sauvegardes. Le texte est d'abord écrit en entier dans un
    /// fichier voisin (<c>.tmp</c>), vidé sur le disque, puis il remplace la sauvegarde, dont la version précédente devient la copie de
    /// secours (<c>.bak</c>). Une coupure pendant l'écriture laisse donc toujours une sauvegarde complète : l'ancienne, ou sa copie.
    /// À la lecture, une sauvegarde absente ou invalide est remplacée par sa copie de secours valide ; à l'écriture, une principale invalide
    /// ne devient jamais la copie de secours.
    /// </summary>
    public static class SaveStore
    {
        public static string TemporaryPath(string path) => path + ".tmp";

        public static string BackupPath(string path) => path + ".bak";

        /// <summary>Suffixe des copies mises de côté par <see cref="SetAside"/>.</summary>
        public const string AsideSuffix = ".ancienne";

        /// <summary>Suffixe de la copie d'une sauvegarde principale abîmée, gardée avant que la copie de secours la remplace.</summary>
        public const string DamagedSuffix = ".abimee";

        /// <summary><paramref name="file"/> suivi de <paramref name="suffix"/>, numéroté à partir de 2 (« .ancienne.2 »).</summary>
        private static string Numbered(string file, string suffix, int number) => number == 1 ? file + suffix : file + suffix + "." + number;

        /// <summary>
        /// Met de côté la sauvegarde de <paramref name="path"/> <b>et sa copie de secours</b> (sans quoi <see cref="Read"/> reprendrait la copie quand le
        /// principal manque) avant une nouvelle partie : chaque fichier est d'abord copié vers « …<see cref="AsideSuffix"/> » (ou « …<c>.2</c> », etc. :
        /// une copie déjà à l'abri n'est jamais écrasée), puis seulement retiré. Si une copie échoue, rien n'est retiré (l'exception remonte). Rend le
        /// nombre de fichiers mis de côté.
        /// </summary>
        public static int SetAside(string path) => SetAsideKeeping(path).Count;

        /// <summary><see cref="SetAside"/>, en rendant où est parti chaque fichier (clé : sa place ; valeur : la copie), pour <see cref="TryRestore"/>.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> SetAsideKeeping(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Chemin de sauvegarde vide.", nameof(path));
            string[] files = { path, BackupPath(path) };
            int number = 1;
            while (File.Exists(Numbered(files[0], AsideSuffix, number)) || File.Exists(Numbered(files[1], AsideSuffix, number))) number++;
            var moved = new List<KeyValuePair<string, string>>();
            foreach (string file in files)
            {
                if (!File.Exists(file)) continue;
                string copy = Numbered(file, AsideSuffix, number);
                File.Copy(file, copy);
                moved.Add(new KeyValuePair<string, string>(file, copy));
            }
            foreach (KeyValuePair<string, string> file in moved) File.Delete(file.Key);
            return moved;
        }

        /// <summary>
        /// Remet à leur place les fichiers de <see cref="SetAsideKeeping"/>. Faux si l'un ne peut pas y revenir (place reprise par un autre fichier,
        /// disque) : il reste alors à l'abri, rien n'est écrasé.
        /// </summary>
        public static bool TryRestore(IReadOnlyList<KeyValuePair<string, string>> moved)
        {
            if (moved is null) throw new ArgumentNullException(nameof(moved));
            bool all = true;
            foreach (KeyValuePair<string, string> file in moved)
            {
                try
                {
                    File.Move(file.Value, file.Key);   // refusé si la place est prise
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    all = false;
                }
            }
            return all;
        }

        /// <summary>
        /// Copie à part la sauvegarde abîmée <paramref name="file"/>, sauf si la même y est déjà ; une copie impossible remonte. Le fichier peut
        /// être démesuré (refusé par le lecteur borné) : il n'est jamais chargé entier en mémoire.
        /// </summary>
        private static void KeepDamaged(string file)
        {
            for (int number = 1; ; number++)
            {
                string copy = Numbered(file, DamagedSuffix, number);
                if (!File.Exists(copy))
                {
                    File.Copy(file, copy);
                    return;
                }
                if (SameContent(file, copy)) return;
            }
        }

        /// <summary>Mêmes octets ? La taille d'abord, puis bloc par bloc.</summary>
        private static bool SameContent(string first, string second)
        {
            using (FileStream a = File.OpenRead(first))
            using (FileStream b = File.OpenRead(second))
            {
                if (a.Length != b.Length) return false;
                var left = new byte[CompareBlock];
                var right = new byte[CompareBlock];
                while (true)
                {
                    int read = Fill(a, left);
                    if (Fill(b, right) != read || !left.AsSpan(0, read).SequenceEqual(right.AsSpan(0, read))) return false;
                    if (read == 0) return true;
                }
            }
        }

        private const int CompareBlock = 64 * 1024;

        /// <summary>Remplit <paramref name="block"/> autant que le flux le permet ; rend le nombre d'octets lus.</summary>
        private static int Fill(Stream stream, byte[] block)
        {
            int total = 0, read;
            while (total < block.Length && (read = stream.Read(block, total, block.Length - total)) > 0) total += read;
            return total;
        }

        /// <summary>Écrit <paramref name="save"/> dans <paramref name="path"/> (texte canonique), de façon atomique.</summary>
        public static void Write(string path, WorldSave save)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Chemin de sauvegarde vide.", nameof(path));
            byte[] bytes = new UTF8Encoding(false).GetBytes(SaveJsonReader.Write(save ?? throw new ArgumentNullException(nameof(save))));
            string temporary = TemporaryPath(path), backup = BackupPath(path);
            string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (!File.Exists(path))
            {
                File.Move(temporary, path);
                return;
            }
            // Revue Codex de la PR #42 (3e tour) : seule une sauvegarde principale valide devient la copie de secours. Une principale abîmée
            // (la lecture a repris la copie) est remplacée sans toucher à la copie, qui reste la dernière sauvegarde sûre.
            bool mainValid = SaveJsonReader.ReadFile(path).IsValid;
            try
            {
                File.Replace(temporary, path, mainValid ? backup : null);
            }
            catch (PlatformNotSupportedException)
            {
                // Plateformes sans remplacement atomique (certains systèmes de fichiers mobiles) : la copie de secours est faite avant que
                // la sauvegarde principale soit retirée ; la lecture la reprend si la suite est interrompue.
                if (mainValid) File.Copy(path, backup, true);
                File.Delete(path);
                File.Move(temporary, path);
            }
        }

        /// <summary>
        /// Lit la sauvegarde de <paramref name="path"/>, ou sa copie de secours si le fichier principal manque ou est invalide. Ni l'un ni
        /// l'autre : nouvelle partie (<see cref="SaveReadResult.Save"/> nul, sans problème). Un fichier d'une version plus récente du jeu n'est jamais
        /// remplacé par une copie plus ancienne (<see cref="SaveReadResult.FromNewer"/>) ; un principal abîmé est copié à part
        /// (<see cref="DamagedSuffix"/>) avant que la copie de secours soit reprise.
        /// </summary>
        public static SaveReadResult Read(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Chemin de sauvegarde vide.", nameof(path));
            string backup = BackupPath(path);
            string? problem = null;
            if (File.Exists(path))
            {
                SaveLoadResult main = SaveJsonReader.ReadFile(path);
                if (main.IsValid) return new SaveReadResult(main.Save, null, false);
                if (SaveJsonReader.IsNewer(path)) return SaveReadResult.Newer(path);
                problem = $"sauvegarde invalide : {main.Report.Errors[0].Path} : {main.Report.Errors[0].Message}";
            }
            if (File.Exists(backup))
            {
                SaveLoadResult copy = SaveJsonReader.ReadFile(backup);
                if (copy.IsValid)
                {
                    if (File.Exists(path)) KeepDamaged(path);
                    return new SaveReadResult(copy.Save, null, true);
                }
                if (SaveJsonReader.IsNewer(backup)) return SaveReadResult.Newer(backup);
                problem ??= $"copie de secours invalide : {copy.Report.Errors[0].Path} : {copy.Report.Errors[0].Message}";
            }
            return new SaveReadResult(null, problem, false);
        }
    }
}
