using System;
using EdS.Data.Zones;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.99 (défaut 23 de l'essai du 3 décembre 2026 : « la carte du livre, toute la région à une seule échelle, sans zoom ; en début de partie,
    /// la zone découverte est une petite tache où les noms s'empilent ») : le zoom de la grande carte. Une vue carrée de la carte entière, en
    /// coordonnées de carte (<see cref="AdventureMap.ToMap"/> : 0 à 1, de l'ouest à l'est et du nord au sud) : son coin nord-ouest
    /// (<see cref="U0"/>, <see cref="V0"/>) et sa taille (<see cref="Size"/>, la fraction de carte vue, 1 / <see cref="Level"/>). La molette
    /// grossit par deux (jusqu'à <see cref="MaxLevel"/>) en gardant le point sous la souris à sa place ; à l'ouverture, la vue entoure la zone
    /// découverte. Affichage seulement.
    /// </summary>
    public sealed class MapZoom
    {
        /// <summary>Grossissement le plus fort (la carte vue au huitième de sa largeur).</summary>
        public const int MaxLevel = 8;

        /// <summary>Marge (fraction de la vue) autour de la zone découverte quand la vue l'entoure.</summary>
        public const double FitMargin = 0.3;

        /// <summary>Grossissement : 1 (toute la carte), 2, 4 ou 8.</summary>
        public int Level { get; private set; } = 1;

        /// <summary>Bord ouest de la vue (0 à 1 − <see cref="Size"/>).</summary>
        public double U0 { get; private set; }

        /// <summary>Bord nord de la vue (0 à 1 − <see cref="Size"/>).</summary>
        public double V0 { get; private set; }

        /// <summary>Fraction de la carte vue, en largeur comme en profondeur.</summary>
        public double Size => 1.0 / Level;

        /// <summary>Toute la carte.</summary>
        public void Reset()
        {
            Level = 1;
            U0 = V0 = 0;
        }

        /// <summary>
        /// Un cran de molette : <paramref name="delta"/> positif grossit (× 2), négatif éloigne (÷ 2), en gardant sous la souris le point de la carte
        /// (<paramref name="u"/>, <paramref name="v"/>). Faux si rien ne change (déjà au plus près ou à toute la carte).
        /// </summary>
        public bool Step(int delta, double u, double v)
        {
            int level = delta > 0 ? Math.Min(MaxLevel, Level * 2) : delta < 0 ? Math.Max(1, Level / 2) : Level;
            if (level == Level) return false;
            double fx = Clamp01((u - U0) / Size), fy = Clamp01((v - V0) / Size);
            Level = level;
            U0 = Bound(u - fx * Size);
            V0 = Bound(v - fy * Size);
            return true;
        }

        /// <summary>
        /// La vue la plus serrée (au plus <see cref="MaxLevel"/>) qui entoure la zone (<paramref name="minU"/>, <paramref name="minV"/>) –
        /// (<paramref name="maxU"/>, <paramref name="maxV"/>) avec sa marge, centrée sur elle ; toute la carte si la zone est vide ou trop grande.
        /// </summary>
        public void Fit(double minU, double minV, double maxU, double maxV)
        {
            if (double.IsNaN(minU) || double.IsNaN(minV) || double.IsNaN(maxU) || double.IsNaN(maxV) || maxU < minU || maxV < minV)
            {
                Reset();
                return;
            }
            double extent = Math.Max(maxU - minU, maxV - minV) * (1.0 + 2.0 * FitMargin);
            int level = 1;
            while (level < MaxLevel && 1.0 / (level * 2) >= extent) level *= 2;
            Level = level;
            U0 = Bound((minU + maxU) / 2 - Size / 2);
            V0 = Bound((minV + maxV) / 2 - Size / 2);
        }

        /// <summary>Place d'un point de la carte dans la vue (0 à 1 dans la vue, hors de 0 à 1 s'il en sort).</summary>
        public (double X, double Y) ToView(double u, double v) => ((u - U0) / Size, (v - V0) / Size);

        /// <summary>Le point de la carte est-il dans la vue ?</summary>
        public bool Shows(double u, double v)
        {
            (double x, double y) = ToView(u, v);
            return x >= 0 && x <= 1 && y >= 0 && y <= 1;
        }

        /// <summary>Point de la carte sous une place de la vue (0 à 1 dans la vue).</summary>
        public (double U, double V) FromView(double x, double y) => (U0 + x * Size, V0 + y * Size);

        /// <summary>
        /// Coins (en coordonnées de carte) de la zone découverte de <paramref name="cells"/> sur <paramref name="map"/>, ou des NaN si rien n'est
        /// découvert (ou sans brouillard).
        /// </summary>
        public static (double MinU, double MinV, double MaxU, double MaxV) Explored(ExploredCells? cells, AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            if (cells is null || cells.Count == 0) return (double.NaN, double.NaN, double.NaN, double.NaN);
            RegionGrid g = cells.Grid;
            int c0 = int.MaxValue, r0 = int.MaxValue, c1 = -1, r1 = -1;
            for (int row = 0; row < g.Rows; row++)
                for (int column = 0; column < g.Columns; column++)
                {
                    if (!cells.IsSeen(column, row)) continue;
                    c0 = Math.Min(c0, column);
                    c1 = Math.Max(c1, column);
                    r0 = Math.Min(r0, row);
                    r1 = Math.Max(r1, row);
                }
            if (c1 < 0) return (double.NaN, double.NaN, double.NaN, double.NaN);
            double x0 = g.OriginX + (double)c0 * RegionGrid.CellMeters, x1 = g.OriginX + (double)(c1 + 1) * RegionGrid.CellMeters;
            double z0 = g.OriginZ + (double)r0 * RegionGrid.CellMeters, z1 = g.OriginZ + (double)(r1 + 1) * RegionGrid.CellMeters;
            (double u0, double v0) = map.ToMap(x0, z1);
            (double u1, double v1) = map.ToMap(x1, z0);
            return (Clamp01(Math.Min(u0, u1)), Clamp01(Math.Min(v0, v1)), Clamp01(Math.Max(u0, u1)), Clamp01(Math.Max(v0, v1)));
        }

        /// <summary>
        /// V2.99 (relecture indépendante de la PR #316 : à l'ouverture, la vue entourait la seule zone découverte, le Bourg à trouver hors de
        /// vue) : la zone (<paramref name="minU"/>, <paramref name="minV"/>) – (<paramref name="maxU"/>, <paramref name="maxV"/>) agrandie pour
        /// contenir le point (<paramref name="u"/>, <paramref name="v"/>), ramené dans la carte ; le point seul si la zone est vide (NaN). Un point
        /// qui n'est pas un nombre ne change rien.
        /// </summary>
        public static (double MinU, double MinV, double MaxU, double MaxV) Include(double minU, double minV, double maxU, double maxV, double u, double v)
        {
            if (double.IsNaN(u) || double.IsNaN(v) || double.IsInfinity(u) || double.IsInfinity(v)) return (minU, minV, maxU, maxV);
            u = Clamp01(u);
            v = Clamp01(v);
            if (double.IsNaN(minU) || double.IsNaN(minV) || double.IsNaN(maxU) || double.IsNaN(maxV)) return (u, v, u, v);
            return (Math.Min(minU, u), Math.Min(minV, v), Math.Max(maxU, u), Math.Max(maxV, v));
        }

        private double Bound(double x) => Math.Max(0, Math.Min(1 - Size, x));

        private static double Clamp01(double x) => Math.Max(0, Math.Min(1, x));
    }
}
