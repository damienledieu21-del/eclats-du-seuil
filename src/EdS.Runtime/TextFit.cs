using System;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.66 (essai automatique du 29 novembre 2026 : libellés de l'aide écrits les uns sur les autres, état du monde coupé au bord
    /// de l'écran) : taille et retour à la ligne d'un texte d'une ligne pour qu'il tienne dans une largeur donnée, sans Unity.
    /// Estimation : un caractère fait en moyenne la moitié de la taille de la police.
    /// </summary>
    public static class TextFit
    {
        /// <summary>Plus petite taille lisible.</summary>
        public const float Smallest = 10f;

        /// <summary>
        /// Taille de police et retour à la ligne pour <paramref name="text"/> dans <paramref name="width"/> : sur une ligne à
        /// <paramref name="size"/> s'il tient, sinon plus petit tant qu'il reste au moins <paramref name="minSingle"/> ; au-delà, deux
        /// lignes à <paramref name="wrapSize"/> au plus (jamais sous <see cref="Smallest"/>).
        /// </summary>
        public static (float Size, bool Wrap) Fit(string? text, float width, float size, float minSingle, float wrapSize)
        {
            if (width <= 0f) throw new ArgumentOutOfRangeException(nameof(width), width, "largeur nulle ou négative");
            int length = string.IsNullOrEmpty(text) ? 0 : text!.Length;
            if (length == 0) return (size, false);
            float single = 2f * width / length;
            if (single >= minSingle) return (Math.Min(size, single), false);
            return (Math.Max(Smallest, Math.Min(wrapSize, 4f * width / length)), true);
        }

        /// <summary>
        /// Revue Codex de la PR #279 (3e passage) : taille pour tenir sur <b>une seule</b> ligne, sans jamais passer sous
        /// <see cref="Smallest"/> ; au-delà, <see cref="Clip"/> coupe le reste.
        /// </summary>
        public static float OneLine(string? text, float width, float size)
        {
            if (width <= 0f) throw new ArgumentOutOfRangeException(nameof(width), width, "largeur nulle ou négative");
            int length = string.IsNullOrEmpty(text) ? 0 : text!.Length;
            if (length == 0) return size;
            return Math.Max(Smallest, Math.Min(size, 2f * width / length));
        }

        /// <summary>
        /// Revue Codex de la PR #279 : <paramref name="text"/> raccourci avec « … » pour tenir dans <paramref name="lines"/> lignes de
        /// <paramref name="width"/> à la taille <paramref name="size"/> (même estimation que <see cref="Fit"/>) ; inchangé s'il tient.
        /// </summary>
        public static string Clip(string? text, float width, float size, int lines)
        {
            if (width <= 0f || size <= 0f || lines <= 0) throw new ArgumentOutOfRangeException(nameof(width), "largeur, taille et lignes positives");
            if (string.IsNullOrEmpty(text)) return text ?? "";
            int capacity = (int)Math.Floor(lines * width / (0.5f * size));
            if (text!.Length <= capacity) return text;
            return capacity <= 1 ? "…" : text.Substring(0, capacity - 1).TrimEnd() + "…";
        }
    }
}
