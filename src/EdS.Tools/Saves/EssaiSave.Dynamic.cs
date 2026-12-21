using System.Globalization;
using EdS.Data.Characters;
using EdS.Data.Rares;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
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
    /// V3.23.14 (demandes du 17 décembre 2026) : lieux d'essai qui se calculent à la fabrication : le <b>Grand Solitaire</b> (« solitaire » :
    /// d'après l'heure réelle) et chaque <b>rare nommée</b> du tableau de chasse (« rare-&lt;id&gt; » : heure, jour et météo du monde réglés
    /// pour qu'elle soit là).
    /// </summary>
    public static partial class EssaiSave
    {
        public const string SolitairePlace = "solitaire";

        public const string RarePrefix = "rare-";

        /// <summary>Venue « proche » du Grand Solitaire : ses signes commencent dans moins de 15 min.</summary>
        public const long SolitaireSoonMs = 15 * 60_000;

        /// <summary>
        /// Distances voulues (m) au Grand Solitaire présent (il erre, il est annoncé ou il donne l'assaut) : environ 25 m, sous les 30 m où
        /// sa forme entre dans le moteur : le combat commence au chargement.
        /// </summary>
        public static readonly IReadOnlyList<double> SolitaireMeters = new[] { 25.0, 24, 26, 23, 27, 22, 28 };

        /// <summary>
        /// Distances (m) au point d'émergence pendant les signes (ou avant eux) : <b>au-delà de 30 m</b> (la garde du point d'émergence,
        /// <c>clearance</c>) : un joueur à moins de 30 m le fait apparaître ailleurs (règle de <c>WorldBossEvent.Settle</c>).
        /// </summary>
        public static readonly IReadOnlyList<double> SolitaireSignsMeters = new[] { 32.0, 33, 34, 35, 36, 38 };

        /// <summary>Distance (m) en deçà de laquelle une créature hostile gêne la place de départ (combat avec d'autres créatures).</summary>
        public const double CreatureClearMeters = 15;

        /// <summary>Distances voulues (m) à une rare nommée : hors de sa portée d'attaque, face à elle.</summary>
        public static readonly IReadOnlyList<double> RareMeters = new[] { 18.0, 16, 20, 14, 22, 12 };

        /// <summary>Les rares nommées du tableau de chasse (catalogue <c>rares.json</c>), dans l'ordre du catalogue.</summary>
        /// <remarks>Propriété (pas un champ) : <see cref="Places"/>, dans l'autre fichier de la classe, la lit à son initialisation.</remarks>
        public static IReadOnlyList<string> RareIds => new[]
        {
            "croc_d_argent", "grand_groin", "mere_ronce", "givre_crin", "la_couleuvre", "tranche_vigne", "dame_grise", "brise_roc", "l_affame",
            "chat_huant", "gueule_de_cendre", "heraut_sans_visage", "dent_de_fer", "braise_vive", "tisseuse",
            "brisaille",   // V3.24.2 : le lieutenant de Mâchefer (la piste des feux de la crête)
            "fils_orage",   // V3.24.5 : l'écho que la foudre réveille aux pierres levées
        };

        /// <summary>Lieu « Le procès de Mâchefer » à une étape donnée (quête en cours, suivie ; marché accepté sauf <paramref name="withoutDeal"/>).</summary>
        private static EssaiPlace Proces(string id, string safePoint, string label, EssaiTarget target, string step, bool withoutDeal = false, int? minute = null) =>
            new EssaiPlace(id, AdventureSession.ZoneId, safePoint, label, target, Minute: minute, ActiveQuest: ProcesQuest, ActiveStep: step,
                AlsoFacts: new[] { withoutDeal ? "fact.v323.machefer.sans_marche" : "fact.v323.machefer.marche" });

        /// <summary>V3.23.14 : lieux des étapes du procès de Mâchefer, après le marché.</summary>
        internal static IEnumerable<EssaiPlace> ProcesPlaces() => new[]
        {
            Proces("proces-thibaut", "hameau_de_la_carriere", "aux rochers au sud du camp, devant Thibaut (la pierre fendue où il monte la garde) : « Le procès de Mâchefer » à l'étape « cache », marché accepté",
                new EssaiTarget("Thibaut (guet)", 118, 56, 3), "cache"),
            Proces("proces-doyen", "hameau_de_la_carriere", "au hameau, devant maître Josse (le doyen) : étape « bourse », la bourse des fermes et la lettre au sceau en sac",
                new EssaiTarget("maître Josse (le doyen)", 84, -36, 3), "bourse", minute: 6 * 60 + 10),
            Proces("proces-capitaine", "place_du_village", "au poste du capitaine : étape « lettre », la lettre au sceau en sac (la bourse rendue)",
                new EssaiTarget("capitaine Bérenger", -2, -8, 3), "lettre"),
            Proces("proces-verdict", "place_du_village", "au poste du capitaine : étape « verdict », marché accepté (tenir parole : l'exil, ou le faire juger : la carrière)",
                new EssaiTarget("capitaine Bérenger", -2, -8, 3), "verdict"),
            Proces("proces-verdict-sans", "place_du_village", "au poste du capitaine : étape « verdict », marché refusé (la carrière)",
                new EssaiTarget("capitaine Bérenger", -2, -8, 3), "verdict", withoutDeal: true),
        };

        /// <summary>V3.24.2 : le procès de Mâchefer fini, au verdict donné (marché accepté sauf la carrière sans marché).</summary>
        private static IReadOnlyList<string> Verdict(string verdict) => verdict == "carriere"
            ? new[] { "fact.v323.machefer.parle", "fact.v323.machefer.sans_marche", "fact.v323.machefer.carriere", "fact.v323.machefer.verdict" }
            : new[] { "fact.v323.machefer.parle", "fact.v323.machefer.marche", "fact.v323.machefer." + verdict, "fact.v323.machefer.verdict" };

        /// <summary>
        /// V3.24.2 (« les Vallons se souviennent de toi ») : le panneau de la chronique sur la place du Bourg, et un lieu après chaque verdict du
        /// procès : l'exil (la tour du hameau debout, son guetteur), le parjure et la carrière (maître Josse offre « La revanche de la bande »).
        /// </summary>
        internal static IEnumerable<EssaiPlace> SouvenirsPlaces() => new[]
        {
            new EssaiPlace("chronique", AdventureSession.ZoneId, "place_du_bourg",
                "place du Bourg, devant le panneau de la chronique (F : la lire) ; procès fini à l'exil, les exploits des chapitres 1 à 4 déjà dans la chronique (sans jour : « avant que l'on tienne la chronique »)",
                new EssaiTarget("panneau de la chronique", -1099.5, -36.5, 3), AlsoDone: new[] { ProcesQuest }, AlsoFacts: Verdict("exil")),
            new EssaiPlace("tour-du-hameau", AdventureSession.ZoneId, "hameau_de_la_carriere",
                "au bord de la route d'Ambre, devant Gilles le guetteur et la tour du hameau, debout (procès fini à l'exil)",
                new EssaiTarget("Gilles, le guetteur du hameau", 131, -25, 3), AlsoDone: new[] { ProcesQuest }, AlsoFacts: Verdict("exil"), Rebuilt: new[] { "tour_du_hameau" }),
            new EssaiPlace("revanche-parjure", AdventureSession.ZoneId, "hameau_de_la_carriere",
                "au hameau, devant maître Josse : procès fini au verdict « parjure » (marché puis jugé) : il offre « La revanche de la bande » ; feux de la bande sur la crête au nord-est",
                new EssaiTarget("maître Josse (le doyen)", 84, -36, 3), Minute: 6 * 60 + 10, AlsoDone: new[] { ProcesQuest }, AlsoFacts: Verdict("parjure")),
            new EssaiPlace("revanche-carriere", AdventureSession.ZoneId, "hameau_de_la_carriere",
                "au hameau, devant maître Josse : procès fini au verdict « carrière » (sans marché) : il offre « La revanche de la bande »",
                new EssaiTarget("maître Josse (le doyen)", 84, -36, 3), Minute: 6 * 60 + 10, AlsoDone: new[] { ProcesQuest }, AlsoFacts: Verdict("carriere")),
        };

        /// <summary>V3.23.14 : le Grand Solitaire et les rares nommées (cible, point sûr et heure du monde calculés à la fabrication).</summary>
        internal static IEnumerable<EssaiPlace> DynamicPlaces() =>
            new[] { new EssaiPlace(SolitairePlace, AdventureSession.ZoneId, "place_du_village",
                "à environ 25 m du Grand Solitaire, face à lui, d'après l'heure réelle de la fabrication (pendant les signes : à 32 m de son point d'émergence)") }
            .Concat(RareIds.Select(r => new EssaiPlace(RarePrefix + r, AdventureSession.ZoneId, "place_du_village",
                $"devant la rare nommée « {r} » (à 18 m), à une heure, un jour et une météo du monde où elle vient")))
            // V3.23.26 : un Écho de la brume, un matin de brume où il vient (saison réelle).
            .Concat(new[] { new EssaiPlace(EchoPlace, AdventureSession.ZoneId, "place_du_village",
                "à 18 m d'un Écho de la brume, un matin de brume où le tirage du jour le fait venir, à la saison réelle de la fabrication",
                Condition: "le taux suit la saison de la DATE RÉELLE (40 % en automne, 15 % sinon) : rejouer la partie la même saison ; la brume se lève vers 9 h 30 du monde (l'Écho s'en va au calme)") });

        /// <summary>Lieu calculé à la fabrication (sa cible et son point sûr ne sont pas connus d'avance).</summary>
        public static bool IsDynamic(string place) => place == SolitairePlace || place == EchoPlace || place == StormPlace || place.StartsWith(RarePrefix, StringComparison.Ordinal);

        // --- Grand Solitaire -----------------------------------------------------------------------------------------------------

        /// <summary>Ce que la fabrication a calculé pour le Grand Solitaire.</summary>
        internal sealed class SolitairePlan
        {
            public WorldBossDefinition Boss = null!;
            public WorldBossOccurrence Occurrence;
            public long NowMs, EvalMs;
            public WorldBossStage Stage;
            public GroundVector Target;
            public string Site = "";
            public bool Signs => Stage == WorldBossStage.Signs;
        }

        /// <summary>
        /// La venue du Grand Solitaire en cours (ou dont les signes commencent dans moins de 15 min) à l'instant <paramref name="nowMs"/>, et
        /// sa place à cet instant (sans joueur : la place de départ est ensuite choisie pour ne rien y changer). Aucune : message avec la
        /// prochaine venue (<see cref="InvalidOperationException"/>).
        /// </summary>
        internal static SolitairePlan PlanSolitaire(WorldBossDefinition boss, long nowMs)
        {
            long window = WorldBossSchedule.WindowOf(boss, nowMs);
            for (long w = Math.Max(0, window - 1); w < window + 10_000; w++)
            {
                if (!(WorldBossSchedule.InWindow(boss, w) is WorldBossOccurrence occ)) continue;
                if (checked(occ.SignsStartMs + WorldBossSchedule.LongestMs(boss)) <= nowMs) continue;
                if (occ.SignsStartMs - nowMs > SolitaireSoonMs)
                    throw new InvalidOperationException($"Aucune venue du Grand Solitaire en cours ni proche (moins de 15 min) le {ParisText(nowMs)}. "
                        + $"Prochaine : signes {ParisText(occ.SignsStartMs)}, apparition {ParisText(occ.SignsStartMs + boss.SignsMs)} ; relancer la commande "
                        + $"à partir de {ParisText(occ.SignsStartMs - SolitaireSoonMs)} (eds essai-sauvegarde --solitaire : les suivantes).");
                long eval = Math.Max(nowMs, occ.SignsStartMs);
                (WorldBossStage stage, GroundVector at, string site) = Simulate(boss, occ, eval, Array.Empty<GroundVector>());
                if (stage == WorldBossStage.Gone || stage == WorldBossStage.Victorious || stage == WorldBossStage.Defeated) continue;   // il s'en va : la suivante
                return new SolitairePlan { Boss = boss, Occurrence = occ, NowMs = nowMs, EvalMs = eval, Stage = stage, Target = at, Site = site };
            }
            throw new InvalidOperationException("Aucune venue du Grand Solitaire trouvée.");
        }

        /// <summary>
        /// Le même calcul que le jeu (<c>WorldSession.StepWorldBosses</c>) : l'occurrence naît avec les places des joueurs et avance jusqu'à
        /// <paramref name="atMs"/> ; sa place (le point d'émergence pendant les signes) et son étape.
        /// </summary>
        internal static (WorldBossStage Stage, GroundVector At, string Site) Simulate(WorldBossDefinition boss, WorldBossOccurrence occ, long atMs,
            IReadOnlyList<GroundVector> players)
        {
            var e = new WorldBossEvent(boss, WorldBossMemory.None, occ, players, shared: false);
            e.SetPlayers(1);
            if (atMs > e.NowMs) e.Advance(atMs, players);
            return (e.Stage, e.Stage == WorldBossStage.Signs ? e.Site.Position : e.Position, e.Site.Id);
        }

        /// <summary>
        /// Places de départ possibles autour du Grand Solitaire, dans l'ordre (distances, puis seize directions, celles du côté du point sûr
        /// d'abord) : franchissables, vue dégagée jusqu'à son corps, et qui ne changent rien à sa venue (rejouée avec le héros là, comme le jeu :
        /// même étape, même place, même point d'émergence, aussi à l'apparition pendant les signes).
        /// </summary>
        internal static List<SavedResumePosition> SolitaireSpots(SolitairePlan plan, string safePoint, WorldSave save, ZoneDefinition zone,
            CharacterProgression progression, EdS.Data.Dungeons.DungeonBook? dungeons)
        {
            GroundVector target = plan.Target;
            SafePoint home = zone.SafePoints.First(p => p.Id == safePoint);
            long hx = checked(home.Position.X.Raw - target.X.Raw), hz = checked(home.Position.Z.Raw - target.Z.Raw);
            var open = new HashSet<string>(zone.Passages.Where(p => save.Consumed.Contains(zone.PassageKey(p.Id))).Select(p => p.Obstacle), StringComparer.Ordinal);
            var walls = new ObstacleIndex(zone.Setup.Space!.Obstacles.Where(o => !open.Contains(o.Id)).Select(o => new ConvexPolygon(o.Points)).ToArray());
            var order = Directions().Select((d, i) => (d, i)).OrderByDescending(x => checked(x.d.X * (hx / 10000) + x.d.Z * (hz / 10000))).ThenBy(x => x.i).Select(x => x.d).ToList();
            var expected = Simulate(plan.Boss, plan.Occurrence, plan.EvalMs, Array.Empty<GroundVector>());
            var expectedAppear = plan.Signs ? Simulate(plan.Boss, plan.Occurrence, plan.Occurrence.SignsStartMs + plan.Boss.SignsMs, Array.Empty<GroundVector>()) : default;
            long view = checked(plan.Boss.Radius.Raw + Fixed.Scale);
            var found = new List<SavedResumePosition>();
            foreach (double meters in plan.Signs ? SolitaireSignsMeters : SolitaireMeters)
            {
                long m = (long)Math.Round(meters * Fixed.Scale);
                foreach ((long dx, long dz) in order)
                {
                    var at = GroundVector.FromRaw(checked(target.X.Raw + dx * m / Fixed.Scale), checked(target.Z.Raw + dz * m / Fixed.Scale));
                    if (!WorldSession.ResumePlaceFree(save, zone, progression, at, AdventureSession.ZoneId, null, dungeons)) continue;
                    long stop = m - view;
                    var near = GroundVector.FromRaw(checked(at.X.Raw - dx * stop / Fixed.Scale), checked(at.Z.Raw - dz * stop / Fixed.Scale));
                    if (walls.AnyIntersectsSegment(at.X.Raw, at.Z.Raw, near.X.Raw, near.Z.Raw)) continue;
                    var players = new[] { at };
                    if (!Simulate(plan.Boss, plan.Occurrence, plan.EvalMs, players).Equals(expected)) continue;
                    if (plan.Signs && !Simulate(plan.Boss, plan.Occurrence, plan.Occurrence.SignsStartMs + plan.Boss.SignsMs, players).Equals(expectedAppear)) continue;
                    found.Add(new SavedResumePosition(at, SavedResumePosition.Toward(at, target)!.Value));
                }
            }
            if (found.Count == 0) throw new InvalidOperationException("Aucune place franchissable, à vue, autour du Grand Solitaire qui ne change pas sa venue.");
            return found;
        }

        /// <summary>Point sûr public des Vallons (découvert dans la sauvegarde d'essai, pas secret) le plus proche de <paramref name="at"/>.</summary>
        internal static string NearestSafePoint(ZoneDefinition zone, WorldSave save, GroundVector at) =>
            zone.SafePoints.Where(p => save.Consumed.Contains(zone.SafePointKey(p.Id)))
                .OrderBy(p => Planar.LengthSquared(checked(p.Position.X.Raw - at.X.Raw), checked(p.Position.Z.Raw - at.Z.Raw))).ThenBy(p => p.Id, StringComparer.Ordinal)
                .First().Id;

        /// <summary>
        /// Créatures hostiles vivantes du moteur d'une partie chargée (ni le héros, ni son équipe, ni un piège, ni une forme de boss du monde),
        /// à leur place : pour éviter un départ en combat avec elles.
        /// </summary>
        public static List<GroundVector> Hostiles(AdventureSession a)
        {
            CombatEngine engine = a.World.Zone.Engine;
            string hero = a.World.CombatantId;
            string team = engine.PresenceOf(hero).Team;
            var list = new List<GroundVector>();
            foreach (string id in engine.CombatantIds)
            {
                if (id == hero || a.World.IsWorldBossForm(id)) continue;
                CombatantPresence p = engine.PresenceOf(id);
                if (p.Team == team || p.IsDead || !p.IsPresent || EdS.Data.Dungeons.DungeonValidator.IsTrapTeam(p.Team) || !(p.Position is GroundVector at)) continue;
                list.Add(at);
            }
            return list;
        }

        /// <summary>La première place sans créature hostile à moins de <see cref="CreatureClearMeters"/> ; sinon celle qui en est le plus loin.</summary>
        internal static SavedResumePosition AwayFromCreatures(IReadOnlyList<SavedResumePosition> spots, IReadOnlyList<GroundVector> hostiles)
        {
            long clear = (long)(CreatureClearMeters * Fixed.Scale);
            long Nearest(SavedResumePosition s) => hostiles.Count == 0 ? long.MaxValue
                : hostiles.Min(h => Planar.LengthSquared(checked(h.X.Raw - s.At.X.Raw), checked(h.Z.Raw - s.At.Z.Raw)));
            return spots.FirstOrDefault(s => Nearest(s) >= checked(clear * clear)) ?? spots.OrderByDescending(Nearest).First();
        }

        // --- Rares nommées ---------------------------------------------------------------------------------------------------------

        /// <summary>Ce que la fabrication a calculé pour une rare nommée : zone, point sûr, place de la créature, tick du monde.</summary>
        internal sealed class RarePlan
        {
            public NamedRare Rare = null!;
            public ZoneDefinition Zone = null!;
            public string SafePoint = "";
            public GroundVector Target;
            public long Tick;
            public string Moment = "";
        }

        /// <summary>
        /// La rare <paramref name="id"/> : sa place (celle de sa créature dans la zone), le point sûr d'où partir, et le premier moment du
        /// monde (à partir du jour de la sauvegarde d'essai, par pas de 10 min, sur 400 jours) où ses conditions tiennent (moment de la journée,
        /// météo du monde, saison réelle de <paramref name="nowUtcSeconds"/>) et où l'occasion la tire. Ce qui manque (saison, faits, niveau,
        /// zone) : message (<see cref="InvalidOperationException"/>).
        /// </summary>
        internal static RarePlan PlanRare(string id, RaresBook book, IReadOnlyList<ZoneDefinition> zones, WorldSession world, long nowUtcSeconds)
        {
            NamedRare rare = book.Rares.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentException($"Rare « {id} » inconnue du catalogue.");
            ZoneDefinition zone = zones.FirstOrDefault(z => z.Id == rare.Zone)
                ?? throw new InvalidOperationException($"La zone {rare.Zone} de « {id} » n'est pas reliée aux Vallons dans les données.");
            var missing = new List<string>();
            int season = (int)SeasonCalendar.AtUtc(nowUtcSeconds).Season;
            if (!RareRules.InSeason(rare.When, season))
                missing.Add($"la saison : elle ne vient qu'en {string.Join(", ", rare.When.Seasons)} (saison réelle de la fabrication : {SeasonCalendar.Id((Season)season)}) ; la saison suit la date réelle, pas la sauvegarde");
            if (world.Level < rare.When.Level) missing.Add($"le niveau {rare.When.Level}");
            foreach (string f in rare.When.Facts.Where(f => !(world.Narrative?.Knows(f) ?? false))) missing.Add("le fait " + f);
            if (missing.Count > 0) throw new InvalidOperationException($"La rare « {id} » ne peut pas venir avec cette sauvegarde : il manque {string.Join(" ; ", missing)}.");
            CombatantSetup creature = zone.Setup.Combatants.FirstOrDefault(c => c.Id == rare.Creature)
                ?? throw new InvalidOperationException($"Créature {rare.Creature} absente de la zone {zone.Id}.");
            GroundVector target = creature.Placement?.Position ?? throw new InvalidOperationException($"Créature {rare.Creature} sans place.");
            var clock = new WorldClock(50);
            long start = TickAt(WorldDay, WorldMinute);
            long step = checked(10 * clock.DayLengthMs / WorldClock.MinutesPerDay / clock.TickMilliseconds);
            for (long tick = start; tick < checked(start + 400 * clock.DayLengthMs / clock.TickMilliseconds); tick += step)
            {
                WorldTime time = clock.At(tick);
                WeatherKind weather = WorldWeather.At(AdventureSession.ZoneId, time).Kind;
                if (!RareRules.Moment(rare.When, time.Phase, weather, season, zone.Sheltered)) continue;
                if (!RareRules.Rolls(zone.Id, RareRules.Occasion(time), rare)) continue;
                // Un peu après le début du moment (la rare met 10 s à venir après ses signes), s'il dure encore.
                long later = checked(tick + step);
                WorldTime t2 = clock.At(later);
                bool stays = RareRules.Moment(rare.When, t2.Phase, WorldWeather.At(AdventureSession.ZoneId, t2).Kind, season, zone.Sheltered)
                    && RareRules.Occasion(t2) == RareRules.Occasion(time);
                long chosen = stays ? later : tick;
                WorldTime c = clock.At(chosen);
                return new RarePlan
                {
                    Rare = rare, Zone = zone, Target = target, Tick = chosen,
                    SafePoint = zone.Id == AdventureSession.ZoneId ? "" : zone.Entry.Id,
                    Moment = $"jour {c.Day + 1}, {c.Minute / 60:00} h {c.Minute % 60:00} du monde ({Discoveries.PhaseId(c.Phase)}, météo {WorldWeather.At(AdventureSession.ZoneId, c).Kind})",
                };
            }
            throw new InvalidOperationException($"Aucun moment du monde, sur 400 jours, où « {id} » vient (conditions et tirage de l'occasion).");
        }

        /// <summary>Sauvegarde avec un autre tick du monde.</summary>
        internal static WorldSave WithTick(WorldSave s, long tick) => new WorldSave(s.Zone, tick, s.Sessions, s.Consumed, s.Character, s.Migrated, s.Sectors, s.Resume);

        /// <summary>La créature de la rare est là, vivante, dans le moteur de la partie chargée.</summary>
        internal static bool RarePresent(AdventureSession a, NamedRare rare)
        {
            CombatEngine engine = a.World.Zone.Engine;
            return engine.CombatantIds.Any(c => c.StartsWith(rare.Creature, StringComparison.Ordinal) && engine.PresenceOf(c) is { IsPresent: true, IsDead: false });
        }

        /// <summary>
        /// La partie rechargée à l'heure réelle de la fabrication, jouée 1 s : ce que le jeu fait du Grand Solitaire (étape, place, distance,
        /// combat engagé), et quand lancer la partie. Une venue qui ne se retrouve pas telle que calculée arrête la fabrication.
        /// </summary>
        internal static IEnumerable<string> SolitaireCheck(AdventureSession a, SolitairePlan plan, long nowUtcSeconds)
        {
            a.SetCivilTime(nowUtcSeconds);
            a.Advance(1);
            if (a.World.WorldBosses is null) throw new InvalidOperationException("Aucun boss du monde dans la partie rechargée.");
            WorldBossEvent? e = a.World.WorldBossEvents[0];
            GroundVector? hero = a.World.Zone.Engine.View(a.World.CombatantId).Position;
            var lines = new List<string>();
            string appear = ParisText(plan.Occurrence.SignsStartMs + plan.Boss.SignsMs);
            if (e is null)
            {
                if (plan.Occurrence.SignsStartMs <= plan.NowMs) throw new InvalidOperationException("Le Grand Solitaire n'est pas dans la partie rechargée.");
                lines.Add($"Grand Solitaire : PROCHE : signes à {ParisText(plan.Occurrence.SignsStartMs)}, apparition à {appear}, au point d'émergence {plan.Site} "
                    + $"({F2(plan.Target.X.Raw / 1e4)} ; {F2(plan.Target.Z.Raw / 1e4)}) ; le héros attend à plus de 30 m (sinon il émergerait ailleurs) ; jeu au premier plan");
                return lines;
            }
            GroundVector boss = e.Stage == WorldBossStage.Signs ? e.Site.Position : e.Position;
            double d = hero is GroundVector h ? Math.Sqrt(Planar.LengthSquared(checked(h.X.Raw - boss.X.Raw), checked(h.Z.Raw - boss.Z.Raw))) / 1e4 : double.NaN;
            if (e.Stage == WorldBossStage.Signs)
            {
                if (e.Site.Id != plan.Site) throw new InvalidOperationException($"Le point d'émergence rejoué ({e.Site.Id}) n'est pas celui calculé ({plan.Site}).");
                lines.Add($"Grand Solitaire : SIGNES en cours (vu le {ParisText(plan.NowMs)}), apparition à {appear} au point d'émergence {plan.Site}, à {F2(d)} m du héros "
                    + "(au-delà de 30 m : sinon il émergerait ailleurs) ; après l'apparition, faire deux pas vers lui : il s'engage à moins de 30 m");
            }
            else
            {
                lines.Add($"Grand Solitaire : {e.Stage} au {ParisText(plan.NowMs)}, à {F2(d)} m du héros, {(e.Engaged ? "combat engagé au chargement" : "pas encore engagé")} ; "
                    + $"il marche à {F2(plan.Boss.WalkSpeed.Raw / 1e4)} m/s : lancer la partie tout de suite (chaque minute de retard l'éloigne d'environ {F2(plan.Boss.WalkSpeed.Raw / 1e4 * 60)} m ; il s'engage dès qu'il passe à moins de 30 m)");
                if (!(d <= 30)) throw new InvalidOperationException($"Le Grand Solitaire rejoué est à {F2(d)} m du héros, pas à moins de 30 m.");
            }
            return lines;
        }

        /// <summary>
        /// La partie rechargée (date réelle de la fabrication) jouée 20 s au plus : la rare doit être là (ses signes durent 10 s) ; sinon la
        /// fabrication s'arrête.
        /// </summary>
        internal static IEnumerable<string> RareCheck(AdventureSession a, RarePlan plan)
        {
            for (int i = 0; i < 400 && !RarePresent(a, plan.Rare); i++) a.Advance(0.05);   // 20 s au plus, tick par tick (5 ticks au plus par appel)
            if (!RarePresent(a, plan.Rare))
                throw new InvalidOperationException($"La rare « {plan.Rare.Id} » n'est pas venue dans la partie rechargée ({plan.Moment}).");
            return new[] { $"Rare « {plan.Rare.Id} » : présente ({plan.Moment}) ; zone {plan.Zone.Id} ; la saison suit la date réelle : rejouer la partie la même saison" };
        }

        private static string F2(double v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);
    }
}
