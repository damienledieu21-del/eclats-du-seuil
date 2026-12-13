using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Guild;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;

namespace EdS.Data.Rares
{
    // V3.22 (créatures rares nommées, chantier 24 du plan jusqu'à l'alpha) : documents tels que lus (kind: "rares",
    // data/v0/world/rares.json), avant le validateur unique (RaresValidator). La forme seulement, par le lecteur JSON strict.

    public sealed class RaresDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public RaresData? Data { get; set; }
    }

    public sealed class RaresData
    {
        public List<RareData?>? Rares { get; set; }
    }

    public sealed class RareData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public string? Creature { get; set; }
        public string? Name { get; set; }
        public string? Epithet { get; set; }
        public string? Lore { get; set; }
        public string? Clue { get; set; }
        public RareWhenData? When { get; set; }
        public int? ChancePercent { get; set; }
        public string? Fact { get; set; }
        public string? Contract { get; set; }
    }

    /// <summary>Conditions de venue (toutes facultatives) : moments, temps, saisons, faits connus, niveau du personnage.</summary>
    public sealed class RareWhenData
    {
        public List<string?>? Phases { get; set; }
        public List<string?>? Weather { get; set; }
        public List<string?>? Seasons { get; set; }
        public List<string?>? Facts { get; set; }
        public int? Level { get; set; }
    }

    // --- Catalogue validé ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// V3.22 : conditions de venue d'une créature rare nommée (toutes facultatives ; sans elles, toujours possible). Moments de la journée
    /// (<c>night</c>, <c>dawn</c>, <c>day</c>, <c>dusk</c>), temps du monde (ceux des populations, « rain » : toute pluie ; jamais sous terre ni à
    /// l'intérieur), saisons (<c>spring</c>, <c>summer</c>, <c>autumn</c>, <c>winter</c>), faits que le personnage doit connaître (« la
    /// condition » : un chapitre fini, un chef vaincu), niveau du personnage au moins.
    /// </summary>
    public sealed class RareConditions
    {
        public IReadOnlyList<string> Phases { get; }
        public IReadOnlyList<string> Weather { get; }
        public IReadOnlyList<string> Seasons { get; }
        public IReadOnlyList<string> Facts { get; }

        /// <summary>Niveau du personnage au moins (0 : aucun).</summary>
        public int Level { get; }

        internal RareConditions(IEnumerable<string> phases, IEnumerable<string> weather, IEnumerable<string> seasons, IEnumerable<string> facts, int level)
        {
            Phases = Frozen.List(phases, nameof(phases));
            Weather = Frozen.List(weather, nameof(weather));
            Seasons = Frozen.List(seasons, nameof(seasons));
            Facts = Frozen.List(facts, nameof(facts));
            Level = level;
        }
    }

    /// <summary>
    /// V3.22 : une créature rare nommée, variante nommée d'une créature existante (sa population, avec <c>rare</c> dans sa zone en schéma 19 :
    /// règles et butin propres). Elle vient rarement et de façon déterministe : à son lieu (sa place de départ), dans ses conditions, l'occasion
    /// (le jour du monde, de 5 h à 5 h) où le tirage de sa chance la fait venir ; un avis de chasse de la guilde en cours (contrat qui la vise)
    /// la fait venir à coup sûr dans ses conditions. Sa première victoire apprend son fait (trophée, hauts faits, dialogues).
    /// </summary>
    public sealed class NamedRare
    {
        public string Id { get; }
        public string Zone { get; }

        /// <summary>Population de sa zone (identifiant de la créature du scénario).</summary>
        public string Creature { get; }

        public string Name { get; }

        /// <summary>Surnom affiché sous le nom (« le loup d'argent de la forêt profonde »).</summary>
        public string Epithet { get; }

        public string Lore { get; }

        /// <summary>Ce que dit la guilde : où et quand la trouver.</summary>
        public string Clue { get; }

        public RareConditions When { get; }

        /// <summary>Chance de venir une occasion donnée (sans avis de chasse), en pour cent.</summary>
        public int ChancePercent { get; }

        /// <summary>Fait appris à sa première victoire (« fact.rare.… »).</summary>
        public string Fact { get; }

        /// <summary>Avis de chasse de la guilde qui la vise, ou null.</summary>
        public string? Contract { get; }

        internal NamedRare(string id, string zone, string creature, string name, string epithet, string lore, string clue, RareConditions when, int chancePercent,
            string fact, string? contract)
        {
            Id = id;
            Zone = zone;
            Creature = creature;
            Name = name;
            Epithet = epithet;
            Lore = lore;
            Clue = clue;
            When = when;
            ChancePercent = chancePercent;
            Fact = fact;
            Contract = contract;
        }
    }

    /// <summary>V3.22 : le catalogue des créatures rares nommées, validé (immuable).</summary>
    public sealed class RaresBook
    {
        private readonly Dictionary<(string Zone, string Creature), NamedRare> _byCreature;

        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public IReadOnlyList<NamedRare> Rares { get; }

        internal RaresBook(int schemaVersion, string contentVersion, IEnumerable<NamedRare> rares)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Rares = Frozen.List(rares, nameof(rares));
            _byCreature = Rares.ToDictionary(r => (r.Zone, r.Creature));
        }

        /// <summary>La rare nommée de la population <paramref name="creature"/> de la zone <paramref name="zone"/>, ou null.</summary>
        public NamedRare? Of(string zone, string creature) =>
            zone != null && creature != null && _byCreature.TryGetValue((zone, creature), out NamedRare r) ? r : null;

        public NamedRare? ById(string id) => Rares.FirstOrDefault(r => r.Id == id);

        /// <summary>La rare visée par l'avis de chasse <paramref name="contract"/>, ou null.</summary>
        public NamedRare? ByContract(string contract) => contract is null ? null : Rares.FirstOrDefault(r => r.Contract == contract);

        /// <summary>La rare dont la première victoire apprend le fait <paramref name="fact"/>, ou null.</summary>
        public NamedRare? ByFact(string fact) => fact is null ? null : Rares.FirstOrDefault(r => r.Fact == fact);
    }

    public sealed class RaresLoadResult
    {
        public ValidationReport Report { get; }
        public RaresBook? Book { get; }
        public bool IsValid => Book != null;

        internal RaresLoadResult(ValidationReport report, RaresBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// V3.22 : validateur unique du catalogue des créatures rares nommées (<c>kind: "rares"</c>, version 1). Vérifie, au chemin précis :
    /// identifiants, zone reliée, population de cette zone marquée <c>rare</c> (schéma 19), une entrée par rare nommée de chaque zone reliée
    /// (sans elle, elle ne viendrait jamais), textes, conditions (moments, temps hors des lieux abrités, saisons, faits, niveau), chance, fait de
    /// la victoire (unique), et, la guilde donnée : l'avis de chasse (contrat <c>rare</c> qui vise cette créature, un par rare au plus, chaque
    /// avis de chasse visant une rare du catalogue) et les points de sa première victoire (<c>points.rare</c>).
    /// </summary>
    public static class RaresValidator
    {
        public const string Kind = "rares";
        public const int CurrentSchemaVersion = 1;
        public const int MaxRares = 64, MaxFacts = 8;

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static IReadOnlyList<string> Phases { get; } = PopulationHours.PhaseNames;
        public static IReadOnlyList<string> WeatherKinds { get; } = PopulationWeather.KindNames;
        public static IReadOnlyList<string> SeasonIds { get; } = Array.AsReadOnly(new[] { "spring", "summer", "autumn", "winter" });

        /// <param name="zones">Zones reliées (celle de l'histoire, intérieurs, dessous, Envers).</param>
        /// <param name="texts">Textes du jeu (null : clés non vérifiées).</param>
        /// <param name="guild">Guilde (null : avis de chasse et points non vérifiés).</param>
        /// <param name="skipUnlinked">
        /// Lecture de la partie (et données d'essai réduites) : les rares d'une zone non reliée, ou dont la population manque à sa zone, sont
        /// laissées de côté ; la guilde est alors lue avec <c>skipUnlinkedRares</c>. Les données livrées sont vérifiées sans cette option.
        /// </param>
        public static RaresLoadResult Validate(RaresDocument document, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, GuildBook? guild,
            ValidationReport? report = null, bool skipUnlinked = false, int maxLevel = 100)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            ValidationReport r = report ?? new ValidationReport();
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, CurrentSchemaVersion, r))
                return new RaresLoadResult(r, null);
            if (!(document.Data is RaresData d)) { Missing(r, "$.data", "données"); return new RaresLoadResult(r, null); }
            const string path = "$.data.rares";
            var rares = new List<NamedRare>();
            if (d.Rares is null) { Missing(r, path, "créatures rares nommées"); return new RaresLoadResult(r, null); }
            if (d.Rares.Count < 1 || d.Rares.Count > MaxRares) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxRares} rares."); return new RaresLoadResult(r, null); }
            var known = new HashSet<string>(zones.Select(z => z.Id), StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var facts = new HashSet<string>(StringComparer.Ordinal);
            var creatures = new HashSet<(string, string)>();
            var contracts = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < d.Rares.Count; i++)
            {
                string p = $"{path}[{i}]";
                RareData? x = d.Rares[i];
                if (x is null) { Missing(r, p, "rare"); continue; }
                if (skipUnlinked && x.Zone != null && !known.Contains(x.Zone)) continue;   // données d'essai réduites
                if (skipUnlinked && x.Zone != null && x.Creature != null && zones.First(z => z.Id == x.Zone).PopulationOf(x.Creature) is null) continue;   // sa population retirée
                bool ok = true;
                if (x.Id is null) { Missing(r, p + ".id", "identifiant"); ok = false; }
                else if (x.Id.Length > 64 || !LocalId.IsMatch(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » invalide : minuscules, chiffres et « _ », 64 caractères au plus."); ok = false; }
                else if (!ids.Add(x.Id)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"rare « {x.Id} » déjà donnée plus haut."); ok = false; }
                ZoneDefinition? zone = null;
                if (x.Zone is null) { Missing(r, p + ".zone", "zone"); ok = false; }
                else if ((zone = zones.FirstOrDefault(z => z.Id == x.Zone)) is null)
                { r.Add(p + ".zone", ValidationCode.UnknownReference, $"zone « {x.Zone} » inconnue (zones reliées : {string.Join(", ", zones.Select(z => z.Id))})."); ok = false; }
                Population? population = null;
                if (x.Creature is null) { Missing(r, p + ".creature", "population de la zone"); ok = false; }
                else if (zone != null)
                {
                    population = zone.Populations.FirstOrDefault(pop => pop.Creature == x.Creature);
                    if (population is null) { r.Add(p + ".creature", ValidationCode.UnknownReference, $"population « {x.Creature} » absente de {zone.Id}."); ok = false; }
                    else if (population.Rare is null) { r.Add(p + ".creature", ValidationCode.InvalidValue, $"« {x.Creature} » n'est pas une créature rare nommée de {zone.Id} (« rare » sur sa population, zones en schéma 19)."); ok = false; }
                    else if (!creatures.Add((zone.Id, x.Creature))) { r.Add(p + ".creature", ValidationCode.DuplicateId, $"« {x.Creature} » de {zone.Id} déjà au catalogue plus haut."); ok = false; }
                }
                ok &= Text(r, texts, x.Name, p + ".name", "nom");
                ok &= Text(r, texts, x.Epithet, p + ".epithet", "surnom");
                ok &= Text(r, texts, x.Lore, p + ".lore", "histoire");
                ok &= Text(r, texts, x.Clue, p + ".clue", "indice de la guilde");
                RareConditions? when = Conditions(r, x.When, p + ".when", zone, maxLevel);
                ok &= when != null;
                if (x.ChancePercent is null) { Missing(r, p + ".chancePercent", "chance par occasion, en pour cent"); ok = false; }
                else if (x.ChancePercent < 1 || x.ChancePercent > 100) { r.Add(p + ".chancePercent", ValidationCode.OutOfRange, "chance hors de [1, 100] %."); ok = false; }
                if (x.Fact is null) { Missing(r, p + ".fact", "fait de la première victoire « fact.… »"); ok = false; }
                else if (!StoryValidator.IsFactId(x.Fact)) { r.Add(p + ".fact", ValidationCode.InvalidValue, $"fait « {x.Fact} » mal formé : « fact.… »."); ok = false; }
                else if (!facts.Add(x.Fact)) { r.Add(p + ".fact", ValidationCode.DuplicateId, $"fait « {x.Fact} » déjà donné plus haut."); ok = false; }
                if (x.Contract != null)
                {
                    if (!GuildValidator.IsContractId(x.Contract)) { r.Add(p + ".contract", ValidationCode.InvalidValue, $"contrat « {x.Contract} » mal formé : « contract.… »."); ok = false; }
                    else if (!contracts.Add(x.Contract)) { r.Add(p + ".contract", ValidationCode.DuplicateId, $"avis de chasse « {x.Contract} » déjà donné plus haut."); ok = false; }
                    else if (guild != null)
                    {
                        if (!guild.TryGetContract(x.Contract, out GuildContract c)) { r.Add(p + ".contract", ValidationCode.UnknownReference, $"contrat « {x.Contract} » absent de la guilde."); ok = false; }
                        else if (!c.Rare) { r.Add(p + ".contract", ValidationCode.InvalidValue, $"« {x.Contract} » n'est pas un avis de chasse (« rare » sur le contrat, guilde en schéma 3)."); ok = false; }
                        else if (c.Objective.Id != x.Creature) { r.Add(p + ".contract", ValidationCode.InvalidValue, $"l'avis de chasse « {x.Contract} » vise « {c.Objective.Id} », pas « {x.Creature} »."); ok = false; }
                    }
                }
                if (guild != null && x.Creature != null && !guild.RarePoints.ContainsKey(x.Creature))
                { r.Add(p + ".creature", ValidationCode.InvalidValue, $"« {x.Creature} » absente des points de la guilde (points.rare) : sa première victoire ne serait pas gardée."); ok = false; }
                if (ok)
                    rares.Add(new NamedRare(x.Id!, x.Zone!, x.Creature!, x.Name!, x.Epithet!, x.Lore!, x.Clue!, when!, x.ChancePercent!.Value, x.Fact!, x.Contract));
            }
            // Chaque rare nommée des zones reliées a son entrée (sans elle, seule une quête la ferait venir).
            foreach (ZoneDefinition z in zones)
                for (int i = 0; i < z.Populations.Count; i++)
                    if (z.Populations[i].Rare != null && !creatures.Contains((z.Id, z.Populations[i].Creature)) && !d.Rares.Any(x => x?.Zone == z.Id && x.Creature == z.Populations[i].Creature))
                        r.Add(path, ValidationCode.InvalidValue, $"{z.Id}:$.data.populations[{i}] : la rare nommée « {z.Populations[i].Creature} » n'a pas d'entrée au catalogue.");
            // Chaque avis de chasse de la guilde vise une rare du catalogue (sinon il ne serait jamais au tableau).
            if (guild != null && !skipUnlinked)
                foreach (GuildContract c in guild.Contracts.Where(c => c.Rare))
                    if (!contracts.Contains(c.Id)) r.Add(path, ValidationCode.InvalidValue, $"l'avis de chasse « {c.Id} » de la guilde ne vise aucune rare du catalogue.");
            if (!r.IsValid) return new RaresLoadResult(r, null);
            return new RaresLoadResult(r, new RaresBook(CurrentSchemaVersion, document.ContentVersion!, rares));
        }

        private static RareConditions? Conditions(ValidationReport r, RareWhenData? x, string path, ZoneDefinition? zone, int maxLevel)
        {
            if (x is null) return new RareConditions(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), 0);
            bool ok = true;
            List<string> Set(List<string?>? list, string field, IReadOnlyList<string> allowed, string what, int max)
            {
                var set = new List<string>();
                if (list is null) return set;
                string p = path + "." + field;
                if (list.Count < 1 || list.Count > max) { r.Add(p, ValidationCode.OutOfRange, $"de 1 à {max} {what} (absent : sans condition)."); ok = false; return set; }
                for (int i = 0; i < list.Count; i++)
                {
                    string? v = list[i];
                    if (v is null) { Missing(r, $"{p}[{i}]", what); ok = false; }
                    else if (!allowed.Contains(v)) { r.Add($"{p}[{i}]", ValidationCode.InvalidValue, $"« {v} » inconnu : {string.Join(", ", allowed)}."); ok = false; }
                    else if (set.Contains(v)) { r.Add($"{p}[{i}]", ValidationCode.DuplicateId, $"« {v} » déjà donné."); ok = false; }
                    else set.Add(v);
                }
                return set;
            }
            List<string> phases = Set(x.Phases, "phases", Phases, "moments", Phases.Count - 1);
            List<string> weather = Set(x.Weather, "weather", WeatherKinds, "temps", 5);
            if (weather.Count > 0 && zone != null && zone.Sheltered)
            { r.Add(path + ".weather", ValidationCode.InvalidValue, $"{zone.Id} est abritée (intérieur ou dessous) : le temps n'y compte pas."); ok = false; }
            List<string> seasons = Set(x.Seasons, "seasons", SeasonIds, "saisons", SeasonIds.Count - 1);
            var facts = new List<string>();
            if (x.Facts != null)
            {
                if (x.Facts.Count < 1 || x.Facts.Count > MaxFacts) { r.Add(path + ".facts", ValidationCode.OutOfRange, $"de 1 à {MaxFacts} faits (absent : aucun)."); ok = false; }
                else
                    for (int i = 0; i < x.Facts.Count; i++)
                    {
                        string? f = x.Facts[i];
                        if (f is null || !StoryValidator.IsFactId(f)) { r.Add($"{path}.facts[{i}]", ValidationCode.InvalidValue, $"fait « {f} » mal formé : « fact.… »."); ok = false; }
                        else if (facts.Contains(f)) { r.Add($"{path}.facts[{i}]", ValidationCode.DuplicateId, $"fait « {f} » déjà donné."); ok = false; }
                        else facts.Add(f);
                    }
            }
            int level = 0;
            if (x.Level is int l)
            {
                if (l < 1 || l > maxLevel) { r.Add(path + ".level", ValidationCode.OutOfRange, $"niveau hors de [1, {maxLevel}]."); ok = false; }
                else level = l;
            }
            return ok ? new RareConditions(phases, weather, seasons, facts, level) : null;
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
