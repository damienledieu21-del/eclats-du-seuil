using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Chronicle;
using EdS.Data.Exploration;
using EdS.Data.Rares;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;

namespace EdS.Data.Rumors
{
    // V3.30.1 (les villageois se souviennent, décisions de Damien du 1er janvier 2027) : documents tels que lus (kind: "rumors",
    // data/v0/world/rumors.json), avant le validateur unique (RumorsValidator). La forme seulement, par le lecteur JSON strict.

    public sealed class RumorsDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public RumorsData? Data { get; set; }
    }

    public sealed class RumorsData
    {
        public List<RumorRelayData?>? Relays { get; set; }
        public List<RumorLinkData?>? Links { get; set; }
        public List<RumorPlaceData?>? Places { get; set; }
        public List<RumorBeastData?>? Beasts { get; set; }
        public List<RumorDeedData?>? Deeds { get; set; }
        public List<RumorLeadData?>? Leads { get; set; }
    }

    public sealed class RumorRelayData
    {
        public string? Id { get; set; }
        public int? X { get; set; }
        public int? Z { get; set; }
        public int? Radius { get; set; }
        public string? Temper { get; set; }
        public List<string?>? Interiors { get; set; }
    }

    public sealed class RumorLinkData
    {
        public string? From { get; set; }
        public string? To { get; set; }
        public string? Carrier { get; set; }
        public string? Temper { get; set; }
        public int? Leave { get; set; }
        public int? Minutes { get; set; }
    }

    public sealed class RumorPlaceData
    {
        public string? Place { get; set; }
        public bool? Mistaken { get; set; }
    }

    public sealed class RumorBeastData
    {
        public string? Id { get; set; }
        public List<string?>? Species { get; set; }
        public int? Days { get; set; }
    }

    public sealed class RumorDeedData
    {
        public string? Id { get; set; }
        public string? Chronicle { get; set; }
        public string? Event { get; set; }
        public string? Outcome { get; set; }
        public string? Contest { get; set; }
        public string? Moment { get; set; }
        public string? Form { get; set; }
        public string? Truth { get; set; }
        public int? X { get; set; }
        public int? Z { get; set; }
        public int? Days { get; set; }
    }

    public sealed class RumorLeadData
    {
        public string? Key { get; set; }
        public string? Place { get; set; }
        public int? Level { get; set; }
        public List<string?>? From { get; set; }
        public List<string?>? Facts { get; set; }
        public List<string?>? Passages { get; set; }
    }

    // --- Catalogue validé --------------------------------------------------------------------------------------------------------

    /// <summary>V3.30.1 : caractère de celui qui raconte : ce qu'il change d'une nouvelle en la passant (<c>EdS.World.RumorRules.Pass</c>).</summary>
    public enum RumorTemper
    {
        /// <summary>Il répète presque mot pour mot.</summary>
        Plain = 0,

        /// <summary>Le vantard : il multiplie.</summary>
        Boaster = 1,

        /// <summary>Le conteur : il agrandit.</summary>
        Storyteller = 2,

        /// <summary>L'étourdi : il se trompe d'endroit, ou de gens.</summary>
        Muddled = 3,

        /// <summary>L'envieux : le héros en sort plus maladroit.</summary>
        Jealous = 4,

        /// <summary>L'admiratif : le héros en sort plus grand.</summary>
        Admirer = 5,
    }

    /// <summary>
    /// V3.30.1 : ce qu'une nouvelle a le droit de devenir. Décision de Damien du 1er janvier 2027 : les rumeurs « ne mentent jamais sur un
    /// danger ou un trésor » : ces deux sortes ne se déforment pas, quels que soient le chemin, l'âge, le conteur et le mot du joueur.
    /// </summary>
    public enum RumorTruth
    {
        Tale = 0,
        Danger = 1,
        Treasure = 2,
    }

    /// <summary>V3.30.1 : sorte de récit : ce qui peut se déformer, et les mots pour le dire.</summary>
    public enum RumorForm
    {
        /// <summary>Des bêtes ou des brigands battus : leur nombre, leur taille, l'endroit, qui était là, le héros.</summary>
        Beast = 0,

        /// <summary>Un adversaire à nom : ceux qui l'entouraient, sa taille, qui était là, le héros (jamais l'endroit : il mène à un lieu dangereux).</summary>
        Foe = 1,

        /// <summary>Un ouvrage, un service, une fête : le monde qu'il y avait, qui a aidé, le héros.</summary>
        Work = 2,

        /// <summary>Une pâtisserie de concours : sa taille, le monde, le héros.</summary>
        Treat = 3,

        /// <summary>Un revers : rien ne s'y ajoute.</summary>
        Loss = 4,
    }

    /// <summary>V3.30.1 : moment de la partie qui fait naître une nouvelle sans date dans la sauvegarde (gardée pour la session seulement).</summary>
    public enum RumorMoment
    {
        None = 0,

        /// <summary>Le héros est tombé au combat.</summary>
        Defeat = 1,

        /// <summary>Une créature rare nommée vaincue.</summary>
        Rare = 2,

        /// <summary>Une place primée au concours du lac ; une place au-delà.</summary>
        LakeWon = 3,
        LakeLost = 4,

        /// <summary>Une journée tenue à un étal d'artisan (la sauvegarde ne garde que celle en cours).</summary>
        Stall = 5,
    }

    /// <summary>V3.30.1 : un lieu où l'on se raconte les nouvelles (repère des Vallons, mètres entiers), ses intérieurs et le caractère de l'endroit.</summary>
    public sealed class RumorRelay
    {
        public string Id { get; }
        public int X { get; }
        public int Z { get; }
        public int Radius { get; }
        public RumorTemper Temper { get; }

        /// <summary>Intérieurs où l'on entend la même chose (la salle de l'auberge).</summary>
        public IReadOnlyList<string> Interiors { get; }

        /// <summary>Son nom dans une phrase (« à l'auberge »).</summary>
        public string Text => RumorsValidator.TextPrefix + "relay." + Id;

        internal RumorRelay(string id, int x, int z, int radius, RumorTemper temper, IEnumerable<string> interiors)
        {
            Id = id;
            X = x;
            Z = z;
            Radius = radius;
            Temper = temper;
            Interiors = Frozen.List(interiors, nameof(interiors));
        }
    }

    /// <summary>
    /// V3.30.1 : quelqu'un qui va d'un lieu à l'autre chaque jour du monde, à la minute <see cref="Leave"/>, et arrive <see cref="Minutes"/>
    /// plus tard. <see cref="Carrier"/> : un PNJ de l'histoire (<c>npc.…</c>, son emploi du temps le mène aux deux lieux), un métier d'habitant
    /// (<c>trade.…</c>, ceux de <c>EdS.Runtime.VillageLife</c>) ou un convoi (<c>cart.…</c>, à l'allure d'une charrette).
    /// </summary>
    public sealed class RumorLink
    {
        public string From { get; }
        public string To { get; }
        public string Carrier { get; }
        public RumorTemper Temper { get; }
        public int Leave { get; }
        public int Minutes { get; }

        internal RumorLink(string from, string to, string carrier, RumorTemper temper, int leave, int minutes)
        {
            From = from;
            To = to;
            Carrier = carrier;
            Temper = temper;
            Leave = leave;
            Minutes = minutes;
        }
    }

    /// <summary>V3.30.1 : un lieu-dit de la zone dans une phrase (« près de la ferme ») ; <see cref="Mistaken"/> : un étourdi peut le citer à la place d'un autre.</summary>
    public sealed class RumorPlace
    {
        public string Place { get; }
        public bool Mistaken { get; }
        public string Text => RumorsValidator.TextPrefix + "place." + Place;

        internal RumorPlace(string place, bool mistaken)
        {
            Place = place;
            Mistaken = mistaken;
        }
    }

    /// <summary>V3.30.1 : une famille de bêtes (ou de brigands) du bestiaire, dont les victoires font parler.</summary>
    public sealed class RumorBeast
    {
        public string Id { get; }
        public IReadOnlyList<string> Species { get; }

        /// <summary>Jours du monde pendant lesquels on en parle.</summary>
        public int Days { get; }

        /// <summary>Racine des textes : <c>.one</c>, <c>.many</c>, <c>.pack</c>, <c>.size1</c> à <c>.size3</c>.</summary>
        public string Text => RumorsValidator.TextPrefix + "beast." + Id;

        internal RumorBeast(string id, IEnumerable<string> species, int days)
        {
            Id = id;
            Species = Frozen.List(species, nameof(species));
            Days = days;
        }
    }

    /// <summary>
    /// V3.30.1 : un fait du joueur dont on parle, réglé par une entrée datée de la chronique, l'issue datée d'un événement du registre, le jour
    /// d'un concours de fête, ou un moment de la session (un seul des quatre).
    /// </summary>
    public sealed class RumorDeedEntry
    {
        public string Id { get; }
        public string? Chronicle { get; }
        public string? Event { get; }

        /// <summary>Issue de l'événement : réussi (vrai) ou manqué (faux).</summary>
        public bool Won { get; }

        public string? Contest { get; }
        public RumorMoment Moment { get; }
        public RumorForm Form { get; }
        public RumorTruth Truth { get; }
        public int X { get; }
        public int Z { get; }
        public int Days { get; }

        /// <summary>Racine des textes : <c>.1</c>, <c>.2</c>… (le fait, raconté) et <c>.short</c> (« la noce », pour le saluer).</summary>
        public string Text => RumorsValidator.TextPrefix + "deed." + Id;

        internal RumorDeedEntry(string id, string? chronicle, string? ev, bool won, string? contest, RumorMoment moment, RumorForm form, RumorTruth truth, int x,
            int z, int days)
        {
            Id = id;
            Chronicle = chronicle;
            Event = ev;
            Won = won;
            Contest = contest;
            Moment = moment;
            Form = form;
            Truth = truth;
            X = x;
            Z = z;
            Days = days;
        }
    }

    /// <summary>
    /// V3.30.1 : une piste vraie vers ce que le joueur n'a pas encore trouvé : une découverte (<c>treasure.…</c>, <c>puzzle.…</c>,
    /// <c>hunt.…</c>, <c>stone.…</c>), une créature rare (<c>rare.…</c>), le concours du lac (<c>contest.…</c>) ou un danger en cours
    /// (<c>event.…</c>). Jamais déformée.
    /// </summary>
    public sealed class RumorLead
    {
        public string Key { get; }

        /// <summary>Lieu-dit de la zone où elle mène.</summary>
        public string Place { get; }

        /// <summary>Niveau demandé (celui du lieu-dit, au moins).</summary>
        public int Level { get; }

        /// <summary>Lieux où on la raconte.</summary>
        public IReadOnlyList<string> From { get; }

        /// <summary>Faits voulus (ce que l'histoire n'a pas encore ouvert reste tu).</summary>
        public IReadOnlyList<string> Facts { get; }

        /// <summary>Passages de la zone qui doivent être ouverts : on n'envoie personne devant un éboulement.</summary>
        public IReadOnlyList<string> Passages { get; }

        public string Text => RumorsValidator.TextPrefix + "lead." + Key;

        /// <summary>Sorte : le mot avant le premier point (« treasure »).</summary>
        public string Kind { get; }

        /// <summary>L'identifiant au catalogue de sa sorte, sans la sorte (« coffre_de_la_lavandiere »).</summary>
        public string Target { get; }

        /// <summary>Un danger ou un trésor : jamais un conte.</summary>
        public RumorTruth Truth => Kind == "event" ? RumorTruth.Danger : RumorTruth.Treasure;

        internal RumorLead(string key, string place, int level, IEnumerable<string> from, IEnumerable<string> facts, IEnumerable<string> passages)
        {
            Key = key;
            Place = place;
            Level = level;
            From = Frozen.List(from, nameof(from));
            Facts = Frozen.List(facts, nameof(facts));
            Passages = Frozen.List(passages, nameof(passages));
            int dot = key.IndexOf('.');
            Kind = key.Substring(0, dot);
            Target = key.Substring(dot + 1);
        }
    }

    /// <summary>V3.30.1 : le catalogue des rumeurs, validé (immuable).</summary>
    public sealed class RumorsBook
    {
        public string ContentVersion { get; }
        public IReadOnlyList<RumorRelay> Relays { get; }
        public IReadOnlyList<RumorLink> Links { get; }
        public IReadOnlyList<RumorPlace> Places { get; }
        public IReadOnlyList<RumorBeast> Beasts { get; }
        public IReadOnlyList<RumorDeedEntry> Deeds { get; }
        public IReadOnlyList<RumorLead> Leads { get; }

        /// <summary>Lieux-dits qu'un étourdi cite à la place d'un autre.</summary>
        public IReadOnlyList<RumorPlace> MistakenPlaces { get; }

        private readonly Dictionary<string, RumorRelay> _relays;
        private readonly Dictionary<string, RumorBeast> _beasts = new Dictionary<string, RumorBeast>(StringComparer.Ordinal);

        internal RumorsBook(string contentVersion, IEnumerable<RumorRelay> relays, IEnumerable<RumorLink> links, IEnumerable<RumorPlace> places,
            IEnumerable<RumorBeast> beasts, IEnumerable<RumorDeedEntry> deeds, IEnumerable<RumorLead> leads)
        {
            ContentVersion = contentVersion;
            Relays = Frozen.List(relays, nameof(relays));
            Links = Frozen.List(links, nameof(links));
            Places = Frozen.List(places, nameof(places));
            Beasts = Frozen.List(beasts, nameof(beasts));
            Deeds = Frozen.List(deeds, nameof(deeds));
            Leads = Frozen.List(leads, nameof(leads));
            MistakenPlaces = Frozen.List(Places.Where(p => p.Mistaken), nameof(places));
            _relays = Relays.ToDictionary(r => r.Id, StringComparer.Ordinal);
            foreach (RumorBeast b in Beasts) foreach (string s in b.Species) _beasts[s] = b;
        }

        public RumorRelay? Relay(string? id) => id != null && _relays.TryGetValue(id, out RumorRelay r) ? r : null;

        /// <summary>La famille de l'espèce <paramref name="species"/> du bestiaire, ou null (on n'en parle pas).</summary>
        public RumorBeast? BeastOf(string? species) => species != null && _beasts.TryGetValue(species, out RumorBeast b) ? b : null;

        public RumorPlace? Place(string? place)
        {
            foreach (RumorPlace p in Places) if (p.Place == place) return p;
            return null;
        }
    }

    public sealed class RumorsLoadResult
    {
        public ValidationReport Report { get; }
        public RumorsBook? Book { get; }
        public bool IsValid => Book != null;

        internal RumorsLoadResult(ValidationReport report, RumorsBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>V3.30.1 : ce contre quoi les rumeurs sont vérifiées ; une référence absente (null) n'est pas vérifiée.</summary>
    public sealed class RumorsReferences
    {
        /// <summary>Zone des lieux et des lieux-dits (les Vallons) ; ses événements.</summary>
        public ZoneDefinition? Zone { get; set; }
        public IReadOnlyList<ZoneDefinition>? Zones { get; set; }
        public TextCatalog? Texts { get; set; }
        public StoryBook? Story { get; set; }
        public ChronicleBook? Chronicle { get; set; }
        public ExplorationBook? Exploration { get; set; }
        public RaresBook? Rares { get; set; }
    }

    /// <summary>
    /// V3.30.1 : validateur unique des rumeurs (<c>kind: "rumors"</c>, version 1), au chemin précis : lieux (identifiant unique, place, rayon,
    /// caractère, intérieurs reliés), liens (lieux connus, porteur bien formé, PNJ connu, minute du jour, durée), tous les lieux reliés entre
    /// eux, lieux-dits de la zone, familles, faits (une seule source, connue ; un revers est un danger), pistes (cible connue, lieu-dit, niveau au
    /// moins celui du lieu-dit, lieux connus), et les textes de chacun.
    /// </summary>
    public static class RumorsValidator
    {
        public const string Kind = "rumors", TextPrefix = "text.v3301.";
        public const int CurrentSchemaVersion = 1;
        public const int MaxRelays = 32, MaxLinks = 128, MaxPlaces = 128, MaxBeasts = 32, MaxDeeds = 128, MaxLeads = 128, MaxNames = 16;

        /// <summary>Jours au plus où l'on parle d'un fait ; rayon au plus d'un lieu (m) ; minutes au plus d'un trajet.</summary>
        public const int MaxDays = 30, MaxRadius = 600, MaxMinutes = 1440, MaxCoordinate = 4000;

        public static IReadOnlyList<string> TemperNames { get; } = Array.AsReadOnly(new[] { "plain", "boaster", "storyteller", "muddled", "jealous", "admirer" });
        public static IReadOnlyList<string> TruthNames { get; } = Array.AsReadOnly(new[] { "tale", "danger" });
        public static IReadOnlyList<string> FormNames { get; } = Array.AsReadOnly(new[] { "beast", "foe", "work", "treat", "loss" });
        public static IReadOnlyList<string> MomentNames { get; } = Array.AsReadOnly(new[] { "none", "defeat", "rare", "lake_won", "lake_lost", "stall" });
        public static IReadOnlyList<string> CarrierKinds { get; } = Array.AsReadOnly(new[] { "npc.", "trade.", "cart." });
        public static IReadOnlyList<string> LeadKinds { get; } = Array.AsReadOnly(new[] { "treasure", "puzzle", "hunt", "stone", "rare", "contest", "event" });

        public static RumorsLoadResult Validate(RumorsDocument document, RumorsReferences references, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (references is null) throw new ArgumentNullException(nameof(references));
            ValidationReport r = report ?? new ValidationReport();
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, CurrentSchemaVersion, r)) return new RumorsLoadResult(r, null);
            if (!(document.Data is RumorsData d)) { Missing(r, "$.data", "données"); return new RumorsLoadResult(r, null); }
            TextCatalog? texts = references.Texts;

            bool Text(string key, string path)
            {
                if (texts is null || texts.Has(key)) return true;
                r.Add(path, ValidationCode.UnknownReference, $"texte « {key} » absent.");
                return false;
            }

            var relays = new List<RumorRelay>();
            foreach ((RumorRelayData x, string p) in Each(r, d.Relays, "$.data.relays", MaxRelays, 1))
            {
                bool ok = Id(r, x.Id, p + ".id", relays.Select(o => o.Id));
                ok &= At(r, x.X, x.Z, p);
                ok &= Within(r, x.Radius, 1, MaxRadius, p + ".radius");
                int temper = Name(r, TemperNames, x.Temper, p + ".temper");
                List<string>? interiors = Names(r, x.Interiors, p + ".interiors");
                if (interiors != null && references.Zones != null)
                    foreach (string z in interiors.Where(z => !references.Zones.Any(o => o.Id == z)))
                    { r.Add(p + ".interiors", ValidationCode.UnknownReference, $"zone « {z} » inconnue."); ok = false; }
                if (interiors?.FirstOrDefault(z => relays.Any(o => o.Interiors.Contains(z))) is string twice)
                { r.Add(p + ".interiors", ValidationCode.DuplicateId, $"intérieur « {twice} » déjà à un autre lieu."); ok = false; }
                if (ok && temper >= 0 && interiors != null && Text(TextPrefix + "relay." + x.Id, p + ".id"))
                    relays.Add(new RumorRelay(x.Id!, x.X!.Value, x.Z!.Value, x.Radius!.Value, (RumorTemper)temper, interiors));
            }

            var links = new List<RumorLink>();
            foreach ((RumorLinkData x, string p) in Each(r, d.Links, "$.data.links", MaxLinks, 0))
            {
                bool ok = Known(r, relays, x.From, p + ".from") & Known(r, relays, x.To, p + ".to");
                if (ok && x.From == x.To) { r.Add(p + ".to", ValidationCode.InvalidValue, "un lien mène à un autre lieu."); ok = false; }
                if (ok && links.Any(l => l.From == x.From && l.To == x.To)) { r.Add(p, ValidationCode.DuplicateId, $"lien « {x.From} » → « {x.To} » déjà donné."); ok = false; }
                if (x.Carrier is null) { Missing(r, p + ".carrier", "porteur"); ok = false; }
                else if (!CarrierKinds.Any(k => x.Carrier.StartsWith(k, StringComparison.Ordinal) && SavedRebuild.IsLocalId(x.Carrier.Substring(k.Length).Replace('.', '_'))))
                { r.Add(p + ".carrier", ValidationCode.InvalidValue, $"porteur « {x.Carrier} » mal formé : npc.…, trade.… ou cart.…"); ok = false; }
                else if (x.Carrier.StartsWith("npc.", StringComparison.Ordinal))
                {
                    if (references.Story != null && !references.Story.HasNpc(x.Carrier)) { r.Add(p + ".carrier", ValidationCode.UnknownReference, $"PNJ « {x.Carrier} » inconnu de l'histoire."); ok = false; }
                }
                else ok &= Text(TextPrefix + "carrier." + x.Carrier, p + ".carrier");
                int temper = Name(r, TemperNames, x.Temper, p + ".temper");
                ok &= Within(r, x.Leave, 0, MaxMinutes - 1, p + ".leave") & Within(r, x.Minutes, 1, MaxMinutes, p + ".minutes");
                if (ok && temper >= 0) links.Add(new RumorLink(x.From!, x.To!, x.Carrier!, (RumorTemper)temper, x.Leave!.Value, x.Minutes!.Value));
            }

            // Tous les lieux se rejoignent : une nouvelle peut arriver partout.
            if (r.IsValid)
                foreach (RumorRelay from in relays)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal) { from.Id };
                    var todo = new Stack<string>(seen);
                    while (todo.Count > 0)
                    {
                        string at = todo.Pop();
                        foreach (RumorLink l in links) if (l.From == at && seen.Add(l.To)) todo.Push(l.To);
                    }
                    if (seen.Count == relays.Count) continue;
                    r.Add("$.data.links", ValidationCode.InvalidValue, $"de « {from.Id} », aucune nouvelle n'arrive à : {string.Join(", ", relays.Select(o => o.Id).Where(o => !seen.Contains(o)))}.");
                }

            var places = new List<RumorPlace>();
            foreach ((RumorPlaceData x, string p) in Each(r, d.Places, "$.data.places", MaxPlaces, 1))
            {
                bool ok = Id(r, x.Place, p + ".place", places.Select(o => o.Place));
                if (ok && references.Zone != null && !references.Zone.Places.Any(z => z.Id == x.Place))
                { r.Add(p + ".place", ValidationCode.UnknownReference, $"lieu-dit « {x.Place} » inconnu de la zone."); ok = false; }
                if (ok && Text(TextPrefix + "place." + x.Place, p + ".place")) places.Add(new RumorPlace(x.Place!, x.Mistaken ?? false));
            }
            if (r.IsValid && places.Count(o => o.Mistaken) < 2)
                r.Add("$.data.places", ValidationCode.InvalidValue, "au moins deux lieux-dits « mistaken » : un étourdi doit pouvoir se tromper.");

            var beasts = new List<RumorBeast>();
            foreach ((RumorBeastData x, string p) in Each(r, d.Beasts, "$.data.beasts", MaxBeasts, 0))
            {
                bool ok = Id(r, x.Id, p + ".id", beasts.Select(o => o.Id)) & Within(r, x.Days, 1, MaxDays, p + ".days");
                List<string>? species = Names(r, x.Species, p + ".species");
                if (species != null && species.Count == 0) { Missing(r, p + ".species", "espèces du bestiaire"); ok = false; }
                if (species?.FirstOrDefault(s => beasts.Any(o => o.Species.Contains(s))) is string twice) { r.Add(p + ".species", ValidationCode.DuplicateId, $"espèce « {twice} » déjà à une autre famille."); ok = false; }
                if (x.Id != null) foreach (string part in new[] { "one", "many", "pack", "size1", "size2", "size3" }) ok &= Text(TextPrefix + "beast." + x.Id + "." + part, p + ".id");
                if (ok && species != null) beasts.Add(new RumorBeast(x.Id!, species, x.Days!.Value));
            }

            var deeds = new List<RumorDeedEntry>();
            foreach ((RumorDeedData x, string p) in Each(r, d.Deeds, "$.data.deeds", MaxDeeds, 0))
            {
                bool ok = Id(r, x.Id, p + ".id", deeds.Select(o => o.Id)) & At(r, x.X, x.Z, p) & Within(r, x.Days, 1, MaxDays, p + ".days");
                int form = Name(r, FormNames, x.Form, p + ".form"), truth = Name(r, TruthNames, x.Truth, p + ".truth");
                int moment = x.Moment is null ? 0 : Name(r, MomentNames, x.Moment, p + ".moment");
                if (new[] { x.Chronicle != null, x.Event != null, x.Contest != null, moment > 0 }.Count(b => b) != 1)
                { r.Add(p, ValidationCode.InvalidValue, "un fait a une source, une seule : chronicle, event, contest ou moment."); ok = false; }
                if (x.Chronicle != null && references.Chronicle != null && references.Chronicle.Entry(x.Chronicle) is null)
                { r.Add(p + ".chronicle", ValidationCode.UnknownReference, $"entrée « {x.Chronicle} » inconnue de la chronique."); ok = false; }
                bool won = x.Outcome == "won";
                if (x.Event is null ? x.Outcome != null : !won && x.Outcome != "lost") { r.Add(p + ".outcome", ValidationCode.InvalidValue, "issue d'un événement : won ou lost."); ok = false; }
                if (x.Event != null && references.Zone != null && !references.Zone.Events.Any(e => e.Id == x.Event))
                { r.Add(p + ".event", ValidationCode.UnknownReference, $"événement « {x.Event} » inconnu de la zone."); ok = false; }
                if (x.Contest != null && references.Story != null && !references.Story.HasContestKey(x.Contest))
                { r.Add(p + ".contest", ValidationCode.UnknownReference, $"concours « {x.Contest} » inconnu de l'histoire."); ok = false; }
                if (form == (int)RumorForm.Beast) { r.Add(p + ".form", ValidationCode.InvalidValue, "« beast » : réservé aux familles (beasts)."); ok = false; }
                if (form == (int)RumorForm.Loss != (truth == (int)RumorTruth.Danger)) { r.Add(p + ".truth", ValidationCode.InvalidValue, "un revers (loss) dit un danger, et lui seul : il ne se déforme pas."); ok = false; }
                if (x.Id != null) ok &= Text(TextPrefix + "deed." + x.Id + ".1", p + ".id") & Text(TextPrefix + "deed." + x.Id + ".short", p + ".id");
                if (ok && form >= 0 && truth >= 0 && moment >= 0)
                    deeds.Add(new RumorDeedEntry(x.Id!, x.Chronicle, x.Event, won, x.Contest, (RumorMoment)moment, (RumorForm)form, (RumorTruth)truth, x.X!.Value, x.Z!.Value, x.Days!.Value));
            }

            var leads = new List<RumorLead>();
            foreach ((RumorLeadData x, string p) in Each(r, d.Leads, "$.data.leads", MaxLeads, 0))
            {
                bool ok = Within(r, x.Level, 1, 1000, p + ".level");
                string? kind = LeadKinds.FirstOrDefault(k => x.Key != null && x.Key.StartsWith(k + ".", StringComparison.Ordinal) && SavedRebuild.IsLocalId(x.Key.Substring(k.Length + 1)));
                if (x.Key is null) { Missing(r, p + ".key", "cible"); ok = false; }
                else if (kind is null) { r.Add(p + ".key", ValidationCode.InvalidValue, $"cible « {x.Key} » mal formée : {string.Join(", ", LeadKinds)}, un point, un identifiant."); ok = false; }
                else if (leads.Any(l => l.Key == x.Key)) { r.Add(p + ".key", ValidationCode.DuplicateId, $"piste « {x.Key} » déjà donnée."); ok = false; }
                else if (!TargetKnown(references, kind, x.Key)) { r.Add(p + ".key", ValidationCode.UnknownReference, $"cible « {x.Key} » inconnue : une piste est toujours vraie."); ok = false; }
                else ok &= Text(TextPrefix + "lead." + x.Key, p + ".key");
                RumorPlace? place = places.FirstOrDefault(o => o.Place == x.Place);
                if (x.Place is null) { Missing(r, p + ".place", "lieu-dit"); ok = false; }
                else if (place is null) { r.Add(p + ".place", ValidationCode.UnknownReference, $"lieu-dit « {x.Place} » absent des lieux-dits des rumeurs (places)."); ok = false; }
                else if (x.Level != null && references.Zone?.Places.FirstOrDefault(z => z.Id == x.Place) is Place there && there.MinLevel > x.Level)
                { r.Add(p + ".level", ValidationCode.InvalidValue, $"niveau {x.Level} sous celui du lieu-dit ({there.MinLevel}) : la piste y mènerait trop tôt."); ok = false; }
                List<string>? from = Names(r, x.From, p + ".from"), facts = Names(r, x.Facts, p + ".facts"), passages = Names(r, x.Passages, p + ".passages");
                if (from != null && from.Count == 0) { Missing(r, p + ".from", "lieux où on la raconte"); ok = false; }
                if (from != null) foreach (string f in from) ok &= Known(r, relays, f, p + ".from");
                if (facts?.FirstOrDefault(f => !StoryValidator.IsFactId(f)) is string bad) { r.Add(p + ".facts", ValidationCode.InvalidValue, $"fait « {bad} » mal formé : « fact.… »."); ok = false; }
                if (references.Zone != null && passages?.FirstOrDefault(f => !references.Zone.Passages.Any(o => o.Id == f)) is string shut)
                { r.Add(p + ".passages", ValidationCode.UnknownReference, $"passage « {shut} » inconnu de la zone."); ok = false; }
                if (ok && from != null && facts != null && passages != null) leads.Add(new RumorLead(x.Key!, x.Place!, x.Level!.Value, from, facts, passages));
            }

            return new RumorsLoadResult(r, r.IsValid ? new RumorsBook(document.ContentVersion!, relays, links, places, beasts, deeds, leads) : null);
        }

        private static bool TargetKnown(RumorsReferences references, string kind, string key)
        {
            string id = key.Substring(kind.Length + 1);
            if (kind == "rare") return references.Rares is null || references.Rares.ById(id) != null;
            if (kind == "event") return references.Zone is null || references.Zone.Events.Any(e => e.Id == id);
            if (kind == "contest") return true;   // le concours du lac : au catalogue de la pêche, absent des données d'essai réduites
            return references.Exploration is null || references.Exploration.Of(key) != null;
        }

        private static IEnumerable<(T Item, string Path)> Each<T>(ValidationReport r, List<T?>? list, string path, int max, int min) where T : class
        {
            if (list is null) { Missing(r, path, "liste"); yield break; }
            if (list.Count < min || list.Count > max) { r.Add(path, ValidationCode.OutOfRange, $"de {min} à {max} lignes."); yield break; }
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (list[i] is T x) yield return (x, p);
                else Missing(r, p, "ligne");
            }
        }

        private static bool Id(ValidationReport r, string? id, string path, IEnumerable<string> taken)
        {
            if (id is null) { Missing(r, path, "identifiant"); return false; }
            if (!SavedRebuild.IsLocalId(id)) { r.Add(path, ValidationCode.InvalidValue, $"identifiant « {id} » invalide : minuscules, chiffres et « _ »."); return false; }
            if (taken.Contains(id)) { r.Add(path, ValidationCode.DuplicateId, $"« {id} » déjà donné plus haut."); return false; }
            return true;
        }

        private static bool Known(ValidationReport r, List<RumorRelay> relays, string? id, string path)
        {
            if (id is null) { Missing(r, path, "lieu"); return false; }
            if (relays.Any(o => o.Id == id)) return true;
            r.Add(path, ValidationCode.UnknownReference, $"lieu « {id} » inconnu (relays).");
            return false;
        }

        private static bool At(ValidationReport r, int? x, int? z, string path) =>
            Within(r, x, -MaxCoordinate, MaxCoordinate, path + ".x") & Within(r, z, -MaxCoordinate, MaxCoordinate, path + ".z");

        private static bool Within(ValidationReport r, int? value, int min, int max, string path)
        {
            if (value is null) { Missing(r, path, "nombre entier"); return false; }
            if (value >= min && value <= max) return true;
            r.Add(path, ValidationCode.OutOfRange, $"de {min} à {max}.");
            return false;
        }

        private static int Name(ValidationReport r, IReadOnlyList<string> names, string? value, string path)
        {
            if (value is null) { Missing(r, path, "mot"); return -1; }
            for (int i = 0; i < names.Count; i++) if (names[i] == value) return i;
            r.Add(path, ValidationCode.InvalidValue, $"« {value} » inconnu : {string.Join(", ", names)}.");
            return -1;
        }

        private static List<string>? Names(ValidationReport r, List<string?>? list, string path)
        {
            var result = new List<string>();
            if (list is null) return result;
            if (list.Count > MaxNames) { r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxNames}."); return null; }
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is string s) || s.Length == 0 || s.Length > 128) { r.Add($"{path}[{i}]", ValidationCode.InvalidValue, "identifiant attendu."); return null; }
                if (result.Contains(s)) { r.Add($"{path}[{i}]", ValidationCode.DuplicateId, $"« {s} » en double."); return null; }
                result.Add(s);
            }
            return result;
        }

        private static void Missing(ValidationReport r, string path, string what) => r.Add(path, ValidationCode.MissingField, $"{what} : obligatoire.");
    }
}
