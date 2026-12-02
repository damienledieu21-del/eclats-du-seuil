using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.95 (essai joué du 2 décembre 2026, défaut 9 : « Approche-toi encore de Odile ») : petites règles du français pour les textes faits
    /// d'un modèle et d'un nom : élision de « de » devant une voyelle (« d'Odile », « de Maëlle »). Le « h » reste sans élision (beaucoup de
    /// noms propres l'ont aspiré).
    /// </summary>
    public static class FrenchText
    {
        private const string Vowels = "aeiouyàâäéèêëîïôöùûüÿæœAEIOUYÀÂÄÉÈÊËÎÏÔÖÙÛÜŸÆŒ";

        /// <summary>« de » ou « d' » devant <paramref name="name"/>, suivi du nom (« d'Odile », « de Maëlle ») ; vide sans nom.</summary>
        public static string Of(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string n = name!.TrimStart();
            return Vowels.IndexOf(n[0]) >= 0 ? "d'" + n : "de " + n;
        }
    }
}
