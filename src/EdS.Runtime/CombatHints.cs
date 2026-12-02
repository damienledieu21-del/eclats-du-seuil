using System;
using EdS.Domain.Builds;
using EdS.Domain.Numerics;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.95 (essai joué du 2 décembre 2026, défaut 14 : « Refusé » sans explication quand la cible est hors de portée) : raison probable
    /// d'un refus du moteur, pour l'affichage seulement. Les commandes envoyées ne changent pas (le moteur reste seul juge ; solo et réseau
    /// envoient les mêmes commandes).
    /// </summary>
    public static class CombatHints
    {
        /// <summary>
        /// « trop loin (4,2 m ; portée 2,5 m) » si l'écart entre les bords de <paramref name="me"/> et de <paramref name="target"/> dépasse la
        /// portée de <paramref name="skill"/> ; null sinon, ou sans position, sans portée ou sans cible.
        /// </summary>
        public static string? TooFar(CombatantView? me, CombatantView? target, SkillDefinition? skill)
        {
            Fixed? range = skill?.Combat?.Range;
            if (me?.Position is null || target?.Position is null || range is null) return null;
            double dx = Meters(target.Position.Value.X) - Meters(me.Position.Value.X), dz = Meters(target.Position.Value.Z) - Meters(me.Position.Value.Z);
            double gap = Math.Sqrt(dx * dx + dz * dz) - Meters(me.Radius) - Meters(target.Radius);
            double reach = Meters(range);
            if (double.IsNaN(gap) || gap <= reach + 0.05) return null;
            // Virgule décimale à la française, sans dépendre des cultures installées (IL2CPP).
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "trop loin ({0:0.0} m ; portée {1:0.0} m) : approche-toi", gap, reach).Replace('.', ',');
        }

        private static double Meters(Fixed? value) => value is null ? 0 : value.Value.Raw / (double)Fixed.Scale;
    }
}
