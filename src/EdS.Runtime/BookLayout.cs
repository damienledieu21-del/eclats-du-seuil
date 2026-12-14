using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.4 (défauts d'affichage vus en jeu le 14 décembre 2026) : règles de mise en page du livre d'aventure, testées sans Unity.
    /// Trois choses : la hauteur et la pagination des entrées de la colonne « Découvertes » du journal (les entrées longues se chevauchaient
    /// parce que chacune avait la même hauteur fixe), la place du bouton « Pêche » par rapport à la zone « J · fermer », et la largeur
    /// réservée au texte d'une carte d'épreuve de la Fosse (la ligne de récompense passait sous le bouton « Entrer dans la Fosse »).
    /// Unités : pixels de l'interface de référence du livre, origine en haut à gauche du panneau.
    /// </summary>
    public static class BookLayout
    {
        // --- Découvertes du journal -----------------------------------------------------------------------------------------------

        /// <summary>Taille de police, largeur de colonne, hauteur d'une ligne et blanc entre deux entrées des découvertes.</summary>
        public const double DiscoveryFont = 17, DiscoveryWidth = 480, DiscoveryLine = 21, DiscoveryGap = 10;

        /// <summary>Haut et bas de la colonne des découvertes (le bas laisse la marge du panneau de 880).</summary>
        public const double DiscoveryTop = 196, DiscoveryBottom = 836;

        /// <summary>Plus petite largeur moyenne d'un caractère (en fois la taille) prise pour les découvertes : un peu large, mieux un blanc qu'un chevauchement.</summary>
        public const double DiscoveryCharWidth = 0.56;

        /// <summary>Hauteur de la colonne.</summary>
        public static double DiscoveryAvailable => DiscoveryBottom - DiscoveryTop;

        /// <summary>
        /// Hauteur d'une entrée (sans le blanc qui la suit) : la plus grande entre l'estimation de ses lignes et la hauteur
        /// <paramref name="measured"/> que le moteur de texte a mesurée (0 s'il ne l'a pas fait). Jamais plus que la colonne : une entrée
        /// démesurée prend sa page entière.
        /// </summary>
        public static double EntryHeight(string? text, double measured = 0)
        {
            double estimated = LinesFor(text) * DiscoveryLine;
            return Math.Min(DiscoveryAvailable, Math.Max(estimated, measured));
        }

        /// <summary>Nombre de lignes estimé d'une entrée des découvertes.</summary>
        public static int LinesFor(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 1;
            double perLine = Math.Max(1, Math.Floor(DiscoveryWidth / (DiscoveryCharWidth * DiscoveryFont)));
            int lines = 0;
            foreach (string paragraph in text!.Split('\n'))
                lines += Math.Max(1, (int)Math.Ceiling(paragraph.Length / perLine));
            return lines;
        }

        /// <summary>
        /// Coupe la liste en pages : chaque page garde autant d'entrées consécutives que la colonne (<paramref name="available"/>) en tient,
        /// avec <paramref name="gap"/> entre deux entrées et au plus <paramref name="maxPerPage"/> entrées (les lignes de texte du jeu sont
        /// en nombre fixe). Rend le rang de la première entrée de chaque page ; au moins une entrée par page ; une liste vide fait une page
        /// qui commence à 0.
        /// </summary>
        public static List<int> Pages(IReadOnlyList<double> heights, double available, double gap, int maxPerPage)
        {
            var starts = new List<int> { 0 };
            int perPage = Math.Max(1, maxPerPage);
            double used = 0;
            int onPage = 0;
            for (int i = 0; i < heights.Count; i++)
            {
                double need = heights[i] + (onPage > 0 ? gap : 0);
                if (onPage > 0 && (used + need > available || onPage >= perPage))
                {
                    starts.Add(i);
                    used = 0;
                    onPage = 0;
                    need = heights[i];
                }
                used += need;
                onPage++;
            }
            return starts;
        }

        /// <summary>Haut de chaque entrée d'une page : la première en <paramref name="top"/>, les suivantes de la hauteur de la précédente plus <paramref name="gap"/>.</summary>
        public static double NextTop(double top, double height, double gap) => top + height + gap;

        // --- Bouton « Pêche » et zone « fermer » --------------------------------------------------------------------------------------

        /// <summary>Un rectangle (coin haut gauche, largeur, hauteur).</summary>
        public readonly struct Box
        {
            public Box(double x, double y, double width, double height)
            {
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }

            public double X { get; }
            public double Y { get; }
            public double Width { get; }
            public double Height { get; }
            public double Right => X + Width;
            public double Bottom => Y + Height;

            /// <summary>Vrai si les deux rectangles ont une partie commune (des bords qui se touchent seulement n'en font pas une).</summary>
            public bool Overlaps(Box other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

            /// <summary>Le rectangle agrandi de <paramref name="margin"/> de chaque côté.</summary>
            public Box Grow(double margin) => new Box(X - margin, Y - margin, Width + 2 * margin, Height + 2 * margin);
        }

        /// <summary>Largeur du panneau du livre.</summary>
        public const double PanelWidth = 1500;

        /// <summary>Zone qui reçoit le clic « J · fermer » : texte aligné à droite, bord droit à 1440, centre à 106, marge de 6 de chaque côté.</summary>
        public static Box CloseZone => new Box(1440 - CloseWidth, 106 - 12, CloseWidth, 24).Grow(6);

        /// <summary>
        /// Largeur de la case du texte « fermer » : le plus long texte réel (« ÉCHAP · FERMER (ÉCHAP) », 22 signes en majuscules, corps 20,
        /// crénelage 12) estimé à 273 par <c>HudTextsV21.EstimateWidth</c>, avec une marge d'environ 15 % ; le texte rétrécit s'il faut.
        /// </summary>
        public const double CloseWidth = 320;

        /// <summary>Bord droit de la case du sous-titre : il s'arrête avant le bouton « Pêche » (la case commence à 62).</summary>
        public const double SubtitleWidth = 860;

        /// <summary>Hauteur minimale d'un bouton que le doigt doit viser (en pixels de référence, environ 30 pixels à l'écran d'un portable).</summary>
        public const double TouchHeight = 40;

        /// <summary>Bouton « Pêche » : dans la bande du titre, à gauche de la zone « fermer », sans la toucher.</summary>
        public static Box FishingButton => new Box(CloseZone.X - FishingGap - FishingWidth, 93, FishingWidth, FishingHeight);

        /// <summary>
        /// Hauteur du bouton : de 93 (sous les zones des onglets) à 131 (au-dessus du filet, y = 132) ; un peu moins que <see cref="TouchHeight"/>,
        /// la bande n'en offre pas davantage.
        /// </summary>
        public const double FishingHeight = 38;

        public const double FishingWidth = 160, FishingGap = 16;

        /// <summary>Bande des onglets du livre (leurs zones de clic, marge comprise) : le bouton ne doit pas la recouvrir.</summary>
        public static Box TabStrip => new Box(0, 51, PanelWidth, 42);

        /// <summary>Haut du filet sous la bande du titre.</summary>
        public const double RuleTop = 132;

        // --- Carte d'épreuve de la Fosse ----------------------------------------------------------------------------------------------

        /// <summary>Largeur du bouton d'une carte, sa marge à droite, et le blanc gardé entre le texte et lui.</summary>
        public const double CardButtonWidth = 160, CardButtonMargin = 14, CardTextGap = 12, CardNoteWidth = 180, CardTextLeft = 14;

        /// <summary>Bord gauche du bouton d'une carte de largeur <paramref name="cardWidth"/>.</summary>
        public static double CardButtonLeft(double cardWidth) => cardWidth - CardButtonMargin - CardButtonWidth;

        /// <summary>Largeur du texte d'une carte : il s'arrête avant la colonne du bouton (et de la note) et revient à la ligne.</summary>
        public static double CardTextWidth(double cardWidth) => cardWidth - CardButtonMargin - CardNoteWidth - CardTextGap - CardTextLeft;

        /// <summary>Nombre de lignes estimé d'un texte de carte (police de <paramref name="font"/>) dans <see cref="CardTextWidth"/>.</summary>
        public static int CardLines(string? text, double font, double cardWidth) => JournalLayout.Lines(text, font, CardTextWidth(cardWidth));
    }
}
