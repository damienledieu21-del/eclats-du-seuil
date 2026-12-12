using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.59 (suite de l'audit des performances, docs/PERFS.md) : construction progressive du Bourg. Les pièces (maisons, palissade,
    /// sols) ne sont plus toutes posées d'un bloc au chargement de la zone : elles le sont par lots à chaque image, les plus proches de la
    /// caméra d'abord, dans un budget de temps (comme les cases du décor, <c>CellStreamView</c>). Règles pures, sans Unity, testées.
    /// </summary>
    public static class BourgBuild
    {
        /// <summary>Pièces posées au plus par image, même si le budget de temps n'est pas atteint.</summary>
        public const int MaxPerFrame = 32;

        /// <summary>
        /// Ordre de pose des pièces placées en <paramref name="spots"/> (x, z) vues d'une caméra en (<paramref name="cameraX"/>,
        /// <paramref name="cameraZ"/>) : de la plus proche à la plus éloignée (carré de la distance horizontale), à égalité dans l'ordre
        /// des indices. Une place non finie passe en dernier. Rend une permutation des indices.
        /// </summary>
        public static int[] Order(IReadOnlyList<(double X, double Z)> spots, double cameraX, double cameraZ)
        {
            if (spots == null) throw new ArgumentNullException(nameof(spots));
            int n = spots.Count;
            var keys = new double[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                double dx = spots[i].X - cameraX, dz = spots[i].Z - cameraZ;
                double d = dx * dx + dz * dz;
                keys[i] = double.IsNaN(d) ? double.PositiveInfinity : d;
                order[i] = i;
            }
            Array.Sort(order, (a, b) =>
            {
                int c = keys[a].CompareTo(keys[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            return order;
        }

        /// <summary>
        /// V3.16 (défaut 4 de l'essai complet du 10 décembre 2026 : à l'arrivée sur la place du marché, une esplanade vide, les maisons
        /// après une quinzaine de secondes) : poids d'une pièce dans l'ordre de pose. Les pavés, bordures et rues (plats : le sol est déjà
        /// là) passaient avant les maisons parce que plus proches ; une pièce haute (maison, mur, tour, porte, église, halle, au moins
        /// <see cref="TallMeters"/> m) compte désormais comme trois fois plus proche, une pièce plate (moins de <see cref="FlatMeters"/> m)
        /// comme deux fois plus loin, le reste (étals, charrettes, objets) tel quel. <paramref name="top"/> : hauteur de sa boîte (null :
        /// inconnue, poids 1).
        /// </summary>
        public static double Weight(double? top) =>
            !(top is double t) || double.IsNaN(t) ? 1.0 : t >= TallMeters ? TallWeight : t < FlatMeters ? FlatWeight : 1.0;

        /// <summary>V3.16 : hauteur (m) à partir de laquelle une pièce est un bâtiment (maison basse comprise).</summary>
        public const double TallMeters = 3.5;

        /// <summary>V3.16 : hauteur (m) sous laquelle une pièce est plate (pavés, bordures, rues, parvis).</summary>
        public const double FlatMeters = 0.5;

        public const double TallWeight = 3.0, FlatWeight = 0.5;

        /// <summary>
        /// V3.16 : ordre de pose pondéré : de la plus petite à la plus grande distance divisée par le poids (<see cref="Weight"/>), à égalité
        /// dans l'ordre des indices ; poids nul, négatif ou non fini : 1. Sans poids, le même ordre que <see cref="Order(IReadOnlyList{ValueTuple{double, double}}, double, double)"/>.
        /// </summary>
        public static int[] Order(IReadOnlyList<(double X, double Z)> spots, IReadOnlyList<double> weights, double cameraX, double cameraZ)
        {
            if (spots == null) throw new ArgumentNullException(nameof(spots));
            if (weights == null) throw new ArgumentNullException(nameof(weights));
            if (weights.Count != spots.Count) throw new ArgumentException("Un poids par pièce.", nameof(weights));
            int n = spots.Count;
            var keys = new double[n];
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                double dx = spots[i].X - cameraX, dz = spots[i].Z - cameraZ;
                double w = weights[i] > 0 && !double.IsInfinity(weights[i]) ? weights[i] : 1.0;
                double d = (dx * dx + dz * dz) / (w * w);
                keys[i] = double.IsNaN(d) ? double.PositiveInfinity : d;
                order[i] = i;
            }
            Array.Sort(order, (a, b) =>
            {
                int c = keys[a].CompareTo(keys[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            return order;
        }

        /// <summary>
        /// V3.16 : rayon (m) autour de la caméra où les bâtiments sont posés en priorité juste après l'arrivée, avec le budget
        /// <see cref="WarmBudgetMs"/> au lieu de celui de la machine (quelques images un peu plus longues plutôt qu'une place vide).
        /// </summary>
        public const double WarmMeters = 70;

        /// <summary>V3.16 : budget d'une image (ms) tant qu'un bâtiment reste à poser à moins de <see cref="WarmMeters"/> de la caméra.</summary>
        public const double WarmBudgetMs = 12;

        /// <summary>
        /// V3.16 : budget de cette image : <see cref="WarmBudgetMs"/> (au moins celui de la machine) tant qu'il reste
        /// <paramref name="nearTallLeft"/> bâtiments à poser près de la caméra, sinon <paramref name="budgetMs"/>.
        /// </summary>
        public static double Budget(int nearTallLeft, double budgetMs) => nearTallLeft > 0 ? Math.Max(budgetMs, WarmBudgetMs) : budgetMs;

        /// <summary>
        /// Poser une pièce de plus dans cette image, après <paramref name="builtThisFrame"/> pièces et <paramref name="elapsedMs"/> ms ?
        /// Toujours la première (la construction avance à chaque image), puis tant que le budget (<paramref name="budgetMs"/>) n'est pas
        /// atteint et que <see cref="MaxPerFrame"/> n'est pas dépassé. Un temps non fini arrête le lot.
        /// </summary>
        public static bool Continue(int builtThisFrame, double elapsedMs, double budgetMs)
        {
            if (builtThisFrame <= 0) return true;
            if (builtThisFrame >= MaxPerFrame) return false;
            return elapsedMs < budgetMs;
        }
    }
}
