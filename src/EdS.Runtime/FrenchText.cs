using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.95 (essai joué du 2 décembre 2026, défaut 9 : « Approche-toi encore de Odile ») : petites règles du français pour les textes faits
    /// d'un modèle et d'un nom : élision de « de » devant une voyelle (« d'Odile », « de Maëlle »). Le « h » reste sans élision (beaucoup de
    /// noms propres l'ont aspiré). V2.99 (défaut 11 de l'essai du 3 décembre 2026 : « F : parler à Le capitaine Bérenger ») : contraction avec
    /// l'article d'un nom qui en porte un (« au capitaine Bérenger », « du capitaine Bérenger », « à la meunière », « aux Vaudry »).
    /// </summary>
    public static class FrenchText
    {
        private const string Vowels = "aeiouyàâäéèêëîïôöùûüÿæœAEIOUYÀÂÄÉÈÊËÎÏÔÖÙÛÜŸÆŒ";

        /// <summary>« de » devant <paramref name="name"/>, suivi du nom (« d'Odile », « de Maëlle », « du capitaine Bérenger ») ; vide sans nom.</summary>
        public static string Of(string? name) => With(name, "de ", "d'", "du ", "de la ", "de l'", "des ");

        /// <summary>
        /// V2.99 : « à » devant <paramref name="name"/>, suivi du nom (« à Odile », « au capitaine Bérenger », « à la meunière », « à l'abbé »,
        /// « aux Vaudry ») ; vide sans nom. Une voyelle sans article ne change rien (« à Odile »).
        /// </summary>
        public static string To(string? name) => With(name, "à ", "à ", "au ", "à la ", "à l'", "aux ");

        private static string With(string? name, string plain, string beforeVowel, string masculine, string feminine, string elided, string plural)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string n = name!.TrimStart();
            if (Article(n, "Les ") is string les) return plural + les;
            if (Article(n, "Le ") is string le) return masculine + le;
            if (Article(n, "La ") is string la) return feminine + la;
            if (Article(n, "L'") is string l) return elided + l;
            if (Article(n, "L’") is string typographic) return elided + typographic;
            return Vowels.IndexOf(n[0]) >= 0 ? beforeVowel + n : plain + n;
        }

        /// <summary>
        /// V2.99 (défaut 28 de l'essai du 3 décembre 2026 : « 0 POINT(S) D'ÉCLAT À PLACER ») : le nombre et son nom accordé ; en français, 0 et 1
        /// gardent le singulier (« 0 point d'Éclat », « 1 point d'Éclat », « 2 points d'Éclat »).
        /// </summary>
        public static string Count(long count, string singular, string plural) =>
            count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (count >= -1 && count <= 1 ? singular : plural);

        /// <summary>
        /// V2.99 (défaut 24 de l'essai du 3 décembre 2026 : « pas de monture ici », sans majuscule) : un bout de phrase montré seul devient une
        /// phrase : majuscule au début, point à la fin s'il n'a pas de ponctuation (« Pas de monture ici. ») ; vide sans texte.
        /// </summary>
        public static string Sentence(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text!.Trim();
            t = char.ToUpperInvariant(t[0]) + t.Substring(1);
            char last = t[t.Length - 1];
            return last == '.' || last == '!' || last == '?' || last == '…' || last == ':' || last == ')' || last == '»' ? t : t + ".";
        }

        /// <summary>Le reste du nom après l'article <paramref name="article"/> (majuscule ou minuscule), ou null s'il ne commence pas par lui.</summary>
        private static string? Article(string name, string article)
        {
            if (name.Length <= article.Length) return null;
            if (!name.StartsWith(article, StringComparison.OrdinalIgnoreCase)) return null;
            string rest = name.Substring(article.Length).TrimStart();
            return rest.Length > 0 ? rest : null;
        }
    }
}
