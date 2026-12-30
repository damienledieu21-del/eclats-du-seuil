using System;

namespace EdS.Runtime
{
    /// <summary>La taille d'un cadre et de son texte : largeur du cadre, taille de police, une ou deux lignes, texte (coupé en dernier recours).</summary>
    public readonly struct PlateFit
    {
        public readonly float Width, Size;
        public readonly int Lines;
        public readonly string Text;

        public PlateFit(float width, float size, int lines, string text)
        {
            Width = width;
            Size = size;
            Lines = lines;
            Text = text;
        }
    }

    /// <summary>
    /// Essai joué du 21 décembre 2026 (« F : parler à Maître Eudes, le prévôt du marché », l'indice d'une cloche, « Crypte de la chapelle ·
    /// niveau 6+ » : le texte sortait de son cadre des deux côtés) : un cadre qui suit son texte, sans Unity. Il s'élargit jusqu'à sa largeur
    /// maximale ; au-delà, le texte passe sur deux lignes ; au-delà encore, il rétrécit ; en dernier recours il se coupe avec « … ».
    /// <para>Aucune allocation pour un texte qui n'est pas coupé (l'indication peut changer à chaque image).</para>
    /// </summary>
    public static class HudPlates
    {
        /// <summary>
        /// Largeur moyenne d'une lettre, en part de la taille de police, comptée large : aucun texte du jeu d'au moins vingt lettres ne la
        /// dépasse en Barlow Condensed (demi-grasse : 0,428 au plus, grasse : 0,436 ; mesuré sur les polices du projet le 21 décembre 2026 ;
        /// 0,35 en moyenne). Un texte plus court peut la dépasser un peu : la marge du cadre l'absorbe.
        /// </summary>
        public const float Letter = 0.44f;

        /// <summary>
        /// Essai du 22 décembre 2026 (« Tu es tombé. Rien de ce que tu as acquis n'est perdu. » touchait les deux bords de son cadre) : largeur d'une
        /// lettre de la police des titres (Cinzel, capitales, avec son écart de 2), en part de la taille de police : 0,57 sur la capture, comptée large.
        /// </summary>
        public const float TitleLetter = 0.62f;

        /// <summary>Le grand avis du centre : largeur au plus de son cadre, marge de chaque côté, taille de sa police.</summary>
        public const float NoticeWidth = 840f, NoticePadding = 48f, NoticeSize = 26f;

        /// <summary>L'avis <paramref name="text"/> dans son cadre : deux lignes au plus, une marge de chaque côté.</summary>
        public static PlateFit Notice(string? text) => Fit(text, NoticeSize, 520f, NoticeWidth, NoticePadding, 2, TitleLetter);

        /// <summary>
        /// Opacité du fond sombre d'une annonce : le texte clair s'y lit même sur la neige (contraste de 4,5 au moins), la scène se devine dessous.
        /// </summary>
        public const float BackAlpha = 0.82f;

        /// <summary>
        /// V3.26.1 : opacité du cuir des panneaux du HUD (vie, cible, quête, lieu, compagnon). Le projet Unity mélange en espace linéaire : à 0,86,
        /// la neige éclaircissait trop le fond (contraste de 2,7 pour l'or) ; à 0,96, tous les textes d'un panneau gardent 4,5 au moins, même sur du blanc pur (testé).
        /// </summary>
        public const float PanelAlpha = 0.96f;

        /// <summary>
        /// V3.27.1 (essai joué du 29 décembre 2026 : l'heure et la boussole illisibles sur un ciel clair) : opacité du voile sombre derrière la boussole, l'heure et
        /// l'état du monde, au milieu du voile (ses bouts se fondent). Le mélange se fait en espace linéaire : sur la neige, l'heure garde un contraste de 4,5 et
        /// l'or des directions 3 (testé) ; à 0,86, il tombait à 2.
        /// </summary>
        public const float VeilAlpha = 0.96f;

