using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>V3.03 (8/n) : un paquet d'herbe tel qu'il est gardé sur le disque (sans Unity).</summary>
    public sealed class GrassCellData
    {
        /// <summary>Centre de la case (x, y, z).</summary>
        public float[] Center = new float[3];

        /// <summary>Boîte de la case : centre (x, y, z) puis taille (x, y, z).</summary>
        public float[] Bounds = new float[6];

        /// <summary>Touffes fleuries ?</summary>
        public bool Flowers;

        /// <summary>Matrices des touffes, 16 nombres chacune (ordre de Unity, colonne par colonne).</summary>
        public float[] Items = new float[0];
    }

    /// <summary>
    /// V3.03 (8/n), chargement par zone (relevé du 4 décembre 2026, durées d'image corrigées : 1,9 s pour l'herbe à chaque lancement) : fichier
    /// de l'herbe d'une zone, gardé sur le disque comme le sol (<see cref="GroundFile"/>). La clé est relue ; un fichier d'une autre clé, abîmé,
    /// tronqué, aux dimensions hors bornes ou aux nombres non finis est refusé (l'herbe est alors recalculée).
    /// </summary>
    public static class GrassFile
    {
        public const int FormatVersion = 1;

        /// <summary>Bornes acceptées à la lecture : cases, touffes par case.</summary>
        public const int MaxCells = 200_000, MaxItemsPerCell = 4096;

        private const string Magic = "EDS-HERBE";

        /// <summary>Nom du fichier d'une clé (« herbe-….bin »).</summary>
        public static string FileName(string key) => "herbe-" + GroundFile.FileName(key).Substring("sol-".Length);

        /// <summary>Écrit les paquets <paramref name="cells"/> dans <paramref name="output"/> ; rien si les arguments sont refusés.</summary>
        public static void Write(Stream output, string key, IReadOnlyList<GrassCellData> cells)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Clé d'herbe vide.", nameof(key));
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (cells.Count > MaxCells) throw new ArgumentException("Trop de cases d'herbe.", nameof(cells));
            foreach (GrassCellData cell in cells)
            {
                if (cell == null || cell.Center == null || cell.Center.Length != 3 || cell.Bounds == null || cell.Bounds.Length != 6 || cell.Items == null
                    || cell.Items.Length % 16 != 0 || cell.Items.Length / 16 > MaxItemsPerCell)
                    throw new ArgumentException("Case d'herbe mal formée.", nameof(cells));
            }
            using var w = new BinaryWriter(output, Encoding.UTF8, true);
            w.Write(Magic);
            w.Write(FormatVersion);
            w.Write(key);
            w.Write(cells.Count);
            foreach (GrassCellData cell in cells)
            {
                foreach (float v in cell.Center) w.Write(v);
                foreach (float v in cell.Bounds) w.Write(v);
                w.Write(cell.Flowers);
                w.Write(cell.Items.Length / 16);
                foreach (float v in cell.Items) w.Write(v);
            }
        }

        /// <summary>Écrit dans un tableau d'octets.</summary>
        public static byte[] Write(string key, IReadOnlyList<GrassCellData> cells)
        {
            using var stream = new MemoryStream();
            Write(stream, key, cells);
            return stream.ToArray();
        }

        /// <summary>Relit un fichier d'herbe de la clé <paramref name="key"/> ; false (et rien) s'il n'est pas exactement celui attendu.</summary>
        public static bool TryRead(byte[]? data, string key, [NotNullWhen(true)] out List<GrassCellData>? cells)
        {
            cells = null;
            if (data == null || string.IsNullOrEmpty(key)) return false;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
                if (r.ReadString() != Magic || r.ReadInt32() != FormatVersion || r.ReadString() != key) return false;
                int count = r.ReadInt32();
                if (count < 0 || count > MaxCells) return false;
                var list = new List<GrassCellData>(Math.Min(count, 4096));
                for (int c = 0; c < count; c++)
                {
                    var cell = new GrassCellData();
                    for (int i = 0; i < 3; i++) cell.Center[i] = Finite(r.ReadSingle());
                    for (int i = 0; i < 6; i++) cell.Bounds[i] = Finite(r.ReadSingle());
                    cell.Flowers = r.ReadBoolean();
                    int items = r.ReadInt32();
                    if (items < 0 || items > MaxItemsPerCell) return false;
                    if (r.BaseStream.Length - r.BaseStream.Position < (long)items * 16 * sizeof(float)) return false;
                    cell.Items = new float[items * 16];
                    for (int i = 0; i < cell.Items.Length; i++) cell.Items[i] = Finite(r.ReadSingle());
                    list.Add(cell);
                }
                if (r.BaseStream.Position != r.BaseStream.Length) return false;
                cells = list;
                return true;
            }
            catch (Exception e) when (e is EndOfStreamException || e is IOException || e is FormatException || e is OverflowException
                || e is ArgumentException || e is NotFiniteException)
            {
                return false;
            }
        }

        private static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? throw new NotFiniteException() : v;

        private sealed class NotFiniteException : Exception { }
    }
}
