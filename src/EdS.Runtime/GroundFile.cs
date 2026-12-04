using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.02 (2/n), chargement à la demande (relevé du jeu construit du 4 décembre 2026 : 4,8 s d'une image figée pour le sol et le relief à
    /// chaque lancement) : fichier d'un sol déjà calculé (hauteurs et mélange des textures), gardé sur le disque d'un lancement à l'autre. Sans
    /// Unity. La clé (signature de la carte, aire, résolutions, et le numéro du jeu construit) est écrite dans le fichier et relue : un fichier
    /// d'une autre clé, abîmé, tronqué ou aux dimensions hors bornes est refusé (le sol est alors recalculé, comme avant).
    /// </summary>
    public static class GroundFile
    {
        /// <summary>Version du format (à changer avec le format).</summary>
        public const int FormatVersion = 1;

        /// <summary>Bornes des grilles acceptées à la lecture (côté, couches).</summary>
        public const int MaxSide = 4097, MaxLayers = 8;

        /// <summary>Fichiers de sol gardés au plus dans le dossier (les plus anciens sont effacés).</summary>
        public const int KeptFiles = 4;

        private const string Magic = "EDS-SOL";

        /// <summary>Nom du fichier d'une clé (« sol-0123456789abcdef.bin », empreinte FNV-1a 64 bits du texte de la clé).</summary>
        public static string FileName(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Clé de sol vide.", nameof(key));
            ulong hash = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(key))
            {
                hash ^= b;
                unchecked { hash *= 1099511628211UL; }
            }
            return "sol-" + hash.ToString("x16") + ".bin";
        }

        /// <summary>Fichier d'un sol : en-tête, clé, dimensions, puis les nombres (petit-boutiste, comme sur PC et téléphone).</summary>
        public static byte[] Write(string key, float[,] heights, float[,,] maps)
        {
            using var stream = new MemoryStream();
            Write(stream, key, heights, maps);
            return stream.ToArray();
        }

        /// <summary>
        /// Écrit le fichier d'un sol dans <paramref name="output"/> (relecture indépendante de la V3.02 : directement dans le fichier, sans copie
        /// entière en mémoire). Rien n'est écrit si les arguments sont refusés.
        /// </summary>
        public static void Write(Stream output, string key, float[,] heights, float[,,] maps)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Clé de sol vide.", nameof(key));
            if (heights == null) throw new ArgumentNullException(nameof(heights));
            if (maps == null) throw new ArgumentNullException(nameof(maps));
            int hRows = heights.GetLength(0), hCols = heights.GetLength(1);
            int mRows = maps.GetLength(0), mCols = maps.GetLength(1), layers = maps.GetLength(2);
            if (!Bounded(hRows, hCols, mRows, mCols, layers)) throw new ArgumentException("Grilles de sol hors bornes.");
            using (var w = new BinaryWriter(output, Encoding.UTF8, true))
            {
                w.Write(Magic);
                w.Write(FormatVersion);
                w.Write(key);
                w.Write(hRows);
                w.Write(hCols);
                w.Write(mRows);
                w.Write(mCols);
                w.Write(layers);
                foreach (float v in heights) w.Write(v);
                foreach (float v in maps) w.Write(v);
            }
        }

        /// <summary>Relit un fichier de sol de la clé <paramref name="key"/> ; false (et rien) s'il n'est pas exactement celui attendu.</summary>
        public static bool TryRead(byte[]? data, string key, [NotNullWhen(true)] out float[,]? heights, [NotNullWhen(true)] out float[,,]? maps)
        {
            heights = null;
            maps = null;
            if (data == null || string.IsNullOrEmpty(key)) return false;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
                if (r.ReadString() != Magic || r.ReadInt32() != FormatVersion || r.ReadString() != key) return false;
                int hRows = r.ReadInt32(), hCols = r.ReadInt32(), mRows = r.ReadInt32(), mCols = r.ReadInt32(), layers = r.ReadInt32();
                if (!Bounded(hRows, hCols, mRows, mCols, layers)) return false;
                long count = checked((long)hRows * hCols + (long)mRows * mCols * layers);
                if (r.BaseStream.Length - r.BaseStream.Position != checked(count * sizeof(float))) return false;
                var h = new float[hRows, hCols];
                for (int i = 0; i < hRows; i++)
                    for (int j = 0; j < hCols; j++)
                        h[i, j] = Finite(r.ReadSingle());
                var m = new float[mRows, mCols, layers];
                for (int i = 0; i < mRows; i++)
                    for (int j = 0; j < mCols; j++)
                        for (int k = 0; k < layers; k++)
                            m[i, j, k] = Finite(r.ReadSingle());
                heights = h;
                maps = m;
                return true;
            }
            catch (Exception e) when (e is EndOfStreamException || e is IOException || e is FormatException || e is OverflowException
                || e is ArgumentException || e is NotFiniteException)
            {
                return false;
            }
        }

        private static bool Bounded(int hRows, int hCols, int mRows, int mCols, int layers) =>
            hRows >= 2 && hCols >= 2 && mRows >= 1 && mCols >= 1 && layers >= 1
            && hRows <= MaxSide && hCols <= MaxSide && mRows <= MaxSide && mCols <= MaxSide && layers <= MaxLayers;

        private static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? throw new NotFiniteException() : v;

        private sealed class NotFiniteException : Exception { }
    }
}