        /// <summary>V3.27.1 : largeur du voile derrière <paramref name="text"/> à la taille <paramref name="size"/> : ses lettres, et une marge où il se fond, au plus <paramref name="most"/>.</summary>
        public static float VeilWidth(string? text, float size, float most) =>
            string.IsNullOrEmpty(text) ? 0f : Math.Min(most, WidthOf(text!.Length, size) + 3f * size);

        /// <summary>Hauteur d'une ligne, en part de la taille de police.</summary>
        public const float LineHeight = 1.2f;

        /// <summary>Plus petite taille de police (part de la taille voulue) avant de couper le texte.</summary>
        public const float Floor = 0.7f;

        /// <summary>Largeur comptée de <paramref name="letters"/> lettres à la taille <paramref name="size"/>.</summary>
        public static float WidthOf(int letters, float size) => letters * Letter * size;

        /// <summary>Le plus long mot de <paramref name="text"/> (lettres), espace qui le suit compris : ce qu'un retour à la ligne peut perdre au bout d'une ligne.</summary>
        private static int LongestWord(string text)
        {
            int best = 0, run = 0;
            for (int i = 0; i < text.Length; i++)
            {
                run++;
                if (run > best) best = run;
                if (text[i] == ' ') run = 0;
            }
            return best;
        }

        /// <summary>
        /// Cadre de <paramref name="text"/> à la taille <paramref name="size"/>, entre <paramref name="minWidth"/> et
        /// <paramref name="maxWidth"/>, une marge <paramref name="padding"/> de chaque côté, sur <paramref name="maxLines"/> lignes au plus (1 ou 2) ;
        /// <paramref name="letter"/> : largeur d'une lettre de la police, en part de sa taille.
        /// </summary>
        public static PlateFit Fit(string? text, float size, float minWidth, float maxWidth, float padding, int maxLines = 2, float letter = Letter)
        {
            if (!(size > 0f)) throw new ArgumentOutOfRangeException(nameof(size), size, "taille de police positive");
            if (!(padding >= 0f)) throw new ArgumentOutOfRangeException(nameof(padding), padding, "marge positive ou nulle");
            if (!(maxWidth > 2f * padding)) throw new ArgumentOutOfRangeException(nameof(maxWidth), maxWidth, "cadre plus étroit que ses marges");
            if (!(minWidth <= maxWidth)) throw new ArgumentOutOfRangeException(nameof(minWidth), minWidth, "largeur minimale au-dessus de la maximale");
            if (maxLines < 1 || maxLines > 2) throw new ArgumentOutOfRangeException(nameof(maxLines), maxLines, "une ou deux lignes");
            string t = text ?? "";
            float room = maxWidth - 2f * padding, full = t.Length * letter * size;
            if (full <= room) return new PlateFit(Math.Max(minWidth, full + 2f * padding), size, 1, t);
            // Ce qui doit tenir dans la largeur : le texte entier (une ligne), ou sa moitié plus un demi-mot perdu au bout de la première ligne.
            float letters = maxLines == 1 ? t.Length : (t.Length + LongestWord(t)) / 2f;
            float needed = letters * letter * size;
            if (needed <= room) return new PlateFit(Math.Max(minWidth, needed + 2f * padding), size, maxLines, t);
            float shrunk = size * room / needed;
            if (shrunk >= size * Floor) return new PlateFit(maxWidth, shrunk, maxLines, t);
            shrunk = size * Floor;
            int capacity = (int)(room / (letter * shrunk));   // lettres d'une ligne
            int kept = maxLines == 1 ? capacity : Math.Max(capacity, 2 * capacity - LongestWord(t));
            return new PlateFit(maxWidth, shrunk, maxLines, kept >= t.Length ? t : kept <= 1 ? "…" : t.Substring(0, kept - 1).TrimEnd() + "…");
        }

        /// <summary>Hauteur d'un cadre de <paramref name="fit"/>, une marge <paramref name="padding"/> dessus et dessous.</summary>
        public static float HeightOf(PlateFit fit, float padding) => fit.Lines * LineHeight * fit.Size + 2f * padding;
    }
}
