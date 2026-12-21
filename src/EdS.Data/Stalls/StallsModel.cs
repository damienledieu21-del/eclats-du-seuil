using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Crafting;
using EdS.Data.Feasts;
using EdS.Data.Items;
using EdS.Data.Merchants;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Stalls
{
    // V3.24.6 (« Une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30) : documents tels que lus
    // (kind: "stalls", data/v0/world/stalls.json), avant le validateur unique (StallsValidator). La forme seulement, par le lecteur JSON
    // strict. Les étals d'artisan du joueur sont distincts des boutiques des marchands (merchants.json, ShopRules, WorldSession.Shops).

    public sealed class StallsDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public StallsData? Data { get; set; }
    }

    public sealed class StallsData
    {
        public StallQualityData? Quality { get; set; }

        /// <summary>V3.24.6b (version 2) : PNJ prévôt du marché qui loue les étals (absent : on loue à l'étal, comme en version 1).</summary>
        public string? Provost { get; set; }

        public List<ArtisanStallData?>? Stalls { get; set; }
    }

    public sealed class StallQualityData
    {
        public int? Superior { get; set; }
        public int? Masterwork { get; set; }
    }

    public sealed class ArtisanStallData
    {
        public string? Id { get; set; }
        public string? Profession { get; set; }
        public string? Name { get; set; }
        public string? Zone { get; set; }
        public PointData? At { get; set; }
        public PointData? Facing { get; set; }
        public long? Rent { get; set; }
        public string? Clerk { get; set; }
        public int? ClerkDaily { get; set; }
        public long? DailyCap { get; set; }
        public string? Open { get; set; }
        public string? Close { get; set; }
        public StallReputationData? Reputation { get; set; }
        public List<StallTierData?>? Tiers { get; set; }
        public StallDemandData? Demand { get; set; }
        public List<StallGoodData?>? Goods { get; set; }
        public int? OrderPercent { get; set; }
        public List<StallOrderData?>? Orders { get; set; }
    }

    public sealed class StallReputationData
    {
        public int? Sale { get; set; }
        public int? Villagers { get; set; }
    }

    public sealed class StallTierData
    {
        public string? Id { get; set; }
        public int? Floor { get; set; }
        public int? Slots { get; set; }
        public string? Name { get; set; }
    }

    public sealed class StallDemandData
    {
        public int? Base { get; set; }
        public int? MarketDay { get; set; }
        public int? Festival { get; set; }
        public int? Max { get; set; }
        public int? RainyPercent { get; set; }
        public int? StormyPercent { get; set; }
        public int? TwoPercent { get; set; }
        public int? FallbackPercent { get; set; }
        public List<KeyValuePair<string, int?>>? Seasons { get; set; }
    }

    public sealed class StallGoodData
    {
        public string? Item { get; set; }
        public long? Price { get; set; }
        public int? Weight { get; set; }
    }

    public sealed class StallOrderData
    {
        public string? Id { get; set; }
        public string? From { get; set; }
        public string? Item { get; set; }
        public int? Count { get; set; }
        public string? Quality { get; set; }
        public int? Days { get; set; }
        public long? Reward { get; set; }
        public int? Reputation { get; set; }
        public int? Weight { get; set; }
        public string? Festival { get; set; }
        public string? Activity { get; set; }
        public List<string?>? Seasons { get; set; }

        /// <summary>V3.24.6c (version 3) : faits que le personnage doit tous connaître (une maison reconstruite…).</summary>
        public List<string?>? Facts { get; set; }
    }

    // --- Catalogue validé --------------------------------------------------------------------------------------------------------

    /// <summary>V3.24.6 : palier de la réputation de métier d'une échoppe (titre affiché, cases de l'étal). Jamais de puissance.</summary>
    public sealed class StallTier
    {
        public string Id { get; }

        /// <summary>Réputation de métier la plus basse du palier (0 pour le premier).</summary>
        public int Floor { get; }

        /// <summary>Cases de l'étal à ce palier.</summary>
        public int Slots { get; }

        /// <summary>Nom du palier (texte : « mitron », « fournier »…).</summary>
        public string Name { get; }

        internal StallTier(string id, int floor, int slots, string name)
        {
            Id = id;
            Floor = floor;
            Slots = slots;
            Name = name;
        }
    }

    /// <summary>
    /// V3.24.6 : demande du jour d'une échoppe (proposition de Claude) : <see cref="Base"/> clients un jour ordinaire, plus
    /// <see cref="MarketDay"/> un grand jour de marché et <see cref="Festival"/> un jour de fête ; la saison (<see cref="SeasonPercent"/>) et le
    /// temps du jour (<see cref="RainyPercent"/>, <see cref="StormyPercent"/> : moins de monde sous l'averse) la changent ; au plus
    /// <see cref="Max"/>. Un client veut une ou deux pièces (<see cref="TwoPercent"/> pour deux) ; s'il ne trouve pas ce qu'il voulait, il prend
    /// la première pièce de l'étal avec la chance <see cref="FallbackPercent"/>.
    /// </summary>
    public sealed class StallDemand
    {
        public int Base { get; }
        public int MarketDay { get; }
        public int Festival { get; }
        public int Max { get; }
        public int RainyPercent { get; }
        public int StormyPercent { get; }
        public int TwoPercent { get; }
        public int FallbackPercent { get; }

        /// <summary>Pour cent de la demande par saison (« winter » : 110) ; absente : 100.</summary>
        public IReadOnlyDictionary<string, int> Seasons { get; }

        internal StallDemand(int @base, int marketDay, int festival, int max, int rainy, int stormy, int two, int fallback, IDictionary<string, int> seasons)
        {
            Base = @base;
            MarketDay = marketDay;
            Festival = festival;
            Max = max;
            RainyPercent = rainy;
            StormyPercent = stormy;
            TwoPercent = two;
            FallbackPercent = fallback;
            Seasons = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(new Dictionary<string, int>(seasons, StringComparer.Ordinal));
        }

        /// <summary>Pour cent de la demande à la saison <paramref name="season"/> (100 sans réglage).</summary>
        public int SeasonPercent(string season) => season != null && Seasons.TryGetValue(season, out int p) ? p : 100;
    }

    /// <summary>V3.24.6 : une pièce que l'échoppe vend : l'objet, son prix à l'étal (qualité normale, palier neutre) et son poids dans la demande.</summary>
    public sealed class StallGood
    {
        public string Item { get; }

        /// <summary>Prix d'une pièce de qualité normale, en cuivre, au palier neutre des villageois.</summary>
        public long Price { get; }

        /// <summary>Poids de l'objet dans les envies des clients (plus il est grand, plus on le demande).</summary>
        public int Weight { get; }

        internal StallGood(string item, long price, int weight)
        {
            Item = item;
            Price = price;
            Weight = weight;
        }
    }

    /// <summary>
    /// V3.24.6 : une commande spéciale possible : qui la passe (<see cref="From"/>, texte), l'objet, la quantité, la qualité au moins, le
    /// délai en jours du monde, la récompense (cuivre, réputation de métier) et son poids parmi les commandes du jour. Une commande de fête
    /// (<see cref="Festival"/>) ne s'offre que pendant sa fête, une fois par édition, et compte pour l'activité <see cref="Activity"/> de la fête
    /// (sa monnaie). <see cref="Seasons"/> : saisons où elle s'offre (vide : toutes). V3.24.6c (version 3) : <see cref="Facts"/>, faits que le
    /// personnage doit tous connaître (les gens d'une maison reconstruite ne commandent qu'une fois son chantier fini ; vide : aucun).
    /// </summary>
    public sealed class StallOrder
    {
        public string Id { get; }
        public string From { get; }
        public string Item { get; }
        public int Count { get; }
        public ItemQuality Quality { get; }
        public int Days { get; }
        public long Reward { get; }
        public int Reputation { get; }
        public int Weight { get; }
        public string? Festival { get; }
        public string? Activity { get; }
        public IReadOnlyList<string> Seasons { get; }

        /// <summary>V3.24.6c : faits voulus pour que la commande s'offre (vide : aucun).</summary>
        public IReadOnlyList<string> Facts { get; }

        internal StallOrder(string id, string from, string item, int count, ItemQuality quality, int days, long reward, int reputation, int weight,
            string? festival, string? activity, IEnumerable<string> seasons, IEnumerable<string>? facts = null)
        {
            Id = id;
            From = from;
            Item = item;
            Count = count;
            Quality = quality;
            Days = days;
            Reward = reward;
            Reputation = reputation;
            Weight = weight;
            Festival = festival;
            Activity = activity;
            Seasons = Frozen.List(seasons, nameof(seasons));
            Facts = Frozen.List(facts ?? Array.Empty<string>(), nameof(facts));
        }

        /// <summary>La commande s'offre à la saison <paramref name="season"/>.</summary>
        public bool InSeason(string season) => Seasons.Count == 0 || Seasons.Contains(season);

        /// <summary>V3.24.6c : tous les faits voulus sont connus (<paramref name="knows"/> null : aucun fait connu).</summary>
        public bool Known(Func<string, bool>? knows)
        {
            for (int i = 0; i < Facts.Count; i++) if (knows is null || !knows(Facts[i])) return false;
            return true;
        }
    }

    /// <summary>
    /// V3.24.6 : une échoppe d'artisan (une par métier, décision de Damien du 19 décembre 2026, 20 h 30) : un étal du marché que le joueur
    /// loue une fois, où il pose ses pièces ; des clients aux heures du marché, un commis qui vend un peu en son absence (au plus
    /// <see cref="ClerkDaily"/> pièces par jour, sans réputation), un plafond de gains par jour à elle (<see cref="DailyCap"/>), une réputation
    /// de métier par paliers (titres et cases, jamais de puissance) et des commandes spéciales. Le moteur est le même pour toutes les
    /// échoppes : tout ce qui les distingue est ici.
    /// </summary>
    public sealed class ArtisanStall
    {
        public string Id { get; }
        public string Profession { get; }
        public string Name { get; }
        public string Zone { get; }
        public GroundVector At { get; }
        public GroundVector Facing { get; }
        public long Rent { get; }

        /// <summary>PNJ commis qui tient l'étal en l'absence du joueur (Firmin pour la boulangerie, décision 3 de Damien).</summary>
        public string Clerk { get; }

        public int ClerkDaily { get; }
        public long DailyCap { get; }

        /// <summary>Heures du marché de l'échoppe (minutes du jour) : les clients viennent de <see cref="Open"/> à <see cref="Close"/> (exclue).</summary>
        public int Open { get; }

        public int Close { get; }

        /// <summary>Réputation de métier gagnée par pièce vendue en personne.</summary>
        public int SaleReputation { get; }

        /// <summary>Réputation des villageois gagnée le premier jour de marché tenu (une vente en personne), une fois par jour.</summary>
        public int VillagersReputation { get; }

        public IReadOnlyList<StallTier> Tiers { get; }
        public StallDemand Demand { get; }
        public IReadOnlyList<StallGood> Goods { get; }

        /// <summary>Chance qu'une commande ordinaire s'offre un jour donné (pour cent).</summary>
        public int OrderPercent { get; }

        public IReadOnlyList<StallOrder> Orders { get; }

        internal ArtisanStall(string id, string profession, string name, string zone, GroundVector at, GroundVector facing, long rent, string clerk,
            int clerkDaily, long dailyCap, int open, int close, int saleReputation, int villagersReputation, IEnumerable<StallTier> tiers,
            StallDemand demand, IEnumerable<StallGood> goods, int orderPercent, IEnumerable<StallOrder> orders)
        {
            Id = id;
            Profession = profession;
            Name = name;
            Zone = zone;
            At = at;
            Facing = facing;
            Rent = rent;
            Clerk = clerk;
            ClerkDaily = clerkDaily;
            DailyCap = dailyCap;
            Open = open;
            Close = close;
            SaleReputation = saleReputation;
            VillagersReputation = villagersReputation;
            Tiers = Frozen.List(tiers, nameof(tiers));
            Demand = demand;
            Goods = Frozen.List(goods, nameof(goods));
            OrderPercent = orderPercent;
            Orders = Frozen.List(orders, nameof(orders));
        }

        /// <summary>La pièce <paramref name="item"/> de l'échoppe, ou null.</summary>
        public StallGood? Good(string? item)
        {
            for (int i = 0; i < Goods.Count; i++) if (Goods[i].Item == item) return Goods[i];
            return null;
        }

        /// <summary>La commande <paramref name="id"/>, ou null.</summary>
        public StallOrder? Order(string? id)
        {
            for (int i = 0; i < Orders.Count; i++) if (Orders[i].Id == id) return Orders[i];
            return null;
        }

        /// <summary>Rang du palier de la réputation de métier <paramref name="reputation"/> (le dernier dont le plancher est atteint).</summary>
        public int TierIndex(int reputation)
        {
            int tier = 0;
            for (int i = 1; i < Tiers.Count; i++) if (reputation >= Tiers[i].Floor) tier = i;
            return tier;
        }

        /// <summary>Le palier de la réputation de métier <paramref name="reputation"/>.</summary>
        public StallTier TierOf(int reputation) => Tiers[TierIndex(reputation)];
    }

    /// <summary>V3.24.6 : le catalogue des échoppes, validé (immuable).</summary>
    public sealed class StallsBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }

        /// <summary>Prix d'une pièce supérieure et d'un chef-d'œuvre, en pour cent du prix normal.</summary>
        public int SuperiorPercent { get; }

        public int MasterworkPercent { get; }
        public IReadOnlyList<ArtisanStall> Stalls { get; }

        /// <summary>
        /// V3.24.6b (décision de Damien du 20 décembre 2026) : le PNJ prévôt du marché, auprès de qui se louent tous les étals (à portée de
        /// parole de lui) ; null (catalogue de version 1, ou sans prévôt) : on loue à l'étal, comme en V3.24.6.
        /// </summary>
        public string? Provost { get; }

        internal StallsBook(int schemaVersion, string contentVersion, int superior, int masterwork, IEnumerable<ArtisanStall> stalls, string? provost = null)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            SuperiorPercent = superior;
            MasterworkPercent = masterwork;
            Stalls = Frozen.List(stalls, nameof(stalls));
            Provost = provost;
        }

        /// <summary>L'échoppe <paramref name="id"/>, ou null.</summary>
        public ArtisanStall? Stall(string? id)
        {
            for (int i = 0; i < Stalls.Count; i++) if (Stalls[i].Id == id) return Stalls[i];
            return null;
        }

        /// <summary>L'échoppe qui vend <paramref name="item"/> (une pièce n'est vendue que par une échoppe), ou null.</summary>
        public ArtisanStall? SellerOf(string? item)
        {
            for (int i = 0; i < Stalls.Count; i++) if (Stalls[i].Good(item) != null) return Stalls[i];
            return null;
        }

        /// <summary>Pour cent du prix à la qualité <paramref name="quality"/>.</summary>
        public int QualityPercent(ItemQuality quality) => quality == ItemQuality.Superior ? SuperiorPercent : quality == ItemQuality.Masterwork ? MasterworkPercent : 100;
    }

    public sealed class StallsLoadResult
    {
        public ValidationReport Report { get; }
        public StallsBook? Book { get; }
        public bool IsValid => Book != null;

        internal StallsLoadResult(ValidationReport report, StallsBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>Catalogues voisins contre lesquels le catalogue des échoppes est vérifié (chacun facultatif : null, non vérifié).</summary>
    public sealed class StallsReferences
    {
        public TextCatalog? Texts { get; set; }
        public StoryBook? Story { get; set; }
        public ItemCatalog? Items { get; set; }
        public CraftingBook? Crafting { get; set; }
        public FeastBook? Feasts { get; set; }

        /// <summary>
        /// V3.24.6c : faits que le monde fait apprendre hors de l'histoire (<see cref="StoryBook.WorldFacts"/> : chantiers des lieux…) ; null : les
        /// faits d'une commande ne sont pas vérifiés.
        /// </summary>
        public IReadOnlyCollection<string>? WorldFacts { get; set; }
    }

    /// <summary>
    /// V3.24.6 : validateur unique du catalogue des échoppes (<c>kind: "stalls"</c>, version 1), au chemin précis : prix des qualités ; pour
    /// chaque échoppe, un métier connu (une échoppe par métier), une place dans une zone reliée, un loyer, un commis connu de l'histoire, au
    /// plus <see cref="MaxClerkDaily"/> pièces vendues par lui, un plafond du jour, des heures de marché, des paliers de réputation de métier
    /// (planchers croissants depuis 0, cases qui ne diminuent pas), une demande bornée, des pièces faites par le métier (recette ou récolte),
    /// chacune vendue par une seule échoppe, et des commandes (pièce de l'échoppe, qualité possible, fête et activité de fête connues).
    /// V3.24.6b (version 2 ; la version 1 est encore lue) : le prévôt du marché <c>provost</c> (facultatif), un PNJ connu de l'histoire.
    /// V3.24.6c (version 3 ; les versions 1 et 2 sont encore lues) : <c>facts</c> sur une commande, 1 à <see cref="MaxOrderFacts"/> faits que
    /// l'histoire ou le monde peut faire apprendre (<c>fact.rebuild.&lt;lieu&gt;.done</c> : une maison reconstruite).
    /// </summary>
    public static class StallsValidator
    {
        public const string Kind = "stalls";
        public const int CurrentSchemaVersion = 3;

        /// <summary>V3.24.6b : version du prévôt du marché ; V3.24.6c : version des faits d'une commande.</summary>
        public const int ProvostSince = 2, OrderFactsSince = 3;

        /// <summary>V3.24.6b : la version 1 (V3.24.6, sans prévôt : on loue à l'étal) est encore lue.</summary>
        public const int FirstSchemaVersion = 1;

        public const int MaxStalls = SavedStalls.MaxStalls, MaxGoods = 32, MaxTiers = 8, MaxOrders = 32, MaxSeasons = 4, MaxOrderFacts = 4;

        /// <summary>Bornes des valeurs (techniques).</summary>
        public const long MaxPrice = 100_000, MaxRent = 1_000_000, MaxCap = 1_000_000, MaxReward = 100_000;

        public const int MaxClerkDaily = 10, MaxWeight = 1000, MaxSaleReputation = 50, MaxVillagersReputation = 10, MaxOrderReputation = 200,
            MaxOrderCount = 20, MaxOrderDays = 28, MinQualityPercent = 100, MaxQualityPercent = 300, MinSeasonPercent = 25, MaxSeasonPercent = 300;

        /// <summary>On tient l'échoppe à 3 m près de son étal (la portée de parole).</summary>
        public static readonly Fixed HoldRange = Fixed.FromInt(3);

        private static readonly string[] SeasonIds = { "spring", "summer", "autumn", "winter" };
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex NpcId = new Regex(@"^npc(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex FestivalId = new Regex(@"^festival(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <param name="zones">Zones reliées.</param>
        /// <param name="references">Catalogues voisins (textes, histoire, objets, métiers, fêtes), chacun facultatif.</param>
        public static StallsLoadResult Validate(StallsDocument document, IReadOnlyList<ZoneDefinition> zones, StallsReferences? references = null, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            StallsReferences refs = references ?? new StallsReferences();
            ValidationReport r = report ?? new ValidationReport();
            // V3.24.6b, V3.24.6c : les versions d'avant sont encore lues.
            int version = document.SchemaVersion is int given && given >= FirstSchemaVersion && given < CurrentSchemaVersion ? given : CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new StallsLoadResult(r, null);
            if (!(document.Data is StallsData d)) { Missing(r, "$.data", "données"); return new StallsLoadResult(r, null); }
            // V3.24.6b : le prévôt du marché (version 2), un PNJ de l'histoire.
            if (d.Provost != null)
            {
                if (version < ProvostSince) r.Add("$.data.provost", ValidationCode.UnknownField, $"champ inconnu en version {version} (prévôt du marché : version {ProvostSince}).");
                else if (d.Provost.Length > 200 || !NpcId.IsMatch(d.Provost)) r.Add("$.data.provost", ValidationCode.InvalidValue, $"prévôt « {d.Provost} » mal formé : « npc.… ».");
                else if (refs.Story != null && !refs.Story.HasNpc(d.Provost)) r.Add("$.data.provost", ValidationCode.UnknownReference, $"prévôt « {d.Provost} » inconnu de l'histoire.");
            }
            var known = new HashSet<string>(zones.Select(z => z.Id), StringComparer.Ordinal);

            int superior = 0, masterwork = 0;
            if (d.Quality is null) Missing(r, "$.data.quality", "prix des qualités");
            else
            {
                superior = Percent(r, d.Quality.Superior, "$.data.quality.superior", MinQualityPercent, MaxQualityPercent);
                masterwork = Percent(r, d.Quality.Masterwork, "$.data.quality.masterwork", MinQualityPercent, MaxQualityPercent);
                if (superior > 0 && masterwork > 0 && masterwork < superior)
                    r.Add("$.data.quality.masterwork", ValidationCode.InvalidValue, "un chef-d'œuvre ne se vend pas moins qu'une pièce supérieure.");
            }

            var stalls = new List<ArtisanStall>();
            if (d.Stalls is null) Missing(r, "$.data.stalls", "échoppes");
            else if (d.Stalls.Count < 1 || d.Stalls.Count > MaxStalls) r.Add("$.data.stalls", ValidationCode.OutOfRange, $"de 1 à {MaxStalls} échoppes.");
            else
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var professions = new HashSet<string>(StringComparer.Ordinal);
                var sold = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < d.Stalls.Count; i++)
                {
                    string p = $"$.data.stalls[{i}]";
                    if (!(d.Stalls[i] is ArtisanStallData x)) { Missing(r, p, "échoppe"); continue; }
                    if (Stall(r, x, p, version, known, refs, ids, professions, sold) is ArtisanStall s) stalls.Add(s);
                }
            }

            if (!r.IsValid) return new StallsLoadResult(r, null);
            return new StallsLoadResult(r, new StallsBook(version, document.ContentVersion!, superior, masterwork, stalls, d.Provost));
        }

        private static ArtisanStall? Stall(ValidationReport r, ArtisanStallData x, string p, int version, HashSet<string> known, StallsReferences refs,
            HashSet<string> ids, HashSet<string> professions, Dictionary<string, string> sold)
        {
            int errors = r.Errors.Count;
            if (x.Id is null) Missing(r, p + ".id", "identifiant");
            else if (!SavedRebuild.IsLocalId(x.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » invalide : minuscules, chiffres et « _ », 64 caractères au plus.");
            else if (!ids.Add(x.Id)) r.Add(p + ".id", ValidationCode.DuplicateId, $"échoppe « {x.Id} » déjà donnée plus haut.");
            if (x.Profession is null) Missing(r, p + ".profession", "métier");
            else if (refs.Crafting != null && !refs.Crafting.HasProfession(x.Profession))
                r.Add(p + ".profession", ValidationCode.UnknownReference, $"métier « {x.Profession} » inconnu des métiers.");
            else if (!professions.Add(x.Profession))
                r.Add(p + ".profession", ValidationCode.DuplicateId, $"le métier « {x.Profession} » a déjà son échoppe plus haut (une échoppe par métier).");
            Text(r, refs.Texts, x.Name, p + ".name", "nom de l'échoppe");
            if (x.Zone is null) Missing(r, p + ".zone", "zone");
            else if (!known.Contains(x.Zone)) r.Add(p + ".zone", ValidationCode.UnknownReference, $"zone « {x.Zone} » inconnue (zones reliées : {string.Join(", ", known.OrderBy(z => z, StringComparer.Ordinal))}).");
            GroundVector? at = Point(r, x.At, p + ".at");
            GroundVector? facing = Direction(r, x.Facing, p + ".facing");
            long rent = Amount(r, x.Rent, p + ".rent", "loyer", 1, MaxRent);
            if (x.Clerk is null) Missing(r, p + ".clerk", "commis");
            else if (x.Clerk.Length > 200 || !NpcId.IsMatch(x.Clerk)) r.Add(p + ".clerk", ValidationCode.InvalidValue, $"commis « {x.Clerk} » mal formé : « npc.… ».");
            else if (refs.Story != null && !refs.Story.HasNpc(x.Clerk)) r.Add(p + ".clerk", ValidationCode.UnknownReference, $"commis « {x.Clerk} » inconnu de l'histoire.");
            int clerkDaily = Count(r, x.ClerkDaily, p + ".clerkDaily", "pièces du commis par jour", 0, MaxClerkDaily);
            long cap = Amount(r, x.DailyCap, p + ".dailyCap", "plafond de gains du jour", 1, MaxCap);
            int? open = Clock(r, x.Open, p + ".open", "ouverture du marché");
            int? close = Clock(r, x.Close, p + ".close", "fermeture du marché");
            if (open is int o && close is int c && c <= o) r.Add(p + ".close", ValidationCode.InvalidValue, "le marché ferme après son ouverture, le même jour.");
            int sale = 0, villagers = 0;
            if (x.Reputation is null) Missing(r, p + ".reputation", "réputation gagnée");
            else
            {
                sale = Count(r, x.Reputation.Sale, p + ".reputation.sale", "réputation de métier par pièce vendue", 0, MaxSaleReputation);
                villagers = Count(r, x.Reputation.Villagers, p + ".reputation.villagers", "réputation des villageois par jour tenu", 0, MaxVillagersReputation);
            }
            List<StallTier> tiers = Tiers(r, x.Tiers, p + ".tiers", refs.Texts);
            StallDemand? demand = Demand(r, x.Demand, p + ".demand");
            List<StallGood> goods = Goods(r, x.Goods, p + ".goods", x.Id, x.Profession, refs, sold);
            int orderPercent = Count(r, x.OrderPercent, p + ".orderPercent", "chance d'une commande par jour", 0, 100);
            List<StallOrder> orders = Orders(r, x.Orders, p + ".orders", version, goods, refs);
            if (r.Errors.Count != errors || !(at is GroundVector a) || !(facing is GroundVector f) || demand is null) return null;
            return new ArtisanStall(x.Id!, x.Profession!, x.Name!, x.Zone!, a, f, rent, x.Clerk!, clerkDaily, cap, open!.Value, close!.Value, sale, villagers,
                tiers, demand, goods, orderPercent, orders);
        }

        private static List<StallTier> Tiers(ValidationReport r, List<StallTierData?>? list, string path, TextCatalog? texts)
        {
            var tiers = new List<StallTier>();
            if (list is null) { Missing(r, path, "paliers de réputation de métier"); return tiers; }
            if (list.Count < 1 || list.Count > MaxTiers) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxTiers} paliers."); return tiers; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (!(list[i] is StallTierData t)) { Missing(r, p, "palier"); continue; }
                int errors = r.Errors.Count;
                if (t.Id is null) Missing(r, p + ".id", "identifiant");
                else if (!SavedRebuild.IsLocalId(t.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {t.Id} » invalide.");
                else if (!ids.Add(t.Id)) r.Add(p + ".id", ValidationCode.DuplicateId, $"palier « {t.Id} » déjà donné plus haut.");
                int floor = Count(r, t.Floor, p + ".floor", "plancher", 0, SavedStalls.MaxReputation);
                if (t.Floor is int fl)
                {
                    if (i == 0 && fl != 0) r.Add(p + ".floor", ValidationCode.InvalidValue, "le premier palier commence à 0.");
                    else if (i > 0 && tiers.Count == i && fl <= tiers[i - 1].Floor) r.Add(p + ".floor", ValidationCode.InvalidValue, "les planchers croissent d'un palier à l'autre.");
                }
                int slots = Count(r, t.Slots, p + ".slots", "cases de l'étal", 1, SavedStalls.MaxSlots);
                if (t.Slots is int sl && tiers.Count == i && i > 0 && sl < tiers[i - 1].Slots)
                    r.Add(p + ".slots", ValidationCode.InvalidValue, "un palier plus haut n'a jamais moins de cases.");
                Text(r, texts, t.Name, p + ".name", "nom du palier");
                if (r.Errors.Count == errors) tiers.Add(new StallTier(t.Id!, floor, slots, t.Name!));
            }
            return tiers;
        }

        private static StallDemand? Demand(ValidationReport r, StallDemandData? x, string p)
        {
            if (x is null) { Missing(r, p, "demande du jour"); return null; }
            int errors = r.Errors.Count;
            int b = Count(r, x.Base, p + ".base", "clients d'un jour ordinaire", 0, SavedStalls.MaxClients);
            int market = Count(r, x.MarketDay, p + ".marketDay", "clients de plus au grand jour de marché", 0, SavedStalls.MaxClients);
            int festival = Count(r, x.Festival, p + ".festival", "clients de plus un jour de fête", 0, SavedStalls.MaxClients);
            int max = Count(r, x.Max, p + ".max", "clients au plus", 1, SavedStalls.MaxClients);
            int rainy = Count(r, x.RainyPercent, p + ".rainyPercent", "demande d'un jour pluvieux (pour cent)", 0, 100);
            int stormy = Count(r, x.StormyPercent, p + ".stormyPercent", "demande d'un jour d'orage (pour cent)", 0, 100);
            int two = Count(r, x.TwoPercent, p + ".twoPercent", "chance qu'un client prenne deux pièces", 0, 100);
            int fallback = Count(r, x.FallbackPercent, p + ".fallbackPercent", "chance qu'un client prenne autre chose", 0, 100);
            var seasons = new Dictionary<string, int>(StringComparer.Ordinal);
            if (x.Seasons != null)
            {
                if (x.Seasons.Count < 1 || x.Seasons.Count > MaxSeasons) r.Add(p + ".seasons", ValidationCode.OutOfRange, $"de 1 à {MaxSeasons} saisons (absent : aucune).");
                else
                    foreach (KeyValuePair<string, int?> e in x.Seasons)
                    {
                        string sp = p + ".seasons." + e.Key;
                        if (!SeasonIds.Contains(e.Key)) r.Add(sp, ValidationCode.UnknownReference, $"saison « {e.Key} » inconnue : {string.Join(", ", SeasonIds)}.");
                        else if (seasons.ContainsKey(e.Key)) r.Add(sp, ValidationCode.DuplicateId, $"saison « {e.Key} » en double.");
                        else seasons[e.Key] = Percent(r, e.Value, sp, MinSeasonPercent, MaxSeasonPercent);
                    }
            }
            if (rainy < stormy && x.RainyPercent != null && x.StormyPercent != null)
                r.Add(p + ".stormyPercent", ValidationCode.InvalidValue, "il ne vient pas plus de monde sous l'orage que sous la pluie.");
            if (r.Errors.Count != errors) return null;
            return new StallDemand(b, market, festival, max, rainy, stormy, two, fallback, seasons);
        }

        private static List<StallGood> Goods(ValidationReport r, List<StallGoodData?>? list, string path, string? stall, string? profession, StallsReferences refs,
            Dictionary<string, string> sold)
        {
            var goods = new List<StallGood>();
            if (list is null) { Missing(r, path, "pièces vendues"); return goods; }
            if (list.Count < 1 || list.Count > MaxGoods) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxGoods} pièces."); return goods; }
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (!(list[i] is StallGoodData g)) { Missing(r, p, "pièce"); continue; }
                int errors = r.Errors.Count;
                if (g.Item is null) Missing(r, p + ".item", "objet");
                else if (!ItemValidator.IsItemId(g.Item)) r.Add(p + ".item", ValidationCode.InvalidValue, $"objet « {g.Item} » mal formé : « item.… ».");
                else if (refs.Items != null && !refs.Items.TryGetItem(g.Item, out _)) r.Add(p + ".item", ValidationCode.UnknownReference, $"objet « {g.Item} » absent du catalogue.");
                else if (sold.TryGetValue(g.Item, out string? other))
                    r.Add(p + ".item", ValidationCode.DuplicateId, other == stall ? $"« {g.Item} » déjà donné plus haut." : $"« {g.Item} » est déjà vendu par l'échoppe « {other} » (une pièce, une échoppe).");
                else if (refs.Crafting != null && profession != null && !MadeBy(refs.Crafting, profession, g.Item))
                    r.Add(p + ".item", ValidationCode.InvalidValue, $"« {g.Item} » n'est ni fabriqué ni récolté par le métier « {profession} » : seules les pièces de ta main se vendent à l'étal.");
                else sold[g.Item] = stall ?? string.Empty;
                long price = Amount(r, g.Price, p + ".price", "prix", 1, MaxPrice);
                int weight = Count(r, g.Weight, p + ".weight", "poids dans la demande", 1, MaxWeight);
                if (r.Errors.Count == errors) goods.Add(new StallGood(g.Item!, price, weight));
            }
            return goods;
        }

        /// <summary>L'objet sort d'une recette du métier ou s'y récolte (les seules pièces « de ta main »).</summary>
        public static bool MadeBy(CraftingBook crafting, string profession, string item) =>
            crafting.Recipes.Any(x => x.Profession == profession && x.Output.Item == item) || crafting.Nodes.Any(n => n.Profession == profession && n.Item == item);

        private static List<StallOrder> Orders(ValidationReport r, List<StallOrderData?>? list, string path, int version, List<StallGood> goods, StallsReferences refs)
        {
            var orders = new List<StallOrder>();
            if (list is null) return orders;
            if (list.Count < 1 || list.Count > MaxOrders) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxOrders} commandes (absent : aucune)."); return orders; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (!(list[i] is StallOrderData o)) { Missing(r, p, "commande"); continue; }
                int errors = r.Errors.Count;
                if (o.Id is null) Missing(r, p + ".id", "identifiant");
                else if (!SavedRebuild.IsLocalId(o.Id)) r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {o.Id} » invalide.");
                else if (!ids.Add(o.Id)) r.Add(p + ".id", ValidationCode.DuplicateId, $"commande « {o.Id} » déjà donnée plus haut.");
                Text(r, refs.Texts, o.From, p + ".from", "qui passe la commande");
                if (o.Item is null) Missing(r, p + ".item", "objet");
                else if (!goods.Any(g => g.Item == o.Item)) r.Add(p + ".item", ValidationCode.UnknownReference, $"« {o.Item} » n'est pas une pièce de cette échoppe.");
                int count = Count(r, o.Count, p + ".count", "quantité", 1, MaxOrderCount);
                ItemQuality quality = ItemQuality.Normal;
                if (o.Quality != null)
                {
                    if (o.Quality == "superior") quality = ItemQuality.Superior;
                    else r.Add(p + ".quality", ValidationCode.InvalidValue, $"qualité « {o.Quality} » : « superior » (absente : toute qualité).");
                    if (quality == ItemQuality.Superior && refs.Crafting != null && o.Item != null && !refs.Crafting.Recipes.Any(x => x.Output.Item == o.Item && x.Quality))
                        r.Add(p + ".quality", ValidationCode.InvalidValue, $"« {o.Item} » ne se fait pas en qualité supérieure (aucune recette à qualité).");
                }
                int days = Count(r, o.Days, p + ".days", "délai en jours du monde", 1, MaxOrderDays);
                long reward = Amount(r, o.Reward, p + ".reward", "récompense", 1, MaxReward);
                int reputation = Count(r, o.Reputation, p + ".reputation", "réputation de métier", 0, MaxOrderReputation);
                int weight = Count(r, o.Weight, p + ".weight", "poids parmi les commandes", 1, MaxWeight);
                if (o.Festival != null)
                {
                    if (o.Festival.Length > 200 || !FestivalId.IsMatch(o.Festival)) r.Add(p + ".festival", ValidationCode.InvalidValue, $"fête « {o.Festival} » mal formée : « festival.… ».");
                    else if (refs.Story != null && !refs.Story.HasFestival(o.Festival)) r.Add(p + ".festival", ValidationCode.UnknownReference, $"fête « {o.Festival} » inconnue de l'histoire.");
                    else if (refs.Feasts != null && refs.Feasts.Of(o.Festival) is null)
                        r.Add(p + ".festival", ValidationCode.UnknownReference, $"« {o.Festival} » n'est pas une des fêtes d'Orsédia (une commande de fête se compte par édition).");
                }
                if (o.Activity != null)
                {
                    if (o.Festival is null) r.Add(p + ".activity", ValidationCode.InvalidValue, "une activité de fête demande sa fête (festival).");
                    else if (!SavedRebuild.IsLocalId(o.Activity)) r.Add(p + ".activity", ValidationCode.InvalidValue, $"activité « {o.Activity} » invalide.");
                    else if (refs.Feasts != null && refs.Feasts.Of(o.Festival)?.Activity(o.Activity) is null)
                        r.Add(p + ".activity", ValidationCode.UnknownReference, $"activité « {o.Activity} » inconnue de la fête « {o.Festival} ».");
                }
                var seasons = new List<string>();
                if (o.Seasons != null)
                {
                    if (o.Seasons.Count < 1 || o.Seasons.Count > MaxSeasons) r.Add(p + ".seasons", ValidationCode.OutOfRange, $"de 1 à {MaxSeasons} saisons (absent : toutes).");
                    else
                        for (int k = 0; k < o.Seasons.Count; k++)
                        {
                            string? s = o.Seasons[k];
                            if (s is null || !SeasonIds.Contains(s)) r.Add($"{p}.seasons[{k}]", ValidationCode.UnknownReference, $"saison « {s} » inconnue : {string.Join(", ", SeasonIds)}.");
                            else if (seasons.Contains(s)) r.Add($"{p}.seasons[{k}]", ValidationCode.DuplicateId, $"saison « {s} » en double.");
                            else seasons.Add(s);
                        }
                }
                List<string> facts = OrderFacts(r, o.Facts, p + ".facts", version, refs);
                if (r.Errors.Count == errors)
                    orders.Add(new StallOrder(o.Id!, o.From!, o.Item!, count, quality, days, reward, reputation, weight, o.Festival, o.Activity, seasons, facts));
            }
            return orders;
        }

        /// <summary>V3.24.6c (version 3) : faits voulus par une commande, bien formés, sans doublon, que l'histoire ou le monde peut faire apprendre.</summary>
        private static List<string> OrderFacts(ValidationReport r, List<string?>? list, string path, int version, StallsReferences refs)
        {
            var facts = new List<string>();
            if (list is null) return facts;
            if (version < OrderFactsSince) { r.Add(path, ValidationCode.UnknownField, $"champ inconnu en version {version} (faits d'une commande : version {OrderFactsSince})."); return facts; }
            if (list.Count < 1 || list.Count > MaxOrderFacts) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxOrderFacts} faits (absent : aucun)."); return facts; }
            for (int i = 0; i < list.Count; i++)
            {
                string? f = list[i];
                if (!StoryValidator.IsFactId(f)) r.Add($"{path}[{i}]", ValidationCode.InvalidValue, $"fait « {f} » mal formé : « fact.… ».");
                else if (facts.Contains(f!)) r.Add($"{path}[{i}]", ValidationCode.DuplicateId, $"fait « {f} » en double.");
                else if (refs.WorldFacts != null && !refs.WorldFacts.Contains(f!) && refs.Story?.CanLearn(f) != true)
                    r.Add($"{path}[{i}]", ValidationCode.UnknownReference, $"fait « {f} » que rien ne fait apprendre : la commande ne s'offrirait jamais.");
                else facts.Add(f!);
            }
            return facts;
        }

        private static int Count(ValidationReport r, int? value, string path, string what, int min, int max)
        {
            if (value is null) { Missing(r, path, what); return 0; }
            if (value < min || value > max) { r.Add(path, ValidationCode.OutOfRange, $"{what} : de {min} à {max}."); return 0; }
            return value.Value;
        }

        private static int Percent(ValidationReport r, int? value, string path, int min, int max) => Count(r, value, path, "pour cent", min, max);

        private static long Amount(ValidationReport r, long? value, string path, string what, long min, long max)
        {
            if (value is null) { Missing(r, path, what); return 0; }
            if (value < min || value > max) { r.Add(path, ValidationCode.OutOfRange, $"{what} : de {min} à {max} cuivre."); return 0; }
            return value.Value;
        }

        private static int? Clock(ValidationReport r, string? at, string path, string what)
        {
            if (at is null) { Missing(r, path, what); return null; }
            if (!(ShopRules.MinuteOf(at) is int minute)) { r.Add(path, ValidationCode.InvalidValue, $"heure « {at} » mal formée : « HH:MM »."); return null; }
            return minute;
        }

        private static GroundVector? Point(ValidationReport r, PointData? point, string path)
        {
            if (point is null) { Missing(r, path, "place [x, z]"); return null; }
            if (point.X is null || point.Z is null) { Missing(r, path, "[x, z]"); return null; }
            Fixed max = SpaceLimits.MaxCoordinate;
            if (point.X.Value > max || point.X.Value < -max || point.Z.Value > max || point.Z.Value < -max)
            { r.Add(path, ValidationCode.OutOfRange, $"coordonnées hors de ±{SpaceLimits.MaxCoordinateMeters} m."); return null; }
            return new GroundVector(point.X.Value, point.Z.Value);
        }

        private static GroundVector? Direction(ValidationReport r, PointData? point, string path)
        {
            if (point is null) { Missing(r, path, "sens [x, z]"); return null; }
            if (point.X is null || point.Z is null) { Missing(r, path, "[x, z]"); return null; }
            if (point.X.Value > Fixed.One || point.X.Value < -Fixed.One || point.Z.Value > Fixed.One || point.Z.Value < -Fixed.One
                || (point.X.Value == Fixed.Zero && point.Z.Value == Fixed.Zero))
            { r.Add(path, ValidationCode.OutOfRange, "sens : composantes dans [−1, 1], pas toutes deux nulles."); return null; }
            return new GroundVector(point.X.Value, point.Z.Value);
        }

        private static void Text(ValidationReport r, TextCatalog? texts, string? key, string path, string what)
        {
            if (key is null) { Missing(r, path, what); return; }
            if (key.Length > 200 || !TextKey.IsMatch(key)) { r.Add(path, ValidationCode.InvalidValue, $"clé de texte « {key} » mal formée : « text.… »."); return; }
            if (texts != null && !texts.Has(key)) r.Add(path, ValidationCode.UnknownReference, $"texte « {key} » absent des textes.");
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
