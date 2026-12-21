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
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Exploration
{
    /// <summary>
    /// V3.19 : validateur unique du catalogue de l'exploration récompensée (<c>kind: "exploration"</c>, version 1), contre les zones reliées,
    /// le catalogue d'objets et les textes. Erreurs au chemin précis (<c>$.data.puzzles[2].elements[1].links[0]</c>). Ce qu'il prouve :
    /// identifiants uniques par genre ; zone connue ; places dans l'aire praticable et dégagées des obstacles à 1 m (comme les secrets) ;
    /// textes « text.… » présents ; conditions connues (moments, temps, saisons) ; découvertes requises connues et sans boucle ; récompenses
    /// (objets du catalogue dans leur pile, or et expérience bornés ; au moins une pour un trésor, une carte, une énigme, une chasse) ;
    /// cartes faites d'un objet du catalogue, unique et non empilable ; énigmes bien formées selon leur genre et résolubles en
    /// <see cref="PuzzleRules.MinMoves"/> coups au moins (<see cref="PuzzleRules.Shortest"/>) ; chasses à la piste continue (étapes à 4 à
    /// <see cref="MaxStepGap"/> m l'une de l'autre), bête prise dans les populations de la zone, tanière près d'elle.
    /// </summary>
    public static class ExplorationValidator
    {
        public const string Kind = "exploration";

        /// <summary>
        /// Version 2 (V3.24.1) : cloches des Sept Couronnes (<c>bells</c>, genre « bell ») et salle cachée (<c>crowns</c>) ; V3.24.8 : les
        /// Échos-souvenirs (<c>echoes</c>, genre « echo ») s'ajoutent à la version 2, comme le prévoit le plan des Vallons encore plus loin (un
        /// seul schéma 2 pour les genres de la V3.24) ; la version 1 (V3.19) est encore lue (sans cloche ni Écho).
        /// </summary>
        public const int CurrentSchemaVersion = 2;

        /// <summary>V3.24.1 : version où entrent les cloches et la salle cachée.</summary>
        public const int BellsSince = 2;

        /// <summary>
        /// V3.24.1 : au plus <see cref="MaxBells"/> cloches (sept couronnes) ; notes de 0 à <see cref="MaxTone"/>, une par cloche ; hauteur
        /// d'affichage au plus <see cref="MaxPerch"/> m ; gardien à moins de <see cref="MaxGuardianSpread"/> m de sa cloche (sa place dans le
        /// scénario), et qui garde à <see cref="GuardianRadius"/> m.
        /// </summary>
        public const int MaxBells = 7, MaxTone = 6, MaxGuardianSpread = 40, GuardianRadius = 20;

        public static readonly Fixed MaxPerch = Fixed.FromInt(12);

        /// <summary>
        /// V3.24.8 : au plus <see cref="MaxEchoes"/> Échos-souvenirs (douze et le treizième, caché, avec de la marge), chacun de
        /// <see cref="MinEchoLines"/> à <see cref="MaxEchoLines"/> pages de scène ; au plus un Écho secret.
        /// </summary>
        public const int MaxEchoes = 16, MinEchoLines = 2, MaxEchoLines = 8;

        /// <summary>V3.24.8 : silhouettes des Échos-souvenirs (affichage seulement).</summary>
        public static readonly IReadOnlyList<string> EchoLooks = new[]
            { "passeur", "seuillard", "garde", "reine", "moine", "pecheuse", "chasseur", "capitaine", "crieur", "vendangeuse", "mineur", "voix", "vieille_reine" };

        public const int MaxRanks = 12, MaxTreasures = 128, MaxStones = 64, MaxMaps = 32, MaxPuzzles = 32, MaxHunts = 16, MaxSteps = 12,
            MaxRequires = 8, MaxRewardItems = 8;

        public const long MaxMoney = 1_000_000, MaxXp = 100_000;

        /// <summary>Écart entre deux étapes d'une piste (et de la dernière à la tanière), en mètres : assez près pour qu'on la suive.</summary>
        public const int MinStepGap = 4, MaxStepGap = 80;

        /// <summary>Tanière à moins de <see cref="MaxDenToBeast"/> m de la place de sa bête ; éléments d'une énigme à moins de <see cref="MaxElementSpread"/> m de son centre.</summary>
        public const int MaxDenToBeast = 60, MaxElementSpread = 30;

        /// <summary>Dégagement d'une place (trésor, pierre, élément, trace) : comme un secret de zone.</summary>
        public static readonly Fixed Clearance = Fixed.FromInt(1);

        public static readonly Fixed MinRadius = Fixed.FromInt(1), MaxRadius = Fixed.FromInt(10);

        public static readonly IReadOnlyList<string> Phases = new[] { "night", "dawn", "day", "dusk" };
        public static readonly IReadOnlyList<string> WeatherIds = new[] { "clear", "cloudy", "mist", "drizzle", "shower", "storm", "rain" };
        public static readonly IReadOnlyList<string> SeasonIds = new[] { "spring", "summer", "autumn", "winter" };
        public static readonly IReadOnlyList<string> TreasureLooks = new[] { "coffre", "cache", "urne", "sac", "reliquaire", "bourse" };
        public static readonly IReadOnlyList<string> Eras = new[] { "couronnes", "rupture", "cendres", "ambre", "reveil", "envers" };
        public static readonly IReadOnlyList<string> PuzzleLooks = new[] { "leviers", "plaques", "pierres", "phrase", "symboles", "cloches", "braseros" };
        public static readonly IReadOnlyList<string> TraceKinds = new[] { "empreintes", "branches", "sang", "poils", "griffures", "terre" };

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex KeyPattern = new Regex(@"^(treasure|stone|map|puzzle|hunt|bell|echo)\.[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        /// <summary>Clé d'une découverte bien formée (« stone.pierre_du_gue ») : genre connu, identifiant local, 80 caractères au plus.</summary>
        public static bool IsKey(string? key) => key != null && key.Length <= 80 && KeyPattern.IsMatch(key);

        /// <param name="zones">Les zones reliées (la zone de départ et celles où mènent ses portes) : chaque découverte est dans l'une d'elles.</param>
        /// <param name="texts">Textes de la langue : chaque clé citée doit y être (null : seule la forme des clés est vérifiée).</param>
        /// <param name="skipUnlinked">
        /// Données d'essai réduites (l'aventure) : une découverte dans une zone qui n'est pas reliée (une porte retirée), et celles qui la
        /// requièrent, de proche en proche, sont laissées de côté au lieu d'être refusées. Faux (par défaut) : refusées, au chemin précis.
        /// </param>
        public static ExplorationLoadResult Validate(ExplorationDocument document, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts,
            ValidationReport? report = null, bool skipUnlinked = false)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (items is null) throw new ArgumentNullException(nameof(items));
            ValidationReport r = report ?? new ValidationReport();
            int version = document.SchemaVersion == 1 ? 1 : CurrentSchemaVersion;   // V3.24.1 : la version 1 est encore lue
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new ExplorationLoadResult(r, null);
            if (!(document.Data is ExplorationData d)) { Missing(r, "$.data", "données"); return new ExplorationLoadResult(r, null); }
            HashSet<string> skipped = skipUnlinked ? Unlinked(d, zones) : new HashSet<string>(StringComparer.Ordinal);
            var c = new Checker(r, zones, items, texts, skipped);
            List<ExplorerRank> ranks = c.Ranks(d.Ranks);
            var treasures = c.Each(d.Treasures, "$.data.treasures", MaxTreasures, "trésors", c.Treasure);
            var stones = c.Each(d.Stones, "$.data.stones", MaxStones, "pierres gravées", c.Stone);
            var maps = c.Each(d.Maps, "$.data.maps", MaxMaps, "cartes au trésor", c.Map);
            var puzzles = c.Each(d.Puzzles, "$.data.puzzles", MaxPuzzles, "énigmes", c.Puzzle);
            var hunts = c.Each(d.Hunts, "$.data.hunts", MaxHunts, "chasses", c.Hunt);
            // V3.24.1 (version 2) : cloches des Sept Couronnes et salle cachée ; inconnues en version 1.
            if (version < BellsSince && d.Bells != null) r.Add("$.data.bells", ValidationCode.UnknownField, $"champ inconnu en version {version} (cloches : version {BellsSince}).");
            if (version < BellsSince && d.Crowns != null) r.Add("$.data.crowns", ValidationCode.UnknownField, $"champ inconnu en version {version} (salle cachée : version {BellsSince}).");
            var bells = version < BellsSince ? new List<Bell>() : c.Each(d.Bells, "$.data.bells", MaxBells, "cloches", c.Bell);
            // V3.24.8 (version 2) : les Échos-souvenirs ; inconnus en version 1.
            if (version < BellsSince && d.Echoes != null) r.Add("$.data.echoes", ValidationCode.UnknownField, $"champ inconnu en version {version} (Échos-souvenirs : version {BellsSince}).");
            var echoes = version < BellsSince ? new List<EchoMemory>() : c.Each(d.Echoes, "$.data.echoes", MaxEchoes, "Échos-souvenirs", c.Echo);
            if (version >= BellsSince) c.CheckEchoes(d.Echoes, echoes);
            c.CheckRequires();
            // Données d'essai réduites : une cloche laissée de côté laisse aussi la salle (elle les requiert toutes), donc le Cerf d'Aube.
            bool hallSkipped = d.Crowns?.Hall is string hallId && skipped.Contains(ExplorationBook.KeyOf(DiscoveryKind.Treasure, hallId));
            CrownsHall? crowns = version < BellsSince || !c.Ok || hallSkipped ? null : c.Crowns(d.Crowns, bells, treasures);
            if (!r.IsValid || !c.Ok) return new ExplorationLoadResult(r, null);
            var book = new ExplorationBook(version, document.ContentVersion!, ranks, treasures, stones, maps, puzzles, hunts, bells, crowns, echoes);
            return new ExplorationLoadResult(r, book);
        }

        /// <summary>
        /// Clés des découvertes laissées de côté : celles d'une zone absente de <paramref name="zones"/>, puis celles qui en requièrent une,
        /// de proche en proche. Seules les entrées bien formées (identifiant, zone) comptent ; les autres restent au validateur.
        /// </summary>
        private static HashSet<string> Unlinked(ExplorationData d, IReadOnlyList<ZoneDefinition> zones)
        {
            var known = new HashSet<string>(zones.Select(z => z.Id), StringComparer.Ordinal);
            var entries = new List<(string Key, string? Zone, IReadOnlyList<string?> Requires)>();
            void Add<T>(List<T?>? list, DiscoveryKind kind, Func<T, string?> id, Func<T, string?> zone, Func<T, ConditionsData?> when) where T : class
            {
                if (list is null) return;
                foreach (T? x in list)
                    if (x != null && id(x) is string i && i.Length <= 64 && LocalId.IsMatch(i))
                        entries.Add((ExplorationBook.KeyOf(kind, i), zone(x), (IReadOnlyList<string?>?)when(x)?.Requires ?? Array.Empty<string?>()));
            }
            Add(d.Treasures, DiscoveryKind.Treasure, x => x.Id, x => x.Zone, x => x.Hidden);
            Add(d.Stones, DiscoveryKind.Stone, x => x.Id, x => x.Zone, x => x.Legible);
            Add(d.Maps, DiscoveryKind.Map, x => x.Id, x => x.Zone, x => x.When);
            Add(d.Puzzles, DiscoveryKind.Puzzle, x => x.Id, x => x.Zone, x => x.When);
            Add(d.Hunts, DiscoveryKind.Hunt, x => x.Id, x => x.Zone, x => x.When);
            Add(d.Bells, DiscoveryKind.Bell, x => x.Id, x => x.Zone, x => x.When);
            Add(d.Echoes, DiscoveryKind.Echo, x => x.Id, x => x.Zone, x => x.When);   // V3.24.8
            var skipped = new HashSet<string>(entries.Where(e => e.Zone != null && !known.Contains(e.Zone)).Select(e => e.Key), StringComparer.Ordinal);
            for (bool more = true; more;)
            {
                more = false;
                foreach (var e in entries)
                    if (!skipped.Contains(e.Key) && e.Requires.Any(k => k != null && skipped.Contains(k))) more |= skipped.Add(e.Key);
            }
            return skipped;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }

        /// <summary>Vérifications d'un document, avec ce qu'elles ont déjà vu (identifiants, découvertes requises à résoudre).</summary>
        private sealed class Checker
        {
            private readonly ValidationReport _r;
            private readonly IReadOnlyList<ZoneDefinition> _zones;
            private readonly ItemCatalog _items;
            private readonly TextCatalog? _texts;
            private readonly Dictionary<string, (string Path, IReadOnlyList<string> Requires)> _keys = new Dictionary<string, (string, IReadOnlyList<string>)>(StringComparer.Ordinal);
            private readonly HashSet<string> _mapItems = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _skipped;

            public bool Ok { get; private set; } = true;

            public Checker(ValidationReport r, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts, HashSet<string> skipped)
            {
                _skipped = skipped;
                _r = r;
                _zones = zones;
                _items = items;
                _texts = texts;
            }

            private void Error(string path, ValidationCode code, string message)
            {
                _r.Add(path, code, message);
                Ok = false;
            }

            private void Need(string path, string what)
            {
                Missing(_r, path, what);
                Ok = false;
            }

            public List<T> Each<TData, T>(List<TData?>? list, string path, int max, string what, Func<TData?, string, T?> check) where TData : class where T : class
            {
                var result = new List<T>();
                if (list is null) return result;   // chaque liste est facultative
                if (list.Count > max) { Error(path, ValidationCode.LimitExceeded, $"{list.Count} {what}, au plus {max}."); return result; }
                for (int i = 0; i < list.Count; i++)
                {
                    if (_skipped.Count > 0 && Key(list[i]) is string key && _skipped.Contains(key)) continue;   // données d'essai réduites
                    if (check(list[i], $"{path}[{i}]") is T t) result.Add(t);
                }
                return result;
            }

            private static string? Key(object? x) => x switch
            {
                TreasureData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Treasure, t.Id),
                StoneData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Stone, t.Id),
                TreasureMapData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Map, t.Id),
                PuzzleData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Puzzle, t.Id),
                HuntData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Hunt, t.Id),
                BellData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Bell, t.Id),
                EchoData t when t.Id != null => ExplorationBook.KeyOf(DiscoveryKind.Echo, t.Id),
                _ => null,
            };

            public List<ExplorerRank> Ranks(List<ExplorationRankData?>? list)
            {
                var ranks = new List<ExplorerRank>();
                const string path = "$.data.ranks";
                if (list is null) { Need(path, "rangs d'explorateur"); return ranks; }
                if (list.Count < 1 || list.Count > MaxRanks) { Error(path, ValidationCode.OutOfRange, $"de 1 à {MaxRanks} rangs."); return ranks; }
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    ExplorationRankData? x = list[i];
                    if (x is null) { Need(p, "rang"); continue; }
                    string? name = Text(x.Name, p + ".name", "nom du rang", true);
                    if (x.At is null) { Need(p + ".at", "découvertes à faire"); continue; }
                    if (x.At < 0 || x.At > MaxTreasures + MaxStones + MaxMaps + MaxPuzzles + MaxHunts + MaxBells + MaxEchoes)
                    { Error(p + ".at", ValidationCode.OutOfRange, "découvertes hors des bornes du catalogue."); continue; }
                    if (i == 0 && x.At != 0) { Error(p + ".at", ValidationCode.InvalidValue, "le premier rang est atteint à 0 découverte."); continue; }
                    if (ranks.Count > 0 && x.At <= ranks[ranks.Count - 1].At) { Error(p + ".at", ValidationCode.InvalidValue, "rangs dans l'ordre, chacun plus haut que le précédent."); continue; }
                    if (name != null) ranks.Add(new ExplorerRank(x.At.Value, name));
                }
                return ranks;
            }

            // --- Champs communs -------------------------------------------------------------------------------------------------

            private string? Id(string? id, string path, DiscoveryKind kind, IReadOnlyList<string> requires)
            {
                if (id is null) { Need(path, "identifiant"); return null; }
                if (id.Length > 64 || !LocalId.IsMatch(id)) { Error(path, ValidationCode.InvalidValue, $"identifiant « {id} » invalide : minuscules, chiffres et « _ », 64 caractères au plus."); return null; }
                string key = ExplorationBook.KeyOf(kind, id);
                if (_keys.ContainsKey(key)) { Error(path, ValidationCode.DuplicateId, $"« {id} » déjà donné parmi les {ExplorationBook.PrefixOf(kind)}."); return null; }
                _keys[key] = (path.Substring(0, path.Length - ".id".Length), requires);
                return id;
            }

            private string? Text(string? key, string path, string what, bool required)
            {
                if (key is null) { if (required) Need(path, what); return null; }
                if (key.Length > 200 || !TextKey.IsMatch(key)) { Error(path, ValidationCode.InvalidValue, $"clé de texte « {key} » mal formée : « text.… »."); return null; }
                if (_texts != null && !_texts.Has(key)) { Error(path, ValidationCode.UnknownReference, $"texte « {key} » absent des textes."); return null; }
                return key;
            }

            private ZoneDefinition? Zone(string? id, string path)
            {
                if (id is null) { Need(path, "zone"); return null; }
                ZoneDefinition? zone = _zones.FirstOrDefault(z => z.Id == id);
                if (zone is null) Error(path, ValidationCode.UnknownReference, $"zone « {id} » inconnue (zones reliées : {string.Join(", ", _zones.Select(z => z.Id))}).");
                return zone;
            }

            /// <summary>Une place de la zone, dans l'aire praticable et dégagée des obstacles à <see cref="Clearance"/> (sans aire : non vérifiée).</summary>
            private GroundVector? Place(PointData? p, string path, ZoneDefinition? zone, string who)
            {
                if (p?.X is null || p.Z is null) { Need(path, $"place {who} [x, z]"); return null; }
                var at = new GroundVector(p.X.Value, p.Z.Value);
                if (zone?.Setup.Space is CombatSpace space && ZoneValidator.Clear(at, Clearance, space, who) is string why)
                { Error(path, ValidationCode.InvalidValue, why); return null; }
                return at;
            }

            private T? OneOf<T>(string? value, string path, IReadOnlyList<string> allowed, string what, Func<string, T> make) where T : class
            {
                if (value is null) { Need(path, what); return null; }
                if (!allowed.Contains(value)) { Error(path, ValidationCode.InvalidValue, $"{what} « {value} » inconnu : {string.Join(", ", allowed)}."); return null; }
                return make(value);
            }

            private DiscoveryConditions? Conditions(ConditionsData? x, string path, bool searchAllowed)
            {
                if (x is null) return DiscoveryConditions.None;
                bool good = true;
                if (x.Search == true && !searchAllowed) { Error(path + ".search", ValidationCode.UnknownField, "la fouille ne cache qu'un trésor."); good = false; }
                List<string>? Set(List<string?>? list, string field, IReadOnlyList<string> allowed, string what)
                {
                    var set = new List<string>();
                    if (list is null) return set;
                    if (list.Count == 0 || list.Count > allowed.Count) { Error($"{path}.{field}", ValidationCode.OutOfRange, $"de 1 à {allowed.Count} {what} (absent : sans condition)."); return null; }
                    for (int i = 0; i < list.Count; i++)
                    {
                        string p = $"{path}.{field}[{i}]";
                        if (list[i] is not string v) { Need(p, what); return null; }
                        if (!allowed.Contains(v)) { Error(p, ValidationCode.InvalidValue, $"« {v} » inconnu : {string.Join(", ", allowed)}."); return null; }
                        if (set.Contains(v)) { Error(p, ValidationCode.DuplicateId, $"« {v} » déjà donné."); return null; }
                        set.Add(v);
                    }
                    return set;
                }
                List<string>? phases = Set(x.Phases, "phases", Phases, "moments de la journée");
                List<string>? weather = Set(x.Weather, "weather", WeatherIds, "temps");
                List<string>? seasons = Set(x.Seasons, "seasons", SeasonIds, "saisons");
                var requires = new List<string>();
                if (x.Requires != null)
                {
                    if (x.Requires.Count == 0 || x.Requires.Count > MaxRequires) { Error(path + ".requires", ValidationCode.OutOfRange, $"de 1 à {MaxRequires} découvertes requises."); good = false; }
                    else
                        for (int i = 0; i < x.Requires.Count; i++)
                        {
                            string p = $"{path}.requires[{i}]";
                            if (x.Requires[i] is not string k) { Need(p, "découverte requise"); good = false; }
                            else if (!IsKey(k)) { Error(p, ValidationCode.InvalidValue, $"clé « {k} » mal formée : « stone.… », « puzzle.… », « treasure.… », « map.… », « hunt.… », « bell.… » ou « echo.… »."); good = false; }
                            else if (requires.Contains(k)) { Error(p, ValidationCode.DuplicateId, $"« {k} » déjà requise."); good = false; }
                            else requires.Add(k);
                        }
                }
                if (!good || phases is null || weather is null || seasons is null) return null;
                return new DiscoveryConditions(x.Search == true, phases, weather, seasons, requires);
            }

            private DiscoveryRewards? Rewards(ExplorationRewardsData? x, string path, bool required)
            {
                if (x is null)
                {
                    if (required) { Need(path, "récompenses"); return null; }
                    return DiscoveryRewards.None;
                }
                bool good = true;
                var items = new List<(string, int)>();
                if (x.Items != null)
                {
                    if (x.Items.Count > MaxRewardItems) { Error(path + ".items", ValidationCode.LimitExceeded, $"au plus {MaxRewardItems} objets."); good = false; }
                    else
                        for (int i = 0; i < x.Items.Count; i++)
                        {
                            string p = $"{path}.items[{i}]";
                            if (x.Items[i]?.Item is not string item || !_items.TryGetItem(item, out ItemDefinition def)) { Error(p + ".item", ValidationCode.UnknownReference, $"objet inconnu « {x.Items[i]?.Item} »."); good = false; }
                            else if (x.Items[i]!.Count is not int count || count < 1 || count > def.Stack) { Error(p + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {def.Stack}]."); good = false; }
                            else if (items.Any(t => t.Item1 == item)) { Error(p + ".item", ValidationCode.DuplicateId, $"objet « {item} » déjà donné."); good = false; }
                            else items.Add((item, count));
                        }
                }
                long money = x.Money ?? 0, xp = x.Xp ?? 0;
                if (money < 0 || money > MaxMoney) { Error(path + ".money", ValidationCode.OutOfRange, $"or hors de [0, {MaxMoney}] sous."); good = false; }
                if (xp < 0 || xp > MaxXp) { Error(path + ".xp", ValidationCode.OutOfRange, $"expérience hors de [0, {MaxXp}]."); good = false; }
                if (!good) return null;
                var rewards = new DiscoveryRewards(items, money, xp);
                if (required && rewards.IsEmpty) { Error(path, ValidationCode.InvalidValue, "au moins une récompense (objet, or ou expérience)."); return null; }
                return rewards;
            }

            // --- Genres ---------------------------------------------------------------------------------------------------------

            public Treasure? Treasure(TreasureData? x, string path)
            {
                if (x is null) { Need(path, "trésor"); return null; }
                DiscoveryConditions? when = Conditions(x.Hidden, path + ".hidden", true);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Treasure, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom du trésor", true);
                string? look = OneOf(x.Look, path + ".look", TreasureLooks, "allure du trésor", v => v);
                GroundVector? at = Place(x.Position, path + ".position", zone, "du trésor");
                string? text = Text(x.Text, path + ".text", "texte à l'ouverture", true);
                string? clue = Text(x.Clue, path + ".clue", "indice", false);
                if (x.Clue != null && clue is null) return null;
                if (x.Clue != null && x.Hidden is null) { Error(path + ".clue", ValidationCode.InvalidValue, "un indice ne sert qu'à un trésor caché (« hidden »)."); return null; }
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", true);
                if (id is null || zone is null || name is null || look is null || at is null || text is null || when is null || rewards is null) return null;
                return new Treasure(id, zone.Id, name, look, at.Value, text, clue, when, rewards);
            }

            public EngravedStone? Stone(StoneData? x, string path)
            {
                if (x is null) { Need(path, "pierre gravée"); return null; }
                DiscoveryConditions? when = Conditions(x.Legible, path + ".legible", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Stone, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom de la pierre", true);
                string? era = OneOf(x.Era, path + ".era", Eras, "époque", v => v);
                GroundVector? at = Place(x.Position, path + ".position", zone, "de la pierre");
                string? text = Text(x.Text, path + ".text", "texte gravé", true);
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", false);
                if (id is null || zone is null || name is null || era is null || at is null || text is null || when is null || rewards is null) return null;
                return new EngravedStone(id, zone.Id, name, era, at.Value, text, when, rewards);
            }

            public TreasureMap? Map(TreasureMapData? x, string path)
            {
                if (x is null) { Need(path, "carte au trésor"); return null; }
                DiscoveryConditions? when = Conditions(x.When, path + ".when", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Map, when?.Requires ?? Array.Empty<string>());
                string? item = null;
                if (x.Item is null) Need(path + ".item", "objet de la carte");
                else if (!_items.TryGetItem(x.Item, out ItemDefinition def)) Error(path + ".item", ValidationCode.UnknownReference, $"objet « {x.Item} » absent du catalogue.");
                else if (def.Stack != 1) Error(path + ".item", ValidationCode.InvalidValue, $"une carte ne s'empile pas (pile de {def.Stack}).");
                else if (!_mapItems.Add(x.Item)) Error(path + ".item", ValidationCode.DuplicateId, $"objet « {x.Item} » déjà la carte d'un autre trésor.");
                else item = x.Item;
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                GroundVector? at = Place(x.Position, path + ".position", zone, "du trésor enfoui");
                Fixed radius = Fixed.Zero;
                if (x.Radius is null) Need(path + ".radius", "rayon où creuser");
                else if (x.Radius < MinRadius || x.Radius > MaxRadius) Error(path + ".radius", ValidationCode.OutOfRange, $"rayon hors de [{MinRadius}, {MaxRadius}] m.");
                else radius = x.Radius.Value;
                string? riddle = Text(x.Riddle, path + ".riddle", "énigme de la carte", true);
                string? text = Text(x.Text, path + ".text", "texte du trésor déterré", true);
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", true);
                if (id is null || item is null || zone is null || at is null || radius == Fixed.Zero || riddle is null || text is null || when is null || rewards is null) return null;
                return new TreasureMap(id, item, zone.Id, at.Value, radius, riddle, x.Drawing == true, text, when, rewards);
            }

            public Puzzle? Puzzle(PuzzleData? x, string path)
            {
                if (x is null) { Need(path, "énigme"); return null; }
                DiscoveryConditions? when = Conditions(x.When, path + ".when", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Puzzle, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom de l'énigme", true);
                PuzzleKind? kind = x.Kind switch
                {
                    "sequence" => PuzzleKind.Sequence,
                    "rotate" => PuzzleKind.Rotate,
                    "toggle" => PuzzleKind.Toggle,
                    "pairs" => PuzzleKind.Pairs,
                    _ => null,
                };
                if (x.Kind is null) Need(path + ".kind", "genre de l'énigme");
                else if (kind is null) Error(path + ".kind", ValidationCode.InvalidValue, $"genre « {x.Kind} » inconnu : sequence, rotate, toggle ou pairs.");
                string? look = OneOf(x.Look, path + ".look", PuzzleLooks, "allure de l'énigme", v => v);
                GroundVector? center = Place(x.Position, path + ".position", zone, "de l'énigme");
                string? text = Text(x.Text, path + ".text", "texte de l'énigme", true);
                string? solved = Text(x.Solved, path + ".solved", "texte de la résolution", true);
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", true);
                List<PuzzleElement>? elements = kind is PuzzleKind k ? Elements(x, path, k, zone, center) : null;
                var solution = new List<int>();
                if (kind == PuzzleKind.Sequence && elements != null)
                {
                    if (x.Solution is null) Need(path + ".solution", "ordre à trouver");
                    else if (x.Solution.Count < PuzzleRules.MinMoves || x.Solution.Count > PuzzleRules.MaxSolution)
                        Error(path + ".solution", ValidationCode.OutOfRange, $"ordre de {PuzzleRules.MinMoves} à {PuzzleRules.MaxSolution} éléments.");
                    else
                        for (int i = 0; i < x.Solution.Count; i++)
                        {
                            string p = $"{path}.solution[{i}]";
                            int index = elements.FindIndex(e => e.Id == x.Solution[i]);
                            if (x.Solution[i] is null) Need(p, "élément");
                            else if (index < 0) Error(p, ValidationCode.UnknownReference, $"élément « {x.Solution[i]} » absent de l'énigme.");
                            else solution.Add(index);
                        }
                }
                else if (x.Solution != null && kind != null) Error(path + ".solution", ValidationCode.UnknownField, "un ordre ne sert qu'à une énigme « sequence ».");
                if (id is null || zone is null || name is null || kind is null || look is null || center is null || text is null || solved is null
                    || when is null || rewards is null || elements is null || !Ok) return null;
                if (kind == PuzzleKind.Sequence && solution.Count != x.Solution!.Count) return null;
                if (kind == PuzzleKind.Sequence && elements.Any(e => !solution.Contains(e.Index)) && elements.Count - solution.Distinct().Count() > elements.Count / 2)
                { Error(path + ".elements", ValidationCode.InvalidValue, "au plus la moitié des éléments en leurre (hors de l'ordre)."); return null; }
                var puzzle = new Puzzle(id, zone.Id, name, kind.Value, look, center.Value, text, solved, elements, solution, when, rewards);
                if (puzzle.Shortest < 0) { Error(path, ValidationCode.InvalidValue, "énigme sans solution depuis son état de départ."); return null; }
                if (puzzle.Shortest < PuzzleRules.MinMoves) { Error(path, ValidationCode.InvalidValue, $"énigme résolue en {puzzle.Shortest} coup(s) : {PuzzleRules.MinMoves} au moins."); return null; }
                return puzzle;
            }

            private List<PuzzleElement>? Elements(PuzzleData x, string path, PuzzleKind kind, ZoneDefinition? zone, GroundVector? center)
            {
                string lp = path + ".elements";
                if (x.Elements is null) { Need(lp, "éléments"); return null; }
                int min = kind == PuzzleKind.Pairs ? 4 : 2;
                if (x.Elements.Count < min || x.Elements.Count > PuzzleRules.MaxElements)
                { Error(lp, ValidationCode.OutOfRange, $"de {min} à {PuzzleRules.MaxElements} éléments."); return null; }
                if (kind == PuzzleKind.Pairs && x.Elements.Count % 2 != 0) { Error(lp, ValidationCode.InvalidValue, "des symboles par paires : un nombre pair d'éléments."); return null; }
                var ids = new List<string>();
                for (int i = 0; i < x.Elements.Count; i++)
                {
                    string? eid = x.Elements[i]?.Id;
                    if (eid is null) { Need($"{lp}[{i}].id", "identifiant de l'élément"); return null; }
                    if (eid.Length > 64 || !LocalId.IsMatch(eid)) { Error($"{lp}[{i}].id", ValidationCode.InvalidValue, $"identifiant « {eid} » invalide."); return null; }
                    if (ids.Contains(eid)) { Error($"{lp}[{i}].id", ValidationCode.DuplicateId, $"élément « {eid} » déjà donné."); return null; }
                    ids.Add(eid);
                }
                var pairs = new List<string>();
                var result = new List<PuzzleElement>();
                bool good = true;
                for (int i = 0; i < x.Elements.Count; i++)
                {
                    PuzzleElementData e = x.Elements[i]!;
                    string p = $"{lp}[{i}]";
                    string? name = Text(e.Name, p + ".name", "nom de l'élément", true);
                    GroundVector? at = Place(e.Position, p + ".position", zone, "de l'élément");
                    if (at is GroundVector a && center is GroundVector c && Beyond(a, c, MaxElementSpread))
                    { Error(p + ".position", ValidationCode.OutOfRange, $"élément à plus de {MaxElementSpread} m du centre de l'énigme."); at = null; }
                    if (at is GroundVector a2)
                        foreach (PuzzleElement other in result)
                            if (!Beyond(a2, other.Position, 1.5m)) { Error(p + ".position", ValidationCode.InvalidValue, $"à moins de 1,5 m de l'élément « {other.Id} »."); at = null; break; }
                    int faces = 0, initial = 0, target = 0, pair = -1;
                    var links = new List<int>();
                    bool turns = kind == PuzzleKind.Rotate || kind == PuzzleKind.Toggle;
                    if (kind == PuzzleKind.Rotate)
                    {
                        if (e.Faces is null) { Need(p + ".faces", "faces de la pierre"); good = false; }
                        else if (e.Faces < 2 || e.Faces > PuzzleRules.MaxFaces) { Error(p + ".faces", ValidationCode.OutOfRange, $"faces hors de [2, {PuzzleRules.MaxFaces}]."); good = false; }
                        else faces = e.Faces.Value;
                    }
                    else if (e.Faces != null) { Error(p + ".faces", ValidationCode.UnknownField, "des faces ne servent qu'à une énigme « rotate »."); good = false; }
                    if (kind == PuzzleKind.Toggle) faces = 2;
                    if (turns)
                    {
                        if (e.Initial is null) { Need(p + ".initial", "face (ou plaque) de départ"); good = false; }
                        else if (faces >= 2 && (e.Initial < 0 || e.Initial >= faces)) { Error(p + ".initial", ValidationCode.OutOfRange, $"hors de [0, {faces - 1}]."); good = false; }
                        else initial = e.Initial.Value;
                        if (e.Target is null) { Need(p + ".target", "face (ou plaque) cible"); good = false; }
                        else if (faces >= 2 && (e.Target < 0 || e.Target >= faces)) { Error(p + ".target", ValidationCode.OutOfRange, $"hors de [0, {faces - 1}]."); good = false; }
                        else target = e.Target.Value;
                        if (e.Links != null)
                        {
                            if (e.Links.Count > PuzzleRules.MaxLinks) { Error(p + ".links", ValidationCode.LimitExceeded, $"au plus {PuzzleRules.MaxLinks} éléments liés."); good = false; }
                            else
                                for (int k = 0; k < e.Links.Count; k++)
                                {
                                    int index = e.Links[k] is string l ? ids.IndexOf(l) : -1;
                                    if (index < 0) { Error($"{p}.links[{k}]", ValidationCode.UnknownReference, $"élément « {e.Links[k]} » absent de l'énigme."); good = false; }
                                    else if (index == i) { Error($"{p}.links[{k}]", ValidationCode.InvalidValue, "un élément ne se lie pas à lui-même."); good = false; }
                                    else if (links.Contains(index)) { Error($"{p}.links[{k}]", ValidationCode.DuplicateId, $"« {e.Links[k]} » déjà lié."); good = false; }
                                    else links.Add(index);
                                }
                        }
                    }
                    else
                    {
                        if (e.Initial != null) { Error(p + ".initial", ValidationCode.UnknownField, "un départ ne sert qu'aux pierres et aux plaques."); good = false; }
                        if (e.Target != null) { Error(p + ".target", ValidationCode.UnknownField, "une cible ne sert qu'aux pierres et aux plaques."); good = false; }
                        if (e.Links != null) { Error(p + ".links", ValidationCode.UnknownField, "des liens ne servent qu'aux pierres et aux plaques."); good = false; }
                    }
                    if (kind == PuzzleKind.Pairs)
                    {
                        if (e.Pair is null) { Need(p + ".pair", "paire du symbole"); good = false; }
                        else if (e.Pair.Length > 64 || !LocalId.IsMatch(e.Pair)) { Error(p + ".pair", ValidationCode.InvalidValue, $"paire « {e.Pair} » invalide."); good = false; }
                        else
                        {
                            if (!pairs.Contains(e.Pair)) pairs.Add(e.Pair);
                            pair = pairs.IndexOf(e.Pair);
                        }
                    }
                    else if (e.Pair != null) { Error(p + ".pair", ValidationCode.UnknownField, "une paire ne sert qu'à une énigme « pairs »."); good = false; }
                    if (name is null || at is null) good = false;
                    if (good) result.Add(new PuzzleElement(ids[i], i, name!, at!.Value, faces, initial, target, links, pair));
                }
                if (!good) { Ok = false; return null; }
                if (kind == PuzzleKind.Pairs)
                    for (int g = 0; g < pairs.Count; g++)
                        if (result.Count(e => e.Pair == g) != 2) { Error(lp, ValidationCode.InvalidValue, $"la paire « {pairs[g]} » doit avoir exactement deux symboles."); return null; }
                if (kind == PuzzleKind.Rotate)
                {
                    long states = 1;
                    foreach (PuzzleElement e in result) states = Math.Min(long.MaxValue / PuzzleRules.MaxFaces, states * e.Faces);
                    if (states > PuzzleRules.MaxStates) { Error(lp, ValidationCode.LimitExceeded, $"{states} états, au plus {PuzzleRules.MaxStates} (produit des faces)."); return null; }
                }
                return result;
            }

            public Hunt? Hunt(HuntData? x, string path)
            {
                if (x is null) { Need(path, "chasse"); return null; }
                DiscoveryConditions? when = Conditions(x.When, path + ".when", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Hunt, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom de la chasse", true);
                GroundVector? beastAt = null;
                if (x.Beast != null && zone != null)
                {
                    if (zone.PopulationOf(x.Beast) is null) Error(path + ".beast", ValidationCode.UnknownReference, $"bête « {x.Beast} » absente des populations de « {zone.Id} ».");
                    else beastAt = zone.Setup.Combatants.FirstOrDefault(c => c.Id == x.Beast)?.Placement?.Position;
                }
                var steps = new List<HuntStep>();
                bool good = true;
                if (x.Steps is null) { Need(path + ".steps", "traces"); good = false; }
                else if (x.Steps.Count < 2 || x.Steps.Count > MaxSteps) { Error(path + ".steps", ValidationCode.OutOfRange, $"de 2 à {MaxSteps} traces."); good = false; }
                else
                    for (int i = 0; i < x.Steps.Count; i++)
                    {
                        string p = $"{path}.steps[{i}]";
                        HuntStepData? s = x.Steps[i];
                        if (s is null) { Need(p, "trace"); good = false; continue; }
                        string? kind = OneOf(s.Kind, p + ".kind", TraceKinds, "genre de trace", v => v);
                        GroundVector? at = Place(s.Position, p + ".position", zone, "de la trace");
                        string? text = Text(s.Text, p + ".text", "texte de la trace", true);
                        if (at is GroundVector a && steps.Count > 0 && Gap(a, steps[steps.Count - 1].Position, p + ".position") is false) at = null;
                        if (kind is null || at is null || text is null) { good = false; continue; }
                        steps.Add(new HuntStep(kind, at.Value, text));
                    }
                HuntStep? den = null;
                string dp = path + ".den";
                if (x.Den is null) { Need(dp, "tanière"); good = false; }
                else
                {
                    if (x.Den.Kind != null && x.Den.Kind != "taniere") { Error(dp + ".kind", ValidationCode.InvalidValue, "la tanière n'a pas d'autre genre que « taniere »."); good = false; }
                    GroundVector? at = Place(x.Den.Position, dp + ".position", zone, "de la tanière");
                    string? text = Text(x.Den.Text, dp + ".text", "texte de la tanière", true);
                    if (at is GroundVector a && steps.Count > 0 && Gap(a, steps[steps.Count - 1].Position, dp + ".position") is false) at = null;
                    if (at is GroundVector b && beastAt is GroundVector beast && Beyond(b, beast, MaxDenToBeast))
                    { Error(dp + ".position", ValidationCode.OutOfRange, $"tanière à plus de {MaxDenToBeast} m de la place de « {x.Beast} »."); at = null; }
                    if (at is null || text is null) good = false;
                    else den = new HuntStep("taniere", at.Value, text);
                }
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", true);
                if (!good || id is null || zone is null || name is null || den is null || when is null || rewards is null || (x.Beast != null && zone.PopulationOf(x.Beast) is null)) return null;
                return new Hunt(id, zone.Id, name, x.Beast, steps, den, when, rewards);
            }

            /// <summary>V3.24.1 : une cloche des Sept Couronnes (version 2).</summary>
            public Bell? Bell(BellData? x, string path)
            {
                if (x is null) { Need(path, "cloche"); return null; }
                DiscoveryConditions? when = Conditions(x.When, path + ".when", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Bell, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom de la cloche", true);
                string? crown = Text(x.Crown, path + ".crown", "couronne de la cloche", true);
                GroundVector? at = Place(x.Position, path + ".position", zone, "de la cloche");
                string? text = Text(x.Text, path + ".text", "texte de la première sonnée", true);
                string? clue = Text(x.Clue, path + ".clue", "indice", false);
                bool good = x.Clue is null || clue != null;
                int tone = -1;
                if (x.Tone is null) Need(path + ".tone", "note de la cloche");
                else if (x.Tone < 0 || x.Tone > MaxTone) Error(path + ".tone", ValidationCode.OutOfRange, $"note hors de [0, {MaxTone}].");
                else if (!_tones.Add(x.Tone.Value)) Error(path + ".tone", ValidationCode.DuplicateId, $"note {x.Tone} déjà celle d'une autre cloche : chaque cloche a son son.");
                else tone = x.Tone.Value;
                Fixed perch = Fixed.Zero;
                if (x.Perch is Fixed h)
                {
                    if (h < Fixed.Zero || h > MaxPerch) { Error(path + ".perch", ValidationCode.OutOfRange, $"hauteur hors de [0, {MaxPerch}] m."); good = false; }
                    else perch = h;
                }
                if (x.Guardian != null && zone != null)
                {
                    if (zone.PopulationOf(x.Guardian) is null) { Error(path + ".guardian", ValidationCode.UnknownReference, $"gardien « {x.Guardian} » absent des populations de « {zone.Id} »."); good = false; }
                    else if (zone.Setup.Combatants.FirstOrDefault(c => c.Id == x.Guardian)?.Placement?.Position is GroundVector g && at is GroundVector b && Beyond(g, b, MaxGuardianSpread))
                    { Error(path + ".guardian", ValidationCode.OutOfRange, $"gardien « {x.Guardian} » à plus de {MaxGuardianSpread} m de sa cloche."); good = false; }
                }
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", true);
                if (!good || id is null || zone is null || name is null || crown is null || at is null || text is null || tone < 0 || when is null || rewards is null) return null;
                return new Bell(id, zone.Id, name, crown, at.Value, tone, perch, text, clue, x.Guardian, when, rewards);
            }

            private readonly HashSet<int> _tones = new HashSet<int>();

            private readonly HashSet<int> _echoOrders = new HashSet<int>();

            /// <summary>V3.24.8 : clé de l'Écho secret (le premier), qui requiert implicitement tous les autres Échos (revue Codex de la PR #414).</summary>
            private string? _secretEcho;

            /// <summary>
            /// V3.24.8 : un Écho-souvenir : identifiant, zone, place dégagée, nom, témoin, silhouette connue, place au livre unique (1 à
            /// <see cref="MaxEchoes"/>), de <see cref="MinEchoLines"/> à <see cref="MaxEchoLines"/> pages présentes, indice facultatif ; un Écho
            /// de lune fendue (<c>moon</c>) se montre la nuit seulement (moments absents ou « night » seul) ; un Écho secret ne requiert aucune
            /// découverte (il requiert tous les autres Échos). Récompenses facultatives (or et expérience bornés).
            /// </summary>
            public EchoMemory? Echo(EchoData? x, string path)
            {
                if (x is null) { Need(path, "Écho-souvenir"); return null; }
                DiscoveryConditions? when = Conditions(x.When, path + ".when", false);
                string? id = Id(x.Id, path + ".id", DiscoveryKind.Echo, when?.Requires ?? Array.Empty<string>());
                ZoneDefinition? zone = Zone(x.Zone, path + ".zone");
                string? name = Text(x.Name, path + ".name", "nom de l'Écho", true);
                string? witness = Text(x.Witness, path + ".witness", "témoin de l'Écho", true);
                string? look = OneOf(x.Look, path + ".look", EchoLooks, "silhouette", v => v);
                GroundVector? at = Place(x.Position, path + ".position", zone, "de l'Écho");
                string? clue = Text(x.Clue, path + ".clue", "indice", false);
                bool good = x.Clue is null || clue != null;
                int order = 0;
                if (x.Order is null) Need(path + ".order", "place au livre des Échos");
                else if (x.Order < 1 || x.Order > MaxEchoes) Error(path + ".order", ValidationCode.OutOfRange, $"place au livre hors de [1, {MaxEchoes}].");
                else if (!_echoOrders.Add(x.Order.Value)) Error(path + ".order", ValidationCode.DuplicateId, $"place {x.Order} déjà celle d'un autre Écho.");
                else order = x.Order.Value;
                var lines = new List<string>();
                if (x.Lines is null) Need(path + ".lines", "pages de la scène");
                else if (x.Lines.Count < MinEchoLines || x.Lines.Count > MaxEchoLines)
                { Error(path + ".lines", ValidationCode.OutOfRange, $"de {MinEchoLines} à {MaxEchoLines} pages de scène."); good = false; }
                else
                    for (int i = 0; i < x.Lines.Count; i++)
                    {
                        string? line = Text(x.Lines[i], $"{path}.lines[{i}]", "page de la scène", true);
                        if (line is null) good = false;
                        else if (lines.Contains(line)) { Error($"{path}.lines[{i}]", ValidationCode.DuplicateId, $"page « {line} » déjà donnée."); good = false; }
                        else lines.Add(line);
                    }
                bool moon = x.Moon == true, secret = x.Secret == true;
                if (moon && when != null && when.Phases.Count > 0 && !(when.Phases.Count == 1 && when.Phases[0] == "night"))
                { Error(path + ".when.phases", ValidationCode.InvalidValue, "un Écho de lune fendue se montre la nuit : moments absents ou « night » seul."); good = false; }
                if (secret && when != null && when.Requires.Count > 0)
                { Error(path + ".when.requires", ValidationCode.InvalidValue, "un Écho secret ne requiert aucune découverte : il requiert tous les autres Échos."); good = false; }
                if (secret && id != null && _secretEcho is null) _secretEcho = ExplorationBook.KeyOf(DiscoveryKind.Echo, id);   // ses dépendances implicites, pour les boucles
                DiscoveryRewards? rewards = Rewards(x.Rewards, path + ".rewards", false);
                if (!good || id is null || zone is null || name is null || witness is null || look is null || at is null || order == 0 || when is null || rewards is null)
                    return null;
                return new EchoMemory(id, zone.Id, name, witness, order, look, at.Value, lines, clue, moon, secret, when, rewards);
            }

            /// <summary>V3.24.8 : au plus un Écho secret, et jamais seul (il se montre quand tous les autres sont regardés).</summary>
            public void CheckEchoes(List<EchoData?>? data, List<EchoMemory> echoes)
            {
                if (data is null) return;
                var secrets = new List<int>();
                for (int i = 0; i < data.Count; i++) if (data[i]?.Secret == true) secrets.Add(i);
                if (secrets.Count > 1) Error($"$.data.echoes[{secrets[1]}].secret", ValidationCode.InvalidValue, "un seul Écho secret (le treizième).");
                else if (secrets.Count == 1 && data.Count < 2) Error($"$.data.echoes[{secrets[0]}].secret", ValidationCode.InvalidValue, "un Écho secret demande au moins un autre Écho.");
            }

            /// <summary>
            /// V3.24.1 : la salle cachée des Sept Couronnes : avec des cloches, obligatoire ; un trésor du catalogue qui requiert toutes les
            /// cloches et rien d'autre ; le Cerf d'Aube à sa place, dans la zone de la salle, à moins de 30 m d'elle. Sans cloche, absente.
            /// </summary>
            public CrownsHall? Crowns(CrownsData? x, List<Bell> bells, List<Treasure> treasures)
            {
                const string path = "$.data.crowns";
                if (bells.Count == 0)
                {
                    if (x != null) Error(path, ValidationCode.InvalidValue, "une salle cachée sans cloche à sonner.");
                    return null;
                }
                if (x is null) { Need(path, "salle cachée des Sept Couronnes"); return null; }
                string? text = Text(x.Text, path + ".text", "texte de la dernière sonnée", true);
                Treasure? hall = null;
                if (x.Hall is null) Need(path + ".hall", "trésor de la salle cachée");
                else if (!(treasures.FirstOrDefault(t => t.Id == x.Hall) is Treasure t)) Error(path + ".hall", ValidationCode.UnknownReference, $"trésor « {x.Hall} » absent du catalogue.");
                else if (t.Conditions.Requires.Count != bells.Count || bells.Any(b => !t.Conditions.Requires.Contains(b.Key)) || t.Conditions.Search || !t.Conditions.Always)
                    Error(path + ".hall", ValidationCode.InvalidValue, $"la salle « {x.Hall} » requiert toutes les cloches, et rien d'autre (ni fouille, ni moment, ni temps, ni saison).");
                else hall = t;
                ZoneDefinition? zone = hall is null ? null : _zones.FirstOrDefault(z => z.Id == hall.Zone);
                GroundVector? stag = Place(x.Stag, path + ".stag", zone, "du Cerf d'Aube");
                if (stag is GroundVector s && hall != null && Beyond(s, hall.Position, 30)) { Error(path + ".stag", ValidationCode.OutOfRange, "le Cerf d'Aube à plus de 30 m de la salle."); stag = null; }
                if (hall is null || stag is null || text is null) return null;
                return new CrownsHall(hall, stag.Value, text);
            }

            /// <summary>Écart entre deux étapes de piste dans [<see cref="MinStepGap"/>, <see cref="MaxStepGap"/>] m ; sinon une erreur, et faux.</summary>
            private bool Gap(GroundVector a, GroundVector b, string path)
            {
                if (!Beyond(a, b, MinStepGap)) { Error(path, ValidationCode.OutOfRange, $"à moins de {MinStepGap} m de l'étape d'avant."); return false; }
                if (Beyond(a, b, MaxStepGap)) { Error(path, ValidationCode.OutOfRange, $"à plus de {MaxStepGap} m de l'étape d'avant : la piste se perd."); return false; }
                return true;
            }

            /// <summary>Champ des découvertes requises selon le genre de la clé (trésor : « hidden », pierre : « legible », sinon « when »).</summary>
            private static string RequiresField(string key) =>
                key.StartsWith("treasure.", StringComparison.Ordinal) ? "hidden" : key.StartsWith("stone.", StringComparison.Ordinal) ? "legible" : "when";

            /// <summary>
            /// Découvertes requises : connues, jamais soi-même, sans boucle. V3.24.8 (revue Codex de la PR #414) : l'Écho secret requiert
            /// implicitement tous les autres Échos (<c>WorldSession.OtherEchoesSeen</c>) ; ces dépendances comptent dans la recherche des
            /// boucles, directes (un Écho qui requiert le secret) ou par une autre découverte. Une boucle qui passe par le secret est
            /// signalée sur la découverte requise qui le nomme.
            /// </summary>
            public void CheckRequires()
            {
                foreach (KeyValuePair<string, (string Path, IReadOnlyList<string> Requires)> entry in _keys)
                    for (int i = 0; i < entry.Value.Requires.Count; i++)
                    {
                        string k = entry.Value.Requires[i];
                        string p = $"{entry.Value.Path}.{RequiresField(entry.Key)}.requires[{i}]";
                        if (k == entry.Key) Error(p, ValidationCode.InvalidValue, "une découverte ne se requiert pas elle-même.");
                        else if (!_keys.ContainsKey(k)) Error(p, ValidationCode.UnknownReference, $"découverte « {k} » absente du catalogue.");
                    }
                if (!Ok) return;
                string? secret = _secretEcho != null && _keys.ContainsKey(_secretEcho) ? _secretEcho : null;
                string echoPrefix = ExplorationBook.PrefixOf(DiscoveryKind.Echo) + ".";
                List<string> others = secret is null ? new List<string>()
                    : _keys.Keys.Where(k => k != secret && k.StartsWith(echoPrefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
                IEnumerable<string> Next(string key) => key == secret ? _keys[key].Requires.Concat(others) : _keys[key].Requires;
                // Sans boucle : parcours en profondeur (gris : en cours, noir : fini) ; la pile garde le chemin pour nommer la boucle.
                var state = new Dictionary<string, int>(StringComparer.Ordinal);
                var stack = new List<string>();
                List<string>? loop = null;
                bool Visit(string key)
                {
                    if (state.TryGetValue(key, out int s))
                    {
                        if (s == 2) return true;
                        loop = stack.Skip(stack.IndexOf(key)).ToList();
                        return false;
                    }
                    state[key] = 1;
                    stack.Add(key);
                    foreach (string next in Next(key))
                        if (!Visit(next)) return false;
                    stack.RemoveAt(stack.Count - 1);
                    state[key] = 2;
                    return true;
                }
                foreach (string key in _keys.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (Visit(key)) continue;
                    List<string> cycle = loop ?? new List<string> { key };
                    string chain = string.Join(" → ", cycle.Concat(new[] { cycle[0] }).Select(k => $"« {k} »"));
                    int at = secret is null ? -1 : cycle.IndexOf(secret);
                    if (at < 0) { Error(_keys[cycle[0]].Path, ValidationCode.InvalidValue, $"découvertes requises en boucle : {chain}."); return; }
                    // La boucle passe par le secret : la découverte d'avant le nomme explicitement.
                    string before = cycle[(at + cycle.Count - 1) % cycle.Count];
                    int index = 0;
                    for (int i = 0; i < _keys[before].Requires.Count; i++) if (_keys[before].Requires[i] == secret) { index = i; break; }
                    Error($"{_keys[before].Path}.{RequiresField(before)}.requires[{index}]", ValidationCode.InvalidValue,
                        $"découvertes requises en boucle : {chain} ; l'Écho secret « {secret} » requiert implicitement tous les autres Échos.");
                    return;
                }
            }
        }

        /// <summary>La distance de <paramref name="a"/> à <paramref name="b"/> dépasse <paramref name="meters"/> (arithmétique entière vérifiée).</summary>
        public static bool Beyond(GroundVector a, GroundVector b, decimal meters)
        {
            long dx = checked(a.X.Raw - b.X.Raw), dz = checked(a.Z.Raw - b.Z.Raw);
            long r = (long)(meters * Fixed.Scale);
            return checked(dx * dx + dz * dz) > checked(r * r);
        }
    }
}
