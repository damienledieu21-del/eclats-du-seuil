using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Collections;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Collections;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Chronicle
{
    // V3.24.2 (« Les Vallons se souviennent de toi », décision de Damien du 19 décembre 2026) : documents tels que lus (kind: "chronicle",
    // data/v0/world/chronicle.json), avant le validateur unique (ChronicleValidator). La forme seulement, par le lecteur JSON strict.

    public sealed class ChronicleDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public ChronicleData? Data { get; set; }
    }

    public sealed class ChronicleData
    {
        public ChronicleBoardData? Board { get; set; }
        public List<ChronicleEntryData?>? Entries { get; set; }
        public List<ChronicleMarkData?>? Marks { get; set; }
    }

    public sealed class ChronicleBoardData
    {
        public string? Zone { get; set; }
        public PointData? At { get; set; }
        public PointData? Facing { get; set; }
        public string? Name { get; set; }
    }

    public sealed class ChronicleEntryData
    {
        public string? Id { get; set; }
        public string? Fact { get; set; }
        public string? Quest { get; set; }
        public string? Exploit { get; set; }
        public string? Text { get; set; }
    }

    public sealed class ChronicleMarkData
    {
        public string? Id { get; set; }
        public string? Zone { get; set; }
        public PointData? At { get; set; }
        public PointData? Facing { get; set; }
        public string? Look { get; set; }
        public List<string?>? Facts { get; set; }
        public List<string?>? NotFacts { get; set; }
        public List<string?>? Quests { get; set; }
        public string? NotFestival { get; set; }
    }

    // --- Catalogue validé --------------------------------------------------------------------------------------------------------

    /// <summary>V3.24.2 : allure d'une trace de tes choix dans le monde (décor seulement, dessiné par l'affichage, sans obstacle).</summary>
    public enum ChronicleMarkLook
    {
        /// <summary>Des feux de camp (la bande de Mâchefer qui guette, sur la crête).</summary>
        Fires = 0,

        /// <summary>Une peau tendue sur un cadre (le loup blanc, chez Gaspard).</summary>
        Pelt = 1,

        /// <summary>Une cachette vide : paillasse, couverture et caisse renversée (Colin parti).</summary>
        EmptyHideout = 2,

        /// <summary>Un cairn de pierres levées (un souvenir, un lieu apaisé).</summary>
        Cairn = 3,

        /// <summary>Version 3 (V3.25.6) : le banc des noces, avec sa petite plaque.</summary>
        WeddingBench = 4,

        /// <summary>Version 3 (V3.25.6) : les deux fers à cheval, au-dessus de la porte de la guilde.</summary>
        Horseshoes = 5,
    }

    /// <summary>V3.24.2 : le panneau de la chronique, sur une place (on le lit avec la touche d'action, à <see cref="ChronicleValidator.ReadRange"/> près).</summary>
    public sealed class ChronicleBoard
    {
        public string Zone { get; }
        public GroundVector At { get; }
        public GroundVector Facing { get; }

        /// <summary>Nom du panneau (texte).</summary>
        public string Name { get; }

        internal ChronicleBoard(string zone, GroundVector at, GroundVector facing, string name)
        {
            Zone = zone;
            At = at;
            Facing = facing;
            Name = name;
        }
    }

    /// <summary>
    /// V3.24.2 : une entrée possible de la chronique : un exploit marquant, réglé quand son fait est connu (<see cref="Fact"/>) ou sa quête
    /// finie (<see cref="Quest"/>), ou (version 2) son haut fait obtenu (<see cref="Exploit"/>), un seul des trois. Écrite une seule fois, avec le jour du monde, dans l'ordre du catalogue pour un même tick.
    /// </summary>
    public sealed class ChronicleEntry
    {
        public string Id { get; }
        public string? Fact { get; }
        public string? Quest { get; }

        /// <summary>Version 2 : haut fait des collections qui règle l'entrée (celui d'un titre, par exemple).</summary>
        public string? Exploit { get; }

        /// <summary>Texte de l'entrée, à la troisième personne (« l'Éveillé a… »).</summary>
        public string Text { get; }

        internal ChronicleEntry(string id, string? fact, string? quest, string? exploit, string text)
        {
            Exploit = exploit;
            Id = id;
            Fact = fact;
            Quest = quest;
            Text = text;
        }
    }

    /// <summary>
    /// V3.24.2 : une trace durable d'un choix, visible dans le monde quand tous ses faits sont connus (<see cref="Facts"/>), aucun de
    /// <see cref="NotFacts"/>, et toutes ses quêtes finies (<see cref="Quests"/>). Décor seulement : aucun obstacle, aucune règle.
    /// </summary>
    public sealed class ChronicleMark
    {
        public string Id { get; }
        public string Zone { get; }
        public GroundVector At { get; }
        public GroundVector Facing { get; }
        public ChronicleMarkLook Look { get; }
        public IReadOnlyList<string> Facts { get; }
        public IReadOnlyList<string> NotFacts { get; }
        public IReadOnlyList<string> Quests { get; }

        /// <summary>Version 3 : fête (ou noce) pendant laquelle la trace ne se montre pas encore (son décor à elle tient la place) ; null : toujours.</summary>
        public string? NotFestival { get; }

        internal ChronicleMark(string id, string zone, GroundVector at, GroundVector facing, ChronicleMarkLook look, IEnumerable<string> facts,
            IEnumerable<string> notFacts, IEnumerable<string> quests, string? notFestival = null)
        {
            NotFestival = notFestival;
            Id = id;
            Zone = zone;
            At = at;
            Facing = facing;
            Look = look;
            Facts = Frozen.List(facts, nameof(facts));
            NotFacts = Frozen.List(notFacts, nameof(notFacts));
            Quests = Frozen.List(quests, nameof(quests));
        }
    }

    /// <summary>V3.24.2 : le catalogue de la chronique, validé (immuable).</summary>
    public sealed class ChronicleBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public ChronicleBoard Board { get; }
        public IReadOnlyList<ChronicleEntry> Entries { get; }
        public IReadOnlyList<ChronicleMark> Marks { get; }

        internal ChronicleBook(int schemaVersion, string contentVersion, ChronicleBoard board, IEnumerable<ChronicleEntry> entries, IEnumerable<ChronicleMark> marks)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Board = board;
            Entries = Frozen.List(entries, nameof(entries));
            Marks = Frozen.List(marks, nameof(marks));
        }

        public ChronicleEntry? Entry(string id)
        {
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].Id == id) return Entries[i];
            return null;
        }
    }

    public sealed class ChronicleLoadResult
    {
        public ValidationReport Report { get; }
        public ChronicleBook? Book { get; }
        public bool IsValid => Book != null;

        internal ChronicleLoadResult(ValidationReport report, ChronicleBook? book)
        {
            Report = report;
            Book = book;
        }
    }

    /// <summary>
    /// V3.24.2 : validateur unique du catalogue de la chronique (<c>kind: "chronicle"</c>, versions 1 à 3), au chemin précis : panneau dans une zone
    /// reliée, entrées (identifiant unique, un fait ou une quête connue de l'histoire, ou en version 2 un haut fait connu des collections, texte connu), traces (zone reliée, place dans les
    /// bornes, allure connue, conditions bien formées, au moins une ; en version 3, deux allures de plus et une fête pendant laquelle elle attend).
    /// </summary>
    public static class ChronicleValidator
    {
        public const string Kind = "chronicle";
        /// <remarks>
        /// Version 2 : une entrée peut être réglée par un haut fait (<c>exploit</c>). Version 3 (V3.25.6) : allures <c>wedding_bench</c> et
        /// <c>horseshoes</c>, et <c>notFestival</c> sur une trace. Les versions 1 et 2 restent lues.
        /// </remarks>
        public const int CurrentSchemaVersion = 3;

        /// <summary>Version de la condition <c>exploit</c> d'une entrée.</summary>
        public const int ExploitSince = 2;

        /// <summary>Version des allures des noces et de <c>notFestival</c> d'une trace.</summary>
        public const int WeddingSince = 3;

        /// <summary>Allures lues avant la version 3 : les premières de <see cref="LookNames"/>.</summary>
        public const int FirstLooks = 4;

        /// <summary>Entrées au plus (celles de la sauvegarde), traces au plus, conditions au plus par trace.</summary>
        public const int MaxEntries = SavedChronicle.MaxEntries, MaxMarks = 64, MaxConditions = 8;

        /// <summary>On lit le panneau à 3 m près (la portée de parole).</summary>
        public static readonly Fixed ReadRange = Fixed.FromInt(3);

        public static IReadOnlyList<string> LookNames { get; } = Array.AsReadOnly(new[] { "fires", "pelt", "empty_hideout", "cairn", "wedding_bench", "horseshoes" });

        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex ExploitId = new Regex(@"^exploit(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex FestivalId = new Regex(@"^festival(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);
        private static readonly Regex QuestId = new Regex(@"^quest(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <param name="zones">Zones reliées.</param>
        /// <param name="texts">Textes du jeu (null : clés non vérifiées).</param>
        /// <param name="story">Histoire (null : quêtes non vérifiées).</param>
        /// <param name="collections">Collections (null : hauts faits non vérifiés).</param>
        public static ChronicleLoadResult Validate(ChronicleDocument document, IReadOnlyList<ZoneDefinition> zones, TextCatalog? texts, StoryBook? story,
            ValidationReport? report = null, CollectionsBook? collections = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            ValidationReport r = report ?? new ValidationReport();
            int version = document.SchemaVersion is int v && v >= 1 && v < CurrentSchemaVersion ? v : CurrentSchemaVersion;   // les versions d'avant restent lues
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new ChronicleLoadResult(r, null);
            if (!(document.Data is ChronicleData d)) { Missing(r, "$.data", "données"); return new ChronicleLoadResult(r, null); }
            var known = new HashSet<string>(zones.Select(z => z.Id), StringComparer.Ordinal);

            ChronicleBoard? board = null;
            if (d.Board is null) Missing(r, "$.data.board", "panneau de la chronique");
            else
            {
                const string bp = "$.data.board";
                bool ok = Zone(r, known, d.Board.Zone, bp + ".zone");
                GroundVector? at = Point(r, d.Board.At, bp + ".at", "place");
                GroundVector? facing = Direction(r, d.Board.Facing, bp + ".facing");
                ok &= Text(r, texts, d.Board.Name, bp + ".name", "nom du panneau");
                if (ok && at is GroundVector a && facing is GroundVector f) board = new ChronicleBoard(d.Board.Zone!, a, f, d.Board.Name!);
            }

            var entries = new List<ChronicleEntry>();
            if (d.Entries is null) Missing(r, "$.data.entries", "entrées de la chronique");
            else if (d.Entries.Count < 1 || d.Entries.Count > MaxEntries) r.Add("$.data.entries", ValidationCode.OutOfRange, $"de 1 à {MaxEntries} entrées.");
            else
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var subjects = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < d.Entries.Count; i++)
                {
                    string p = $"$.data.entries[{i}]";
                    if (!(d.Entries[i] is ChronicleEntryData x)) { Missing(r, p, "entrée"); continue; }
                    bool ok = true;
                    if (x.Id is null) { Missing(r, p + ".id", "identifiant"); ok = false; }
                    else if (!SavedRebuild.IsLocalId(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » invalide : minuscules, chiffres et « _ », 64 caractères au plus."); ok = false; }
                    else if (!ids.Add(x.Id)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"entrée « {x.Id} » déjà donnée plus haut."); ok = false; }
                    if (x.Exploit != null && document.SchemaVersion < ExploitSince)
                    { r.Add(p + ".exploit", ValidationCode.UnknownField, $"« exploit » : version {ExploitSince} de la chronique."); ok = false; }
                    else if ((x.Fact != null ? 1 : 0) + (x.Quest != null ? 1 : 0) + (x.Exploit != null ? 1 : 0) != 1)
                    { r.Add(p, ValidationCode.InvalidValue, "une entrée est réglée par un fait (fact), une quête finie (quest) ou un haut fait (exploit), un seul."); ok = false; }
                    else if (x.Exploit != null)
                    {
                        if (x.Exploit.Length > 200 || !ExploitId.IsMatch(x.Exploit)) { r.Add(p + ".exploit", ValidationCode.InvalidValue, $"haut fait « {x.Exploit} » mal formé : « exploit.… »."); ok = false; }
                        else if (collections != null && collections.ExploitById(x.Exploit) is null) { r.Add(p + ".exploit", ValidationCode.UnknownReference, $"haut fait « {x.Exploit} » inconnu des collections."); ok = false; }
                        else if (!subjects.Add(x.Exploit)) { r.Add(p + ".exploit", ValidationCode.DuplicateId, $"le haut fait « {x.Exploit} » règle déjà une entrée plus haut."); ok = false; }
                    }
                    else if (x.Fact != null)
                    {
                        if (!StoryValidator.IsFactId(x.Fact)) { r.Add(p + ".fact", ValidationCode.InvalidValue, $"fait « {x.Fact} » mal formé : « fact.… »."); ok = false; }
                        else if (!subjects.Add(x.Fact)) { r.Add(p + ".fact", ValidationCode.DuplicateId, $"le fait « {x.Fact} » règle déjà une entrée plus haut."); ok = false; }
                    }
                    else if (!QuestOk(r, story, x.Quest!, p + ".quest")) ok = false;
                    else if (!subjects.Add(x.Quest!)) { r.Add(p + ".quest", ValidationCode.DuplicateId, $"la quête « {x.Quest} » règle déjà une entrée plus haut."); ok = false; }
                    ok &= Text(r, texts, x.Text, p + ".text", "texte de l'entrée");
                    if (ok) entries.Add(new ChronicleEntry(x.Id!, x.Fact, x.Quest, x.Exploit, x.Text!));
                }
            }

            var marks = new List<ChronicleMark>();
            if (d.Marks != null)
            {
                if (d.Marks.Count > MaxMarks) r.Add("$.data.marks", ValidationCode.LimitExceeded, $"au plus {MaxMarks} traces.");
                else
                {
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < d.Marks.Count; i++)
                    {
                        string p = $"$.data.marks[{i}]";
                        if (!(d.Marks[i] is ChronicleMarkData x)) { Missing(r, p, "trace"); continue; }
                        bool ok = true;
                        if (x.Id is null) { Missing(r, p + ".id", "identifiant"); ok = false; }
                        else if (!SavedRebuild.IsLocalId(x.Id)) { r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {x.Id} » invalide."); ok = false; }
                        else if (!ids.Add(x.Id)) { r.Add(p + ".id", ValidationCode.DuplicateId, $"trace « {x.Id} » déjà donnée plus haut."); ok = false; }
                        ok &= Zone(r, known, x.Zone, p + ".zone");
                        GroundVector? at = Point(r, x.At, p + ".at", "place");
                        GroundVector? facing = x.Facing is null ? new GroundVector(Fixed.Zero, Fixed.One) : Direction(r, x.Facing, p + ".facing");
                        int look = -1;
                        if (x.Look is null) { Missing(r, p + ".look", "allure"); ok = false; }
                        else if ((look = IndexOf(LookNames, x.Look)) < 0) { r.Add(p + ".look", ValidationCode.InvalidValue, $"allure « {x.Look} » inconnue : {string.Join(", ", LookNames)}."); ok = false; }
                        else if (look >= FirstLooks && version < WeddingSince) { r.Add(p + ".look", ValidationCode.InvalidValue, $"allure « {x.Look} » : version {WeddingSince} de la chronique."); ok = false; }
                        if (x.NotFestival != null) ok &= FestivalOk(r, story, x.NotFestival, version, p + ".notFestival");
                        List<string>? facts = Facts(r, x.Facts, p + ".facts");
                        List<string>? notFacts = Facts(r, x.NotFacts, p + ".notFacts");
                        List<string>? quests = Quests(r, story, x.Quests, p + ".quests");
                        if (facts is null || notFacts is null || quests is null) ok = false;
                        else if (facts.Count + quests.Count == 0)
                        { r.Add(p, ValidationCode.InvalidValue, "une trace attend au moins un fait (facts) ou une quête finie (quests) : sinon elle n'est pas un écho de tes choix."); ok = false; }
                        else if (facts.Intersect(notFacts, StringComparer.Ordinal).FirstOrDefault() is string both)
                        { r.Add(p + ".notFacts", ValidationCode.InvalidValue, $"le fait « {both} » est à la fois voulu et refusé : la trace ne se montrerait jamais."); ok = false; }
                        if (ok && at is GroundVector a && facing is GroundVector f)
                            marks.Add(new ChronicleMark(x.Id!, x.Zone!, a, f, (ChronicleMarkLook)look, facts!, notFacts!, quests!, x.NotFestival));
                    }
                }
            }

            if (!r.IsValid || board is null) return new ChronicleLoadResult(r, null);
            return new ChronicleLoadResult(r, new ChronicleBook(document.SchemaVersion!.Value, document.ContentVersion!, board, entries, marks));
        }

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
            return -1;
        }

        private static bool Zone(ValidationReport r, HashSet<string> known, string? zone, string path)
        {
            if (zone is null) { Missing(r, path, "zone"); return false; }
            if (!known.Contains(zone)) { r.Add(path, ValidationCode.UnknownReference, $"zone « {zone} » inconnue (zones reliées : {string.Join(", ", known.OrderBy(z => z, StringComparer.Ordinal))})."); return false; }
            return true;
        }

        private static GroundVector? Point(ValidationReport r, PointData? point, string path, string what)
        {
            if (point is null) { Missing(r, path, what); return null; }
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

        private static List<string>? Facts(ValidationReport r, List<string?>? list, string path)
        {
            var result = new List<string>();
            if (list is null) return result;
            if (list.Count < 1 || list.Count > MaxConditions) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxConditions} faits (absent : aucun)."); return null; }
            for (int i = 0; i < list.Count; i++)
            {
                string? f = list[i];
                if (f is null || !StoryValidator.IsFactId(f)) { r.Add($"{path}[{i}]", ValidationCode.InvalidValue, $"fait « {f} » mal formé : « fact.… »."); return null; }
                if (result.Contains(f)) { r.Add($"{path}[{i}]", ValidationCode.DuplicateId, $"fait « {f} » en double."); return null; }
                result.Add(f);
            }
            return result;
        }

        private static List<string>? Quests(ValidationReport r, StoryBook? story, List<string?>? list, string path)
        {
            var result = new List<string>();
            if (list is null) return result;
            if (list.Count < 1 || list.Count > MaxConditions) { r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxConditions} quêtes (absent : aucune)."); return null; }
            for (int i = 0; i < list.Count; i++)
            {
                string? q = list[i];
                if (q is null || !QuestOk(r, story, q, $"{path}[{i}]")) return null;
                if (result.Contains(q)) { r.Add($"{path}[{i}]", ValidationCode.DuplicateId, $"quête « {q} » en double."); return null; }
                result.Add(q);
            }
            return result;
        }

        private static bool FestivalOk(ValidationReport r, StoryBook? story, string festival, int version, string path)
        {
            if (version < WeddingSince) { r.Add(path, ValidationCode.UnknownField, $"« notFestival » : version {WeddingSince} de la chronique."); return false; }
            if (festival.Length > 200 || !FestivalId.IsMatch(festival)) { r.Add(path, ValidationCode.InvalidValue, $"fête « {festival} » mal formée : « festival.… »."); return false; }
            if (story != null && !story.Festivals.Any(f => f.Id == festival)) { r.Add(path, ValidationCode.UnknownReference, $"fête « {festival} » inconnue de l'histoire."); return false; }
            return true;
        }

        private static bool QuestOk(ValidationReport r, StoryBook? story, string quest, string path)
        {
            if (quest.Length > 200 || !QuestId.IsMatch(quest)) { r.Add(path, ValidationCode.InvalidValue, $"quête « {quest} » mal formée : « quest.… »."); return false; }
            if (story != null && !story.HasQuest(quest)) { r.Add(path, ValidationCode.UnknownReference, $"quête « {quest} » inconnue de l'histoire."); return false; }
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
