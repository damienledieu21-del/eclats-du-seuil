using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Seasons;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026 : le gué en crue est coupé quelques jours au printemps,
    /// <b>jamais le chemin</b> : le pont et le voyage rapide restent ouverts, aucune quête n'est bloquée) : règles pures de la crue des gués,
    /// sans état : un jour du monde est en crue d'après sa date réelle (fournie par l'hôte, comme les saisons ; sans date : jamais) et la
    /// pluie des jours du monde d'avant, recalculée de <see cref="WorldWeather"/> (même recalcul que le sol mouillé). Aucune horloge réelle,
    /// aucun tirage de plus : la même partie a toujours les mêmes crues. Valeurs proposées par Claude (seasons.json, schéma 4).
    /// </summary>
    public static class FloodRules
    {
        /// <summary>Points de pluie d'une tranche de 3 h : pluie fine 1, averse 2, orage 3 ; 0 sans pluie.</summary>
        public static int RainPoints(WeatherKind kind) => kind switch
        {
            WeatherKind.Drizzle => 1,
            WeatherKind.Shower => 2,
            WeatherKind.Storm => 3,
            _ => 0,
        };

        /// <summary>Pluie du jour du monde <paramref name="day"/> dans la zone <paramref name="zone"/> : somme des points de ses huit tranches (0 à 24 ; 0 avant le jour 0).</summary>
        public static int RainOf(string zone, long day)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (day < 0) return 0;
            WeatherDay d = WorldWeather.Day(zone, day);
            int sum = 0;
            for (int i = 0; i < WorldWeather.SlotsPerDay; i++) sum += RainPoints(d.Slot(i));
            return sum;
        }

        /// <summary>Pluie des <paramref name="days"/> jours du monde avant le jour <paramref name="day"/> (celui-ci exclu).</summary>
        public static int RainBefore(string zone, long day, int days)
        {
            if (days < 0) throw new ArgumentOutOfRangeException(nameof(days));
            int sum = 0;
            for (int k = 1; k <= days; k++) sum = checked(sum + RainOf(zone, day - k));
            return sum;
        }

        /// <summary>
        /// Le jour du monde <paramref name="day"/> est en crue : sa date réelle <paramref name="date"/> (null : l'hôte n'en a pas fourni, jamais
        /// de crue, option prudente comme pour les autres passages de saison) est dans la saison des crues, et la pluie des jours d'avant
        /// atteint le seuil de la crue.
        /// </summary>
        public static bool Flooded(SeasonFlood flood, string zone, long day, CivilDate? date)
        {
            if (flood is null) throw new ArgumentNullException(nameof(flood));
            if (!(date is CivilDate d) || day < 0 || !flood.Span.Contains(d)) return false;
            return RainBefore(zone, day, flood.RainDays) >= flood.RainNeeded;
        }

        /// <summary>Jours au plus qu'on remonte pour trouver le début d'un épisode de crue (borne de sûreté).</summary>
        public const int MaxEpisodeLookBack = 64;

        /// <summary>
        /// Relecture indépendante de la PR #409 : premier jour de l'épisode de crue qui contient le jour de crue <paramref name="floodDay"/> :
        /// deux jours de crue séparés de moins de <paramref name="gap"/> jours secs sont le même épisode (une crue intermittente ne laisse
        /// qu'une fois ses épaves). On remonte au plus <see cref="MaxEpisodeLookBack"/> jours. <paramref name="flooded"/> : le jour est-il en crue.
        /// </summary>
        public static long EpisodeStart(long floodDay, int gap, Func<long, bool> flooded)
        {
            if (flooded is null) throw new ArgumentNullException(nameof(flooded));
            if (gap < 1) throw new ArgumentOutOfRangeException(nameof(gap));
            long start = floodDay;
            int dry = 0;
            for (long d = floodDay - 1, k = 0; d >= 0 && k < MaxEpisodeLookBack; d--, k++)
            {
                if (flooded(d)) { start = d; dry = 0; }
                else if (++dry >= gap) break;
            }
            return start;
        }

        /// <summary>
        /// L'épave <paramref name="wreck"/> est sur la berge le jour <paramref name="day"/> : le jour n'est pas en crue, et une crue a eu lieu il y
        /// a au plus <see cref="FloodWreck.Days"/> jours. Rend le premier jour de son épisode (<see cref="EpisodeStart"/>, écart :
        /// <see cref="FloodWreck.Days"/>) : la clé de l'épave, une seule fouille par épisode.
        /// </summary>
        public static bool WreckThere(FloodWreck wreck, long day, Func<long, bool> flooded, out long episode)
        {
            if (wreck is null) throw new ArgumentNullException(nameof(wreck));
            if (flooded is null) throw new ArgumentNullException(nameof(flooded));
            episode = -1;
            if (day < 0 || flooded(day)) return false;
            for (int k = 1; k <= wreck.Days; k++)
            {
                long d = day - k;
                if (d < 0) return false;
                if (!flooded(d)) continue;
                episode = EpisodeStart(d, wreck.Days, flooded);
                return true;
            }
            return false;
        }

        /// <summary>Clé au registre du monde de l'épave <paramref name="wreck"/> fouillée après la crue finie le jour <paramref name="floodDay"/>.</summary>
        public static string WreckKey(string zone, long floodDay, string wreck)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (wreck is null) throw new ArgumentNullException(nameof(wreck));
            if (floodDay < 0) throw new ArgumentOutOfRangeException(nameof(floodDay));
            return zone + "/flood/" + floodDay.ToString(CultureInfo.InvariantCulture) + "/" + wreck;
        }

        /// <summary>
        /// Places libres quand un gué (une bande d'eau à quatre coins, en travers de la rivière) redevient un obstacle sous un joueur : de
        /// chaque côté de la bande, en face de lui, à 1 m au-delà de son rayon, la rive de son côté d'abord. Les deux longs bords de la
        /// bande sont ses rives (le gué suit la rivière). Déterministe (entiers, virgule fixe) ; vide si le joueur est loin de la bande.
        /// </summary>
        public static IReadOnlyList<GroundVector> BankSpots(IReadOnlyList<GroundVector> strip, GroundVector at, Fixed radius)
        {
            if (strip is null) throw new ArgumentNullException(nameof(strip));
            if (strip.Count != 4) return Array.Empty<GroundVector>();
            long cx = 0, cz = 0;
            for (int i = 0; i < 4; i++) { cx = checked(cx + strip[i].X.Raw); cz = checked(cz + strip[i].Z.Raw); }
            cx /= 4;
            cz /= 4;
            // Les deux longs bords : (0-1, 2-3) ou (1-2, 3-0).
            long Len2(int a, int b) => Planar.LengthSquared(checked(strip[b].X.Raw - strip[a].X.Raw), checked(strip[b].Z.Raw - strip[a].Z.Raw));
            bool first = checked(Len2(0, 1) + Len2(2, 3)) >= checked(Len2(1, 2) + Len2(3, 0));
            (int A, int B)[] edges = first ? new[] { (0, 1), (2, 3) } : new[] { (1, 2), (3, 0) };
            long margin = checked(radius.Raw + Fixed.Scale);
            var spots = new List<(GroundVector Spot, long Side)>();
            foreach ((int a, int b) in edges)
            {
                long mx = checked((strip[a].X.Raw + strip[b].X.Raw) / 2), mz = checked((strip[a].Z.Raw + strip[b].Z.Raw) / 2);
                long nx = checked(mx - cx), nz = checked(mz - cz);
                long w = IntMath.Sqrt(Planar.LengthSquared(nx, nz));
                if (w <= 0) continue;
                long px = checked(at.X.Raw - cx), pz = checked(at.Z.Raw - cz);
                long s = checked(px * nx + pz * nz) / w;   // place du joueur le long de la normale de ce bord (0 au milieu de la bande)
                if (Math.Abs(s) > checked(w + margin + 4 * Fixed.Scale)) return Array.Empty<GroundVector>();   // loin de la bande
                long move = checked(w - s + margin);
                spots.Add((GroundVector.FromRaw(checked(at.X.Raw + nx * move / w), checked(at.Z.Raw + nz * move / w)), s));
            }
            if (spots.Count != 2) return Array.Empty<GroundVector>();
            // La rive du côté du joueur d'abord (à égalité, le premier bord : ordre fixe).
            return spots[0].Side >= spots[1].Side ? new[] { spots[0].Spot, spots[1].Spot } : new[] { spots[1].Spot, spots[0].Spot };
        }
    }
}
