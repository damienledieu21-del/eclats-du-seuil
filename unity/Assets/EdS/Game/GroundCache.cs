using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V2.90 (essai du 1er décembre 2026 : chaque entrée dans les Vallons recalculait le sol, 38 à 50 s sur le PC de Damien) : les grilles
    /// (hauteurs, mélange des textures) des deux derniers sols calculés, par clé (signature de la carte, aire, résolutions). Environ 24 Mo par
    /// sol sur PC. Une clé nulle n'est jamais gardée.
    /// V3.02 (2/n) : dans le jeu construit, les grilles sont aussi gardées sur le disque (<see cref="GroundFile"/>, dossier « cache » des
    /// données du jeu, écrit sur un fil de calcul), d'un lancement à l'autre ; la clé porte le numéro du jeu construit
    /// (<c>Application.buildGUID</c>) : un nouveau jeu construit recalcule. Pas dans l'éditeur (le code du sol y change sans nouveau numéro).
    /// </summary>
    public static class GroundCache
    {
        private const int Kept = 3;   // V3.05 (3e partie) : 2 avant ; plus le sol préparé en approchant d'une porte
        private static readonly string[] Keys = new string[Kept];
        private static readonly float[][,] Heights = new float[Kept][,];
        private static readonly float[][,,] Maps = new float[Kept][,,];
        private static int _next;

        public static bool TryGet(string key, out float[,] heights, out float[,,] maps)
        {
            for (int i = 0; key != null && i < Kept; i++)
                if (Keys[i] == key)
                {
                    heights = Heights[i];
                    maps = Maps[i];
                    return true;
                }
            heights = null;
            maps = null;
            return key != null && TryDisk(key, out heights, out maps);
        }

        /// <summary>V3.02 (2/n) : dossier des sols gardés sur le disque, ou null (éditeur, jeu construit sans numéro).</summary>
        private static string Folder
        {
            get
            {
                if (Application.isEditor || string.IsNullOrEmpty(Application.buildGUID)) return null;
                return Path.Combine(Application.persistentDataPath, "cache");
            }
        }

        private static string DiskKey(string key) => Application.buildGUID + "|" + key;

        private static bool TryDisk(string key, out float[,] heights, out float[,,] maps)
        {
            heights = null;
            maps = null;
            string folder = Folder;
            if (folder == null) return false;
            string disk = DiskKey(key), path = Path.Combine(folder, GroundFile.FileName(disk));
            try
            {
                if (!File.Exists(path) || !GroundFile.TryRead(File.ReadAllBytes(path), disk, out heights, out maps)) return false;
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);   // le plus récent reste gardé
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
            Keep(key, heights, maps, false);
            return true;
        }

        /// <summary>Écrit le sol sur le disque sur un fil de calcul (les grilles ne changent plus) ; garde les plus récents.</summary>
        private static void SaveToDisk(string key, float[,] heights, float[,,] maps)
        {
            string folder = Folder;
            if (folder == null) return;
            string disk = DiskKey(key);
            WriteFile(folder, GroundFile.FileName(disk), "sol-", stream => GroundFile.Write(stream, disk, heights, maps), "Sol");
        }

        /// <summary>V3.03 (8/n) : dossier des fichiers gardés d'un lancement à l'autre (sol, herbe), ou null (éditeur).</summary>
        public static string DiskFolder => Folder;

        /// <summary>V3.03 (8/n) : clé sur le disque (avec le numéro du jeu construit).</summary>
        public static string DiskKeyOf(string key) => DiskKey(key);

        /// <summary>
        /// V3.03 (8/n) : écrit un fichier gardé sur un fil de calcul (fichier provisoire, puis remplacement), garde les
        /// <see cref="GroundFile.KeptFiles"/> plus récents de même préfixe et efface les écritures interrompues de plus d'une heure.
        /// </summary>
        public static void WriteFile(string folder, string fileName, string prefix, Action<Stream> write, string what)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    string path = Path.Combine(folder, fileName), temp = path + ".tmp";
                    using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                        write(file);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(temp, path);
                    foreach (FileInfo old in new DirectoryInfo(folder).GetFiles(prefix + "*.bin").OrderByDescending(f => f.LastWriteTimeUtc)
                        .Skip(GroundFile.KeptFiles))
                        old.Delete();
                    // Relecture indépendante : une écriture interrompue (jeu fermé) laisse un « .tmp » ; ceux de plus d'une heure sont effacés.
                    foreach (FileInfo left in new DirectoryInfo(folder).GetFiles(prefix + "*.tmp"))
                        if (left.FullName != temp && (DateTime.UtcNow - left.LastWriteTimeUtc).TotalHours > 1) left.Delete();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                {
                    Debug.LogWarning(what + " non gardé sur le disque : " + e.Message);
                }
            });
        }

        /// <summary>Relecture indépendante de la PR #304 : oublie les sols gardés (fin de l'aventure, changement de qualité).</summary>
        public static void Clear()
        {
            Pending.Clear();   // V3.05 (3e partie)
            Generation++;   // relecture indépendante de la PR #325 : un sol préparé avant n'est plus gardé
            for (int i = 0; i < Kept; i++)
            {
                Keys[i] = null;
                Heights[i] = null;
                Maps[i] = null;
            }
            StyleGrass.ClearCache();
        }

        public static void Keep(string key, float[,] heights, float[,,] maps) => Keep(key, heights, maps, true);

        /// <summary>V3.05 (3e partie) : le sol de clé <paramref name="key"/> est-il gardé en mémoire ?</summary>
        public static bool InMemory(string key)
        {
            for (int i = 0; key != null && i < Kept; i++)
                if (Keys[i] == key) return true;
            return false;
        }

        /// <summary>
        /// V3.05 (3e partie) : lecture du sol de clé <paramref name="key"/> gardé sur le disque, à faire sur un fil de calcul (le dossier et
        /// le numéro du jeu construit sont pris ici, sur le fil du jeu) ; elle rend null sans fichier valable. Null : pas de disque (éditeur).
        /// </summary>
        public static Func<(float[,] Heights, float[,,] Maps)?> DiskReader(string key)
        {
            string folder = Folder;
            if (folder == null || key == null) return null;
            string disk = DiskKey(key), path = Path.Combine(folder, GroundFile.FileName(disk));
            return () =>
            {
                try
                {
                    if (!File.Exists(path) || !GroundFile.TryRead(File.ReadAllBytes(path), disk, out float[,] heights, out float[,,] maps)) return null;
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);   // le plus récent reste gardé
                    return (heights, maps);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    return null;
                }
            };
        }

        /// <summary>
        /// V3.05 (3e partie) (relecture indépendante de la PR #324) : sols en préparation d'avance (fil du jeu seulement) : le décor qui
        /// demande la même clé avant la fin reprend ce calcul au lieu d'en lancer un second.
        /// </summary>
        private static readonly Dictionary<string, System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)>> Pending =
            new Dictionary<string, System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)>>(StringComparer.Ordinal);

        /// <summary>V3.05 (3e partie) : compte les oublis (<see cref="Clear"/>) : un sol préparé avant n'est plus gardé.</summary>
        public static int Generation { get; private set; }

        /// <summary>V3.05 (3e partie) : note un sol en préparation (oublié à sa fin, <see cref="EndPending"/>).</summary>
        public static void AddPending(string key, System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)> task)
        {
            if (key != null && task != null) Pending[key] = task;
        }

        /// <summary>V3.05 (3e partie) : le sol de clé <paramref name="key"/> en préparation, ou null.</summary>
        public static System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)> PendingOf(string key) =>
            key != null && Pending.TryGetValue(key, out var task) ? task : null;

        /// <summary>V3.05 (3e partie) : oublie le sol en préparation <paramref name="task"/> (s'il est encore celui de sa clé).</summary>
        public static void EndPending(string key, System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)> task)
        {
            if (key != null && Pending.TryGetValue(key, out var kept) && kept == task) Pending.Remove(key);
        }

        /// <summary>V3.05 (3e partie) : garde en mémoire un sol relu du disque (sans le réécrire).</summary>
        public static void KeepRead(string key, float[,] heights, float[,,] maps) => Keep(key, heights, maps, false);

        private static void Keep(string key, float[,] heights, float[,,] maps, bool disk)
        {
            if (key == null || heights == null || maps == null) return;
            // Relecture indépendante de la PR #324 : un sol déjà gardé (préparé d'avance puis repris par le décor) ne prend pas une seconde place.
            for (int i = 0; i < Kept; i++)
                if (Keys[i] == key)
                {
                    Heights[i] = heights;
                    Maps[i] = maps;
                    return;
                }
            if (disk) SaveToDisk(key, heights, maps);
            Keys[_next] = key;
            Heights[_next] = heights;
            Maps[_next] = maps;
            _next = (_next + 1) % Kept;
        }
    }
}
