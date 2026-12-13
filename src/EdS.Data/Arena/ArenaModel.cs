using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Items;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Arena
{
    // V3.22 (arène du camp, chantier 26 du plan jusqu'à l'alpha) : documents tels que lus (kind: "arena", data/v0/world/arena.json), avant
    // le validateur unique (ArenaValidator). La forme seulement, par le lecteur JSON strict.

    public sealed class ArenaDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public ArenaData? Data { get; set; }
    }

    public sealed class ArenaData
    {
        public string? Zone { get; set; }
        public string? Master { get; set; }
        public string? Name { get; set; }
        public List<string?>? Unlock { get; set; }
        public string? Scenario { get; set; }
        public List<PointData?>? Spots { get; set; }
        public long? PauseMs { get; set; }
        public List<ChallengeData?>? Challenges { get; set; }
    }

    public sealed class ChallengeData
    {
        public string? Id { get; set; }
        public string? Kind { get; set; }
        public string? Name { get; set; }
        public string? Text { get; set; }
        public int? Level { get; set; }
        public long? Fee { get; set; }
        public long? LimitMs { get; set; }
        public string? Requires { get; set; }
        public List<List<string?>?>? Waves { get; set; }
        public ArenaRewardData? First { get; set; }
        public ArenaRewardData? Again { get; set; }
    }

    public sealed class ArenaRewardData
    {
        public long? Money { get; set; }
        public long? Xp { get; set; }
        public List<ArenaItemData?>? Items { get; set; }
    }

    public sealed class ArenaItemData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }
    }

    // --- Catalogue validé ---------------------------------------------------------------------------------------------------------

    /// <summary>V3.22 : genre d'une épreuve de l'arène.</summary>
    public enum ChallengeKind
    {
        /// <summary>Des vagues de créatures, l'une après l'autre (« waves »).</summary>
        Waves = 0,

        /// <summary>Un duel contre un champion nommé (« duel ») : une seule vague d'un seul combattant.</summary>
        Duel = 1,
    }

    /// <summary>V3.22 : récompense d'une épreuve, donnée en entier ou pas du tout.</summary>
    public sealed class ArenaReward
    {
        public static readonly ArenaReward None = new ArenaReward(0, 0, Array.Empty<(string, int)>());

        /// <summary>Or, en cuivre.</summary>
        public long Money { get; }

        public long Xp { get; }
        public IReadOnlyList<(string Item, int Count)> Items { get; }
        public bool IsEmpty => Money == 0 && Xp == 0 && Items.Count == 0;

        internal ArenaReward(long money, long xp, IEnumerable<(string, int)> items)
        {
            Money = money;
            Xp = xp;
            Items = Frozen.List(items, nameof(items));
        }
    }

    /// <summary>
    /// V3.22 : une épreuve de l'arène (un palier) : ses vagues (modèles du scénario des combattants de l'arène, montés au niveau de l'épreuve,
    /// ou à celui du personnage moins le réglage de facilité s'il est plus fort : zones en mélange), le droit d'entrée, le temps imparti, l'épreuve
    /// à réussir avant elle, la récompense de la première victoire (avec le fait <see cref="Fact"/>) et celle des suivantes (une fois par jour du
    /// monde).
    /// </summary>
    public sealed class ArenaChallenge
    {
        public string Id { get; }
        public ChallengeKind Kind { get; }
        public string Name { get; }
        public string Text { get; }
        public int Level { get; }

        /// <summary>Droit d'entrée, en cuivre (payé au départ, jamais rendu).</summary>
        public long Fee { get; }

        public long LimitMs { get; }

        /// <summary>Épreuve à avoir réussie avant, ou null.</summary>
        public string? Requires { get; }

        /// <summary>Vagues : identifiants des modèles du scénario des combattants.</summary>
        public IReadOnlyList<IReadOnlyList<string>> Waves { get; }

        public ArenaReward First { get; }
        public ArenaReward Again { get; }

        /// <summary>Fait appris à la première victoire (« fact.arene.&lt;id&gt;.vaincu »).</summary>
        public string Fact => ArenaBook.FactOf(Id);

        /// <summary>Combattants de toutes les vagues.</summary>
        public int Fighters => Waves.Sum(w => w.Count);

        internal ArenaChallenge(string id, ChallengeKind kind, string name, string text, int level, long fee, long limitMs, string? requires,
            IEnumerable<IReadOnlyList<string>> waves, ArenaReward first, ArenaReward again)
        {
            Id = id;
            Kind = kind;
            Name = name;
            Text = text;
            Level = level;
            Fee = fee;
            LimitMs = limitMs;
            Requires = requires;
            Waves = Frozen.List(waves, nameof(waves));
            First = first;
            Again = again;
        }
    }

    /// <summary>V3.22 : l'arène du camp validée (immuable).</summary>
    public sealed class ArenaBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public string Zone { get; }

        /// <summary>PNJ qui tient l'arène (on lui parle pour choisir une épreuve).</summary>
        public string Master { get; }

        public string Name { get; }

        /// <summary>Faits à connaître pour que l'arène ouvre ses épreuves (vide : toujours).</summary>
        public IReadOnlyList<string> Unlock { get; }

        /// <summary>Places d'arrivée des combattants.</summary>
        public IReadOnlyList<GroundVector> Spots { get; }

        /// <summary>Pause avant la première vague et entre deux vagues, en ms.</summary>
        public long PauseMs { get; }

        public IReadOnlyList<ArenaChallenge> Challenges { get; }

        /// <summary>Modèles des combattants (scénario de l'arène), par identifiant.</summary>
        public IReadOnlyDictionary<string, AssailantSetup> Templates { get; }

        internal ArenaBook(int schemaVersion, string contentVersion, string zone, string master, string name, IEnumerable<string> unlock,
            IEnumerable<GroundVector> spots, long pauseMs, IEnumerable<ArenaChallenge> challenges, IEnumerable<AssailantSetup> templates)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Zone = zone;
            Master = master;
            Name = name;
            Unlock = Frozen.List(unlock, nameof(unlock));
            Spots = Frozen.List(spots, nameof(spots));
            PauseMs = pauseMs;
            Challenges = Frozen.List(challenges, nameof(challenges));
            Templates = Frozen.Dictionary(templates.Select(t => new KeyValuePair<string, AssailantSetup>(t.Id, t)), nameof(templates));
        }

        public ArenaChallenge? Challenge(string id) => id is null ? null : Challenges.FirstOrDefault(c => c.Id == id);

        /// <summary>Fait de la première victoire d'une épreuve.</summary>
        public static string FactOf(string challenge) => "fact.arene." + (challenge ?? throw new ArgumentNullException(nameof(challenge))) + ".vaincu";
    }

    public sealed class ArenaLoadResult
    {
        public ValidationReport Report { get; }
        public ArenaBook? Book { get; }
        public bool IsValid => Book != null;

        internal ArenaLoadResult(ValidationReport report, ArenaBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// V3.22 : validateur unique de l'arène du camp (<c>kind: "arena"</c>, version 1). Vérifie, au chemin précis : zone reliée, abritée et
    /// réglée par niveau (zones en mélange) ; PNJ de l'arène dans cette zone ; faits d'ouverture ; places d'arrivée dans l'aire, dégagées ;
    /// pause ; épreuves (identifiant unique, genre, textes, niveau, droit d'entrée, temps imparti, épreuve requise donnée plus haut, vagues de
    /// modèles du scénario des combattants, mortels, pas plus de combattants par vague que de places, un duel : une vague d'un seul, au moins
    /// une épreuve sans prérequis) ; récompenses (or, expérience, objets connus).
    /// </summary>
    public static class ArenaValidator
    {
        public const string Kind = "arena";
        public const int CurrentSchemaVersion = 1;
        public const int MaxChallenges = 32, MaxWaves = 10, MaxSpots = 8, MaxUnlock = 8, MaxItems = 4, MaxCount = 99;
        public const long MaxPauseMs = 60_000, MinLimitMs = 10_000, MaxLimitMs = 1_800_000;

        /// <summary>Dégagement d'une place d'arrivée aux obstacles.</summary>
        public static readonly Fixed SpotClearance = Fixed.One;

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static IReadOnlyDictionary<string, ChallengeKind> Kinds { get; } = new Dictionary<string, ChallengeKind>(StringComparer.Ordinal)
        {
            ["waves"] = ChallengeKind.Waves,
            ["duel"] = ChallengeKind.Duel,
        };

        /// <param name="zones">Zones reliées.</param>
        /// <param name="fighters">Scénario des combattants de l'arène (null : illisible, déjà signalé au chemin <c>$.data.scenario</c>).</param>
        /// <param name="story">Histoire (null : PNJ non vérifié).</param>
        /// <param name="texts">Textes (null : clés non vérifiées).</param>
        public static ArenaLoadResult Validate(ArenaDocument document, IReadOnlyList<ZoneDefinition> zones, CombatSetup? fighters, ItemCatalog items,
            StoryBook? story, TextCatalog? texts, ValidationReport? report = null, int maxLevel = 100)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (items is null) throw new ArgumentNullException(nameof(items));
            ValidationReport r = report ?? new ValidationReport();
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, CurrentSchemaVersion, r))
                return new ArenaLoadResult(r, null);
            if (!(document.Data is ArenaData d)) { Missing(r, "$.data", "données"); return new ArenaLoadResult(r, null); }
            bool ok = true;
            ZoneDefinition? zone = null;
            if (d.Zone is null) { Missing(r, "$.data.zone", "zone de l'arène"); ok = false; }
            else if ((zone = zones.FirstOrDefault(z => z.Id == d.Zone)) is null) { r.Add("$.data.zone", ValidationCode.UnknownReference, $"zone « {d.Zone} » inconnue (zones reliées : {string.Join(", ", zones.Select(z => z.Id))})."); ok = false; }
            else if (!zone.Indoor) { r.Add("$.data.zone", ValidationCode.InvalidValue, $"{zone.Id} n'est pas un intérieur : l'arène est un lieu clos, à l'abri des créatures du dehors."); ok = false; }
            else if (zone.Scaling is null) { r.Add("$.data.zone", ValidationCode.InvalidValue, $"{zone.Id} n'a pas de réglage par niveau (scaling) : les combattants ne monteraient pas au niveau de l'épreuve."); ok = false; }
            if (d.Master is null) { Missing(r, "$.data.master", "PNJ de l'arène"); ok = false; }
            else if (story != null && !story.HasNpc(d.Master)) { r.Add("$.data.master", ValidationCode.UnknownReference, $"PNJ inconnu « {d.Master} »."); ok = false; }
            else if (story != null && zone != null && story.Npc(d.Master).Zone != zone.Id) { r.Add("$.data.master", ValidationCode.InvalidValue, $"« {d.Master} » ne se tient pas dans {zone.Id}."); ok = false; }
            ok &= Text(r, texts, d.Name, "$.data.name", "nom de l'arène");
            var unlock = new List<string>();
            if (d.Unlock != null)
            {
                if (d.Unlock.Count > MaxUnlock) { r.Add("$.data.unlock", ValidationCode.LimitExceeded, $"au plus {MaxUnlock} faits."); ok = false; }
                else
                    for (int i = 0; i < d.Unlock.Count; i++)
                    {
                        string? f = d.Unlock[i];
                        if (f is null || !StoryValidator.IsFactId(f)) { r.Add($"$.data.unlock[{i}]", ValidationCode.InvalidValue, $"fait « {f} » mal formé : « fact.… »."); ok = false; }
                        else if (unlock.Contains(f)) { r.Add($"$.data.unlock[{i}]", ValidationCode.DuplicateId, $"fait « {f} » déjà donné."); ok = false; }
                        else unlock.Add(f);
                    }
            }
            int tick = fighters?.Combat.TickMilliseconds ?? zone?.Setup.Combat.TickMilliseconds ?? 50;
            if (d.Scenario is null) { Missing(r, "$.data.scenario", "scénario des combattants de l'arène"); ok = false; }
            else if (!ZoneValidator.IsScenarioPath(d.Scenario)) { r.Add("$.data.scenario", ValidationCode.InvalidValue, $"chemin de scénario « {d.Scenario} » invalide."); ok = false; }
            else if (fighters is null) { if (!r.HasErrorAtOrAbove("$.data.scenario")) r.Add("$.data.scenario", ValidationCode.InvalidValue, "scénario des combattants absent."); ok = false; }
            var templates = new Dictionary<string, AssailantSetup>(StringComparer.Ordinal);
            if (fighters != null)
                foreach (CombatantSetup c in fighters.Combatants)
                    if (c is AssailantSetup a && a.Health != null) templates[a.Id] = a;
            var spots = new List<GroundVector>();
            if (d.Spots is null) { Missing(r, "$.data.spots", "places d'arrivée des combattants"); ok = false; }
            else if (d.Spots.Count < 1 || d.Spots.Count > MaxSpots) { r.Add("$.data.spots", ValidationCode.OutOfRange, $"de 1 à {MaxSpots} places."); ok = false; }
            else
                for (int i = 0; i < d.Spots.Count; i++)
                {
                    string p = $"$.data.spots[{i}]";
                    if (d.Spots[i]?.X is null || d.Spots[i]!.Z is null) { Missing(r, p, "place [x, z]"); ok = false; continue; }
                    var at = new GroundVector(d.Spots[i]!.X!.Value, d.Spots[i]!.Z!.Value);
                    if (zone?.Setup.Space is CombatSpace space && ZoneValidator.Clear(at, SpotClearance, space, "la place d'arrivée") is string why) { r.Add(p, ValidationCode.InvalidValue, why); ok = false; continue; }
                    spots.Add(at);
                }
            if (d.PauseMs is null) { Missing(r, "$.data.pauseMs", "pause entre deux vagues, en ms"); ok = false; }
            else if (d.PauseMs < 0 || d.PauseMs > MaxPauseMs) { r.Add("$.data.pauseMs", ValidationCode.OutOfRange, $"pause hors de [0, {MaxPauseMs}] ms."); ok = false; }
            else if (d.PauseMs % tick != 0) { r.Add("$.data.pauseMs", ValidationCode.InvalidValue, $"{d.PauseMs} ms n'est pas un multiple de la durée du tick ({tick} ms)."); ok = false; }
            var challenges = new List<ArenaChallenge>();
            const string path = "$.data.challenges";
            if (d.Challenges is null) { Missing(r, path, "épreuves"); ok = false; }
            else if (d.Challenges.Count < 1 || d.Challenges.Count > MaxChallenges) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxChallenges} épreuves."); ok = false; }
            else
            {
                for (int i = 0; i < d.Challenges.Count; i++)
                    if (Challenge(r, d.Challenges[i], $"{path}[{i}]", challenges, d.Challenges.Take(i), templates, fighters != null, spots.Count, items, texts, tick, maxLevel) is ArenaChallenge c)
                        challenges.Add(c);
                    else ok = false;
                if (ok && challenges.All(c => c.Requires != null)) { r.Add(path, ValidationCode.InvalidValue, "aucune épreuve ouverte d'emblée (sans « requires »)."); ok = false; }
            }
            if (!ok || !r.IsValid) return new ArenaLoadResult(r, null);
            return new ArenaLoadResult(r, new ArenaBook(CurrentSchemaVersion, document.ContentVersion!, d.Zone!, d.Master!, d.Name!, unlock, spots, d.PauseMs!.Value,
                challenges, templates.Values.Where(t => challenges.Any(c => c.Waves.Any(w => w.Contains(t.Id))))));
        }

        private static ArenaChallenge? Challenge(ValidationReport r, ChallengeData? x, string p, List<ArenaChallenge> before, IEnumerable<ChallengeData?> above,
            Dictionary<string, AssailantSetup> templates, bool checkTemplates, int spots, ItemCatalog items, TextCatalog? texts, int tick, int maxLevel)
        {
            if (x is null) { Missing(r, p, "épreuve"); return null; }
            bool ok = true;
            if (x.Id is null) { Missing(r, p + ".id", "identifiant"); ok = false; }
            else if (x.Id.Length > 48 || !LocalId.IsMatch(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » invalide : minuscules, chiffres et « _ », 48 caractères au plus."); ok = false; }
            else if (above.Any(o => o?.Id == x.Id)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"épreuve « {x.Id} » déjà donnée plus haut."); ok = false; }
            ChallengeKind kind = ChallengeKind.Waves;
            if (x.Kind is null) { Missing(r, p + ".kind", "« waves » ou « duel »"); ok = false; }
            else if (!Kinds.TryGetValue(x.Kind, out kind)) { r.Add(p + ".kind", ValidationCode.InvalidValue, $"genre « {x.Kind} » inconnu : waves, duel."); ok = false; }
            ok &= Text(r, texts, x.Name, p + ".name", "nom");
            ok &= Text(r, texts, x.Text, p + ".text", "texte");
            if (x.Level is null) { Missing(r, p + ".level", "niveau"); ok = false; }
            else if (x.Level < 1 || x.Level > maxLevel) { r.Add(p + ".level", ValidationCode.OutOfRange, $"niveau hors de [1, {maxLevel}]."); ok = false; }
            if (x.Fee is null) { Missing(r, p + ".fee", "droit d'entrée, en cuivre (0 : aucun)"); ok = false; }
            else if (x.Fee < 0 || x.Fee > StoryValidator.MaxMoney) { r.Add(p + ".fee", ValidationCode.OutOfRange, $"droit d'entrée hors de [0, {StoryValidator.MaxMoney}]."); ok = false; }
            if (x.LimitMs is null) { Missing(r, p + ".limitMs", "temps imparti, en ms"); ok = false; }
            else if (x.LimitMs < MinLimitMs || x.LimitMs > MaxLimitMs) { r.Add(p + ".limitMs", ValidationCode.OutOfRange, $"temps imparti hors de [{MinLimitMs}, {MaxLimitMs}] ms."); ok = false; }
            else if (x.LimitMs % tick != 0) { r.Add(p + ".limitMs", ValidationCode.InvalidValue, $"{x.LimitMs} ms n'est pas un multiple de la durée du tick ({tick} ms)."); ok = false; }
            if (x.Requires != null && before.All(c => c.Id != x.Requires))
            { r.Add(p + ".requires", ValidationCode.UnknownReference, $"épreuve « {x.Requires} » inconnue : une épreuve requise est donnée plus haut."); ok = false; }
            var waves = new List<IReadOnlyList<string>>();
            if (x.Waves is null) { Missing(r, p + ".waves", "vagues"); ok = false; }
            else if (x.Waves.Count < 1 || x.Waves.Count > MaxWaves) { r.Add(p + ".waves", ValidationCode.OutOfRange, $"de 1 à {MaxWaves} vagues."); ok = false; }
            else
                for (int w = 0; w < x.Waves.Count; w++)
                {
                    string wp = $"{p}.waves[{w}]";
                    List<string?>? wave = x.Waves[w];
                    if (wave is null || wave.Count < 1 || wave.Count > Math.Max(1, spots)) { r.Add(wp, ValidationCode.OutOfRange, $"de 1 à {Math.Max(1, spots)} combattants (un par place d'arrivée)."); ok = false; continue; }
                    var ids = new List<string>();
                    for (int k = 0; k < wave.Count; k++)
                    {
                        string? id = wave[k];
                        if (id is null) { Missing(r, $"{wp}[{k}]", "modèle"); ok = false; }
                        else if (checkTemplates && !templates.ContainsKey(id)) { r.Add($"{wp}[{k}]", ValidationCode.UnknownReference, $"modèle « {id} » absent du scénario des combattants (assaillant mortel attendu)."); ok = false; }
                        else ids.Add(id);
                    }
                    waves.Add(ids);
                }
            if (ok && kind == ChallengeKind.Duel && (waves.Count != 1 || waves[0].Count != 1))
            { r.Add(p + ".waves", ValidationCode.InvalidValue, "un duel est une seule vague d'un seul champion."); ok = false; }
            ArenaReward? first = Reward(r, x.First, p + ".first", items, true);
            ArenaReward? again = x.Again is null ? ArenaReward.None : Reward(r, x.Again, p + ".again", items, false);
            ok &= first != null && again != null;
            if (!ok) return null;
            return new ArenaChallenge(x.Id!, kind, x.Name!, x.Text!, x.Level!.Value, x.Fee!.Value, x.LimitMs!.Value, x.Requires, waves, first!, again!);
        }

        private static ArenaReward? Reward(ValidationReport r, ArenaRewardData? x, string p, ItemCatalog items, bool required)
        {
            if (x is null) { if (required) Missing(r, p, "récompense de la première victoire"); return required ? null : ArenaReward.None; }
            bool ok = true;
            long money = x.Money ?? 0, xp = x.Xp ?? 0;
            if (money < 0 || money > StoryValidator.MaxMoney) { r.Add(p + ".money", ValidationCode.OutOfRange, $"or hors de [0, {StoryValidator.MaxMoney}]."); ok = false; }
            if (xp < 0 || xp > StoryValidator.MaxXp) { r.Add(p + ".xp", ValidationCode.OutOfRange, $"expérience hors de [0, {StoryValidator.MaxXp}]."); ok = false; }
            var list = new List<(string, int)>();
            if (x.Items != null)
            {
                if (x.Items.Count > MaxItems) { r.Add(p + ".items", ValidationCode.LimitExceeded, $"au plus {MaxItems} objets."); ok = false; }
                else
                    for (int i = 0; i < x.Items.Count; i++)
                    {
                        string ip = $"{p}.items[{i}]";
                        ArenaItemData? it = x.Items[i];
                        if (it?.Item is null) { Missing(r, ip + ".item", "objet"); ok = false; continue; }
                        if (!items.TryGetItem(it.Item, out _)) { r.Add(ip + ".item", ValidationCode.UnknownReference, $"objet inconnu « {it.Item} »."); ok = false; continue; }
                        if (it.Count is null || it.Count < 1 || it.Count > MaxCount) { r.Add(ip + ".count", ValidationCode.OutOfRange, $"nombre hors de [1, {MaxCount}]."); ok = false; continue; }
                        if (list.Any(e => e.Item1 == it.Item)) { r.Add(ip + ".item", ValidationCode.DuplicateId, $"objet « {it.Item} » déjà donné."); ok = false; continue; }
                        list.Add((it.Item, it.Count.Value));
                    }
            }
            if (ok && required && money == 0 && xp == 0 && list.Count == 0) { r.Add(p, ValidationCode.InvalidValue, "une première victoire rapporte quelque chose."); ok = false; }
            return ok ? new ArenaReward(money, xp, list) : null;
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
