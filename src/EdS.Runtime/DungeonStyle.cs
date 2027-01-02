using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : une matière d'un dessous : son image, ses mètres, ses couleurs (écran), sa brillance.</summary>
    public sealed class DungeonMatter
    {
        internal DungeonMatter(DungeonPicture picture, double meters, (double, double, double) dark, (double, double, double) light, (double, double, double) mark, double relief, double shine)
        {
            Picture = picture;
            Meters = meters;
            Dark = dark;
            Light = light;
            Mark = mark;
            Relief = relief;
            Shine = shine;
        }

        public DungeonPicture Picture { get; }
        /// <summary>Mètres couverts par une répétition de l'image.</summary>
        public double Meters { get; }
        /// <summary>Couleurs d'écran : creux, plein, et marque (joint, veine, coquille).</summary>
        public (double R, double G, double B) Dark { get; }
        public (double R, double G, double B) Light { get; }
        public (double R, double G, double B) Mark { get; }
        /// <summary>Force du relief, et brillance à sec (0 à 1).</summary>
        public double Relief { get; }
        public double Shine { get; }
    }

    /// <summary>V3.28.0 : ce qui distingue un thème à l'œil : matières, salissure, lueur, brume, lumière de fond.</summary>
    public sealed class DungeonStyle
    {
        private DungeonStyle(DungeonTheme theme, DungeonMatter wall, DungeonMatter floor, (double, double, double) dirt, (double, double, double) glow, double glowPower, (double, double, double) dark,
            double bounce, (double, double, double) fog, double fogStart, double fogEnd, double plain = 0)
        {
            Theme = theme;
            Wall = wall;
            Floor = floor;
            Dirt = dirt;
            Glow = glow;
            GlowPower = glowPower;
            Dark = dark;
            Bounce = bounce;
            Fog = fog;
            FogStart = fogStart;
            FogEnd = fogEnd;
            Plain = plain;
        }

        public DungeonTheme Theme { get; }
        public DungeonMatter Wall { get; }
        public DungeonMatter Floor { get; }
        /// <summary>Salissure ou mousse (couleur d'écran).</summary>
        public (double R, double G, double B) Dirt { get; }
        /// <summary>Lueur propre (couleur d'écran) et sa force : minerai, cristaux, joints du Seuil, algues.</summary>
        public (double R, double G, double B) Glow { get; }
        public double GlowPower { get; }
        /// <summary>Lumière d'un coin que rien n'éclaire (en lumière, pas en couleur d'écran).</summary>
        public (double R, double G, double B) Dark { get; }
        /// <summary>Part de la lumière du sol que la salle se renvoie.</summary>
        public double Bounce { get; }
        /// <summary>Brume : couleur d'écran, début et fin (m).</summary>
        public (double R, double G, double B) Fog { get; }
        public double FogStart { get; }
        public double FogEnd { get; }
        /// <summary>V3.28.2 : part de gris dans la lumière renvoyée (0 à 1) : le basalte des galeries ne rend pas le violet qu'il reçoit.</summary>
        public double Plain { get; }

        public static IReadOnlyList<DungeonTheme> Themes { get; } = new[] { DungeonTheme.Mine, DungeonTheme.Cave, DungeonTheme.Crypt, DungeonTheme.Sewer, DungeonTheme.Gallery, DungeonTheme.Drowned };

        private static readonly Dictionary<DungeonTheme, DungeonStyle> All = new Dictionary<DungeonTheme, DungeonStyle>
        {
            [DungeonTheme.Mine] = new DungeonStyle(DungeonTheme.Mine,
                new DungeonMatter(DungeonPicture.PickedRock, 3.0, (0.20, 0.17, 0.15), (0.56, 0.49, 0.42), (0.66, 0.46, 0.29), 1.0, 0.18),
                new DungeonMatter(DungeonPicture.Earth, 3.0, (0.12, 0.10, 0.09), (0.40, 0.33, 0.27), (0.07, 0.07, 0.075), 1.0, 0.15),
                (0.09, 0.08, 0.075), (1.0, 0.55, 0.22), 0.05, (0.034, 0.031, 0.034), 0.80, (0.092, 0.080, 0.072), 12, 58),
            [DungeonTheme.Cave] = new DungeonStyle(DungeonTheme.Cave,
                new DungeonMatter(DungeonPicture.Limestone, 4.0, (0.25, 0.26, 0.28), (0.72, 0.70, 0.65), (0.56, 0.47, 0.36), 1.0, 0.42),
                new DungeonMatter(DungeonPicture.Flowstone, 3.4, (0.20, 0.20, 0.21), (0.56, 0.53, 0.47), (0.10, 0.12, 0.14), 1.0, 0.45),
                (0.34, 0.27, 0.19), (0.35, 0.72, 1.0), 1.6, (0.034, 0.045, 0.060), 0.95, (0.068, 0.095, 0.122), 12, 62),
            [DungeonTheme.Crypt] = new DungeonStyle(DungeonTheme.Crypt,
                new DungeonMatter(DungeonPicture.Ashlar, 3.2, (0.33, 0.30, 0.26), (0.66, 0.60, 0.51), (0.37, 0.34, 0.29), 1.0, 0.22),
                new DungeonMatter(DungeonPicture.Slabs, 3.2, (0.25, 0.23, 0.205), (0.55, 0.51, 0.45), (0.21, 0.19, 0.16), 1.0, 0.34),
                (0.19, 0.20, 0.14), (1.0, 0.85, 0.6), 0.0, (0.030, 0.033, 0.045), 0.80, (0.086, 0.085, 0.098), 12, 60),
            [DungeonTheme.Sewer] = new DungeonStyle(DungeonTheme.Sewer,
                new DungeonMatter(DungeonPicture.Brick, 2.0, (0.25, 0.13, 0.10), (0.62, 0.33, 0.24), (0.42, 0.40, 0.34), 1.0, 0.25),
                new DungeonMatter(DungeonPicture.Setts, 2.6, (0.15, 0.15, 0.14), (0.42, 0.41, 0.36), (0.10, 0.11, 0.08), 1.0, 0.45),
                (0.14, 0.19, 0.07), (0.6, 0.9, 0.4), 0.3, (0.088, 0.096, 0.084), 1.05, (0.078, 0.098, 0.074), 11, 56),
            [DungeonTheme.Gallery] = new DungeonStyle(DungeonTheme.Gallery,
                new DungeonMatter(DungeonPicture.Basalt, 2.4, (0.10, 0.10, 0.105), (0.385, 0.38, 0.385), (0.17, 0.165, 0.18), 1.0, 0.34),
                new DungeonMatter(DungeonPicture.Basalt, 2.4, (0.09, 0.09, 0.095), (0.35, 0.345, 0.35), (0.155, 0.15, 0.165), 0.8, 0.44),
                (0.125, 0.12, 0.135), (0.60, 0.28, 1.0), 2.4, (0.060, 0.060, 0.068), 0.90, (0.074, 0.070, 0.094), 12, 60, 0.6),
            [DungeonTheme.Drowned] = new DungeonStyle(DungeonTheme.Drowned,
                new DungeonMatter(DungeonPicture.WornLimestone, 4.0, (0.21, 0.26, 0.26), (0.63, 0.68, 0.63), (0.80, 0.78, 0.68), 1.0, 0.45),
                new DungeonMatter(DungeonPicture.Sand, 3.0, (0.27, 0.24, 0.18), (0.60, 0.54, 0.42), (0.78, 0.74, 0.64), 0.9, 0.35),
                (0.12, 0.23, 0.12), (0.20, 0.95, 0.78), 1.1, (0.032, 0.060, 0.064), 1.15, (0.056, 0.110, 0.116), 11, 56),
        };

        public static DungeonStyle Of(DungeonTheme theme) => All.TryGetValue(theme, out DungeonStyle? s) ? s : throw new ArgumentOutOfRangeException(nameof(theme));

        /// <summary>Le bois (étais, planches, épaves) : le même partout, son image aussi.</summary>
        public static DungeonMatter Wood { get; } = new DungeonMatter(DungeonPicture.Wood, 1.4, (0.155, 0.135, 0.115), (0.45, 0.405, 0.35), (0.072, 0.06, 0.052), 1.0, 0.14);

        /// <summary>Le fer des torchères et des grilles : rouille sombre.</summary>
        public static readonly (double R, double G, double B) Iron = (0.20, 0.15, 0.12);
    }
}
