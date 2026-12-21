using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using EdS.Data.Scenarios;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.Data.Seasons
{
    // --- Documents (avant validation) ------------------------------------------------------------------

    /// <summary>Saisons : contenu qui dépend de la saison, tel que lu (<c>kind: "seasons"</c>, <c>data/v0/world/seasons.json</c>).</summary>
    public sealed class SeasonDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public SeasonData? Data { get; set; }
    }

    public sealed class SeasonData
    {
        public MistEchoesData? MistEchoes { get; set; }
        public List<SeasonPassageData?>? Passages { get; set; }
        public List<SeasonLockData?>? Locks { get; set; }

        /// <summary>Schéma 2 (V2.44.2) : états de la vigne et vendanges ; obligatoire en version 2, refusé en version 1.</summary>
        public VineData? Vine { get; set; }

        /// <summary>Schéma 2 (V2.44.2) : neige au sol (plaine et col) ; obligatoire en version 2, refusé en version 1.</summary>
        public SnowData? Snow { get; set; }

        /// <summary>Schéma 2 (V2.44.2) : créatures de saison (populations de la zone) ; obligatoire en version 2, refusé en version 1.</summary>
        public List<SeasonCreatureData?>? Creatures { get; set; }

        /// <summary>
        /// Schéma 4 (V3.24.5, décision de Damien du 19 décembre 2026 : « une météo qui compte ») : crue des gués au printemps ; obligatoire en
        /// version 4, refusé avant.
        /// </summary>
        public FloodData? Flood { get; set; }
    }

    /// <summary>V3.24.5 (schéma 4) : crue des gués, telle que lue.</summary>
    public sealed class FloodData
    {
        public AnnualDateData? From { get; set; }
        public AnnualDateData? To { get; set; }
        public List<string?>? Passages { get; set; }
        public int? RainDays { get; set; }
        public int? RainNeeded { get; set; }
        public Fixed? WarnMeters { get; set; }
        public List<FloodWreckData?>? Wrecks { get; set; }
    }

    /// <summary>V3.24.5 (schéma 4) : une épave laissée sur la berge par la crue, telle que lue.</summary>
    public sealed class FloodWreckData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public PointData? At { get; set; }
        public int? Days { get; set; }
        public long? Xp { get; set; }
        public long? Money { get; set; }
        public List<RewardData?>? Items { get; set; }
    }

    public sealed class SeasonCreatureData
    {
        public string? Creature { get; set; }
        public List<string?>? Seasons { get; set; }
    }

    /// <summary>Jour de l'année (mois, jour), sans année.</summary>
    public sealed class AnnualDateData
    {
        public int? Month { get; set; }
        public int? Day { get; set; }
    }

    public sealed class VineData
    {
        public AnnualDateData? Green { get; set; }
        public AnnualDateData? Ripe { get; set; }
        public AnnualDateData? Harvested { get; set; }
        public string? Rows { get; set; }
        public List<string?>? Nodes { get; set; }
    }

    public sealed class SnowSpanData
    {
        public AnnualDateData? From { get; set; }
        public AnnualDateData? To { get; set; }
    }

    public sealed class SnowPassData
    {
        public AnnualDateData? From { get; set; }
        public AnnualDateData? To { get; set; }
        public Fixed? Altitude { get; set; }
        public List<string?>? Places { get; set; }
    }

    public sealed class SnowData
    {
        public SnowSpanData? Lowland { get; set; }
        public SnowPassData? Pass { get; set; }
    }

    public sealed class MistEchoesData
    {
        /// <summary>Taux de présence d'un Écho dans la brume, par saison (clé : identifiant de saison).</summary>
        public Dictionary<string, Fixed?>? Presence { get; set; }

        public int? MaxPerVolume { get; set; }

        /// <summary>
        /// Schéma 3 (V3.23.26, décision de Damien du 19 décembre 2026 : « Vallons au max », les Échos de la brume dans le jeu) : volumes de
        /// brume, chacun dans un lieu de la zone, avec ses Échos (populations de la zone, au plus <see cref="MaxPerVolume"/>) ; obligatoire
        /// en version 3, refusé avant.
        /// </summary>
        public List<MistVolumeData?>? Volumes { get; set; }
    }

    /// <summary>V3.23.26 (schéma 3) : un volume de brume tel que lu.</summary>
    public sealed class MistVolumeData
    {
        public string? Id { get; set; }
        public string? Place { get; set; }
        public List<string?>? Creatures { get; set; }
    }

    public sealed class SeasonPassageData
    {
        public string? Id { get; set; }
        public string? Requires { get; set; }
    }

    public sealed class SeasonLockData
    {
        public string? Id { get; set; }
        public string? Passage { get; set; }

        /// <summary>Point d'accroche dans la zone ; absent tant que le lieu n'existe pas sur la carte.</summary>
        public PointData? Anchor { get; set; }
    }

    // --- Modèle validé ---------------------------------------------------------------------------------

    /// <summary>Saisons : condition d'ouverture d'un passage saisonnier.</summary>
    public enum PassageCondition
    {
        /// <summary>Ouvert seulement quand la glace du lac est praticable (<see cref="IcePhase.Walkable"/>).</summary>
        Ice = 0,
    }

    /// <summary>
    /// V3.23.26 (schéma 3) : un volume de brume validé : son lieu de la zone et ses Échos (populations de la famille « echo », par la brume
    /// seulement, placées dans le lieu ; au plus <see cref="SeasonBook.MaxEchoesPerVolume"/>).
    /// </summary>
    public sealed class MistVolume
    {
        public string Id { get; }
        public string Place { get; }
        public IReadOnlyList<string> Creatures { get; }

        internal MistVolume(string id, string place, IEnumerable<string> creatures)
        {
            Id = id;
            Place = place;
            Creatures = Frozen.List(creatures, nameof(creatures));
        }
    }

    /// <summary>
    /// V3.24.5 (schéma 4, décision de Damien du 19 décembre 2026 : le gué en crue est coupé quelques jours au printemps, <b>jamais le
    /// chemin</b> : le pont et le voyage rapide restent ouverts, aucune quête n'est bloquée) : la crue des gués. Un jour du monde est en crue
    /// quand sa date réelle (fournie par l'hôte) est dans <see cref="Span"/> et que la pluie des <see cref="RainDays"/> jours du monde d'avant
    /// (<c>EdS.World.FloodRules.RainOf</c> : un point par tranche de pluie fine, deux par averse, trois par orage) atteint
    /// <see cref="RainNeeded"/>. En crue, les passages <see cref="Passages"/> (les gués) se ferment comme un passage de saison ; le reste ne
    /// change pas. Le lendemain de la dernière journée de crue, ses <see cref="Wrecks"/> attendent sur la berge. Valeurs proposées par Claude.
    /// </summary>
    public sealed class SeasonFlood
    {
        public AnnualSpan Span { get; }
        public IReadOnlyList<string> Passages { get; }
        public int RainDays { get; }
        public int RainNeeded { get; }

        /// <summary>Distance (m) au gué en crue sous laquelle le jeu le dit (« Le gué est en crue : prends le pont »).</summary>
        public Fixed WarnMeters { get; }

        public IReadOnlyList<FloodWreck> Wrecks { get; }

        internal SeasonFlood(AnnualSpan span, IEnumerable<string> passages, int rainDays, int rainNeeded, Fixed warnMeters, IEnumerable<FloodWreck> wrecks)
        {
            Span = span;
            Passages = Frozen.List(passages, nameof(passages));
            RainDays = rainDays;
            RainNeeded = rainNeeded;
            WarnMeters = warnMeters;
            Wrecks = Frozen.List(wrecks, nameof(wrecks));
        }
    }

    /// <summary>
    /// V3.24.5 (schéma 4) : une épave que la crue laisse sur la berge : là pendant <see cref="Days"/> jours du monde après la crue, fouillée
    /// une fois par crue (clé au registre du monde), avec sa récompense (expérience, cuivre, objets).
    /// </summary>
    public sealed class FloodWreck
    {
        public string Id { get; }

        /// <summary>Nom affiché (clé de texte).</summary>
        public string Name { get; }

        public GroundVector At { get; }
        public int Days { get; }
        public long Xp { get; }
        public long Money { get; }
        public IReadOnlyList<(string Item, int Count)> Items { get; }

        internal FloodWreck(string id, string name, GroundVector at, int days, long xp, long money, IEnumerable<(string, int)> items)
        {
            Id = id;
            Name = name;
            At = at;
            Days = days;
            Xp = xp;
            Money = money;
            Items = Frozen.List(items, nameof(items));
        }
    }

    /// <summary>Saisons : passage saisonnier (le passage du lac gelé).</summary>
    public sealed class SeasonalPassage
    {
        public string Id { get; }
        public PassageCondition Requires { get; }

        internal SeasonalPassage(string id, PassageCondition requires)
        {
            Id = id;
            Requires = requires;
        }

        /// <summary>Ouvert avec la glace <paramref name="ice"/> (glace inconnue, date non fournie : fermé).</summary>
        public bool IsOpen(IcePhase? ice) => Requires == PassageCondition.Ice && ice == IcePhase.Walkable;
    }

    /// <summary>
    /// Saisons : verrou d'un lieu qui ne s'atteint que par un passage saisonnier (l'île secrète). <see cref="Anchor"/> est son point
    /// d'accroche dans la zone ; null tant que le lieu n'existe pas encore sur la carte (le verrou est prêt, le lieu viendra).
    /// </summary>
    public sealed class SeasonalLock
    {
        public string Id { get; }
        public string Passage { get; }
        public GroundVector? Anchor { get; }

        internal SeasonalLock(string id, string passage, GroundVector? anchor)
        {
            Id = id;
            Passage = passage;
            Anchor = anchor;
        }
    }

    /// <summary>Schéma 2 (V2.44.2) : jour de l'année (mois, jour), valable chaque année (pas de 29 février).</summary>
    public readonly struct AnnualDate : IEquatable<AnnualDate>, IComparable<AnnualDate>
    {
        public int Month { get; }
        public int Day { get; }

        internal AnnualDate(int month, int day)
        {
            Month = month;
            Day = day;
        }

        /// <summary>Le jour existe chaque année (mois 1 à 12, jour dans le mois d'une année ordinaire).</summary>
        public static bool IsValid(int month, int day) => month >= 1 && month <= 12 && day >= 1 && day <= CivilDate.DaysInMonth(2001, month);

        /// <summary>Rang du jour (mois, jour) dans l'année, pour comparer.</summary>
        public static int Ordinal(int month, int day) => month * 32 + day;

        /// <summary>Rang du jour de <paramref name="date"/> dans l'année ; le 29 février compte comme le 28 (même neige, même vigne).</summary>
        public static int OrdinalOf(CivilDate date) => Ordinal(date.Month, date.Month == 2 && date.Day == 29 ? 28 : date.Day);

        internal int Ordinal() => Ordinal(Month, Day);

        public int CompareTo(AnnualDate other) => Ordinal().CompareTo(other.Ordinal());
        public bool Equals(AnnualDate other) => Month == other.Month && Day == other.Day;
        public override bool Equals(object? obj) => obj is AnnualDate d && Equals(d);
        public override int GetHashCode() => Ordinal();
        public override string ToString() => $"{Day:00}/{Month:00}";
    }

    /// <summary>Schéma 2 (V2.44.2) : période de l'année, bornes comprises ; elle peut passer le 1er janvier (du 15 décembre au 28 février).</summary>
    public readonly struct AnnualSpan
    {
        public AnnualDate From { get; }
        public AnnualDate To { get; }

        internal AnnualSpan(AnnualDate from, AnnualDate to)
        {
            From = from;
            To = to;
        }

        public bool Contains(CivilDate date)
        {
            int d = AnnualDate.OrdinalOf(date), f = From.Ordinal(), t = To.Ordinal();
            return f <= t ? d >= f && d <= t : d >= f || d <= t;
        }
    }

    /// <summary>Schéma 2 (V2.44.2, décision de Damien du 20 novembre 2026) : état de la vigne (rangs du château).</summary>
    public enum VineState
    {
        /// <summary>Feuilles vertes, grappes vertes : rien à cueillir.</summary>
        Green = 0,

        /// <summary>Raisin mûr : c'est la saison des vendanges (septembre), les nœuds de la vigne se récoltent.</summary>
        Ripe = 1,

        /// <summary>Vendangé : grappes cueillies, puis vigne nue en hiver, jusqu'au retour du vert.</summary>
        Harvested = 2,
    }

    /// <summary>
    /// Schéma 2 (V2.44.2) : la vigne : verte de <see cref="Green"/> à la veille de <see cref="Ripe"/>, mûre jusqu'à la veille de
    /// <see cref="Harvested"/>, vendangée ensuite jusqu'à la veille de <see cref="Green"/> de l'année suivante. Ses nœuds de récolte
    /// (<see cref="Nodes"/>, dans les métiers) ne se récoltent que vigne mûre. <see cref="Rows"/> : début de l'identifiant des obstacles
    /// des rangs de vigne dans le scénario de la zone (affichage des trois états).
    /// </summary>
    public sealed class SeasonVine
    {
        public AnnualDate Green { get; }
        public AnnualDate Ripe { get; }
        public AnnualDate Harvested { get; }
        public string Rows { get; }
        public IReadOnlyList<string> Nodes { get; }

        internal SeasonVine(AnnualDate green, AnnualDate ripe, AnnualDate harvested, string rows, IEnumerable<string> nodes)
        {
            Green = green;
            Ripe = ripe;
            Harvested = harvested;
            Rows = rows;
            Nodes = Frozen.List(nodes, nameof(nodes));
        }

        public VineState StateOn(CivilDate date)
        {
            int d = AnnualDate.OrdinalOf(date);
            if (d < Green.Ordinal() || d >= Harvested.Ordinal()) return VineState.Harvested;
            return d >= Ripe.Ordinal() ? VineState.Ripe : VineState.Green;
        }
    }

    /// <summary>
    /// Schéma 2 (V2.44.2, décision de Damien du 20 novembre 2026) : neige au sol. En plaine pendant <see cref="Lowland"/> ; au col (lieux
    /// <see cref="PassPlaces"/> de la zone) pendant <see cref="Pass"/>, plus longue. <see cref="PassAltitude"/> (mètres) : la limite de la neige
    /// du col pour l'affichage (relief), le cœur ne connaît que les lieux. Hors des chemins, la neige ralentit la marche (hors combat).
    /// </summary>
    public sealed class SeasonSnow
    {
        public AnnualSpan Lowland { get; }
        public AnnualSpan Pass { get; }
        public Fixed PassAltitude { get; }
        public IReadOnlyList<Place> PassPlaces { get; }

        internal SeasonSnow(AnnualSpan lowland, AnnualSpan pass, Fixed altitude, IEnumerable<Place> places)
        {
            Lowland = lowland;
            Pass = pass;
            PassAltitude = altitude;
            PassPlaces = Frozen.List(places, nameof(places));
        }

        /// <summary>Le sol est enneigé en <paramref name="at"/> le jour <paramref name="date"/> (plaine, ou col dans ses lieux).</summary>
        public bool At(CivilDate date, GroundVector at)
        {
            if (Lowland.Contains(date)) return true;
            if (!Pass.Contains(date)) return false;
            foreach (Place p in PassPlaces)
                if (at.X >= p.Min.X && at.X <= p.Max.X && at.Z >= p.Min.Z && at.Z <= p.Max.Z) return true;
            return false;
        }

        /// <summary>
        /// <paramref name="at"/> est sur un chemin de la zone : à au plus une demi-largeur de l'axe d'une route (<see cref="Road"/>), bord
        /// compris. Calcul exact en entiers (unités brutes de <see cref="Fixed"/>).
        /// </summary>
        public static bool OnRoad(IReadOnlyList<Road> roads, GroundVector at)
        {
            if (roads is null) throw new ArgumentNullException(nameof(roads));
            long px = at.X.Raw, pz = at.Z.Raw;
            foreach (Road road in roads)
            {
                long half = road.Width.Raw / 2;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                    if (WithinSegment(px, pz, road.Points[i], road.Points[i + 1], half)) return true;
                if (road.Points.Count == 1 && WithinSegment(px, pz, road.Points[0], road.Points[0], half)) return true;
            }
            return false;
        }

        /// <summary>
        /// Revue Codex de la PR #229 : <paramref name="px"/>, <paramref name="pz"/> est à au plus <paramref name="half"/> du segment, calcul exact
        /// en entiers vérifiés. Écarts et produits (bornés par les coordonnées de ±4 096 m) tiennent dans un <c>long</c> ; seul le test à la
        /// droite (cross² ≤ half² × len, jusqu'à 10³² environ) passe par <see cref="BigInteger"/>, sans division ni arrondi.
        /// </summary>
        private static bool WithinSegment(long px, long pz, GroundVector a, GroundVector b, long half)
        {
            checked
            {
                long ax = a.X.Raw, az = a.Z.Raw, dx = b.X.Raw - ax, dz = b.Z.Raw - az, wx = px - ax, wz = pz - az;
                long limit = half * half;
                long len = dx * dx + dz * dz, dot = wx * dx + wz * dz;
                if (len == 0 || dot <= 0) return wx * wx + wz * wz <= limit;
                if (dot >= len)
                {
                    long ex = px - b.X.Raw, ez = pz - b.Z.Raw;
                    return ex * ex + ez * ez <= limit;
                }
                // Distance au carré à la droite : cross² / len ≤ half²  ⇔  cross² ≤ half² × len (len > 0).
                long cross = wx * dz - wz * dx;
                return BigInteger.Multiply(cross, cross) <= BigInteger.Multiply(limit, len);
            }
        }
    }

    /// <summary>
    /// Saisons : contenu saisonnier validé, immuable : taux de présence des Échos dans la brume par saison, passages et verrous saisonniers
    /// (les nœuds de récolte de saison sont dans les métiers, version 4). Les questions prennent la glace du moment, null si l'hôte n'a pas
    /// fourni de date : alors rien de saisonnier n'est ouvert (option prudente).
    /// </summary>
    public sealed class SeasonBook
    {
        private readonly Fixed[] _presence;

        public int SchemaVersion { get; }
        public string ContentVersion { get; }

        /// <summary>Échos au plus dans un même volume de brume.</summary>
        public int MaxEchoesPerVolume { get; }

        public IReadOnlyList<SeasonalPassage> Passages { get; }
        public IReadOnlyList<SeasonalLock> Locks { get; }

        /// <summary>
        /// Relecture indépendante de la PR #229 : zone contre laquelle ce contenu a été validé (lieux du col, routes, créatures) ; la neige ne
        /// s'applique que dans elle.
        /// </summary>
        public string ZoneId { get; }

        /// <summary>Schéma 2 : la vigne ; null en version 1.</summary>
        public SeasonVine? Vine { get; }

        /// <summary>Schéma 2 : la neige au sol ; null en version 1 (jamais de neige).</summary>
        public SeasonSnow? Snow { get; }

        /// <summary>Schéma 2 : saisons des créatures de saison, par population de la zone (vide en version 1).</summary>
        public IReadOnlyDictionary<string, PopulationSeasons> CreatureSeasons { get; }

        /// <summary>
        /// Schéma 3 (V3.23.26) : volumes de brume et leurs Échos (vide avant la version 3). <see cref="ApplyTo"/> marque leurs populations
        /// (<see cref="Population.MistEcho"/>) : elles ne viennent que par la brume, quand le tirage du jour les fait venir.
        /// </summary>
        public IReadOnlyList<MistVolume> MistVolumes { get; }

        /// <summary>V3.24.5 (schéma 4) : la crue des gués ; null avant la version 4 (jamais de crue).</summary>
        public SeasonFlood? Flood { get; }

        /// <summary>V3.24.5 : <paramref name="passage"/> est un gué que la crue coupe (schéma 4).</summary>
        public bool FloodsPassage(string passage) => Flood != null && Flood.Passages.Contains(passage);

        /// <summary>V3.23.26 : <see cref="ApplyTo"/> change la zone (créatures de saison ou Échos de la brume).</summary>
        public bool ChangesZone => CreatureSeasons.Count > 0 || MistVolumes.Count > 0;

        /// <summary>
        /// Schéma 2 (V2.44.2, décision de Damien du 20 novembre 2026 : les ours hibernent, plus de loups l'hiver) : la zone
        /// <paramref name="zone"/> (celle contre laquelle ce contenu a été validé) dont les créatures de saison ne sont là qu'en leurs saisons.
        /// </summary>
        /// <exception cref="ArgumentException">Une créature de saison n'est pas une population de cette zone.</exception>
        public ZoneDefinition ApplyTo(ZoneDefinition zone)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (zone.Id != ZoneId) throw new ArgumentException($"Contenu saisonnier validé pour la zone {ZoneId}, pas pour {zone.Id}.", nameof(zone));
            if (!ChangesZone) return zone;
            foreach (string creature in CreatureSeasons.Keys)
                if (!zone.Populations.Any(p => p.Creature == creature))
                    throw new ArgumentException($"Créature de saison « {creature} » absente des populations de la zone {zone.Id}.", nameof(zone));
            var echoes = new Dictionary<string, MistEchoSpawn>(StringComparer.Ordinal);
            foreach (MistVolume v in MistVolumes)
                for (int i = 0; i < v.Creatures.Count; i++)
                {
                    if (!zone.Populations.Any(p => p.Creature == v.Creatures[i]))
                        throw new ArgumentException($"Écho de la brume « {v.Creatures[i]} » absent des populations de la zone {zone.Id}.", nameof(zone));
                    echoes[v.Creatures[i]] = new MistEchoSpawn(v.Id, i);
                }
            ZoneDefinition seasonal = CreatureSeasons.Count > 0 ? zone.WithSeasons(CreatureSeasons) : zone;
            return echoes.Count > 0 ? seasonal.WithMistEchoes(echoes) : seasonal;
        }
        internal SeasonBook(int schemaVersion, string contentVersion, Fixed[] presence, int maxPerVolume, IEnumerable<SeasonalPassage> passages,
            IEnumerable<SeasonalLock> locks, SeasonVine? vine = null, SeasonSnow? snow = null, IReadOnlyDictionary<string, PopulationSeasons>? creatures = null,
            string zoneId = "", IEnumerable<MistVolume>? volumes = null, SeasonFlood? flood = null)
        {
            Flood = flood;
            ZoneId = zoneId;
            MistVolumes = Frozen.List(volumes ?? Array.Empty<MistVolume>(), nameof(volumes));
            CreatureSeasons = Frozen.Dictionary(creatures ?? new Dictionary<string, PopulationSeasons>(), nameof(creatures));
            Vine = vine;
            Snow = snow;
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            _presence = (Fixed[])presence.Clone();
            MaxEchoesPerVolume = maxPerVolume;
            Passages = Frozen.List(passages, nameof(passages));
            Locks = Frozen.List(locks, nameof(locks));
        }

        /// <summary>Taux de présence d'un Écho dans la brume pendant la saison <paramref name="season"/> (de 0 à <see cref="SeasonValidator.MaxEchoPresence"/>).</summary>
        public Fixed MistEchoPresence(Season season) => _presence[(int)season];

        public SeasonalPassage Passage(string id) =>
            Passages.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException($"Passage saisonnier « {id} » inconnu.", nameof(id));

        public SeasonalLock Lock(string id) =>
            Locks.FirstOrDefault(l => l.Id == id) ?? throw new ArgumentException($"Verrou saisonnier « {id} » inconnu.", nameof(id));

        /// <summary>Schéma 2 : état de la vigne le jour <paramref name="date"/>, ou null (version 1, ou date non fournie).</summary>
        public VineState? VineOn(CivilDate? date) => Vine != null && date is CivilDate d ? Vine.StateOn(d) : (VineState?)null;

        /// <summary>Schéma 2 : <paramref name="node"/> est un nœud de la vigne (récolte seulement vigne mûre).</summary>
        public bool IsVineNode(string node) => Vine != null && Vine.Nodes.Contains(node);

        /// <summary>Schéma 2 : le sol est enneigé en <paramref name="at"/> le jour <paramref name="date"/> (faux sans date ou en version 1).</summary>
        public bool SnowAt(CivilDate? date, GroundVector at) => Snow != null && date is CivilDate d && Snow.At(d, at);

        /// <summary>Le verrou s'ouvre quand son passage est ouvert.</summary>
        public bool LockOpen(string id, IcePhase? ice) => Passage(Lock(id).Passage).IsOpen(ice);
    }

    public sealed class SeasonLoadResult
    {
        public ValidationReport Report { get; }
        public SeasonBook? Book { get; }
        public bool IsValid => Book != null;

        internal SeasonLoadResult(ValidationReport report, SeasonBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// Saisons : validateur unique du contenu saisonnier (<c>kind: "seasons"</c>), contre la zone (points d'accroche dans l'aire
    /// praticable) : présence des Échos dans la
    /// brume donnée pour les quatre saisons, dans [0, <see cref="MaxEchoPresence"/>], plus forte en automne que dans toute autre saison
    /// (décision de Damien du 14 novembre 2026) ; passages d'identifiants uniques, à condition connue (<c>ice</c>) ; verrous liés à un passage
    /// connu.
    /// </summary>
    public static class SeasonValidator
    {
        public const string Kind = "seasons";

        /// <summary>
        /// Version 1 (saisons, 15 novembre 2026) : <c>mistEchoes</c>, <c>passages</c>, <c>locks</c> (les nœuds de saison sont dans les métiers,
        /// version 4). Version 2 (V2.44.2, décisions de Damien du 20 novembre 2026) : <c>vine</c> (états de la vigne, rangs, nœuds des
        /// vendanges) et <c>snow</c> (neige en plaine et au col : dates, lieux, altitude) obligatoires. Version 3 (V3.23.26, décision de
        /// Damien du 19 décembre 2026 : les Échos de la brume dans le jeu) : <c>mistEchoes.volumes</c> obligatoire (volumes de brume et leurs
        /// Échos). Les versions 1 et 2 sont encore lues (sans volume : aucun Écho de la brume ne vient). Version 4 (V3.24.5, décision de
        /// Damien du 19 décembre 2026 : « une météo qui compte ») : <c>flood</c> obligatoire (crue des gués au printemps, épaves sur les
        /// berges) ; la version 3 est encore lue (sans crue).
        /// </summary>
        public const int CurrentSchemaVersion = 4;
        public const int Schema1 = 1, Schema2 = 2, Schema3 = 3;

        /// <summary>V3.24.5 : gués d'une crue, épaves, objets d'une épave, jours de pluie comptés et jours d'une épave, au plus.</summary>
        public const int MaxFloodPassages = 4, MaxWrecks = 8, MaxWreckItems = 4, MaxRainDays = 7, MaxWreckDays = 7;

        /// <summary>V3.24.5 : expérience d'une épave, au plus.</summary>
        public const long MaxWreckXp = 10_000;

        /// <summary>V3.24.5 : distance d'avertissement d'un gué en crue, au plus (m).</summary>
        public static readonly Fixed MaxWarnMeters = Fixed.FromInt(100);
        public const int MaxPassages = 16, MaxLocks = 16, MinPerVolume = 1, MaxPerVolume = 8, MaxVineNodes = 16, MaxPassPlaces = 8, MaxCreatures = 64;

        /// <summary>V3.23.26 : volumes de brume au plus.</summary>
        public const int MaxVolumes = 16;

        /// <summary>Altitude de la limite de la neige au col, au plus (mètres).</summary>
        public static readonly Fixed MaxPassAltitude = Fixed.FromInt(500);

        /// <summary>Taux de présence d'un Écho dans la brume, au plus (borne de sûreté : une chance sur deux à chaque essai).</summary>
        public static readonly Fixed MaxEchoPresence = Fixed.FromRatio(1, 2);

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        public static bool IsLocalId(string? id) => id != null && id.Length <= 64 && LocalId.IsMatch(id);

        /// <param name="crafting">
        /// Revue Codex de la PR #229 : catalogue des métiers ; avec lui, chaque nœud de la vigne doit en être un nœud de récolte de saison
        /// (sinon refusé au chemin <c>$.data.vine.nodes[i]</c> : une faute de frappe laisserait le vrai nœud ouvert toute la saison). Null :
        /// contrôle croisé non fait (tests du seul contenu saisonnier).
        /// </param>
        /// <param name="items">V3.24.5 : catalogue des objets, pour les objets des épaves de la crue (null : objets non vérifiés, tests du seul
        /// contenu saisonnier).</param>
        public static SeasonLoadResult Validate(SeasonDocument document, ZoneDefinition zone, ValidationReport? report = null,
            EdS.Data.Crafting.CraftingBook? crafting = null, EdS.Data.Items.ItemCatalog? items = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            ValidationReport r = report ?? new ValidationReport();
            // Les versions 1 et 2 sont encore lues (V3.23.26) ; la version 3 aussi (V3.24.5).
            int expected = document.SchemaVersion == Schema1 || document.SchemaVersion == Schema2 || document.SchemaVersion == Schema3
                ? document.SchemaVersion.Value : CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, expected, r))
                return new SeasonLoadResult(r, null);
            SeasonData? d = document.Data;
            if (d is null) { Missing(r, "$.data", "mistEchoes, passages, locks"); return new SeasonLoadResult(r, null); }

            var presence = new Fixed[4];
            int perVolume = 0;
            const string mp = "$.data.mistEchoes";
            if (d.MistEchoes is null) Missing(r, mp, "Échos dans la brume : presence, maxPerVolume");
            else
            {
                MistEchoesData m = d.MistEchoes;
                bool all = true;
                if (m.Presence is null) { Missing(r, mp + ".presence", "taux de présence par saison"); all = false; }
                else
                {
                    foreach (string key in m.Presence.Keys.OrderBy(k => k, StringComparer.Ordinal))
                        if (SeasonCalendar.Parse(key) is null)
                        { r.Add($"{mp}.presence.{key}", ValidationCode.UnknownReference, $"saison inconnue « {key} » ; possibles : spring, summer, autumn, winter."); all = false; }
                    foreach (Season s in new[] { Season.Spring, Season.Summer, Season.Autumn, Season.Winter })
                    {
                        string id = SeasonCalendar.Id(s), sp = $"{mp}.presence.{id}";
                        if (!m.Presence.TryGetValue(id, out Fixed? v) || v is null) { Missing(r, sp, "taux de présence de la saison"); all = false; }
                        else if (v.Value < Fixed.Zero || v.Value > MaxEchoPresence)
                        { r.Add(sp, ValidationCode.OutOfRange, $"taux de présence hors de [0, {MaxEchoPresence}]."); all = false; }
                        else presence[(int)s] = v.Value;
                    }
                    if (all)
                        foreach (Season s in new[] { Season.Spring, Season.Summer, Season.Winter })
                            if (presence[(int)Season.Autumn] <= presence[(int)s])
                            {
                                r.Add($"{mp}.presence.autumn", ValidationCode.InvalidValue,
                                    $"plus d'Échos dans la brume en automne : son taux doit dépasser celui de « {SeasonCalendar.Id(s)} » ({presence[(int)s]}).");
                                break;
                            }
                }
                if (m.MaxPerVolume is null) Missing(r, mp + ".maxPerVolume", "Échos au plus par volume de brume");
                else if (m.MaxPerVolume < MinPerVolume || m.MaxPerVolume > MaxPerVolume)
                    r.Add(mp + ".maxPerVolume", ValidationCode.OutOfRange, $"Échos par volume hors de [{MinPerVolume}, {MaxPerVolume}].");
                else perVolume = m.MaxPerVolume.Value;
            }
            List<MistVolume>? volumes = null;
            if (expected < Schema3)
            {
                if (d.MistEchoes?.Volumes != null) r.Add(mp + ".volumes", ValidationCode.InvalidValue, "les volumes de brume viennent avec la version 3.");
            }
            else if (d.MistEchoes != null) volumes = ValidateVolumes(d.MistEchoes.Volumes, perVolume, zone, r);

            var passages = new List<SeasonalPassage>();
            var passageIds = new HashSet<string>(StringComparer.Ordinal);
            if (d.Passages is null) Missing(r, "$.data.passages", "passages saisonniers");
            else if (d.Passages.Count > MaxPassages) r.Add("$.data.passages", ValidationCode.LimitExceeded, $"au plus {MaxPassages} passages.");
            else
                for (int i = 0; i < d.Passages.Count; i++)
                {
                    string p = $"$.data.passages[{i}]";
                    if (d.Passages[i] is not SeasonPassageData x) { Missing(r, p, "passage"); continue; }
                    bool ok = true;
                    if (!IsLocalId(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » mal formé."); ok = false; }
                    else if (!passageIds.Add(x.Id!)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"passage « {x.Id} » déjà décrit."); ok = false; }
                    if (x.Requires is null) { Missing(r, p + ".requires", "condition d'ouverture (ice)"); ok = false; }
                    else if (x.Requires != "ice") { r.Add(p + ".requires", ValidationCode.UnknownReference, $"condition inconnue « {x.Requires} » ; possible : ice."); ok = false; }
                    if (ok) passages.Add(new SeasonalPassage(x.Id!, PassageCondition.Ice));
                }

            var locks = new List<SeasonalLock>();
            var lockIds = new HashSet<string>(StringComparer.Ordinal);
            CombatSpace space = zone.Setup.Space!;
            if (d.Locks is null) Missing(r, "$.data.locks", "verrous saisonniers");
            else if (d.Locks.Count > MaxLocks) r.Add("$.data.locks", ValidationCode.LimitExceeded, $"au plus {MaxLocks} verrous.");
            else
                for (int i = 0; i < d.Locks.Count; i++)
                {
                    string p = $"$.data.locks[{i}]";
                    if (d.Locks[i] is not SeasonLockData x) { Missing(r, p, "verrou"); continue; }
                    bool ok = true;
                    if (!IsLocalId(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » mal formé."); ok = false; }
                    else if (!lockIds.Add(x.Id!)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"verrou « {x.Id} » déjà décrit."); ok = false; }
                    if (x.Passage is null) { Missing(r, p + ".passage", "passage qui ouvre le verrou"); ok = false; }
                    else if (!passageIds.Contains(x.Passage)) { r.Add(p + ".passage", ValidationCode.UnknownReference, $"passage « {x.Passage} » inconnu."); ok = false; }
                    GroundVector? anchor = null;
                    if (x.Anchor != null)
                    {
                        if (x.Anchor.X is null || x.Anchor.Z is null) { Missing(r, p + ".anchor", "[x, z]"); ok = false; }
                        else
                        {
                            var a = new GroundVector(x.Anchor.X.Value, x.Anchor.Z.Value);
                            if (a.X < space.Min.X || a.X > space.Max.X || a.Z < space.Min.Z || a.Z > space.Max.Z)
                            { r.Add(p + ".anchor", ValidationCode.OutOfRange, "point d'accroche hors de l'aire praticable de la zone."); ok = false; }
                            else anchor = a;
                        }
                    }
                    if (ok) locks.Add(new SeasonalLock(x.Id!, x.Passage!, anchor));
                }

            SeasonVine? vine = null;
            SeasonSnow? snow = null;
            if (expected == Schema1)
            {
                if (d.Vine != null) r.Add("$.data.vine", ValidationCode.InvalidValue, "la vigne vient avec la version 2.");
                if (d.Snow != null) r.Add("$.data.snow", ValidationCode.InvalidValue, "la neige vient avec la version 2.");
                if (d.Creatures != null) r.Add("$.data.creatures", ValidationCode.InvalidValue, "les créatures de saison viennent avec la version 2.");
            }
            Dictionary<string, PopulationSeasons>? creatures = null;
            if (expected != Schema1)
            {
                vine = ValidateVine(d.Vine, zone, r, crafting);
                snow = ValidateSnow(d.Snow, zone, r);
                creatures = ValidateCreatures(d.Creatures, zone, r);
            }
            if (creatures != null && volumes != null)
                foreach (MistVolume v in volumes)
                    foreach (string c in v.Creatures)
                        if (creatures.ContainsKey(c))
                            r.Add(mp + ".volumes", ValidationCode.InvalidValue, $"« {c} » est déjà une créature de saison : un Écho de la brume a sa saison par le taux de présence.");
            // V3.24.5 (schéma 4) : la crue des gués.
            SeasonFlood? flood = null;
            if (expected < CurrentSchemaVersion)
            {
                if (d.Flood != null) r.Add("$.data.flood", ValidationCode.InvalidValue, "la crue des gués vient avec la version 4.");
            }
            else flood = ValidateFlood(d.Flood, zone, passageIds, r, items);
            if (!r.IsValid || document.ContentVersion is null) return new SeasonLoadResult(r, null);
            return new SeasonLoadResult(r, new SeasonBook(document.SchemaVersion!.Value, document.ContentVersion, presence, perVolume, passages, locks, vine, snow, creatures,
                zone.Id, volumes, flood));
        }

        /// <summary>
        /// V3.23.26 (schéma 3) : volumes de brume. Chacun : identifiant unique, lieu de la zone, de 1 à <paramref name="perVolume"/> Échos ;
        /// chaque Écho est une population de la zone de la famille « echo », qui ne vient que par la brume (<c>weather</c> : « mist » seul), ni
        /// rare de la nuit, ni rare nommée, à heures ou non, placée dans le lieu de son volume, dans un seul volume.
        /// </summary>
        private static List<MistVolume>? ValidateVolumes(List<MistVolumeData?>? list, int perVolume, ZoneDefinition zone, ValidationReport r)
        {
            const string p = "$.data.mistEchoes.volumes";
            if (list is null) { Missing(r, p, "volumes de brume (version 3)"); return null; }
            if (list.Count < 1 || list.Count > MaxVolumes) { r.Add(p, ValidationCode.OutOfRange, $"{list.Count} volumes, de 1 à {MaxVolumes} attendus."); return null; }
            var result = new List<MistVolume>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            bool all = true;
            for (int i = 0; i < list.Count; i++)
            {
                string vp = $"{p}[{i}]";
                if (list[i] is not MistVolumeData x) { Missing(r, vp, "volume de brume"); all = false; continue; }
                bool ok = true;
                if (!IsLocalId(x.Id)) { r.Add(vp + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » mal formé."); ok = false; }
                else if (!ids.Add(x.Id!)) { r.Add(vp + ".id", ValidationCode.DuplicateId, $"volume « {x.Id} » déjà décrit."); ok = false; }
                Place? place = x.Place is null ? null : zone.Places.FirstOrDefault(pl => pl.Id == x.Place);
                if (x.Place is null) { Missing(r, vp + ".place", "lieu de la zone"); ok = false; }
                else if (place is null) { r.Add(vp + ".place", ValidationCode.UnknownReference, $"lieu « {x.Place} » absent de la zone."); ok = false; }
                if (x.Creatures is null) { Missing(r, vp + ".creatures", "Échos du volume"); all = false; continue; }
                if (x.Creatures.Count < 1 || x.Creatures.Count > perVolume)
                { r.Add(vp + ".creatures", ValidationCode.OutOfRange, $"{x.Creatures.Count} Échos, de 1 à {perVolume} (maxPerVolume) attendus."); all = false; continue; }
                for (int j = 0; j < x.Creatures.Count; j++)
                {
                    string cp = $"{vp}.creatures[{j}]";
                    string? id = x.Creatures[j];
                    Population? population = id is null ? null : zone.Populations.FirstOrDefault(pop => pop.Creature == id);
                    if (id is null) { Missing(r, cp, "population de la zone"); ok = false; }
                    else if (population is null) { r.Add(cp, ValidationCode.UnknownReference, $"population « {id} » absente de la zone."); ok = false; }
                    else if (!taken.Add(id)) { r.Add(cp, ValidationCode.DuplicateId, $"Écho « {id} » déjà dans un volume."); ok = false; }
                    else if (population.Family != "echo") { r.Add(cp, ValidationCode.InvalidValue, $"« {id} » n'est pas de la famille « echo » ({population.Family})."); ok = false; }
                    else if (population.Night != null || population.Rare != null) { r.Add(cp, ValidationCode.InvalidValue, $"« {id} » est une créature rare : pas un Écho de la brume."); ok = false; }
                    else if (population.Weather is not PopulationWeather w || w.Kinds.Count != 1 || w.Kinds[0] != "mist")
                    { r.Add(cp, ValidationCode.InvalidValue, $"« {id} » doit ne venir que par la brume (weather : « mist » seul)."); ok = false; }
                    else if (place != null && (!(population.Template.Placement is CombatantPlacement at) || !place.Contains(at.Position)))
                    { r.Add(cp, ValidationCode.OutOfRange, $"« {id} » n'est pas placé dans le lieu « {place.Id} » de son volume."); ok = false; }
                }
                if (ok) result.Add(new MistVolume(x.Id!, x.Place!, x.Creatures.Select(c => c!)));
                else all = false;
            }
            return all ? result : null;
        }

        /// <summary>
        /// V3.24.5 (schéma 4) : la crue des gués : période de l'année (<c>from</c>, <c>to</c>), de 1 à <see cref="MaxFloodPassages"/> gués
        /// (passages de la zone, ni passage saisonnier, ni en double), <c>rainDays</c> (1 à <see cref="MaxRainDays"/>), <c>rainNeeded</c> (de 1 à
        /// trois points par tranche des jours comptés : 24 par jour), <c>warnMeters</c> (1 à 100 m), <c>wrecks</c> (0 à <see cref="MaxWrecks"/> :
        /// identifiant unique, nom <c>text.…</c>, place dans l'aire praticable et hors des obstacles, 1 à <see cref="MaxWreckDays"/> jours,
        /// expérience, cuivre, au plus <see cref="MaxWreckItems"/> objets du catalogue, et au moins une chose à gagner).
        /// </summary>
        private static SeasonFlood? ValidateFlood(FloodData? f, ZoneDefinition zone, HashSet<string> seasonal, ValidationReport r, EdS.Data.Items.ItemCatalog? items)
        {
            const string p = "$.data.flood";
            if (f is null) { Missing(r, p, "crue des gués : from, to, passages, rainDays, rainNeeded, warnMeters, wrecks"); return null; }
            AnnualDate? from = Date(f.From, p + ".from", "début de la saison des crues", r), to = Date(f.To, p + ".to", "fin de la saison des crues", r);
            bool ok = from != null && to != null;
            var passages = new List<string>();
            if (f.Passages is null) { Missing(r, p + ".passages", "gués que la crue coupe"); ok = false; }
            else if (f.Passages.Count < 1 || f.Passages.Count > MaxFloodPassages) { r.Add(p + ".passages", ValidationCode.OutOfRange, $"de 1 à {MaxFloodPassages} gués."); ok = false; }
            else
                for (int i = 0; i < f.Passages.Count; i++)
                {
                    string pp = $"{p}.passages[{i}]";
                    string? id = f.Passages[i];
                    if (id is null || zone.Passages.All(x => x.Id != id)) { r.Add(pp, ValidationCode.UnknownReference, $"passage « {id} » absent de la zone."); ok = false; }
                    else if (seasonal.Contains(id)) { r.Add(pp, ValidationCode.InvalidValue, $"« {id} » est déjà un passage saisonnier (la glace) : un gué en crue se ferme, la glace s'ouvre."); ok = false; }
                    else if (passages.Contains(id)) { r.Add(pp, ValidationCode.DuplicateId, $"gué « {id} » en double."); ok = false; }
                    else passages.Add(id);
                }
            int days = 0, needed = 0;
            if (f.RainDays is null) { Missing(r, p + ".rainDays", "jours de pluie comptés"); ok = false; }
            else if (f.RainDays < 1 || f.RainDays > MaxRainDays) { r.Add(p + ".rainDays", ValidationCode.OutOfRange, $"jours comptés hors de [1, {MaxRainDays}]."); ok = false; }
            else days = f.RainDays.Value;
            if (f.RainNeeded is null) { Missing(r, p + ".rainNeeded", "pluie qu'il faut pour la crue"); ok = false; }
            else if (days > 0 && (f.RainNeeded < 1 || f.RainNeeded > days * 24)) { r.Add(p + ".rainNeeded", ValidationCode.OutOfRange, $"pluie hors de [1, {days * 24}] (trois points par tranche de 3 h au plus)."); ok = false; }
            else needed = f.RainNeeded.Value;
            Fixed warn = Fixed.Zero;
            if (f.WarnMeters is null) { Missing(r, p + ".warnMeters", "distance d'avertissement (m)"); ok = false; }
            else if (f.WarnMeters.Value < Fixed.One || f.WarnMeters.Value > MaxWarnMeters) { r.Add(p + ".warnMeters", ValidationCode.OutOfRange, $"distance hors de [1, {MaxWarnMeters}] m."); ok = false; }
            else warn = f.WarnMeters.Value;
            var wrecks = new List<FloodWreck>();
            CombatSpace space = zone.Setup.Space!;
            if (f.Wrecks is null) { Missing(r, p + ".wrecks", "épaves (liste, éventuellement vide)"); ok = false; }
            else if (f.Wrecks.Count > MaxWrecks) { r.Add(p + ".wrecks", ValidationCode.LimitExceeded, $"au plus {MaxWrecks} épaves."); ok = false; }
            else
                for (int i = 0; i < f.Wrecks.Count; i++)
                {
                    string wp = $"{p}.wrecks[{i}]";
                    if (f.Wrecks[i] is not FloodWreckData w) { Missing(r, wp, "épave"); ok = false; continue; }
                    bool good = true;
                    if (!IsLocalId(w.Id)) { r.Add(wp + ".id", ValidationCode.InvalidValue, $"identifiant « {w.Id} » mal formé."); good = false; }
                    else if (wrecks.Any(x => x.Id == w.Id)) { r.Add(wp + ".id", ValidationCode.DuplicateId, $"épave « {w.Id} » déjà décrite."); good = false; }
                    if (w.Name is null || !w.Name.StartsWith("text.", StringComparison.Ordinal)) { r.Add(wp + ".name", ValidationCode.InvalidValue, $"nom « {w.Name} » : une clé de texte « text.… »."); good = false; }
                    GroundVector at = default;
                    if (w.At?.X is null || w.At.Z is null) { Missing(r, wp + ".at", "place [x, z]"); good = false; }
                    else
                    {
                        at = new GroundVector(w.At.X.Value, w.At.Z.Value);
                        if (at.X < space.Min.X || at.X > space.Max.X || at.Z < space.Min.Z || at.Z > space.Max.Z)
                        { r.Add(wp + ".at", ValidationCode.OutOfRange, "épave hors de l'aire praticable de la zone."); good = false; }
                        else if (ZoneValidator.Clear(at, ZoneValidator.CharacterRadius, space, "de l'épave") is string why) { r.Add(wp + ".at", ValidationCode.InvalidValue, why); good = false; }
                    }
                    if (w.Days is null) { Missing(r, wp + ".days", "jours sur la berge"); good = false; }
                    else if (w.Days < 1 || w.Days > MaxWreckDays) { r.Add(wp + ".days", ValidationCode.OutOfRange, $"jours hors de [1, {MaxWreckDays}]."); good = false; }
                    long xp = w.Xp ?? 0, money = w.Money ?? 0;
                    if (xp < 0 || xp > MaxWreckXp) { r.Add(wp + ".xp", ValidationCode.OutOfRange, $"expérience hors de [0, {MaxWreckXp}]."); good = false; }
                    if (!EdS.Data.Saves.Coins.IsValid(money)) { r.Add(wp + ".money", ValidationCode.OutOfRange, $"cuivre hors de [0, {EdS.Data.Saves.Coins.Max}]."); good = false; }
                    var given = new List<(string, int)>();
                    if (w.Items != null)
                    {
                        if (w.Items.Count > MaxWreckItems) { r.Add(wp + ".items", ValidationCode.LimitExceeded, $"au plus {MaxWreckItems} objets."); good = false; }
                        else
                            for (int j = 0; j < w.Items.Count; j++)
                            {
                                string ip = $"{wp}.items[{j}]";
                                string? item = w.Items[j]?.Item;
                                int count = w.Items[j]?.Count ?? 0;
                                int stack = 99;
                                bool known = item != null;
                                if (item != null && items != null)
                                {
                                    if (items.TryGetItem(item, out EdS.Data.Items.ItemDefinition def)) stack = def.Stack;
                                    else known = false;
                                }
                                if (!known) { r.Add(ip + ".item", ValidationCode.UnknownReference, $"objet inconnu « {item} »."); good = false; }
                                else if (count < 1 || count > stack) { r.Add(ip + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {stack}]."); good = false; }
                                else if (given.Any(x => x.Item1 == item)) { r.Add(ip + ".item", ValidationCode.DuplicateId, $"objet « {item} » déjà donné."); good = false; }
                                else given.Add((item!, count));
                            }
                    }
                    if (good && xp == 0 && money == 0 && given.Count == 0) { r.Add(wp, ValidationCode.InvalidValue, "une épave qui ne donne rien : expérience, cuivre ou objets."); good = false; }
                    if (good) wrecks.Add(new FloodWreck(w.Id!, w.Name!, at, w.Days!.Value, xp, money, given));
                    else ok = false;
                }
            return ok ? new SeasonFlood(new AnnualSpan(from!.Value, to!.Value), passages, days, needed, warn, wrecks) : null;
        }

        private static AnnualDate? Date(AnnualDateData? x, string path, string what, ValidationReport r)
        {
            if (x is null) { Missing(r, path, what); return null; }
            if (x.Month is null || x.Day is null) { Missing(r, path + (x.Month is null ? ".month" : ".day"), what); return null; }
            if (!AnnualDate.IsValid(x.Month.Value, x.Day.Value))
            {
                r.Add(path, ValidationCode.OutOfRange, $"jour {x.Day}/{x.Month} inexistant (mois 1 à 12, jour qui existe chaque année, pas de 29 février).");
                return null;
            }
            return new AnnualDate(x.Month.Value, x.Day.Value);
        }

        private static Dictionary<string, PopulationSeasons>? ValidateCreatures(List<SeasonCreatureData?>? list, ZoneDefinition zone, ValidationReport r)
        {
            const string p = "$.data.creatures";
            if (list is null) { Missing(r, p, "créatures de saison (liste, éventuellement vide)"); return null; }
            if (list.Count > MaxCreatures) { r.Add(p, ValidationCode.LimitExceeded, $"au plus {MaxCreatures} créatures de saison."); return null; }
            var result = new Dictionary<string, PopulationSeasons>(StringComparer.Ordinal);
            bool ok = true;
            for (int i = 0; i < list.Count; i++)
            {
                string cp = $"{p}[{i}]";
                if (list[i] is not SeasonCreatureData c) { Missing(r, cp, "créature de saison"); ok = false; continue; }
                Population? population = c.Creature is null ? null : zone.Populations.FirstOrDefault(x => x.Creature == c.Creature);
                if (c.Creature is null) { Missing(r, cp + ".creature", "population de la zone"); ok = false; }
                else if (population is null) { r.Add(cp + ".creature", ValidationCode.UnknownReference, $"population « {c.Creature} » absente de la zone."); ok = false; }
                else if (population.Night != null) { r.Add(cp + ".creature", ValidationCode.InvalidValue, $"« {c.Creature} » est une créature rare de la nuit : pas de saison."); ok = false; }
                else if (population.Rare != null) { r.Add(cp + ".creature", ValidationCode.InvalidValue, $"« {c.Creature} » est une créature rare nommée : sa saison est dans le catalogue des rares."); ok = false; }   // V3.22
                else if (result.ContainsKey(c.Creature)) { r.Add(cp + ".creature", ValidationCode.DuplicateId, $"créature « {c.Creature} » déjà donnée."); ok = false; }
                if (c.Seasons is null) { Missing(r, cp + ".seasons", "saisons (de 1 à 3)"); ok = false; continue; }
                if (c.Seasons.Count < 1 || c.Seasons.Count > 3)
                { r.Add(cp + ".seasons", ValidationCode.OutOfRange, $"{c.Seasons.Count} saisons, de 1 à 3 attendues (toute l'année : la retirer de la liste)."); ok = false; continue; }
                int mask = 0;
                for (int j = 0; j < c.Seasons.Count; j++)
                {
                    Season? s = SeasonCalendar.Parse(c.Seasons[j]);
                    if (s is null) { r.Add($"{cp}.seasons[{j}]", ValidationCode.UnknownReference, $"saison inconnue « {c.Seasons[j]} » ; possibles : spring, summer, autumn, winter."); ok = false; }
                    else if ((mask & (1 << (int)s.Value)) != 0) { r.Add($"{cp}.seasons[{j}]", ValidationCode.DuplicateId, $"saison « {c.Seasons[j]} » déjà donnée."); ok = false; }
                    else mask |= 1 << (int)s.Value;
                }
                if (ok && population != null) result[c.Creature!] = new PopulationSeasons(mask);
            }
            return ok ? result : null;
        }

        private static SeasonVine? ValidateVine(VineData? v, ZoneDefinition zone, ValidationReport r, EdS.Data.Crafting.CraftingBook? crafting)
        {
            const string p = "$.data.vine";
            if (v is null) { Missing(r, p, "vigne : green, ripe, harvested, rows, nodes"); return null; }
            AnnualDate? green = Date(v.Green, p + ".green", "début du vert", r), ripe = Date(v.Ripe, p + ".ripe", "début des vendanges", r),
                harvested = Date(v.Harvested, p + ".harvested", "fin des vendanges", r);
            bool ok = green != null && ripe != null && harvested != null;
            if (ok && !(green!.Value.CompareTo(ripe!.Value) < 0 && ripe.Value.CompareTo(harvested!.Value) < 0))
            {
                r.Add(p, ValidationCode.InvalidValue, "dans l'année : green avant ripe, ripe avant harvested.");
                ok = false;
            }
            if (v.Rows is null) { Missing(r, p + ".rows", "début de l'identifiant des rangs de vigne"); ok = false; }
            else if (!IsLocalId(v.Rows) || !zone.Setup.Space!.Obstacles.Any(o => o.Id.StartsWith(v.Rows, StringComparison.Ordinal)))
            { r.Add(p + ".rows", ValidationCode.UnknownReference, $"aucun obstacle de la zone ne commence par « {v.Rows} »."); ok = false; }
            var nodes = new List<string>();
            if (v.Nodes is null) { Missing(r, p + ".nodes", "nœuds de récolte de la vigne"); ok = false; }
            else if (v.Nodes.Count < 1 || v.Nodes.Count > MaxVineNodes) { r.Add(p + ".nodes", ValidationCode.OutOfRange, $"de 1 à {MaxVineNodes} nœuds."); ok = false; }
            else
                for (int i = 0; i < v.Nodes.Count; i++)
                {
                    string? n = v.Nodes[i];
                    if (!IsLocalId(n)) { r.Add($"{p}.nodes[{i}]", ValidationCode.InvalidValue, $"identifiant « {n} » mal formé."); ok = false; }
                    else if (nodes.Contains(n!)) { r.Add($"{p}.nodes[{i}]", ValidationCode.DuplicateId, $"nœud « {n} » en double."); ok = false; }
                    else if (crafting != null && !crafting.Nodes.Any(g => g.Id == n))
                    { r.Add($"{p}.nodes[{i}]", ValidationCode.UnknownReference, $"nœud « {n} » absent des nœuds de récolte des métiers."); ok = false; }
                    else if (crafting != null && !crafting.Nodes.First(g => g.Id == n).IsSeasonal)
                    { r.Add($"{p}.nodes[{i}]", ValidationCode.InvalidValue, $"nœud « {n} » de toute l'année : un nœud de la vigne est un nœud de saison (seasons)."); ok = false; }
                    else nodes.Add(n!);
                }
            return ok ? new SeasonVine(green!.Value, ripe!.Value, harvested!.Value, v.Rows!, nodes) : null;
        }

        private static SeasonSnow? ValidateSnow(SnowData? s, ZoneDefinition zone, ValidationReport r)
        {
            const string p = "$.data.snow";
            if (s is null) { Missing(r, p, "neige : lowland, pass"); return null; }
            bool ok = true;
            AnnualDate? lf = null, lt = null, pf = null, pt = null;
            if (s.Lowland is null) { Missing(r, p + ".lowland", "neige en plaine : from, to"); ok = false; }
            else
            {
                lf = Date(s.Lowland.From, p + ".lowland.from", "début", r);
                lt = Date(s.Lowland.To, p + ".lowland.to", "fin", r);
                ok &= lf != null && lt != null;
            }
            Fixed altitude = Fixed.Zero;
            var places = new List<Place>();
            if (s.Pass is null) { Missing(r, p + ".pass", "neige au col : from, to, altitude, places"); ok = false; }
            else
            {
                SnowPassData x = s.Pass;
                pf = Date(x.From, p + ".pass.from", "début", r);
                pt = Date(x.To, p + ".pass.to", "fin", r);
                ok &= pf != null && pt != null;
                if (x.Altitude is null) { Missing(r, p + ".pass.altitude", "altitude de la limite de la neige (m)"); ok = false; }
                else if (x.Altitude.Value < Fixed.Zero || x.Altitude.Value > MaxPassAltitude)
                { r.Add(p + ".pass.altitude", ValidationCode.OutOfRange, $"altitude hors de [0, {MaxPassAltitude}] m."); ok = false; }
                else altitude = x.Altitude.Value;
                if (x.Places is null) { Missing(r, p + ".pass.places", "lieux du col"); ok = false; }
                else if (x.Places.Count < 1 || x.Places.Count > MaxPassPlaces) { r.Add(p + ".pass.places", ValidationCode.OutOfRange, $"de 1 à {MaxPassPlaces} lieux."); ok = false; }
                else
                    for (int i = 0; i < x.Places.Count; i++)
                    {
                        Place? place = zone.Places.FirstOrDefault(q => q.Id == x.Places[i]);
                        if (place is null) { r.Add($"{p}.pass.places[{i}]", ValidationCode.UnknownReference, $"lieu « {x.Places[i]} » inconnu de la zone."); ok = false; }
                        else if (places.Contains(place)) { r.Add($"{p}.pass.places[{i}]", ValidationCode.DuplicateId, $"lieu « {x.Places[i]} » en double."); ok = false; }
                        else places.Add(place);
                    }
            }
            if (!ok) return null;
            var lowland = new AnnualSpan(lf!.Value, lt!.Value);
            var pass = new AnnualSpan(pf!.Value, pt!.Value);
            // Le col garde sa neige plus longtemps : chaque jour de neige en plaine en est un au col (année bissextile parcourue).
            for (int m = 1; m <= 12; m++)
                for (int day = 1; day <= CivilDate.DaysInMonth(2000, m); day++)
                {
                    var date = new CivilDate(2000, m, day);
                    if (lowland.Contains(date) && !pass.Contains(date))
                    {
                        r.Add(p + ".pass", ValidationCode.InvalidValue, $"le col doit être enneigé chaque jour où la plaine l'est (le {date.Day}/{date.Month} ne l'est pas).");
                        return null;
                    }
                }
            return new SeasonSnow(lowland, pass, altitude, places);
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
