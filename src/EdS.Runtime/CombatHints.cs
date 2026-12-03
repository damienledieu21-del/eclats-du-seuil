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
        /// « trop loin (4,2 m ; portée 2,5 m) : approche-toi » si l'écart entre les bords de <paramref name="me"/> et de <paramref name="target"/>
        /// dépasse la portée de <paramref name="skill"/> ; null sinon, ou sans position, sans portée ou sans cible. Relecture indépendante :
        /// seulement pour une compétence sur un ennemi désigné (pour les autres, la portée est un rayon autour du lanceur, ou la cible n'est pas
        /// l'ennemi choisi : un refus n'y voudrait pas dire « trop loin »).
        /// </summary>
        public static string? TooFar(CombatantView? me, CombatantView? target, SkillDefinition? skill)
        {
            SkillCombatDefinition? combat = skill?.Combat;
            if (combat is null || combat.Targeting != SkillTargeting.Enemy || combat.Range is null) return null;
            if (me?.Position is null || target?.Position is null) return null;
            return TooFar(Meters(me.Position.Value.X), Meters(me.Position.Value.Z), Meters(me.Radius), Meters(target.Position.Value.X),
                Meters(target.Position.Value.Z), Meters(target.Radius), Meters(combat.Range));
        }

        /// <summary>
        /// Même règle sur des mesures en mètres : écart entre les bords (distance des centres moins les rayons) au-delà de la portée, à 5 cm
        /// près ; null sinon.
        /// </summary>
        public static string? TooFar(double meX, double meZ, double meRadius, double targetX, double targetZ, double targetRadius, double reach)
        {
            double dx = targetX - meX, dz = targetZ - meZ;
            double gap = Math.Sqrt(dx * dx + dz * dz) - meRadius - targetRadius;
            if (double.IsNaN(gap) || double.IsNaN(reach) || gap <= reach + 0.05) return null;
            // Virgule décimale à la française, sans dépendre des cultures installées (IL2CPP).
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "trop loin ({0:0.0} m ; portée {1:0.0} m) : approche-toi", gap, reach)
                .Replace('.', ',');
        }

        private static double Meters(Fixed? value) => value is null ? 0 : value.Value.Raw / (double)Fixed.Scale;
    }
}
