using System;
using System.Collections.Generic;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.4 : teintes des apparences héroïques portées, par pièce visible (null : la teinte de la rareté de l'objet porté). Affichage
    /// seulement : rien ne revient vers le cœur.
    /// </summary>
    public sealed class HeroicTints : IEquatable<HeroicTints>
    {
        public static readonly HeroicTints None = new HeroicTints(null, null, null);

        public (double R, double G, double B)? Weapon { get; }
        public (double R, double G, double B)? Shield { get; }
        public (double R, double G, double B)? Cloak { get; }

        public HeroicTints((double R, double G, double B)? weapon, (double R, double G, double B)? shield, (double R, double G, double B)? cloak)
        {
            Weapon = weapon;
            Shield = shield;
            Cloak = cloak;
        }

        public bool Equals(HeroicTints? other) => other is not null && Weapon == other.Weapon && Shield == other.Shield && Cloak == other.Cloak;

        public override bool Equals(object? obj) => Equals(obj as HeroicTints);

        public override int GetHashCode() => (Weapon?.GetHashCode() ?? 0) * 31 * 31 + (Shield?.GetHashCode() ?? 0) * 31 + (Cloak?.GetHashCode() ?? 0);
    }

    /// <summary>
    /// V3.24.4 (donjons héroïques) : règles pures de l'affichage de l'Héroïque (testées) : couleurs de chaque donjon sur l'arme, le bouclier et
    /// la cape (« aux couleurs du lieu », propositions de Claude), pierre de l'Héroïque, « Noir complet » (exposition et brume des dessous).
    /// </summary>
    public static class HeroicLooks
    {
        /// <summary>Couleur de chaque donjon (composantes dans [0, 1]) ; gris clair pour un donjon inconnu.</summary>
        public static (double R, double G, double B) ColorOf(string? dungeon) => dungeon switch
        {
            "cascade" => (0.25, 0.62, 0.66),    // l'eau verte du rideau
            "mine" => (0.72, 0.42, 0.2),        // le cuivre des filons
            "abbaye" => (0.82, 0.78, 0.66),     // l'ivoire des gisants
            "chapelle" => (0.62, 0.5, 0.2),     // l'or terni de la sacristie
            "egouts" => (0.36, 0.52, 0.32),     // le vert-de-gris de la citerne
            "galeries" => (0.6, 0.38, 0.92),    // le violet des éclats du Seuil
            "noyees" => (0.16, 0.26, 0.5),      // le bleu de nuit de l'épave
            _ => (0.75, 0.75, 0.75),
        };

        /// <summary>
        /// Les teintes des apparences portées <paramref name="worn"/> (« look.heroique.&lt;donjon&gt;.&lt;pièce&gt; ») ; les autres apparences
        /// n'habillent rien.
        /// </summary>
        public static HeroicTints Tints(IReadOnlyList<string>? worn)
        {
            if (worn is null || worn.Count == 0) return HeroicTints.None;
            (double, double, double)? weapon = null, shield = null, cloak = null;
            foreach (string look in worn)
            {
                (double, double, double) color = ColorOf(Heroic.DungeonOfLook(look));
                switch (Heroic.PieceOf(look))
                {
                    case "arme": weapon = color; break;
                    case "bouclier": shield = color; break;
                    case "cape": cloak = color; break;
                }
            }
            return new HeroicTints(weapon, shield, cloak);
        }

        // Essai du 21 décembre 2026 (« Noir complet » : le donjon presque aussi clair qu'avant) : baisser l'exposition de toute l'image
        // assombrissait autant le héros que le fond, et l'œil s'y faisait. Ce sont maintenant les lumières sans source (ambiante et de
        // remplissage) qui tombent, la brume noire qui se referme, et la lanterne du héros qui reste : un cercle clair dans le noir.

        /// <summary>« Noir complet » : exposition retirée à l'image des dessous (diaphragmes).</summary>
        public const double DarkExposure = 0.5;

        /// <summary>« Noir complet » : part gardée de la lumière ambiante et de la lumière de remplissage d'un dessous.</summary>
        public const double DarkFill = 0.15;

        /// <summary>« Noir complet » : la brume des dessous commence et finit à cette part de sa distance (3,5 et 14 m).</summary>
        public const double DarkFog = 0.35;

        /// <summary>« Noir complet » : part gardée de la couleur de la brume et du fond (presque noirs).</summary>
        public const double DarkFogColor = 0.3;

        /// <summary>« Noir complet » : la lanterne du héros porte à cette part de sa portée (10,4 m)…</summary>
        public const double DarkLampRange = 0.65;

        /// <summary>… et brille un peu plus, pour garder lisible ce qui est près de lui.</summary>
        public const double DarkLampIntensity = 1.4;

        /// <summary>« Noir complet » : assombrissement des bords de l'image en plus.</summary>
        public const double DarkVignette = 0.12;

        /// <summary>Taille (m) de la pierre de l'Héroïque : largeur, profondeur, hauteur.</summary>
        public static (double Width, double Depth, double Height) StoneSize => (0.7, 0.45, 1.5);

        /// <summary>Couleur de la lueur de la pierre selon son état (« ready », « running », « other », « sleeping »).</summary>
        public static (double R, double G, double B) StoneGlow(string state, string dungeon) => state switch
        {
            "ready" => ColorOf(dungeon),
            "running" => (0.95, 0.72, 0.2),   // l'or du chrono qui tourne
            "other" => (0.45, 0.4, 0.55),     // terni : l'Érance est éveillée
            _ => (0.35, 0.35, 0.38),          // pierre morte : elle dort
        };
    }
}
