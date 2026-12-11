using System;
using System.Globalization;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.16 (décision de Damien du 11 décembre 2026, défaut 19 de l'essai complet du 10 décembre) : le niveau affiché d'un lieu est son
    /// niveau de départ (« Village · niveau 1+ ») : le niveau minimal du lieu (<see cref="Place.MinLevel"/>, le plus haut des lieux qui
    /// contiennent le point), pas celui de ses créatures pour le personnage, qui s'ajustent toujours à lui. Même règle partout où le niveau
    /// d'un lieu s'affiche : bandeau du lieu, voyage rapide, carte. Rien sans réglage de niveau (un intérieur, une zone sans mélange).
    /// </summary>
    public static class PlaceLevels
    {
        /// <summary>Niveau de départ au point <paramref name="at"/> de la zone, ou null si la zone n'a pas de réglage de niveau.</summary>
        public static int? StartAt(ZoneDefinition zone, GroundVector at) =>
            (zone ?? throw new ArgumentNullException(nameof(zone))).Scaling is null ? (int?)null : zone.MinLevelAt(at);

        /// <summary>Niveau de départ d'un lieu nommé, ou null si la zone n'a pas de réglage de niveau.</summary>
        public static int? StartOf(ZoneDefinition zone, Place place) =>
            (zone ?? throw new ArgumentNullException(nameof(zone))).Scaling is null ? (int?)null : Math.Max(1, (place ?? throw new ArgumentNullException(nameof(place))).MinLevel);

        /// <summary>
        /// Le nom suivi du niveau de départ selon <paramref name="format"/> (texte des données, « {0} · niveau {1}+ ») ; le nom seul sans
        /// niveau.
        /// </summary>
        public static string Label(string format, string name, int? level) =>
            level is int l ? string.Format(CultureInfo.InvariantCulture, format ?? throw new ArgumentNullException(nameof(format)), name, l) : name;
    }
}
