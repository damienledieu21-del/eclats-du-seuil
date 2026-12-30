using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.16 (défaut 9 de l'essai joué du 10 décembre 2026, soir : voyage rapide de 6,1 s vers la place du Bourg et de 8,8 s vers le camp de
    /// la carrière sous l'écran de chargement, « presque tout pour les créatures », 5,7 et 8,4 s) : sous l'écran de chargement, seuls les
    /// corps des combattants proches du personnage (créatures, PNJ, passants de la session) se construisent, les plus proches d'abord ; les
    /// autres viennent après, par petits lots à chaque image, les plus proches d'abord (<see cref="Continue"/>). Règles pures, sans Unity, testées.
    /// </summary>
    public static class BodyBuild
    {
        /// <summary>Distance (m) au personnage en deçà de laquelle un corps se construit sous l'écran de chargement.</summary>
        public const double LoadMeters = 50;

        /// <summary>Corps construits sous l'écran de chargement en tout cas (les plus proches), même plus loin que <see cref="LoadMeters"/>.</summary>
        public const int LoadAtLeast = 8;

        /// <summary>Budget d'une image (ms) pour les corps restés à construire après l'écran de chargement (au moins un par image).</summary>
        public const double FrameBudgetMs = 4;

        /// <summary>
        /// Rangs des combattants <paramref name="spots"/> (place, null : inconnue) à construire sous l'écran de chargement, du plus proche de
        /// (<paramref name="x"/>, <paramref name="z"/>) au plus loin : ceux à moins de <see cref="LoadMeters"/>, et au moins les
        /// <see cref="LoadAtLeast"/> plus proches ; une place inconnue (combattant pas encore là) n'est jamais construite d'avance. Les autres
        /// rangs sont rendus dans <paramref name="later"/>, du plus proche au plus loin (à égalité, dans l'ordre des rangs). <paramref name="atLeast"/> :
        /// 0 pendant le jeu (revue Codex de la PR #446 : sinon les huit premiers, même lointains, passaient toujours pour proches).
        /// </summary>
        public static int[] AtLoad(IReadOnlyList<(double X, double Z)?> spots, double x, double z, out int[] later, int atLeast = LoadAtLeast)
        {
            if (spots == null) throw new ArgumentNullException(nameof(spots));
            int n = spots.Count;
            var keys = new double[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                if (spots[i] is (double X, double Z) p)
                {
                    double d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z);
                    keys[i] = double.IsNaN(d) ? double.PositiveInfinity : d;
                }
                else keys[i] = double.PositiveInfinity;
            }
            Array.Sort(order, (a, b) =>
            {
                int c = keys[a].CompareTo(keys[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            var now = new List<int>();
            var rest = new List<int>();
            foreach (int i in order)
            {
                bool known = !double.IsPositiveInfinity(keys[i]);
                if (known && (keys[i] <= LoadMeters * LoadMeters || now.Count < atLeast)) now.Add(i);
                else rest.Add(i);
            }
            later = rest.ToArray();
            return now.ToArray();
        }

        /// <summary>
        /// V3.27.1 (essai joué du 29 décembre 2026 : 13 images par seconde pendant dix secondes) : temps (s) entre deux corps lointains, au-delà de
        /// <see cref="LoadMeters"/>. Un corps habillé coûte à lui seul plusieurs budgets d'image : un par image, des dizaines de suite ralentissaient tout.
        /// </summary>
        public const double LaterGapSeconds = 0.15;

        /// <summary>Un corps lointain de plus, <paramref name="sinceLast"/> s après le précédent ? Les proches, eux, n'attendent jamais.</summary>
        public static bool LaterDue(double sinceLast) => !(sinceLast < LaterGapSeconds);

        /// <summary>Construire un corps de plus dans cette image, après <paramref name="builtThisFrame"/> corps et <paramref name="elapsedMs"/> ms ?</summary>
        public static bool Continue(int builtThisFrame, double elapsedMs) =>
            builtThisFrame <= 0 || (!double.IsNaN(elapsedMs) && elapsedMs < FrameBudgetMs);
    }
}
