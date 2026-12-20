using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Items;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.WorldBosses
{
    // --- Documents (avant validation) ------------------------------------------------------------------

    /// <summary>Grand Solitaire : boss du monde tels que lus (<c>kind: "worldBosses"</c>, <c>data/v0/world/worldbosses.json</c>).</summary>
    public sealed class WorldBossDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public WorldBossesData? Data { get; set; }
    }

    public sealed class WorldBossesData
    {
        public List<WorldBossData?>? Bosses { get; set; }
    }

    public sealed class WorldBossData
    {
        public string? Id { get; set; }

        /// <summary>Schéma 2 : scénario des formes (dans <c>scenarios/</c>, sans extension), une forme par phase.</summary>
        public string? Scenario { get; set; }
        public string? Name { get; set; }
        public Fixed? Radius { get; set; }
        public long? HealthBase { get; set; }
        public long? HealthPerPlayer { get; set; }
        public int? MinPlayers { get; set; }
        public int? MaxPlayers { get; set; }
        public int? WindowMinutes { get; set; }
        public int? ChancePercent { get; set; }
        public long? SignsMs { get; set; }
        public long? LimitMs { get; set; }
        public long? AnnounceMs { get; set; }
        public long? ObjectiveMs { get; set; }
        public Fixed? WalkSpeed { get; set; }
        public Fixed? Clearance { get; set; }
        public List<WorldBossPhaseData?>? Phases { get; set; }
        public List<WorldBossAttackData?>? Attacks { get; set; }
        public List<WorldBossSiteData?>? Sites { get; set; }
        public List<WorldBossTargetData?>? Targets { get; set; }
        public int? CompanionsInCombat { get; set; }
        public PointData? Fallback { get; set; }
        public WorldBossLootData? Loot { get; set; }

        /// <summary>V3.23 (schéma 3) : points faibles ouverts après une attaque ; facultatifs.</summary>
        public List<WorldBossWeakPointData?>? WeakPoints { get; set; }
    }

    /// <summary>V3.23 (schéma 3) : point faible tel que lu.</summary>
    public sealed class WorldBossWeakPointData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? After { get; set; }
        public long? OpenMs { get; set; }
        public string? Arc { get; set; }
        public int? BonusPercent { get; set; }
    }

    /// <summary>V3.23 (schéma 3) : réparation d'un objectif détruit : objets et cuivre.</summary>
    public sealed class WorldBossRepairData
    {
        public List<WorldBossRepairItemData?>? Items { get; set; }
        public long? Money { get; set; }
    }

    public sealed class WorldBossRepairItemData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }
    }

    public sealed class WorldBossPhaseData
    {
        public string? Id { get; set; }
        public int? FromPercent { get; set; }
        public List<string?>? Attacks { get; set; }

        /// <summary>Schéma 2 : combattant du scénario des formes qui joue cette phase dans le moteur.</summary>
        public string? Form { get; set; }
    }

    public sealed class WorldBossAttackData
    {
        public string? Id { get; set; }
        public string? Shape { get; set; }
        public Fixed? Range { get; set; }
        public int? Angle { get; set; }
        public Fixed? Width { get; set; }
        public Fixed? Radius { get; set; }
        public Fixed? Inner { get; set; }
        public Fixed? Outer { get; set; }
        public int? CountMin { get; set; }
        public int? CountMax { get; set; }
        public long? StaggerMs { get; set; }
        public string? Anchor { get; set; }
        public long? AnnounceMs { get; set; }
        public long? LockMs { get; set; }
        public long? RecoveryMs { get; set; }
    }

    public sealed class WorldBossSiteData
    {
        public string? Id { get; set; }
        public string? Kind { get; set; }
        public PointData? Position { get; set; }
    }

    public sealed class WorldBossTargetData
    {
        public string? Id { get; set; }
        public string? Place { get; set; }
        public List<PointData?>? Route { get; set; }
        public List<WorldBossObjectiveData?>? Objectives { get; set; }
    }

    public sealed class WorldBossObjectiveData
    {
        public string? Id { get; set; }
        public PointData? Position { get; set; }

        /// <summary>V3.23 (schéma 3) : nom affiché et réparation ; facultatifs.</summary>
        public string? Name { get; set; }
        public WorldBossRepairData? Repair { get; set; }
    }

    public sealed class WorldBossLootData
    {
        public string? Trophy { get; set; }
        public string? Appearance { get; set; }
        public string? Mount { get; set; }
        public int? MountChanceBasisPoints { get; set; }
    }

    // --- Modèle validé ---------------------------------------------------------------------------------

    /// <summary>Grand Solitaire : forme au sol d'une attaque annoncée (dossier, p. 24 et 25).</summary>
    public enum WorldBossShape
    {
        /// <summary>Secteur frontal (balayage des cornes) : rayon <c>range</c>, ouverture <c>angle</c>.</summary>
        Cone = 0,

        /// <summary>Couloir droit devant (charge) : longueur <c>range</c>, largeur <c>width</c>, bout arrondi.</summary>
        Line = 1,

        /// <summary>Anneau autour du boss (anneau du Seuil) : de <c>inner</c> à <c>outer</c> ; le centre est sûr.</summary>
        Ring = 2,

        /// <summary>Disques de rayon <c>radius</c>, de <c>countMin</c> à <c>countMax</c> selon le nombre de joueurs, décalés de <c>staggerMs</c>.</summary>
        Circles = 3,
    }

    /// <summary>Grand Solitaire : où tombent les disques d'une attaque <see cref="WorldBossShape.Circles"/>.</summary>
    public enum CircleAnchor
    {
        /// <summary>Devant le boss, sous les sabots avant (double piétinement), répartis de part et d'autre de son axe.</summary>
        Front = 0,

        /// <summary>Sur des joueurs choisis (éclats retombants), une marque par cible, sans en poser sous chaque joueur.</summary>
        Targets = 1,
    }

    public sealed class WorldBossAttack
    {
        public string Id { get; }
        public WorldBossShape Shape { get; }
        public Fixed Range { get; }
        public int Angle { get; }
        public Fixed Width { get; }
        public Fixed Radius { get; }
        public Fixed Inner { get; }
        public Fixed Outer { get; }
        public int CountMin { get; }
        public int CountMax { get; }
        public long StaggerMs { get; }
        public CircleAnchor Anchor { get; }

        /// <summary>Annonce au sol avant l'impact (ms) ; la même de 5 à 100 joueurs.</summary>
        public long AnnounceMs { get; }

        /// <summary>Verrouillage avant l'impact (ms) : l'axe ou la position de la marque est figé.</summary>
        public long LockMs { get; }

        /// <summary>Reprise d'appui après l'impact (ms) : fenêtre de riposte.</summary>
        public long RecoveryMs { get; }

        internal WorldBossAttack(string id, WorldBossShape shape, Fixed range, int angle, Fixed width, Fixed radius, Fixed inner, Fixed outer, int countMin,
            int countMax, long staggerMs, CircleAnchor anchor, long announceMs, long lockMs, long recoveryMs)
        {
            Anchor = anchor;
            Id = id;
            Shape = shape;
            Range = range;
            Angle = angle;
            Width = width;
            Radius = radius;
            Inner = inner;
            Outer = outer;
            CountMin = countMin;
            CountMax = countMax;
            StaggerMs = staggerMs;
            AnnounceMs = announceMs;
            LockMs = lockMs;
            RecoveryMs = recoveryMs;
        }
    }

    public sealed class WorldBossPhase
    {
        public string Id { get; }

        /// <summary>Pour cent de vie où la phase commence (100 pour la première).</summary>
        public int FromPercent { get; }

        public IReadOnlyList<string> Attacks { get; }

        /// <summary>
        /// Schéma 2 (Grand Solitaire, 2e partie) : la forme qui joue cette phase dans le moteur (assaillant du scénario des formes, avec ses
        /// attaques annoncées au sol) ; null en schéma 1 (le boss ne se combat pas dans le moteur).
        /// </summary>
        public AssailantSetup? Form { get; }

        internal WorldBossPhase(string id, int fromPercent, IEnumerable<string> attacks, AssailantSetup? form = null)
        {
            Id = id;
            FromPercent = fromPercent;
            Attacks = Frozen.List(attacks, nameof(attacks));
            Form = form;
        }
    }

    public sealed class WorldBossSite
    {
        public string Id { get; }
        public string Kind { get; }
        public GroundVector Position { get; }

        internal WorldBossSite(string id, string kind, GroundVector position)
        {
            Id = id;
            Kind = kind;
            Position = position;
        }
    }

    public sealed class WorldBossObjective
    {
        public string Id { get; }
        public GroundVector Position { get; }

        /// <summary>V3.23 : clé du nom affiché (null : l'identifiant).</summary>
        public string? Name { get; }

        /// <summary>V3.23 : réparation de l'objectif détruit (null : il ne se répare pas).</summary>
        public WorldBossRepair? Repair { get; }

        internal WorldBossObjective(string id, GroundVector position, string? name = null, WorldBossRepair? repair = null)
        {
            Id = id;
            Position = position;
            Name = name;
            Repair = repair;
        }
    }

    /// <summary>V3.23 : ce qu'il faut pour réparer un objectif détruit (dégâts locaux au village).</summary>
    public sealed class WorldBossRepair
    {
        public IReadOnlyList<KeyValuePair<string, int>> Items { get; }
        public long Money { get; }

        internal WorldBossRepair(IEnumerable<KeyValuePair<string, int>> items, long money)
        {
            Items = Frozen.List(items, nameof(items));
            Money = money;
        }
    }

    /// <summary>V3.23 : côté du boss d'où l'on frappe un point faible (selon son orientation).</summary>
    public enum WeakPointArc
    {
        /// <summary>Devant lui (à moins de 45° de son orientation).</summary>
        Front = 0,

        /// <summary>Sur ses flancs (de 45° à 135°).</summary>
        Flank = 1,

        /// <summary>Derrière lui (au-delà de 135°).</summary>
        Rear = 2,
    }

    /// <summary>
    /// V3.23 (proposition de Claude, dossier « Grand Solitaire » : sutures, plaque, joint de la crête) : un point faible s'ouvre après une
    /// attaque du boss (<see cref="After"/>) pour <see cref="OpenMs"/> ; les coups portés du bon côté (<see cref="Arc"/>) pendant ce temps lui
    /// font <see cref="BonusPercent"/> % de dégâts en plus.
    /// </summary>
    public sealed class WorldBossWeakPoint
    {
        public string Id { get; }
        public string Name { get; }
        public string After { get; }
        public long OpenMs { get; }
        public WeakPointArc Arc { get; }
        public int BonusPercent { get; }

        internal WorldBossWeakPoint(string id, string name, string after, long openMs, WeakPointArc arc, int bonusPercent)
        {
            Id = id;
            Name = name;
            After = after;
            OpenMs = openMs;
            Arc = arc;
            BonusPercent = bonusPercent;
        }

        public static readonly IReadOnlyDictionary<string, WeakPointArc> Arcs = new Dictionary<string, WeakPointArc>(StringComparer.Ordinal)
        {
            ["front"] = WeakPointArc.Front, ["flank"] = WeakPointArc.Flank, ["rear"] = WeakPointArc.Rear,
        };
    }

    /// <summary>Grand Solitaire : cible villageoise : lieu de la zone, route d'approche (sans téléportation) et objectifs de défense successifs.</summary>
    public sealed class WorldBossTarget
    {
        public string Id { get; }
        public string Place { get; }
        public IReadOnlyList<GroundVector> Route { get; }
        public IReadOnlyList<WorldBossObjective> Objectives { get; }

        internal WorldBossTarget(string id, string place, IEnumerable<GroundVector> route, IEnumerable<WorldBossObjective> objectives)
        {
            Id = id;
            Place = place;
            Route = Frozen.List(route, nameof(route));
            Objectives = Frozen.List(objectives, nameof(objectives));
        }
    }

    public sealed class WorldBossLoot
    {
        public string Trophy { get; }
        /// <summary>
        /// Apparence du boss (objet du catalogue), validée avec le butin. V3.23.27 : elle n'est plus donnée à la victoire
        /// (<c>WorldBossSpoils.For</c>) : la quête de mémoire du Grand Solitaire la donne ; le champ reste dans les données (schéma inchangé).
        /// </summary>
        public string Appearance { get; }
        public string Mount { get; }

        /// <summary>Chance de la monture par victoire et par participant, en points de base (100 : 1 sur 100).</summary>
        public int MountChanceBasisPoints { get; }

        internal WorldBossLoot(string trophy, string appearance, string mount, int mountChance)
        {
            Trophy = trophy;
            Appearance = appearance;
            Mount = mount;
            MountChanceBasisPoints = mountChance;
        }
    }

    /// <summary>
    /// Grand Solitaire (dossier « Grand Solitaire et compagnons », p. 3 à 33 ; règles retenues, valeurs à valider) : un boss du monde
    /// validé, immuable : vie (base et par joueur), joueurs de <see cref="MinPlayers"/> à <see cref="MaxPlayers"/>, planification
    /// (fenêtre et chance), signes (<see cref="SignsMs"/>), limite (<see cref="LimitMs"/>), annonce de la cible (<see cref="AnnounceMs"/>),
    /// marche, phases et attaques annoncées, emplacements d'apparition admissibles, cibles villageoises, compagnons et butin.
    /// </summary>
    public sealed class WorldBossDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public Fixed Radius { get; }
        public long HealthBase { get; }
        public long HealthPerPlayer { get; }
        public int MinPlayers { get; }
        public int MaxPlayers { get; }
        public int WindowMinutes { get; }
        public int ChancePercent { get; }
        public long SignsMs { get; }
        public long LimitMs { get; }
        public long AnnounceMs { get; }
        public long ObjectiveMs { get; }
        public Fixed WalkSpeed { get; }
        public Fixed Clearance { get; }
        public IReadOnlyList<WorldBossPhase> Phases { get; }

        /// <summary>Schéma 2 : chaque phase a sa forme dans le moteur ; le boss se combat dans la partie.</summary>
        public bool Fightable => Phases.All(ph => ph.Form != null);
        public IReadOnlyList<WorldBossAttack> Attacks { get; }
        public IReadOnlyList<WorldBossSite> Sites { get; }
        public IReadOnlyList<WorldBossTarget> Targets { get; }
        public int CompanionsInCombat { get; }
        public GroundVector Fallback { get; }
        public WorldBossLoot Loot { get; }

        /// <summary>V3.23 (schéma 3) : points faibles (vide : aucun).</summary>
        public IReadOnlyList<WorldBossWeakPoint> WeakPoints { get; private set; } = Array.Empty<WorldBossWeakPoint>();

        internal WorldBossDefinition WithWeakPoints(IEnumerable<WorldBossWeakPoint> weakPoints)
        {
            WeakPoints = Frozen.List(weakPoints, nameof(weakPoints));
            return this;
        }

        internal WorldBossDefinition(string id, string name, Fixed radius, long healthBase, long healthPerPlayer, int minPlayers, int maxPlayers,
            int windowMinutes, int chancePercent, long signsMs, long limitMs, long announceMs, long objectiveMs, Fixed walkSpeed, Fixed clearance,
            IEnumerable<WorldBossPhase> phases, IEnumerable<WorldBossAttack> attacks, IEnumerable<WorldBossSite> sites, IEnumerable<WorldBossTarget> targets,
            int companionsInCombat, GroundVector fallback, WorldBossLoot loot)
        {
            Id = id;
            Name = name;
            Radius = radius;
            HealthBase = healthBase;
            HealthPerPlayer = healthPerPlayer;
            MinPlayers = minPlayers;
            MaxPlayers = maxPlayers;
            WindowMinutes = windowMinutes;
            ChancePercent = chancePercent;
            SignsMs = signsMs;
            LimitMs = limitMs;
            AnnounceMs = announceMs;
            ObjectiveMs = objectiveMs;
            WalkSpeed = walkSpeed;
            Clearance = clearance;
            Phases = Frozen.List(phases, nameof(phases));
            Attacks = Frozen.List(attacks, nameof(attacks));
            Sites = Frozen.List(sites, nameof(sites));
            Targets = Frozen.List(targets, nameof(targets));
            CompanionsInCombat = companionsInCombat;
            Fallback = fallback;
            Loot = loot;
            AssaultMs = AssaultMsFor(Sites, Targets, walkSpeed, objectiveMs);
        }

        /// <summary>
        /// Relecture indépendante de la PR #171 : durée la plus longue de l'assaut, marche comprise : du point le plus éloigné de l'errance
        /// (un emplacement) au début de la route, la route, chaque objectif, puis le retour par la route, à sa vitesse, plus la préparation
        /// de chaque charge et une seconde par étape (le pas de la grille du temps serveur).
        /// </summary>
        public long AssaultMs { get; }

        /// <summary>Longueur (unités brutes, par excès) d'une ligne brisée.</summary>
        public static long PathLength(IReadOnlyList<GroundVector> points)
        {
            long total = 0;
            for (int i = 1; i < points.Count; i++)
            {
                long dx = checked(points[i].X.Raw - points[i - 1].X.Raw), dz = checked(points[i].Z.Raw - points[i - 1].Z.Raw);
                total = checked(total + IntMath.Sqrt(checked(dx * dx + dz * dz)) + 1);
            }
            return total;
        }

        public static long AssaultMsFor(IReadOnlyList<WorldBossSite> sites, IReadOnlyList<WorldBossTarget> targets, Fixed walkSpeed, long objectiveMs)
        {
            if (walkSpeed <= Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(walkSpeed));
            long worst = 0;
            foreach (WorldBossTarget t in targets)
            {
                long approach = 0;
                foreach (WorldBossSite s in sites) approach = Math.Max(approach, PathLength(new[] { s.Position, t.Route[0] }));
                var go = new List<GroundVector>(t.Route);
                go.AddRange(t.Objectives.Select(o => o.Position));
                var back = new List<GroundVector> { t.Objectives[t.Objectives.Count - 1].Position };
                back.AddRange(t.Route.Reverse());
                long length = checked(approach + PathLength(go) + PathLength(back));
                long legs = checked(1 + go.Count + back.Count);
                long ms = checked((length * 1000 + walkSpeed.Raw - 1) / walkSpeed.Raw + legs * 1000 + t.Objectives.Count * (objectiveMs + 1000));
                worst = Math.Max(worst, ms);
            }
            return worst;
        }

        public WorldBossAttack Attack(string id) => Attacks.FirstOrDefault(a => a.Id == id) ?? throw new ArgumentException($"Attaque « {id} » inconnue.", nameof(id));
        public WorldBossTarget Target(string id) => Targets.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException($"Cible « {id} » inconnue.", nameof(id));

        /// <summary>
        /// Vie maximale pour <paramref name="players"/> joueurs (les compagnons ne comptent jamais), ramenés dans [<see cref="MinPlayers"/>,
        /// <see cref="MaxPlayers"/>] : base + par joueur × joueurs.
        /// </summary>
        public long MaxHealthFor(int players)
        {
            if (players < 0) throw new ArgumentOutOfRangeException(nameof(players));
            int n = Math.Min(MaxPlayers, Math.Max(MinPlayers, players));
            return checked(HealthBase + HealthPerPlayer * n);
        }

        /// <summary>
        /// Décision de Damien du 15 novembre 2026 (Grand Solitaire, 2e partie) : tant que le monde n'est pas partagé (mode solo), la vie compte
        /// pour <b>un seul joueur</b> (base + par joueur), quel que soit <see cref="MinPlayers"/>.
        /// </summary>
        public long SoloHealth => checked(HealthBase + HealthPerPlayer);
    }

    public sealed class WorldBossBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public IReadOnlyList<WorldBossDefinition> Bosses { get; }

        internal WorldBossBook(int schemaVersion, string contentVersion, IEnumerable<WorldBossDefinition> bosses)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Bosses = Frozen.List(bosses, nameof(bosses));
        }

        public WorldBossDefinition Boss(string id) => Bosses.FirstOrDefault(b => b.Id == id) ?? throw new ArgumentException($"Boss du monde « {id} » inconnu.", nameof(id));
    }

    public sealed class WorldBossLoadResult
    {
        public ValidationReport Report { get; }
        public WorldBossBook? Book { get; }
        public bool IsValid => Book != null;

        internal WorldBossLoadResult(ValidationReport report, WorldBossBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// Grand Solitaire : validateur unique des boss du monde (<c>kind: "worldBosses"</c>), contre les textes (nom), la zone (lieux des cibles ;
    /// emplacements, routes, objectifs et point de repli dans l'aire et hors des obstacles, à la taille du boss) et le catalogue des objets
    /// (butin). Règles imposées vérifiées : joueurs de 5 à 100 au plus (bornes), annonce de la cible avant la limite, annonces des attaques
    /// plus longues que leur verrouillage, phases dans l'ordre (100 % d'abord, seuils décroissants), un compagnon au plus au combat.
    /// </summary>
    public static class WorldBossValidator
    {
        public const string Kind = "worldBosses";

        /// <summary>
        /// Version 3 (V3.23, le Grand Solitaire à l'écran) : points faibles (<c>weakPoints</c>), nom et réparation des objectifs
        /// (<c>objectives[].name</c>, <c>objectives[].repair</c>) ; version 2 : scénario des formes ; version 1 (15 novembre 2026). Les
        /// versions 1 et 2 restent lues.
        /// </summary>
        public const int CurrentSchemaVersion = 3;

        /// <summary>V3.23 : schéma 2 (scénario des formes), encore lu.</summary>
        public const int Schema2 = 2;

        public const int MaxWeakPoints = 8, MaxRepairItems = 4;

        /// <summary>Schéma 1 (première partie, PR #171) : encore lu, sans scénario des formes.</summary>
        public const int Schema1 = 1;

        public const int MaxBosses = 16, MaxPhases = 8, MaxAttacks = 16, MaxSites = 32, MaxTargets = 8, MaxRoute = 32, MaxObjectives = 8, MaxCircles = 16;

        /// <summary>
        /// Bornes techniques des joueurs comptés : 100 au plus (décision : de 5 à 100 joueurs) ; plancher technique de 1, gardé pour un futur
        /// mode solo (question posée à Damien dans la PR #171) : les données livrées comptent de 5 à 100.
        /// </summary>
        public const int PlayersFloor = 1, PlayersCeiling = 100;

        public const long MaxHealth = 1_000_000_000_000, MaxDurationMs = 24L * 3600 * 1000, MaxAttackMs = 60_000;

        public static readonly IReadOnlyList<string> SiteKinds = Array.AsReadOnly(new[] { "meadow", "clearing", "ford", "plateau" });
        public static readonly IReadOnlyList<string> ShapeNames = Array.AsReadOnly(new[] { "cone", "line", "ring", "circles" });

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        private static bool IsLocalId(string? id) => id != null && id.Length <= 64 && LocalId.IsMatch(id);

        public static WorldBossLoadResult Validate(WorldBossDocument document, TextCatalog texts, ZoneDefinition zone, ItemCatalog items, ValidationReport? report = null)
            => Validate(document, texts, zone, items, null, report);

        /// <param name="formScenarios">
        /// Schéma 2 : scénario des formes de chaque boss (dans l'ordre des boss ; null : absent ou refusé, déjà signalé par le lecteur).
        /// </param>
        public static WorldBossLoadResult Validate(WorldBossDocument document, TextCatalog texts, ZoneDefinition zone, ItemCatalog items,
            IReadOnlyList<CombatSetup?>? formScenarios, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (texts is null) throw new ArgumentNullException(nameof(texts));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (items is null) throw new ArgumentNullException(nameof(items));
            ValidationReport r = report ?? new ValidationReport();
            int supported = document.SchemaVersion == Schema1 ? Schema1 : document.SchemaVersion == Schema2 ? Schema2 : CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, supported, r))
                return new WorldBossLoadResult(r, null);
            if (document.Data?.Bosses is null) { Missing(r, "$.data.bosses", "boss du monde"); return new WorldBossLoadResult(r, null); }
            List<WorldBossData?> list = document.Data.Bosses;
            var bosses = new List<WorldBossDefinition>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (list.Count > MaxBosses) r.Add("$.data.bosses", ValidationCode.LimitExceeded, $"au plus {MaxBosses} boss du monde.");
            else
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"$.data.bosses[{i}]";
                    if (list[i] is not WorldBossData b) { Missing(r, p, "boss du monde"); continue; }
                    CombatSetup? forms = formScenarios != null && i < formScenarios.Count ? formScenarios[i] : null;
                    if (Boss(b, p, texts, zone, items, ids, r, supported, forms, formScenarios != null) is WorldBossDefinition d) bosses.Add(d);
                }
            if (!r.IsValid || document.ContentVersion is null) return new WorldBossLoadResult(r, null);
            return new WorldBossLoadResult(r, new WorldBossBook(document.SchemaVersion!.Value, document.ContentVersion, bosses));
        }

        private static WorldBossDefinition? Boss(WorldBossData b, string p, TextCatalog texts, ZoneDefinition zone, ItemCatalog items, HashSet<string> ids, ValidationReport r,
            int version, CombatSetup? forms, bool resolve)
        {
            // Schéma 2 : scénario des formes, une forme par phase (absent : le boss ne se combat pas dans le moteur).
            if (b.Scenario != null && version < Schema2)
                r.Add(p + ".scenario", ValidationCode.InvalidValue, $"scénario des formes : schéma {Schema2} au moins.");
            // Sans les scénarios (lecture sans dossier des scénarios), les formes ne sont pas résolues ; un scénario introuvable ou refusé est
            // signalé par le lecteur, au chemin du boss.
            int before = r.Errors.Count;
            CombatSpace space = zone.Setup.Space!;
            if (!IsLocalId(b.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {b.Id} » mal formé.");
            else if (!ids.Add(b.Id!)) r.Add(p + ".id", ValidationCode.DuplicateId, $"boss « {b.Id} » déjà décrit.");
            if (b.Name is null) Missing(r, p + ".name", "clé du nom affiché");
            else if (!texts.Has(b.Name)) r.Add(p + ".name", ValidationCode.UnknownReference, $"texte « {b.Name} » inconnu.");
            Fixed radius = Fixed.Zero;
            if (b.Radius is null) Missing(r, p + ".radius", "rayon de l'emprise du boss (m)");
            else if (b.Radius.Value < Fixed.One || b.Radius.Value > Fixed.FromInt(10)) r.Add(p + ".radius", ValidationCode.OutOfRange, "rayon hors de [1, 10] m.");
            else radius = b.Radius.Value;
            // Revue Codex de la PR #171 : les calculs croisés ne se font qu'avec des valeurs déjà reconnues dans leurs bornes (aucun débordement
            // avant que le champ fautif soit signalé avec son chemin).
            bool healthOk = Long(b.HealthBase, p + ".healthBase", 1, MaxHealth, "vie de base", r);
            healthOk &= Long(b.HealthPerPlayer, p + ".healthPerPlayer", 0, MaxHealth, "vie par joueur", r);
            Int(b.MinPlayers, p + ".minPlayers", PlayersFloor, PlayersCeiling, "joueurs au moins", r);
            bool maxOk = Int(b.MaxPlayers, p + ".maxPlayers", PlayersFloor, PlayersCeiling, "joueurs au plus", r);
            if (b.MinPlayers is int mn && b.MaxPlayers is int mx && mn > mx) r.Add(p + ".maxPlayers", ValidationCode.InvalidValue, "moins que minPlayers.");
            if (healthOk && maxOk && checked(b.HealthBase!.Value + b.HealthPerPlayer!.Value * b.MaxPlayers!.Value) > MaxHealth)
                r.Add(p + ".healthPerPlayer", ValidationCode.OutOfRange, $"vie au plus fort au-delà de {MaxHealth}.");
            bool windowOk = Int(b.WindowMinutes, p + ".windowMinutes", 60, 7 * 24 * 60, "fenêtre de planification (minutes de temps serveur)", r);
            Int(b.ChancePercent, p + ".chancePercent", 0, 100, "chance par fenêtre (pour cent)", r);
            bool signsOk = Long(b.SignsMs, p + ".signsMs", 0, 30L * 60 * 1000, "signes avant l'apparition (ms)", r);
            bool limitOk = Long(b.LimitMs, p + ".limitMs", 60_000, MaxDurationMs, "temps pour l'arrêter (ms)", r);
            if (Long(b.AnnounceMs, p + ".announceMs", 0, MaxDurationMs, "annonce de la cible (ms après l'apparition)", r) && limitOk && b.AnnounceMs >= b.LimitMs)
                r.Add(p + ".announceMs", ValidationCode.InvalidValue, "l'annonce de la cible vient avant la limite.");
            bool objectiveOk = Long(b.ObjectiveMs, p + ".objectiveMs", 1000, 30L * 60 * 1000, "préparation de la charge contre un objectif (ms)", r);
            bool speedOk = false;
            if (b.WalkSpeed is null) Missing(r, p + ".walkSpeed", "vitesse de marche (m/s)");
            else if (b.WalkSpeed.Value < SpaceLimits.MinSpeed || b.WalkSpeed.Value > SpaceLimits.MaxSpeed)
                r.Add(p + ".walkSpeed", ValidationCode.OutOfRange, $"vitesse hors de [{SpaceLimits.MinSpeed}, {SpaceLimits.MaxSpeed}] m/s.");
            else speedOk = true;
            if (b.Clearance is null) Missing(r, p + ".clearance", "distance des joueurs au point d'émergence (m)");
            else if (b.Clearance.Value < Fixed.Zero || b.Clearance.Value > Fixed.FromInt(200)) r.Add(p + ".clearance", ValidationCode.OutOfRange, "distance hors de [0, 200] m.");

            List<WorldBossAttack> attacks = Attacks(b.Attacks, p + ".attacks", r);
            List<WorldBossPhase> phases = Phases(b.Phases, p + ".phases", attacks, r, version, resolve && b.Scenario != null ? forms : null, b.Scenario != null);

            var sites = new List<WorldBossSite>();
            if (b.Sites is null || b.Sites.Count == 0) Missing(r, p + ".sites", "emplacements d'apparition admissibles");
            else if (b.Sites.Count > MaxSites) r.Add(p + ".sites", ValidationCode.LimitExceeded, $"au plus {MaxSites} emplacements.");
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < b.Sites.Count; i++)
                {
                    string sp = $"{p}.sites[{i}]";
                    if (b.Sites[i] is not WorldBossSiteData s) { Missing(r, sp, "emplacement"); continue; }
                    bool ok = true;
                    if (!IsLocalId(s.Id)) { r.Add(sp + ".id", ValidationCode.InvalidValue, $"identifiant « {s.Id} » mal formé."); ok = false; }
                    else if (!seen.Add(s.Id!)) { r.Add(sp + ".id", ValidationCode.DuplicateId, $"emplacement « {s.Id} » déjà décrit."); ok = false; }
                    if (s.Kind is null || !SiteKinds.Contains(s.Kind))
                    { r.Add(sp + ".kind", ValidationCode.UnknownReference, $"sorte « {s.Kind} » inconnue ; possibles : {string.Join(", ", SiteKinds)}."); ok = false; }
                    GroundVector? at = Point(s.Position, sp + ".position", radius, space, r);
                    if (ok && at is GroundVector a) sites.Add(new WorldBossSite(s.Id!, s.Kind!, a));
                }
            }

            var targets = new List<WorldBossTarget>();
            if (b.Targets is null || b.Targets.Count == 0) Missing(r, p + ".targets", "cibles villageoises");
            else if (b.Targets.Count > MaxTargets) r.Add(p + ".targets", ValidationCode.LimitExceeded, $"au plus {MaxTargets} cibles.");
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < b.Targets.Count; i++)
                {
                    string tp = $"{p}.targets[{i}]";
                    if (b.Targets[i] is not WorldBossTargetData t) { Missing(r, tp, "cible"); continue; }
                    int errors = r.Errors.Count;
                    if (!IsLocalId(t.Id)) r.Add(tp + ".id", ValidationCode.InvalidValue, $"identifiant « {t.Id} » mal formé.");
                    else if (!seen.Add(t.Id!)) r.Add(tp + ".id", ValidationCode.DuplicateId, $"cible « {t.Id} » déjà décrite.");
                    if (t.Place is null) Missing(r, tp + ".place", "lieu visé de la zone");
                    else if (!zone.Places.Any(x => x.Id == t.Place)) r.Add(tp + ".place", ValidationCode.UnknownReference, $"lieu « {t.Place} » inconnu de la zone.");
                    var route = new List<GroundVector>();
                    if (t.Route is null || t.Route.Count == 0) Missing(r, tp + ".route", "route d'approche (au moins un point)");
                    else if (t.Route.Count > MaxRoute) r.Add(tp + ".route", ValidationCode.LimitExceeded, $"au plus {MaxRoute} points.");
                    else
                        for (int j = 0; j < t.Route.Count; j++)
                            if (Point(t.Route[j], $"{tp}.route[{j}]", radius, space, r) is GroundVector g) route.Add(g);
                    var objectives = new List<WorldBossObjective>();
                    if (t.Objectives is null || t.Objectives.Count == 0) Missing(r, tp + ".objectives", "objectifs de défense");
                    else if (t.Objectives.Count > MaxObjectives) r.Add(tp + ".objectives", ValidationCode.LimitExceeded, $"au plus {MaxObjectives} objectifs.");
                    else
                    {
                        var oseen = new HashSet<string>(StringComparer.Ordinal);
                        for (int j = 0; j < t.Objectives.Count; j++)
                        {
                            string op = $"{tp}.objectives[{j}]";
                            if (t.Objectives[j] is not WorldBossObjectiveData o) { Missing(r, op, "objectif"); continue; }
                            if (!IsLocalId(o.Id)) r.Add(op + ".id", ValidationCode.InvalidValue, $"identifiant « {o.Id} » mal formé.");
                            else if (!oseen.Add(o.Id!)) r.Add(op + ".id", ValidationCode.DuplicateId, $"objectif « {o.Id} » déjà décrit.");
                            // Un objectif est un point de la défense (palissade, porte) : seul son emplacement est vérifié, dans l'aire.
                            // V3.23 (schéma 3) : nom affiché et réparation (objets du catalogue, cuivre).
                            WorldBossRepair? repair = null;
                            if ((o.Name != null || o.Repair != null) && version < CurrentSchemaVersion)
                                r.Add(op + (o.Name != null ? ".name" : ".repair"), ValidationCode.InvalidValue, $"nom et réparation d'un objectif : schéma {CurrentSchemaVersion} au moins.");
                            else
                            {
                                if (o.Name != null && !texts.Has(o.Name)) r.Add(op + ".name", ValidationCode.UnknownReference, $"texte « {o.Name} » inconnu.");
                                if (o.Repair != null) repair = Repair(o.Repair, op + ".repair", items, r);
                            }
                            if (Point(o.Position, op + ".position", Fixed.Zero, space, r, obstacles: false) is GroundVector g && IsLocalId(o.Id))
                                objectives.Add(new WorldBossObjective(o.Id!, g, o.Name, repair));
                        }
                    }
                    if (r.Errors.Count == errors) targets.Add(new WorldBossTarget(t.Id!, t.Place!, route, objectives));
                }
            }

            // Relecture indépendante de la PR #171 : la fenêtre contient les signes, la limite et l'assaut entier, marche comprise (deux
            // occurrences ne se chevauchent jamais : la mémoire du vainqueur garde chaque issue).
            if (windowOk && signsOk && limitOk && objectiveOk && speedOk
                && sites.Count == (b.Sites?.Count ?? -1) && targets.Count == (b.Targets?.Count ?? -1) && targets.Count > 0
                && checked(b.SignsMs!.Value + b.LimitMs!.Value + WorldBossDefinition.AssaultMsFor(sites, targets, b.WalkSpeed!.Value, b.ObjectiveMs!.Value))
                    >= b.WindowMinutes!.Value * 60_000L)
                r.Add(p + ".windowMinutes", ValidationCode.InvalidValue, "la fenêtre doit contenir les signes, la limite et l'assaut entier, marche comprise.");
            Int(b.CompanionsInCombat, p + ".companionsInCombat", 0, 1, "compagnons au combat par joueur (décision du 14 novembre 2026 : un seul)", r);
            GroundVector? fallback = Point(b.Fallback, p + ".fallback", Fixed.FromRatio(1, 2), space, r);

            WorldBossLoot? loot = null;
            if (b.Loot is null) Missing(r, p + ".loot", "butin : trophy, appearance, mount, mountChanceBasisPoints");
            else
            {
                string lp = p + ".loot";
                bool ok = Item(b.Loot.Trophy, lp + ".trophy", items, r) & Item(b.Loot.Appearance, lp + ".appearance", items, r) & Item(b.Loot.Mount, lp + ".mount", items, r);
                ok &= Int(b.Loot.MountChanceBasisPoints, lp + ".mountChanceBasisPoints", 0, 10_000, "chance de la monture (points de base)", r);
                if (ok) loot = new WorldBossLoot(b.Loot.Trophy!, b.Loot.Appearance!, b.Loot.Mount!, b.Loot.MountChanceBasisPoints!.Value);
            }

            // V3.23 (schéma 3) : points faibles, chacun ouvert après une attaque du boss.
            var weak = new List<WorldBossWeakPoint>();
            if (b.WeakPoints != null)
            {
                string wp = p + ".weakPoints";
                if (version < CurrentSchemaVersion) r.Add(wp, ValidationCode.InvalidValue, $"points faibles : schéma {CurrentSchemaVersion} au moins.");
                else if (b.WeakPoints.Count > MaxWeakPoints) r.Add(wp, ValidationCode.LimitExceeded, $"au plus {MaxWeakPoints} points faibles.");
                else
                    for (int k = 0; k < b.WeakPoints.Count; k++)
                    {
                        string kp = $"{wp}[{k}]";
                        if (b.WeakPoints[k] is not WorldBossWeakPointData w) { Missing(r, kp, "point faible"); continue; }
                        int was = r.Errors.Count;
                        if (!IsLocalId(w.Id)) r.Add(kp + ".id", ValidationCode.InvalidValue, $"identifiant « {w.Id} » mal formé.");
                        else if (weak.Any(x => x.Id == w.Id) || b.WeakPoints.Take(k).Any(x => x?.Id == w.Id)) r.Add(kp + ".id", ValidationCode.DuplicateId, $"« {w.Id} » en double.");
                        if (w.Name is null) Missing(r, kp + ".name", "clé du nom");
                        else if (!texts.Has(w.Name)) r.Add(kp + ".name", ValidationCode.UnknownReference, $"texte « {w.Name} » inconnu.");
                        if (w.After is null || !attacks.Any(a => a.Id == w.After)) r.Add(kp + ".after", ValidationCode.UnknownReference, $"attaque « {w.After} » inconnue du boss.");
                        Long(w.OpenMs, kp + ".openMs", 500, 20_000, "durée d'ouverture (ms)", r);
                        if (w.Arc is null || !WorldBossWeakPoint.Arcs.ContainsKey(w.Arc)) r.Add(kp + ".arc", ValidationCode.InvalidValue, $"côté « {w.Arc} » inconnu ; possibles : front, flank, rear.");
                        Int(w.BonusPercent, kp + ".bonusPercent", 10, 200, "dégâts en plus (%)", r);
                        if (r.Errors.Count == was) weak.Add(new WorldBossWeakPoint(w.Id!, w.Name!, w.After!, w.OpenMs!.Value, WorldBossWeakPoint.Arcs[w.Arc!], w.BonusPercent!.Value));
                    }
            }

            if (r.Errors.Count != before || loot is null || fallback is null) return null;
            return new WorldBossDefinition(b.Id!, b.Name!, radius, b.HealthBase!.Value, b.HealthPerPlayer!.Value, b.MinPlayers!.Value, b.MaxPlayers!.Value,
                b.WindowMinutes!.Value, b.ChancePercent!.Value, b.SignsMs!.Value, b.LimitMs!.Value, b.AnnounceMs!.Value, b.ObjectiveMs!.Value, b.WalkSpeed!.Value,
                b.Clearance!.Value, phases, attacks, sites, targets, b.CompanionsInCombat!.Value, fallback.Value, loot).WithWeakPoints(weak);
        }

        /// <summary>V3.23 : réparation d'un objectif : 0 à 4 objets du catalogue (1 à 99 chacun), cuivre de 0 à 100 000, l'un ou l'autre.</summary>
        private static WorldBossRepair? Repair(WorldBossRepairData x, string p, ItemCatalog items, ValidationReport r)
        {
            int was = r.Errors.Count;
            long money = x.Money ?? 0;
            if (money < 0 || money > 100_000) r.Add(p + ".money", ValidationCode.OutOfRange, "cuivre hors de [0, 100000].");
            var given = new List<KeyValuePair<string, int>>();
            if (x.Items != null && x.Items.Count > MaxRepairItems) r.Add(p + ".items", ValidationCode.LimitExceeded, $"au plus {MaxRepairItems} objets.");
            else if (x.Items != null)
                for (int j = 0; j < x.Items.Count; j++)
                {
                    string ip = $"{p}.items[{j}]";
                    if (x.Items[j] is not WorldBossRepairItemData it) { Missing(r, ip, "objet"); continue; }
                    if (it.Item is null || !items.Items.Any(d => d.Id == it.Item)) r.Add(ip + ".item", ValidationCode.UnknownReference, $"objet « {it.Item} » inconnu du catalogue.");
                    else if (given.Any(g => g.Key == it.Item)) r.Add(ip + ".item", ValidationCode.DuplicateId, $"« {it.Item} » en double.");
                    else if (Int(it.Count, ip + ".count", 1, 99, "nombre", r)) given.Add(new KeyValuePair<string, int>(it.Item, it.Count!.Value));
                }
            if (money == 0 && given.Count == 0 && r.Errors.Count == was) r.Add(p, ValidationCode.InvalidValue, "une réparation demande du cuivre ou des objets.");
            return r.Errors.Count == was ? new WorldBossRepair(given, money) : null;
        }

        private static List<WorldBossAttack> Attacks(List<WorldBossAttackData?>? list, string p, ValidationReport r)
        {
            var attacks = new List<WorldBossAttack>();
            if (list is null || list.Count == 0) { Missing(r, p, "attaques annoncées"); return attacks; }
            if (list.Count > MaxAttacks) { r.Add(p, ValidationCode.LimitExceeded, $"au plus {MaxAttacks} attaques."); return attacks; }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Fixed maxReach = Fixed.FromInt(100);
            for (int i = 0; i < list.Count; i++)
            {
                string ap = $"{p}[{i}]";
                if (list[i] is not WorldBossAttackData a) { Missing(r, ap, "attaque"); continue; }
                int before = r.Errors.Count;
                if (!IsLocalId(a.Id)) r.Add(ap + ".id", ValidationCode.InvalidValue, $"identifiant « {a.Id} » mal formé.");
                else if (!seen.Add(a.Id!)) r.Add(ap + ".id", ValidationCode.DuplicateId, $"attaque « {a.Id} » déjà décrite.");
                int shape = a.Shape is null ? -1 : ShapeNames.ToList().IndexOf(a.Shape);
                if (shape < 0) r.Add(ap + ".shape", ValidationCode.UnknownReference, $"forme « {a.Shape} » inconnue ; possibles : {string.Join(", ", ShapeNames)}.");
                Fixed range = Fixed.Zero, width = Fixed.Zero, radius = Fixed.Zero, inner = Fixed.Zero, outer = Fixed.Zero;
                int angle = 0, cmin = 0, cmax = 0;
                CircleAnchor anchor = CircleAnchor.Front;
                long stagger = 0;
                bool Length(Fixed? v, string field, string what, out Fixed value)
                {
                    value = Fixed.Zero;
                    if (v is null) { Missing(r, ap + "." + field, what); return false; }
                    if (v.Value <= Fixed.Zero || v.Value > maxReach) { r.Add(ap + "." + field, ValidationCode.OutOfRange, $"{what} hors de ]0, {maxReach}] m."); return false; }
                    value = v.Value;
                    return true;
                }
                switch ((WorldBossShape)shape)
                {
                    case WorldBossShape.Cone when shape >= 0:
                        Length(a.Range, "range", "rayon du secteur", out range);
                        if (a.Angle is null) Missing(r, ap + ".angle", "ouverture (degrés)");
                        else if (a.Angle < 1 || a.Angle > 180) r.Add(ap + ".angle", ValidationCode.OutOfRange, "ouverture hors de [1, 180] degrés.");
                        else angle = a.Angle.Value;
                        break;
                    case WorldBossShape.Line when shape >= 0:
                        Length(a.Range, "range", "longueur du couloir", out range);
                        Length(a.Width, "width", "largeur du couloir", out width);
                        break;
                    case WorldBossShape.Ring when shape >= 0:
                        Length(a.Inner, "inner", "rayon intérieur (zone sûre)", out inner);
                        if (Length(a.Outer, "outer", "rayon extérieur", out outer) && inner > Fixed.Zero && outer <= inner)
                            r.Add(ap + ".outer", ValidationCode.InvalidValue, "le rayon extérieur dépasse l'intérieur.");
                        break;
                    case WorldBossShape.Circles when shape >= 0:
                        Length(a.Radius, "radius", "rayon d'un disque", out radius);
                        if (Int(a.CountMin, ap + ".countMin", 1, MaxCircles, "disques au moins", r)) cmin = a.CountMin!.Value;
                        if (Int(a.CountMax, ap + ".countMax", 1, MaxCircles, "disques au plus", r)) cmax = a.CountMax!.Value;
                        if (cmin > 0 && cmax > 0 && cmax < cmin) r.Add(ap + ".countMax", ValidationCode.InvalidValue, "moins que countMin.");
                        if (Long(a.StaggerMs, ap + ".staggerMs", 0, MaxAttackMs, "écart entre deux impacts (ms)", r)) stagger = a.StaggerMs!.Value;
                        if (a.Anchor == "front") anchor = CircleAnchor.Front;
                        else if (a.Anchor == "targets") anchor = CircleAnchor.Targets;
                        else if (a.Anchor is null) Missing(r, ap + ".anchor", "où tombent les disques (front, targets)");
                        else r.Add(ap + ".anchor", ValidationCode.UnknownReference, $"ancrage « {a.Anchor} » inconnu ; possibles : front, targets.");
                        break;
                }
                Long(a.AnnounceMs, ap + ".announceMs", 100, MaxAttackMs, "annonce au sol (ms)", r);
                Long(a.LockMs, ap + ".lockMs", 0, MaxAttackMs, "verrouillage avant l'impact (ms)", r);
                Long(a.RecoveryMs, ap + ".recoveryMs", 0, MaxAttackMs, "reprise d'appui (ms)", r);
                if (a.AnnounceMs is long an && a.LockMs is long lk && lk >= an) r.Add(ap + ".lockMs", ValidationCode.InvalidValue, "le verrouillage tient dans l'annonce.");
                if (r.Errors.Count == before)
                    attacks.Add(new WorldBossAttack(a.Id!, (WorldBossShape)shape, range, angle, width, radius, inner, outer, cmin, cmax, stagger, anchor,
                        a.AnnounceMs!.Value, a.LockMs!.Value, a.RecoveryMs!.Value));
            }
            return attacks;
        }

        private static List<WorldBossPhase> Phases(List<WorldBossPhaseData?>? list, string p, List<WorldBossAttack> attacks, ValidationReport r,
            int version, CombatSetup? forms, bool hasScenario)
        {
            var phases = new List<WorldBossPhase>();
            var formIds = new HashSet<string>(StringComparer.Ordinal);
            if (list is null || list.Count == 0) { Missing(r, p, "phases (calme, blessé, enragé)"); return phases; }
            if (list.Count > MaxPhases) { r.Add(p, ValidationCode.LimitExceeded, $"au plus {MaxPhases} phases."); return phases; }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int previous = 101;
            for (int i = 0; i < list.Count; i++)
            {
                string pp = $"{p}[{i}]";
                if (list[i] is not WorldBossPhaseData x) { Missing(r, pp, "phase"); continue; }
                int before = r.Errors.Count;
                if (!IsLocalId(x.Id)) r.Add(pp + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » mal formé.");
                else if (!seen.Add(x.Id!)) r.Add(pp + ".id", ValidationCode.DuplicateId, $"phase « {x.Id} » déjà décrite.");
                if (x.FromPercent is null) Missing(r, pp + ".fromPercent", "pour cent de vie où la phase commence");
                else if (i == 0 && x.FromPercent != 100) r.Add(pp + ".fromPercent", ValidationCode.InvalidValue, "la première phase commence à 100 %.");
                else if (x.FromPercent < 1 || x.FromPercent >= previous) r.Add(pp + ".fromPercent", ValidationCode.InvalidValue, "seuils décroissants, de 100 à 1 %.");
                else previous = x.FromPercent.Value;
                var ids = new List<string>();
                if (x.Attacks is null || x.Attacks.Count == 0) Missing(r, pp + ".attacks", "attaques de la phase");
                else
                    for (int j = 0; j < x.Attacks.Count; j++)
                    {
                        string id = x.Attacks[j] ?? "";
                        if (!attacks.Any(a => a.Id == id)) r.Add($"{pp}.attacks[{j}]", ValidationCode.UnknownReference, $"attaque « {x.Attacks[j]} » inconnue.");
                        else if (ids.Contains(id)) r.Add($"{pp}.attacks[{j}]", ValidationCode.DuplicateId, $"attaque « {id} » en double.");
                        else ids.Add(id);
                    }
                // Schéma 2 : la forme de la phase, un assaillant du scénario des formes, une seule fois.
                AssailantSetup? form = null;
                if (x.Form != null && version < Schema2)
                    r.Add(pp + ".form", ValidationCode.InvalidValue, $"forme de la phase : schéma {Schema2} au moins.");
                else if (x.Form != null && !hasScenario)
                    r.Add(pp + ".form", ValidationCode.InvalidValue, "forme sans scénario des formes (scenario du boss).");
                else if (x.Form is null && hasScenario)
                    Missing(r, pp + ".form", "forme de la phase (assaillant du scénario des formes)");
                else if (x.Form != null && forms != null)
                {
                    form = forms.Combatants.OfType<AssailantSetup>().FirstOrDefault(c => c.Id == x.Form);
                    if (form is null) r.Add(pp + ".form", ValidationCode.UnknownReference, $"forme « {x.Form} » : aucun assaillant de ce nom dans le scénario des formes.");
                    else if (!formIds.Add(x.Form)) r.Add(pp + ".form", ValidationCode.DuplicateId, $"forme « {x.Form} » déjà prise par une autre phase.");
                    else if (form.Placement is null) r.Add(pp + ".form", ValidationCode.InvalidValue, $"forme « {x.Form} » sans place : un scénario positionné est attendu.");
                    else if (form.Attacks.FirstOrDefault(a => !ids.Contains(a.Id)) is { } stray)
                        r.Add(pp + ".form", ValidationCode.InvalidValue, $"forme « {x.Form} » : attaque « {stray.Id} » hors des attaques de la phase.");
                    else if (Mismatch(form, ids, attacks) is string why)
                        r.Add(pp + ".form", ValidationCode.InvalidValue, $"forme « {x.Form} » : {why}");
                }
                if (r.Errors.Count == before) phases.Add(new WorldBossPhase(x.Id!, x.FromPercent!.Value, ids, form));
            }
            return phases;
        }

        /// <summary>
        /// Relecture indépendante de la PR #178 : la forme d'une phase et les attaques de la phase disent la même chose (une seule vérité) :
        /// chaque attaque de la phase est dans la forme (V3.23 : l'anneau aussi, forme du moteur 0.38.0) ; même forme au sol et mêmes
        /// dimensions (cône : portée et ouverture ; couloir : longueur et largeur ; anneau : rayons intérieur et extérieur autour de lui ;
        /// disques devant lui : cercle autour de lui ; disques sur les cibles : cercle sur la cible ; même rayon ; V3.23 : autant de disques que
        /// la phase le dit, décalés de son délai) et annonce de la même durée. Rend le motif d'un désaccord, ou null.
        /// </summary>
        private static string? Mismatch(AssailantSetup form, List<string> ids, List<WorldBossAttack> attacks)
        {
            foreach (string id in ids)
            {
                WorldBossAttack w = attacks.First(a => a.Id == id);
                AssailantAttack? f = form.Attacks.FirstOrDefault(a => a.Id == id);
                if (f is null) return $"attaque « {id} » de la phase absente de la forme.";
                if (f.TelegraphMs != w.AnnounceMs) return $"attaque « {id} » : annonce de {f.TelegraphMs} ms, {w.AnnounceMs} ms dans la phase.";
                bool same = w.Shape switch
                {
                    WorldBossShape.Cone => f.Shape == AttackShape.Cone && f.Range == w.Range && f.Angle == w.Angle,
                    WorldBossShape.Line => f.Shape == AttackShape.Line && f.Range == w.Range && f.Width == w.Width,
                    // V3.23 (moteur 0.38.0) : l'anneau du Seuil est une forme du moteur (centre sûr), autour du boss.
                    WorldBossShape.Ring => f.Shape == AttackShape.Ring && f.Radius == w.Outer && f.InnerRadius == w.Inner && f.Center == ShapeCenter.Self,
                    // V3.23 : les disques sont ceux du moteur : autant que le nombre de joueurs le permet (la forme solo en a au moins
                    // countMin), chacun décalé de staggerMs du précédent.
                    WorldBossShape.Circles => f.Shape == AttackShape.Circle && f.Radius == w.Radius
                        && f.Center == (w.Anchor == CircleAnchor.Front ? ShapeCenter.Self : ShapeCenter.Target)
                        && f.Discs.Count >= w.CountMin && f.Discs.Count <= w.CountMax
                        && f.Discs.Select((d, k) => d.DelayMs == k * w.StaggerMs).All(ok => ok),
                    _ => false,
                };
                if (!same) return $"attaque « {id} » : forme ou dimensions différentes de celles de la phase.";
            }
            return null;
        }

        private static GroundVector? Point(PointData? point, string path, Fixed radius, CombatSpace space, ValidationReport r, bool obstacles = true)
        {
            if (point is null || point.X is null || point.Z is null) { Missing(r, path, "[x, z]"); return null; }
            var g = new GroundVector(point.X.Value, point.Z.Value);
            if (obstacles)
            {
                if (ZoneValidator.Clear(g, radius, space, "du boss") is string problem) { r.Add(path, ValidationCode.OutOfRange, problem); return null; }
            }
            else if (g.X < space.Min.X || g.X > space.Max.X || g.Z < space.Min.Z || g.Z > space.Max.Z)
            { r.Add(path, ValidationCode.OutOfRange, "point hors de l'aire praticable de la zone."); return null; }
            return g;
        }

        private static bool Item(string? id, string path, ItemCatalog items, ValidationReport r)
        {
            if (id is null) { Missing(r, path, "objet"); return false; }
            if (!items.Items.Any(i => i.Id == id)) { r.Add(path, ValidationCode.UnknownReference, $"objet « {id} » inconnu du catalogue."); return false; }
            return true;
        }

        private static bool Int(int? v, string path, int min, int max, string what, ValidationReport r)
        {
            if (v is null) { Missing(r, path, what); return false; }
            if (v < min || v > max) { r.Add(path, ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}]."); return false; }
            return true;
        }

        private static bool Long(long? v, string path, long min, long max, string what, ValidationReport r)
        {
            if (v is null) { Missing(r, path, what); return false; }
            if (v < min || v > max) { r.Add(path, ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}]."); return false; }
            return true;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
