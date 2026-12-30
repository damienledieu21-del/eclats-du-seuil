using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.1 : ce qui garnit les rives et les chemins d'une fenêtre : pierres et cailloux, racines, touffes et roseaux. Calculé pour cette fenêtre seule (les mêmes
    /// places que sur la carte entière, qui demandait plus d'une seconde), sur un fil de calcul. Sur un téléphone, les pierres du bord de l'eau seulement : le
    /// reste n'y est pas dessiné, il n'est donc pas calculé.
    /// </summary>
    public sealed class EdgeGarnish
    {
        private EdgeGarnish(IReadOnlyList<RiverStone> stones, IReadOnlyList<ShoreRoot> roots, IReadOnlyList<(double X, double Z, double Yaw, double Scale)> tufts,
            IReadOnlyList<(double X, double Z, double Yaw, double Scale)> reeds, ShoreLooks shore)
        {
            Stones = stones;
            Roots = roots;
            Tufts = tufts;
            Reeds = reeds;
            TuftFeet = tufts.Select(p => shore.Foot(p.X, p.Z)).ToList();
            ReedFeet = reeds.Select(p => shore.Foot(p.X, p.Z)).ToList();
        }

        public IReadOnlyList<RiverStone> Stones { get; }
        public IReadOnlyList<ShoreRoot> Roots { get; }
        public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Tufts { get; }
        public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Reeds { get; }

        /// <summary>De combien (m) descend le pied de chaque plante des mêmes rangs : sur la berge, ou sous l'eau.</summary>
        public IReadOnlyList<float> TuftFeet { get; }
        public IReadOnlyList<float> ReedFeet { get; }

        /// <summary>Le bord des eaux <paramref name="shore"/> et des chemins <paramref name="paths"/> de l'aire entière <paramref name="whole"/>, dans <paramref name="window"/>.</summary>
        public static EdgeGarnish For(AdventureMap whole, ShoreLooks shore, PathLooks paths, (double MinX, double MinZ, double MaxX, double MaxZ) window, DeviceTier tier)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            if (shore is null) throw new ArgumentNullException(nameof(shore));
            if (paths is null) throw new ArgumentNullException(nameof(paths));
            bool Here(double x, double z) => x > window.MinX && x < window.MaxX && z > window.MinZ && z < window.MaxZ;
            IEnumerable<RiverStone> stones = RiverDecor.Stones(whole, window).Concat(shore.Stones(whole, window));
            if (tier == DeviceTier.Phone)
                return new EdgeGarnish(stones.Where(s => Here(s.X, s.Z)).ToList(), Array.Empty<ShoreRoot>(), Array.Empty<(double, double, double, double)>(), Array.Empty<(double, double, double, double)>(), shore);
            return new EdgeGarnish(stones.Concat(paths.Stones(whole, window)).Where(s => Here(s.X, s.Z)).ToList(), shore.Roots(whole, window).Where(r => Here(r.X, r.Z)).ToList(),
                RiverDecor.Tufts(whole, window).Concat(shore.Tufts(whole, window)).Concat(paths.Tufts(whole, window)).Where(p => Here(p.X, p.Z)).ToList(),
                RiverDecor.Reeds(whole, window).Concat(shore.Reeds(whole, window)).Where(p => Here(p.X, p.Z)).ToList(), shore);
        }
    }
}
