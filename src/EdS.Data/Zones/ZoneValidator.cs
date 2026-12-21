using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Validation;
using EdS.Domain;
using EdS.Domain.Collections;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Zones
{
    public sealed class SafePoint
    {
        public string Id { get; }
        public string Name { get; }
        public GroundVector Position { get; }

        internal SafePoint(string id, string name, GroundVector position)
        {
            Id = id;
            Name = name;
            Position = position;
        }
    }

    public sealed class Place
    {
        public string Id { get; }
        public string Name { get; }
        public GroundVector Min { get; }
        public GroundVector Max { get; }

        /// <summary>Sous-lot V1.8 (schéma 7, zones en mélange) : niveau minimum du lieu (1 par défaut).</summary>
        public int MinLevel { get; }

        internal Place(string id, string name, GroundVector min, GroundVector max, int minLevel = 1)
        {
            Id = id;
            Name = name;
            Min = min;
            Max = max;
            MinLevel = minLevel;
        }

        /// <summary>Le point est dans le lieu (bords compris).</summary>
        public bool Contains(GroundVector point) => point.X >= Min.X && point.X <= Max.X && point.Z >= Min.Z && point.Z <= Max.Z;
    }

    public sealed class Population
    {
        /// <summary>Créature modèle du scénario ; ses vies suivantes s'appellent <c>{Creature}_v2</c>, <c>_v3</c>…</summary>
        public string Creature { get; }

        public AssailantSetup Template { get; }
        public long RespawnMs { get; }
        public Fixed LeashRange { get; }
        public string? Loot { get; }

        /// <summary>Sous-lot V1.6 : famille de la créature (objectifs <c>defeatFamily</c>).</summary>
        public string Family { get; }

        /// <summary>Famille par défaut : l'identifiant sans ses chiffres finaux (« loup12 » donne « loup »).</summary>
        public static string DefaultFamily(string creature) => creature.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

        /// <summary>
        /// Réponses de Damien du 31 octobre 2026 (schéma 6) : créature rare de la nuit, ou null. Absente au début d'une session, elle apparaît
        /// après un signe, certaines nuits du monde (tirage par la clé de la nuit), ou quand une quête ou un contrat en cours la demande.
        /// </summary>
        public NightSpawn? Night { get; }

        /// <summary>
        /// Relecture indépendante de la PR #83 (schéma 7) : niveau propre de la créature (zones en mélange), à la place du niveau minimum de
        /// son lieu ; null : celui du lieu. Elle monte quand même jusqu'à <see cref="ZoneScaling.EaseLevels"/> niveaux sous un joueur plus fort.
        /// </summary>
        public int? Level { get; }

        /// <summary>
        /// Sous-lot V2.1 (schéma 8, jour et nuit) : moments de la journée où la créature est dans le monde, ou null (toujours là). Hors de ses
        /// heures, elle s'en va dès qu'elle est au calme (elle rentre, elle dort) et revient à sa place quand ses heures reviennent.
        /// </summary>
        public PopulationHours? Hours { get; }

        /// <summary>
        /// Sous-lot V2.4 (schéma 9, populations selon le temps) : temps où la créature est dans le monde, ou null (par tous les temps). Elle est
        /// là au début d'une session si c'est son temps (et ses heures), arrive quand il vient, et s'en va au calme quand le temps change, comme
        /// une créature hors de ses heures.
        /// </summary>
        public PopulationWeather? Weather { get; }

        /// <summary>
        /// Sous-lot V2.44.2 (décision de Damien du 20 novembre 2026) : saisons où la créature est dans le monde, ou null (toute l'année). Elles
        /// viennent du contenu saisonnier (<c>seasons.json</c> en version 2, <c>SeasonBook.ApplyTo</c>), pas du fichier de zone. Hors de ses
        /// saisons, elle s'en va au calme et n'est pas là au début d'une session ; elle revient avec sa saison.
        /// </summary>
        public PopulationSeasons? Seasons { get; }

        /// <summary>Sous-lot V2.4 : la créature dépend du moment, du temps ou de la saison (<see cref="Hours"/>, <see cref="Weather"/>, <see cref="Seasons"/>).</summary>
        public bool Timed => Hours != null || Weather != null || Seasons != null;

        /// <summary>Sous-lot V2.4 : signe de son arrivée à ses heures ou par son temps (celui des heures d'abord), ou null.</summary>
        public string? TimedSign => Hours?.Sign ?? Weather?.Sign;

        /// <summary>
        /// Sous-lot V2.26 (schéma 14, PLAN_GRANDE_CARTE.md § 2.5) : territoire, rayon autour de sa place de départ ; une créature engagée qui en
        /// sort lâche (comme pour la laisse : elle s'en va, ni mort ni butin, une vie calme la remplace chez elle). Null : pas de territoire
        /// (comme avant). Validé pour tenir dans la marge de son secteur.
        /// </summary>
        public Fixed? Territory { get; }

        /// <summary>
        /// V3.22 (schéma 19) : créature rare nommée, ou null. Comme une créature rare de la nuit, elle n'est pas là au début d'une session et
        /// arrive après son signe ; mais c'est le catalogue des rares (<c>rares.json</c>) qui dit quand elle vient (lieu, moment, temps, saison,
        /// condition, chance du jour) ; sans catalogue, seule une quête ou un contrat qui la demande la fait venir.
        /// </summary>
        public RareSpawn? Rare { get; }

        /// <summary>
        /// V3.23.26 (décision de Damien du 19 décembre 2026) : Écho de la brume, ou null. Il vient du contenu saisonnier
        /// (<c>seasons.json</c> en version 3, <c>SeasonBook.ApplyTo</c>), pas du fichier de zone : par la brume seulement (<see cref="Weather"/>),
        /// et seulement les jours où le tirage du jour, au taux de présence de la saison, le fait venir. Comme une rare, il n'est pas là au
        /// début d'une session : il arrive (son signe s'il en a un) dès qu'il est voulu.
        /// </summary>
        public MistEchoSpawn? MistEcho { get; }

        /// <summary>
        /// V3.24.7 (« Nuits de lune fendue ») : créature de la Nuit Rouge (un reflet qui marche sur les routes). Elle vient du catalogue de la
        /// lune (<c>moon.json</c>, <c>MoonBook.ApplyTo</c>), pas du fichier de zone : seulement les nuits de lune fendue, à ses heures. Comme une
        /// rare, elle n'est pas là au début d'une session : elle arrive (son signe s'il en a un) dès qu'elle est voulue.
        /// </summary>
        public bool RedNight { get; }

        /// <summary>V3.22 : la créature ne vient qu'après un signe, quand on la veut (rare de la nuit ou rare nommée ; V3.23.26 : Écho de la brume ;
        /// V3.24.7 : créature de la Nuit Rouge).</summary>
        public bool Summoned => Night != null || Rare != null || MistEcho != null || RedNight;

        internal Population(string creature, AssailantSetup template, long respawnMs, Fixed leashRange, string? loot, string? family = null, NightSpawn? night = null,
            int? level = null, PopulationHours? hours = null, PopulationWeather? weather = null, Fixed? territory = null, PopulationSeasons? seasons = null,
            RareSpawn? rare = null, MistEchoSpawn? mistEcho = null, bool redNight = false)
        {
            RedNight = redNight;
            MistEcho = mistEcho;
            Rare = rare;
            Seasons = seasons;
            Territory = territory;
            Hours = hours;
            Weather = weather;
            Level = level;
            Night = night;
            Family = family ?? DefaultFamily(creature);
            Creature = creature;
            Template = template;
            RespawnMs = respawnMs;
            LeashRange = leashRange;
            Loot = loot;
        }
    }

    /// <summary>
    /// Sous-lot V2.1 (schéma 8, jour et nuit qui changent le monde) : heures d'une population. Les moments sont ceux du temps du monde, dans
    /// l'ordre de <c>EdS.World.DayPhase</c> : nuit (22 h à 5 h), aube (5 h à 7 h), jour (7 h à 19 h), crépuscule (19 h à 22 h).
    /// </summary>
    /// <summary>V3.23.26 : un Écho de la brume : son volume de brume (contenu saisonnier) et sa place dans ce volume (0 au premier).</summary>
    public sealed class MistEchoSpawn
    {
        public string Volume { get; }
        public int Slot { get; }

        internal MistEchoSpawn(string volume, int slot)
        {
            Volume = volume ?? throw new ArgumentNullException(nameof(volume));
            if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
            Slot = slot;
        }
    }

    /// <summary>Sous-lot V2.44.2 : saisons d'une population (masque, bit = <see cref="EdS.Domain.Time.Season"/>).</summary>
    public sealed class PopulationSeasons
    {
        public int Mask { get; }

        internal PopulationSeasons(int mask) => Mask = mask;

        public bool IsActive(EdS.Domain.Time.Season season) => (Mask & (1 << (int)season)) != 0;
    }

    public sealed class PopulationHours
    {
        /// <summary>Noms des moments, dans l'ordre de <c>DayPhase</c> (indice = valeur du moment).</summary>
        public static readonly IReadOnlyList<string> PhaseNames = Array.AsReadOnly(new[] { "night", "dawn", "day", "dusk" });

        /// <summary>Moments où la créature est là : un bit par moment (bit 0 la nuit… bit 3 le crépuscule).</summary>
        public int Mask { get; }

        /// <summary>Clé du texte annoncé quand elle arrive, ou null.</summary>
        public string? Sign { get; }

        /// <summary>La créature est là au moment <paramref name="phase"/> (valeur de <c>DayPhase</c>, de 0 à 3).</summary>
        public bool IsActive(int phase) => phase >= 0 && phase < PhaseNames.Count && (Mask & (1 << phase)) != 0;

        internal PopulationHours(int mask, string? sign)
        {
            if (mask <= 0 || mask >= (1 << PhaseNames.Count) - 1) throw new ArgumentOutOfRangeException(nameof(mask));
            Mask = mask;
            Sign = sign;
        }
    }

    /// <summary>
    /// Sous-lot V2.4 (schéma 9) : temps d'une population. Les identifiants sont ceux des conditions <c>weather</c> de l'histoire (temps du monde,
    /// <c>EdS.World.WorldWeather</c>) ; « rain » vaut toute pluie (pluie fine, averse, orage).
    /// </summary>
    public sealed class PopulationWeather
    {
        /// <summary>Temps connus, dans l'ordre de <c>EdS.World.WeatherKind</c>, puis « rain ».</summary>
        public static readonly IReadOnlyList<string> KindNames = Array.AsReadOnly(new[] { "clear", "cloudy", "mist", "drizzle", "shower", "storm", "rain" });

        /// <summary>Temps où la créature est là (de 1 à 5 identifiants, sans doublon).</summary>
        public IReadOnlyList<string> Kinds { get; }

        /// <summary>Clé du texte annoncé à son arrivée, ou null.</summary>
        public string? Sign { get; }

        internal PopulationWeather(IReadOnlyList<string> kinds, string? sign)
        {
            if (kinds is null || kinds.Count == 0) throw new ArgumentOutOfRangeException(nameof(kinds));
            Kinds = kinds;
            Sign = sign;
        }
    }

    /// <summary>Sous-lot V2.1 (schéma 8) : place d'un PNJ la nuit, devant sa porte (on peut toujours lui parler).</summary>
    public sealed class NightSpot
    {
        public string Npc { get; }
        public GroundVector Position { get; }

        internal NightSpot(string npc, GroundVector position)
        {
            Npc = npc;
            Position = position;
        }
    }

    /// <summary>V3.22 (schéma 19) : venue d'une créature rare nommée (son moment est dans le catalogue des rares).</summary>
    public sealed class RareSpawn
    {
        /// <summary>Délai entre le signe et l'arrivée, en ms (multiple du tick).</summary>
        public long SignMs { get; }

        /// <summary>Clé du texte du signe.</summary>
        public string Sign { get; }

        internal RareSpawn(long signMs, string sign)
        {
            SignMs = signMs;
            Sign = sign;
        }
    }

    /// <summary>Réponses de Damien du 31 octobre 2026 (schéma 6) : apparition d'une créature rare de la nuit.</summary>
    public sealed class NightSpawn
    {
        /// <summary>Chance d'apparaître une nuit donnée, en pour cent (1 à 100).</summary>
        public int ChancePercent { get; }

        /// <summary>Délai entre le signe et l'arrivée, en ms (multiple du tick).</summary>
        public long SignMs { get; }

        /// <summary>Clé du texte du signe.</summary>
        public string Sign { get; }

        internal NightSpawn(int chancePercent, long signMs, string sign)
        {
            ChancePercent = chancePercent;
            SignMs = signMs;
            Sign = sign;
        }
    }

    public sealed class Passage
    {
        public string Id { get; }
        public string Name { get; }
        public string Obstacle { get; }

        internal Passage(string id, string name, string obstacle)
        {
            Id = id;
            Name = name;
            Obstacle = obstacle;
        }
    }

    /// <summary>Vallons agrandis (schéma 3) : genre d'une route.</summary>
    public enum RoadKind
    {
        /// <summary>Chemin de terre battue (« terre »).</summary>
        Dirt = 0,

        /// <summary>Rue pavée (« pave »).</summary>
        Cobble = 1,
    }

    /// <summary>
    /// Vallons agrandis (schéma 3, demande de Damien du 28 octobre 2026) : une route ou un chemin de la zone, ligne brisée de largeur
    /// constante dans l'aire praticable. Affichage seulement : le moteur ne la connaît pas (on y marche comme ailleurs).
    /// </summary>
    public sealed class Road
    {
        public string Id { get; }
        public RoadKind Kind { get; }
        public Fixed Width { get; }
        public IReadOnlyList<GroundVector> Points { get; }

        internal Road(string id, RoadKind kind, Fixed width, IEnumerable<GroundVector> points)
        {
            Id = id;
            Kind = kind;
            Width = width;
            Points = Frozen.List(points, nameof(points));
        }
    }

    /// <summary>Chantier V2.45.1 (schéma 15, plan de la grande carte § 3) : étage d'une zone.</summary>
    public enum ZoneFloor
    {
        /// <summary>Surface (« surface ») : la région, ses intérieurs, les scènes ; par défaut.</summary>
        Surface = 0,

        /// <summary>
        /// Dessous (« dessous ») : zone à part sous la surface (grotte, mine, crypte, égouts, galeries), reliée par des portes, avec ses
        /// créatures ; jamais un intérieur ; le voyage rapide n'y mène pas ; ni pluie, ni neige, ni monture.
        /// </summary>
        Underground = 1,

        /// <summary>
        /// V2.51 (schéma 17, plan de la grande carte § 3) : l'Envers (« envers »), reflet sombre d'une région de la surface, même grille et
        /// mêmes coordonnées (<see cref="ZoneMirror"/>), ouvert par les failles au même point ; ni un intérieur ni un dessous : il a son ciel.
        /// </summary>
        Envers = 2,
    }

    /// <summary>
    /// V2.51 (schéma 17) : reflet d'une zone de l'Envers. Son aire part des obstacles du scénario <see cref="Scenario"/> de la zone
    /// <see cref="Of"/> (mêmes obstacles par défaut), moins ceux de <see cref="Removed"/> (passages qui n'existent que dans l'Envers), plus
    /// ceux de son propre scénario (ruines effondrées, arbres morts, éclats). Même grille de région que la zone reflétée.
    /// </summary>
    public sealed class ZoneMirror
    {
        /// <summary>Obstacles retirés, au plus, par reflet.</summary>
        public const int MaxRemoved = 512;

        /// <summary>Zone de la surface reflétée (« zone.vallons »).</summary>
        public string Of { get; }

        /// <summary>Scénario de la zone reflétée (le même que le sien, vérifié avec les portes).</summary>
        public string Scenario { get; }

        /// <summary>Obstacles de la surface absents de l'Envers, dans l'ordre du fichier.</summary>
        public IReadOnlyList<string> Removed { get; }

        internal ZoneMirror(string of, string scenario, IEnumerable<string> removed)
        {
            Of = of;
            Scenario = scenario;
            Removed = Frozen.List(removed, nameof(removed));
        }
    }

    /// <summary>Chantier V2.45.1 (schéma 15) : genre d'une porte ; les deux portes qui se répondent sont du même genre. Affichage seulement.</summary>
    public enum DoorKind
    {
        /// <summary>Porte (« porte ») : par défaut.</summary>
        Door = 0,

        /// <summary>Escalier (« escalier ») : crypte, étages d'une mine.</summary>
        Stairs = 1,

        /// <summary>Puits (« puits ») : puits de mine, ascenseur.</summary>
        Shaft = 2,

        /// <summary>Trappe (« trappe ») : bouche d'égout, trappe de cave.</summary>
        Hatch = 3,

        /// <summary>Faille (« faille ») : fente des pierres du Seuil, passage de l'Envers.</summary>
        Rift = 4,
    }

    /// <summary>
    /// Intérieurs (schéma 4, choix de Damien du 28 octobre 2026 : « on fait la façon 1 ») : une porte vers une autre zone. Le personnage s'y
    /// tient pour passer (<see cref="Position"/>, à portée) et y arrive en venant de la porte <see cref="ToDoor"/> de la zone <see cref="To"/>,
    /// qui ramène à celle-ci.
    /// </summary>
    public sealed class Door
    {
        public string Id { get; }
        public string Name { get; }
        public GroundVector Position { get; }
        public string To { get; }
        public string ToDoor { get; }

        /// <summary>Bâtiment (obstacle du scénario) dont c'est la porte, ou null.</summary>
        public string? Building { get; }

        /// <summary>Chantier V2.45.1 (schéma 15) : genre de passage (porte, escalier, puits, trappe, faille) ; une porte d'avant est une porte.</summary>
        public DoorKind Kind { get; }

        /// <summary>V2.50.1 (schéma 16, grottes noyées du lac) : passage noyé (marée, plongée), ou null (passage à sec).</summary>
        public DoorWater? Water { get; }

        internal Door(string id, string name, GroundVector position, string to, string toDoor, string? building, DoorKind kind = DoorKind.Door, DoorWater? water = null)
        {
            Kind = kind;
            Water = water;
            Id = id;
            Name = name;
            Position = position;
            To = to;
            ToDoor = toDoor;
            Building = building;
        }
    }

    /// <summary>
    /// V2.50.1 (schéma 16, grottes noyées du lac, décidées au sujet 27) : eau d'une porte. Noyée à marée haute seulement (<see cref="Tide"/>,
    /// à sec à marée basse) ou toujours ; quand elle est noyée, elle se passe en plongée de <see cref="DiveMs"/> si le souffle du personnage
    /// suffit, et pas du tout sans durée de plongée. Les deux portes qui se répondent ont la même eau.
    /// </summary>
    public sealed class DoorWater : IEquatable<DoorWater>
    {
        /// <summary>Plongée la plus courte et la plus longue (ms) ; multiple de <see cref="DiveStepMs"/>.</summary>
        public const long MinDiveMs = 1_000, MaxDiveMs = 120_000, DiveStepMs = 1_000;

        /// <summary>Noyée à marée haute seulement ; faux : toujours noyée.</summary>
        public bool Tide { get; }

        /// <summary>Durée de la plongée quand elle est noyée (ms), ou null : un passage noyé ne se passe pas.</summary>
        public long? DiveMs { get; }

        internal DoorWater(bool tide, long? diveMs)
        {
            Tide = tide;
            DiveMs = diveMs;
        }

        public bool Equals(DoorWater? other) => other != null && other.Tide == Tide && other.DiveMs == DiveMs;

        public override bool Equals(object? obj) => Equals(obj as DoorWater);

        public override int GetHashCode() => unchecked((Tide ? 1 : 0) * 397 ^ (DiveMs ?? -1).GetHashCode());

        public override string ToString() => (Tide ? "marée" : "toujours noyée") + (DiveMs is long ms ? $", plongée de {ms} ms" : ", sans plongée");
    }

    /// <summary>
    /// Sous-lot 12.7 : chef de la zone. Ses formes se succèdent (quand une forme tombe, la suivante se relève à sa place) ; la première
    /// victoire sur la dernière forme donne le fait et les récompenses, une seule fois (registre du monde, clé <see cref="VictoryKey"/>) ;
    /// chaque victoire donne le butin.
    /// </summary>
    public sealed class Boss
    {
        public string Id { get; }
        public IReadOnlyList<AssailantSetup> Forms { get; }
        public string Fact { get; }
        public IReadOnlyList<(string Item, int Count)> Rewards { get; }
        public string? Loot { get; }

        internal Boss(string id, IEnumerable<AssailantSetup> forms, string fact, IEnumerable<(string, int)> rewards, string? loot)
        {
            Id = id;
            Forms = Frozen.List(forms, nameof(forms));
            Fact = fact;
            Rewards = Frozen.List(rewards, nameof(rewards));
            Loot = loot;
        }
    }

    /// <summary>
    /// Sous-lot 12.4 : zone du monde validée. Sa simulation (scénario de zone : espace, créatures de départ), ses points sûrs, ses lieux
    /// nommés, ses populations (réapparition, laisse, butin) et ses passages (obstacles qu'une étape du monde ouvre pour de bon). Valeurs
    /// provisoires de la tranche.
    /// </summary>
    public sealed class ZoneDefinition
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public string Id { get; }
        public string Name { get; }
        public string ScenarioName { get; }

        /// <summary>Simulation de la zone, tous passages fermés.</summary>
        public CombatSetup Setup { get; }

        public SafePoint Entry { get; }
        public IReadOnlyList<SafePoint> SafePoints { get; }
        public IReadOnlyList<Place> Places { get; }
        public IReadOnlyList<Population> Populations { get; }
        public IReadOnlyList<Passage> Passages { get; }

        /// <summary>Sous-lot 12.7 : chef de la zone, ou null.</summary>
        public Boss? Boss { get; }

        /// <summary>Sous-lot V1.6 (schéma 5) : autres chefs de la zone (le chef des bandits), dans l'ordre du fichier.</summary>
        public IReadOnlyList<Boss> Chiefs { get; }

        /// <summary>Sous-lot V1.6 : le chef, puis les autres chefs.</summary>
        public IReadOnlyList<Boss> Bosses { get; }

        /// <summary>V2.52 (schéma 18) : secrets de la zone (coffres, stèles de lore), dans l'ordre du fichier ; vide sans eux.</summary>
        public IReadOnlyList<ZoneSecret> Secrets { get; }

        /// <summary>V2.52 : le secret <paramref name="id"/> de la zone, ou null.</summary>
        public ZoneSecret? SecretOf(string id) => Secrets.FirstOrDefault(s => s.Id == id);

        /// <summary>V2.52 : clé du registre du monde d'un secret fouillé (« zone.envers_vallons/secret/coffre_du_sommet »).</summary>
        public string SecretKey(string secret) => $"{Id}/secret/{secret ?? throw new ArgumentNullException(nameof(secret))}";

        /// <summary>Sous-lot V1.6 : clé du registre du monde de la première victoire sur le chef <paramref name="boss"/>.</summary>
        public string VictoryKeyOf(Boss boss) => $"{Id}/boss/{(boss ?? throw new ArgumentNullException(nameof(boss))).Id}";

        /// <summary>Vallons agrandis (schéma 3) : routes et chemins, dans l'ordre du fichier (vide sans routes).</summary>
        public IReadOnlyList<Road> Roads { get; }

        /// <summary>Intérieurs (schéma 4) : la zone est un intérieur (une pièce, sans ciel). Affichage seulement.</summary>
        public bool Indoor { get; }

        /// <summary>Chantier V2.45.1 (schéma 15) : étage de la zone (surface par défaut).</summary>
        public ZoneFloor Floor { get; }

        /// <summary>Chantier V2.45.1 : la zone est un dessous (<see cref="ZoneFloor.Underground"/>).</summary>
        public bool Underground => Floor == ZoneFloor.Underground;

        /// <summary>
        /// Chantier V2.45.2 : la zone est à l'abri du ciel (un intérieur ou un dessous) : ni pluie ni neige, et l'on n'y entre pas à cheval.
        /// </summary>
        public bool Sheltered => Indoor || Underground;

        /// <summary>V2.51 : la zone est l'Envers d'une région (<see cref="ZoneFloor.Envers"/>).</summary>
        public bool Envers => Floor == ZoneFloor.Envers;

        /// <summary>V2.51 (schéma 17) : reflet de la zone de la surface (zone de l'Envers seulement), ou null.</summary>
        public ZoneMirror? Mirror { get; }

        /// <summary>Intérieurs (schéma 4) : portes vers d'autres zones, dans l'ordre du fichier (vide sans porte).</summary>
        public IReadOnlyList<Door> Doors { get; }

        /// <summary>Porte <paramref name="id"/> de la zone, ou null.</summary>
        public Door? DoorOf(string id) => Doors.FirstOrDefault(d => d.Id == id);

        /// <summary>Clé du registre du monde de la première victoire sur le chef (<c>zone.vallons/boss/gardien_du_seuil</c>).</summary>
        public string VictoryKey => Boss is { } b ? $"{Id}/boss/{b.Id}" : throw new InvalidOperationException("Zone sans chef.");

        internal ZoneDefinition(int schemaVersion, string contentVersion, string id, string name, string scenarioName, CombatSetup setup, SafePoint entry,
            IEnumerable<SafePoint> safePoints, IEnumerable<Place> places, IEnumerable<Population> populations, IEnumerable<Passage> passages, Boss? boss = null,
            IEnumerable<Road>? roads = null, bool indoor = false, IEnumerable<Door>? doors = null, IEnumerable<Boss>? chiefs = null,
            ZoneScaling? scaling = null, IEnumerable<NightSpot>? nightSpots = null, IEnumerable<WorldEventDefinition>? events = null, RegionGrid? region = null,
            ZoneFloor floor = ZoneFloor.Surface, ZoneMirror? mirror = null, IEnumerable<ZoneSecret>? secrets = null)
        {
            Secrets = Frozen.List(secrets ?? Array.Empty<ZoneSecret>(), nameof(secrets));
            Floor = floor;
            Mirror = mirror;
            Region = region;
            Events = Frozen.List(events ?? Array.Empty<WorldEventDefinition>(), nameof(events));
            NightSpots = Frozen.List(nightSpots ?? Array.Empty<NightSpot>(), nameof(nightSpots));
            Scaling = scaling;
            Boss = boss;
            Chiefs = Frozen.List(chiefs ?? Array.Empty<Boss>(), nameof(chiefs));
            Bosses = Frozen.List((boss is null ? Array.Empty<Boss>() : new[] { boss }).Concat(Chiefs), nameof(boss));
            Roads = Frozen.List(roads ?? Array.Empty<Road>(), nameof(roads));
            Indoor = indoor;
            Doors = Frozen.List(doors ?? Array.Empty<Door>(), nameof(doors));
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Id = id;
            Name = name;
            ScenarioName = scenarioName;
            Setup = setup;
            Entry = entry;
            SafePoints = Frozen.List(safePoints, nameof(safePoints));
            Places = Frozen.List(places, nameof(places));
            Populations = Frozen.List(populations, nameof(populations));
            Passages = Frozen.List(passages, nameof(passages));
        }

        /// <summary>Sous-lot V2.1 (schéma 8) : PNJ qui rentrent chez eux la nuit, dans l'ordre du fichier (vide sans eux).</summary>
        public IReadOnlyList<NightSpot> NightSpots { get; }

        /// <summary>
        /// Sous-lot V2.25.3 (schéma 13) : grille de la région (cases de 128 m, secteurs de 256 m), ou null. Données seulement : la simulation
        /// n'en dépend pas (découpage : <see cref="RegionCutting.Cut"/>).
        /// </summary>
        public RegionGrid? Region { get; }

        /// <summary>Sous-lot V2.5 (schéma 10) : événements du monde de la zone, dans l'ordre du fichier (vide sans eux).</summary>
        public IReadOnlyList<WorldEventDefinition> Events { get; }

        /// <summary>Sous-lot V2.5 : événement <paramref name="id"/> de la zone, ou null.</summary>
        public WorldEventDefinition? EventOf(string id) => Events.FirstOrDefault(e => e.Id == id);

        /// <summary>Sous-lot V2.1 : place la nuit du PNJ <paramref name="npc"/> dans cette zone, ou null (il reste où il est).</summary>
        public GroundVector? NightSpotOf(string npc) => NightSpots.FirstOrDefault(n => n.Npc == npc)?.Position;

        /// <summary>Clé du registre du monde qui marque un passage ouvert (<c>zone.vallons/passage/moulin</c>).</summary>
        public string PassageKey(string passage) => $"{Id}/passage/{passage}";

        /// <summary>
        /// Sous-lot V1.1 : clé du registre du monde qui marque un point sûr découvert (<c>zone.vallons/safe/place_du_bourg</c>), destination
        /// du voyage rapide.
        /// </summary>
        public string SafePointKey(string safePoint) => $"{Id}/safe/{safePoint}";

        public Population? PopulationOf(string creature) => Populations.FirstOrDefault(p => p.Creature == creature);

        /// <summary>Lieux qui contiennent ce point, dans l'ordre du fichier.</summary>
        public IEnumerable<Place> PlacesAt(GroundVector point) => Places.Where(p => p.Contains(point));

        /// <summary>Sous-lot V1.8 (schéma 7) : zones en mélange, ou null (les créatures gardent leurs chiffres).</summary>
        public ZoneScaling? Scaling { get; }

        /// <summary>
        /// Relecture indépendante de la PR #83 : niveau minimum de la créature <paramref name="creature"/> placée en <paramref name="point"/> :
        /// le niveau propre de sa population (<see cref="Population.Level"/>) s'il y en a un, sinon celui du lieu (<see cref="MinLevelAt"/>).
        /// </summary>
        public int OwnMinLevel(string creature, GroundVector point) =>
            Populations.FirstOrDefault(p => p.Creature == creature)?.Level ?? MinLevelAt(point);

        /// <summary>
        /// Sous-lot V1.8 : niveau minimum en ce point : le plus haut des lieux qui le contiennent (un lieu dangereux dans un lieu calme
        /// l'emporte), 1 hors de tout lieu.
        /// </summary>
        public int MinLevelAt(GroundVector point)
        {
            int level = 1;
            foreach (Place p in Places) if (p.Contains(point) && p.MinLevel > level) level = p.MinLevel;
            return level;
        }

        /// <summary>
        /// Sous-lot V1.8 (sujet 4, zones en mélange) : la zone telle qu'un personnage de niveau <paramref name="playerLevel"/> la trouve. Chaque
        /// créature (populations, créatures du scénario, formes des chefs) monte au niveau <see cref="ZoneScaling.CreatureLevel"/> ; ses PV et
        /// ses dégâts grandissent de <see cref="ZoneScaling.Scale(AssailantSetup, int, int)"/>. Sans <see cref="Scaling"/>, la zone telle quelle.
        /// Rien n'est modifié : une nouvelle définition est rendue.
        /// </summary>
        /// <summary>
        /// Sous-lot V2.44.2 : la même zone, dont les populations nommées dans <paramref name="seasons"/> ne sont là qu'en leurs saisons (contenu
        /// saisonnier validé contre cette zone). Les autres populations, la simulation et tout le reste sont repris tels quels.
        /// </summary>
        /// <summary>
        /// Sous-lot V2.41.1 : la même zone, avec en plus les attaques de caravanes <paramref name="attacks"/> (données des caravanes validées
        /// contre cette zone) parmi ses événements du monde. Tout le reste est repris tel quel.
        /// </summary>
        internal ZoneDefinition WithCaravanAttacks(IEnumerable<WorldEventDefinition> attacks) =>
            new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, Setup, Entry, SafePoints, Places, Populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events.Concat(attacks ?? throw new ArgumentNullException(nameof(attacks))).ToList(), Region, Floor, Mirror, Secrets);

        internal ZoneDefinition WithSeasons(IReadOnlyDictionary<string, PopulationSeasons> seasons)
        {
            if (seasons is null) throw new ArgumentNullException(nameof(seasons));
            var populations = Populations.Select(p => !seasons.TryGetValue(p.Creature, out PopulationSeasons s) ? p
                : new Population(p.Creature, p.Template, p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, s, p.Rare,
                    p.MistEcho, p.RedNight)).ToList();
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, Setup, Entry, SafePoints, Places, populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }

        /// <summary>
        /// V3.23.26 : la même zone, les populations de <paramref name="echoes"/> marquées Échos de la brume (contenu saisonnier en version 3,
        /// validé contre cette zone). Tout le reste est repris tel quel.
        /// </summary>
        internal ZoneDefinition WithMistEchoes(IReadOnlyDictionary<string, MistEchoSpawn> echoes)
        {
            if (echoes is null) throw new ArgumentNullException(nameof(echoes));
            var populations = Populations.Select(p => !echoes.TryGetValue(p.Creature, out MistEchoSpawn e) ? p
                : new Population(p.Creature, p.Template, p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, p.Seasons,
                    p.Rare, e, p.RedNight)).ToList();
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, Setup, Entry, SafePoints, Places, populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }

        /// <summary>
        /// V3.24.7 (« Nuits de lune fendue ») : la même zone, les populations <paramref name="creatures"/> marquées créatures de la Nuit Rouge et
        /// les failles de la lune <paramref name="rifts"/> ajoutées à ses événements du monde (catalogue de la lune validé contre cette zone).
        /// Tout le reste est repris tel quel.
        /// </summary>
        internal ZoneDefinition WithMoon(ICollection<string> creatures, IEnumerable<WorldEventDefinition> rifts)
        {
            if (creatures is null) throw new ArgumentNullException(nameof(creatures));
            if (rifts is null) throw new ArgumentNullException(nameof(rifts));
            var populations = Populations.Select(p => !creatures.Contains(p.Creature) ? p
                : new Population(p.Creature, p.Template, p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, p.Seasons,
                    p.Rare, p.MistEcho, true)).ToList();
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, Setup, Entry, SafePoints, Places, populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events.Concat(rifts).ToList(), Region, Floor, Mirror, Secrets);
        }

        /// <summary>
        /// Sous-lot V2.42.1 (décision de Damien du 21 novembre 2026) : la même zone, chaque créature placée (combattant du scénario et modèle
        /// de sa population ; ni chef ni forme de chef) renforcée au pourcentage <paramref name="percentAt"/> de sa place (100 : inchangée ;
        /// <see cref="ZoneScaling.Strengthen"/> : PV et dégâts bruts, arrondis et plafonds du réglage par niveau). La même zone si rien ne change.
        /// </summary>
        public ZoneDefinition Strengthened(Func<GroundVector, long> percentAt)
        {
            if (percentAt is null) throw new ArgumentNullException(nameof(percentAt));
            var bossForms = new HashSet<string>(Bosses.SelectMany(b => b.Forms).Select(f => f.Id), StringComparer.Ordinal);
            AssailantSetup One(AssailantSetup a)
            {
                if (bossForms.Contains(a.Id) || !(a.Placement is CombatantPlacement at)) return a;
                long percent = percentAt(at.Position);
                return percent == 100 ? a : ZoneScaling.Strengthen(a, percent);
            }
            var strong = new Dictionary<string, AssailantSetup>(StringComparer.Ordinal);
            bool changed = false;
            foreach (CombatantSetup c in Setup.Combatants)
                if (c is AssailantSetup a && !ReferenceEquals(strong[a.Id] = One(a), a)) changed = true;
            var populations = Populations.Select(p =>
            {
                AssailantSetup t = strong.TryGetValue(p.Template.Id, out AssailantSetup s) ? s : One(p.Template);
                if (ReferenceEquals(t, p.Template)) return p;
                changed = true;
                return new Population(p.Creature, t, p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, p.Seasons, p.Rare,
                    p.MistEcho, p.RedNight);
            }).ToList();
            if (!changed) return this;
            CombatSetup setup = new CombatSetup(Setup.Seed, Setup.DurationMs, Setup.Stats, Setup.Damage, Setup.Progression, Setup.Combat,
                Setup.Combatants.Select(c => c is AssailantSetup a ? strong[a.Id] : c).ToList(), Setup.Commands, Setup.Data, Setup.Space, Setup.Zone, Setup.Truces);
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, setup, Entry, SafePoints, Places, populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }

        /// <summary>
        /// V3.21 (réveil renforcé, « Érance ») : la même zone, chaque créature placée (combattant du scénario et modèle de sa population) et
        /// chaque forme de chaque chef renforcées à <paramref name="percent"/> % (<see cref="ZoneScaling.Strengthen"/> : PV et dégâts bruts,
        /// mêmes arrondis et plafonds). La même zone à 100 %.
        /// </summary>
        public ZoneDefinition Awakened(long percent) => Awakened(percent, percent);

        /// <summary>
        /// V3.24.4 (donjons héroïques) : comme <see cref="Awakened(long)"/>, avec <paramref name="healthPercent"/> % des PV et
        /// <paramref name="damagePercent"/> % des dégâts bruts (« Ennemis enragés » : les dégâts plus forts que les PV). La même zone à 100 % et 100 %.
        /// </summary>
        public ZoneDefinition Awakened(long healthPercent, long damagePercent)
        {
            if (healthPercent < 100 || healthPercent > 10_000) throw new ArgumentOutOfRangeException(nameof(healthPercent));
            if (damagePercent < 100 || damagePercent > 10_000) throw new ArgumentOutOfRangeException(nameof(damagePercent));
            if (healthPercent == 100 && damagePercent == 100) return this;
            AssailantSetup One(AssailantSetup a) => a.Placement is null ? a : ZoneScaling.Strengthen(a, healthPercent, damagePercent);
            var strong = new Dictionary<string, AssailantSetup>(StringComparer.Ordinal);
            foreach (CombatantSetup c in Setup.Combatants)
                if (c is AssailantSetup a) strong[a.Id] = One(a);
            CombatSetup setup = new CombatSetup(Setup.Seed, Setup.DurationMs, Setup.Stats, Setup.Damage, Setup.Progression, Setup.Combat,
                Setup.Combatants.Select(c => c is AssailantSetup a ? strong[a.Id] : c).ToList(), Setup.Commands, Setup.Data, Setup.Space, Setup.Zone, Setup.Truces);
            var populations = Populations.Select(p => new Population(p.Creature, strong.TryGetValue(p.Template.Id, out AssailantSetup t) ? t : One(p.Template),
                p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, p.Seasons, p.Rare, p.MistEcho, p.RedNight)).ToList();   // V3.24.7 : la créature de la Nuit Rouge ; V3.23.26 : la rare et l'Écho de la brume gardés
            Boss? StrongBoss(Boss? b) => b is null ? null : new Boss(b.Id, b.Forms.Select(One), b.Fact, b.Rewards, b.Loot);
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, setup, Entry, SafePoints, Places, populations, Passages,
                StrongBoss(Boss), Roads, Indoor, Doors, Chiefs.Select(c => StrongBoss(c)!).ToList(), Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }

        /// <summary>
        /// V3.21 (pièges des donjons) : la même zone, ses trêves complétées par <paramref name="truces"/> (les pièges, en trêve avec toutes les
        /// équipes de créatures) ; rien d'autre ne change.
        /// </summary>
        public ZoneDefinition WithTruces(IEnumerable<TeamTruce> truces)
        {
            if (truces is null) throw new ArgumentNullException(nameof(truces));
            CombatSetup setup = new CombatSetup(Setup.Seed, Setup.DurationMs, Setup.Stats, Setup.Damage, Setup.Progression, Setup.Combat,
                Setup.Combatants, Setup.Commands, Setup.Data, Setup.Space, Setup.Zone, truces);
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, setup, Entry, SafePoints, Places, Populations, Passages,
                Boss, Roads, Indoor, Doors, Chiefs, Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }

        public ZoneDefinition ForLevel(int playerLevel)
        {
            if (playerLevel < 1) throw new ArgumentOutOfRangeException(nameof(playerLevel));
            if (Scaling is not ZoneScaling s) return this;
            AssailantSetup One(AssailantSetup a, bool boss) =>
                a.Placement is CombatantPlacement at
                    ? s.Scale(a, boss ? s.BossBaseLevel : s.BaseLevel, s.CreatureLevel(OwnMinLevel(a.Id, at.Position), playerLevel))
                    : a;
            var bossForms = new HashSet<string>(Bosses.SelectMany(b => b.Forms).Select(f => f.Id), StringComparer.Ordinal);
            var scaled = new Dictionary<string, AssailantSetup>(StringComparer.Ordinal);
            foreach (CombatantSetup c in Setup.Combatants)
                if (c is AssailantSetup a) scaled[a.Id] = One(a, bossForms.Contains(a.Id));
            CombatSetup setup = new CombatSetup(Setup.Seed, Setup.DurationMs, Setup.Stats, Setup.Damage, Setup.Progression, Setup.Combat,
                Setup.Combatants.Select(c => c is AssailantSetup a ? scaled[a.Id] : c).ToList(), Setup.Commands, Setup.Data, Setup.Space, Setup.Zone, Setup.Truces);
            var populations = Populations.Select(p => new Population(p.Creature, scaled.TryGetValue(p.Template.Id, out AssailantSetup t) ? t : One(p.Template, false),
                p.RespawnMs, p.LeashRange, p.Loot, p.Family, p.Night, p.Level, p.Hours, p.Weather, p.Territory, p.Seasons, p.Rare, p.MistEcho, p.RedNight)).ToList();
            Boss? ScaleBoss(Boss? b) => b is null ? null : new Boss(b.Id, b.Forms.Select(f => One(f, true)), b.Fact, b.Rewards, b.Loot);
            return new ZoneDefinition(SchemaVersion, ContentVersion, Id, Name, ScenarioName, setup, Entry, SafePoints, Places, populations, Passages,
                ScaleBoss(Boss), Roads, Indoor, Doors, Chiefs.Select(c => ScaleBoss(c)!).ToList(), Scaling, NightSpots, Events, Region, Floor, Mirror, Secrets);
        }
    }

    public sealed class ZoneLoadResult
    {
        public ValidationReport Report { get; }
        public ZoneDefinition? Zone { get; }
        public bool IsValid => Zone != null;

        internal ZoneLoadResult(ValidationReport report, ZoneDefinition? zone)
        {
            Report = report;
            Zone = zone;
        }
    }

    /// <summary>
    /// Validateur unique des zones (<c>kind: "zone"</c>, sous-lot 12.4), contre leur scénario (déjà validé : une simulation de zone
    /// positionnée) et le catalogue des objets : identifiants uniques, points sûrs et lieux dans l'aire praticable, populations de créatures
    /// mortelles du scénario (réapparition de 1 s à 1 h, multiple du tick ; laisse de 1 à 100 m ; table de butin connue), passages sur des
    /// obstacles du scénario.
    /// </summary>
    public static partial class ZoneValidator
    {
        public const string Kind = "zone";

        /// <summary>
        /// Version 1 (sous-lot 12.4) : <c>id</c>, <c>name</c>, <c>scenario</c>, <c>entry</c>, <c>safePoints</c>, <c>places</c>, <c>populations</c>,
        /// <c>passages</c>. Version 2 (sous-lot 12.7) : <c>boss</c> facultatif (<c>id</c>, <c>scenario</c>, <c>forms</c>, <c>fact</c>, <c>rewards</c>,
        /// <c>loot</c>). Version 3 (Vallons agrandis, 28 octobre 2026) : <c>roads</c> facultatif (<c>id</c>, <c>kind</c> « terre » ou « pave »,
        /// <c>width</c> de 1 à 20 m, <c>points</c> : de 2 à 32 points dans l'aire praticable). Version 4 (intérieurs, 28 octobre 2026) :
        /// <c>indoor</c> facultatif (booléen) et <c>doors</c> facultatif (<c>id</c>, <c>name</c>, <c>position</c>, <c>to</c>, <c>toDoor</c>,
        /// <c>building</c> facultatif). Version 5 (sous-lot V1.6) : <c>chiefs</c> facultatif (autres chefs à formes, même forme que
        /// <c>boss</c>, au plus <see cref="MaxChiefs"/>) et <c>family</c> facultatif sur une population (objectifs <c>defeatFamily</c>). Version 6
        /// (réponses de Damien du 31 octobre 2026) : <c>night</c> facultatif sur une population (créature rare de la nuit : <c>chancePercent</c>,
        /// <c>signMs</c>, <c>sign</c>). Version 7 (sous-lot V1.8, zones en mélange) : <c>minLevel</c> facultatif sur un lieu (1 par défaut) et
        /// <c>scaling</c> facultatif (<c>baseLevel</c>, <c>bossBaseLevel</c>, <c>healthPerLevelPercent</c>, <c>damagePerLevelPercent</c>,
        /// <c>easeLevels</c>). Version 8 (sous-lot V2.1, jour et nuit) : <c>hours</c> facultatif sur une population (<c>phases</c> : de 1 à 3
        /// moments parmi « night », « dawn », « day », « dusk » ; <c>sign</c> facultatif ; exclusif de <c>night</c>) et <c>nightSpots</c>
        /// facultatif (<c>npc</c>, <c>position</c> : où le PNJ se tient la nuit). Version 9 (sous-lot V2.4, populations selon le temps) :
        /// <c>weather</c> facultatif sur une population (<c>kinds</c> : de 1 à 5 temps parmi « clear », « cloudy », « mist », « drizzle »,
        /// « shower », « storm », « rain » ; <c>sign</c> facultatif ; se combine avec <c>hours</c>, exclusif de <c>night</c>). Les versions 8 et 7
        /// sont encore lues (sans ces champs).
        /// </summary>
        /// <remarks>Version 10 (sous-lot V2.5, événements du monde) : <c>events</c> facultatif (voir <see cref="CheckEvents"/>) ; les versions 9, 8
        /// et 7 sont encore lues (sans eux). Version 11 (sous-lot V2.6, « le Seuil qui grandit ») : <c>scar</c> facultatif sur une faille et
        /// <c>haunts</c> facultatif sur une variante d'une faille à cicatrice (voir <see cref="CheckScar"/>) ; la version 10 est encore lue (sans
        /// eux). Version 12 (sous-lot V2.6.1, « suites du Seuil ») : propagation facultative d'une cicatrice au lieu voisin (<c>scar.spreadStage</c>,
        /// <c>scar.spreadDays</c>, <c>scar.spreadFact</c>, <c>groups[g].spreadTo</c>) ; la version 11 est encore lue (sans elle). Version 13
        /// (sous-lot V2.25.3, grande carte : cases et repère) : <c>region</c> facultatif (<c>origin</c>, <c>columns</c>, <c>rows</c> : grille de
        /// cases de 128 m et secteurs de 256 m, voir <see cref="RegionGrid"/>) ; une zone à région a des bornes relevées et des bornes par case
        /// (<see cref="MaxRegionPlaces"/>) ; la version 12 est encore lue (sans elle). Version 14 (sous-lot V2.26, secteurs de simulation) :
        /// <c>territory</c> facultatif sur une population (rayon autour de sa place de départ, voir <see cref="Population.Territory"/>) ; dans une
        /// zone à région, chaque créature peuplée part d'au moins <see cref="MinSectorInset"/> du bord de son secteur ; la version 13 est encore
        /// lue (sans eux). Version 15 (chantier V2.45.1, étages) : <c>floor</c> facultatif (« surface » ou « dessous », voir
        /// <see cref="ZoneFloor"/>), <c>kind</c> facultatif sur une porte (voir <see cref="DoorKind"/>) et bornes des portes relevées
        /// (<see cref="MaxDoors"/>, <see cref="MaxRegionDoors"/>, <see cref="MaxDoorsPerCell"/>) ; la version 14 est encore lue (sans eux, avec les
        /// bornes d'avant). Version 16 (V2.50.1, grottes noyées du lac) : <c>water</c> facultatif sur une porte (voir <see cref="DoorWater"/> :
        /// <c>tide</c>, <c>diveMs</c>) ; les deux portes qui se répondent ont la même eau ; la version 15 est encore lue (sans elle). Version 17
        /// (V2.51, l'Envers) : étage « envers » (<see cref="ZoneFloor.Envers"/>, avec une région) et <c>mirror</c> (<c>of</c>, <c>scenario</c>,
        /// <c>remove</c> : voir <see cref="ZoneMirror"/>) ; dans l'Envers, et près de toute faille, chaque créature part à 8 m au moins des
        /// portes ; une faille entre une zone et son reflet est au même point des deux côtés ; la version 16 est encore lue (sans eux). Version 18
        /// (V2.52, le contenu de l'Envers des douze lieux) : <c>secrets</c> facultatif (coffres et stèles de lore fouillés une fois : voir
        /// <see cref="ZoneSecret"/>) ; la version 17 est encore lue (sans eux).</remarks>
        /// <remarks>Version 19 (V3.22, créatures rares nommées) : <c>rare</c> facultatif sur une population (<c>signMs</c>, <c>sign</c>) :
        /// voir <see cref="RareSpawn"/> ; exclusif de <c>night</c>, <c>hours</c> et <c>weather</c> ; la version 18 est encore lue (sans lui).</remarks>
        /// <remarks>Version 20 (V3.24.2, « les Vallons se souviennent de toi ») : sur un événement du monde, <c>facts</c> et <c>notFacts</c>
        /// facultatifs (de 1 à <see cref="MaxEventFacts"/> faits : l'événement n'a lieu pour le personnage que s'il les connaît tous et n'en connaît
        /// aucun des seconds) et <c>stronger</c> facultatif (<c>fact</c>, <c>percent</c> de 101 à <see cref="MaxStrongerPercent"/> : créatures plus
        /// fortes quand le fait est connu) ; la version 19 est encore lue (sans eux).</remarks>
        /// <remarks>Version 21 (V3.24.5, « une météo qui compte ») : sorte d'événement <c>fire</c> (incendie d'un champ) et son <c>fire</c>
        /// (champ en cases, puits, rythmes du feu et des fermiers, saisons : voir <see cref="WorldEventFire"/>) ; la version 20 est encore lue
        /// (sans incendie).</remarks>
        public const int CurrentSchemaVersion = 21;

        /// <summary>V3.24.5 : version de l'incendie d'un champ (la version courante).</summary>
        public const int FireSchemaVersion = 21;

        /// <summary>V3.24.5 : version des conditions de faits des événements (V3.24.2), encore lue.</summary>
        public const int FactsSchemaVersion = 20;

        /// <summary>V3.24.2 : version des rares nommées (V3.22), encore lue.</summary>
        public const int RaresSchemaVersion = 19;

        /// <summary>V3.22 : version des secrets (V2.52), encore lue.</summary>
        public const int SecretsSchemaVersion = 18;

        /// <summary>V2.52 : version de l'Envers (étage « envers », reflet ; V2.51), encore lue.</summary>
        public const int MirrorSchemaVersion = 17;

        /// <summary>V2.52 (schéma 18) : secrets d'une zone, au plus.</summary>
        public const int MaxSecrets = 64;

        /// <summary>V2.52 (schéma 18) : dégagement d'un secret aux obstacles (on s'en approche pour fouiller).</summary>
        public static readonly Fixed SecretClearance = Fixed.FromInt(1);

        /// <summary>V2.51 : version de l'eau des portes (V2.50.1), encore lue.</summary>
        public const int WaterSchemaVersion = 16;

        /// <summary>V2.50.1 : version des étages et des genres de porte (V2.45.1), encore lue.</summary>
        public const int FloorsSchemaVersion = 15;

        /// <summary>Chantier V2.45.1 : version du territoire des populations et des secteurs (V2.26), encore lue.</summary>
        public const int TerritorySchemaVersion = 14;

        /// <summary>
        /// Sous-lot V2.26 : distance d'un point au plus proche bord de son secteur qui passe à l'intérieur de l'aire de la zone (au-delà, un
        /// autre secteur simulé) ; null si aucun bord du secteur n'est intérieur (le secteur tient toute l'aire de ce côté-là, comme le cœur
        /// des Vallons).
        /// </summary>
        public static Fixed? InnerEdgeDistance(RegionGrid region, CombatSpace area, GroundVector p)
        {
            if (!region.Contains(p)) return null;
            RegionCell cell = region.CellOf(p);
            Fixed minX = Fixed.FromInt(region.OriginX + cell.SectorColumn * RegionGrid.SectorMeters), minZ = Fixed.FromInt(region.OriginZ + cell.SectorRow * RegionGrid.SectorMeters);
            Fixed maxX = minX + Fixed.FromInt(RegionGrid.SectorMeters), maxZ = minZ + Fixed.FromInt(RegionGrid.SectorMeters);
            Fixed? best = null;
            void Edge(bool inner, Fixed d)
            {
                if (!inner) return;
                if (d < Fixed.Zero) d = Fixed.Zero;
                if (best is not Fixed b || d < b) best = d;
            }
            Edge(minX > area.Min.X, p.X - minX);
            Edge(maxX < area.Max.X, maxX - p.X);
            Edge(minZ > area.Min.Z, p.Z - minZ);
            Edge(maxZ < area.Max.Z, maxZ - p.Z);
            return best;
        }

        /// <summary>Sous-lot V2.26 : version de la région (cases et repère, V2.25.3), encore lue.</summary>
        public const int RegionSchemaVersion = 13;

        /// <summary>Sous-lot V2.26 : territoire maximal (secteur entier) et territoire au plus sans région (PLAN_GRANDE_CARTE.md § 2.5).</summary>
        public static readonly Fixed MaxTerritory = Fixed.FromInt(256), DefaultTerritory = Fixed.FromInt(40);

        /// <summary>Sous-lot V2.26 : marge d'un secteur (32 m) et distance minimale d'une créature peuplée au bord de son secteur (8 m).</summary>
        public static readonly Fixed SectorMargin = Fixed.FromInt(32), MinSectorInset = Fixed.FromInt(8);

        /// <summary>Sous-lot V2.6.1 : version encore lue (sous-ensemble de la version 12, sans propagation des cicatrices).</summary>
        public const int ScarsSchemaVersion = 11;

        /// <summary>Sous-lot V2.6 : version encore lue (sous-ensemble de la version 11, sans cicatrices).</summary>
        public const int EventsSchemaVersion = 10;

        /// <summary>Sous-lot V2.5 : version encore lue (sous-ensemble de la version 10, sans <c>events</c>).</summary>
        public const int WeatherSchemaVersion = 9;

        /// <summary>Sous-lot V2.4 : version encore lue (sous-ensemble de la version 9, sans <c>weather</c>).</summary>
        public const int PreviousSchemaVersion = 8;

        /// <summary>Sous-lot V2.1 : plus ancienne version encore lue (sous-ensemble de la version 8, sans <c>hours</c> ni <c>nightSpots</c>).</summary>
        public const int OldestSchemaVersion = 7;

        /// <summary>Sous-lot V2.1 : PNJ qui rentrent chez eux la nuit, au plus, par zone.</summary>
        public const int MaxNightSpots = 64;

        /// <summary>Schéma 6 : délai au plus entre le signe d'une créature de la nuit et son arrivée (10 min de jeu).</summary>
        public const long MaxSignMs = 600_000;

        /// <summary>Sous-lot V1.6 : autres chefs d'une zone, au plus.</summary>
        public const int MaxChiefs = 4;

        public const int MaxSafePoints = 32, MaxPlaces = 64, MaxPopulations = 256, MaxPassages = 32, MaxRoads = 32, MaxRoadPoints = 32;

        /// <summary>
        /// Intérieurs : portes d'une zone sans région, au plus ; zones reliées par des portes, au plus (<see cref="CheckDoors"/>). Chantier
        /// V2.45.1 : relevées de 16 à 64 portes (schéma 15 ; <see cref="MaxDoorsBefore15"/> avant) et de 64 à 256 zones reliées (intérieurs du
        /// Bourg, dessous et leurs niveaux, failles).
        /// </summary>
        public const int MaxDoors = 64, MaxLinkedZones = 256;

        /// <summary>Chantier V2.45.1 : portes d'une zone sans région, au plus, jusqu'au schéma 14.</summary>
        public const int MaxDoorsBefore15 = 16;

        /// <summary>
        /// Chantier V2.45.1 (décision par défaut, voir PLAN_GRANDE_CARTE.md § 3) : dans un dessous, une créature peuplée part à au moins 8 m de
        /// chaque porte (on n'arrive pas au milieu d'une meute ; même distance que les anneaux d'arrivée d'un point sûr).
        /// </summary>
        public static readonly Fixed MinDoorClearance = Fixed.FromInt(8);

        /// <summary>Intérieurs : écart au plus entre une porte et la boîte de son bâtiment (provisoire).</summary>
        public static readonly Fixed MaxDoorGap = Fixed.FromInt(2);
        public static readonly Fixed MinRoadWidth = Fixed.One, MaxRoadWidth = Fixed.FromInt(20);
        public const long MinRespawnMs = 1000, MaxRespawnMs = 3_600_000;
        public static readonly Fixed MaxLeashRange = Fixed.FromInt(100);

        /// <summary>Longueur maximale d'une créature peuplée (ses vies suivantes y ajoutent « _v&lt;nombre&gt; »).</summary>
        public const int MaxCreatureLength = 60;

        /// <summary>Rayon de l'emprise d'un personnage qui entre par un point sûr (provisoire, celui des scénarios).</summary>
        public static readonly Fixed CharacterRadius = Fixed.Parse("0.5");

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex ScenarioPath = new Regex(@"^[a-z0-9_]+(/[a-z0-9_]+)*\z", RegexOptions.CultureInvariant);

        /// <summary>Schéma 6 : clé de texte du signe d'une créature de la nuit (« text.… »).</summary>
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Sous-lot V2.1 : identifiant d'un PNJ de l'histoire (« npc.odile »).</summary>
        private static readonly Regex NpcId = new Regex(@"^npc\.[a-z0-9_]+\z", RegexOptions.CultureInvariant);

        /// <summary>Suffixe réservé aux vies suivantes d'une créature (<c>_v2</c>…).</summary>
        private static readonly Regex LifeSuffix = new Regex(@"_v[0-9]+\z", RegexOptions.CultureInvariant);

        public static bool IsScenarioPath(string? path) => path != null && path.Length <= 200 && ScenarioPath.IsMatch(path);

        /// <param name="scenario">Simulation de la zone, chargée depuis <c>data.scenario</c> (null si elle n'a pas pu l'être : l'erreur est déjà au rapport).</param>
        /// <param name="bossScenario">Sous-lot 12.7 : scénario des formes du chef, chargé depuis <c>data.boss.scenario</c> (null sans chef, ou s'il n'a
        /// pas pu l'être : l'erreur est déjà au rapport).</param>
        /// <param name="chiefScenarios">Sous-lot V1.6 : scénario des formes de chaque autre chef (<c>data.chiefs</c>), dans l'ordre (null pour un
        /// scénario qui n'a pas pu être chargé).</param>
        public static ZoneLoadResult Validate(ZoneDocument document, CombatSetup? scenario, ItemCatalog items, ValidationReport? report = null,
            CombatSetup? bossScenario = null, IReadOnlyList<CombatSetup?>? chiefScenarios = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (items is null) throw new ArgumentNullException(nameof(items));
            report ??= new ValidationReport();
            // Sous-lot V2.1 : la version 7 est encore lue (sans heures de population ni places de nuit) ; sous-lot V2.4 : la version 8 aussi
            // (sans temps de population).
            // Sous-lot V2.5 : la version 9 aussi (sans événements).
            // Sous-lot V2.6 : la version 10 aussi (sans cicatrices). Sous-lot V2.6.1 : la version 11 aussi (sans propagation).
            int supported = document.SchemaVersion == OldestSchemaVersion || document.SchemaVersion == PreviousSchemaVersion
                || document.SchemaVersion == WeatherSchemaVersion || document.SchemaVersion == EventsSchemaVersion || document.SchemaVersion == ScarsSchemaVersion
                || document.SchemaVersion == SpreadSchemaVersion   // sous-lot V2.25.3 : la version 12 aussi (sans région)
                || document.SchemaVersion == RegionSchemaVersion   // sous-lot V2.26 : la version 13 aussi (sans territoire)
                || document.SchemaVersion == TerritorySchemaVersion   // chantier V2.45.1 : la version 14 aussi (sans étage)
                || document.SchemaVersion == FloorsSchemaVersion   // V2.50.1 : la version 15 aussi (sans eau aux portes)
                || document.SchemaVersion == WaterSchemaVersion   // V2.51 : la version 16 aussi (sans Envers)
                || document.SchemaVersion == MirrorSchemaVersion   // V2.52 : la version 17 aussi (sans secrets)
                || document.SchemaVersion == SecretsSchemaVersion   // V3.22 : la version 18 aussi (sans rares nommées)
                || document.SchemaVersion == RaresSchemaVersion   // V3.24.2 : la version 19 aussi (sans conditions de faits des événements)
                || document.SchemaVersion == FactsSchemaVersion   // V3.24.5 : la version 20 aussi (sans incendie)
                ? document.SchemaVersion!.Value : CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, supported, report))
                return new ZoneLoadResult(report, null);
            bool schema8 = document.SchemaVersion >= PreviousSchemaVersion;
            bool schema9 = document.SchemaVersion >= WeatherSchemaVersion;
            bool schema10 = document.SchemaVersion >= EventsSchemaVersion;
            bool schema11 = document.SchemaVersion >= ScarsSchemaVersion;
            bool schema12 = document.SchemaVersion >= SpreadSchemaVersion;   // sous-lot V2.6.1 : propagation des cicatrices
            bool schema13 = document.SchemaVersion >= RegionSchemaVersion;   // sous-lot V2.25.3 : région (cases et repère)
            bool schema14 = document.SchemaVersion >= TerritorySchemaVersion;   // sous-lot V2.26 : territoire des populations, secteurs
            bool schema15 = document.SchemaVersion >= FloorsSchemaVersion;   // chantier V2.45.1 : étages, genres de porte, bornes relevées
            bool schema16 = document.SchemaVersion >= WaterSchemaVersion;   // V2.50.1 : eau des portes (marée, plongée)
            bool schema17 = document.SchemaVersion >= MirrorSchemaVersion;   // V2.51 : l'Envers (étage, reflet)
            bool schema18 = document.SchemaVersion >= SecretsSchemaVersion;   // V2.52 : secrets
            bool schema19 = document.SchemaVersion >= RaresSchemaVersion;   // V3.22 : créatures rares nommées
            bool schema20 = document.SchemaVersion >= FactsSchemaVersion;   // V3.24.2 : conditions de faits des événements
            bool schema21 = document.SchemaVersion >= FireSchemaVersion;   // V3.24.5 : incendie d'un champ
            ZoneData? d = document.Data;
            if (d is null)
            {
                Missing(report, "$.data", "zone");
                return new ZoneLoadResult(report, null);
            }
            if (d.Id is null) Missing(report, "$.data.id", "identifiant « zone.… »");
            else if (!SaveValidator.IsZoneId(d.Id)) report.Add("$.data.id", ValidationCode.InvalidValue, $"identifiant de zone « {d.Id} » invalide : « zone.<nom> » attendu.");
            if (string.IsNullOrWhiteSpace(d.Name)) Missing(report, "$.data.name", "nom affiché");
            if (d.Scenario is null) Missing(report, "$.data.scenario", "scénario de zone, chemin sous scenarios/ sans extension");
            else if (!IsScenarioPath(d.Scenario)) report.Add("$.data.scenario", ValidationCode.InvalidValue, $"chemin de scénario « {d.Scenario} » invalide.");
            else if (scenario != null && (!scenario.Zone || scenario.Space is null))
                report.Add("$.data.scenario", ValidationCode.InvalidValue, "le scénario d'une zone doit être une simulation de zone positionnée (zone: true, bloc space).");
            CombatSpace? space = scenario is { Zone: true } ? scenario.Space : null;

            // Sous-lot V2.25.3 (schéma 13) : grille de la région ; ses bornes (au total et par case) remplacent celles d'une zone seule.
            RegionGrid? region = null;
            bool regional = d.Region != null;
            if (d.Region != null)
            {
                if (!schema13) report.Add("$.data.region", ValidationCode.InvalidValue, $"région : schéma {RegionSchemaVersion} attendu.");
                else region = CheckRegion(d.Region, space, report);
            }
            int maxPlaces = regional ? MaxRegionPlaces : MaxPlaces;
            int maxDoors = regional ? (schema15 ? MaxRegionDoors : MaxRegionDoorsBefore15) : (schema15 ? MaxDoors : MaxDoorsBefore15);
            // Chantier V2.45.1 (schéma 15) : étage de la zone ; un dessous n'est jamais un intérieur.
            ZoneFloor floor = ZoneFloor.Surface;
            if (d.Floor != null)
            {
                if (!schema15) report.Add("$.data.floor", ValidationCode.InvalidValue, $"étage d'une zone : schéma {FloorsSchemaVersion} attendu.");
                else if (d.Floor == "dessous") floor = ZoneFloor.Underground;
                else if (d.Floor == "envers" && schema17) floor = ZoneFloor.Envers;   // V2.51 (schéma 17)
                else if (d.Floor == "envers") report.Add("$.data.floor", ValidationCode.InvalidValue, $"étage « envers » : schéma {MirrorSchemaVersion} attendu.");
                else if (d.Floor != "surface") report.Add("$.data.floor", ValidationCode.InvalidValue,
                    $"étage « {d.Floor} » inconnu : « surface », « dessous »{(schema17 ? " ou « envers »" : string.Empty)} attendu.");
                if (floor == ZoneFloor.Underground && d.Indoor == true)
                    report.Add("$.data.indoor", ValidationCode.InvalidValue, "un dessous n'est pas un intérieur (indoor: false attendu).");
                if (floor == ZoneFloor.Envers && d.Indoor == true)
                    report.Add("$.data.indoor", ValidationCode.InvalidValue, "l'Envers n'est pas un intérieur (indoor: false attendu).");
            }
            // V2.51 (schéma 17) : l'Envers est le reflet d'une région ; seul l'Envers a un reflet.
            ZoneMirror? mirror = null;
            if (floor == ZoneFloor.Envers && d.Region is null)
                report.Add("$.data.region", ValidationCode.MissingField, "l'Envers est une couche de région : « region » attendu (la grille de la zone reflétée).");
            if (d.Mirror is null)
            {
                if (floor == ZoneFloor.Envers) Missing(report, "$.data.mirror", "reflet de la zone de la surface (of, scenario, remove)");
            }
            else if (!schema17) report.Add("$.data.mirror", ValidationCode.InvalidValue, $"reflet d'une zone : schéma {MirrorSchemaVersion} attendu.");
            else if (floor != ZoneFloor.Envers) report.Add("$.data.mirror", ValidationCode.InvalidValue, "seule une zone de l'Envers (floor: « envers ») a un reflet.");
            else mirror = CheckMirror(d.Mirror, d.Id, report);
            int maxRoads = regional ? MaxRegionRoads : MaxRoads, maxRoadPoints = regional ? MaxRegionRoadPoints : MaxRoadPoints;
            var placeIndices = new List<int>();
            var roadIndices = new List<int>();
            var doorIndices = new List<int>();

            bool Inside(GroundVector p) => space is null || (p.X >= space.Min.X && p.X <= space.Max.X && p.Z >= space.Min.Z && p.Z <= space.Max.Z);

            var safePoints = new List<SafePoint>();
            if (d.SafePoints is null) Missing(report, "$.data.safePoints", "points sûrs");
            else
            {
                if (d.SafePoints.Count < 1 || d.SafePoints.Count > MaxSafePoints)
                    report.Add("$.data.safePoints", ValidationCode.OutOfRange, $"{d.SafePoints.Count} points sûrs, de 1 à {MaxSafePoints} attendus.");
                for (int i = 0; i < d.SafePoints.Count; i++)
                {
                    string path = $"$.data.safePoints[{i}]";
                    if (d.SafePoints[i] is not SafePointData s) { Missing(report, path, "point sûr"); continue; }
                    bool ok = CheckId(s.Id, path + ".id", safePoints.Select(x => x.Id), report) & CheckName(s.Name, path + ".name", report);
                    if (!CheckPoint(s.Position, path + ".position", "[x, z]", report)) ok = false;
                    else if (!Inside(Point(s.Position!))) { report.Add(path + ".position", ValidationCode.OutOfRange, "point sûr hors de l'aire praticable de la zone."); ok = false; }
                    else if (scenario is { Zone: true } && space != null && Footprint(Point(s.Position!), scenario, space) is string why)
                    { report.Add(path + ".position", ValidationCode.InvalidValue, why); ok = false; }
                    if (ok) safePoints.Add(new SafePoint(s.Id!, s.Name!, Point(s.Position!)));
                }
            }
            SafePoint? entry = null;
            if (d.Entry is null) Missing(report, "$.data.entry", "point sûr d'entrée");
            else if ((entry = safePoints.FirstOrDefault(p => p.Id == d.Entry)) is null && report.IsValid)
                report.Add("$.data.entry", ValidationCode.UnknownReference, $"point sûr inconnu « {d.Entry} ».");

            var places = new List<Place>();
            if (d.Places is null) Missing(report, "$.data.places", "lieux nommés, éventuellement vide");
            else
            {
                if (d.Places.Count > maxPlaces) report.Add("$.data.places", ValidationCode.LimitExceeded, $"{d.Places.Count} lieux, au plus {maxPlaces}.");
                for (int i = 0; i < d.Places.Count; i++)
                {
                    string path = $"$.data.places[{i}]";
                    if (d.Places[i] is not PlaceData p) { Missing(report, path, "lieu"); continue; }
                    bool ok = CheckId(p.Id, path + ".id", places.Select(x => x.Id), report) & CheckName(p.Name, path + ".name", report);
                    if (!CheckPoint(p.Min, path + ".min", "coin sud-ouest [x, z]", report)) ok = false;
                    if (!CheckPoint(p.Max, path + ".max", "coin nord-est [x, z]", report)) ok = false;
                    if (ok)
                    {
                        GroundVector min = Point(p.Min!), max = Point(p.Max!);
                        if (min.X >= max.X || min.Z >= max.Z) { report.Add(path + ".max", ValidationCode.InvalidValue, "coin nord-est attendu au nord-est du coin sud-ouest."); ok = false; }
                        else if (!Inside(min) || !Inside(max)) { report.Add(path, ValidationCode.OutOfRange, "lieu hors de l'aire praticable de la zone."); ok = false; }
                        // Sous-lot V1.8 (schéma 7) : niveau minimum, de 1 au niveau maximal des règles.
                        int maxLevel = scenario?.Progression.MaxLevel ?? EdS.Domain.Builds.ProgressionRules.MaxLevelLimit;
                        if (p.MinLevel is int ml && (ml < 1 || ml > maxLevel))
                        {
                            report.Add(path + ".minLevel", ValidationCode.OutOfRange, $"niveau minimum hors de [1, {maxLevel}].");
                            ok = false;
                        }
                        if (ok)
                        {
                            places.Add(new Place(p.Id!, p.Name!, min, max, p.MinLevel ?? 1));
                            placeIndices.Add(i);
                        }
                    }
                }
            }

            var populations = new List<Population>();
            if (d.Populations is null) Missing(report, "$.data.populations", "populations, éventuellement vide");
            else
            {
                if (d.Populations.Count > MaxPopulations) report.Add("$.data.populations", ValidationCode.LimitExceeded, $"{d.Populations.Count} populations, au plus {MaxPopulations}.");
                long tick = scenario?.Combat.TickMilliseconds ?? 1;
                var creatures = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < d.Populations.Count; i++)
                {
                    string path = $"$.data.populations[{i}]";
                    if (d.Populations[i] is not PopulationData p) { Missing(report, path, "population"); continue; }
                    bool ok = true;
                    AssailantSetup? template = null;
                    if (p.Creature is null) { Missing(report, path + ".creature", "créature du scénario"); ok = false; }
                    else if (LifeSuffix.IsMatch(p.Creature) || p.Creature.Length > MaxCreatureLength)
                    {
                        report.Add(path + ".creature", ValidationCode.InvalidValue, $"identifiant réservé : « _v<nombre> » final désigne les vies suivantes d'une créature ({MaxCreatureLength} caractères au plus).");
                        ok = false;
                    }
                    else if (!creatures.Add(p.Creature)) { report.Add(path + ".creature", ValidationCode.DuplicateId, $"créature « {p.Creature} » déjà peuplée plus haut."); ok = false; }
                    else if (scenario != null)
                    {
                        template = scenario.Combatants.FirstOrDefault(c => c.Id == p.Creature) as AssailantSetup;
                        if (template is null) { report.Add(path + ".creature", ValidationCode.UnknownReference, $"créature « {p.Creature} » absente du scénario (assaillant attendu)."); ok = false; }
                        else if (template.Health is null || template.Placement is null)
                        {
                            report.Add(path + ".creature", ValidationCode.InvalidValue, "une créature peuplée est mortelle (health) et placée.");
                            ok = false;
                        }
                    }
                    if (p.RespawnMs is null) { Missing(report, path + ".respawnMs", "délai de réapparition en ms"); ok = false; }
                    else if (p.RespawnMs < MinRespawnMs || p.RespawnMs > MaxRespawnMs)
                    { report.Add(path + ".respawnMs", ValidationCode.OutOfRange, $"réapparition hors de [{MinRespawnMs}, {MaxRespawnMs}] ms."); ok = false; }
                    else if (p.RespawnMs % tick != 0)
                    { report.Add(path + ".respawnMs", ValidationCode.InvalidValue, $"{p.RespawnMs} ms n'est pas un multiple de la durée du tick ({tick} ms)."); ok = false; }
                    if (p.LeashRange is null) { Missing(report, path + ".leashRange", "laisse en mètres"); ok = false; }
                    else if (p.LeashRange <= Fixed.Zero || p.LeashRange > MaxLeashRange)
                    { report.Add(path + ".leashRange", ValidationCode.OutOfRange, $"laisse hors de ]0, {MaxLeashRange}] m."); ok = false; }
                    if (p.Loot != null && !items.TryGetLoot(p.Loot, out _))
                    { report.Add(path + ".loot", ValidationCode.UnknownReference, $"table de butin inconnue « {p.Loot} »."); ok = false; }
                    if (p.Family != null && (p.Family.Length > 64 || !LocalId.IsMatch(p.Family)))
                    { report.Add(path + ".family", ValidationCode.InvalidValue, $"famille « {p.Family} » mal formée."); ok = false; }
                    // Réponses de Damien du 31 octobre 2026 (schéma 6) : créature rare de la nuit.
                    NightSpawn? night = null;
                    if (p.Night is NightData n)
                    {
                        string np = path + ".night";
                        bool nok = true;
                        if (n.ChancePercent is null) { Missing(report, np + ".chancePercent", "chance par nuit, en pour cent"); nok = false; }
                        else if (n.ChancePercent < 1 || n.ChancePercent > 100) { report.Add(np + ".chancePercent", ValidationCode.OutOfRange, "chance hors de [1, 100] %."); nok = false; }
                        if (n.SignMs is null) { Missing(report, np + ".signMs", "délai entre le signe et l'arrivée, en ms"); nok = false; }
                        else if (n.SignMs < 0 || n.SignMs > MaxSignMs) { report.Add(np + ".signMs", ValidationCode.OutOfRange, $"délai hors de [0, {MaxSignMs}] ms."); nok = false; }
                        else if (n.SignMs % tick != 0) { report.Add(np + ".signMs", ValidationCode.InvalidValue, $"{n.SignMs} ms n'est pas un multiple de la durée du tick ({tick} ms)."); nok = false; }
                        if (n.Sign is null) { Missing(report, np + ".sign", "clé du texte du signe"); nok = false; }
                        else if (n.Sign.Length > 200 || !TextKey.IsMatch(n.Sign)) { report.Add(np + ".sign", ValidationCode.InvalidValue, $"clé de texte « {n.Sign} » mal formée : « text.… »."); nok = false; }
                        if (nok) night = new NightSpawn((int)n.ChancePercent!.Value, n.SignMs!.Value, n.Sign!);
                        else ok = false;
                    }
                    // Sous-lot V2.1 (schéma 8) : heures de la population (loups de la nuit, échos, bêtes qui dorment la nuit).
                    PopulationHours? hours = null;
                    if (p.Hours is HoursData h)
                    {
                        if (!schema8) { report.Add(path + ".hours", ValidationCode.InvalidValue, $"heures d'une population : schéma {PreviousSchemaVersion} attendu."); ok = false; }
                        else if (p.Night != null) { report.Add(path + ".hours", ValidationCode.InvalidValue, "« hours » et « night » ne vont pas ensemble : une créature rare de la nuit a déjà ses heures."); ok = false; }
                        else if ((hours = CheckHours(h, path + ".hours", report)) is null) ok = false;
                    }
                    // Sous-lot V2.4 (schéma 9) : temps de la population (loups et échos de la brume, cerfs qui s'abritent de l'averse).
                    PopulationWeather? weather = null;
                    if (p.Weather is WeatherData wd)
                    {
                        if (!schema9) { report.Add(path + ".weather", ValidationCode.InvalidValue, $"temps d'une population : schéma {WeatherSchemaVersion} attendu."); ok = false; }
                        else if (p.Night != null) { report.Add(path + ".weather", ValidationCode.InvalidValue, "« weather » et « night » ne vont pas ensemble : une créature rare de la nuit vient par tous les temps."); ok = false; }
                        else if ((weather = CheckWeather(wd, path + ".weather", report)) is null) ok = false;
                    }
                    // V3.22 (schéma 19) : créature rare nommée (son moment est dans le catalogue des rares).
                    RareSpawn? rare = null;
                    if (p.Rare is RareSpawnData rd)
                    {
                        string rp = path + ".rare";
                        bool rok = true;
                        if (!schema19) { report.Add(rp, ValidationCode.InvalidValue, $"créature rare nommée : schéma {RaresSchemaVersion} attendu."); rok = false; }
                        else if (p.Night != null || p.Hours != null || p.Weather != null)
                        { report.Add(rp, ValidationCode.InvalidValue, "« rare » ne va ni avec « night », ni avec « hours », ni avec « weather » : son moment est dans le catalogue des rares."); rok = false; }
                        if (rd.SignMs is null) { Missing(report, rp + ".signMs", "délai entre le signe et l'arrivée, en ms"); rok = false; }
                        else if (rd.SignMs < 0 || rd.SignMs > MaxSignMs) { report.Add(rp + ".signMs", ValidationCode.OutOfRange, $"délai hors de [0, {MaxSignMs}] ms."); rok = false; }
                        else if (rd.SignMs % tick != 0) { report.Add(rp + ".signMs", ValidationCode.InvalidValue, $"{rd.SignMs} ms n'est pas un multiple de la durée du tick ({tick} ms)."); rok = false; }
                        if (rd.Sign is null) { Missing(report, rp + ".sign", "clé du texte du signe"); rok = false; }
                        else if (rd.Sign.Length > 200 || !TextKey.IsMatch(rd.Sign)) { report.Add(rp + ".sign", ValidationCode.InvalidValue, $"clé de texte « {rd.Sign} » mal formée : « text.… »."); rok = false; }
                        // Une rare nommée n'est jamais présente au départ : sa créature du scénario arrive en route (arrivalMs), et une session ne
                        // la fait venir que par le catalogue des rares (elle ne prend pas de place de départ, bornée à combat.limits.maxCombatants).
                        if (template != null && template.ArrivalMs is null)
                        { report.Add(path + ".creature", ValidationCode.InvalidValue, $"« {p.Creature} » est une rare nommée : sa créature du scénario arrive en route (arrivalMs), jamais présente au départ."); rok = false; }
                        if (rok) rare = new RareSpawn(rd.SignMs!.Value, rd.Sign!);
                        else ok = false;
                    }
                    // Relecture de la PR #83 (schéma 7) : niveau propre, de 1 au niveau maximal des règles.
                    int maxPopulationLevel = scenario?.Progression.MaxLevel ?? EdS.Domain.Builds.ProgressionRules.MaxLevelLimit;
                    if (p.Level is int pl && (pl < 1 || pl > maxPopulationLevel))
                    { report.Add(path + ".level", ValidationCode.OutOfRange, $"niveau propre hors de [1, {maxPopulationLevel}]."); ok = false; }
                    // Sous-lot V2.26 (schéma 14) : territoire. Sans région, au plus 40 m ; avec une région, la créature part d'au moins 8 m du bord
                    // de son secteur et son territoire tient dans la marge de 32 m au-delà de ce bord (une créature ne dépasse jamais la marge).
                    if (p.Territory is Fixed territory)
                    {
                        if (!schema14) { report.Add(path + ".territory", ValidationCode.InvalidValue, $"territoire d'une population : schéma {TerritorySchemaVersion} attendu."); ok = false; }
                        else if (territory <= Fixed.Zero || territory > MaxTerritory)
                        { report.Add(path + ".territory", ValidationCode.OutOfRange, $"territoire hors de ]0, {MaxTerritory}] m."); ok = false; }
                        else if (region is null && territory > DefaultTerritory)
                        { report.Add(path + ".territory", ValidationCode.OutOfRange, $"territoire de plus de {DefaultTerritory} m : seulement dans une zone à région, s'il tient dans la marge de son secteur."); ok = false; }
                        else if (region != null && space != null && template?.Placement is { } start && InnerEdgeDistance(region, space, start.Position) is Fixed edge
                            && territory > checked(edge + SectorMargin))
                        {
                            report.Add(path + ".territory", ValidationCode.OutOfRange,
                                $"territoire de {territory} m : au plus la distance de sa place au bord de son secteur plus la marge de {SectorMargin} m ({edge + SectorMargin} m).");
                            ok = false;
                        }
                    }
                    if (schema14 && region != null && space != null && template?.Placement is { } placed && region.Contains(placed.Position)
                        && InnerEdgeDistance(region, space, placed.Position) is Fixed inset && inset < MinSectorInset)
                    {
                        report.Add(path + ".creature", ValidationCode.OutOfRange,
                            $"créature à moins de {MinSectorInset} m du bord de son secteur ({region.CellOf(placed.Position).SectorName}) : une population part de l'intérieur de son secteur.");
                        ok = false;
                    }
                    if (ok && template != null) populations.Add(new Population(p.Creature!, template, p.RespawnMs!.Value, p.LeashRange!.Value, p.Loot, p.Family, night, p.Level, hours, weather, p.Territory, rare: rare));
                }
            }

            var passages = new List<Passage>();
            if (d.Passages is null) Missing(report, "$.data.passages", "passages, éventuellement vide");
            else
            {
                if (d.Passages.Count > MaxPassages) report.Add("$.data.passages", ValidationCode.LimitExceeded, $"{d.Passages.Count} passages, au plus {MaxPassages}.");
                for (int i = 0; i < d.Passages.Count; i++)
                {
                    string path = $"$.data.passages[{i}]";
                    if (d.Passages[i] is not PassageData p) { Missing(report, path, "passage"); continue; }
                    bool ok = CheckId(p.Id, path + ".id", passages.Select(x => x.Id), report) & CheckName(p.Name, path + ".name", report);
                    if (p.Obstacle is null) { Missing(report, path + ".obstacle", "obstacle du scénario qui ferme le passage"); ok = false; }
                    else if (passages.Any(x => x.Obstacle == p.Obstacle)) { report.Add(path + ".obstacle", ValidationCode.DuplicateId, $"obstacle « {p.Obstacle} » déjà un passage."); ok = false; }
                    else if (space != null && space.Obstacles.All(o => o.Id != p.Obstacle))
                    { report.Add(path + ".obstacle", ValidationCode.UnknownReference, $"obstacle « {p.Obstacle} » absent de l'espace du scénario."); ok = false; }
                    if (ok) passages.Add(new Passage(p.Id!, p.Name!, p.Obstacle!));
                }
            }

            var roads = new List<Road>();
            if (d.Roads != null)
            {
                if (d.Roads.Count > maxRoads) report.Add("$.data.roads", ValidationCode.LimitExceeded, $"{d.Roads.Count} routes, au plus {maxRoads}.");
                for (int i = 0; i < d.Roads.Count; i++)
                {
                    string path = $"$.data.roads[{i}]";
                    if (d.Roads[i] is not RoadData r) { Missing(report, path, "route"); continue; }
                    bool ok = CheckId(r.Id, path + ".id", roads.Select(x => x.Id), report);
                    RoadKind kind = RoadKind.Dirt;
                    if (r.Kind is null) { Missing(report, path + ".kind", "genre : « terre » ou « pave »"); ok = false; }
                    else if (r.Kind == "terre") kind = RoadKind.Dirt;
                    else if (r.Kind == "pave") kind = RoadKind.Cobble;
                    else { report.Add(path + ".kind", ValidationCode.InvalidValue, $"genre de route « {r.Kind} » inconnu : « terre » ou « pave »."); ok = false; }
                    if (r.Width is null) { Missing(report, path + ".width", "largeur en mètres"); ok = false; }
                    else if (r.Width < MinRoadWidth || r.Width > MaxRoadWidth)
                    { report.Add(path + ".width", ValidationCode.OutOfRange, $"largeur hors de [{MinRoadWidth}, {MaxRoadWidth}] m."); ok = false; }
                    var points = new List<GroundVector>();
                    if (r.Points is null) { Missing(report, path + ".points", "points de la route [x, z]"); ok = false; }
                    else if (r.Points.Count < 2 || r.Points.Count > maxRoadPoints)
                    { report.Add(path + ".points", ValidationCode.OutOfRange, $"{r.Points.Count} points, de 2 à {maxRoadPoints} attendus."); ok = false; }
                    else
                        for (int j = 0; j < r.Points.Count; j++)
                        {
                            string pp = $"{path}.points[{j}]";
                            if (!CheckPoint(r.Points[j], pp, "[x, z]", report)) { ok = false; continue; }
                            GroundVector point = Point(r.Points[j]!);
                            if (!Inside(point)) { report.Add(pp, ValidationCode.OutOfRange, "point de route hors de l'aire praticable de la zone."); ok = false; }
                            else if (points.Count > 0 && points[points.Count - 1] == point) { report.Add(pp, ValidationCode.InvalidValue, "deux points de suite confondus."); ok = false; }
                            else points.Add(point);
                        }
                    if (ok)
                    {
                        roads.Add(new Road(r.Id!, kind, r.Width!.Value, points));
                        roadIndices.Add(i);
                    }
                }
            }

            var doors = new List<Door>();
            if (d.Doors != null)
            {
                if (d.Doors.Count > maxDoors) report.Add("$.data.doors", ValidationCode.LimitExceeded, $"{d.Doors.Count} portes, au plus {maxDoors}.");
                for (int i = 0; i < d.Doors.Count; i++)
                {
                    string path = $"$.data.doors[{i}]";
                    if (d.Doors[i] is not DoorData door) { Missing(report, path, "porte"); continue; }
                    bool ok = CheckId(door.Id, path + ".id", doors.Select(x => x.Id), report) & CheckName(door.Name, path + ".name", report);
                    bool placed = false;
                    if (!CheckPoint(door.Position, path + ".position", "place de la porte [x, z]", report)) ok = false;
                    else if (!Inside(Point(door.Position!))) { report.Add(path + ".position", ValidationCode.OutOfRange, "porte hors de l'aire praticable de la zone."); ok = false; }
                    // On arrive par la porte comme par un point sûr : l'emprise d'un personnage doit y tenir.
                    else if (scenario is { Zone: true } && space != null && Footprint(Point(door.Position!), scenario, space) is string why)
                    { report.Add(path + ".position", ValidationCode.InvalidValue, why); ok = false; }
                    else placed = true;
                    if (door.To is null) { Missing(report, path + ".to", "zone où mène la porte"); ok = false; }
                    else if (!SaveValidator.IsZoneId(door.To)) { report.Add(path + ".to", ValidationCode.InvalidValue, $"identifiant de zone « {door.To} » invalide : « zone.<nom> » attendu."); ok = false; }
                    else if (door.To == d.Id) { report.Add(path + ".to", ValidationCode.InvalidValue, "une porte mène à une autre zone."); ok = false; }
                    if (door.ToDoor is null) { Missing(report, path + ".toDoor", "porte d'arrivée dans l'autre zone"); ok = false; }
                    else if (door.ToDoor.Length > 64 || !LocalId.IsMatch(door.ToDoor)) { report.Add(path + ".toDoor", ValidationCode.InvalidValue, $"identifiant de porte « {door.ToDoor} » invalide."); ok = false; }
                    if (door.Building != null)
                    {
                        SpaceObstacle? building = space?.Obstacles.FirstOrDefault(o => o.Id == door.Building);
                        if (space != null && building is null) { report.Add(path + ".building", ValidationCode.UnknownReference, $"obstacle « {door.Building} » absent de l'espace du scénario."); ok = false; }
                        // Relecture indépendante : l'écart n'est mesuré que pour une porte posée dans l'aire (une place hors de l'aire est déjà refusée).
                        else if (building != null && placed && Gap(Point(door.Position!), building) > MaxDoorGap)
                        { report.Add(path + ".position", ValidationCode.OutOfRange, $"porte à plus de {MaxDoorGap} m de son bâtiment « {door.Building} »."); ok = false; }
                    }
                    // Chantier V2.45.1 (schéma 15) : genre de passage.
                    DoorKind kind = DoorKind.Door;
                    if (door.Kind != null)
                    {
                        if (!schema15) { report.Add(path + ".kind", ValidationCode.InvalidValue, $"genre d'une porte : schéma {FloorsSchemaVersion} attendu."); ok = false; }
                        else if (ParseDoorKind(door.Kind) is DoorKind k) kind = k;
                        else { report.Add(path + ".kind", ValidationCode.InvalidValue, $"genre de porte « {door.Kind} » inconnu : « porte », « escalier », « puits », « trappe » ou « faille » attendu."); ok = false; }
                    }
                    // V2.50.1 (schéma 16) : eau de la porte (marée, plongée).
                    DoorWater? water = null;
                    if (door.Water is DoorWaterData wd)
                    {
                        bool tide = wd.Tide ?? false;
                        if (!schema16) { report.Add(path + ".water", ValidationCode.InvalidValue, $"eau d'une porte : schéma {WaterSchemaVersion} attendu."); ok = false; }
                        else if (wd.DiveMs is long dive && (dive < DoorWater.MinDiveMs || dive > DoorWater.MaxDiveMs || dive % DoorWater.DiveStepMs != 0))
                        { report.Add(path + ".water.diveMs", ValidationCode.OutOfRange, $"plongée de {dive} ms : de {DoorWater.MinDiveMs} à {DoorWater.MaxDiveMs} ms, multiple de {DoorWater.DiveStepMs}, attendue."); ok = false; }
                        else if (!tide && wd.DiveMs is null)
                        { report.Add(path + ".water.diveMs", ValidationCode.MissingField, "un passage toujours noyé (sans « tide ») se passe en plongée : durée de la plongée attendue."); ok = false; }
                        else water = new DoorWater(tide, wd.DiveMs);
                    }
                    if (ok)
                    {
                        doors.Add(new Door(door.Id!, door.Name!, Point(door.Position!), door.To!, door.ToDoor!, door.Building, kind, water));
                        doorIndices.Add(i);
                    }
                }
            }

            // Relecture indépendante : on arrive aussi par une porte ; une forme du chef n'occupe pas plus sa place que celle d'un point sûr.
            // Sous-lot V1.6 : toutes les formes de tous les chefs comptent ensemble (plafond des combattants, identités, places de départ).
            int allForms = (d.Boss?.Forms?.Count ?? 0) + (d.Chiefs?.Sum(c => c?.Forms?.Count ?? 0) ?? 0);
            var admitted = new List<Boss>();
            Boss? boss = d.Boss is { } b
                ? CheckBoss(b, "$.data.boss", scenario, bossScenario, items, report, safePoints, doors, allForms, admitted)
                : null;
            if (boss != null) admitted.Add(boss);
            var chiefs = new List<Boss>();
            if (d.Chiefs != null)
            {
                if (d.Chiefs.Count > MaxChiefs) report.Add("$.data.chiefs", ValidationCode.LimitExceeded, $"{d.Chiefs.Count} chefs, au plus {MaxChiefs}.");
                for (int i = 0; i < d.Chiefs.Count; i++)
                {
                    string path = $"$.data.chiefs[{i}]";
                    if (d.Chiefs[i] is not BossData c) { Missing(report, path, "chef"); continue; }
                    if (admitted.Any(x => x.Id == c.Id)) { report.Add(path + ".id", ValidationCode.DuplicateId, $"chef « {c.Id} » déjà donné."); continue; }
                    CombatSetup? forms = chiefScenarios != null && i < chiefScenarios.Count ? chiefScenarios[i] : null;
                    if (CheckBoss(c, path, scenario, forms, items, report, safePoints, doors, allForms, admitted) is Boss chief)
                    {
                        chiefs.Add(chief);
                        admitted.Add(chief);
                    }
                }
            }
            // Sous-lot V2.28b (2c) (PLAN_GRANDE_CARTE.md § 2.5) : dans une zone à région, un chef vit dans un secteur : toutes ses formes y
            // arrivent (la session de ce secteur les fait jouer), à au moins 8 m de ses bords intérieurs, comme une population.
            // Relecture indépendante de la PR #159 : dès qu'il y a une région (schéma 13 compris), comme l'hôte des secteurs, qui tient toute
            // zone à région : aucune zone n'y passe sans cette règle.
            if (region != null && space != null)
            {
                if (boss != null) CheckBossSector(boss, "$.data.boss", region, space, report);
                for (int i = 0; d.Chiefs != null && i < d.Chiefs.Count; i++)
                    if (chiefs.FirstOrDefault(c => c.Id == d.Chiefs[i]?.Id) is Boss chief) CheckBossSector(chief, $"$.data.chiefs[{i}]", region, space, report);
            }
            // Sous-lot V2.1 (schéma 8) : les PNJ qui rentrent chez eux la nuit se tiennent devant leur porte (on peut toujours leur parler) ;
            // leur place est dans l'aire praticable, hors des obstacles. L'histoire vérifie que chaque PNJ existe et vit dans cette zone.
            var nightSpots = new List<NightSpot>();
            if (d.NightSpots != null)
            {
                if (!schema8) report.Add("$.data.nightSpots", ValidationCode.InvalidValue, $"places de nuit des PNJ : schéma {PreviousSchemaVersion} attendu.");
                else if (d.NightSpots.Count > MaxNightSpots) report.Add("$.data.nightSpots", ValidationCode.LimitExceeded, $"{d.NightSpots.Count} places de nuit, au plus {MaxNightSpots}.");
                else
                    for (int i = 0; i < d.NightSpots.Count; i++)
                    {
                        string path = $"$.data.nightSpots[{i}]";
                        if (d.NightSpots[i] is not NightSpotData n) { Missing(report, path, "place de nuit d'un PNJ"); continue; }
                        bool ok = true;
                        if (n.Npc is null) { Missing(report, path + ".npc", "PNJ « npc.… »"); ok = false; }
                        else if (n.Npc.Length > 64 || !NpcId.IsMatch(n.Npc)) { report.Add(path + ".npc", ValidationCode.InvalidValue, $"PNJ « {n.Npc} » mal formé : « npc.<nom> » attendu."); ok = false; }
                        else if (nightSpots.Any(x => x.Npc == n.Npc)) { report.Add(path + ".npc", ValidationCode.DuplicateId, $"PNJ « {n.Npc} » a déjà sa place de nuit."); ok = false; }
                        if (!CheckPoint(n.Position, path + ".position", "place de nuit [x, z]", report)) ok = false;
                        else if (!Inside(Point(n.Position!))) { report.Add(path + ".position", ValidationCode.OutOfRange, "place de nuit hors de l'aire praticable de la zone."); ok = false; }
                        else if (space != null && Clear(Point(n.Position!), CharacterRadius, space, "d'un PNJ") is string why) { report.Add(path + ".position", ValidationCode.InvalidValue, why); ok = false; }
                        if (ok) nightSpots.Add(new NightSpot(n.Npc!, Point(n.Position!)));
                    }
            }
            // Sous-lot V2.5 (schéma 10) : événements du monde.
            var events = new List<WorldEventDefinition>();
            if (d.Events != null)
            {
                if (!schema10) report.Add("$.data.events", ValidationCode.InvalidValue, $"événements du monde : schéma {EventsSchemaVersion} attendu.");
                else CheckEvents(d.Events, space, places, populations, items, scenario?.Combat.TickMilliseconds ?? 50, report, events,
                    scenario?.Progression.MaxLevel ?? EdS.Domain.Builds.ProgressionRules.MaxLevelLimit, schema11, SaveValidator.IsZoneId(d.Id) ? d.Id : null, schema12,
                    schema20: schema20, schema21: schema21);
            }
            // Sous-lot V2.28b (2c), décision de Damien du 14 novembre 2026 (« AAA », 3) : dans une zone à région, chaque événement du monde est lié
            // au secteur de son lieu : toutes ses variantes (place, créatures, échos rôdeurs) y tiennent, à au moins 8 m de ses bords intérieurs.
            if (region != null && space != null)
                for (int i = 0; i < events.Count; i++)
                    if (events[i].Kind != WorldEventKind.Fire)   // V3.24.5 : un incendie n'a pas de créatures à tenir dans un secteur
                        CheckEventSector(events[i], d.Events!.FindIndex(x => x?.Id == events[i].Id), region, space, report);
            // Sous-lot V2.28c : obstacles de l'aire. Une zone à région est simulée par secteurs : chaque espace simulé (secteur et marge, coupés à
            // l'aire) en garde au plus 256 ; une zone sans région est simulée d'un bloc : son aire aussi.
            if (space != null)
            {
                if (region != null) CheckSectorObstacles(region, space, report);
                else if (d.Region is null && space.Obstacles.Count > SpaceLimits.MaxObstacles)   // une région refusée l'est déjà
                    report.Add("$.data.scenario", ValidationCode.LimitExceeded,
                        $"{space.Obstacles.Count} obstacles dans l'aire d'une zone sans région (simulée d'un bloc), au plus {SpaceLimits.MaxObstacles}.");
            }
            // Chantier V2.45.1 : dans un dessous, chaque créature part à au moins 8 m de chaque porte (on y arrive) : les populations, et les
            // formes de départ du chef (« boss ») et des autres chefs (décision de Damien du 21 novembre 2026 : « créatures »).
            // V2.51 : de même dans l'Envers (toutes ses portes), et près de toute faille, à la surface aussi (on arrive par elle).
            string where = floor == ZoneFloor.Underground ? "dans un dessous" : floor == ZoneFloor.Envers ? "dans l'Envers" : "près d'une faille";
            // Relecture indépendante des PR #260 et #261 : à la surface, la règle des failles ne vaut qu'à partir du schéma 17 (un document 15
            // ou 16 n'est pas refusé à tort) ; une faille (schéma 17) demande plus : au-delà de la garde des portes (12 m, CanUseDoor) et
            // hors d'aggro de bord à bord.
            List<Door> guarded = floor == ZoneFloor.Underground || floor == ZoneFloor.Envers ? doors
                : schema17 ? doors.Where(x => x.Kind == DoorKind.Rift).ToList() : new List<Door>();
            string? Refused(AssailantSetup creature, GroundVector at, Door door)
            {
                if (schema17 && door.Kind == DoorKind.Rift)
                {
                    Fixed reach = RiftClearance;
                    if (creature.Behavior?.AggroRange is Fixed aggro && creature.Placement is CombatantPlacement p)
                    {
                        Fixed edge = checked(p.Radius + RiftCharacterRadius + aggro);
                        if (edge > reach) reach = edge;
                    }
                    return AtMost(at, door.Position, reach) ? $"à {reach} m ou moins (garde de la faille, aggro de bord à bord compris)" : null;
                }
                return Closer(at, door.Position, MinDoorClearance) ? $"à moins de {MinDoorClearance} m" : null;
            }
            if (guarded.Count > 0)
            {
                var bosses = new List<(Boss Boss, string Path)>();
                if (boss != null) bosses.Add((boss, "$.data.boss"));
                foreach (Boss chief in chiefs) bosses.Add((chief, $"$.data.chiefs[{d.Chiefs!.FindIndex(x => x?.Id == chief.Id)}]"));
                // Relecture indépendante de la PR #250 : toutes les formes, pas seulement la première (chacune a sa place dans le scénario).
                foreach ((Boss each, string bossPath) in bosses)
                    for (int f = 0; f < each.Forms.Count; f++)
                        foreach (Door door in guarded)
                            if (each.Forms[f].Placement is CombatantPlacement at && Refused(each.Forms[f], at.Position, door) is string why)
                                report.Add(bossPath + $".forms[{f}]", ValidationCode.OutOfRange,
                                    $"{where}, la forme « {each.Forms[f].Id} » du chef « {each.Id} » part {why} de la porte « {door.Id} ».");
                for (int i = 0; i < populations.Count; i++)
                {
                    if (!(populations[i].Template.Placement is CombatantPlacement start)) continue;
                    foreach (Door door in guarded)
                        if (Refused(populations[i].Template, start.Position, door) is string why)
                        {
                            int index = d.Populations!.FindIndex(x => x?.Creature == populations[i].Creature);
                            report.Add($"$.data.populations[{index}].creature", ValidationCode.OutOfRange,
                                $"{where}, « {populations[i].Creature} » part {why} de la porte « {door.Id} ».");
                        }
                }
            }
            // Sous-lot V2.25.3 : bornes par case de la région (lieux, portes, routes qui touchent la case).
            if (region != null && space != null)   // éléments déjà dans l'aire, donc dans la région
            {
                CheckPerCell("$.data.places", "lieux", MaxPlacesPerCell, places.Select((p, k) => (placeIndices[k], region.CellsCovering(p.Min, p.Max))), report);
                CheckPerCell("$.data.doors", "portes", schema15 ? MaxDoorsPerCell : MaxDoorsPerCellBefore15, doors.Select((x, k) => (doorIndices[k], (IReadOnlyList<RegionCell>)new[] { region.CellOf(x.Position) })), report);
                CheckPerCell("$.data.roads", "routes", MaxRoadsPerCell, roads.Select((r, k) => (roadIndices[k], region.CellsAlong(r.Points))), report);
            }
            // V2.52 (schéma 18) : secrets (coffres, stèles de lore).
            var secrets = new List<ZoneSecret>();
            if (d.Secrets != null)
            {
                if (!schema18) report.Add("$.data.secrets", ValidationCode.InvalidValue, $"secrets d'une zone : schéma {SecretsSchemaVersion} attendu.");
                else if (d.Secrets.Count > MaxSecrets) report.Add("$.data.secrets", ValidationCode.LimitExceeded, $"{d.Secrets.Count} secrets, au plus {MaxSecrets}.");
                else
                    for (int i = 0; i < d.Secrets.Count; i++)
                        if (CheckSecret(d.Secrets[i], $"$.data.secrets[{i}]", secrets, space, scenario, items, report) is ZoneSecret secret) secrets.Add(secret);
            }
            if (!report.IsValid || scenario is null || entry is null || document.ContentVersion is null) return new ZoneLoadResult(report, null);
            ZoneScaling? scaling = d.Scaling is null ? null
                : CheckScaling(d.Scaling, scenario.Progression.MaxLevel, scenario, (boss is null ? Array.Empty<Boss>() : new[] { boss }).Concat(chiefs).SelectMany(x => x.Forms), report);
            if (!report.IsValid) return new ZoneLoadResult(report, null);
            return new ZoneLoadResult(report, new ZoneDefinition(document.SchemaVersion!.Value, document.ContentVersion, d.Id!, d.Name!, d.Scenario!, scenario,
                entry, safePoints, places, populations, passages, boss, roads, d.Indoor ?? false, doors, chiefs, scaling, nightSpots, events, region, floor, mirror, secrets));
        }

        /// <summary>Sous-lot V2.1 (schéma 8) : heures d'une population : de 1 à 3 moments connus, sans doublon ; signe facultatif.</summary>
        private static PopulationHours? CheckHours(HoursData h, string path, ValidationReport report)
        {
            bool ok = true;
            int mask = 0;
            int all = (1 << PopulationHours.PhaseNames.Count) - 1;
            if (h.Phases is null) { Missing(report, path + ".phases", "moments de la journée (« night », « dawn », « day », « dusk »)"); ok = false; }
            else if (h.Phases.Count < 1 || h.Phases.Count >= PopulationHours.PhaseNames.Count)
            {
                report.Add(path + ".phases", ValidationCode.OutOfRange,
                    $"{h.Phases.Count} moments, de 1 à {PopulationHours.PhaseNames.Count - 1} attendus (toujours là : retirer « hours »).");
                ok = false;
            }
            else
                for (int i = 0; i < h.Phases.Count; i++)
                {
                    int phase = h.Phases[i] is string name ? IndexOf(PopulationHours.PhaseNames, name) : -1;
                    if (phase < 0)
                    {
                        report.Add($"{path}.phases[{i}]", ValidationCode.InvalidValue, $"moment « {h.Phases[i]} » inconnu : « night », « dawn », « day » ou « dusk ».");
                        ok = false;
                    }
                    else if ((mask & (1 << phase)) != 0) { report.Add($"{path}.phases[{i}]", ValidationCode.DuplicateId, $"moment « {h.Phases[i]} » déjà donné."); ok = false; }
                    else mask |= 1 << phase;
                }
            if (h.Sign != null && (h.Sign.Length > 200 || !TextKey.IsMatch(h.Sign)))
            { report.Add(path + ".sign", ValidationCode.InvalidValue, $"clé de texte « {h.Sign} » mal formée : « text.… »."); ok = false; }
            return ok && mask > 0 && mask < all ? new PopulationHours(mask, h.Sign) : null;
        }

        /// <summary>
        /// Sous-lot V2.4 (schéma 9) : temps d'une population : de 1 à 5 temps connus, sans doublon (« rain » ne va pas avec une pluie qu'il
        /// contient déjà : pluie fine, averse, orage) ; signe facultatif. Six temps ou plus reviendraient à « toujours là » : retirer « weather ».
        /// </summary>
        private static PopulationWeather? CheckWeather(WeatherData w, string path, ValidationReport report)
        {
            bool ok = true;
            var kinds = new List<string>();
            if (w.Kinds is null) { Missing(report, path + ".kinds", "temps (« clear », « cloudy », « mist », « drizzle », « shower », « storm », « rain »)"); ok = false; }
            else if (w.Kinds.Count < 1 || w.Kinds.Count > 5)
            {
                report.Add(path + ".kinds", ValidationCode.OutOfRange, $"{w.Kinds.Count} temps, de 1 à 5 attendus (par tous les temps : retirer « weather »).");
                ok = false;
            }
            else
                for (int i = 0; i < w.Kinds.Count; i++)
                {
                    string? kind = w.Kinds[i];
                    if (kind is null || IndexOf(PopulationWeather.KindNames, kind) < 0)
                    {
                        report.Add($"{path}.kinds[{i}]", ValidationCode.InvalidValue,
                            $"temps « {kind} » inconnu : {string.Join(", ", PopulationWeather.KindNames.Select(k => "« " + k + " »"))}.");
                        ok = false;
                    }
                    else if (kinds.Contains(kind) || (kind == "rain" ? kinds.Any(IsRain) : IsRain(kind) && kinds.Contains("rain")))
                    { report.Add($"{path}.kinds[{i}]", ValidationCode.DuplicateId, $"temps « {kind} » déjà donné."); ok = false; }
                    else kinds.Add(kind);
                }
            if (ok && kinds.Count == 6 - (kinds.Contains("rain") ? 2 : 0))
            { report.Add(path + ".kinds", ValidationCode.OutOfRange, "tous les temps : retirer « weather »."); ok = false; }
            if (w.Sign != null && (w.Sign.Length > 200 || !TextKey.IsMatch(w.Sign)))
            { report.Add(path + ".sign", ValidationCode.InvalidValue, $"clé de texte « {w.Sign} » mal formée : « text.… »."); ok = false; }
            return ok ? new PopulationWeather(kinds.AsReadOnly(), w.Sign) : null;
        }

        private static bool IsRain(string kind) => kind == "drizzle" || kind == "shower" || kind == "storm";

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (string.Equals(list[i], value, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>Écart (m) entre un point et la boîte d'un obstacle (0 dedans ou sur le bord).</summary>
        private static Fixed Gap(GroundVector p, SpaceObstacle o)
        {
            Fixed minX = o.Points.Min(q => q.X), maxX = o.Points.Max(q => q.X), minZ = o.Points.Min(q => q.Z), maxZ = o.Points.Max(q => q.Z);
            long dx = Math.Max(0, Math.Max(checked(minX.Raw - p.X.Raw), checked(p.X.Raw - maxX.Raw)));
            long dz = Math.Max(0, Math.Max(checked(minZ.Raw - p.Z.Raw), checked(p.Z.Raw - maxZ.Raw)));
            // Plus loin que l'écart admis sur un axe : inutile d'élever au carré (aucun dépassement possible ensuite).
            if (dx > MaxDoorGap.Raw || dz > MaxDoorGap.Raw) return Fixed.FromRaw(Math.Max(dx, dz));
            // Écart réel arrondi par excès au dix-millième : comparé à MaxDoorGap sans racine en virgule flottante.
            long d2 = checked(dx * dx + dz * dz);
            long root = (long)Math.Sqrt(d2);
            while (checked(root * root) < d2) root++;
            while (root > 0 && checked((root - 1) * (root - 1)) >= d2) root--;
            return Fixed.FromRaw(root);
        }

        /// <summary>
        /// Intérieurs : les portes des zones reliées se répondent. Chaque porte mène à une zone de <paramref name="zones"/>, à une porte qui y
        /// existe et qui ramène à elle (même zone, même porte) ; au plus <see cref="MaxLinkedZones"/> zones. Rend le rapport (valide s'il est vide).
        /// </summary>
        public static ValidationReport CheckDoors(IReadOnlyList<ZoneDefinition> zones, ValidationReport? report = null)
        {
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            report ??= new ValidationReport();
            if (zones.Count > MaxLinkedZones) report.Add("$", ValidationCode.LimitExceeded, $"{zones.Count} zones reliées, au plus {MaxLinkedZones}.");
            var byId = new Dictionary<string, ZoneDefinition>(StringComparer.Ordinal);
            foreach (ZoneDefinition z in zones)
                if (!byId.ContainsKey(z.Id)) byId.Add(z.Id, z);
                else report.Add("$", ValidationCode.DuplicateId, $"zone « {z.Id} » donnée deux fois.");
            foreach (ZoneDefinition z in zones) CheckDoorsOf(z, byId, report);
            foreach (ZoneDefinition z in zones) CheckMirrorOf(z, byId, report);   // V2.51 : l'Envers et sa région
            CheckEventRegistry(zones, report);
            return report;
        }

        /// <summary>
        /// Relecture de la PR #107 : les événements à issue de toutes les zones reliées tiennent dans le registre d'un personnage
        /// (<see cref="SavedEvent.MaxEntries"/> lignes, une par événement) ; sinon une erreur <c>$.data.events</c> nomme la première zone
        /// qui dépasse la borne (une réussite ne pourrait pas être gardée : sa récompense serait perdue).
        /// </summary>
        public static ValidationReport CheckEventRegistry(IReadOnlyList<ZoneDefinition> zones, ValidationReport? report = null)
        {
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            report ??= new ValidationReport();
            int total = 0, scars = 0;
            foreach (ZoneDefinition z in zones)
            {
                total = checked(total + z.Events.Count(e => e.Settles));
                if (total <= SavedEvent.MaxEntries) continue;
                report.Add("$.data.events", ValidationCode.LimitExceeded,
                    $"zone « {z.Id} » : {total} événements à issue dans les zones reliées, au plus {SavedEvent.MaxEntries} (registre d'un personnage).");
                break;
            }
            // Sous-lot V2.6 : une cicatrice au plus par variante de faille à cicatrice ; toutes tiennent dans la sauvegarde d'un personnage.
            foreach (ZoneDefinition z in zones)
            {
                scars = checked(scars + z.Events.Where(e => e.Scar != null).Sum(e => e.Groups.Count));
                if (scars <= SavedScar.MaxEntries) continue;
                report.Add("$.data.events", ValidationCode.LimitExceeded,
                    $"zone « {z.Id} » : {scars} cicatrices possibles dans les zones reliées, au plus {SavedScar.MaxEntries} (sauvegarde d'un personnage).");
                break;
            }
            return report;
        }

        /// <summary>
        /// Portes de la seule zone <paramref name="zone"/> parmi <paramref name="zones"/> (même contrôle que <see cref="CheckDoors"/>) : les
        /// chemins des erreurs sont ceux du fichier de cette zone.
        /// </summary>
        public static ValidationReport CheckDoorsOf(ZoneDefinition zone, IReadOnlyList<ZoneDefinition> zones, ValidationReport? report = null)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            var byId = new Dictionary<string, ZoneDefinition>(StringComparer.Ordinal);
            foreach (ZoneDefinition z in zones)
                if (!byId.ContainsKey(z.Id)) byId.Add(z.Id, z);
            return CheckDoorsOf(zone, byId, report ?? new ValidationReport());
        }

        private static ValidationReport CheckDoorsOf(ZoneDefinition z, IReadOnlyDictionary<string, ZoneDefinition> byId, ValidationReport report)
        {
            for (int i = 0; i < z.Doors.Count; i++)
            {
                Door door = z.Doors[i];
                string path = $"$.data.doors[{i}]";
                if (!byId.TryGetValue(door.To, out ZoneDefinition? target))
                    report.Add(path + ".to", ValidationCode.UnknownReference, $"{z.Id}, porte « {door.Id} » : zone « {door.To} » inconnue.");
                else if (target.DoorOf(door.ToDoor) is not Door back)
                    report.Add(path + ".toDoor", ValidationCode.UnknownReference, $"{z.Id}, porte « {door.Id} » : porte « {door.ToDoor} » absente de {target.Id}.");
                else if (back.To != z.Id || back.ToDoor != door.Id)
                    report.Add(path + ".toDoor", ValidationCode.InvalidValue,
                        $"{z.Id}, porte « {door.Id} » : la porte « {back.Id} » de {target.Id} mène à « {back.To} », porte « {back.ToDoor} », et non ici.");
                // Chantier V2.45.1 : un escalier répond à un escalier, un puits à un puits (on remonte par où l'on est descendu).
                else if (back.Kind != door.Kind)
                    report.Add(path + ".kind", ValidationCode.InvalidValue,
                        $"{z.Id}, porte « {door.Id} » ({KindName(door.Kind)}) : la porte « {back.Id} » de {target.Id} qui lui répond est un autre genre ({KindName(back.Kind)}).");
                // V2.50.1 : un passage noyé l'est des deux côtés, de la même façon (marée, durée de la plongée).
                else if (!Equals(back.Water, door.Water))
                    report.Add(path + ".water", ValidationCode.InvalidValue,
                        $"{z.Id}, porte « {door.Id} » ({door.Water?.ToString() ?? "à sec"}) : la porte « {back.Id} » de {target.Id} qui lui répond a une autre eau ({back.Water?.ToString() ?? "à sec"}).");
                // V2.51 : entre une zone et son Envers, on passe par une faille, au même point des deux côtés.
                else if (z.Mirror?.Of == target.Id || target.Mirror?.Of == z.Id)
                {
                    if (door.Kind != DoorKind.Rift)
                        report.Add(path + ".kind", ValidationCode.InvalidValue, $"{z.Id}, porte « {door.Id} » : entre une zone et son Envers, le passage est une faille (« faille »).");
                    else if (back.Position != door.Position)
                        report.Add(path + ".position", ValidationCode.InvalidValue,
                            $"{z.Id}, faille « {door.Id} » : la faille « {back.Id} » de {target.Id} qui lui répond n'est pas au même point.");
                }
            }
            return report;
        }

        /// <summary>
        /// Relecture indépendante des PR #260 et #261 : garde d'une faille (schéma 17) : une créature part à plus de 12 m (CanUseDoor refuse
        /// la porte tant qu'un ennemi vivant est à 12 m ou moins), et hors d'aggro de bord à bord (rayon, personnage, portée d'aggro).
        /// </summary>
        public static readonly Fixed RiftClearance = Fixed.FromInt(12);

        /// <summary>V2.51a : rayon du plus gros personnage, pour l'aggro de bord à bord près d'une faille.</summary>
        public static readonly Fixed RiftCharacterRadius = Fixed.Parse("0.9");

        /// <summary>V2.51a : les deux points sont à <paramref name="distance"/> ou moins l'un de l'autre (calcul exact sur les entiers).</summary>
        public static bool AtMost(GroundVector a, GroundVector b, Fixed distance)
        {
            long dx = checked(a.X.Raw - b.X.Raw), dz = checked(a.Z.Raw - b.Z.Raw);
            return checked(dx * dx + dz * dz) <= checked(distance.Raw * distance.Raw);
        }

        /// <summary>Chantier V2.45.1 : les deux points sont à moins de <paramref name="distance"/> l'un de l'autre (calcul exact sur les entiers).</summary>
        public static bool Closer(GroundVector a, GroundVector b, Fixed distance)
        {
            long dx = checked(a.X.Raw - b.X.Raw), dz = checked(a.Z.Raw - b.Z.Raw);
            return checked(dx * dx + dz * dz) < checked(distance.Raw * distance.Raw);
        }

        /// <summary>Chantier V2.45.1 : genre de porte écrit dans les données, ou null s'il est inconnu.</summary>
        private static DoorKind? ParseDoorKind(string text) => text switch
        {
            "porte" => DoorKind.Door,
            "escalier" => DoorKind.Stairs,
            "puits" => DoorKind.Shaft,
            "trappe" => DoorKind.Hatch,
            "faille" => DoorKind.Rift,
            _ => (DoorKind?)null,
        };

        /// <summary>Chantier V2.45.1 : nom d'un genre de porte dans les données.</summary>
        public static string KindName(DoorKind kind) => kind switch
        {
            DoorKind.Stairs => "escalier",
            DoorKind.Shaft => "puits",
            DoorKind.Hatch => "trappe",
            DoorKind.Rift => "faille",
            _ => "porte",
        };

        public const int MaxForms = 8, MaxRewards = 8;
        private static readonly Regex FactId = new Regex(@"^fact(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// Sous-lot V2.28b (2c), décision de Damien du 14 novembre 2026 (« AAA », 3) : un événement du monde d'une zone à région est lié au
        /// secteur de son lieu (place de sa première variante, sinon sa première créature) : chaque place de variante, créature et écho
        /// rôdeur y est, à au moins <see cref="MinSectorInset"/> de ses bords intérieurs.
        /// </summary>
        /// <summary>
        /// Sous-lot V2.28c : chaque secteur qui touche l'aire par son intérieur garde au plus <see cref="SpaceLimits.MaxObstacles"/> obstacles
        /// dans son espace simulé (son carré plus <see cref="RegionGrid.SectorMarginMeters"/> m, coupé à l'aire ; un obstacle y compte si sa
        /// boîte touche cet espace : la règle de découpage de l'hôte, <c>SectorMap</c>).
        /// </summary>
        internal static void CheckSectorObstacles(RegionGrid region, CombatSpace area, ValidationReport report)
        {
            if (area.Obstacles.Count <= SpaceLimits.MaxObstacles) return;   // aucun secteur ne peut en avoir plus que l'aire
            var boxes = new (long MinX, long MinZ, long MaxX, long MaxZ)[area.Obstacles.Count];
            for (int i = 0; i < boxes.Length; i++)
            {
                var poly = new ConvexPolygon(area.Obstacles[i].Points);
                boxes[i] = (poly.MinX, poly.MinZ, poly.MaxX, poly.MaxZ);
            }
            long M(int meters) => checked(meters * Fixed.Scale);
            for (int row = 0; row < region.SectorRows; row++)
                for (int column = 0; column < region.SectorColumns; column++)
                {
                    long rMinX = checked(M(region.OriginX) + column * M(RegionGrid.SectorMeters)), rMinZ = checked(M(region.OriginZ) + row * M(RegionGrid.SectorMeters));
                    long rMaxX = checked(rMinX + M(RegionGrid.SectorMeters)), rMaxZ = checked(rMinZ + M(RegionGrid.SectorMeters));
                    bool owns = Math.Max(rMinX, area.Min.X.Raw) < Math.Min(rMaxX, area.Max.X.Raw) && Math.Max(rMinZ, area.Min.Z.Raw) < Math.Min(rMaxZ, area.Max.Z.Raw);
                    if (!owns) continue;
                    long minX = Math.Max(checked(rMinX - M(RegionGrid.SectorMarginMeters)), area.Min.X.Raw), minZ = Math.Max(checked(rMinZ - M(RegionGrid.SectorMarginMeters)), area.Min.Z.Raw);
                    long maxX = Math.Min(checked(rMaxX + M(RegionGrid.SectorMarginMeters)), area.Max.X.Raw), maxZ = Math.Min(checked(rMaxZ + M(RegionGrid.SectorMarginMeters)), area.Max.Z.Raw);
                    int n = 0;
                    foreach (var b in boxes)
                        if (b.MaxX >= minX && b.MinX <= maxX && b.MaxZ >= minZ && b.MinZ <= maxZ) n++;
                    if (n > SpaceLimits.MaxObstacles)
                    {
                        string name = new RegionCell(column * RegionGrid.SectorCells, row * RegionGrid.SectorCells).SectorName;
                        report.Add("$.data.scenario", ValidationCode.LimitExceeded,
                            $"secteur {name} : {n} obstacles dans son espace simulé (marge de {RegionGrid.SectorMarginMeters} m comprise), au plus {SpaceLimits.MaxObstacles}.");
                    }
                }
        }

        internal static void CheckEventSector(WorldEventDefinition e, int index, RegionGrid region, CombatSpace space, ValidationReport report, string? at = null)
        {
            GroundVector lieu = e.Groups[0].Position ?? e.Groups[0].Creatures[0].Position;
            if (!region.Contains(lieu)) return;
            string sector = region.CellOf(lieu).SectorName;
            string path = at ?? $"$.data.events[{index}]";   // sous-lot V2.41.1 : ou l'attaque d'une caravane
            void Check(string at, GroundVector p, string what)
            {
                if (!region.Contains(p) || region.CellOf(p).SectorName != sector)
                    report.Add(at, ValidationCode.InvalidValue, $"{what} hors du secteur du lieu de l'événement « {e.Id} » ({sector}) : un événement est lié au secteur de son lieu.");
                else if (InnerEdgeDistance(region, space, p) is Fixed inset && inset < MinSectorInset)
                    report.Add(at, ValidationCode.OutOfRange, $"{what} à moins de {MinSectorInset} m du bord de son secteur ({sector}) : un événement part de l'intérieur de son secteur.");
            }
            for (int g = 0; g < e.Groups.Count; g++)
            {
                WorldEventGroup group = e.Groups[g];
                string gp = $"{path}.groups[{g}]";
                if (group.Position is GroundVector place) Check(gp + ".position", place, "place de la variante");
                for (int c = 0; c < group.Creatures.Count; c++) Check($"{gp}.creatures[{c}].position", group.Creatures[c].Position, "créature");
                for (int h = 0; h < group.Haunts.Count; h++) Check($"{gp}.haunts[{h}].position", group.Haunts[h].Position, "écho rôdeur");
            }
        }

        /// <summary>
        /// Sous-lot V2.28b (2c) : les formes d'un chef d'une zone à région sont toutes dans le secteur de sa première forme, à au moins
        /// <see cref="MinSectorInset"/> de ses bords intérieurs (au-delà, un autre secteur simulé).
        /// </summary>
        internal static void CheckBossSector(Boss boss, string path, RegionGrid region, CombatSpace space, ValidationReport report)
        {
            AssailantSetup first = boss.Forms[0];
            if (!region.Contains(first.Placement!.Position)) return;
            string sector = region.CellOf(first.Placement.Position).SectorName;
            for (int i = 0; i < boss.Forms.Count; i++)
            {
                GroundVector at = boss.Forms[i].Placement!.Position;
                if (!region.Contains(at) || region.CellOf(at).SectorName != sector)
                    report.Add($"{path}.forms[{i}]", ValidationCode.InvalidValue, $"forme « {boss.Forms[i].Id} » hors du secteur de la première forme ({sector}) : un chef vit dans un seul secteur.");
                else if (InnerEdgeDistance(region, space, at) is Fixed inset && inset < MinSectorInset)
                    report.Add($"{path}.forms[{i}]", ValidationCode.OutOfRange, $"forme « {boss.Forms[i].Id} » à moins de {MinSectorInset} m du bord de son secteur ({sector}) : un chef part de l'intérieur de son secteur.");
            }
        }

        internal static Boss? CheckBoss(BossData b, string path, CombatSetup? scenario, CombatSetup? forms, ItemCatalog items, ValidationReport report,
            IReadOnlyList<SafePoint> safePoints, IReadOnlyList<Door> doors, int allForms, IReadOnlyList<Boss> others, int? sessionCreatures = null)
        {
            // Sous-lot V2.42.3 : le défi de la source compte les créatures de la session de son secteur (zone à région) plutôt que toute la zone.
            // V3.22 : une créature qui arrive en route (une rare nommée, arrivalMs) ne compte pas : elle n'est pas là au départ et, quand elle
            // vient, la population garde les places réservées aux formes à venir (ZonePopulations.Step, paramètre reserved).
            int creatures = sessionCreatures ?? scenario?.Combatants.Count(c => c.ArrivalMs is null) ?? 0;
            bool ok = true;
            if (b.Id is null || b.Id.Length > 64 || !LocalId.IsMatch(b.Id)) { report.Add(path + ".id", ValidationCode.InvalidValue, $"identifiant « {b.Id} » mal formé."); ok = false; }
            if (b.Scenario is null) { Missing(report, path + ".scenario", "scénario des formes du chef"); ok = false; }
            else if (!IsScenarioPath(b.Scenario)) { report.Add(path + ".scenario", ValidationCode.InvalidValue, $"chemin de scénario « {b.Scenario} » invalide."); ok = false; }
            var templates = new List<AssailantSetup>();
            if (b.Forms is null || b.Forms.Count < 1 || b.Forms.Count > MaxForms) { report.Add(path + ".forms", ValidationCode.OutOfRange, $"de 1 à {MaxForms} formes."); ok = false; }
            // Revue Codex de la PR #48 (3e tour) : la session compte les créatures de la zone, le personnage qui entre et toutes les formes.
            else if (scenario != null && checked(creatures + 1 + allForms) > scenario.Combat.MaxCombatants)
            {
                report.Add(path + ".forms", ValidationCode.LimitExceeded,
                    $"{creatures} créatures, le personnage et {allForms} formes de chefs : plus que les {scenario.Combat.MaxCombatants} combattants d'une session.");
                ok = false;
            }
            else if (forms != null)
                for (int i = 0; i < b.Forms.Count; i++)
                {
                    string p = $"{path}.forms[{i}]";
                    string? id = b.Forms[i];
                    if (id is null || forms.Combatants.FirstOrDefault(c => c.Id == id) is not AssailantSetup form || form.Health is null || form.Placement is null)
                    { report.Add(p, ValidationCode.UnknownReference, $"forme « {id} » absente du scénario du chef (assaillant mortel et placé attendu)."); ok = false; }
                    else if (templates.Any(t => t.Id == id) || others.Any(o => o.Forms.Any(f => f.Id == id))) { report.Add(p, ValidationCode.DuplicateId, $"forme « {id} » déjà donnée."); ok = false; }
                    // Sous-lot V1.6 : la première forme de chaque chef arrive avec la session et y reste tant qu'on ne la combat pas. Relecture de la
                    // PR #76 : aucune forme d'un chef ne se pose sur la première forme d'un chef déjà admis (son arrivée serait refusée) ; la
                    // première forme ne se pose sur aucune forme d'un chef déjà admis.
                    else if (others.FirstOrDefault(o => (i == 0 ? o.Forms : o.Forms.Take(1)).Any(f => Overlap(f.Placement!, form.Placement))) is Boss near)
                    { report.Add(p, ValidationCode.InvalidValue, $"la place de la forme « {id} » chevauche celle d'une forme du chef « {near.Id} »."); ok = false; }
                    else if (scenario != null && scenario.Combatants.Any(c => c.Id == id)) { report.Add(p, ValidationCode.DuplicateId, $"« {id} » est déjà une créature de la zone."); ok = false; }
                    else if (LifeSuffix.IsMatch(id) || id.Length > 60) { report.Add(p, ValidationCode.InvalidValue, "identifiant réservé (« _v<nombre> » final) ou trop long."); ok = false; }
                    // La forme arrive dans la simulation de la zone : sa place doit y tenir (aire, obstacles), sinon son arrivée serait refusée.
                    else if (scenario?.Space is { } zoneSpace && Clear(form.Placement.Position, form.Placement.Radius, zoneSpace, $"de la forme « {id} »") is string why)
                    { report.Add(p, ValidationCode.InvalidValue, why); ok = false; }
                    // Revue Codex de la PR #48 : une forme n'occupe pas un point sûr (le personnage y entre ou y revient) ; la première, qui
                    // arrive avec la session, ne chevauche pas non plus une créature de départ de la zone (son arrivée serait refusée).
                    else if (scenario != null && Crowded(form, i == 0, scenario, safePoints, doors) is string crowd)
                    { report.Add(p, ValidationCode.InvalidValue, crowd); ok = false; }
                    // Revue Codex de la PR #48 : la forme arrive dans la simulation de la zone, qui revalide le combat complété : ses références
                    // (cible, déclencheurs…) doivent exister dans la zone ou parmi les formes, pas seulement dans le scénario du chef.
                    // Relecture de la PR #76 : avec les formes de tous les chefs déjà admis.
                    else if (scenario != null && ArrivalRefused(scenario, others.SelectMany(o => o.Forms).Concat(templates), form) is string refused)
                    { report.Add(p, ValidationCode.InvalidValue, $"forme refusée par la simulation de la zone : {refused}"); ok = false; }
                    else templates.Add(form);
                }
            if (!CheckDeclaredFact(b.Fact, path + ".fact", report)) ok = false;
            var rewards = new List<(string, int)>();
            if (b.Rewards is null) { Missing(report, path + ".rewards", "récompenses de la première victoire, éventuellement vide"); ok = false; }
            else if (b.Rewards.Count > MaxRewards) { report.Add(path + ".rewards", ValidationCode.LimitExceeded, $"au plus {MaxRewards} récompenses."); ok = false; }
            else
                for (int i = 0; i < b.Rewards.Count; i++)
                {
                    string p = $"{path}.rewards[{i}]";
                    if (b.Rewards[i]?.Item is not string item || !items.TryGetItem(item, out ItemDefinition def)) { report.Add(p + ".item", ValidationCode.UnknownReference, $"objet inconnu « {b.Rewards[i]?.Item} »."); ok = false; }
                    else if (b.Rewards[i]!.Count is not int count || count < 1 || count > def.Stack) { report.Add(p + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {def.Stack}]."); ok = false; }
                    else rewards.Add((item, count));
                }
            if (b.Loot != null && !items.TryGetLoot(b.Loot, out _)) { report.Add(path + ".loot", ValidationCode.UnknownReference, $"table de butin inconnue « {b.Loot} »."); ok = false; }
            return ok && forms != null ? new Boss(b.Id!, templates, b.Fact!, rewards, b.Loot) : null;
        }

        private static bool Overlap(CombatantPlacement a, CombatantPlacement b) =>
            Planar.CirclesOverlap(a.Position.X.Raw, a.Position.Z.Raw, a.Radius.Raw, b.Position.X.Raw, b.Position.Z.Raw, b.Radius.Raw);

        /// <summary>
        /// Un fait déclaré par une zone (fait d'un chef, faits d'un événement du monde) : bien formé (« fact.… », 200 caractères au plus) et
        /// jamais réservé : un fait « déjà rencontré » (<see cref="EdS.Data.Story.StoryValidator.MetFactPrefix"/>) n'est appris que par le
        /// cœur au premier dialogue avec un PNJ (sous-lot V1.9.10 ; revue Codex de la PR #107, tour 3). Une seule règle pour toute la zone.
        /// </summary>
        internal static bool CheckDeclaredFact(string? fact, string path, ValidationReport report)
        {
            if (fact is null || fact.Length > 200 || !FactId.IsMatch(fact)) { report.Add(path, ValidationCode.InvalidValue, $"fait « {fact} » mal formé : « fact.… »."); return false; }
            if (fact.StartsWith(EdS.Data.Story.StoryValidator.MetFactPrefix, StringComparison.Ordinal))
            {
                report.Add(path, ValidationCode.InvalidValue,
                    $"fait « {fact} » réservé : « {EdS.Data.Story.StoryValidator.MetFactPrefix}… » est appris par le cœur au premier dialogue avec un PNJ.");
                return false;
            }
            return true;
        }

        private static bool CheckId(string? id, string path, IEnumerable<string> previous, ValidationReport report)
        {
            if (id is null) { Missing(report, path, "identifiant"); return false; }
            if (id.Length > 64 || !LocalId.IsMatch(id)) { report.Add(path, ValidationCode.InvalidValue, $"identifiant « {id} » invalide : minuscules, chiffres et « _ », commençant par une lettre."); return false; }
            if (previous.Contains(id)) { report.Add(path, ValidationCode.DuplicateId, $"identifiant « {id} » déjà donné plus haut."); return false; }
            return true;
        }

        private static bool CheckName(string? name, string path, ValidationReport report)
        {
            if (!string.IsNullOrWhiteSpace(name)) return true;
            Missing(report, path, "nom affiché");
            return false;
        }

        /// <summary>
        /// Revue Codex de la PR #45 : emprise d'un personnage (<see cref="CharacterRadius"/>) posée sur un point sûr, comme la simulation la
        /// placera : entière dans l'aire praticable, hors de tout obstacle (passages fermés compris), sans chevaucher un combattant de départ
        /// qui lui est solide (son arrivée serait refusée). Null si elle tient, sinon le motif.
        /// </summary>
        private static string? Footprint(GroundVector p, CombatSetup scenario, CombatSpace space)
        {
            Fixed r = CharacterRadius;
            if (Clear(p, r, space, "d'un personnage") is string why) return why;
            foreach (CombatantSetup c in scenario.Combatants)
            {
                if (c.ArrivalMs != null || c.Placement is not CombatantPlacement q) continue;
                if (scenario.Combat.AreSolid(true, r, c is CharacterSetup, q.Radius)
                    && Planar.CirclesOverlap(p.X.Raw, p.Z.Raw, r.Raw, q.Position.X.Raw, q.Position.Z.Raw, q.Radius.Raw))
                    return $"l'emprise d'un personnage ({r} m) chevauche la place de « {c.Id} ».";
            }
            return null;
        }

        /// <summary>Premier motif de refus du combat de la zone complété par les formes déjà admises et celle-ci (arrivées), ou null.</summary>
        private static string? ArrivalRefused(CombatSetup scenario, IEnumerable<AssailantSetup> earlier, AssailantSetup form)
        {
            static AssailantSetup Arriving(AssailantSetup t) =>
                t.Copy(t.Id, t.Target, t.Attacks, t.Health, t.Placement, 0, t.Behavior, null, null);
            CombatSetup completed = scenario.Completed(earlier.Append(form).Select(Arriving), Array.Empty<CombatCommand>());
            // Sous-lot V2.28c : l'aire d'une zone à région (lue comme telle : plus de 256 obstacles) se valide comme une aire ; chaque secteur
            // est vérifié à part (CheckSectorObstacles).
            IReadOnlyList<RuleViolation> violations = completed.Space?.Obstacles.Count > SpaceLimits.MaxObstacles ? completed.ValidateArea() : completed.Validate();
            return violations.Count == 0 ? null : $"{string.Join(", ", violations[0].Fields)} : {violations[0].Message}";
        }

        private static string? Crowded(AssailantSetup form, bool first, CombatSetup scenario, IReadOnlyList<SafePoint> safePoints, IReadOnlyList<Door> doors)
        {
            CombatantPlacement f = form.Placement!;
            foreach (SafePoint sp in safePoints)
                if (scenario.Combat.AreSolid(true, CharacterRadius, false, f.Radius)
                    && Planar.CirclesOverlap(sp.Position.X.Raw, sp.Position.Z.Raw, CharacterRadius.Raw, f.Position.X.Raw, f.Position.Z.Raw, f.Radius.Raw))
                    return $"la place de la forme « {form.Id} » chevauche le point sûr « {sp.Id} ».";
            // Relecture indépendante : on arrive aussi par une porte (intérieurs).
            foreach (Door door in doors)
                if (scenario.Combat.AreSolid(true, CharacterRadius, false, f.Radius)
                    && Planar.CirclesOverlap(door.Position.X.Raw, door.Position.Z.Raw, CharacterRadius.Raw, f.Position.X.Raw, f.Position.Z.Raw, f.Radius.Raw))
                    return $"la place de la forme « {form.Id} » chevauche la porte « {door.Id} ».";
            if (first)
                foreach (CombatantSetup c in scenario.Combatants)
                {
                    if (c.ArrivalMs != null || c.Placement is not CombatantPlacement q) continue;
                    if (scenario.Combat.AreSolid(c is CharacterSetup, q.Radius, false, f.Radius)
                        && Planar.CirclesOverlap(q.Position.X.Raw, q.Position.Z.Raw, q.Radius.Raw, f.Position.X.Raw, f.Position.Z.Raw, f.Radius.Raw))
                        return $"la place de la première forme « {form.Id} » chevauche celle de « {c.Id} », présente au début de la session.";
                }
            return null;
        }

        /// <summary>Emprise (centre, rayon) entière dans l'aire praticable et hors de tout obstacle (passages fermés compris) ; null si elle tient.</summary>
        internal static string? Clear(GroundVector p, Fixed r, CombatSpace space, string who) => Clear(p, r, space, who, null);

        /// <summary>Comme <see cref="Clear(GroundVector, Fixed, CombatSpace, string)"/>, l'obstacle <paramref name="except"/> excepté (V3.23 : la glace du lac).</summary>
        internal static string? Clear(GroundVector p, Fixed r, CombatSpace space, string who, string? except)
        {
            // Revue Codex de la PR #110 (tour 2) : comparé aux bornes de l'aire (finies, validées) et jamais calculé à partir du point, qui peut
            // être une valeur représentable extrême : aucun débordement avant que le point soit reconnu hors de l'aire.
            if (p.X < space.Min.X + r || p.X > space.Max.X - r || p.Z < space.Min.Z + r || p.Z > space.Max.Z - r)
                return $"l'emprise {who} ({r} m) déborde de l'aire praticable de la zone.";
            foreach (SpaceObstacle o in space.Obstacles)
                if (o.Id != except && o.Points.Count >= 3 && ConvexPolygon.IsStrictlyConvex(o.Points, out _) && new ConvexPolygon(o.Points).OverlapsCircle(p.X.Raw, p.Z.Raw, r.Raw))
                    return $"l'emprise {who} ({r} m) chevauche l'obstacle « {o.Id} ».";
            return null;
        }

        /// <summary>
        /// Sous-lot V1.8 (schéma 7) : zones en mélange (niveaux de 1 au niveau maximal des règles, pour cent et facilité bornés). Relecture
        /// indépendante de la PR #83 : précontrôle numérique : chaque créature placée du scénario et chaque forme de chef (<paramref name="bossForms"/>),
        /// portée de son niveau de base au niveau maximal, garde ses PV sous <see cref="AssailantSetup.MaxHealth"/> et les dégâts bruts de chaque
        /// attaque sous <see cref="CombatantStats.MaxRawDamage"/> ; sinon une erreur sur <c>$.data.scaling</c> nomme la créature.
        /// </summary>
        private static ZoneScaling? CheckScaling(ZoneScalingData d, int maxLevel, CombatSetup scenario, IEnumerable<AssailantSetup> bossForms,
            ValidationReport report)
        {
            const string path = "$.data.scaling";
            int? Read(int? value, string field, string what, int min, int max)
            {
                if (value is null) { Missing(report, $"{path}.{field}", what); return null; }
                if (value < min || value > max) { report.Add($"{path}.{field}", ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}]."); return null; }
                return value;
            }
            int? baseLevel = Read(d.BaseLevel, "baseLevel", "niveau des chiffres des créatures", 1, maxLevel);
            int? bossLevel = Read(d.BossBaseLevel, "bossBaseLevel", "niveau des chiffres des chefs", 1, maxLevel);
            int? health = Read(d.HealthPerLevelPercent, "healthPerLevelPercent", "PV en plus par niveau (pour cent)", 0, ZoneScaling.MaxPercentPerLevel);
            int? damage = Read(d.DamagePerLevelPercent, "damagePerLevelPercent", "dégâts en plus par niveau (pour cent)", 0, ZoneScaling.MaxPercentPerLevel);
            int? ease = Read(d.EaseLevels, "easeLevels", "niveaux sous le joueur", 0, ZoneScaling.MaxEaseLevels);
            if (!(baseLevel is int b && bossLevel is int bb && health is int h && damage is int dm && ease is int e)) return null;
            var scaling = new ZoneScaling(b, bb, h, dm, e);
            var forms = bossForms.ToList();
            var formIds = new HashSet<string>(forms.Select(f => f.Id), StringComparer.Ordinal);
            IEnumerable<(AssailantSetup Creature, int From)> all = scenario.Combatants.OfType<AssailantSetup>()
                .Where(a => a.Placement != null && !formIds.Contains(a.Id)).Select(a => (a, b)).Concat(forms.Select(f => (f, bb)));
            bool ok = true;
            foreach ((AssailantSetup creature, int from) in all)
            {
                long hp = ZoneScaling.Percent(h, from, maxLevel), dmg = ZoneScaling.Percent(dm, from, maxLevel);
                if (creature.Health is long life && checked(life * hp) / 100 > AssailantSetup.MaxHealth)
                {
                    report.Add(path + ".healthPerLevelPercent", ValidationCode.OutOfRange,
                        $"« {creature.Id} » au niveau {maxLevel} aurait plus de {AssailantSetup.MaxHealth} PV.");
                    ok = false;
                }
                foreach (AssailantAttack attack in creature.Attacks)
                    if (checked(attack.RawDamage * dmg) / 100 > CombatantStats.MaxRawDamage)
                    {
                        report.Add(path + ".damagePerLevelPercent", ValidationCode.OutOfRange,
                            $"« {creature.Id} » au niveau {maxLevel} : l'attaque « {attack.Id} » dépasserait {CombatantStats.MaxRawDamage} dégâts bruts.");
                        ok = false;
                    }
            }
            return ok ? scaling : null;
        }

        internal static bool CheckPoint(PointData? p, string path, string what, ValidationReport report)
        {
            if (p is null || p.X is null || p.Z is null) { Missing(report, path, what); return false; }
            return true;
        }

        internal static GroundVector Point(PointData p) => new GroundVector(p.X!.Value, p.Z!.Value);

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
