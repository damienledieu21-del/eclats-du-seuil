using System;
using System.Globalization;
using EdS.Domain.Numerics;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// V3.23.26 (décision de Damien du 19 décembre 2026, « Vallons au max » : les Échos dans la brume) : règles pures et déterministes des
    /// Échos de la brume. La brume du matin (<see cref="WeatherKind.Mist"/>, environ de 4 h à 9 h 30 du monde) appartient à un seul jour du
    /// monde ; chaque Écho d'un volume de brume (contenu saisonnier, version 3) a sa chance une fois par jour, tirée par un <see cref="Pcg32"/>
    /// initialisé par l'empreinte FNV-1a de la clé du jour (<c>zone.vallons/brume/12/loup_echo_brume_lac1</c>), comme le stock des marchands
    /// et les rares : le même jour donne toujours le même tirage. Le taux est celui de la saison (retenu par Damien le 15 novembre 2026 :
    /// 40 % en automne, 15 % sinon), borné par le validateur à 50 % ; au plus <c>maxPerVolume</c> Échos par volume (le validateur l'exige).
    /// Aucune horloge réelle : le jour est celui du monde, la saison celle de la date fournie par l'hôte (ou du calendrier du jeu).
    /// </summary>
    public static class MistEchoes
    {
        /// <summary>Échelle du tirage : dix mille, celle de <see cref="Fixed"/> (un taux de 0,15 laisse passer 1 500 tirages sur 10 000).</summary>
        public const uint Scale = 10_000;

        /// <summary>Clé du jour <paramref name="day"/> de l'Écho <paramref name="creature"/> dans la zone <paramref name="zone"/>.</summary>
        public static string Key(string zone, long day, string creature)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (creature is null) throw new ArgumentNullException(nameof(creature));
            if (day < 0) throw new ArgumentOutOfRangeException(nameof(day));
            return zone + "/brume/" + day.ToString(CultureInfo.InvariantCulture) + "/" + creature;
        }

        /// <summary>Tirage du jour, de 0 à <see cref="Scale"/> − 1 (déterministe : même clé, même tirage).</summary>
        public static uint Roll(string zone, long day, string creature)
        {
            var random = new Pcg32(Loot.Fnv1a(Key(zone, day, creature)), Loot.Fnv1a("brume:" + creature));
            return random.NextBounded(Scale);
        }

        /// <summary>
        /// L'Écho vient ce jour-là au taux <paramref name="presence"/> (de 0 à 1 ; au-delà, borné). Un taux nul ou négatif : jamais.
        /// </summary>
        public static bool Comes(string zone, long day, string creature, Fixed presence)
        {
            if (presence <= Fixed.Zero) return false;
            long threshold = Math.Min(presence.Raw, Scale);
            return Roll(zone, day, creature) < (uint)threshold;
        }
    }
}
