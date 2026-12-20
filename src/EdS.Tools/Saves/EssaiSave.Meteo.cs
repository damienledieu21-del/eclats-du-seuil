using System.Globalization;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026) : lieux d'essai de la foudre, de la crue et de l'incendie.
    /// « orage » : devant le Fils de l'Orage, aux pierres levées, un jour d'orage où il vient (comme les rares nommées). « crue » : au gué de
    /// la vallée, un jour du monde où la pluie des trois jours d'avant fait déborder les gués. « incendie » : au puits de la ferme, trois minutes
    /// du monde avant que le feu prenne au champ. La crue (printemps) et l'incendie (été) suivent la DATE RÉELLE : la fabrication juge la partie
    /// avec un jour de printemps ou d'été (<see cref="SpringProbe"/>, <see cref="SummerProbe"/>) ; dans Unity, le menu « Essais → Météo » donne
    /// la même date d'essai. Outil seulement : aucune règle ni donnée ne change.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string StormPlace = "orage", FloodPlace = "crue", FirePlace = "incendie";

        /// <summary>La rare nommée du lieu « orage » : le Fils de l'Orage.</summary>
        public const string StormRare = "fils_orage";

        /// <summary>V3.24.5 : instant de printemps (15 avril 2027, midi à Paris) où la fabrication juge la crue.</summary>
        public static readonly long SpringProbe = ParisToUtc(new DateTime(2027, 4, 15, 12, 0, 0));

        /// <summary>V3.24.5 : instant d'été (15 juillet 2027, midi à Paris) où la fabrication juge l'incendie.</summary>
        public static readonly long SummerProbe = ParisToUtc(new DateTime(2027, 7, 15, 12, 0, 0));

        /// <summary>Minutes du monde entre le départ de la partie et le feu (le lieu « incendie »).</summary>
        public const int FireLeadMinutes = 3;

        /// <summary>Le puits de la ferme, au bord du champ qui brûle (donnée de la zone, vérifiée par les tests).</summary>
        public const double FarmWellX = -62, FarmWellZ = -42;

        internal static IEnumerable<EssaiPlace> MeteoPlaces() => new[]
        {
            new EssaiPlace(StormPlace, AdventureSession.ZoneId, "place_du_village",
                "aux pierres levées, à 18 m du Fils de l'Orage, un jour d'orage où la foudre le réveille (la pierre de l'orage ne se lit qu'à l'éclair)",
                Condition: "l'orage vient du temps du monde (calculé par la fabrication) ; le Fils de l'Orage s'en va avec l'orage, sauf s'il se bat"),
            new EssaiPlace(FloodPlace, AdventureSession.ZoneId, "gue_de_la_vallee",
                "au gué de la vallée (sud), un jour de crue : le gué est coupé, le pont suspendu et le voyage rapide restent ouverts ; le lendemain de la crue, des épaves sur les berges",
                Condition: "la crue ne vient qu'au PRINTEMPS (1er mars au 31 mai), d'après la DATE RÉELLE : dans Unity, menu « Éclats du Seuil → Essais → Météo → Printemps » ; jour et heure du monde réglés par la fabrication"),
            new EssaiPlace(FirePlace, AdventureSession.ZoneId, "ferme_des_champs",
                "au puits de la ferme, trois minutes du monde (environ 22 s) avant que le blé prenne feu : F au puits (seau), F sur une case en feu (l'eau), F sur le blé voisin (faucher)",
                new EssaiTarget("puits de la ferme", FarmWellX, FarmWellZ, 3),
                Condition: "l'incendie ne vient qu'en ÉTÉ (21 juin au 22 septembre), d'après la DATE RÉELLE : dans Unity, menu « Éclats du Seuil → Essais → Météo → Été » ; jour et heure du monde réglés par la fabrication"),
        };

        /// <summary>Ce que la fabrication a calculé pour la crue ou l'incendie : le tick du monde et le moment lisible.</summary>
        internal sealed class MeteoPlan
        {
            public long Tick;
            public long Day;
            public string Moment = "";
        }

        /// <summary>
        /// Le premier jour du monde (à partir du jour de la sauvegarde d'essai, sur 400 jours) en crue d'après la pluie des jours d'avant ; la
        /// partie part à 10 h de ce jour. Sans crue dans le contenu saisonnier : message.
        /// </summary>
        internal static MeteoPlan PlanFlood(SeasonBook? book)
        {
            if (book?.Flood is not SeasonFlood flood) throw new InvalidOperationException("Aucune crue dans le contenu saisonnier (seasons.json en version 4).");
            for (long day = WorldDay; day < WorldDay + 400; day++)
            {
                int rain = FloodRules.RainBefore(AdventureSession.ZoneId, day, flood.RainDays);
                if (rain < flood.RainNeeded) continue;
                return new MeteoPlan
                {
                    Tick = TickAt((int)day, 10 * 60), Day = day,
                    Moment = string.Format(CultureInfo.InvariantCulture, "jour {0}, 10 h du monde ; pluie des {1} jours d'avant : {2} (seuil {3})", day + 1, flood.RainDays, rain, flood.RainNeeded),
                };
            }
            throw new InvalidOperationException("Aucun jour de crue sur 400 jours du monde.");
        }

        /// <summary>
        /// La première occurrence de l'incendie de la zone (à partir du jour de la sauvegarde d'essai, sur 400 jours) ; la partie part
        /// <see cref="FireLeadMinutes"/> minutes du monde avant son départ. Sans incendie dans la zone : message.
        /// </summary>
        internal static MeteoPlan PlanFire(ZoneDefinition zone)
        {
            WorldEventDefinition e = zone.Events.FirstOrDefault(x => x.Kind == WorldEventKind.Fire) ?? throw new InvalidOperationException($"Aucun incendie dans la zone {zone.Id}.");
            for (long window = WorldDay / e.EveryDays; window < (WorldDay + 400) / e.EveryDays; window++)
            {
                if (!(WorldEventSchedule.InWindow(zone.Id, zone.Id, e, window) is EventOccurrence o) || o.Day < WorldDay) continue;
                long minute = o.StartAt - FireLeadMinutes;
                return new MeteoPlan
                {
                    Tick = TickAt((int)(minute / 1440), (int)(minute % 1440)), Day = o.Day,
                    Moment = string.Format(CultureInfo.InvariantCulture, "jour {0}, feu à {1:00} h {2:00} du monde (variante « {3} »)", o.Day + 1, o.StartAt % 1440 / 60, o.StartAt % 60, o.Group.Id),
                };
            }
            throw new InvalidOperationException("Aucun incendie sur 400 jours du monde.");
        }

        /// <summary>La partie rechargée au printemps : les deux gués sont en crue, fermés ; sinon la fabrication s'arrête.</summary>
        internal static IEnumerable<string> FloodCheck(AdventureSession a, MeteoPlan plan)
        {
            a.Advance(0.1);
            if (!a.World.Flooded || !a.World.FordFlooded("gue_vallee_sud") || !a.World.FordFlooded("gue_vallee_nord"))
                throw new InvalidOperationException($"Les gués ne sont pas en crue dans la partie rechargée ({plan.Moment}).");
            return new[] { $"Crue : gués de la vallée EN CRUE ({plan.Moment}), avec une date de printemps ; le pont suspendu et le voyage rapide restent ouverts" };
        }

        /// <summary>La partie rechargée en été, jouée jusqu'au feu (30 s au plus) : le champ brûle ; sinon la fabrication s'arrête.</summary>
        internal static IEnumerable<string> FireCheck(AdventureSession a, MeteoPlan plan)
        {
            for (int i = 0; i < 600 && a.World.FieldFireNow is null; i++) a.Advance(0.05);
            if (a.World.FieldFireNow is null) throw new InvalidOperationException($"Le feu n'a pas pris dans la partie rechargée ({plan.Moment}).");
            return new[] { $"Incendie : le blé brûle ({plan.Moment}), avec une date d'été ; puits de la ferme à {FarmWellX.ToString(CultureInfo.InvariantCulture)} ; {FarmWellZ.ToString(CultureInfo.InvariantCulture)}" };
        }
    }
}
