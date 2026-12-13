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
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.Data.Fishing
{
    // --- Documents (avant validation) ------------------------------------------------------------------

    /// <summary>Pêche et carnet : la pêche telle que lue (<c>kind: "fishing"</c>, <c>data/v0/world/fishing.json</c>).</summary>
    public sealed class FishingDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public FishingData? Data { get; set; }
    }

    public sealed class FishingData
    {
        public long? BiteMinMs { get; set; }
        public long? BiteMaxMs { get; set; }
        public long? WindowMs { get; set; }
        public Fixed? Range { get; set; }
        public List<FishingSpotData?>? Spots { get; set; }
        public List<FishData?>? Fish { get; set; }
        public List<string?>? Baits { get; set; }

        /// <summary>V3.23 (schéma 2) : concours de pêche du lac ; facultatif (absent : pas de concours).</summary>
        public FishingContestData? Contest { get; set; }
    }

    /// <summary>V3.23 (schéma 2) : concours de pêche tel que lu.</summary>
    public sealed class FishingContestData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public int? EveryDays { get; set; }
        public int? Day { get; set; }
        public int? FromMinute { get; set; }
        public int? ToMinute { get; set; }
        public List<string?>? Spots { get; set; }
        public PointData? Judge { get; set; }
        public List<FishingRivalData?>? Rivals { get; set; }
        public List<FishingPrizeData?>? Prizes { get; set; }
    }

    public sealed class FishingRivalData
    {
        public string? Name { get; set; }
        public int? MinCm { get; set; }
        public int? MaxCm { get; set; }
    }

    public sealed class FishingPrizeData
    {
        public long? Money { get; set; }
        public List<FishingPrizeItemData?>? Items { get; set; }
    }

    public sealed class FishingPrizeItemData
    {
        public string? Item { get; set; }
        public int? Count { get; set; }
    }

    public sealed class FishingSpotData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public PointData? Position { get; set; }
        public List<string?>? Fish { get; set; }

        /// <summary>V3.23 (schéma 2) : passage saisonnier où se tient le poste (pêche sous la glace : la glace du lac) ; facultatif.</summary>
        public string? Passage { get; set; }
    }

    public sealed class FishData
    {
        public string? Item { get; set; }
        public int? Weight { get; set; }
        public int? MinCm { get; set; }
        public int? MaxCm { get; set; }
        public List<string?>? Seasons { get; set; }
        public List<string?>? Phases { get; set; }
    }

    // --- Modèle validé ---------------------------------------------------------------------------------

    /// <summary>Pêche et carnet : une espèce : son objet, son poids dans le tirage, sa taille et, si elles sont données, ses saisons et ses moments.</summary>
    public sealed class FishKind
    {
        public string Item { get; }
        public int Weight { get; }
        public int MinCm { get; }
        public int MaxCm { get; }

        /// <summary>Saisons où elle mord (vide : toute l'année).</summary>
        public IReadOnlyList<Season> Seasons { get; }

        /// <summary>Moments de la journée où elle mord (« dawn », « day », « dusk », « night » ; vide : à toute heure).</summary>
        public IReadOnlyList<string> Phases { get; }

        internal FishKind(string item, int weight, int minCm, int maxCm, IEnumerable<Season> seasons, IEnumerable<string> phases)
        {
            Item = item;
            Weight = weight;
            MinCm = minCm;
            MaxCm = maxCm;
            Seasons = Frozen.List(seasons, nameof(seasons));
            Phases = Frozen.List(phases, nameof(phases));
        }

        /// <summary>Elle mord en saison <paramref name="season"/> (rang 0 à 3) au moment <paramref name="phase"/>.</summary>
        public bool Bites(int season, string phase) =>
            (Seasons.Count == 0 || Seasons.Contains((Season)season)) && (Phases.Count == 0 || Phases.Contains(phase));
    }

    /// <summary>Pêche et carnet : un poste de pêche (on s'y tient pour lancer) et les espèces qu'on y prend.</summary>
    public sealed class FishingSpot
    {
        public string Id { get; }
        public string Name { get; }
        public GroundVector Position { get; }
        public IReadOnlyList<string> Fish { get; }

        /// <summary>
        /// V3.23 (schéma 2) : passage saisonnier où se tient le poste (pêche sous la glace : « glace_du_lac ») ; on n'y pêche que passage
        /// ouvert. Null : un poste ordinaire.
        /// </summary>
        public string? Passage { get; }

        internal FishingSpot(string id, string name, GroundVector position, IEnumerable<string> fish, string? passage = null)
        {
            Passage = passage;
            Id = id;
            Name = name;
            Position = position;
            Fish = Frozen.List(fish, nameof(fish));
        }
    }

    /// <summary>
    /// Pêche et carnet (V4.1 du plan de l'alpha) : la pêche validée, immuable : délai avant la touche (tiré entre <see cref="BiteMinMs"/> et
    /// <see cref="BiteMaxMs"/>), fenêtre pour ferrer (<see cref="WindowMs"/>), distance au poste (<see cref="Range"/>), postes et espèces.
    /// </summary>
    public sealed class FishingBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public long BiteMinMs { get; }
        public long BiteMaxMs { get; }
        public long WindowMs { get; }
        public Fixed Range { get; }
        public IReadOnlyList<FishingSpot> Spots { get; }
        public IReadOnlyList<FishKind> Fish { get; }

        /// <summary>Appâts acceptés, dans l'ordre où on les prend dans le sac (décision de Damien du 15 novembre 2026 : un appât par lancer).</summary>
        public IReadOnlyList<string> Baits { get; }

        /// <summary>V3.23 (schéma 2) : concours de pêche du lac, ou null.</summary>
        public FishingContest? Contest { get; }

        internal FishingBook(int schemaVersion, string contentVersion, long biteMin, long biteMax, long window, Fixed range, IEnumerable<FishingSpot> spots,
            IEnumerable<FishKind> fish, IEnumerable<string> baits, FishingContest? contest = null)
        {
            Contest = contest;
            Baits = Frozen.List(baits, nameof(baits));
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            BiteMinMs = biteMin;
            BiteMaxMs = biteMax;
            WindowMs = window;
            Range = range;
            Spots = Frozen.List(spots, nameof(spots));
            Fish = Frozen.List(fish, nameof(fish));
        }

        public FishingSpot? Spot(string id) => Spots.FirstOrDefault(s => s.Id == id);
        public FishKind Kind(string item) => Fish.FirstOrDefault(f => f.Item == item) ?? throw new ArgumentException($"Poisson « {item} » inconnu.", nameof(item));
    }

    /// <summary>V3.23 : un pêcheur du concours (nom, et la taille de sa plus belle prise, tirée entre deux bornes à chaque concours).</summary>
    public sealed class FishingRival
    {
        public string Name { get; }
        public int MinCm { get; }
        public int MaxCm { get; }

        internal FishingRival(string name, int minCm, int maxCm)
        {
            Name = name;
            MinCm = minCm;
            MaxCm = maxCm;
        }
    }

    /// <summary>V3.23 : le prix d'une place du concours (rang 1, 2, 3…) : cuivre et objets.</summary>
    public sealed class FishingPrize
    {
        public long Money { get; }
        public IReadOnlyList<KeyValuePair<string, int>> Items { get; }

        internal FishingPrize(long money, IEnumerable<KeyValuePair<string, int>> items)
        {
            Money = money;
            Items = Frozen.List(items, nameof(items));
        }
    }

    /// <summary>
    /// V3.23 (proposition de Claude, à régler par Damien) : le concours de pêche du lac. Il se tient les jours du monde dont le numéro modulo
    /// <see cref="EveryDays"/> vaut <see cref="Day"/>, de <see cref="FromMinute"/> à <see cref="ToMinute"/> (heure du monde) ; seules les prises
    /// faites à ses postes (<see cref="Spots"/>) pendant ces heures comptent ; la plus grande (en cm) est la place du joueur. Les pêcheurs rivaux
    /// tirent la leur (déterministe, par la clé du concours) ; après l'heure de fin, le juge (<see cref="Judge"/>) donne le prix de la place, une
    /// seule fois par concours.
    /// </summary>
    public sealed class FishingContest
    {
        public string Id { get; }
        public string Name { get; }
        public int EveryDays { get; }
        public int Day { get; }
        public int FromMinute { get; }
        public int ToMinute { get; }
        public IReadOnlyList<string> Spots { get; }
        public GroundVector Judge { get; }
        public IReadOnlyList<FishingRival> Rivals { get; }

        /// <summary>Prix des premières places, dans l'ordre (la première place d'abord) ; au-delà, rien.</summary>
        public IReadOnlyList<FishingPrize> Prizes { get; }

        internal FishingContest(string id, string name, int everyDays, int day, int fromMinute, int toMinute, IEnumerable<string> spots, GroundVector judge,
            IEnumerable<FishingRival> rivals, IEnumerable<FishingPrize> prizes)
        {
            Id = id;
            Name = name;
            EveryDays = everyDays;
            Day = day;
            FromMinute = fromMinute;
            ToMinute = toMinute;
            Spots = Frozen.List(spots, nameof(spots));
            Judge = judge;
            Rivals = Frozen.List(rivals, nameof(rivals));
            Prizes = Frozen.List(prizes, nameof(prizes));
        }

        /// <summary>Le jour du monde <paramref name="day"/> est un jour de concours.</summary>
        public bool IsContestDay(long day) => day >= 0 && day % EveryDays == Day;
    }

    public sealed class FishingLoadResult
    {
        public ValidationReport Report { get; }
        public FishingBook? Book { get; }
        public bool IsValid => Book != null;

        internal FishingLoadResult(ValidationReport report, FishingBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// Pêche et carnet : validateur unique (<c>kind: "fishing"</c>), contre les textes (noms des postes), la zone (postes dans l'aire, hors des
    /// obstacles : on s'y tient) et le catalogue (espèces : des objets de type matériau) : délais bornés, fenêtre plus courte que le délai
    /// le plus court ; espèces distinctes, poids de 1 à 1 000, tailles croissantes de 1 à <see cref="EdS.Data.Saves.SavedFishing.MaxCm"/> cm ;
    /// postes d'identifiants uniques, chacun avec au moins une espèce connue et une espèce qui mord toute l'année et à toute heure ; appâts
    /// (matériaux distincts, qui ne sont pas des espèces), un par lancer.
    /// </summary>
    public static class FishingValidator
    {
        public const string Kind = "fishing";

        /// <summary>
        /// Version 2 (V3.23) : poste sur un passage saisonnier (<c>passage</c> : pêche sous la glace du lac) et concours de pêche (<c>contest</c>) ;
        /// version 1 (pêche et carnet, 15 novembre 2026), encore lue.
        /// </summary>
        public const int CurrentSchemaVersion = 2;

        public const int Schema1 = 1;

        /// <summary>V3.23 : bornes du concours (rivaux, places primées, objets d'un prix, période en jours du monde).</summary>
        public const int MaxRivals = 8, MaxPrizes = 3, MaxPrizeItems = 4, MaxEveryDays = 28;
        public const long MaxPrizeMoney = 100_000;

        public const int MaxSpots = 32, MaxFish = 32, MaxWeight = 1000, MaxBaits = 8;
        public const long MaxWaitMs = 60_000;

        public static readonly IReadOnlyList<string> PhaseIds = Array.AsReadOnly(new[] { "dawn", "day", "dusk", "night" });

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        public static FishingLoadResult Validate(FishingDocument document, TextCatalog texts, ZoneDefinition zone, ItemCatalog items, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (texts is null) throw new ArgumentNullException(nameof(texts));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (items is null) throw new ArgumentNullException(nameof(items));
            ValidationReport r = report ?? new ValidationReport();
            int expected = document.SchemaVersion == Schema1 ? Schema1 : CurrentSchemaVersion;   // la version 1 est encore lue
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, expected, r))
                return new FishingLoadResult(r, null);
            bool v2 = document.SchemaVersion >= 2;
            FishingData? d = document.Data;
            if (d is null) { Missing(r, "$.data", "biteMinMs, biteMaxMs, windowMs, range, spots, fish"); return new FishingLoadResult(r, null); }

            bool minOk = Long(d.BiteMinMs, "$.data.biteMinMs", 500, MaxWaitMs, "délai le plus court avant la touche (ms)", r);
            bool maxOk = Long(d.BiteMaxMs, "$.data.biteMaxMs", 500, MaxWaitMs, "délai le plus long avant la touche (ms)", r);
            if (minOk && maxOk && d.BiteMaxMs < d.BiteMinMs) r.Add("$.data.biteMaxMs", ValidationCode.InvalidValue, "plus court que biteMinMs.");
            if (Long(d.WindowMs, "$.data.windowMs", 200, MaxWaitMs, "fenêtre pour ferrer (ms)", r) && minOk && d.WindowMs >= d.BiteMinMs)
                r.Add("$.data.windowMs", ValidationCode.InvalidValue, "la fenêtre pour ferrer doit être plus courte que le délai le plus court (biteMinMs).");
            if (d.Range is null) Missing(r, "$.data.range", "distance au poste (m)");
            else if (d.Range.Value < Fixed.One || d.Range.Value > Fixed.FromInt(10)) r.Add("$.data.range", ValidationCode.OutOfRange, "distance hors de [1, 10] m.");

            var fish = new List<FishKind>();
            if (d.Fish is null || d.Fish.Count == 0) Missing(r, "$.data.fish", "espèces");
            else if (d.Fish.Count > MaxFish) r.Add("$.data.fish", ValidationCode.LimitExceeded, $"au plus {MaxFish} espèces.");
            else
                for (int i = 0; i < d.Fish.Count; i++)
                {
                    string p = $"$.data.fish[{i}]";
                    if (d.Fish[i] is not FishData x) { Missing(r, p, "espèce"); continue; }
                    int before = r.Errors.Count;
                    if (x.Item is null) Missing(r, p + ".item", "objet de l'espèce");
                    // Revue Codex de la PR #181 : l'identifiant doit tenir dans le carnet de la sauvegarde (une prise ne doit jamais lever).
                    else if (!Saves.SavedFishing.IsFish(x.Item))
                        r.Add(p + ".item", ValidationCode.InvalidValue, $"« {x.Item} » hors du format du carnet (« item.… », au plus {Saves.SavedFishing.MaxFishLength} caractères).");
                    else if (fish.Any(f => f.Item == x.Item) || d.Fish.Take(i).Any(f => f?.Item == x.Item)) r.Add(p + ".item", ValidationCode.DuplicateId, $"« {x.Item} » déjà décrit.");
                    else if (!(items.Items.FirstOrDefault(it => it.Id == x.Item) is ItemDefinition def)) r.Add(p + ".item", ValidationCode.UnknownReference, $"objet « {x.Item} » inconnu du catalogue.");
                    else if (def.Type != ItemType.Material) r.Add(p + ".item", ValidationCode.InvalidValue, $"« {x.Item} » n'est pas un matériau.");
                    Int(x.Weight, p + ".weight", 1, MaxWeight, "poids dans le tirage", r);
                    bool lo = Int(x.MinCm, p + ".minCm", 1, Saves.SavedFishing.MaxCm, "taille la plus petite (cm)", r);
                    if (Int(x.MaxCm, p + ".maxCm", 1, Saves.SavedFishing.MaxCm, "taille la plus grande (cm)", r) && lo && x.MaxCm < x.MinCm)
                        r.Add(p + ".maxCm", ValidationCode.InvalidValue, "plus petite que minCm.");
                    var seasons = new List<Season>();
                    if (x.Seasons != null)
                    {
                        if (x.Seasons.Count < 1 || x.Seasons.Count > 3) r.Add(p + ".seasons", ValidationCode.InvalidValue, "de une à trois saisons (absent : toute l'année).");
                        else
                            for (int j = 0; j < x.Seasons.Count; j++)
                                if (!(SeasonCalendar.Parse(x.Seasons[j]) is Season s) || seasons.Contains(s))
                                    r.Add($"{p}.seasons[{j}]", ValidationCode.InvalidValue, $"saison « {x.Seasons[j]} » inconnue ou en double ; possibles : spring, summer, autumn, winter.");
                                else seasons.Add(s);
                    }
                    var phases = new List<string>();
                    if (x.Phases != null)
                    {
                        if (x.Phases.Count < 1 || x.Phases.Count > 3) r.Add(p + ".phases", ValidationCode.InvalidValue, "de un à trois moments (absent : à toute heure).");
                        else
                            for (int j = 0; j < x.Phases.Count; j++)
                                if (x.Phases[j] is null || !PhaseIds.Contains(x.Phases[j]) || phases.Contains(x.Phases[j]!))
                                    r.Add($"{p}.phases[{j}]", ValidationCode.InvalidValue, $"moment « {x.Phases[j]} » inconnu ou en double ; possibles : {string.Join(", ", PhaseIds)}.");
                                else phases.Add(x.Phases[j]!);
                    }
                    if (r.Errors.Count == before) fish.Add(new FishKind(x.Item!, x.Weight!.Value, x.MinCm!.Value, x.MaxCm!.Value, seasons.OrderBy(s => s), phases));
                }

            // Décision de Damien du 15 novembre 2026 : chaque lancer consomme un appât (objets de type matériau, distincts).
            var baits = new List<string>();
            if (d.Baits is null || d.Baits.Count == 0) Missing(r, "$.data.baits", "appâts acceptés");
            else if (d.Baits.Count > MaxBaits) r.Add("$.data.baits", ValidationCode.LimitExceeded, $"au plus {MaxBaits} appâts.");
            else
                for (int i = 0; i < d.Baits.Count; i++)
                {
                    string p = $"$.data.baits[{i}]";
                    string? b = d.Baits[i];
                    if (b is null) Missing(r, p, "appât");
                    else if (baits.Contains(b) || d.Baits.Take(i).Contains(b)) r.Add(p, ValidationCode.DuplicateId, $"« {b} » en double.");
                    else if (!(items.Items.FirstOrDefault(it => it.Id == b) is ItemDefinition def)) r.Add(p, ValidationCode.UnknownReference, $"objet « {b} » inconnu du catalogue.");
                    else if (def.Type != ItemType.Material) r.Add(p, ValidationCode.InvalidValue, $"« {b} » n'est pas un matériau.");
                    else if (d.Fish?.Any(f => f?.Item == b) ?? false) r.Add(p, ValidationCode.InvalidValue, $"« {b} » est une espèce pêchée.");
                    else baits.Add(b);
                }

            var spots = new List<FishingSpot>();
            // Relecture indépendante de la PR #181 : une zone sans espace est signalée avec son chemin, sans planter.
            CombatSpace? space = zone.Setup.Space;
            if (space is null) r.Add("$.data.spots", ValidationCode.InvalidValue, $"la zone « {zone.Id} » n'a pas d'espace : aucun poste n'y tient.");
            if (space is null) { }
            else if (d.Spots is null || d.Spots.Count == 0) Missing(r, "$.data.spots", "postes de pêche");
            else if (d.Spots.Count > MaxSpots) r.Add("$.data.spots", ValidationCode.LimitExceeded, $"au plus {MaxSpots} postes.");
            else
                for (int i = 0; i < d.Spots.Count; i++)
                {
                    string p = $"$.data.spots[{i}]";
                    if (d.Spots[i] is not FishingSpotData x) { Missing(r, p, "poste"); continue; }
                    int before = r.Errors.Count;
                    if (x.Id is null || x.Id.Length > 64 || !LocalId.IsMatch(x.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » mal formé.");
                    else if (d.Spots.Take(i).Any(s => s?.Id == x.Id)) r.Add(p + ".id", ValidationCode.DuplicateId, $"poste « {x.Id} » déjà décrit.");
                    if (x.Name is null) Missing(r, p + ".name", "clé du nom affiché");
                    else if (!texts.Has(x.Name)) r.Add(p + ".name", ValidationCode.UnknownReference, $"texte « {x.Name} » inconnu.");
                    GroundVector at = default;
                    if (x.Position is null || x.Position.X is null || x.Position.Z is null) Missing(r, p + ".position", "[x, z]");
                    else
                    {
                        at = new GroundVector(x.Position.X.Value, x.Position.Z.Value);
                        // V3.23 (schéma 2) : un poste sur un passage saisonnier (la glace du lac) se tient sur l'obstacle de ce passage (praticable
                        // seulement passage ouvert) et hors des autres obstacles.
                        string? ice = null;
                        if (x.Passage != null)
                        {
                            if (!v2) r.Add(p + ".passage", ValidationCode.InvalidValue, "« passage » depuis le schéma 2.");
                            else if (!(zone.Passages.FirstOrDefault(g => g.Id == x.Passage) is Passage passage))
                                r.Add(p + ".passage", ValidationCode.UnknownReference, $"passage « {x.Passage} » inconnu de la zone « {zone.Id} ».");
                            else if (!(space.Obstacles.FirstOrDefault(o => o.Id == passage.Obstacle) is SpaceObstacle under) || under.Points.Count < 3
                                || !ConvexPolygon.IsStrictlyConvex(under.Points, out _) || !new ConvexPolygon(under.Points).OverlapsCircle(at.X.Raw, at.Z.Raw, 1))
                                r.Add(p + ".position", ValidationCode.OutOfRange, $"le poste n'est pas sur l'obstacle « {passage.Obstacle} » du passage « {x.Passage} ».");
                            else ice = passage.Obstacle;
                        }
                        // On se tient au poste : dans l'aire, hors des obstacles (emprise d'un personnage) ; celui de son passage excepté.
                        if (ZoneValidator.Clear(at, Fixed.FromRatio(1, 2), space, "d'un personnage", ice) is string problem) r.Add(p + ".position", ValidationCode.OutOfRange, problem);
                    }
                    var kinds = new List<string>();
                    if (x.Fish is null || x.Fish.Count == 0) Missing(r, p + ".fish", "espèces du poste");
                    else
                        for (int j = 0; j < x.Fish.Count; j++)
                        {
                            string fp = $"{p}.fish[{j}]";
                            if (x.Fish[j] is null || !(d.Fish?.Any(f => f?.Item == x.Fish[j]) ?? false)) r.Add(fp, ValidationCode.UnknownReference, $"espèce « {x.Fish[j]} » inconnue de la pêche.");
                            else if (kinds.Contains(x.Fish[j]!)) r.Add(fp, ValidationCode.DuplicateId, $"« {x.Fish[j]} » en double.");
                            else kinds.Add(x.Fish[j]!);
                        }
                    // Relecture indépendante de la PR #181 : au moins une espèce qui mord toute l'année et à toute heure (jamais de poste vide).
                    if (r.Errors.Count == before && !kinds.Any(k => fish.FirstOrDefault(f => f.Item == k) is FishKind f && f.Seasons.Count == 0 && f.Phases.Count == 0))
                        r.Add(p + ".fish", ValidationCode.InvalidValue, "au moins une espèce qui mord toute l'année et à toute heure (sans seasons ni phases).");
                    if (r.Errors.Count == before) spots.Add(new FishingSpot(x.Id!, x.Name!, at, kinds, x.Passage));
                }
            // V3.23 (schéma 2) : le concours de pêche du lac (facultatif).
            FishingContest? contest = null;
            if (d.Contest != null)
            {
                if (!v2) r.Add("$.data.contest", ValidationCode.InvalidValue, "« contest » depuis le schéma 2.");
                else contest = CheckContest(d.Contest, texts, items, space, spots, d.Spots, r);
            }

            if (!r.IsValid || document.ContentVersion is null) return new FishingLoadResult(r, null);
            return new FishingLoadResult(r, new FishingBook(document.SchemaVersion!.Value, document.ContentVersion, d.BiteMinMs!.Value, d.BiteMaxMs!.Value,
                d.WindowMs!.Value, d.Range!.Value, spots, fish, baits, contest));
        }

        private static FishingContest? CheckContest(FishingContestData c, TextCatalog texts, ItemCatalog items, CombatSpace? space, List<FishingSpot> spots,
            List<FishingSpotData?>? declared, ValidationReport r)
        {
            const string p = "$.data.contest";
            int before = r.Errors.Count;
            if (c.Id is null || c.Id.Length > 48 || !LocalId.IsMatch(c.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {c.Id} » mal formé.");
            if (c.Name is null) Missing(r, p + ".name", "clé du nom affiché");
            else if (!texts.Has(c.Name)) r.Add(p + ".name", ValidationCode.UnknownReference, $"texte « {c.Name} » inconnu.");
            bool every = Int(c.EveryDays, p + ".everyDays", 1, MaxEveryDays, "période en jours du monde", r);
            if (Int(c.Day, p + ".day", 0, MaxEveryDays - 1, "jour du concours dans la période", r) && every && c.Day >= c.EveryDays)
                r.Add(p + ".day", ValidationCode.OutOfRange, "jour hors de la période (de 0 à everyDays − 1).");
            bool from = Int(c.FromMinute, p + ".fromMinute", 0, 1439, "début (minute du jour)", r);
            // Revue Codex de la PR #369 : la fin est au plus 23 h 59 (minute 1439) : le prix se réclame après la fin, le même jour du monde.
            if (Int(c.ToMinute, p + ".toMinute", 1, 1439, "fin (minute du jour)", r) && from && c.ToMinute <= c.FromMinute)
                r.Add(p + ".toMinute", ValidationCode.InvalidValue, "la fin vient après le début, le même jour.");
            var where = new List<string>();
            if (c.Spots is null || c.Spots.Count == 0) Missing(r, p + ".spots", "postes du concours");
            else if (c.Spots.Count > MaxSpots) r.Add(p + ".spots", ValidationCode.LimitExceeded, $"au plus {MaxSpots} postes.");
            else
                for (int i = 0; i < c.Spots.Count; i++)
                {
                    string sp = $"{p}.spots[{i}]";
                    string? id = c.Spots[i];
                    if (id is null || !(declared?.Any(x => x?.Id == id) ?? false)) r.Add(sp, ValidationCode.UnknownReference, $"poste « {id} » inconnu de la pêche.");
                    else if (where.Contains(id)) r.Add(sp, ValidationCode.DuplicateId, $"« {id} » en double.");
                    else if (spots.FirstOrDefault(s => s.Id == id)?.Passage != null) r.Add(sp, ValidationCode.InvalidValue, $"« {id} » est un poste saisonnier : pas de concours sur la glace.");
                    else where.Add(id);
                }
            GroundVector judge = default;
            if (c.Judge is null || c.Judge.X is null || c.Judge.Z is null) Missing(r, p + ".judge", "place du juge [x, z]");
            else
            {
                judge = new GroundVector(c.Judge.X.Value, c.Judge.Z.Value);
                if (space != null && ZoneValidator.Clear(judge, Fixed.FromRatio(1, 2), space, "d'un personnage") is string problem) r.Add(p + ".judge", ValidationCode.OutOfRange, problem);
            }
            var rivals = new List<FishingRival>();
            if (c.Rivals is null || c.Rivals.Count == 0) Missing(r, p + ".rivals", "pêcheurs du concours");
            else if (c.Rivals.Count > MaxRivals) r.Add(p + ".rivals", ValidationCode.LimitExceeded, $"au plus {MaxRivals} pêcheurs.");
            else
                for (int i = 0; i < c.Rivals.Count; i++)
                {
                    string rp = $"{p}.rivals[{i}]";
                    if (c.Rivals[i] is not FishingRivalData x) { Missing(r, rp, "pêcheur"); continue; }
                    int b = r.Errors.Count;
                    if (x.Name is null) Missing(r, rp + ".name", "clé du nom");
                    else if (!texts.Has(x.Name)) r.Add(rp + ".name", ValidationCode.UnknownReference, $"texte « {x.Name} » inconnu.");
                    bool lo = Int(x.MinCm, rp + ".minCm", 1, Saves.SavedFishing.MaxCm, "plus belle prise, au moins (cm)", r);
                    if (Int(x.MaxCm, rp + ".maxCm", 1, Saves.SavedFishing.MaxCm, "plus belle prise, au plus (cm)", r) && lo && x.MaxCm < x.MinCm)
                        r.Add(rp + ".maxCm", ValidationCode.InvalidValue, "plus petite que minCm.");
                    if (r.Errors.Count == b) rivals.Add(new FishingRival(x.Name!, x.MinCm!.Value, x.MaxCm!.Value));
                }
            var prizes = new List<FishingPrize>();
            if (c.Prizes is null || c.Prizes.Count == 0) Missing(r, p + ".prizes", "prix des premières places");
            else if (c.Prizes.Count > MaxPrizes) r.Add(p + ".prizes", ValidationCode.LimitExceeded, $"au plus {MaxPrizes} places primées.");
            else
                for (int i = 0; i < c.Prizes.Count; i++)
                {
                    string pp = $"{p}.prizes[{i}]";
                    if (c.Prizes[i] is not FishingPrizeData x) { Missing(r, pp, "prix"); continue; }
                    int b = r.Errors.Count;
                    long money = x.Money ?? 0;
                    if (money < 0 || money > MaxPrizeMoney) r.Add(pp + ".money", ValidationCode.OutOfRange, $"cuivre hors de [0, {MaxPrizeMoney}].");
                    var given = new List<KeyValuePair<string, int>>();
                    if (x.Items != null && x.Items.Count > MaxPrizeItems) r.Add(pp + ".items", ValidationCode.LimitExceeded, $"au plus {MaxPrizeItems} objets.");
                    else if (x.Items != null)
                        for (int j = 0; j < x.Items.Count; j++)
                        {
                            string ip = $"{pp}.items[{j}]";
                            if (x.Items[j] is not FishingPrizeItemData it) { Missing(r, ip, "objet"); continue; }
                            if (it.Item is null || !items.Items.Any(d => d.Id == it.Item)) r.Add(ip + ".item", ValidationCode.UnknownReference, $"objet « {it.Item} » inconnu du catalogue.");
                            else if (given.Any(g => g.Key == it.Item)) r.Add(ip + ".item", ValidationCode.DuplicateId, $"« {it.Item} » en double.");
                            if (Int(it.Count, ip + ".count", 1, 99, "nombre", r) && it.Item != null && !given.Any(g => g.Key == it.Item)) given.Add(new KeyValuePair<string, int>(it.Item, it.Count!.Value));
                        }
                    if (money == 0 && given.Count == 0 && r.Errors.Count == b) r.Add(pp, ValidationCode.InvalidValue, "un prix donne du cuivre ou des objets.");
                    if (r.Errors.Count == b) prizes.Add(new FishingPrize(money, given));
                }
            if (r.Errors.Count != before) return null;
            return new FishingContest(c.Id!, c.Name!, c.EveryDays!.Value, c.Day!.Value, c.FromMinute!.Value, c.ToMinute!.Value, where, judge, rivals, prizes);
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
