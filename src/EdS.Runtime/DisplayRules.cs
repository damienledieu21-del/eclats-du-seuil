using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.73 (essai joué du 30 novembre 2026, point 10 : « il manque le volume des effets, la résolution et le plein écran ») : règles pures
    /// des réglages d'affichage de l'écran titre (la liste des résolutions de l'écran, leur libellé, le pas) ; Unity ne fait que les appliquer.
    /// </summary>
    public static class DisplayRules
    {
        /// <summary>Les résolutions distinctes (largeur, hauteur) de <paramref name="modes"/>, de la plus petite à la plus grande, d'au moins 800 × 600.</summary>
        public static IReadOnlyList<(int Width, int Height)> Distinct(IEnumerable<(int Width, int Height)> modes) =>
            (modes ?? Array.Empty<(int, int)>()).Where(m => m.Width >= 800 && m.Height >= 600).Distinct()
                .OrderBy(m => (long)m.Width * m.Height).ThenBy(m => m.Width).ToList();

        /// <summary>Indice de la résolution suivante (<paramref name="direction"/> 1) ou précédente (-1), sans boucler ; <paramref name="current"/> hors liste : le plus proche en surface.</summary>
        public static int Step(IReadOnlyList<(int Width, int Height)> list, (int Width, int Height) current, int direction)
        {
            if (list == null || list.Count == 0) return -1;
            int index = -1;
            long best = long.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                long gap = Math.Abs((long)list[i].Width * list[i].Height - (long)current.Width * current.Height);
                if (list[i] == current) { index = i; best = -1; break; }
                if (gap < best) { best = gap; index = i; }
            }
            return Math.Max(0, Math.Min(list.Count - 1, index + (direction < 0 ? -1 : 1)));
        }

        /// <summary>Libellé de la ligne : « Résolution : 1920 × 1080 ».</summary>
        public static string ResolutionLabel((int Width, int Height) mode) => "Résolution : " + mode.Width + " × " + mode.Height;

        /// <summary>Libellé de la ligne : « Plein écran : oui ».</summary>
        public static string FullscreenLabel(bool fullscreen) => "Plein écran : " + (fullscreen ? "oui" : "non");
    }
}
