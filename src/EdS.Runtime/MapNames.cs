using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026, écran de la carte : « Carreau de la mine » sur « Grande carrière et mine », « Bourg d'Aube » sur « Bouche d'égout du
    /// marché », libellés du voyage rapide hors de leurs boutons) : quels noms la grande carte écrit selon son grossissement (<see cref="MapZoom.Level"/>), avec
    /// quel air autour d'eux, et le texte d'un bouton de voyage. De loin, les lieux seuls ; en approchant, les points sûrs, puis les portes et les ateliers, puis les
    /// gens. L'objectif, le lieu à trouver, le boss du monde et le repère sous la souris ont toujours leur nom. Sans Unity.
    /// </summary>
    public static class MapNames
    {
        /// <summary>Air (unités de la carte) gardé entre deux noms, et pas d'un décalage vers le haut.</summary>
        public const double Air = 8, Shift = -12;

        /// <summary>Grossissement à partir duquel un repère a son nom ; <see cref="MapMarkerKind.Node"/> : jamais.</summary>
        public static int NamedFrom(MapMarkerKind kind)
        {
            switch (kind)
            {
                case MapMarkerKind.SafePoint: return 2;
                case MapMarkerKind.Door:
                case MapMarkerKind.Workshop: return 4;
                case MapMarkerKind.Npc: return 8;
                case MapMarkerKind.Node: return int.MaxValue;
                default: return 1;
            }
        }

        /// <summary>Le nom d'un repère s'écrit-il à ce grossissement (toujours, sous la souris) ? <paramref name="whole"/> : une petite zone tient entière à l'écran.</summary>
        public static bool Named(MapMarkerKind kind, int level, bool hovered, bool whole = false) => hovered || whole || level >= NamedFrom(kind);

        /// <summary>L'aire (m, plus grand côté) qui se lit déjà sans grossir : une pièce, un dessous, une arène.</summary>
        public const double SmallArea = 400;

        /// <summary>
        /// Décalages permis à un nom qui en gêne un autre : de loin, un seul (plus haut, il désignerait un autre lieu : il se cache) ; de près, trois.
        /// </summary>
        public static int Shifts(int level) => level >= 4 ? 3 : 1;

        /// <summary>Taille d'un repère ordinaire (part de la sienne) : de loin, les points serrés d'un bourg ne couvrent plus son nom.</summary>
        public static float MarkerScale(int level) => level >= 8 ? 1f : level >= 4 ? 0.9f : level >= 2 ? 0.75f : 0.6f;

        // --- Voyage rapide --------------------------------------------------------------------------------------------------------------------

        /// <summary>Largeur d'une lettre d'un bouton (capitales grasses, espacées), en part de sa taille : le plus long nom de point sûr fait 0,537, mesuré sur la police.</summary>
        public const double ButtonLetter = 0.55;

        /// <summary>
        /// Le texte d'un bouton de voyage dans <paramref name="width"/> unités : le nom, puis dessous son niveau et le reste (<paramref name="detail"/>) ; la taille
        /// (au plus <paramref name="size"/>) où sa plus longue ligne tient. Un nom sans détail reste sur une ligne.
        /// </summary>
        public static (string Text, float Size) Button(string name, string? detail, double width, float size)
        {
            if (!(width > 0) || !(size > 0)) throw new ArgumentOutOfRangeException(nameof(width), "largeur et taille positives");
            string n = name ?? "", d = (detail ?? "").Trim(' ', '·');
            int longest = Math.Max(1, Math.Max(n.Length, d.Length));
            return (d.Length == 0 ? n : n + "\n" + d, (float)Math.Min(size, width / (longest * ButtonLetter)));
        }
    }
}
