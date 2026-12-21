using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Exploration
{
    /// <summary>V3.19 : genre d'une découverte (préfixe de sa clé dans la sauvegarde : « treasure.… », « stone.… »…).</summary>
    public enum DiscoveryKind
    {
        /// <summary>Trésor caché : coffre, cache, urne… ouvert une seule fois par personnage.</summary>
        Treasure = 0,

        /// <summary>Pierre gravée : un texte de l'histoire d'Orsédia, lu (et compté) une fois, relu à volonté.</summary>
        Stone = 1,

        /// <summary>Carte au trésor : creuser au bon endroit, la carte en main.</summary>
        Map = 2,

        /// <summary>Énigme du Seuil, résolue une fois.</summary>
        Puzzle = 3,

        /// <summary>Chasse avec pistage, finie à la tanière.</summary>
        Hunt = 4,

        /// <summary>V3.24.1 (catalogue v2) : cloche perdue des Sept Couronnes, sonnée une fois par personnage (resonnée à volonté).</summary>
        Bell = 5,

        /// <summary>
        /// V3.24.8 (catalogue v2, plan « Les Vallons, encore plus loin », idée 5) : Écho-souvenir, un morceau de l'histoire cachée des Vallons
        /// rejoué sur place ; regardé (et compté) une fois par personnage, revu sur place et relu au livre des Échos à volonté.
        /// </summary>
        Echo = 6,
    }

    /// <summary>
    /// V3.19 : conditions d'une découverte, toutes facultatives (sans elles, toujours là). <see cref="Search"/> : cachée tant qu'on n'a pas
    /// fouillé tout près (trésors seulement). <see cref="Phases"/> : moments de la journée (« night », « dawn », « day », « dusk »).
    /// <see cref="Weather"/> : temps (« clear », « cloudy », « mist », « drizzle », « shower », « storm », « rain » : toute pluie).
    /// <see cref="Seasons"/> : saisons (« spring », « summer », « autumn », « winter »). <see cref="Requires"/> : découvertes déjà faites
    /// (l'indice d'une pierre gravée, une énigme résolue…), par leur clé.
    /// </summary>
    public sealed class DiscoveryConditions
    {
        public static readonly DiscoveryConditions None = new DiscoveryConditions(false, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        public bool Search { get; }
        public IReadOnlyList<string> Phases { get; }
        public IReadOnlyList<string> Weather { get; }
        public IReadOnlyList<string> Seasons { get; }
        public IReadOnlyList<string> Requires { get; }

        /// <summary>Aucune condition de moment, de temps ni de saison (seulement, peut-être, la fouille et les découvertes requises).</summary>
        public bool Always => Phases.Count == 0 && Weather.Count == 0 && Seasons.Count == 0;

        internal DiscoveryConditions(bool search, IEnumerable<string> phases, IEnumerable<string> weather, IEnumerable<string> seasons, IEnumerable<string> requires)
        {
            Search = search;
            Phases = Frozen.List(phases, nameof(phases));
            Weather = Frozen.List(weather, nameof(weather));
            Seasons = Frozen.List(seasons, nameof(seasons));
            Requires = Frozen.List(requires, nameof(requires));
        }
    }

    /// <summary>V3.19 : récompenses d'une découverte, données une seule fois, en entier ou pas du tout.</summary>
    public sealed class DiscoveryRewards
    {
        public static readonly DiscoveryRewards None = new DiscoveryRewards(Array.Empty<(string, int)>(), 0, 0);

        public IReadOnlyList<(string Item, int Count)> Items { get; }

        /// <summary>Or, en sous.</summary>
        public long Money { get; }

        public long Xp { get; }

        public bool IsEmpty => Items.Count == 0 && Money == 0 && Xp == 0;

        internal DiscoveryRewards(IEnumerable<(string, int)> items, long money, long xp)
        {
            Items = Frozen.List(items, nameof(items));
            Money = money;
            Xp = xp;
        }
    }

    /// <summary>V3.19 : ce qu'ont en commun toutes les découvertes : identifiant, zone, place, conditions, récompenses.</summary>
    public abstract class Discovery
    {
        public string Id { get; }
        public DiscoveryKind Kind { get; }

        /// <summary>Clé de la découverte (« treasure.cache_du_saule ») : unique dans le catalogue, gardée par la sauvegarde.</summary>
        public string Key { get; }

        public string Zone { get; }
        public GroundVector Position { get; }
        public DiscoveryConditions Conditions { get; }
        public DiscoveryRewards Rewards { get; }

        private protected Discovery(string id, DiscoveryKind kind, string zone, GroundVector position, DiscoveryConditions conditions, DiscoveryRewards rewards)
        {
            Id = id;
            Kind = kind;
            Key = ExplorationBook.KeyOf(kind, id);
            Zone = zone;
            Position = position;
            Conditions = conditions;
            Rewards = rewards;
        }
    }

    /// <summary>V3.19 : trésor caché (coffre, cache, urne, sac, reliquaire, bourse), visible ou à découvrir ; <see cref="Clue"/> : l'indice montré tout près.</summary>
    public sealed class Treasure : Discovery
    {
        public string Name { get; }
        public string Look { get; }
        public string Text { get; }
        public string? Clue { get; }

        internal Treasure(string id, string zone, string name, string look, GroundVector position, string text, string? clue, DiscoveryConditions conditions,
            DiscoveryRewards rewards) : base(id, DiscoveryKind.Treasure, zone, position, conditions, rewards)
        {
            Name = name;
            Look = look;
            Text = text;
            Clue = clue;
        }
    }

    /// <summary>V3.19 : pierre gravée (son époque de l'histoire d'Orsédia, son texte) ; lisible seulement sous ses conditions (l'aube, la pluie…).</summary>
    public sealed class EngravedStone : Discovery
    {
        public string Name { get; }
        public string Era { get; }
        public string Text { get; }

        internal EngravedStone(string id, string zone, string name, string era, GroundVector position, string text, DiscoveryConditions conditions, DiscoveryRewards rewards)
            : base(id, DiscoveryKind.Stone, zone, position, conditions, rewards)
        {
            Name = name;
            Era = era;
            Text = text;
        }
    }

    /// <summary>
    /// V3.19 : carte au trésor : un objet du catalogue (<see cref="Item"/>) qui désigne un lieu par une énigme (<see cref="Riddle"/>) et, si
    /// <see cref="Drawing"/>, par un dessin (un morceau de la carte peinte autour du lieu) ; on creuse à moins de <see cref="Radius"/> m.
    /// </summary>
    public sealed class TreasureMap : Discovery
    {
        public string Item { get; }
        public Fixed Radius { get; }
        public string Riddle { get; }
        public bool Drawing { get; }
        public string Text { get; }

        internal TreasureMap(string id, string item, string zone, GroundVector position, Fixed radius, string riddle, bool drawing, string text,
            DiscoveryConditions conditions, DiscoveryRewards rewards) : base(id, DiscoveryKind.Map, zone, position, conditions, rewards)
        {
            Item = item;
            Radius = radius;
            Riddle = riddle;
            Drawing = drawing;
            Text = text;
        }
    }

    /// <summary>V3.19 : genre d'une énigme (moteur de <see cref="PuzzleRules"/>).</summary>
    public enum PuzzleKind
    {
        /// <summary>Ordre à trouver (leviers, plaques, cloches, phrase à reconstituer) : une erreur remet au début.</summary>
        Sequence = 0,

        /// <summary>Pierres à aligner : chaque pierre tourne d'une face (et ses liées avec elle) jusqu'aux faces cibles.</summary>
        Rotate = 1,

        /// <summary>Plaques à presser : chaque plaque s'allume ou s'éteint (et ses liées avec elle) jusqu'au motif cible.</summary>
        Toggle = 2,

        /// <summary>Symboles à associer deux à deux : une erreur défait toutes les paires.</summary>
        Pairs = 3,
    }

    /// <summary>V3.19 : un élément d'une énigme (levier, pierre, plaque, fragment, symbole), à sa place dans la zone.</summary>
    public sealed class PuzzleElement
    {
        public string Id { get; }
        public int Index { get; }
        public string Name { get; }
        public GroundVector Position { get; }

        /// <summary>Pierres à aligner : nombre de faces (2 à <see cref="PuzzleRules.MaxFaces"/>) ; 2 pour une plaque ; 0 sinon.</summary>
        public int Faces { get; }

        public int Initial { get; }
        public int Target { get; }

        /// <summary>Éléments entraînés avec celui-ci (pierres, plaques), par rang.</summary>
        public IReadOnlyList<int> Links { get; }

        /// <summary>Symboles : rang de la paire de l'élément ; -1 sinon.</summary>
        public int Pair { get; }

        internal PuzzleElement(string id, int index, string name, GroundVector position, int faces, int initial, int target, IEnumerable<int> links, int pair)
        {
            Id = id;
            Index = index;
            Name = name;
            Position = position;
            Faces = faces;
            Initial = initial;
            Target = target;
            Links = Frozen.List(links, nameof(links));
            Pair = pair;
        }
    }

    /// <summary>V3.19 : énigme du Seuil (moteur déterministe <see cref="PuzzleRules"/>, réutilisable dans les donjons).</summary>
    public sealed class Puzzle : Discovery
    {
        public string Name { get; }
        public PuzzleKind PuzzleKind { get; }

        /// <summary>Allure (« leviers », « plaques », « pierres », « phrase », « symboles », « cloches », « braseros ») : l'affichage seulement.</summary>
        public string Look { get; }

        public string Text { get; }
        public string SolvedText { get; }
        public IReadOnlyList<PuzzleElement> Elements { get; }

        /// <summary>Ordre à trouver (rangs des éléments), pour une énigme d'ordre ; vide sinon.</summary>
        public IReadOnlyList<int> Solution { get; }

        /// <summary>Nombre de coups de la plus courte solution depuis l'état de départ (<see cref="PuzzleRules.Shortest"/>) ; -1 : sans solution.</summary>
        public int Shortest { get; }

        public PuzzleElement? ElementOf(string id) => Elements.FirstOrDefault(e => e.Id == id);

        internal Puzzle(string id, string zone, string name, PuzzleKind kind, string look, GroundVector position, string text, string solved,
            IEnumerable<PuzzleElement> elements, IEnumerable<int> solution, DiscoveryConditions conditions, DiscoveryRewards rewards)
            : base(id, DiscoveryKind.Puzzle, zone, position, conditions, rewards)
        {
            Name = name;
            PuzzleKind = kind;
            Look = look;
            Text = text;
            SolvedText = solved;
            Elements = Frozen.List(elements, nameof(elements));
            Solution = Frozen.List(solution, nameof(solution));
            Shortest = PuzzleRules.Shortest(this) ?? -1;   // pur et borné (au plus PuzzleRules.MaxStates états)
        }
    }

    /// <summary>V3.19 : une étape d'une piste (empreintes, branches cassées, sang…), ou la tanière.</summary>
    public sealed class HuntStep
    {
        /// <summary>« empreintes », « branches », « sang », « poils », « griffures », « terre », « tanière ».</summary>
        public string Kind { get; }

        public GroundVector Position { get; }
        public string Text { get; }

        internal HuntStep(string kind, GroundVector position, string text)
        {
            Kind = kind;
            Position = position;
            Text = text;
        }
    }

    /// <summary>
    /// V3.19 : chasse avec pistage : les traces d'une bête rare, à suivre dans l'ordre (chacune montre la suivante), jusqu'à sa tanière ;
    /// <see cref="Beast"/> (une créature des populations de la zone) doit alors être vaincue, puis la tanière fouillée.
    /// Étapes sauvegardées : 0 (pas commencée), 1 à <see cref="Traces"/> (traces relevées), <see cref="Traces"/> + 1 (tanière trouvée),
    /// <see cref="Traces"/> + 2 (bête vaincue) ; la tanière fouillée, la chasse est faite.
    /// </summary>
    public sealed class Hunt : Discovery
    {
        public string Name { get; }
        public string? Beast { get; }
        public IReadOnlyList<HuntStep> Steps { get; }
        public HuntStep Den { get; }

        public int Traces => Steps.Count;

        /// <summary>Étape « tanière trouvée ».</summary>
        public int DenFound => Steps.Count + 1;

        /// <summary>Étape « bête vaincue » (la tanière reste à fouiller).</summary>
        public int BeastSlain => Steps.Count + 2;

        /// <summary>
        /// Étape sauvegardée ramenée dans les bornes de ce catalogue (la sauvegarde ne connaît pas le catalogue, qui peut avoir changé) :
        /// négative, 0 ; sans bête, au plus <see cref="Traces"/> (la tanière se fouille tout de suite) ; avec une bête, au-delà de
        /// <see cref="BeastSlain"/>, <see cref="DenFound"/> (la bête reste à vaincre : jamais de tanière fouillée sans elle).
        /// </summary>
        public int Bounded(int stage) =>
            stage <= 0 ? 0 : Beast is null ? Math.Min(stage, Traces) : stage > BeastSlain ? DenFound : stage;

        internal Hunt(string id, string zone, string name, string? beast, IEnumerable<HuntStep> steps, HuntStep den, DiscoveryConditions conditions,
            DiscoveryRewards rewards) : base(id, DiscoveryKind.Hunt, zone, steps.First().Position, conditions, rewards)
        {
            Name = name;
            Beast = beast;
            Steps = Frozen.List(steps, nameof(steps));
            Den = den;
        }
    }

    /// <summary>
    /// V3.24.1 (catalogue v2) : une cloche perdue des Sept Couronnes : sa couronne (<see cref="Crown"/>), sa note (<see cref="Tone"/>, de 0 à
    /// <see cref="ExplorationValidator.MaxTone"/> : chaque cloche a son propre son), sa hauteur d'affichage (<see cref="Perch"/>, en mètres :
    /// une cloche pendue dans un clocher, à une branche), le texte de la première sonnée, un indice montré tout près tant qu'elle n'a pas
    /// sonné, et peut-être un gardien (<see cref="Guardian"/>, une créature des populations de sa zone) : tant qu'il est là, vivant, à moins de
    /// <see cref="ExplorationValidator.GuardianRadius"/> m de la cloche, elle ne sonne pas. Les conditions (saison, découvertes requises : une
    /// énigme à résoudre d'abord) sont celles des autres découvertes.
    /// </summary>
    public sealed class Bell : Discovery
    {
        public string Name { get; }
        public string Crown { get; }
        public int Tone { get; }
        public Fixed Perch { get; }
        public string Text { get; }
        public string? Clue { get; }
        public string? Guardian { get; }

        internal Bell(string id, string zone, string name, string crown, GroundVector position, int tone, Fixed perch, string text, string? clue,
            string? guardian, DiscoveryConditions conditions, DiscoveryRewards rewards) : base(id, DiscoveryKind.Bell, zone, position, conditions, rewards)
        {
            Name = name;
            Crown = crown;
            Tone = tone;
            Perch = perch;
            Text = text;
            Clue = clue;
            Guardian = guardian;
        }
    }

    /// <summary>
    /// V3.24.8 (catalogue v2, plan « Les Vallons, encore plus loin », idée 5 ; décision 6 de Damien du 19 décembre 2026 : la quête des Échos
    /// ajoute à l'histoire sans changer la fin) : un Écho-souvenir, une silhouette pâle qui rejoue sur place un morceau de l'histoire cachée
    /// des Vallons. Il ne se bat pas : on l'approche et on regarde la scène (<see cref="Lines"/>, ses pages, dans l'ordre), qui se range au
    /// livre des Échos à sa place (<see cref="Order"/>, l'ordre du récit, pas celui de la trouvaille). <see cref="Witness"/> : le témoin dont
    /// on voit le souvenir ; <see cref="Look"/> : sa silhouette (affichage seulement). Il se montre quand ses conditions tiennent (moment,
    /// temps, saison, découvertes requises), une nuit de lune fendue s'il est <see cref="Moon"/>, et, s'il est <see cref="Secret"/> (le
    /// treizième), seulement quand tous les autres Échos du catalogue ont été regardés.
    /// </summary>
    public sealed class EchoMemory : Discovery
    {
        public string Name { get; }
        public string Witness { get; }

        /// <summary>Place dans le livre des Échos, de 1 à <see cref="ExplorationValidator.MaxEchoes"/> (unique) : l'ordre du récit.</summary>
        public int Order { get; }

        /// <summary>Silhouette de l'écho (« passeur », « seuillard », « garde », « reine »…, <see cref="ExplorationValidator.EchoLooks"/>).</summary>
        public string Look { get; }

        /// <summary>Les pages de la scène, des clés de texte, dans l'ordre (2 à <see cref="ExplorationValidator.MaxEchoLines"/>).</summary>
        public IReadOnlyList<string> Lines { get; }

        public string? Clue { get; }

        /// <summary>Ne se montre qu'une nuit de lune fendue (la nuit, et la lune fendue si l'hôte la connaît).</summary>
        public bool Moon { get; }

        /// <summary>Le treizième, caché : il ne se montre qu'une fois tous les autres Échos du catalogue regardés.</summary>
        public bool Secret { get; }

        internal EchoMemory(string id, string zone, string name, string witness, int order, string look, GroundVector position, IEnumerable<string> lines,
            string? clue, bool moon, bool secret, DiscoveryConditions conditions, DiscoveryRewards rewards)
            : base(id, DiscoveryKind.Echo, zone, position, conditions, rewards)
        {
            Name = name;
            Witness = witness;
            Order = order;
            Look = look;
            Lines = Frozen.List(lines, nameof(lines));
            Clue = clue;
            Moon = moon;
            Secret = secret;
        }
    }

    /// <summary>
    /// V3.24.1 (catalogue v2, décision de Damien du 19 décembre 2026) : ce que réveillent les sept cloches sonnées : la salle cachée des Sept
    /// Couronnes (<see cref="Hall"/>, un trésor qui requiert toutes les cloches : son ouverture donne le Cerf d'Aube) et la place où le Cerf
    /// d'Aube attend, descendu des hautes pierres (<see cref="Stag"/>), dans la zone de la salle. <see cref="Text"/> : ce qui se passe à la
    /// dernière sonnée.
    /// </summary>
    public sealed class CrownsHall
    {
        public Treasure Hall { get; }
        public GroundVector Stag { get; }
        public string Text { get; }

        internal CrownsHall(Treasure hall, GroundVector stag, string text)
        {
            Hall = hall;
            Stag = stag;
            Text = text;
        }
    }

    /// <summary>V3.19 : rang d'explorateur, atteint à <see cref="At"/> découvertes faites.</summary>
    public sealed class ExplorerRank
    {
        public int At { get; }
        public string Name { get; }

        internal ExplorerRank(int at, string name)
        {
            At = at;
            Name = name;
        }
    }

    /// <summary>
    /// V3.19 : le catalogue de l'exploration récompensée, validé (<see cref="ExplorationValidator"/>) : trésors, pierres gravées, cartes au
    /// trésor, énigmes, chasses, rangs d'explorateur. Immuable ; l'état (fait ou non, étape d'une chasse) est dans la sauvegarde du personnage.
    /// </summary>
    public sealed class ExplorationBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public IReadOnlyList<ExplorerRank> Ranks { get; }
        public IReadOnlyList<Treasure> Treasures { get; }
        public IReadOnlyList<EngravedStone> Stones { get; }
        public IReadOnlyList<TreasureMap> Maps { get; }
        public IReadOnlyList<Puzzle> Puzzles { get; }
        public IReadOnlyList<Hunt> Hunts { get; }

        /// <summary>V3.24.1 (catalogue v2) : les cloches des Sept Couronnes (vide en v1).</summary>
        public IReadOnlyList<Bell> Bells { get; }

        /// <summary>V3.24.1 (catalogue v2) : la salle cachée et le Cerf d'Aube, réveillés par toutes les cloches ; null sans cloche.</summary>
        public CrownsHall? Crowns { get; }

        /// <summary>V3.24.8 (catalogue v2) : les Échos-souvenirs, dans l'ordre du livre des Échos (<see cref="EchoMemory.Order"/>).</summary>
        public IReadOnlyList<EchoMemory> Echoes { get; }

        /// <summary>Toutes les découvertes, par genre puis dans l'ordre du fichier (les Échos : dans l'ordre du livre).</summary>
        public IReadOnlyList<Discovery> All { get; }

        private readonly Dictionary<string, Discovery> _byKey;

        internal ExplorationBook(int schemaVersion, string contentVersion, IEnumerable<ExplorerRank> ranks, IEnumerable<Treasure> treasures,
            IEnumerable<EngravedStone> stones, IEnumerable<TreasureMap> maps, IEnumerable<Puzzle> puzzles, IEnumerable<Hunt> hunts,
            IEnumerable<Bell>? bells = null, CrownsHall? crowns = null, IEnumerable<EchoMemory>? echoes = null)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Ranks = Frozen.List(ranks, nameof(ranks));
            Treasures = Frozen.List(treasures, nameof(treasures));
            Stones = Frozen.List(stones, nameof(stones));
            Maps = Frozen.List(maps, nameof(maps));
            Puzzles = Frozen.List(puzzles, nameof(puzzles));
            Hunts = Frozen.List(hunts, nameof(hunts));
            Bells = Frozen.List(bells ?? Array.Empty<Bell>(), nameof(bells));
            Crowns = crowns;
            Echoes = Frozen.List((echoes ?? Array.Empty<EchoMemory>()).OrderBy(e => e.Order), nameof(echoes));   // V3.24.8 : dans l'ordre du récit
            All = Frozen.List(Treasures.Cast<Discovery>().Concat(Stones).Concat(Maps).Concat(Puzzles).Concat(Hunts).Concat(Bells).Concat(Echoes), "all");
            _byKey = All.ToDictionary(d => d.Key, StringComparer.Ordinal);
        }

        /// <summary>Préfixe de la clé d'un genre de découverte.</summary>
        public static string PrefixOf(DiscoveryKind kind) => kind switch
        {
            DiscoveryKind.Treasure => "treasure",
            DiscoveryKind.Stone => "stone",
            DiscoveryKind.Map => "map",
            DiscoveryKind.Puzzle => "puzzle",
            DiscoveryKind.Hunt => "hunt",
            DiscoveryKind.Bell => "bell",
            DiscoveryKind.Echo => "echo",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        /// <summary>Clé d'une découverte (« puzzle.leviers_des_ruines »).</summary>
        public static string KeyOf(DiscoveryKind kind, string id) => PrefixOf(kind) + "." + (id ?? throw new ArgumentNullException(nameof(id)));

        public Discovery? Of(string key) => key != null && _byKey.TryGetValue(key, out Discovery d) ? d : null;

        public Treasure? TreasureOf(string id) => Of(KeyOf(DiscoveryKind.Treasure, id)) as Treasure;
        public EngravedStone? StoneOf(string id) => Of(KeyOf(DiscoveryKind.Stone, id)) as EngravedStone;
        public TreasureMap? MapOf(string id) => Of(KeyOf(DiscoveryKind.Map, id)) as TreasureMap;
        public Puzzle? PuzzleOf(string id) => Of(KeyOf(DiscoveryKind.Puzzle, id)) as Puzzle;
        public Hunt? HuntOf(string id) => Of(KeyOf(DiscoveryKind.Hunt, id)) as Hunt;
        public Bell? BellOf(string id) => Of(KeyOf(DiscoveryKind.Bell, id)) as Bell;
        public EchoMemory? EchoOf(string id) => Of(KeyOf(DiscoveryKind.Echo, id)) as EchoMemory;

        /// <summary>La carte au trésor faite de l'objet <paramref name="item"/>, ou null.</summary>
        public TreasureMap? MapOfItem(string item) => Maps.FirstOrDefault(m => m.Item == item);

        /// <summary>Rang d'explorateur à <paramref name="done"/> découvertes faites (le premier rang à 0 ; null sans rang).</summary>
        public ExplorerRank? RankAt(int done)
        {
            ExplorerRank? rank = null;
            foreach (ExplorerRank r in Ranks)
                if (r.At <= done) rank = r;
            return rank;
        }

        /// <summary>Le rang suivant, à atteindre, ou null au dernier.</summary>
        public ExplorerRank? NextRank(int done) => Ranks.FirstOrDefault(r => r.At > done);
    }

    /// <summary>V3.19 : résultat de la lecture du catalogue : le livre validé, ou le rapport qui dit pourquoi pas.</summary>
    public sealed class ExplorationLoadResult
    {
        public Validation.ValidationReport Report { get; }
        public ExplorationBook? Book { get; }
        public bool IsValid => Book != null;

        internal ExplorationLoadResult(Validation.ValidationReport report, ExplorationBook? book)
        {
            Report = report;
            Book = book;
        }
    }
}
