using System.Globalization;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.23.26 (décision de Damien du 19 décembre 2026, « Vallons au max ») : lieux d'essai des Échos de la brume (« echos » : jour et heure
    /// du monde réglés pour qu'un Écho de la brume vienne, à la saison réelle de la fabrication) et du coffre des bergers sous la neige
    /// d'hiver (« coffre-bergers », un lieu fixe).
    /// </summary>
    public static partial class EssaiSave
    {
        public const string EchoPlace = "echos";

        public const string ShepherdsChestPlace = "coffre-bergers";

        /// <summary>Le coffre des bergers (trésor d'hiver de l'exploration), sa place dans les Vallons.</summary>
        public const string ShepherdsChest = "coffre_des_bergers";

        /// <summary>Ce que la fabrication a calculé pour un Écho de la brume : sa population, sa place, le tick du monde.</summary>
        internal sealed class EchoPlan
        {
            public string Creature = "";
            public string Volume = "";
            public GroundVector Target;
            public long Tick;
            public string Moment = "";
        }

        /// <summary>
        /// Le premier moment du monde (à partir du jour de la sauvegarde d'essai, par pas de 10 min, sur 400 jours) où la brume est là et où le
        /// tirage du jour fait venir un Écho de la brume au taux de la saison réelle de <paramref name="nowUtcSeconds"/> (les volumes dans
        /// l'ordre du contenu saisonnier) ; puis 10 min plus tard si la brume tient encore. Sans volumes de brume : message.
        /// </summary>
        internal static EchoPlan PlanEcho(SeasonBook? book, ZoneDefinition zone, long nowUtcSeconds)
        {
            if (book is null || book.MistVolumes.Count == 0) throw new InvalidOperationException("Aucun volume de brume dans le contenu saisonnier (seasons.json en version 3).");
            Season season = SeasonCalendar.AtUtc(nowUtcSeconds).Season;
            Fixed presence = book.MistEchoPresence(season);
            var clock = new WorldClock(50);
            long start = TickAt(WorldDay, WorldMinute);
            long step = checked(10 * clock.DayLengthMs / WorldClock.MinutesPerDay / clock.TickMilliseconds);
            for (long tick = start; tick < checked(start + 400 * clock.DayLengthMs / clock.TickMilliseconds); tick += step)
            {
                WorldTime time = clock.At(tick);
                if (WorldWeather.At(AdventureSession.ZoneId, time).Kind != WeatherKind.Mist) continue;
                foreach (MistVolume v in book.MistVolumes)
                    foreach (string creature in v.Creatures)
                    {
                        if (!MistEchoes.Comes(zone.Id, time.Day, creature, presence)) continue;
                        CombatantSetup setup = zone.Setup.Combatants.FirstOrDefault(c => c.Id == creature)
                            ?? throw new InvalidOperationException($"Écho {creature} absent de la zone {zone.Id}.");
                        GroundVector target = setup.Placement?.Position ?? throw new InvalidOperationException($"Écho {creature} sans place.");
                        long later = checked(tick + step);
                        WorldTime t2 = clock.At(later);
                        long chosen = WorldWeather.At(AdventureSession.ZoneId, t2).Kind == WeatherKind.Mist && t2.Day == time.Day ? later : tick;
                        WorldTime c = clock.At(chosen);
                        return new EchoPlan
                        {
                            Creature = creature, Volume = v.Id, Target = target, Tick = chosen,
                            Moment = string.Format(CultureInfo.InvariantCulture, "jour {0}, {1:00} h {2:00} du monde, brume ; saison {3}, taux {4} ; volume « {5} »",
                                c.Day + 1, c.Minute / 60, c.Minute % 60, SeasonCalendar.Id(season), presence, v.Id),
                        };
                    }
            }
            throw new InvalidOperationException("Aucun matin de brume, sur 400 jours, où un Écho de la brume vient.");
        }

        /// <summary>L'Écho <paramref name="creature"/> est là, vivant, dans le moteur de la partie chargée.</summary>
        internal static bool EchoPresent(AdventureSession a, string creature)
        {
            CombatEngine engine = a.World.Zone.Engine;
            return engine.CombatantIds.Any(c => c.StartsWith(creature, StringComparison.Ordinal) && engine.PresenceOf(c) is { IsPresent: true, IsDead: false });
        }

        /// <summary>La partie rechargée (date réelle de la fabrication) jouée 10 s au plus : l'Écho doit être là (il vient dès qu'il est voulu).</summary>
        internal static IEnumerable<string> EchoCheck(AdventureSession a, EchoPlan plan)
        {
            for (int i = 0; i < 200 && !EchoPresent(a, plan.Creature); i++) a.Advance(0.05);
            if (!EchoPresent(a, plan.Creature))
                throw new InvalidOperationException($"L'Écho de la brume « {plan.Creature} » n'est pas venu dans la partie rechargée ({plan.Moment}).");
            return new[] { $"Écho de la brume « {plan.Creature} » : présent ({plan.Moment}) ; la saison suit la date réelle : rejouer la partie la même saison" };
        }
    }
}
