using System;
using System.Globalization;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.20 (revue Codex de la PR #367) : lignes et pages des listes de l'écran de la forge poussée, en règle pure (sans Unity, testée). Les
    /// pièces, les pierres du sac et les runes du sac se feuillettent page par page (flèches et « 1 / n ») ; les emplacements et les aides
    /// tiennent sur leurs lignes avec le contenu livré (vérifié par les tests : au plus trois emplacements par pièce, quatre aides, V3.21.1).
    /// </summary>
    public static class ForgePages
    {
        /// <summary>Lignes de chaque liste de l'écran.</summary>
        public const int PieceRows = 10, GemRows = 4, RuneRows = 3, SocketRows = 3, AidRows = 4;

        /// <summary>Nombre de pages pour <paramref name="count"/> entrées de <paramref name="rows"/> lignes (au moins une, même vide).</summary>
        public static int Count(int count, int rows)
        {
            if (rows < 1) throw new ArgumentOutOfRangeException(nameof(rows));
            return count <= 0 ? 1 : (count - 1) / rows + 1;
        }

        /// <summary>Premier indice d'une page valide pour ce décalage : ramené au début de sa page, ou à la première page s'il dépasse la liste.</summary>
        public static int Clamp(int offset, int count, int rows)
        {
            if (rows < 1) throw new ArgumentOutOfRangeException(nameof(rows));
            if (offset < 0 || offset >= count) return 0;
            return offset - offset % rows;
        }

        /// <summary>Décalage de la page voisine (<paramref name="step"/> : −1 ou +1), en tournant de la dernière à la première et inversement.</summary>
        public static int Turn(int offset, int count, int rows, int step)
        {
            int pages = Count(count, rows);
            int page = Clamp(offset, count, rows) / rows;
            int next = ((page + step) % pages + pages) % pages;
            return next * rows;
        }

        /// <summary>« 2 / 3 » : la page de ce décalage sur le nombre de pages.</summary>
        public static string Label(int offset, int count, int rows) =>
            (Clamp(offset, count, rows) / rows + 1).ToString(CultureInfo.InvariantCulture) + " / " + Count(count, rows).ToString(CultureInfo.InvariantCulture);

        /// <summary>Indice dans la liste de la ligne <paramref name="row"/> de la page de ce décalage, ou −1 si la ligne est vide.</summary>
        public static int Index(int offset, int count, int rows, int row)
        {
            if (row < 0 || row >= rows) return -1;
            int i = Clamp(offset, count, rows) + row;
            return i < count ? i : -1;
        }
    }
}
