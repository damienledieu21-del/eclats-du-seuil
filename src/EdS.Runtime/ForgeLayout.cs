using System;
using EdS.Data.Saves;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.10 (essai en jeu du 15 décembre 2026, forge poussée : sur une pierre sertie, « Retirer · 1 argent 80 cuivre » passait sous
    /// « Briser » et son texte sortait du cadre à droite) : mise en page d'une ligne des pierres serties, en règle pure (sans Unity, testée).
    /// De gauche à droite : le nom de la pierre, « Briser », puis « Retirer » avec son prix abrégé sur une seconde ligne (« 1 ar 80 cu »),
    /// côte à côte, sans chevauchement, dans la ligne. Unités : pixels de l'interface de référence du livre, origine à gauche de la ligne.
    /// </summary>
    public static class ForgeLayout
    {
        /// <summary>Largeur de la colonne de droite de l'écran (pierres, runes) : celle d'une ligne des pierres serties.</summary>
        public const double SocketRowWidth = 460;

        /// <summary>Hauteur d'un bouton de la ligne.</summary>
        public const double ButtonHeight = 34;

        /// <summary>Marge à droite de la ligne, blanc entre deux éléments, début du nom.</summary>
        public const double Margin = 6, Gap = 8, TextLeft = 12;

        /// <summary>Largeurs des boutons « Retirer » (deux lignes : le mot, puis le prix) et « Briser ».</summary>
        public const double RemoveWidth = 150, BreakWidth = 84;

        /// <summary>Tailles de police des deux boutons.</summary>
        public const double RemoveFont = 12, BreakFont = 13;

        /// <summary>
        /// Largeur moyenne d'un caractère d'un bouton (fois la taille) : le texte des boutons est en capitales, espacées de 0,1 fois la
        /// taille ; prise large (mieux un blanc qu'un débordement).
        /// </summary>
        public const double UpperCharWidth = 0.78;

        /// <summary>Blanc gardé de chaque côté du texte dans un bouton, et hauteur d'une ligne (fois la taille).</summary>
        public const double ButtonPadding = 10, LineHeight = 1.2;

        /// <summary>Plus petite taille (part de la taille voulue) d'un texte qui rétrécit pour tenir (celle de l'interface, UiText).</summary>
        public const double ShrinkFloor = 0.55;

        /// <summary>Bord gauche du bouton « Retirer » d'une ligne de largeur <paramref name="rowWidth"/> (il touche la marge de droite).</summary>
        public static double RemoveLeft(double rowWidth) => rowWidth - Margin - RemoveWidth;

        /// <summary>Bord gauche du bouton « Briser », à sa gauche.</summary>
        public static double BreakLeft(double rowWidth) => RemoveLeft(rowWidth) - Gap - BreakWidth;

        /// <summary>Largeur du nom de la pierre : il s'arrête avant « Briser ».</summary>
        public static double NameWidth(double rowWidth) => BreakLeft(rowWidth) - Gap - TextLeft;

        /// <summary>Largeur estimée d'une ligne de texte d'un bouton, en police <paramref name="font"/>.</summary>
        public static double TextWidth(string? line, double font) => (line ?? "").Length * UpperCharWidth * font;

        /// <summary>
        /// Le texte <paramref name="label"/> (lignes séparées par « \n ») tient dans un bouton de <paramref name="width"/> × <see cref="ButtonHeight"/>
        /// à la taille <paramref name="font"/> multipliée par <paramref name="scale"/> (1 : sa taille ; <see cref="ShrinkFloor"/> : la plus petite).
        /// </summary>
        public static bool Fits(string label, double font, double width, double scale = 1)
        {
            if (label is null) throw new ArgumentNullException(nameof(label));
            string[] lines = label.Split('\n');
            double size = font * scale;
            if (lines.Length * size * LineHeight > ButtonHeight) return false;
            foreach (string line in lines)
                if (TextWidth(line, size) > width - 2 * ButtonPadding) return false;
            return true;
        }

        /// <summary>
        /// Prix abrégé (« 1 ar 80 cu », « 2 or 5 ar ») : les pièces non nulles, avec les formats courts des textes du monde
        /// (<c>text.ui.money.short.*</c>).
        /// </summary>
        public static string ShortPrice(long copper, string gold, string silver, string bronze) => Coins.Format(copper, gold, silver, bronze);

        /// <summary>Le prix le plus long que le validateur des pierres accepte (<c>removeMoney</c>, de 0 à <see cref="int.MaxValue"/> cuivre).</summary>
        public const long LongestRemovePrice = int.MaxValue;
    }
}
