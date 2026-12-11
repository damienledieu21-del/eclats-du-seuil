using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.14.5 (essai complet du 10 décembre 2026, défaut 16 : « mini-carte noire ») : l'image peinte d'une aire entière se calcule en plusieurs
    /// minutes sur le PC de l'essai (« Carte peinte prête : 1024 x 1024 (à 260 s) ») ; pendant ce temps, la petite carte est noire. Elle est
    /// désormais gardée sur le disque (dossier de cache du jeu) : au lancement suivant, ou quand elle a été oubliée (une autre aire entière l'a
    /// remplacée, <see cref="MapImages.MaxWholes"/>), elle est relue en une fraction de seconde au lieu d'être repeinte. Affichage seulement.
    /// <list type="bullet">
    /// <item>clé : empreinte SHA-256 de la signature de la carte (<see cref="AdventureMap.Signature"/> : aire, obstacles, routes, portes…) et
    /// de son relief (<see cref="AdventureMap.ReliefSignature"/> : lieux, passages), de la taille de l'image et de la construction du jeu :
    /// une porte ouverte, une autre taille ou un nouveau jeu donnent une autre image ;</item>
    /// <item>fichier : les pixels RVBA compressés (gzip), écrits dans un fichier temporaire puis renommés (jamais un fichier à moitié écrit) ;</item>
    /// <item>un fichier illisible, tronqué ou de mauvaise taille est ignoré (l'image est repeinte) ;</item>
    /// <item>au plus <see cref="MaxFiles"/> fichiers : les plus anciens partent.</item>
    /// </list>
    /// </summary>
    public static class MapImageCache
    {
        /// <summary>Fichiers gardés au plus (les plus anciens partent).</summary>
        public const int MaxFiles = 12;

        /// <summary>Extension des fichiers du cache.</summary>
        public const string Extension = ".carte";

        /// <summary>Clé de l'image de <paramref name="map"/> de <paramref name="width"/> × <paramref name="height"/> pixels pour la version <paramref name="version"/>.</summary>
        public static string Key(AdventureMap map, int width, int height, string version)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            using SHA256 sha = SHA256.Create();
            // La signature (obstacles, routes, places dégagées, portes) et l'empreinte du relief (lieux, passages, places du relief) : tout
            // ce qui décide de l'image peinte.
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes((version ?? "") + "\n" + width + "x" + height + "\n" + map.Signature + "\n" + map.ReliefSignature));
            var text = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) text.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return text.ToString();
        }

        /// <summary>Relit l'image <paramref name="key"/> de <paramref name="length"/> octets dans <paramref name="directory"/> ; faux si elle manque ou ne convient pas.</summary>
        public static bool TryLoad(string directory, string key, int length, out byte[] pixels)
        {
            pixels = Array.Empty<byte>();
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(key) || length <= 0) return false;
            string path = Path.Combine(directory, key + Extension);
            try
            {
                if (!File.Exists(path)) return false;
                using FileStream file = File.OpenRead(path);
                using var zip = new GZipStream(file, CompressionMode.Decompress);
                var buffer = new byte[length];
                int read = 0;
                while (read < length)
                {
                    int n = zip.Read(buffer, read, length - read);
                    if (n <= 0) return false;   // tronquée
                    read += n;
                }
                if (zip.ReadByte() != -1) return false;   // trop longue : une autre image
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);   // servie : elle reste parmi les plus récentes
                pixels = buffer;
                return true;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Garde l'image <paramref name="key"/> dans <paramref name="directory"/> ; une erreur du disque est ignorée (l'image sera repeinte).</summary>
        public static void Save(string directory, string key, byte[] pixels)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(key) || pixels is null || pixels.Length == 0) return;
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, key + Extension), temp = path + ".tmp";
                using (FileStream file = File.Create(temp))
                using (var zip = new GZipStream(file, CompressionLevel.Fastest))
                    zip.Write(pixels, 0, pixels.Length);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                Trim(directory);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Disque plein, droits : rien de grave, la carte se repeindra.
            }
        }

        /// <summary>Ne garde que les <see cref="MaxFiles"/> fichiers les plus récents du cache (et retire les fichiers temporaires restés).</summary>
        public static void Trim(string directory)
        {
            if (!Directory.Exists(directory)) return;
            foreach (string temp in Directory.GetFiles(directory, "*" + Extension + ".tmp"))
                if (File.GetLastWriteTimeUtc(temp) < DateTime.UtcNow.AddMinutes(-10)) File.Delete(temp);
            var files = new DirectoryInfo(directory).GetFiles("*" + Extension).OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal).ToList();
            foreach (FileInfo old in files.Skip(MaxFiles)) old.Delete();
        }
    }
}
