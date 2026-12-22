using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Items;
using EdS.Data.Merchants;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;
using EdS.Domain.Space;

namespace EdS.Data.Moon
{
    /// <summary>V3.24.7 : document brut du catalogue de la lune fendue (<c>kind: "moon"</c>), tel que lu (forme seulement).</summary>
    public sealed class MoonDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public MoonData? Data { get; set; }
    }

    public sealed class MoonData
    {
        public string? Zone { get; set; }
        public List<string?>? Creatures { get; set; }
        public bool? MistEchoes { get; set; }
        public List<WorldEventData?>? Rifts { get; set; }
        public List<string?>? OpenMerchants { get; set; }
        public string? Peddler { get; set; }
        public MoonSignsData? Signs { get; set; }

        /// <summary>Correctifs du 21 décembre 2026 (version 2) : porte où rentre chaque PNJ nommé la Nuit Rouge.</summary>
        public List<MoonHomeData?>? Homes { get; set; }
    }

    public sealed class MoonHomeData
    {
        public string? Npc { get; set; }
        public PointData? Position { get; set; }

        /// <summary>Décision de Damien du 22 décembre 2026 (version 3) : clé de la phrase que dit ce PNJ derrière sa porte.</summary>
        public string? Words { get; set; }
    }

    public sealed class MoonSignsData
    {
        public string? Red { get; set; }
        public string? Omen { get; set; }
        public string? End { get; set; }
    }

    /// <summary>Correctifs du 21 décembre 2026 : la porte où rentre un PNJ nommé la Nuit Rouge, et (version 3) ce qu'il dit derrière elle.</summary>
    public sealed class MoonHome
    {
        public string Npc { get; }
        public GroundVector Position { get; }

        /// <summary>Clé de sa phrase de Nuit Rouge, propre à lui ; null avant la version 3 (il garde son accueil).</summary>
        public string? Words { get; }

        internal MoonHome(string npc, GroundVector position, string? words)
        {
            Npc = npc;
            Position = position;
            Words = words;
        }
    }

    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue », décision 1 de Damien du 19 décembre 2026 : la nuit de lune fendue est la Nuit Rouge, une fois par
    /// mois réel) : ce que la Nuit Rouge change dans une zone. Le calendrier est <c>EdS.Domain.Time.LunarCalendar</c> ; ce catalogue dit le
    /// débordement de l'Envers : créatures de la Nuit Rouge (reflets sur les routes), tous les Échos de la brume dehors, failles de la lune,
    /// marchands fermés sauf ceux qui restent ouverts et le colporteur de l'Envers, textes des signes. Aucun moteur neuf : des populations
    /// (<see cref="Population.RedNight"/>), des événements du monde (<see cref="WorldEventDefinition.RedNight"/>), la condition d'histoire
    /// <c>moon</c> (histoire en schéma 20). Valeurs et textes : propositions de Claude.
    /// </summary>
    public sealed class MoonBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }

        /// <summary>Zone du débordement (celle de la validation).</summary>
        public string ZoneId { get; }

        /// <summary>Populations de la zone qui ne viennent que les nuits de lune fendue (dans l'ordre des données).</summary>
        public IReadOnlyList<string> Creatures { get; }

        /// <summary>Les nuits de lune fendue, tous les Échos de la brume sortent, sans brume ni tirage du jour.</summary>
        public bool MistEchoes { get; }

        /// <summary>Failles de la lune (événements du monde marqués <see cref="WorldEventDefinition.RedNight"/>), ajoutées à la zone par <see cref="ApplyTo"/>.</summary>
        public IReadOnlyList<WorldEventDefinition> Rifts { get; }

        /// <summary>Marchands qui restent ouverts une nuit de lune fendue (l'auberge, refuge) ; tous les autres ferment.</summary>
        public IReadOnlyList<string> OpenMerchants { get; }

        /// <summary>Le colporteur de l'Envers : ouvert seulement les nuits de lune fendue ; null : aucun.</summary>
        public string? Peddler { get; }

        /// <summary>Textes des signes : la Nuit Rouge commence ; la veille (la lune se teinte) ; la Nuit Rouge finit (null : rien).</summary>
        public string RedSign { get; }
        public string OmenSign { get; }
        public string? EndSign { get; }

        /// <summary>
        /// Correctifs du 21 décembre 2026 (version 2) : les PNJ nommés qui rentrent la Nuit Rouge et leur porte, dans la zone du débordement (on
        /// leur parle là, à travers la porte) ; un PNJ absent de la liste (la garde, l'aubergiste, le colporteur, les solitaires sans toit)
        /// garde sa nuit ordinaire. Vide en version 1.
        /// </summary>
        public IReadOnlyList<MoonHome> Homes { get; }

        /// <summary>La porte où rentre le PNJ <paramref name="npc"/> la Nuit Rouge, ou null (il garde sa nuit ordinaire).</summary>
        public GroundVector? HomeOf(string npc) => Home(npc)?.Position;

        /// <summary>Clé de la phrase que dit le PNJ <paramref name="npc"/> derrière sa porte la Nuit Rouge, ou null (pas de porte, ou version 1 ou 2).</summary>
        public string? WordsOf(string npc) => Home(npc)?.Words;

        private MoonHome? Home(string npc)
        {
            for (int i = 0; i < Homes.Count; i++)
                if (Homes[i].Npc == npc) return Homes[i];
            return null;
        }

        internal MoonBook(int schemaVersion, string contentVersion, string zoneId, IEnumerable<string> creatures, bool mistEchoes,
            IEnumerable<WorldEventDefinition> rifts, IEnumerable<string> openMerchants, string? peddler, string redSign, string omenSign, string? endSign,
            IEnumerable<MoonHome> homes)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            ZoneId = zoneId;
            Creatures = Frozen.List(creatures, nameof(creatures));
            MistEchoes = mistEchoes;
            Rifts = Frozen.List(rifts, nameof(rifts));
            OpenMerchants = Frozen.List(openMerchants, nameof(openMerchants));
            Peddler = peddler;
            RedSign = redSign;
            OmenSign = omenSign;
            EndSign = endSign;
            Homes = Frozen.List(homes, nameof(homes));
        }

        /// <summary>
        /// La nuit de lune fendue, le marchand <paramref name="merchant"/> est fermé : tous sauf ceux qui restent ouverts et le colporteur.
        /// </summary>
        public bool ClosedOnRedNight(string merchant) => merchant != Peddler && !OpenMerchants.Contains(merchant);

        /// <summary>
        /// La zone <paramref name="zone"/> (celle de la validation), ses créatures de la Nuit Rouge marquées et les failles de la lune parmi ses
        /// événements du monde. Déjà appliqué (une faille de la lune déjà là) : la même zone.
        /// </summary>
        /// <exception cref="ArgumentException">Autre zone, ou une créature de la Nuit Rouge absente de ses populations.</exception>
        public ZoneDefinition ApplyTo(ZoneDefinition zone)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (zone.Id != ZoneId) throw new ArgumentException($"Catalogue de la lune validé pour la zone {ZoneId}, pas pour {zone.Id}.", nameof(zone));
            if (zone.Events.Any(e => e.RedNight)) return zone;
            foreach (string creature in Creatures)
                if (!zone.Populations.Any(p => p.Creature == creature))
                    throw new ArgumentException($"Créature de la Nuit Rouge « {creature} » absente des populations de la zone {zone.Id}.", nameof(zone));
            return zone.WithMoon(new HashSet<string>(Creatures, StringComparer.Ordinal), Rifts);
        }
    }

    public sealed class MoonLoadResult
    {
        public ValidationReport Report { get; }
        public MoonBook? Book { get; }
        public bool IsValid => Book != null;

        internal MoonLoadResult(ValidationReport report, MoonBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// V3.24.7 : validateur unique du catalogue de la lune fendue (<c>kind: "moon"</c>, version 3 ; la version 1, sans <c>homes</c>, et la version 2, sans <c>words</c>, sont encore lues), au chemin précis, contre la zone du
    /// débordement : <c>zone</c> (celle donnée) ; <c>creatures</c> (de 1 à <see cref="MaxCreatures"/> populations de la zone, sans double,
    /// aucune déjà rare, rare de la nuit ou Écho de la brume, chacune de la nuit : <c>hours</c> avec « night », et arrivant en route :
    /// <c>arrivalMs</c> sur sa créature du scénario) ; <c>mistEchoes</c>
    /// (facultatif, faux par défaut) ; <c>rifts</c> (de 1 à <see cref="ZoneValidator.MaxEvents"/> failles : des événements du monde de la
    /// zone, sans <c>kind</c>, <c>everyDays</c>, <c>chancePercent</c>, <c>firstDay</c>, <c>spreadMinutes</c> (la lune les règle : une
    /// occurrence chaque nuit du monde, gardée pour les nuits de lune fendue), avec tous leurs textes (<see cref="EventTexts"/>), sans <c>scar</c>, <c>lostFact</c> ni <c>aftermathMinutes</c>
    /// (une faille de la lune ratée ne punit pas), départ de 22 h à 23 h 59 et fin à 5 h au plus tard ; identifiants absents des événements
    /// de la zone ; le reste comme un événement de zone, secteur compris) ; <c>openMerchants</c> (facultatif, marchands connus, sans double) ;
    /// <c>peddler</c> (facultatif, marchand connu, pas parmi les ouverts) ; <c>signs</c> (<c>red</c> et <c>omen</c> obligatoires, <c>end</c>
    /// facultatif, textes connus) ; <c>homes</c> (version 2, facultatif, au plus <see cref="MaxHomes"/> : PNJ « npc.… » sans double et sa porte
    /// dans l'aire praticable, hors des obstacles ; PNJ de l'histoire vivant dehors si l'histoire est donnée ;
    /// version 3 : <c>words</c> obligatoire, la clé de sa phrase derrière la porte, texte connu, ni clé ni texte en double).
    /// </summary>
    public static class MoonValidator
    {
        public const string Kind = "moon";
        public const int CurrentSchemaVersion = 3;

        /// <summary>Première version avec <c>homes</c> (sans <c>words</c>), encore lue.</summary>
        public const int HomesSchemaVersion = 2;

        /// <summary>Plus ancienne version encore lue (sans <c>homes</c>).</summary>
        public const int FirstSchemaVersion = 1;

        /// <summary>Portes de PNJ au plus.</summary>
        public const int MaxHomes = 64;

        /// <summary>Créatures de la Nuit Rouge au plus (PERFS.md : bornes de créatures par secteur) ; marchands ouverts au plus.</summary>
        public const int MaxCreatures = 16, MaxOpenMerchants = 8;

        /// <summary>Une faille de la lune part entre 22 h (début de la nuit du monde) et 23 h 59, et finit à 5 h au plus tard (fin de la nuit).</summary>
        public const int EarliestStart = 22 * 60, LatestEnd = 24 * 60 + 5 * 60;

        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        private static readonly Regex NpcKey = new Regex(@"^npc(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <param name="zone">Zone du débordement (déjà validée).</param>
        /// <param name="items">Objets (récompenses des failles).</param>
        /// <param name="merchants">Marchands (null : non vérifiés).</param>
        /// <param name="texts">Textes du jeu (null : clés non vérifiées).</param>
        /// <param name="story">Histoire (null : les PNJ de <c>homes</c> ne sont pas vérifiés ; une porte d'un PNJ inconnu ne change rien au jeu).</param>
        public static MoonLoadResult Validate(MoonDocument document, ZoneDefinition zone, ItemCatalog items, MerchantBook? merchants, TextCatalog? texts,
            ValidationReport? report = null, StoryBook? story = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (items is null) throw new ArgumentNullException(nameof(items));
            ValidationReport r = report ?? new ValidationReport();
            int version = document.SchemaVersion is int read && read >= FirstSchemaVersion && read < CurrentSchemaVersion ? read : CurrentSchemaVersion;   // les versions 1 et 2 sont encore lues
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new MoonLoadResult(r, null);
            if (!(document.Data is MoonData d)) { Missing(r, "$.data", "données"); return new MoonLoadResult(r, null); }

            if (d.Zone is null) Missing(r, "$.data.zone", "zone du débordement");
            else if (d.Zone != zone.Id) r.Add("$.data.zone", ValidationCode.UnknownReference, $"zone « {d.Zone} » : catalogue lu contre la zone {zone.Id}.");

            // Créatures de la Nuit Rouge.
            var creatures = new List<string>();
            if (d.Creatures is null) Missing(r, "$.data.creatures", "créatures de la Nuit Rouge");
            else if (d.Creatures.Count < 1 || d.Creatures.Count > MaxCreatures) r.Add("$.data.creatures", ValidationCode.OutOfRange, $"de 1 à {MaxCreatures} créatures.");
            else
                for (int i = 0; i < d.Creatures.Count; i++)
                {
                    string p = $"$.data.creatures[{i}]";
                    string? c = d.Creatures[i];
                    if (c is null) { Missing(r, p, "population de la zone"); continue; }
                    if (!(zone.Populations.FirstOrDefault(x => x.Creature == c) is Population pop))
                    { r.Add(p, ValidationCode.UnknownReference, $"population « {c} » absente de la zone {zone.Id}."); continue; }
                    if (creatures.Contains(c)) { r.Add(p, ValidationCode.DuplicateId, $"population « {c} » déjà donnée plus haut."); continue; }
                    if (pop.Summoned) { r.Add(p, ValidationCode.InvalidValue, $"« {c} » vient déjà d'ailleurs (rare, rare de la nuit ou Écho de la brume)."); continue; }
                    if (pop.Template.ArrivalMs is null)
                    { r.Add(p, ValidationCode.InvalidValue, $"« {c} » n'est jamais là au départ : sa créature du scénario arrive en route (arrivalMs), comme une rare."); continue; }
                    if (!(pop.Hours is PopulationHours h) || !h.IsActive(0))
                    { r.Add(p, ValidationCode.InvalidValue, $"« {c} » doit être une créature de la nuit (« hours » avec « night ») : la Nuit Rouge ne vient que la nuit."); continue; }
                    creatures.Add(c);
                }

            // Failles de la lune : des événements du monde, la fenêtre et la chance réglées par la lune.
            var rifts = new List<WorldEventDefinition>();
            if (d.Rifts is null) Missing(r, "$.data.rifts", "failles de la lune");
            else if (d.Rifts.Count < 1 || d.Rifts.Count > ZoneValidator.MaxEvents) r.Add("$.data.rifts", ValidationCode.OutOfRange, $"de 1 à {ZoneValidator.MaxEvents} failles.");
            else
            {
                bool shaped = true;
                // Relecture indépendante de la PR #416 : la sorte et la fenêtre réglées par la lune sont posées sur une copie de chaque faille ;
                // le document lu reste tel quel (le valider deux fois donne la même chose).
                var shapedRifts = new List<WorldEventData?>(d.Rifts.Count);
                for (int i = 0; i < d.Rifts.Count; i++)
                {
                    string p = $"$.data.rifts[{i}]";
                    if (!(d.Rifts[i] is WorldEventData given)) { Missing(r, p, "faille de la lune"); shaped = false; shapedRifts.Add(null); continue; }
                    WorldEventData e = given.Copy();
                    shapedRifts.Add(e);
                    void Refuse(bool given, string field, string why)
                    {
                        if (!given) return;
                        r.Add(p + "." + field, ValidationCode.InvalidValue, why);
                        shaped = false;
                    }
                    const string byMoon = "réglé par la lune : une occurrence chaque nuit du monde, qui n'a lieu que les nuits de lune fendue.";
                    Refuse(e.Kind != null, "kind", "une faille de la lune est une faille (« rift ») : pas de « kind ».");
                    Refuse(e.EveryDays != null, "everyDays", byMoon);
                    Refuse(e.ChancePercent != null, "chancePercent", byMoon);
                    Refuse(e.FirstDay != null, "firstDay", byMoon);
                    Refuse(e.SpreadMinutes != null, "spreadMinutes", byMoon);
                    const string kind = "une faille de la lune ratée ne punit pas : ni cicatrice, ni fait d'échec, ni conséquences à montrer.";
                    Refuse(e.Scar != null, "scar", kind);
                    Refuse(e.LostFact != null, "lostFact", kind);
                    Refuse(e.AftermathMinutes != null, "aftermathMinutes", kind);
                    Refuse(e.Weather != null, "weather", "une faille de la lune ouvre par tous les temps.");
                    const string noFacts = "une faille de la lune n'a pas de condition de faits.";
                    Refuse(e.Facts != null, "facts", noFacts);
                    Refuse(e.NotFacts != null, "notFacts", noFacts);
                    Refuse(e.Stronger != null, "stronger", noFacts);
                    if (e.Id != null && zone.Events.Any(x => x.Id == e.Id))
                    { r.Add(p + ".id", ValidationCode.DuplicateId, $"événement « {e.Id} » déjà dans la zone {zone.Id}."); shaped = false; }
                    if (e.Start != null && ZoneValidator.ParseClock(e.Start) is int m)
                    {
                        if (m < EarliestStart) { r.Add(p + ".start", ValidationCode.OutOfRange, "départ de 22:00 à 23:59 (la nuit du monde)."); shaped = false; }
                        // Revue Codex de la PR #416 : la durée est comparée à ce qui reste de la nuit (LatestEnd - m, borné : m de 22:00 à 23:59),
                        // sans addition qui déborderait (durationMinutes jusqu'à int.MaxValue lu sans erreur) ; une durée négative ou nulle
                        // est refusée ensuite par la validation des événements, au même chemin.
                        else if (e.DurationMinutes is int dur && dur > LatestEnd - m)
                        { r.Add(p + ".durationMinutes", ValidationCode.OutOfRange, $"la faille finit à 5 h au plus tard (fin de la nuit du monde) : {LatestEnd - m} minutes au plus."); shaped = false; }
                    }
                    e.Kind = "rift";
                    e.EveryDays = 1;
                    e.ChancePercent = 100;
                    e.FirstDay = 0;
                    e.SpreadMinutes = 0;
                }
                if (shaped)
                {
                    var events = new List<WorldEventDefinition>();
                    int before = r.TotalCount;
                    ZoneValidator.CheckEvents(shapedRifts, zone.Setup.Space, zone.Places.ToList(), zone.Populations.ToList(), items, zone.Setup.Combat.TickMilliseconds, r,
                        events, zone.Setup.Progression.MaxLevel, true, zone.Id, true, root: "$.data.rifts");
                    if (zone.Region is RegionGrid region && zone.Setup.Space != null)
                        for (int i = 0; i < events.Count; i++)
                            ZoneValidator.CheckEventSector(events[i], i, region, zone.Setup.Space, r, $"$.data.rifts[{shapedRifts.FindIndex(x => x?.Id == events[i].Id)}]");
                    // Correctifs du 21 décembre 2026 : une faille de la lune a tous ses textes (son nom s'affichait en clé brute).
                    if (texts != null)
                        for (int i = 0; i < events.Count; i++)
                            foreach (string key in EventTexts.Missing(events[i].AsRedNight(), texts))
                                r.Add($"$.data.rifts[{shapedRifts.FindIndex(x => x?.Id == events[i].Id)}].id", ValidationCode.UnknownReference, $"texte « {key} » absent des textes.");
                    if (r.TotalCount == before && events.Count == shapedRifts.Count) rifts.AddRange(events.Select(e => e.AsRedNight()));
                    // Le registre des événements d'un personnage garde aussi les failles de la lune.
                    int settles = checked(zone.Events.Count(e => e.Settles) + events.Count);
                    if (settles > SavedEvent.MaxEntries)
                        r.Add("$.data.rifts", ValidationCode.LimitExceeded, $"{settles} événements à issue avec les failles de la lune, au plus {SavedEvent.MaxEntries} (registre d'un personnage).");
                }
            }

            // Marchands : ceux qui restent ouverts, le colporteur de l'Envers.
            var open = new List<string>();
            if (d.OpenMerchants != null)
            {
                if (d.OpenMerchants.Count < 1 || d.OpenMerchants.Count > MaxOpenMerchants)
                    r.Add("$.data.openMerchants", ValidationCode.OutOfRange, $"de 1 à {MaxOpenMerchants} marchands (absent : aucun).");
                else
                    for (int i = 0; i < d.OpenMerchants.Count; i++)
                    {
                        string p = $"$.data.openMerchants[{i}]";
                        if (!MerchantOk(r, merchants, d.OpenMerchants[i], p)) continue;
                        if (open.Contains(d.OpenMerchants[i]!)) { r.Add(p, ValidationCode.DuplicateId, $"marchand « {d.OpenMerchants[i]} » déjà donné plus haut."); continue; }
                        open.Add(d.OpenMerchants[i]!);
                    }
            }
            if (d.Peddler != null && MerchantOk(r, merchants, d.Peddler, "$.data.peddler") && open.Contains(d.Peddler))
                r.Add("$.data.peddler", ValidationCode.InvalidValue, $"le colporteur « {d.Peddler} » n'ouvre que les nuits de lune fendue : pas parmi les marchands qui restent ouverts.");

            // Correctifs du 21 décembre 2026 (version 2) : les PNJ nommés rentrent chez eux, chacun à sa porte.
            var homes = new List<MoonHome>();
            if (d.Homes != null)
            {
                CombatSpace? space = zone.Setup.Space;
                if (version < HomesSchemaVersion) r.Add("$.data.homes", ValidationCode.InvalidValue, $"portes des PNJ : version {HomesSchemaVersion} attendue.");
                else if (d.Homes.Count < 1 || d.Homes.Count > MaxHomes) r.Add("$.data.homes", ValidationCode.OutOfRange, $"de 1 à {MaxHomes} portes (absent : aucune).");
                else
                    for (int i = 0; i < d.Homes.Count; i++)
                    {
                        string p = $"$.data.homes[{i}]";
                        if (!(d.Homes[i] is MoonHomeData n)) { Missing(r, p, "porte d'un PNJ"); continue; }
                        bool ok = true;
                        if (n.Npc is null) { Missing(r, p + ".npc", "PNJ « npc.… »"); ok = false; }
                        else if (n.Npc.Length > 64 || !NpcKey.IsMatch(n.Npc)) { r.Add(p + ".npc", ValidationCode.InvalidValue, $"PNJ « {n.Npc} » mal formé : « npc.… »."); ok = false; }
                        else if (homes.Any(x => x.Npc == n.Npc)) { r.Add(p + ".npc", ValidationCode.DuplicateId, $"PNJ « {n.Npc} » a déjà sa porte."); ok = false; }
                        else if (story != null && !story.HasNpc(n.Npc)) { r.Add(p + ".npc", ValidationCode.UnknownReference, $"PNJ inconnu « {n.Npc} »."); ok = false; }
                        if (!ZoneValidator.CheckPoint(n.Position, p + ".position", "porte [x, z]", r)) ok = false;
                        else if (space != null)
                        {
                            GroundVector at = ZoneValidator.Point(n.Position!);
                            if (at.X < space.Min.X || at.X > space.Max.X || at.Z < space.Min.Z || at.Z > space.Max.Z)
                            { r.Add(p + ".position", ValidationCode.OutOfRange, "porte hors de l'aire praticable de la zone."); ok = false; }
                            else if (ZoneValidator.Clear(at, ZoneValidator.CharacterRadius, space, "d'un PNJ") is string why)
                            { r.Add(p + ".position", ValidationCode.InvalidValue, why); ok = false; }
                        }
                        // Décision de Damien du 22 décembre 2026 (version 3) : une phrase propre à chacun, derrière sa porte.
                        if (version < CurrentSchemaVersion)
                        {
                            if (n.Words != null) { r.Add(p + ".words", ValidationCode.InvalidValue, $"phrase derrière la porte : version {CurrentSchemaVersion} attendue."); ok = false; }
                        }
                        else if (!Text(r, texts, n.Words, p + ".words", "phrase derrière la porte")) ok = false;
                        else if (homes.FirstOrDefault(x => x.Words == n.Words || texts != null && texts.Get(x.Words!) == texts.Get(n.Words!)) is MoonHome same)
                        { r.Add(p + ".words", ValidationCode.DuplicateId, $"phrase « {n.Words} » déjà dite par « {same.Npc} » : chacun la sienne."); ok = false; }
                        if (ok) homes.Add(new MoonHome(n.Npc!, ZoneValidator.Point(n.Position!), n.Words));
                    }
            }

            // Signes.
            string? red = null, omen = null, end = null;
            if (d.Signs is null) Missing(r, "$.data.signs", "textes des signes");
            else
            {
                if (Text(r, texts, d.Signs.Red, "$.data.signs.red", "la Nuit Rouge commence")) red = d.Signs.Red;
                if (Text(r, texts, d.Signs.Omen, "$.data.signs.omen", "la veille")) omen = d.Signs.Omen;
                if (d.Signs.End != null && Text(r, texts, d.Signs.End, "$.data.signs.end", "la Nuit Rouge finit")) end = d.Signs.End;
            }

            if (!r.IsValid || red is null || omen is null) return new MoonLoadResult(r, null);
            return new MoonLoadResult(r, new MoonBook(version, document.ContentVersion!, zone.Id, creatures, d.MistEchoes ?? false, rifts, open,
                d.Peddler, red, omen, end, homes));
        }

        private static bool MerchantOk(ValidationReport r, MerchantBook? merchants, string? merchant, string path)
        {
            if (merchant is null) { Missing(r, path, "marchand"); return false; }
            if (merchant.Length > 64 || !merchant.StartsWith("merchant.", StringComparison.Ordinal))
            { r.Add(path, ValidationCode.InvalidValue, $"marchand « {merchant} » mal formé : « merchant.… »."); return false; }
            if (merchants != null && merchants.Merchants.All(m => m.Id != merchant))
            { r.Add(path, ValidationCode.UnknownReference, $"marchand « {merchant} » inconnu."); return false; }
            return true;
        }

        private static bool Text(ValidationReport r, TextCatalog? texts, string? key, string path, string what)
        {
            if (key is null) { Missing(r, path, what); return false; }
            if (key.Length > 200 || !TextKey.IsMatch(key)) { r.Add(path, ValidationCode.InvalidValue, $"clé de texte « {key} » mal formée : « text.… »."); return false; }
            if (texts != null && !texts.Has(key)) { r.Add(path, ValidationCode.UnknownReference, $"texte « {key} » absent des textes."); return false; }
            return true;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
