using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.07 (aperçu du jeu construit du 8 décembre 2026 : le texte de l'étape de la porte, sur cinq lignes, passait sous le titre de la
    /// quête suivante du journal) : hauteur du texte d'une étape de quête dans le journal, pour que chaque quête prenne la place de son texte.
    /// Estimation sans moteur de texte : un caractère du texte courant vaut <see cref="CharWidth"/> fois la taille de police.
    /// </summary>
    public static class JournalLayout
    {
        /// <summary>Taille de police (unités de l'interface de référence) du texte d'une étape.</summary>
        public const double StepFont = 18;

        /// <summary>Largeur (unités de référence) du texte d'une étape.</summary>
        public const double StepWidth = 640;

        /// <summary>Hauteur d'une ligne du texte d'une étape.</summary>
        public const double LineHeight = 22;

        /// <summary>Hauteur du texte d'une étape jusque-là (deux lignes) : jamais moins.</summary>
        public const double MinStepHeight = 48;

        /// <summary>Largeur moyenne d'un caractère du texte courant, en fois la taille de police (un peu large : mieux un blanc qu'un chevauchement).</summary>
        public const double CharWidth = 0.52;

        /// <summary>Nombre de lignes estimé d'un texte coupé à la largeur <paramref name="width"/> (au moins 1 ; chaque saut de ligne compte).</summary>
        public static int Lines(string? text, double fontSize, double width)
        {
            if (string.IsNullOrEmpty(text) || width <= 0) return 1;
            double perLine = Math.Max(1, Math.Floor(width / (CharWidth * Math.Max(1, fontSize))));
            int lines = 0;
            foreach (string paragraph in text!.Split('\n'))
                lines += Math.Max(1, (int)Math.Ceiling(paragraph.Length / perLine));
            return lines;
        }

        /// <summary>Hauteur du texte d'une étape de quête (au moins <see cref="MinStepHeight"/>).</summary>
        public static double StepHeight(string? text) => Math.Max(MinStepHeight, Lines(text, StepFont, StepWidth) * LineHeight);
    }
}
