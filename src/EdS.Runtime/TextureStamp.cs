using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.62 : empreinte d'une texture faite par la préparation (peau claire, couleur et transparence réunies) : la recette (nom et
    /// version de la façon de faire) et, pour chaque source, son chemin, sa taille et sa date. Gardée à côté de la texture faite, elle dit si
    /// la refaire est inutile : même recette, mêmes sources inchangées. Une source remplacée (taille ou date), une recette changée ou une
    /// empreinte absente : à refaire. Sans horloge ni fichier ici (l'éditeur lit les fichiers).
    /// </summary>
    public static class TextureStamp
    {
        /// <summary>Une source : chemin, taille (octets), date de modification (ticks UTC).</summary>
        public readonly struct Source
        {
            public Source(string path, long length, long ticks)
            {
                Path = path ?? throw new ArgumentNullException(nameof(path));
                Length = length;
                Ticks = ticks;
            }

            public string Path { get; }
            public long Length { get; }
            public long Ticks { get; }
        }

        /// <summary>Empreinte : une ligne par élément, la recette d'abord, puis les sources dans l'ordre donné.</summary>
        public static string Of(string recipe, IEnumerable<Source> sources)
        {
            if (string.IsNullOrEmpty(recipe)) throw new ArgumentException("recette vide", nameof(recipe));
            if (sources is null) throw new ArgumentNullException(nameof(sources));
            var text = new StringBuilder(recipe.Trim());
            foreach (Source s in sources)
                text.Append('\n').Append(s.Path.Replace('\\', '/')).Append('|').Append(s.Length.ToString(CultureInfo.InvariantCulture))
                    .Append('|').Append(s.Ticks.ToString(CultureInfo.InvariantCulture));
            return text.ToString();
        }

        /// <summary>La texture faite d'après <paramref name="expected"/> est-elle à jour, vu l'empreinte gardée <paramref name="kept"/> (null : aucune) ?</summary>
        public static bool UpToDate(string? kept, string expected) =>
            kept != null && expected != null && Normalize(kept) == Normalize(expected);

        private static string Normalize(string text) =>
            string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
    }
}
