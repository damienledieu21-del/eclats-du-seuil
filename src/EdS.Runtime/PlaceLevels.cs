using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.16 (décision de Damien du 11 décembre 2026, défaut 19 de l'essai complet du 10 décembre) : le niveau affiché d'un lieu est son
    /// niveau de départ (« Village · niveau 1+ »), pas celui de ses créatures pour le personnage, qui s'ajustent toujours à lui. Rien sans
    /// réglage de niveau (un intérieur, une zone sans mélange).
    /// <para>
    /// Relecture indépendante de la PR #362 : <b>une seule règle</b>, celle des créatures. En un point, le niveau de départ est
    /// <see cref="ZoneDefinition.MinLevelAt"/> : le plus haut des lieux qui contiennent ce point (bandeau du lieu où se tient le héros, voyage
    /// rapide au point sûr). Pour un lieu entier (carte), c'est le plus bas de ces niveaux de départ sur son aire, là où il commence : le
    /// « + » se lit « à partir de ». Un lieu tout entier dans un lieu plus haut prend donc le niveau de celui-ci (les vergers du sud, 7, dans
    /// la plaine de l'est, 9 : « 9+ ») ; un lieu qu'un lieu plus haut ne couvre qu'en partie garde le sien (la bergerie des collines, 10,
    /// que les hautes collines, 17, mordent : « 10+ », et le bandeau dit « niveau 17+ » dans la partie mordue). La carte ne promet jamais un
    /// départ plus haut que ce que dit le bandeau dans le lieu.
    /// </para>
    /// </summary>
    public static class PlaceLevels
    {
        /// <summary>Niveau de départ au point <paramref name="at"/> de la zone, ou null si la zone n'a pas de réglage de niveau.</summary>
        public static int? StartAt(ZoneDefinition zone, GroundVector at) =>
            (zone ?? throw new ArgumentNullException(nameof(zone))).Scaling is null ? (int?)null : zone.MinLevelAt(at);

        /// <summary>
        /// Niveau de départ d'un lieu nommé (le plus bas de <see cref="StartAt"/> sur son aire), ou null si la zone n'a pas de réglage de
        /// niveau. Calcul exact : l'aire du lieu est découpée par les bords des lieux qui la touchent ; dans chaque case, les mêmes lieux
        /// contiennent tous les points, et le milieu de la case suffit.
        /// </summary>
        public static int? StartOf(ZoneDefinition zone, Place place)
        {
            if ((zone ?? throw new ArgumentNullException(nameof(zone))).Scaling is null) return null;
            if (place is null) throw new ArgumentNullException(nameof(place));
            var near = new List<Place>();
            foreach (Place q in zone.Places)
                if (q.Min.X <= place.Max.X && place.Min.X <= q.Max.X && q.Min.Z <= place.Max.Z && place.Min.Z <= q.Max.Z) near.Add(q);
            List<long> xs = Cuts(near, place.Min.X.Raw, place.Max.X.Raw, true), zs = Cuts(near, place.Min.Z.Raw, place.Max.Z.Raw, false);
            int best = int.MaxValue;
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < zs.Count; j++)
                {
                    var middle = new GroundVector(Fixed.FromRaw(xs[i] + (xs[i + 1] - xs[i]) / 2), Fixed.FromRaw(zs[j] + (zs[j + 1] - zs[j]) / 2));
                    // Même règle que MinLevelAt, sur les seuls lieux qui touchent celui-ci (les autres ne contiennent aucun de ses points).
                    int level = 1;
                    foreach (Place q in near) if (q.Contains(middle) && q.MinLevel > level) level = q.MinLevel;
                    if (level < best) best = level;
                }
            return best == int.MaxValue ? zone.MinLevelAt(place.Min) : best;
        }

        /// <summary>Bords des lieux <paramref name="near"/> dans [<paramref name="from"/>, <paramref name="to"/>], triés, sans doublon.</summary>
        private static List<long> Cuts(List<Place> near, long from, long to, bool alongX)
        {
            var cuts = new SortedSet<long> { from, to };
            foreach (Place q in near)
            {
                long a = alongX ? q.Min.X.Raw : q.Min.Z.Raw, b = alongX ? q.Max.X.Raw : q.Max.Z.Raw;
                if (a > from && a < to) cuts.Add(a);
                if (b > from && b < to) cuts.Add(b);
            }
            return new List<long>(cuts);
        }

        /// <summary>
        /// Le nom suivi du niveau de départ selon <paramref name="format"/> (texte des données, « {0} · niveau {1}+ ») ; le nom seul sans
        /// niveau.
        /// </summary>
        public static string Label(string format, string name, int? level) =>
            level is int l ? string.Format(CultureInfo.InvariantCulture, format ?? throw new ArgumentNullException(nameof(format)), name, l) : name;
    }
}
