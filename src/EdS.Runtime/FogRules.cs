using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.94 (essai joué du 2 décembre 2026, défaut 23 : terres corrompues tout en gris-blanc, ni héros ni décor) : distances de la brume
    /// linéaire du dehors. La brume froide d'une cicatrice du Seuil, celle du temps (brume du matin, pluie) et celle d'une fête rapprochent la
    /// fin de la brume ; son début, reculé jusqu'à 35 % de la distance de vue (V2.27), pouvait alors passer derrière sa fin : une brume
    /// linéaire inversée couvre tout l'écran. Le début reste toujours avant la fin. Affichage seulement.
    /// </summary>
    public static class FogRules
    {
        /// <summary>Fin de la brume la plus proche (m) : on voit toujours autour de soi.</summary>
        public const double NearestEnd = 9.0;

        /// <summary>Le début de la brume ne dépasse jamais cette part de sa fin.</summary>
        public const double StartShareOfEnd = 0.6;

        /// <summary>Part de la fin de la brume gardée au cœur d'une cicatrice (sous-lot V2.6 : brume froide plus proche).</summary>
        public const double ScarEnd = 0.3;

        /// <summary>
        /// Début et fin (m) de la brume : <paramref name="start"/> et <paramref name="end"/> du catalogue (déjà reculés à la distance de vue),
        /// facteurs du temps (<paramref name="weatherStart"/>, <paramref name="weatherEnd"/>), de la fête (<paramref name="feastEnd"/>) et
        /// part de cicatrice <paramref name="scar"/> (0 à 1). Toujours 0 ≤ début &lt; fin.
        /// </summary>
        public static (double Start, double End) Range(double start, double end, double weatherStart, double weatherEnd, double feastEnd, double scar)
        {
            if (double.IsNaN(scar)) scar = 0;
            scar = Math.Max(0, Math.Min(1, scar));
            double far = Math.Max(NearestEnd, end * weatherEnd * feastEnd * (1 + (ScarEnd - 1) * scar));
            if (double.IsNaN(far) || double.IsInfinity(far)) far = NearestEnd;
            double near = start * weatherStart;
            if (double.IsNaN(near) || near < 0) near = 0;
            return (Math.Min(near, far * StartShareOfEnd), far);
        }
    }
}
