using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Guild;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.Data.Story
{
    public sealed class TextsLoadResult
    {
        public ValidationReport Report { get; }
        public TextCatalog? Texts { get; }
        public bool IsValid => Texts != null;

        internal TextsLoadResult(ValidationReport report, TextCatalog? texts)
        {
            Report = report;
            Texts = texts;
        }
    }

    public sealed class StoryLoadResult
    {
        public ValidationReport Report { get; }
        public StoryBook? Story { get; }
        public bool IsValid => Story != null;

        internal StoryLoadResult(ValidationReport report, StoryBook? story)
        {
            Report = report;
            Story = story;
        }
    }

    /// <summary>Sous-lot 12.5 (cadrage Q37) : validateur unique des textes d'une langue (<c>kind: "texts"</c>).</summary>
    public static class TextsValidator
    {
        public const string Kind = "texts";
        public const int CurrentSchemaVersion = 1;
        public const int MaxEntries = 10_000, MaxLength = 2_000;

        private static readonly Regex Language = new Regex(@"^[a-z]{2}\z", RegexOptions.CultureInvariant);
        private static readonly Regex Key = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        public static bool IsKey(string? key) => key != null && key.Length <= 200 && Key.IsMatch(key);

        public static TextsLoadResult Validate(TextsDocument document, ValidationReport? report = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            report ??= new ValidationReport();
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, CurrentSchemaVersion, report))
                return new TextsLoadResult(report, null);
            TextsData? d = document.Data;
            if (d is null) { Missing(report, "$.data", "langue et textes"); return new TextsLoadResult(report, null); }
            if (d.Language is null) Missing(report, "$.data.language", "langue, « fr » ou « en »");
            else if (!Language.IsMatch(d.Language)) report.Add("$.data.language", ValidationCode.InvalidValue, "langue en deux lettres minuscules attendue.");
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            if (d.Entries is null) Missing(report, "$.data.entries", "textes par clé");
            else
            {
                if (d.Entries.Count > MaxEntries) report.Add("$.data.entries", ValidationCode.LimitExceeded, $"{d.Entries.Count} textes, au plus {MaxEntries}.");
                foreach (KeyValuePair<string, string?> e in d.Entries)
                {
                    string path = "$.data.entries." + e.Key;
                    if (!IsKey(e.Key)) report.Add(path, ValidationCode.InvalidValue, "clé invalide : « text. » puis minuscules, chiffres, « _ » et « . ».");
                    else if (string.IsNullOrWhiteSpace(e.Value)) Missing(report, path, "texte");
                    else if (e.Value!.Length > MaxLength) report.Add(path, ValidationCode.OutOfRange, $"texte de plus de {MaxLength} caractères.");
                    // Même règle que la revue Codex de la PR #44 : une clé une seule fois (catalogue construit en objets publics).
                    else if (entries.ContainsKey(e.Key)) report.Add(path, ValidationCode.DuplicateId, $"clé « {e.Key} » déjà donnée plus haut.");
                    else entries[e.Key] = e.Value;
                }
            }
            if (!report.IsValid || document.ContentVersion is null) return new TextsLoadResult(report, null);
            return new TextsLoadResult(report, new TextCatalog(d.Language!, document.ContentVersion, entries));
        }

        internal static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }

    /// <summary>
    /// Sous-lot 12.5 : validateur unique de l'histoire (<c>kind: "story"</c>), contre les textes, la zone et le catalogue des objets :
    /// identifiants uniques et bien formés, textes existants, références connues (PNJ, dialogues, nœuds, quêtes, étapes, lieux, passages,
    /// populations, objets, découvertes), valeurs bornées, et chaque fait attendu (condition ou objectif) appris par au moins un effet.
    /// </summary>
    public static class StoryValidator
    {
        public const string Kind = "story";

        /// <summary>
        /// Version 1 (sous-lot 12.5) : PNJ, dialogues, quêtes, découvertes. Version 2 (sous-lot V1.1) : effet <c>giveMoney</c> (pièces de
        /// cuivre données à la bourse, de 1 à <see cref="MaxMoney"/>). Version 3 (sous-lot V1.6) : catégorie de quête obligatoire
        /// (<c>category</c> : « main » ou « side »), conditions d'ouverture (<c>requires</c>) et récompenses au choix (<c>rewardChoice</c>,
        /// deux ou trois <c>giveItem</c>) facultatives ; objectifs <c>talk</c>, <c>deliver</c> (avec <c>npc</c>), <c>defeatFamily</c>,
        /// <c>equipped</c> ; effet <c>takeMoney</c> ; condition <c>levelAtLeast</c> ; zone facultative d'un PNJ (<c>zone</c> : un intérieur) ;
        /// étape « reward » réservée. Version 4 (sous-lot V1.7) : objectif <c>guildRank</c> (atteindre un rang de la Guilde des aventuriers),
        /// effet <c>giveGuildPoints</c> (points de guilde, de 1 à <see cref="GuildRanks.MaxAward"/>) et condition <c>guildRankAtLeast</c>.
        /// Version 5 (sous-lot V1.9.3b) : objectif <c>craftQuality</c> (avoir fabriqué un équipement d'une qualité minimale : <c>id</c> de
        /// l'objet, qui prend une qualité, <c>quality</c> « superior » ou « masterwork », <c>value</c> nombre d'instances) ; le champ
        /// <c>quality</c> n'appartient qu'à cet objectif. Un fichier en version 4 (<see cref="PreviousSchemaVersion"/>) reste lu tel quel (il
        /// ne connaît pas <c>craftQuality</c>) ; une version plus ancienne est refusée (pré-alpha : aucune migration des fichiers de données).
        /// Version 6 (sous-lot V1.9.6, ouverture du chapitre 1) : objectif <c>practice</c> (un geste de combat du joueur : <c>id</c> parmi
        /// <see cref="PracticeActions"/>, <c>value</c> nombre de fois, de 1 à <see cref="MaxPractice"/>) et liste facultative <c>scenes</c>
        /// (scènes jouées dans un intérieur : <c>id</c> « scene.… », <c>zone</c>, <c>actor</c>, <c>start</c>, <c>end</c>, <c>text</c>,
        /// <c>back</c> ; voir <see cref="Scene"/>). Les versions 4 et 5 restent lues telles quelles (elles ne connaissent ni l'un ni l'autre).
        /// Version 7 (sous-lot V1.9.7, chapitre 1 enrichi, suite) : effet <c>skipQuest</c> (<c>id</c> d'une quête, sans valeur : la quête en
        /// cours est finie sans ses effets restants ni sa récompense ; voir <see cref="EffectKind.SkipQuest"/>). Les versions 4, 5 et 6 restent
        /// lues telles quelles (elles ne le connaissent pas).
        /// Version 8 (sous-lot V2.2, météo) : condition <c>weather</c> (<c>id</c> parmi <see cref="Weathers"/>, sans valeur ni étape : le temps
        /// qu'il fait dehors). Les versions 4 à 7 restent lues telles quelles (elles ne la connaissent pas).
        /// Version 9 (sous-lot V2.3, villageois qui suivent leur journée) : emploi du temps facultatif d'un PNJ (<c>schedule</c> : créneaux
        /// <c>at</c> « HH:MM » croissants, <c>activity</c>, <c>position</c>, abri facultatif sous la pluie <c>rain</c> : <c>activity</c>,
        /// <c>position</c>), condition <c>activity</c> (<c>id</c> d'un PNJ qui a un emploi du temps, <c>step</c> une de ses activités) et
        /// répliques facultatives d'un nœud selon le moment (<c>lines</c> : <c>conditions</c>, au moins une, et <c>text</c>). Les versions 4 à 8
        /// restent lues telles quelles (elles ne les connaissent pas).
        /// Version 10 (sous-lot V2.3.1, PNJ qui changent de lieu) : zone facultative d'un créneau (<c>schedule[i].zone</c>) : le PNJ se tient
        /// ailleurs que chez lui pendant ce créneau (un intérieur relié à la zone de l'histoire par une porte dans chaque sens, ou la zone de
        /// l'histoire pour un PNJ d'un intérieur) ; sa place et son abri sont dans cette zone. Les versions 4 à 9 restent lues telles quelles.
        /// </summary>
        /// <remarks>Version 11 (sous-lot V2.6.1, « suites du Seuil ») : jusqu'à <see cref="MaxEntries"/> (32) répliques par dialogue (16 en
        /// versions 10 et antérieures, <see cref="MaxEntriesBefore11"/>) ; objectif <c>purify</c> (<c>id</c> une faille à cicatrice de la zone,
        /// <c>value</c> le nombre de cicatrices purifiées pendant l'étape) ; conditions <c>scarsAtLeast</c> et <c>scarsBelow</c> (<c>id</c> une
        /// faille à cicatrice, <c>value</c> de 0 à <see cref="EdS.Data.Saves.SavedScar.MaxEntries"/> : cicatrices gardées de cette faille). Les
        /// versions 4 à 10 restent lues telles quelles.</remarks>
        /// <remarks>Version 12 (sous-lot V2.7, réputation) : conditions <c>reputationAtLeast</c> et <c>reputationBelow</c> (<c>id</c> une faction
        /// de <see cref="Reputations.Factions"/>, <c>value</c> de <see cref="Reputations.Min"/> à <see cref="Reputations.Max"/>), <c>standing</c>
        /// et <c>standingAtLeast</c> (<c>id</c> une faction, <c>step</c> un palier de <see cref="Reputations.Tiers"/>) ; effet <c>reputation</c>
        /// (<c>id</c> une faction, <c>value</c> non nulle, au plus <see cref="Reputations.MaxEffect"/> en valeur absolue) ; section facultative
        /// <c>reputation</c> (<see cref="ReputationRules"/> : <c>links</c>, <c>acts</c>, <c>defeated</c>, <c>events</c>, <c>prices</c>). Les
        /// versions 4 à 11 restent lues telles quelles (elles ne connaissent rien de cela).</remarks>
        /// <remarks>Version 13 (sous-lot V2.10, marchands vivants et fêtes du bourg) : section facultative <c>festivals</c> (fêtes du bourg :
        /// <c>id</c> « festival.… », <c>name</c>, soit <c>weekday</c> de 0 à 6, soit <c>season</c> et <c>day</c> de 0 à 27, <c>from</c> et
        /// <c>to</c> « HH:MM » croissantes, <c>guests</c> : <c>npc</c>, <c>position</c>, <c>activity</c>) ; <c>festivals</c> facultatives d'un PNJ
        /// (PNJ de passage, là seulement pendant ces fêtes) ; conditions <c>festival</c> (<c>id</c> une fête ou « any ») et <c>contestOpen</c>
        /// (<c>id</c> une fête) ; effet <c>contest</c> (<c>id</c> une fête, dans une réponse qui demande <c>contestOpen</c> de cette fête). Les
        /// versions 4 à 12 restent lues telles quelles.</remarks>
        /// <remarks>Version 14 (fêtes aux vraies dates ; décision de Damien du 29 octobre 2026, sujet 12, et saisons du 15 novembre 2026) :
        /// <c>date</c> facultative d'une fête annuelle (<c>month</c> de 1 à 12, <c>day</c> valable toute année, <c>days</c> de 7 à 14) : quand
        /// l'hôte fournit la date réelle, la fête a lieu du jour dit, pendant <c>days</c> jours (heure de Paris), chaque jour du monde de
        /// <c>from</c> à <c>to</c> ; sans date fournie, elle garde son jour du calendrier du jeu. Deux fêtes datées ne se chevauchent pas.
        /// La version 13 reste lue telle quelle.</remarks>
        /// <remarks>Version 15 (concours de pâtisserie, décision de Damien du 15 novembre 2026) : condition <c>hasSigned</c> (<c>id</c> une
        /// pâtisserie de concours du catalogue, <c>quality</c> facultative « normal », « superior » ou « masterwork » : le personnage en a une
        /// de sa main, de cette qualité, ou de toute qualité sans <c>quality</c>) et effet <c>present</c> (<c>id</c> et <c>quality</c>
        /// obligatoire : il en présente une de sa main, de cette qualité exacte ; dans une réponse de dialogue seulement, qui demande
        /// <c>hasSigned</c> du même objet et de la même qualité). La version 14 reste lue telle quelle.</remarks>
        /// <remarks>Version 16 (décision de Damien du 16 novembre 2026 : à une même fête, le tir d'Aldric et le concours de pâtisserie de
        /// Firmin ne se ferment plus l'un l'autre) : <c>lane</c> facultatif sur une condition <c>contestOpen</c> et un effet <c>contest</c>
        /// (nom <c>[a-z0-9_]</c>, 32 caractères au plus) : une piste de concours de la fête, avec son propre « un par fête et par an » (clé
        /// « fête.piste » dans <c>story.festivals</c> de la sauvegarde, format inchangé). La version 15 reste lue telle quelle.</remarks>
        /// <remarks>Version 17 (V2.57, quêtes et dialogues des Vallons) : condition <c>season</c> (<c>id</c> parmi <see cref="Seasons"/>),
        /// conditions <c>corruptionAtLeast</c> et <c>corruptionBelow</c> (sans <c>id</c>, <c>value</c> de 0 à <see cref="MaxCorruptedLands"/> :
        /// terres corrompues aujourd'hui) ; les objectifs <c>reach</c>, <c>defeat</c>, <c>defeatFamily</c> et la condition <c>inPlace</c>
        /// visent aussi les lieux et les créatures des zones reliées (intérieurs, dessous, Envers). Quelle que soit la version, les faits des
        /// chefs des zones reliées et « fact.secret.&lt;secret&gt; » (première fouille d'un secret) peuvent être attendus. La version 16 reste
        /// lue telle quelle.</remarks>
        /// <remarks>Version 18 (V3.23, suite de Mâchefer livré) : présence d'un PNJ sous conditions (<c>npcs[].present</c> : conditions de
        /// l'histoire, comme celles d'une réplique ; hors de ses conditions, le PNJ n'est pas dans le monde : on ne lui parle pas, l'affichage
        /// le cache). La version 17 reste lue telle quelle.</remarks>
        /// <remarks>Version 19 (V3.24.6b, une échoppe pour chaque métier : prévôt du marché, commis des métiers) : au plus
        /// <see cref="MaxNpcs"/> PNJ et <see cref="MaxDialogues"/> dialogues (64 avant, <see cref="MaxNpcsBefore19"/>). La version 18 reste lue
        /// telle quelle.</remarks>
        /// <remarks>Version 20 (V3.24.7, « Nuits de lune fendue ») : la version 19 (128 PNJ et dialogues) et la condition <c>moon</c> (<c>id</c>
        /// parmi <see cref="Moons"/> : « red », la nuit de lune fendue bat son plein ; « omen », la veille annoncée et le jour de la Nuit Rouge
        /// avant la nuit du monde) ; 12 répliques par nœud (8 avant, <see cref="MaxLinesBefore20"/>). Les versions 18 et 19 restent lues telles
        /// quelles.</remarks>
        /// <remarks>Version 21 (V3.25.2, « un grand mariage au village ») : fête d'occasion (<c>festivals[].occasion</c> : <c>done</c>,
        /// <c>ceremony</c>, <c>clear</c> ; ni <c>weekday</c>, ni <c>season</c>, ni <c>date</c>), effets <c>appoint</c> (<c>lane</c> facultatif) et
        /// <c>celebrate</c>, condition <c>ceremony</c> ; <c>facts</c> et <c>notFacts</c> facultatifs sur un invité (plusieurs places pour un
        /// même PNJ, au plus <see cref="MaxGuestPlaces"/> par fête) ; <c>npcs[].schedules</c> : journées selon des faits (au plus
        /// <see cref="MaxScheduleVariants"/>). La version 20 reste lue telle quelle.</remarks>
        public const int CurrentSchemaVersion = 21;

        /// <summary>V3.25.2 : la version 20 (condition de lune, 12 répliques par nœud), encore lue telle quelle.</summary>
        public const int Schema20 = 20;

        /// <summary>V3.25.2 (schéma 21) : places d'invités d'une fête au plus (avant : une par invité), journées d'un PNJ selon des faits au plus.</summary>
        public const int MaxGuestPlaces = 32, MaxScheduleVariants = 4;

        /// <summary>V3.24.7 : la version 19 (128 PNJ et dialogues, V3.24.6b), encore lue telle quelle.</summary>
        public const int Schema19 = 19;

        /// <summary>V3.24.6b : la version 18 (présence des PNJ sous conditions, 96 quêtes), encore lue telle quelle.</summary>
        public const int Schema18 = 18;

        /// <summary>V3.24.7 (schéma 20) : états de la lune de la condition <c>moon</c>, dans l'ordre de <c>EdS.World.MoonSky</c> (sans « ordinaire »).</summary>
        public static readonly IReadOnlyList<string> Moons = new ReadOnlyCollection<string>(new[] { "omen", "red" });

        /// <summary>V3.23 : la version 17 (saison, corruption, zones reliées), encore lue telle quelle.</summary>
        public const int Schema17 = 17;

        /// <summary>V2.57 : la version 16 (pistes de concours), encore lue telle quelle.</summary>
        public const int Schema16 = 16;

        /// <summary>V2.57 (schéma 17) : saisons de la condition <c>season</c>, dans l'ordre de <see cref="EdS.Domain.Time.Season"/>.</summary>
        public static readonly IReadOnlyList<string> Seasons = new ReadOnlyCollection<string>(new[] { "spring", "summer", "autumn", "winter" });

        /// <summary>V2.57 (schéma 17) : borne de <c>corruptionAtLeast</c> et <c>corruptionBelow</c> (terres corrompues comptées).</summary>
        public const int MaxCorruptedLands = 64;

        /// <summary>V2.57 : préfixe du fait appris à la première fouille d'un secret (coffre ou stèle) : « fact.secret.&lt;secret&gt; ».</summary>
        public const string SecretFactPrefix = "fact.secret.";

        /// <summary>V2.57 : fait appris à la première fouille du secret <paramref name="secret"/>.</summary>
        public static string SecretFact(string secret) => SecretFactPrefix + (secret ?? throw new ArgumentNullException(nameof(secret)));

        /// <summary>
        /// Lot C (décision de Damien du 17 novembre 2026) : nombre de portes au plus entre la zone de l'histoire et la pièce d'un créneau ou
        /// d'un PNJ (1 : une pièce des Vallons ; 2 : une pièce derrière elle, comme la cuisine de l'auberge ou les archives de la guilde).
        /// </summary>
        public const int MaxSlotDepth = 2;

        /// <summary>Concours de pâtisserie : version 15, encore lue (sans <c>lane</c>).</summary>
        public const int Schema15 = 15;

        /// <summary>Schéma 16 : piste d'un concours (<c>lane</c>).</summary>
        public static readonly System.Text.RegularExpressions.Regex LaneName = new System.Text.RegularExpressions.Regex(@"^[a-z0-9_]{1,32}\z",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>Fêtes aux vraies dates : version 14, encore lue (sans <c>hasSigned</c> ni <c>present</c>).</summary>
        public const int Schema14 = 14;

        /// <summary>Concours de pâtisserie (schéma 15) : qualités exactes d'une condition <c>hasSigned</c> ou d'un effet <c>present</c>.</summary>
        public static IReadOnlyDictionary<string, ItemQuality> ExactQualities { get; } = new ReadOnlyDictionary<string, ItemQuality>(new Dictionary<string, ItemQuality>(StringComparer.Ordinal)
        {
            ["normal"] = ItemQuality.Normal, ["superior"] = ItemQuality.Superior, ["masterwork"] = ItemQuality.Masterwork,
        });

        /// <summary>Version 13 (sous-lot V2.10) : fêtes du bourg.</summary>
        public const int Schema13 = 13;

        /// <summary>Fêtes aux vraies dates : durée d'une fête datée, en jours réels (décision : de 1 à 2 semaines).</summary>
        public const int MinFestivalDays = 7, MaxFestivalDays = 14;

        /// <summary>Sous-lot V2.10 : version 12, encore lue (sans fêtes).</summary>
        public const int Schema12 = 12;

        /// <summary>Sous-lot V2.10 : fêtes au plus, invités d'une fête au plus.</summary>
        public const int MaxFestivals = 16, MaxFestivalGuests = 16;

        /// <summary>Sous-lot V2.10 : tours d'une rotation des concours au plus.</summary>
        public const int MaxRounds = 8;

        /// <summary>Sous-lot V2.10 : identifiant d'une condition <c>festival</c> vraie pendant n'importe quelle fête.</summary>
        public const string AnyFestival = "any";

        /// <summary>Sous-lot V2.7 : version 11, encore lue (sans réputation).</summary>
        public const int Schema11 = 11;

        /// <summary>Sous-lot V2.6.1 : version 10, encore lue (16 répliques par dialogue au plus, sans <c>purify</c> ni conditions de cicatrices).</summary>
        public const int Schema10 = 10;

        /// <summary>Sous-lot V2.3.1 : version 9, encore lue (sans zone de créneau).</summary>
        public const int Schema9 = 9;

        /// <summary>Sous-lot V2.3 : version 8, encore lue (sans emploi du temps, condition <c>activity</c> ni répliques <c>lines</c>).</summary>
        public const int Schema8 = 8;

        /// <summary>Sous-lot V2.3 : créneaux d'un emploi du temps au plus, répliques d'un nœud au plus, longueur d'une activité au plus.</summary>
        public const int MaxScheduleSlots = 12, MaxLines = 12, MaxActivityLength = 32;

        /// <summary>V3.24.7 : répliques d'un nœud au plus avant la version 20 (12 depuis : les répliques de la lune s'ajoutent à celles des fêtes et des retrouvailles).</summary>
        public const int MaxLinesBefore20 = 8;

        /// <summary>Sous-lot V2.3 : préfixe de la clé du texte d'une activité (« text.activity.taverne »).</summary>
        public const string ActivityTextPrefix = "text.activity.";

        /// <summary>Sous-lot V2.2 : version 7, encore lue (sans la condition <c>weather</c>).</summary>
        public const int Schema7 = 7;

        /// <summary>Sous-lot V1.9.3b : plus ancienne version encore lue (sous-ensemble de la version 5, sans l'objectif <c>craftQuality</c>).</summary>
        public const int PreviousSchemaVersion = 4;

        /// <summary>Sous-lot V1.9.6 : version 5, encore lue (sans <c>practice</c> ni <c>scenes</c>).</summary>
        public const int Schema5 = 5;

        /// <summary>Sous-lot V1.9.7 : version 6, encore lue (sans l'effet <c>skipQuest</c>).</summary>
        public const int Schema6 = 6;

        /// <summary>Sous-lot V1.9.6 : gestes d'un objectif <c>practice</c>.</summary>
        public static readonly IReadOnlyList<string> PracticeActions = new ReadOnlyCollection<string>(new[] { "strike", "guard", "parry", "drink" });

        /// <summary>Sous-lot V1.9.6 : nombre de gestes demandés au plus, et scènes au plus.</summary>
        public const long MaxPractice = 100;
        public const int MaxScenes = 16;

        /// <summary>Sous-lot V1.9.3b : qualités minimales d'un objectif <c>craftQuality</c> (la qualité normale ne se demande pas).</summary>
        public static IReadOnlyDictionary<string, ItemQuality> Qualities { get; } = new ReadOnlyDictionary<string, ItemQuality>(new Dictionary<string, ItemQuality>(StringComparer.Ordinal)
        {
            ["superior"] = ItemQuality.Superior, ["masterwork"] = ItemQuality.Masterwork,
        });

        /// <summary>Sous-lot V1.6 : niveau le plus haut d'une condition <c>levelAtLeast</c> (les règles en permettent 30 ; marge).</summary>
        public const long MaxLevel = 100;

        /// <summary>Sous-lot V1.6 : récompenses au choix d'une quête, de 2 à 3 (« un objet parmi deux ou trois »).</summary>
        public const int MinRewardChoices = 2, MaxRewardChoices = 3;

        /// <summary>Sous-lot V1.1 : pièces de cuivre données par un effet, au plus (10 000 or).</summary>
        public const long MaxMoney = 100_000_000;
        public const int MaxNpcs = 128, MaxDialogues = 128, MaxNodes = 64, MaxChoices = 8, MaxEntries = 32, MaxQuests = 96, MaxSteps = 32, MaxTerms = 8,
            MaxDiscoveries = 256;
        /// <summary>Sous-lot V2.6.1 : répliques d'un dialogue au plus dans les versions 10 et antérieures (32 depuis la version 11).</summary>
        public const int MaxEntriesBefore11 = 16;

        /// <summary>V3.23 : quêtes au plus jusqu'à la version 17 (96 depuis la version 18, <see cref="MaxQuests"/>).</summary>
        public const int MaxQuestsBefore18 = 64;

        /// <summary>V3.24.6b : PNJ et dialogues au plus jusqu'à la version 18 (128 depuis la version 19, <see cref="MaxNpcs"/>, <see cref="MaxDialogues"/>).</summary>
        public const int MaxNpcsBefore19 = 64, MaxDialoguesBefore19 = 64;

        public const long MaxTrust = 100, MaxCount = 999, MaxXp = 1_000_000, MaxDefeat = 1000;

        // Tables globales réellement non modifiables (une table partagée modifiée changerait toutes les validations suivantes du processus).
        public static IReadOnlyDictionary<string, ConditionKind> Conditions { get; } = new ReadOnlyDictionary<string, ConditionKind>(new Dictionary<string, ConditionKind>(StringComparer.Ordinal)
        {
            ["fact"] = ConditionKind.Fact, ["notFact"] = ConditionKind.NotFact, ["questNotStarted"] = ConditionKind.QuestNotStarted,
            ["questActive"] = ConditionKind.QuestActive, ["questAt"] = ConditionKind.QuestAt, ["questDone"] = ConditionKind.QuestDone,
            ["trustAtLeast"] = ConditionKind.TrustAtLeast, ["trustBelow"] = ConditionKind.TrustBelow, ["hasItem"] = ConditionKind.HasItem,
            ["phase"] = ConditionKind.Phase, ["inPlace"] = ConditionKind.InPlace, ["passageOpen"] = ConditionKind.PassageOpen,
            ["levelAtLeast"] = ConditionKind.LevelAtLeast, ["questReward"] = ConditionKind.QuestReward,
            ["guildRankAtLeast"] = ConditionKind.GuildRankAtLeast,   // sous-lot V1.7
            ["weather"] = ConditionKind.Weather,   // sous-lot V2.2
            ["activity"] = ConditionKind.Activity,   // sous-lot V2.3 (schéma 9)
            ["scarsAtLeast"] = ConditionKind.ScarsAtLeast, ["scarsBelow"] = ConditionKind.ScarsBelow,   // sous-lot V2.6.1 (schéma 11)
            ["reputationAtLeast"] = ConditionKind.ReputationAtLeast, ["reputationBelow"] = ConditionKind.ReputationBelow,   // sous-lot V2.7 (schéma 12)
            ["standing"] = ConditionKind.Standing, ["standingAtLeast"] = ConditionKind.StandingAtLeast,
            ["festival"] = ConditionKind.Festival, ["contestOpen"] = ConditionKind.ContestOpen,   // sous-lot V2.10 (schéma 13)
            ["contestRound"] = ConditionKind.ContestRound,
            ["hasSigned"] = ConditionKind.HasSigned,   // concours de pâtisserie (schéma 15)
            ["season"] = ConditionKind.Season,   // V2.57 (schéma 17)
            ["corruptionAtLeast"] = ConditionKind.CorruptionAtLeast, ["corruptionBelow"] = ConditionKind.CorruptionBelow,
            ["moon"] = ConditionKind.Moon,   // V3.24.7 (schéma 20)
            ["ceremony"] = ConditionKind.Ceremony,   // V3.25.2 (schéma 21)
        });

        public static IReadOnlyDictionary<string, EffectKind> Effects { get; } = new ReadOnlyDictionary<string, EffectKind>(new Dictionary<string, EffectKind>(StringComparer.Ordinal)
        {
            ["setFact"] = EffectKind.SetFact, ["trust"] = EffectKind.Trust, ["startQuest"] = EffectKind.StartQuest, ["giveItem"] = EffectKind.GiveItem,
            ["takeItem"] = EffectKind.TakeItem, ["giveXp"] = EffectKind.GiveXp, ["openPassage"] = EffectKind.OpenPassage, ["discover"] = EffectKind.Discover,
            ["giveMoney"] = EffectKind.GiveMoney, ["takeMoney"] = EffectKind.TakeMoney,
            ["giveGuildPoints"] = EffectKind.GiveGuildPoints,   // sous-lot V1.7
            ["skipQuest"] = EffectKind.SkipQuest,   // sous-lot V1.9.7 (schéma 7)
            ["reputation"] = EffectKind.Reputation,   // sous-lot V2.7 (schéma 12)
            ["contest"] = EffectKind.Contest,   // sous-lot V2.10 (schéma 13)
            ["present"] = EffectKind.Present,   // concours de pâtisserie (schéma 15)
            ["appoint"] = EffectKind.Appoint, ["celebrate"] = EffectKind.Celebrate,   // V3.25.2 (schéma 21)
        });

        public static IReadOnlyDictionary<string, ObjectiveKind> Objectives { get; } = new ReadOnlyDictionary<string, ObjectiveKind>(new Dictionary<string, ObjectiveKind>(StringComparer.Ordinal)
        {
            ["fact"] = ObjectiveKind.Fact, ["reach"] = ObjectiveKind.Reach, ["defeat"] = ObjectiveKind.Defeat, ["collect"] = ObjectiveKind.Collect,
            ["passage"] = ObjectiveKind.Passage, ["talk"] = ObjectiveKind.Talk, ["deliver"] = ObjectiveKind.Deliver,
            ["defeatFamily"] = ObjectiveKind.DefeatFamily, ["equipped"] = ObjectiveKind.Equipped,
            ["guildRank"] = ObjectiveKind.GuildRank,   // sous-lot V1.7
            ["craftQuality"] = ObjectiveKind.CraftQuality,   // sous-lot V1.9.3b (schéma 5)
            ["practice"] = ObjectiveKind.Practice,   // sous-lot V1.9.6 (schéma 6)
            ["purify"] = ObjectiveKind.Purify,   // sous-lot V2.6.1 (schéma 11)
        });

        /// <summary>Sous-lot V1.6 : catégories de quête (onglets du journal).</summary>
        public static IReadOnlyDictionary<string, QuestCategory> Categories { get; } = new ReadOnlyDictionary<string, QuestCategory>(new Dictionary<string, QuestCategory>(StringComparer.Ordinal)
        {
            ["main"] = QuestCategory.Main, ["side"] = QuestCategory.Side,
        });

        public static readonly IReadOnlyList<string> Phases = new ReadOnlyCollection<string>(new[] { "dawn", "day", "dusk", "night" });

        /// <summary>
        /// Sous-lot V2.2 : temps qu'une condition <c>weather</c> peut demander (ceux de <c>EdS.World.WorldWeather</c>) ; « rain » : n'importe
        /// quelle pluie (pluie fine, averse, orage).
        /// </summary>
        public static readonly IReadOnlyList<string> Weathers = new ReadOnlyCollection<string>(new[] { "clear", "cloudy", "mist", "drizzle", "shower", "storm", "rain" });

        private static Regex Id(string prefix) => new Regex($@"^{prefix}(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        private static readonly Regex FestivalId = Id("festival");
        private static readonly Regex NpcId = Id("npc"), DialogueId = Id("dialogue"), QuestId = Id("quest"), FactId = Id("fact"), DiscoveryId = Id("discovery"), SceneId = Id("scene");
        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// Sous-lot V1.9.10 : préfixe des faits « déjà rencontré » (« fact.met.renart » pour « npc.renart »). Posés par le cœur au premier
        /// dialogue avec le PNJ, jamais par un effet <c>setFact</c> ; une condition <c>fact</c> ou <c>notFact</c> peut les lire (schéma 9 inchangé).
        /// </summary>
        public const string MetFactPrefix = "fact.met.";

        /// <summary>Fait « déjà rencontré » du PNJ <paramref name="npcId"/> (« npc.renart » donne « fact.met.renart »).</summary>
        public static string MetFact(string npcId) => MetFactPrefix + (npcId.StartsWith("npc.", StringComparison.Ordinal) ? npcId.Substring(4) : npcId);

        /// <summary>
        /// Compagnons (relecture de la PR #175) : fait « au moins un compagnon recruté », appris par le cœur au recrutement (et au chargement
        /// d'une troupe déjà recrutée), jamais par un effet <c>setFact</c> ; une condition <c>fact</c> peut le lire (quête de lien au feu).
        /// </summary>
        public const string CompanionRecruitedFact = "fact.compagnons.recrute";

        /// <summary>
        /// V3.23.27 (quête de mémoire du Grand Solitaire) : faits appris par le monde, jamais par un effet : la première victoire du personnage
        /// sur le Grand Solitaire payée (butin reçu), et l'apparence déjà reçue à la première victoire avant la V3.23.27 (la partie la garde :
        /// sa quête ne s'ouvre pas pour elle).
        /// </summary>
        public const string GrandSolitaireWonFact = "fact.v32327.grand_solitaire.vaincu", GrandSolitaireAppearanceKeptFact = "fact.v32327.grand_solitaire.apparence_gardee";

        /// <summary>
        /// V3.24.8 (les Échos qui racontent) : faits appris par le monde, jamais par un effet : tous les Échos-souvenirs du catalogue de
        /// l'exploration regardés sauf le secret (le treizième se montre), puis tous (la quête « Le nom gratté » s'ouvre chez Ysarn).
        /// </summary>
        public const string EchoesTwelveFact = "fact.v3248.echos.douze", EchoesAllFact = "fact.v3248.echos.treize";

        public static bool IsFactId(string? id) => id != null && id.Length <= 200 && FactId.IsMatch(id);

        /// <param name="interiors">Sous-lot V1.6 : autres zones du monde (intérieurs), où un PNJ peut vivre (<c>zone</c>) ; null : aucune.</param>
        /// <param name="levelCap">Relecture indépendante de la PR #82 : plafond de niveau actuel (progression) ; une condition
        /// <c>levelAtLeast</c> au-dessus reçoit un avertissement (personne ne l'atteint tant que le plafond ne monte pas). Null : pas de contrôle.</param>
        public static StoryLoadResult Validate(StoryDocument document, TextCatalog texts, ZoneDefinition zone, ItemCatalog items, ValidationReport? report = null,
            IReadOnlyList<ZoneDefinition>? interiors = null, int? levelCap = null, IEnumerable<string>? worldFacts = null)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (texts is null) throw new ArgumentNullException(nameof(texts));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (items is null) throw new ArgumentNullException(nameof(items));
            report ??= new ValidationReport();
            // Sous-lot V1.9.3b : la version 4 est encore lue (sous-ensemble de la version 5).
            // Sous-lot V1.9.6 : la version 5 aussi (sous-ensemble de la version 6) ; sous-lot V1.9.7 : la version 6 aussi (sans skipQuest).
            int supported = document.SchemaVersion == PreviousSchemaVersion || document.SchemaVersion == Schema5 || document.SchemaVersion == Schema6
                || document.SchemaVersion == Schema7 || document.SchemaVersion == Schema8 || document.SchemaVersion == Schema9
                || document.SchemaVersion == Schema10   // sous-lot V2.6.1
                || document.SchemaVersion == Schema11   // sous-lot V2.7
                || document.SchemaVersion == Schema12   // sous-lot V2.10
                || document.SchemaVersion == Schema13   // fêtes aux vraies dates
                || document.SchemaVersion == Schema14   // concours de pâtisserie
                || document.SchemaVersion == Schema15   // décision de Damien du 16 novembre 2026 : pistes de concours (lane)
                || document.SchemaVersion == Schema16   // V2.57 : saison, corruption, lieux et créatures des zones reliées
                || document.SchemaVersion == Schema17   // V3.23 : présence des PNJ sous conditions
                || document.SchemaVersion == Schema18   // V3.24.6b : 128 PNJ et dialogues
                || document.SchemaVersion == Schema19   // V3.24.7 : condition de lune, 12 répliques par nœud
                || document.SchemaVersion == Schema20   // V3.25.2 : fêtes d'occasion, places et journées selon des faits
                ? document.SchemaVersion.Value : CurrentSchemaVersion;
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, supported, report))
                return new StoryLoadResult(report, null);
            // Revue Codex de la PR #91 : version absente ou mal typée, déjà signalée par l'en-tête : refus structuré, jamais d'exception.
            if (!(document.SchemaVersion is int schema)) return new StoryLoadResult(report, null);
            StoryData? d = document.Data;
            if (d is null) { TextsValidator.Missing(report, "$.data", "PNJ, dialogues, quêtes, découvertes"); return new StoryLoadResult(report, null); }
            var c = new Checker(report, texts, zone, items, d, interiors ?? Array.Empty<ZoneDefinition>()) { LevelCap = levelCap };
            // Lieux reconstruits (revue Codex de la PR #221) : faits appris par le monde hors de l'histoire (chantiers des lieux), qu'une
            // condition, un objectif ou une boutique peut attendre.
            foreach (string f in worldFacts ?? Array.Empty<string>()) if (IsFactId(f)) c.AddWorldFact(f);
            StoryBook? book = c.Run(schema, document.ContentVersion);
            return new StoryLoadResult(report, report.IsValid ? book : null);
        }

        private sealed class Checker
        {
            private readonly ValidationReport _r;
            private readonly TextCatalog _texts;
            private readonly ZoneDefinition _zone;
            private readonly ItemCatalog _items;
            private readonly StoryData _d;
            private readonly HashSet<string> _npcs = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _dialogues = new HashSet<string>(StringComparer.Ordinal);
            private readonly Dictionary<string, List<string>> _quests = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            /// <summary>Sous-lot V1.9.7 : quêtes marquées <c>skippable</c> (les seules qu'un effet <c>skipQuest</c> peut viser).</summary>
            private readonly HashSet<string> _skippable = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _discoveries = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>Sous-lot V2.10 : fêtes déclarées (conditions <c>festival</c>, <c>contestOpen</c>, effet <c>contest</c>, PNJ de passage).</summary>
            private readonly HashSet<string> _festivals = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>
            /// Revue Codex de la PR #189 : clés des concours que l'histoire peut fermer (effets <c>contest</c> : la fête, ou « fête.piste »),
            /// les seules gardées dans <c>story.festivals</c> de la sauvegarde.
            /// </summary>
            private readonly SortedSet<string> _contestKeys = new SortedSet<string>(StringComparer.Ordinal);
            // Revue Codex de la PR #174 (4e tour) : fêtes du calendrier seulement (affichage) : jamais au jour du jeu, donc refusées dans le gameplay.
            private readonly HashSet<string> _calendarOnly = new HashSet<string>(StringComparer.Ordinal);
            /// <summary>V3.25.2 : fêtes d'occasion et leur fait « célébrée » ; celles qu'un effet demande, celles qu'un effet célèbre.</summary>
            private readonly Dictionary<string, string?> _occasions = new Dictionary<string, string?>(StringComparer.Ordinal);
            private readonly HashSet<string> _appointed = new HashSet<string>(StringComparer.Ordinal), _celebrated = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _factsSet = new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _worldFacts = new HashSet<string>(StringComparer.Ordinal);

            public void AddWorldFact(string fact)
            {
                _factsSet.Add(fact);
                _worldFacts.Add(fact);
            }
            private readonly List<(string Fact, string Path)> _factsNeeded = new List<(string, string)>();
            private readonly IReadOnlyList<ZoneDefinition> _interiors;

            /// <summary>Sous-lot V2.3 : activités de l'emploi du temps de chaque PNJ qui en a un (conditions <c>activity</c>).</summary>
            private readonly Dictionary<string, HashSet<string>> _activities = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            /// <summary>Plafond de niveau actuel, pour l'avertissement des conditions <c>levelAtLeast</c> trop hautes (null : aucun).</summary>
            public int? LevelCap { get; set; }

            public Checker(ValidationReport report, TextCatalog texts, ZoneDefinition zone, ItemCatalog items, StoryData data, IReadOnlyList<ZoneDefinition> interiors)
            {
                _interiors = interiors;
                _r = report;
                _texts = texts;
                _zone = zone;
                _items = items;
                _d = data;
            }

            /// <summary>Sous-lot V1.9.3b : version du fichier lu (l'objectif <c>craftQuality</c> demande la version 5).</summary>
            private int _schema;

            public StoryBook? Run(int schemaVersion, string? contentVersion)
            {
                _schema = schemaVersion;
                // Premier passage : identifiants déclarés (les références peuvent viser plus loin dans le fichier).
                // V3.24.6b (schéma 19) : au plus 128 PNJ et 128 dialogues (64 avant, MaxNpcsBefore19).
                Declare(_d.Npcs, "$.data.npcs", _schema >= Schema19 ? MaxNpcs : MaxNpcsBefore19, n => n?.Id, NpcId, _npcs);
                Declare(_d.Dialogues, "$.data.dialogues", _schema >= Schema19 ? MaxDialogues : MaxDialoguesBefore19, x => x?.Id, DialogueId, _dialogues);
                var questIds = new HashSet<string>(StringComparer.Ordinal);
                // V3.23 (schéma 18) : au plus 96 quêtes (64 avant, MaxQuestsBefore18).
                Declare(_d.Quests, "$.data.quests", _schema >= Schema18 ? MaxQuests : MaxQuestsBefore18, q => q?.Id, QuestId, questIds);
                if (_d.Quests != null)
                    foreach (QuestData? q in _d.Quests)
                        if (q?.Id is string id && questIds.Contains(id) && !_quests.ContainsKey(id))
                        {
                            _quests[id] = (q.Steps ?? new List<QuestStepData?>()).Select(s => s?.Id ?? string.Empty).ToList();
                            if (q.Skippable == true) _skippable.Add(id);
                        }
                Declare(_d.Discoveries, "$.data.discoveries", MaxDiscoveries, x => x?.Id, DiscoveryId, _discoveries);
                // Sous-lot V2.10 (schéma 13) : les fêtes.
                if (_d.Festivals != null && Since13("festivals", "$.data.festivals"))
                    Declare(_d.Festivals, "$.data.festivals", MaxFestivals, x => x?.Id, FestivalId, _festivals);
                    if (_d.Festivals != null)
                        foreach (FestivalData? f in _d.Festivals)
                        {
                            if (f?.Id != null && f.CalendarOnly == true) _calendarOnly.Add(f.Id);
                            if (f?.Id != null && f.Occasion != null) _occasions[f.Id] = f.Occasion.Done;   // V3.25.2 (schéma 21)
                        }
                // Relecture de la PR #81 : le signe d'une créature rare de la nuit (zones en schéma 6) est un texte du jeu : il doit exister,
                // comme les autres clés de texte. La zone est validée sans les textes ; l'histoire, qui les a, vérifie ses signes (chemin dans
                // le fichier de la zone, précédé de son identifiant).
                for (int i = 0; i < _zone.Populations.Count; i++)
                    if (_zone.Populations[i].Night is NightSpawn night)
                        Text(night.Sign, $"{_zone.Id}:$.data.populations[{i}].night.sign");
                // V3.22 (zones en schéma 19) : le signe d'une créature rare nommée, dans la zone de l'histoire et ses intérieurs.
                foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                    for (int i = 0; i < z.Populations.Count; i++)
                        if (z.Populations[i].Rare is RareSpawn rareSpawn)
                            Text(rareSpawn.Sign, $"{z.Id}:$.data.populations[{i}].rare.sign");
                // Sous-lot V2.1 (zones en schéma 8) : le signe d'une créature à heures aussi, dans la zone de l'histoire et ses intérieurs.
                foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                    for (int i = 0; i < z.Populations.Count; i++)
                        if (z.Populations[i].Hours is { Sign: string sign })
                            Text(sign, $"{z.Id}:$.data.populations[{i}].hours.sign");
                // Sous-lot V2.4 (zones en schéma 9) : le signe d'une créature venue par son temps (la brume).
                foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                    for (int i = 0; i < z.Populations.Count; i++)
                        if (z.Populations[i].Weather is { Sign: string weatherSign })
                            Text(weatherSign, $"{z.Id}:$.data.populations[{i}].weather.sign");

                // V2.57, relecture de la PR #270 : en version 17, les objectifs et « inPlace » visent les lieux des zones reliées par leur seul
                // identifiant (WorldSession.InPlace : la zone où se tient le personnage) : un lieu n'a qu'une zone.
                if (_schema >= Schema17)
                {
                    var placeZones = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                        for (int i = 0; i < z.Places.Count; i++)
                            if (placeZones.TryGetValue(z.Places[i].Id, out string? other))
                                _r.Add($"{z.Id}:$.data.places[{i}].id", ValidationCode.DuplicateId, $"lieu « {z.Places[i].Id} » déjà dans la zone « {other} ».");
                            else placeZones.Add(z.Places[i].Id, z.Id);
                }
                var discoveries = new List<Discovery>();
                if (_d.Discoveries != null)
                    for (int i = 0; i < _d.Discoveries.Count; i++)
                        if (_d.Discoveries[i] is { } x && Text(x.Text, $"$.data.discoveries[{i}].text") && x.Id != null)
                            discoveries.Add(new Discovery(x.Id, x.Text!));

                var npcs = new List<Npc>();
                if (_d.Npcs != null)
                    for (int i = 0; i < _d.Npcs.Count; i++)
                    {
                        string path = $"$.data.npcs[{i}]";
                        if (_d.Npcs[i] is not NpcData n) continue;
                        bool ok = Text(n.Name, path + ".name");
                        // Sous-lot V1.9.10 : le fait « déjà rencontré » dérivé de l'id doit rester un fait valide (200 caractères au plus).
                        if (n.Id != null && !IsFactId(MetFact(n.Id)) && NpcId.IsMatch(n.Id))
                        { _r.Add(path + ".id", ValidationCode.InvalidValue, $"identifiant trop long : le fait « {MetFactPrefix}… » du PNJ dépasserait 200 caractères (195 au plus)."); ok = false; }
                        // Sous-lot V1.6 : un PNJ peut vivre dans un intérieur (une autre zone du monde) ; sa position est alors dans cette zone.
                        ZoneDefinition home = _zone;
                        bool homeKnown = true;   // relecture de la PR #103 : zone inconnue, déjà refusée : pas de contrôle des places
                        if (n.Zone != null)
                        {
                            if (n.Zone == _zone.Id) { _r.Add(path + ".zone", ValidationCode.InvalidValue, "zone de l'histoire : ne pas la donner."); ok = false; }
                            else if (_interiors.FirstOrDefault(z => z.Id == n.Zone) is ZoneDefinition inside) home = inside;
                            else { _r.Add(path + ".zone", ValidationCode.UnknownReference, $"zone inconnue « {n.Zone} » (une zone reliée par des portes attendue)."); ok = homeKnown = false; }
                        }
                        if (n.Position is null || n.Position.X is null || n.Position.Z is null) { TextsValidator.Missing(_r, path + ".position", "[x, z]"); ok = false; }
                        else if (!Inside(Point(n.Position), home)) { _r.Add(path + ".position", ValidationCode.OutOfRange, "PNJ hors de l'aire praticable de sa zone."); ok = false; }
                        if (n.Dialogue is null) { TextsValidator.Missing(_r, path + ".dialogue", "dialogue du PNJ"); ok = false; }
                        else if (!_dialogues.Contains(n.Dialogue)) { _r.Add(path + ".dialogue", ValidationCode.UnknownReference, $"dialogue inconnu « {n.Dialogue} »."); ok = false; }
                        List<ScheduleSlot>? schedule = CheckSchedule(n.Schedule, path + ".schedule", homeKnown ? home : null, n.Zone);
                        if (schedule is null) ok = false;
                        List<ScheduleVariant>? variants = CheckVariants(n, path + ".schedules", homeKnown ? home : null);   // V3.25.2 (schéma 21)
                        if (variants is null) ok = false;
                        // Relecture de la PR #103 : les activités d'un emploi du temps valide comptent même si le PNJ est refusé pour autre
                        // chose (une zone inconnue) : pas d'erreurs en cascade sur les répliques qui en parlent.
                        if (schedule != null && schedule.Count > 0 && n.Id != null && !_activities.ContainsKey(n.Id))
                            _activities[n.Id] = new HashSet<string>(schedule.Concat((variants ?? new List<ScheduleVariant>()).SelectMany(v => v.Slots)).SelectMany(x => x.Rain is null ? new[] { x.Activity } : new[] { x.Activity, x.Rain.Activity }), StringComparer.Ordinal);
                        // Sous-lot V2.3.1 : un emploi du temps refusé pour sa zone (inconnue, porte manquante) garde ses activités bien formées :
                        // pas d'erreurs en cascade sur les répliques qui en parlent.
                        else if (schedule is null && n.Schedule != null && n.Id != null && !_activities.ContainsKey(n.Id) && _schema >= Schema9)
                            _activities[n.Id] = new HashSet<string>(n.Schedule.Where(x => x != null).SelectMany(x => new[] { x!.Activity, x.Rain?.Activity })
                                .Where(a => a != null && a.Length <= MaxActivityLength && LocalId.IsMatch(a)).Select(a => a!), StringComparer.Ordinal);
                        // Sous-lot V2.7 (schéma 12) : faction du PNJ.
                        if (n.Faction != null && (!Since12("faction", path + ".faction") || !Reputations.IsFaction(n.Faction)))
                        {
                            if (_schema >= Schema12)
                                _r.Add(path + ".faction", ValidationCode.UnknownReference, $"faction inconnue « {n.Faction} » ; possibles : {string.Join(", ", Reputations.Factions)}.");
                            ok = false;
                        }
                        // Sous-lot V2.10 (schéma 13) : un PNJ de passage, là seulement pendant ses fêtes (dans la zone de l'histoire, sans emploi du temps).
                        List<string>? visits = NpcFestivals(n, path + ".festivals");
                        if (visits is null) ok = false;
                        if (ok && n.Id != null) npcs.Add(new Npc(n.Id, n.Name!, Point(n.Position!), n.Dialogue!, n.Zone, schedule, variants).WithFaction(n.Faction).WithFestivals(visits));
                    }

                // Sous-lot V2.1 (zones en schéma 8) : un PNJ qui rentre chez lui la nuit existe et vit dans la zone de sa place de nuit.
                foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                    for (int i = 0; i < z.NightSpots.Count; i++)
                    {
                        NightSpot spot = z.NightSpots[i];
                        Npc? who = npcs.FirstOrDefault(x => x.Id == spot.Npc);
                        string where = $"{z.Id}:$.data.nightSpots[{i}].npc";
                        // Sous-lot V2.3.1 : un PNJ déclaré mais refusé pour autre chose (une zone de créneau inconnue) n'est pas « inconnu » ici.
                        if (who is null) { if (!_npcs.Contains(spot.Npc)) _r.Add(where, ValidationCode.UnknownReference, $"PNJ inconnu « {spot.Npc} »."); }
                        else if ((who.Zone ?? _zone.Id) != z.Id) _r.Add(where, ValidationCode.InvalidValue, $"« {spot.Npc} » ne vit pas dans la zone « {z.Id} ».");
                    }

                var dialogues = new List<Dialogue>();
                if (_d.Dialogues != null)
                    for (int i = 0; i < _d.Dialogues.Count; i++)
                        if (_d.Dialogues[i] is DialogueData x && CheckDialogue(x, $"$.data.dialogues[{i}]") is { } dialogue) dialogues.Add(dialogue);

                var quests = new List<Quest>();
                if (_d.Quests != null)
                    for (int i = 0; i < _d.Quests.Count; i++)
                        if (_d.Quests[i] is QuestData q && CheckQuest(q, $"$.data.quests[{i}]") is { } quest) quests.Add(quest);

                CheckRequirementCycles(quests);
                // V3.23 (schéma 18) : présence d'un PNJ sous conditions (vérifiées comme celles d'une réplique, après les quêtes).
                if (_d.Npcs != null)
                    for (int i = 0; i < _d.Npcs.Count; i++)
                    {
                        if (!(_d.Npcs[i] is NpcData n) || n.Present is null) continue;
                        string path = $"$.data.npcs[{i}].present";
                        if (_schema < Schema18)
                        {
                            _r.Add(path, ValidationCode.InvalidValue, $"« present » inconnu en version {_schema} du format : version {Schema18} demandée.");
                            continue;
                        }
                        if (n.Present.Count == 0) { _r.Add(path, ValidationCode.InvalidValue, "au moins une condition (absent : toujours là)."); continue; }
                        if (n.Festivals != null && n.Festivals.Count > 0) { _r.Add(path, ValidationCode.InvalidValue, "un PNJ de passage (festivals) n'a pas de conditions de présence."); continue; }
                        if (ConditionsOf(n.Present, path) is List<StoryCondition> present && npcs.FirstOrDefault(x => x.Id == n.Id) is Npc npc)
                            npc.WithPresence(present);
                    }
                // Sous-lot 12.7 : la victoire sur le chef de la zone apprend son fait ; sous-lot V1.6 : celle sur chaque chef aussi.
                foreach (Boss boss in _zone.Bosses) _factsSet.Add(boss.Fact);   // « fact.met.… » refusé pour un chef par ZoneValidator
                // V2.57 : les chefs des zones reliées (dessous, Envers) apprennent aussi leur fait à la victoire (WorldSession), et la première
                // fouille d'un secret (coffre, stèle) apprend « fact.secret.<secret> ».
                foreach (ZoneDefinition z in new[] { _zone }.Concat(_interiors))
                {
                    if (!ReferenceEquals(z, _zone)) foreach (Boss boss in z.Bosses) _factsSet.Add(boss.Fact);
                    foreach (EdS.Data.Zones.ZoneSecret secret in z.Secrets) if (IsFactId(SecretFact(secret.Id))) _factsSet.Add(SecretFact(secret.Id));
                }
                // Sous-lot V1.9.10 : le premier dialogue avec chaque PNJ apprend son fait « déjà rencontré ».
                foreach (string npcId in _npcs) _factsSet.Add(MetFact(npcId));
                _factsSet.Add(CompanionRecruitedFact);   // compagnons : appris au recrutement
                _factsSet.Add(GrandSolitaireWonFact);   // V3.23.27 : appris par le monde (boss du monde)
                _factsSet.Add(GrandSolitaireAppearanceKeptFact);
                _factsSet.Add(EchoesTwelveFact);   // V3.24.8 : appris par le monde (Échos-souvenirs)
                _factsSet.Add(EchoesAllFact);
                // Sous-lot V2.5 : la première réussite d'un événement du monde apprend son fait, le premier échec le sien.
                foreach (WorldEventDefinition e in _zone.Events)
                {
                    if (e.Reward?.Fact is string won) _factsSet.Add(won);
                    if (e.LostFact is string lost) _factsSet.Add(lost);
                    // Sous-lot V2.6 : la première cicatrice, la première profonde, la première purifiée.
                    if (e.Scar?.BornFact is string born) _factsSet.Add(born);
                    if (e.Scar?.DeepFact is string deep) _factsSet.Add(deep);
                    if (e.Scar?.PurifiedFact is string purified) _factsSet.Add(purified);
                    if (e.Scar?.SpreadFact is string spread) _factsSet.Add(spread);   // sous-lot V2.6.1
                }
                // Sous-lot V1.9.6 : les scènes (leur fait de fin vient du chef de leur zone, ou d'une scène passée).
                List<Scene> scenes = CheckScenes();
                // Sous-lot V2.7 (schéma 12) : règles de réputation, facultatives (avant les faits attendus : un point sûr secret en attend un).
                ReputationRules? reputation = _d.Reputation is ReputationData rd ? CheckReputation(rd) : ReputationRules.None;
                // Sous-lot V2.10 (schéma 13) : les fêtes et leurs invités (PNJ connus) ; V3.25.2 : avant les faits attendus (places selon des faits).
                List<Festival> festivals = CheckFestivals(npcs);
                // Un fait attendu doit pouvoir être appris : sinon la condition ou l'objectif ne serait jamais rempli.
                foreach (var (fact, path) in _factsNeeded)
                    if (!_factsSet.Contains(fact))
                        _r.Add(path, ValidationCode.UnknownReference, $"fait « {fact} » jamais appris (aucun effet setFact).");
                // Revue Codex de la PR #189 : chaque fête et chaque piste a sa clé dans story.festivals de la sauvegarde, au plus MaxFestivals.
                if (_contestKeys.Count > EdS.Data.Saves.SavedStory.MaxFestivals)
                    _r.Add("$.data.festivals", ValidationCode.LimitExceeded,
                        $"{_contestKeys.Count} concours (fêtes et pistes) fermés par des effets « contest » : au plus {EdS.Data.Saves.SavedStory.MaxFestivals}, gardés par la sauvegarde.");
                if (!_r.IsValid || contentVersion is null || reputation is null) return null;
                return new StoryBook(schemaVersion, contentVersion, npcs, dialogues, quests, discoveries, scenes, reputation, festivals, _factsSet, _contestKeys, _worldFacts,
                    _zone.Events.Where(e => e.Kind == WorldEventKind.Raid || e.Kind == WorldEventKind.Fire));
            }

            /// <summary>
            /// V3.25.2 (schéma 21) : journées d'un PNJ selon des faits (absentes : liste vide) : au plus <see cref="MaxScheduleVariants"/>, chacune
            /// avec au moins un fait voulu ou exclu et des créneaux aux règles de <c>schedule</c>, que le PNJ doit avoir aussi (sa journée quand
            /// aucune ne convient). Null : erreur au rapport.
            /// </summary>
            private List<ScheduleVariant>? CheckVariants(NpcData n, string path, ZoneDefinition? home)
            {
                var list = new List<ScheduleVariant>();
                if (n.Schedules is null) return list;
                if (!Since21("schedules", path)) return null;
                bool ok = true;
                if (n.Schedules.Count < 1 || n.Schedules.Count > MaxScheduleVariants)
                { _r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxScheduleVariants} journées (absentes : toujours « schedule »)."); return null; }
                if (n.Schedule is null) { _r.Add(path, ValidationCode.InvalidValue, "« schedule » demandé aussi : la journée du PNJ quand aucune de celles-ci ne convient."); ok = false; }
                for (int i = 0; i < n.Schedules.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (n.Schedules[i] is not ScheduleVariantData x) { TextsValidator.Missing(_r, p, "journée"); ok = false; continue; }
                    FactGate? when = Gate(x.Facts, x.NotFacts, p);
                    if (when is null) ok = false;
                    else if (when.IsAlways) { _r.Add(p, ValidationCode.InvalidValue, "au moins un fait voulu (facts) ou exclu (notFacts)."); ok = false; }
                    if (x.Slots is null) { TextsValidator.Missing(_r, p + ".slots", "créneaux de la journée"); ok = false; continue; }
                    List<ScheduleSlot>? slots = CheckSchedule(x.Slots, p + ".slots", home, n.Zone);
                    if (slots is null || when is null) ok = false;
                    else list.Add(new ScheduleVariant(when, slots));
                }
                return ok ? list : null;
            }

            /// <summary>
            /// V3.25.2 (schéma 21) : faits voulus et faits exclus d'une place ou d'une journée : bien formés, une fois chacun, qui peuvent être
            /// appris, jamais voulus et exclus à la fois. Null : erreur au rapport.
            /// </summary>
            private FactGate? Gate(List<string?>? facts, List<string?>? notFacts, string path)
            {
                bool ok = true;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                List<string> Named(List<string?>? data, string p)
                {
                    var list = new List<string>();
                    if (data is null) return list;
                    if (data.Count < 1 || data.Count > MaxTerms) { _r.Add(p, ValidationCode.OutOfRange, $"de 1 à {MaxTerms} faits (absents : aucun)."); ok = false; return list; }
                    for (int i = 0; i < data.Count; i++)
                    {
                        string fp = $"{p}[{i}]";
                        if (!IsFactId(data[i])) { _r.Add(fp, ValidationCode.InvalidValue, $"fait « {data[i]} » mal formé : « fact.… »."); ok = false; }
                        else if (!seen.Add(data[i]!)) { _r.Add(fp, ValidationCode.DuplicateId, $"fait « {data[i]} » déjà donné."); ok = false; }
                        else { _factsNeeded.Add((data[i]!, fp)); list.Add(data[i]!); }
                    }
                    return list;
                }
                List<string> wanted = Named(facts, path + ".facts"), refused = Named(notFacts, path + ".notFacts");
                return !ok ? null : wanted.Count + refused.Count == 0 ? FactGate.Always : new FactGate(wanted, refused);
            }

            /// <summary>
            /// V3.25.2 (schéma 21) : l'occasion d'une fête : son fait « célébrée », ses heures de cérémonie (dans celles de la fête) et ses heures
            /// sans averse ni orage (facultatives). L'histoire la demande (<c>appoint</c> sans piste) et la célèbre (<c>celebrate</c>) : sinon,
            /// elle n'aurait jamais lieu, ou reviendrait sans fin. Null : erreur au rapport.
            /// </summary>
            private FestivalOccasion? CheckOccasion(FestivalData f, string path, int from, int to)
            {
                FestivalOccasionData o = f.Occasion!;
                bool ok = true;
                if (o.Done is null) { TextsValidator.Missing(_r, path + ".done", "fait appris quand elle est célébrée"); ok = false; }
                else if (!IsFactId(o.Done) || o.Done.StartsWith(MetFactPrefix, StringComparison.Ordinal) || o.Done == CompanionRecruitedFact)
                { _r.Add(path + ".done", ValidationCode.InvalidValue, $"fait « {o.Done} » mal formé ou réservé : « fact.… »."); ok = false; }
                else if (_occasions.Count(x => x.Value == o.Done) > 1)
                { _r.Add(path + ".done", ValidationCode.DuplicateId, $"fait « {o.Done} » déjà celui d'une autre fête d'occasion."); ok = false; }
                (int From, int To)? ceremony = Hours(o.Ceremony, path + ".ceremony", "heures où la cérémonie peut commencer", true);
                if (ceremony is null) ok = false;
                else if (from >= 0 && to >= 0 && (ceremony.Value.From < from || ceremony.Value.To > to))
                { _r.Add(path + ".ceremony", ValidationCode.OutOfRange, "heures de la cérémonie hors de celles de la fête."); ok = false; }
                (int From, int To)? clear = Hours(o.Clear, path + ".clear", "", false);
                if (clear is null && o.Clear != null) ok = false;
                if (f.Id != null && !_appointed.Contains(f.Id))
                { _r.Add(path, ValidationCode.InvalidValue, $"« {f.Id} » n'est jamais demandée : aucun effet « appoint » sans piste (lane)."); ok = false; }
                if (f.Id != null && !_celebrated.Contains(f.Id))
                { _r.Add(path + ".done", ValidationCode.InvalidValue, $"« {f.Id} » n'est jamais célébrée : aucun effet « celebrate »."); ok = false; }
                return ok ? new FestivalOccasion(o.Done!, ceremony!.Value.From, ceremony.Value.To, clear?.From, clear?.To) : null;
            }

            /// <summary>V3.25.2 : des heures « HH:MM » croissantes du même jour ; null : absentes ou refusées.</summary>
            private (int From, int To)? Hours(FestivalHoursData? h, string path, string what, bool required)
            {
                if (h is null) { if (required) TextsValidator.Missing(_r, path, what); return null; }
                int? Minute(string? at, string p)
                {
                    if (at is null) { TextsValidator.Missing(_r, p, "heure « HH:MM »"); return null; }
                    if (MinuteOf(at) is int m) return m;
                    _r.Add(p, ValidationCode.InvalidValue, $"heure « {at} » mal formée : « HH:MM ».");
                    return null;
                }
                int? a = Minute(h.From, path + ".from"), b = Minute(h.To, path + ".to");
                if (!(a is int x) || !(b is int y)) return null;
                if (y > x) return (x, y);
                _r.Add(path + ".to", ValidationCode.InvalidValue, "fin après le début attendue.");
                return null;
            }

            /// <summary>V3.25.2 : <paramref name="t"/> vise une fête d'occasion déclarée (<paramref name="wanted"/>) ou une fête ordinaire.</summary>
            private bool IsOccasion(TermData t, string p, bool wanted)
            {
                if (t.Id is null || _occasions.ContainsKey(t.Id) == wanted) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, wanted ? $"« {t.Id} » n'est pas une fête d'occasion (occasion)."
                    : $"« {t.Id} » est une fête d'occasion : elle n'a pas de concours.");
                return false;
            }

            /// <summary>
            /// Sous-lot V2.3 (schéma 9) : emploi du temps d'un PNJ (absent : liste vide). De 1 à <see cref="MaxScheduleSlots"/> créneaux, heures
            /// « HH:MM » strictement croissantes, activités bien formées, places dans l'aire praticable de la zone du PNJ et hors des obstacles
            /// (on doit pouvoir lui parler) ; abri sous la pluie facultatif, aux mêmes règles. Null : erreur au rapport.
            /// </summary>
            /// <param name="home">Zone du PNJ ; null si elle est inconnue (déjà refusée) : les places ne sont alors pas jugées.</param>
            /// <param name="homeZone">Sous-lot V2.3.1 : zone du PNJ telle que le fichier la donne (null : la zone de l'histoire) ; un créneau
            /// sans zone y reste.</param>
            private List<ScheduleSlot>? CheckSchedule(List<ScheduleSlotData?>? data, string path, ZoneDefinition? home, string? homeZone)
            {
                var slots = new List<ScheduleSlot>();
                if (data is null) return slots;
                if (_schema < Schema9)
                {
                    _r.Add(path, ValidationCode.InvalidValue, $"emploi du temps inconnu en version {_schema} du format : version {Schema9} demandée.");
                    return null;
                }
                if (data.Count < 1 || data.Count > MaxScheduleSlots) { _r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxScheduleSlots} créneaux."); return null; }
                bool ok = true;
                int previous = -1;
                for (int i = 0; i < data.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (data[i] is not ScheduleSlotData x) { TextsValidator.Missing(_r, p, "créneau"); ok = false; continue; }
                    bool slotOk = true;
                    int minute = -1;
                    if (x.At is null) { TextsValidator.Missing(_r, p + ".at", "heure de début « HH:MM »"); slotOk = false; }
                    else if (!(MinuteOf(x.At) is int m)) { _r.Add(p + ".at", ValidationCode.InvalidValue, $"heure « {x.At} » mal formée : « HH:MM », de 00:00 à 23:59."); slotOk = false; }
                    else if (m <= previous) { _r.Add(p + ".at", ValidationCode.InvalidValue, $"heure « {x.At} » : après celle du créneau précédent attendue (heures croissantes)."); slotOk = false; }
                    else previous = minute = m;
                    slotOk &= Activity(x.Activity, p + ".activity");
                    // Sous-lot V2.3.1 (schéma 10) : le créneau peut être dans une autre zone que celle du PNJ.
                    string? zone = homeZone;
                    ZoneDefinition? where = home;
                    if (x.Zone != null && !SlotZone(x.Zone, p + ".zone", home is null ? null : homeZone ?? _zone.Id, out zone, out where)) slotOk = false;
                    slotOk &= Spot(x.Position, p + ".position", where);
                    SchedulePlace? rain = null;
                    if (x.Rain != null)
                    {
                        bool rainOk = Activity(x.Rain.Activity, p + ".rain.activity") & Spot(x.Rain.Position, p + ".rain.position", where);
                        if (rainOk) rain = new SchedulePlace(x.Rain.Activity!, Point(x.Rain.Position!));
                        else slotOk = false;
                    }
                    if (slotOk) slots.Add(new ScheduleSlot(minute, x.Activity!, Point(x.Position!), rain, zone));
                    else ok = false;
                }
                // Relecture indépendante de la PR #109 : le dernier créneau passe minuit (jusqu'au premier) : le PNJ dort chez lui.
                if (ok && home != null && slots.Count > 0 && slots[slots.Count - 1].Zone != homeZone)
                {
                    _r.Add($"{path}[{slots.Count - 1}].zone", ValidationCode.InvalidValue,
                        "le dernier créneau de la journée passe minuit : il doit être dans la zone du PNJ (il ne dort pas ailleurs).");
                    return null;
                }
                return ok ? slots : null;
            }

            /// <summary>
            /// Sous-lot V2.3.1 (schéma 10) : zone d'un créneau (<c>schedule[i].zone</c>) : la zone de l'histoire, ou un intérieur relié à elle
            /// par une porte dans chaque sens (le PNJ sort par l'une et entre par l'autre) ; pas celle du PNJ (ne pas la donner), pas la pièce
            /// d'une scène. La zone du PNJ, si c'est un intérieur, doit aussi avoir ses deux portes. <paramref name="zone"/> : la zone retenue
            /// (null : celle de l'histoire) ; <paramref name="where"/> : sa définition (null si elle est refusée : places non jugées).
            /// </summary>
            /// <param name="home">Identifiant de la zone du PNJ ; null si elle est inconnue (déjà refusée).</param>
            private bool SlotZone(string id, string path, string? home, out string? zone, out ZoneDefinition? where)
            {
                zone = null;
                where = null;
                if (_schema < Schema10)
                {
                    _r.Add(path, ValidationCode.InvalidValue, $"zone d'un créneau inconnue en version {_schema} du format : version {Schema10} demandée.");
                    return false;
                }
                if (id == home) { _r.Add(path, ValidationCode.InvalidValue, $"zone du PNJ « {id} » : ne pas la donner (un créneau sans zone y reste)."); return false; }
                ZoneDefinition? found = id == _zone.Id ? _zone : _interiors.FirstOrDefault(z => z.Id == id);
                if (found is null) { _r.Add(path, ValidationCode.UnknownReference, $"zone inconnue « {id} » (la zone de l'histoire ou un intérieur relié par des portes attendu)."); return false; }
                bool ok = true;
                foreach (string side in new[] { id, home }.Where(z => z != null && z != _zone.Id).Select(z => z!))
                {
                    if (_d.Scenes?.Any(sc => sc?.Zone == side) == true)
                    { _r.Add(path, ValidationCode.InvalidValue, $"« {side} » est la pièce d'une scène : aucun PNJ n'y va ni n'en sort."); ok = false; continue; }
                    ZoneDefinition? inside = _interiors.FirstOrDefault(z => z.Id == side);
                    if (inside is null) continue;   // zone du PNJ inconnue : déjà refusée
                    // Lot C (décision de Damien du 17 novembre 2026) : une pièce derrière une pièce (la cuisine derrière la salle de l'auberge),
                    // à MaxSlotDepth portes au plus de la zone de l'histoire, chaque porte du chemin ayant sa porte de retour.
                    if (!SlotDepths.ContainsKey(side))
                    {
                        _r.Add(path, ValidationCode.InvalidValue, $"porte manquante : « {side} » n'est pas relié à « {_zone.Id} » par des portes dans les deux sens, "
                            + $"en {MaxSlotDepth} portes au plus (le PNJ ne peut pas passer).");
                        ok = false;
                    }
                }
                if (!ok) return false;
                zone = id == _zone.Id ? null : id;
                where = found;
                return true;
            }

            private const int MaxSlotDepth = StoryValidator.MaxSlotDepth;

            private Dictionary<string, int>? _slotDepths;

            /// <summary>
            /// Pièces où un PNJ peut se tenir, avec leur nombre de portes depuis la zone de l'histoire : parcours en largeur par des portes qui
            /// ont chacune leur porte de retour, borné à <see cref="MaxSlotDepth"/>, sans passer par la pièce d'une scène. Calculé une fois.
            /// </summary>
            private Dictionary<string, int> SlotDepths => _slotDepths ??= BuildSlotDepths();

            private Dictionary<string, int> BuildSlotDepths()
            {
                var depths = new Dictionary<string, int>(StringComparer.Ordinal);
                var zones = new Dictionary<string, ZoneDefinition>(StringComparer.Ordinal);
                foreach (ZoneDefinition z in _interiors) if (!zones.ContainsKey(z.Id)) zones.Add(z.Id, z);
                var frontier = new List<ZoneDefinition> { _zone };
                for (int depth = 1; depth <= MaxSlotDepth && frontier.Count > 0; depth++)
                {
                    var next = new List<ZoneDefinition>();
                    foreach (ZoneDefinition from in frontier)
                        foreach (Door door in from.Doors)
                        {
                            if (door.To == _zone.Id || depths.ContainsKey(door.To) || !zones.TryGetValue(door.To, out ZoneDefinition? to)) continue;
                            if (!to.Doors.Any(d => d.To == from.Id)) continue;   // pas de porte de retour
                            if (_d.Scenes?.Any(sc => sc?.Zone == to.Id) == true) continue;   // la pièce d'une scène : personne n'y passe
                            depths.Add(to.Id, depth);
                            next.Add(to);
                        }
                    frontier = next;
                }
                return depths;
            }

            /// <summary>Sous-lot V2.3 : minute du jour d'une heure « HH:MM » (00:00 à 23:59), ou null si elle est mal formée.</summary>
            public static int? MinuteOf(string at)
            {
                if (at.Length != 5 || at[2] != ':') return null;
                foreach (int i in new[] { 0, 1, 3, 4 })
                    if (at[i] < '0' || at[i] > '9') return null;
                int hour = (at[0] - '0') * 10 + (at[1] - '0'), minute = (at[3] - '0') * 10 + (at[4] - '0');
                return hour < 24 && minute < 60 ? hour * 60 + minute : (int?)null;
            }

            private bool Activity(string? activity, string path)
            {
                if (activity is null) { TextsValidator.Missing(_r, path, "activité (« fournil », « taverne »…)"); return false; }
                // Chaque activité a son texte (« text.activity.fournil » : « au fournil »), montré au-dessus du PNJ et par la boutique.
                if (activity.Length <= MaxActivityLength && LocalId.IsMatch(activity)) return Text(ActivityTextPrefix + activity, path);
                _r.Add(path, ValidationCode.InvalidValue, $"activité « {activity} » mal formée : minuscules, chiffres et « _ », {MaxActivityLength} caractères au plus.");
                return false;
            }

            /// <summary>Sous-lot V2.3 : une place de l'emploi du temps, dans l'aire praticable de la zone du PNJ et hors des obstacles.</summary>
            private bool Spot(PointData? position, string path, ZoneDefinition? home)
            {
                if (position is null || position.X is null || position.Z is null) { TextsValidator.Missing(_r, path, "[x, z]"); return false; }
                if (home is null) return true;
                GroundVector at = Point(position);
                if (!Inside(at, home)) { _r.Add(path, ValidationCode.OutOfRange, "place hors de l'aire praticable de la zone du PNJ."); return false; }
                if (home.Setup.Space is CombatSpace space && ZoneValidator.Clear(at, ZoneValidator.CharacterRadius, space, "d'un PNJ") is string why)
                { _r.Add(path, ValidationCode.InvalidValue, why); return false; }
                return true;
            }

            /// <summary>
            /// Sous-lot V1.9.6 (schéma 6) : chaque scène a un identifiant unique « scene.… », une zone qui est un intérieur relié (indoor, une porte
            /// vers la zone de l'histoire et une de celle-ci vers lui, et rien d'autre ne mène à elle), au plus une scène par zone ; un fait de
            /// début qui doit pouvoir être appris, un fait de fin qui est celui d'un chef de la zone de la scène ; des textes connus.
            /// </summary>
            private List<Scene> CheckScenes()
            {
                var scenes = new List<Scene>();
                if (_d.Scenes is null) return scenes;
                if (_schema < Schema6)
                {
                    _r.Add("$.data.scenes", ValidationCode.InvalidValue, $"scènes inconnues en version {_schema} du format : version {Schema6} demandée.");
                    return scenes;
                }
                var ids = new HashSet<string>(StringComparer.Ordinal);
                var zones = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < _d.Scenes.Count; i++)
                {
                    string path = $"$.data.scenes[{i}]";
                    if (!(_d.Scenes[i] is SceneData x)) { TextsValidator.Missing(_r, path, "scène"); continue; }
                    bool ok = true;
                    if (x.Id is null) { TextsValidator.Missing(_r, path + ".id", "« scene.… »"); ok = false; }
                    else if (!SceneId.IsMatch(x.Id)) { _r.Add(path + ".id", ValidationCode.InvalidValue, $"scène « {x.Id} » mal formée : « scene.… »."); ok = false; }
                    else if (!ids.Add(x.Id)) { _r.Add(path + ".id", ValidationCode.DuplicateId, $"scène « {x.Id} » en double."); ok = false; }
                    ZoneDefinition? zone = null;
                    if (x.Zone is null) { TextsValidator.Missing(_r, path + ".zone", "intérieur de la scène"); ok = false; }
                    else if (!(_interiors.FirstOrDefault(z => z.Id == x.Zone) is ZoneDefinition found))
                    { _r.Add(path + ".zone", ValidationCode.UnknownReference, $"zone inconnue « {x.Zone} » (un intérieur relié par des portes attendu)."); ok = false; }
                    else if (!found.Indoor) { _r.Add(path + ".zone", ValidationCode.InvalidValue, $"« {x.Zone} » n'est pas un intérieur."); ok = false; }
                    else if (!zones.Add(found.Id)) { _r.Add(path + ".zone", ValidationCode.DuplicateId, $"deux scènes dans « {x.Zone} »."); ok = false; }
                    else if (!found.Doors.Any(d => d.To == _zone.Id) || !_zone.Doors.Any(d => d.To == found.Id)
                        || _interiors.Any(z => z.Id != found.Id && z.Doors.Any(d => d.To == found.Id)))
                    { _r.Add(path + ".zone", ValidationCode.InvalidValue, $"« {x.Zone} » : une porte vers la zone de l'histoire, une porte de celle-ci vers elle, et aucune autre."); ok = false; }
                    else zone = found;
                    ok &= Text(x.Actor, path + ".actor") & Text(x.Text, path + ".text") & Text(x.Back, path + ".back");
                    if (!IsFactId(x.Start)) { _r.Add(path + ".start", ValidationCode.InvalidValue, $"fait « {x.Start} » mal formé : « fact.… »."); ok = false; }
                    else _factsNeeded.Add((x.Start!, path + ".start"));
                    if (!IsFactId(x.End)) { _r.Add(path + ".end", ValidationCode.InvalidValue, $"fait « {x.End} » mal formé : « fact.… »."); ok = false; }
                    else if (x.End == x.Start) { _r.Add(path + ".end", ValidationCode.InvalidValue, "fait de fin égal au fait de début."); ok = false; }
                    else if (zone != null && zone.Bosses.All(b => b.Fact != x.End))
                    { _r.Add(path + ".end", ValidationCode.UnknownReference, $"fait « {x.End} » : celui d'un chef de « {zone.Id} » attendu."); ok = false; }
                    if (x.End != null && x.End.StartsWith(MetFactPrefix, StringComparison.Ordinal))
                    { _r.Add(path + ".end", ValidationCode.InvalidValue, $"fait « {x.End} » réservé : « {MetFactPrefix}… » est appris par le cœur au premier dialogue avec le PNJ."); ok = false; }
                    if (x.End != null) _factsSet.Add(x.End);   // appris par la victoire, ou en passant la scène
                    if (ok) scenes.Add(new Scene(x.Id!, x.Zone!, x.Actor!, x.Start!, x.End!, x.Text!, x.Back!));
                }
                return scenes;
            }

            private void Declare<T>(List<T?>? list, string path, int max, Func<T?, string?> id, Regex pattern, HashSet<string> ids) where T : class
            {
                if (list is null) { TextsValidator.Missing(_r, path, "liste, éventuellement vide"); return; }
                if (list.Count > max) _r.Add(path, ValidationCode.LimitExceeded, $"{list.Count} éléments, au plus {max}.");
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (list[i] is null) { TextsValidator.Missing(_r, p, "élément"); continue; }
                    string? value = id(list[i]);
                    if (value is null) TextsValidator.Missing(_r, p + ".id", "identifiant");
                    else if (value.Length > 200 || !pattern.IsMatch(value)) _r.Add(p + ".id", ValidationCode.InvalidValue, $"identifiant « {value} » mal formé.");
                    else if (!ids.Add(value)) _r.Add(p + ".id", ValidationCode.DuplicateId, $"identifiant « {value} » déjà donné plus haut.");
                }
            }

            /// <summary>
            /// Relecture de la PR #76 : les conditions d'ouverture « après une autre quête » (questDone, questActive, questAt, questReward) ne
            /// forment pas de cycle (A s'ouvre après B, B après A : aucune ne s'ouvrirait). Chaque condition d'un cycle est refusée, à son
            /// chemin <c>quests[i].requires[j]</c>.
            /// </summary>
            private void CheckRequirementCycles(IReadOnlyList<Quest> quests)
            {
                static bool Gate(StoryCondition c) => c.Kind is ConditionKind.QuestDone or ConditionKind.QuestActive or ConditionKind.QuestAt or ConditionKind.QuestReward;
                // Revue Codex de la PR #76 : un identifiant de quête donné deux fois est déjà refusé (Declare) ; seule sa première quête compte
                // ici (jamais d'exception avant le rapport).
                var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (Quest q in quests)
                    if (!edges.ContainsKey(q.Id))
                        edges[q.Id] = q.Requires.Where(Gate).Select(c => c.Id).Where(t => t != q.Id).Distinct(StringComparer.Ordinal).ToList();
                bool Reaches(string from, string to)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    var stack = new Stack<string>();
                    stack.Push(from);
                    while (stack.Count > 0)
                    {
                        string q = stack.Pop();
                        if (q == to) return true;
                        if (!seen.Add(q) || !edges.TryGetValue(q, out List<string> next)) continue;
                        foreach (string n in next) stack.Push(n);
                    }
                    return false;
                }
                if (_d.Quests is null) return;
                for (int i = 0; i < _d.Quests.Count; i++)
                {
                    if (_d.Quests[i]?.Id is not string id || quests.FirstOrDefault(q => q.Id == id) is not Quest quest) continue;
                    if (_d.Quests.Take(i).Any(earlier => earlier?.Id == id)) continue;   // doublon : déjà refusé à son identifiant
                    for (int j = 0; j < quest.Requires.Count; j++)
                    {
                        StoryCondition c = quest.Requires[j];
                        if (Gate(c) && c.Id != id && Reaches(c.Id, id))
                            _r.Add($"$.data.quests[{i}].requires[{j}]", ValidationCode.InvalidValue, $"cycle d'ouverture : « {c.Id} » s'ouvre elle-même après « {id} ».");
                    }
                }
            }

            private Dialogue? CheckDialogue(DialogueData x, string path)
            {
                bool ok = true;
                var nodeIds = new HashSet<string>(StringComparer.Ordinal);
                if (x.Nodes is null) { TextsValidator.Missing(_r, path + ".nodes", "nœuds"); return null; }
                if (x.Nodes.Count < 1 || x.Nodes.Count > MaxNodes) { _r.Add(path + ".nodes", ValidationCode.OutOfRange, $"de 1 à {MaxNodes} nœuds."); ok = false; }
                for (int i = 0; i < x.Nodes.Count; i++)
                    if (x.Nodes[i]?.Id is string id)
                    {
                        if (!LocalId.IsMatch(id) || id.Length > 64) { _r.Add($"{path}.nodes[{i}].id", ValidationCode.InvalidValue, $"identifiant « {id} » mal formé."); ok = false; }
                        else if (!nodeIds.Add(id)) { _r.Add($"{path}.nodes[{i}].id", ValidationCode.DuplicateId, $"nœud « {id} » déjà donné."); ok = false; }
                    }
                    else { TextsValidator.Missing(_r, $"{path}.nodes[{i}].id", "identifiant du nœud"); ok = false; }
                var entries = new List<DialogueEntry>();
                if (x.Entries is null) { TextsValidator.Missing(_r, path + ".entries", "entrées"); ok = false; }
                else
                {
                    // Sous-lot V2.6.1 : 32 répliques depuis la version 11 ; 16 avant (une ancienne histoire est jugée par sa propre borne).
                    int maxEntries = _schema >= Schema11 ? MaxEntries : MaxEntriesBefore11;
                    if (x.Entries.Count < 1 || x.Entries.Count > maxEntries) { _r.Add(path + ".entries", ValidationCode.OutOfRange, $"de 1 à {maxEntries} entrées."); ok = false; }
                    for (int i = 0; i < x.Entries.Count; i++)
                    {
                        string p = $"{path}.entries[{i}]";
                        if (x.Entries[i] is not DialogueEntryData e) { TextsValidator.Missing(_r, p, "entrée"); ok = false; continue; }
                        List<StoryCondition>? conditions = ConditionsOf(e.Conditions, p + ".conditions");
                        if (e.Node is null || !nodeIds.Contains(e.Node)) { _r.Add(p + ".node", ValidationCode.UnknownReference, $"nœud inconnu « {e.Node} »."); ok = false; }
                        if (conditions is null) ok = false;
                        else if (ok) entries.Add(new DialogueEntry(conditions, e.Node!));
                    }
                }
                var nodes = new List<DialogueNode>();
                for (int i = 0; i < x.Nodes.Count; i++)
                {
                    string p = $"{path}.nodes[{i}]";
                    if (x.Nodes[i] is not DialogueNodeData n) { ok = false; continue; }
                    bool nodeOk = Text(n.Text, p + ".text");
                    var choices = new List<DialogueChoice>();
                    if (n.Choices is null) { TextsValidator.Missing(_r, p + ".choices", "réponses, éventuellement vide"); nodeOk = false; }
                    else
                    {
                        if (n.Choices.Count > MaxChoices) { _r.Add(p + ".choices", ValidationCode.LimitExceeded, $"au plus {MaxChoices} réponses."); nodeOk = false; }
                        for (int k = 0; k < n.Choices.Count; k++)
                        {
                            string cp = $"{p}.choices[{k}]";
                            if (n.Choices[k] is not DialogueChoiceData ch) { TextsValidator.Missing(_r, cp, "réponse"); nodeOk = false; continue; }
                            bool chOk = Text(ch.Text, cp + ".text");
                            List<StoryCondition>? conditions = ConditionsOf(ch.Conditions, cp + ".conditions");
                            List<StoryEffect>? effects = EffectsOf(ch.Effects, cp + ".effects", skip: true, contest: true);
                            // Sous-lot V2.10 : concourir ferme le concours : la réponse demande qu'il soit ouvert (sinon il se rejouerait sans fin).
                            if (effects != null && conditions != null)
                                for (int e = 0; e < effects.Count; e++)
                                    if (effects[e].Kind == EffectKind.Contest && !conditions.Any(c => c.Kind == ConditionKind.ContestOpen && c.ContestKey == effects[e].ContestKey))
                                    {
                                        _r.Add($"{cp}.effects[{e}].id", ValidationCode.InvalidValue,
                                            $"concours « {effects[e].ContestKey} » : la réponse doit demander « contestOpen » de la même fête (et de la même piste).");
                                        chOk = false;
                                    }
                            // V3.25.2 (schéma 21) : célébrer une fois : la réponse demande que ce ne soit pas encore fait (rien en double).
                            if (effects != null && conditions != null)
                                for (int e = 0; e < effects.Count; e++)
                                    if (effects[e].Kind == EffectKind.Celebrate && _occasions[effects[e].Id] is string done
                                        && !conditions.Any(c => c.Kind == ConditionKind.NotFact && c.Id == done))
                                    {
                                        _r.Add($"{cp}.effects[{e}].id", ValidationCode.InvalidValue,
                                            $"fête « {effects[e].Id} » célébrée : la réponse doit demander « notFact » de « {done} » (une seule fois).");
                                        chOk = false;
                                    }
                            // Concours de pâtisserie (schéma 15) : présenter une pâtisserie demande de l'avoir, de cette qualité exacte.
                            if (effects != null && conditions != null)
                                for (int e = 0; e < effects.Count; e++)
                                    if (effects[e].Kind == EffectKind.Present
                                        && !conditions.Any(c => c.Kind == ConditionKind.HasSigned && c.Id == effects[e].Id && c.Quality == effects[e].Quality))
                                    {
                                        _r.Add($"{cp}.effects[{e}].id", ValidationCode.InvalidValue,
                                            $"pâtisserie « {effects[e].Id} » présentée : la réponse doit demander « hasSigned » du même objet et de la même qualité.");
                                        chOk = false;
                                    }
                            // Relecture indépendante de la PR #186 : on ne présente qu'au concours d'une fête, qui se referme : sans cela, la
                            // réponse se rejouerait à volonté (et ses prix avec).
                            if (effects != null && conditions != null && effects.Any(x => x.Kind == EffectKind.Present)
                                && !effects.Any(x => x.Kind == EffectKind.Contest && conditions.Any(c => c.Kind == ConditionKind.ContestOpen && c.ContestKey == x.ContestKey)))
                            {
                                int e = effects.FindIndex(x => x.Kind == EffectKind.Present);
                                _r.Add($"{cp}.effects[{e}].do", ValidationCode.InvalidValue,
                                    "effet « present » : la réponse doit aussi concourir (« contest ») à une fête dont elle demande « contestOpen ».");
                                chOk = false;
                            }
                            if (!ch.HasNext) { TextsValidator.Missing(_r, cp + ".next", "nœud suivant, ou null pour finir"); chOk = false; }
                            else if (ch.Next != null && !nodeIds.Contains(ch.Next)) { _r.Add(cp + ".next", ValidationCode.UnknownReference, $"nœud inconnu « {ch.Next} »."); chOk = false; }
                            if (chOk && conditions != null && effects != null) choices.Add(new DialogueChoice(ch.Text!, conditions, effects, ch.Next));
                            else nodeOk = false;
                        }
                    }
                    List<DialogueLine>? lines = LinesOf(n.Lines, p + ".lines");
                    if (lines is null) nodeOk = false;
                    if (nodeOk && n.Id != null) nodes.Add(new DialogueNode(n.Id, n.Text!, choices, lines));
                    else ok = false;
                }
                return ok && x.Id != null ? new Dialogue(x.Id, entries, nodes) : null;
            }

            /// <summary>
            /// Sous-lot V2.3 (schéma 9) : répliques d'un nœud selon le moment (absentes : liste vide). Au plus <see cref="MaxLines"/> ; chacune
            /// a au moins une condition (sans condition, elle cacherait toujours le texte du nœud) et un texte connu. Null : erreur au rapport.
            /// </summary>
            private List<DialogueLine>? LinesOf(List<DialogueLineData?>? data, string path)
            {
                var lines = new List<DialogueLine>();
                if (data is null) return lines;
                if (_schema < Schema9)
                {
                    _r.Add(path, ValidationCode.InvalidValue, $"répliques « lines » inconnues en version {_schema} du format : version {Schema9} demandée.");
                    return null;
                }
                int max = _schema >= Schema20 ? MaxLines : MaxLinesBefore20;   // V3.24.7 : 12 en version 20, 8 avant
                if (data.Count > max) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {max} répliques."); return null; }
                bool ok = true;
                for (int i = 0; i < data.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (data[i] is not DialogueLineData x) { TextsValidator.Missing(_r, p, "réplique"); ok = false; continue; }
                    bool lineOk = Text(x.Text, p + ".text");
                    List<StoryCondition>? conditions = ConditionsOf(x.Conditions, p + ".conditions");
                    if (conditions is null) lineOk = false;
                    else if (conditions.Count == 0) { _r.Add(p + ".conditions", ValidationCode.InvalidValue, "au moins une condition : sans condition, mettre le texte dans le nœud."); lineOk = false; }
                    if (lineOk) lines.Add(new DialogueLine(conditions!, x.Text!));
                    else ok = false;
                }
                return ok ? lines : null;
            }

            private Quest? CheckQuest(QuestData q, string path)
            {
                bool ok = Text(q.Name, path + ".name");
                var steps = new List<QuestStep>();
                if (q.Steps is null) { TextsValidator.Missing(_r, path + ".steps", "étapes"); return null; }
                if (q.Steps.Count < 1 || q.Steps.Count > MaxSteps) { _r.Add(path + ".steps", ValidationCode.OutOfRange, $"de 1 à {MaxSteps} étapes."); ok = false; }
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < q.Steps.Count; i++)
                {
                    string p = $"{path}.steps[{i}]";
                    if (q.Steps[i] is not QuestStepData s) { TextsValidator.Missing(_r, p, "étape"); ok = false; continue; }
                    bool stepOk = true;
                    if (s.Id is null) { TextsValidator.Missing(_r, p + ".id", "identifiant de l'étape"); stepOk = false; }
                    else if (!LocalId.IsMatch(s.Id) || s.Id.Length > 64 || s.Id == Saves.QuestProgress.Done || s.Id == Saves.QuestProgress.Reward)
                    {
                        _r.Add(p + ".id", ValidationCode.InvalidValue,
                            $"identifiant « {s.Id} » mal formé (« done » est réservé à une quête terminée, « reward » à une récompense au choix en attente).");
                        stepOk = false;
                    }
                    else if (!ids.Add(s.Id)) { _r.Add(p + ".id", ValidationCode.DuplicateId, $"étape « {s.Id} » déjà donnée."); stepOk = false; }
                    stepOk &= Text(s.Text, p + ".text");
                    Objective? objective = ObjectiveOf(s.Objective, p + ".objective");
                    List<StoryEffect>? effects = EffectsOf(s.Effects, p + ".effects");
                    if (stepOk && objective != null && effects != null) steps.Add(new QuestStep(s.Id!, s.Text!, objective, effects));
                    else ok = false;
                }
                List<StoryEffect>? rewards = EffectsOf(q.Effects, path + ".effects");
                // Sous-lot V1.6 : onglet du journal (obligatoire), conditions d'ouverture et récompenses au choix (facultatives).
                QuestCategory category = QuestCategory.Main;
                if (q.Category is null) { TextsValidator.Missing(_r, path + ".category", "« main » ou « side »"); ok = false; }
                else if (!Categories.TryGetValue(q.Category, out category))
                { _r.Add(path + ".category", ValidationCode.InvalidValue, $"catégorie inconnue « {q.Category} » ; possibles : {string.Join(", ", Categories.Keys)}."); ok = false; }
                List<StoryCondition>? requires = q.Requires is null ? new List<StoryCondition>() : ConditionsOf(q.Requires, path + ".requires");
                // Relecture de la PR #76 : une quête ne s'ouvre pas sur son propre état (elle ne s'ouvrirait jamais).
                if (requires != null && q.Id != null)
                    for (int j = 0; j < requires.Count; j++)
                        if (requires[j].Id == q.Id && requires[j].Kind is ConditionKind.QuestDone or ConditionKind.QuestActive or ConditionKind.QuestAt or ConditionKind.QuestReward)
                        { _r.Add($"{path}.requires[{j}].id", ValidationCode.InvalidValue, "une quête ne s'ouvre pas sur son propre état : elle ne s'ouvrirait jamais."); ok = false; }
                var choices = new List<RewardChoice>();
                if (q.RewardChoice != null)
                {
                    string cp = path + ".rewardChoice";
                    List<StoryEffect>? offered = EffectsOf(q.RewardChoice, cp);
                    if (q.RewardChoice.Count < MinRewardChoices || q.RewardChoice.Count > MaxRewardChoices)
                    { _r.Add(cp, ValidationCode.OutOfRange, $"de {MinRewardChoices} à {MaxRewardChoices} récompenses au choix."); ok = false; }
                    if (offered is null) ok = false;
                    else
                        for (int i = 0; i < offered.Count; i++)
                        {
                            if (offered[i].Kind != EffectKind.GiveItem)
                            { _r.Add($"{cp}[{i}].do", ValidationCode.InvalidValue, "une récompense au choix est un objet (giveItem)."); ok = false; }
                            else if (choices.Any(x => x.Item == offered[i].Id))
                            { _r.Add($"{cp}[{i}].id", ValidationCode.DuplicateId, $"objet « {offered[i].Id} » déjà proposé."); ok = false; }
                            else choices.Add(new RewardChoice(offered[i].Id, (int)offered[i].Value));
                        }
                }
                // Sous-lot V1.9.7 : « skippable » est nouveau en version 7.
                if (q.Skippable != null && _schema < Schema7)
                {
                    _r.Add(path + ".skippable", ValidationCode.InvalidValue, $"champ « skippable » inconnu en version {_schema} du format : version {Schema7} demandée.");
                    ok = false;
                }
                return ok && rewards != null && requires != null && q.Id != null
                    ? new Quest(q.Id, q.Name!, steps, rewards, category, requires, choices, q.Skippable == true) : null;
            }

            private List<StoryCondition>? ConditionsOf(List<TermData?>? terms, string path)
            {
                if (terms is null) { TextsValidator.Missing(_r, path, "conditions, éventuellement vide"); return null; }
                if (terms.Count > MaxTerms) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxTerms} conditions."); return null; }
                var list = new List<StoryCondition>();
                for (int i = 0; i < terms.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (terms[i] is not TermData t || t.Kind is null) { TextsValidator.Missing(_r, p + ".if", "nature de la condition"); continue; }
                    if (!Conditions.TryGetValue(t.Kind, out ConditionKind kind))
                    {
                        _r.Add(p + ".if", ValidationCode.UnknownReference, $"condition inconnue « {t.Kind} » ; possibles : {string.Join(", ", Conditions.Keys)}.");
                        continue;
                    }
                    if (!NoNpc(t, p)) continue;
                    if (!LaneOk(t, p, kind == ConditionKind.ContestOpen, out string? conditionLane)) continue;
                    if (kind == ConditionKind.HasSigned)   // concours de pâtisserie (schéma 15)
                    {
                        if (!Since15(t.Kind, p + ".if")) continue;
                        bool any = !t.Present.Contains("quality") && t.Quality is null;
                        if (SignedItemRef(t, p) & (any || ExactQualityRef(t, p)) & NoValue(t, p) & NoStep(t, p))
                            list.Add(new StoryCondition(kind, t.Id!, 0, null, any ? (ItemQuality?)null : ExactQualities[t.Quality!]));
                        continue;
                    }
                    if (!NoQuality(t, p)) continue;
                    bool ok = kind switch
                    {
                        ConditionKind.LevelAtLeast => NoId(t, p) && Value(t, p, 1, MaxLevel) && NoStep(t, p) && CapWarning(t, p),
                        ConditionKind.GuildRankAtLeast => RankRef(t, p) && NoValue(t, p) && NoStep(t, p),   // sous-lot V1.7
                        ConditionKind.Fact or ConditionKind.NotFact => Fact(t, p, needed: kind == ConditionKind.Fact) && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.QuestNotStarted or ConditionKind.QuestActive or ConditionKind.QuestDone or ConditionKind.QuestReward =>
                            Ref(t, p, _quests.Keys, "quête") && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.QuestAt => Ref(t, p, _quests.Keys, "quête") && QuestStepRef(t, p) && NoValue(t, p),
                        ConditionKind.TrustAtLeast or ConditionKind.TrustBelow => Ref(t, p, _npcs, "PNJ") && Value(t, p, -MaxTrust, MaxTrust) && NoStep(t, p),
                        ConditionKind.HasItem => ItemRef(t, p) && Value(t, p, 1, MaxCount) && NoStep(t, p),
                        ConditionKind.Phase => Ref(t, p, Phases, "moment de la journée") && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.Weather => WeatherKnown(p) && Ref(t, p, Weathers, "temps") && NoValue(t, p) && NoStep(t, p),   // sous-lot V2.2
                        ConditionKind.Activity => ActivityRef(t, p) && NoValue(t, p),   // sous-lot V2.3 (schéma 9)
                        ConditionKind.ScarsAtLeast or ConditionKind.ScarsBelow =>   // sous-lot V2.6.1 (schéma 11)
                            Since11(t.Kind, p + ".if") && ScarredRift(t, p) && Value(t, p, 0, EdS.Data.Saves.SavedScar.MaxEntries) && NoStep(t, p),
                        ConditionKind.ReputationAtLeast or ConditionKind.ReputationBelow =>   // sous-lot V2.7 (schéma 12)
                            Since12(t.Kind, p + ".if") && FactionRef(t, p) && Value(t, p, Reputations.Min, Reputations.Max) && NoStep(t, p),
                        ConditionKind.Standing or ConditionKind.StandingAtLeast =>
                            Since12(t.Kind, p + ".if") && FactionRef(t, p) && TierRef(t, p) && NoValue(t, p),
                        ConditionKind.Festival =>   // sous-lot V2.10 (schéma 13)
                            Since13(t.Kind, p + ".if") && Ref(t, p, _festivals.Append(AnyFestival), "fête") && Playable(t, p) && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.Ceremony => Since21(t.Kind, p + ".if") && Ref(t, p, _festivals, "fête") && IsOccasion(t, p, true) && NoValue(t, p) && NoStep(t, p),   // V3.25.2
                        ConditionKind.ContestOpen => Since13(t.Kind, p + ".if") && Ref(t, p, _festivals, "fête") && Playable(t, p) && IsOccasion(t, p, false) && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.ContestRound => Since13(t.Kind, p + ".if") && Ref(t, p, _festivals, "fête") && Playable(t, p) && IsOccasion(t, p, false) && NoStep(t, p)
                            && Value(t, p, 0, (_d.Festivals?.FirstOrDefault(f => f?.Id == t.Id)?.Rounds ?? 1) - 1),
                        ConditionKind.InPlace => Ref(t, p, PlaceIds(), "lieu") && NoValue(t, p) && NoStep(t, p),
                        ConditionKind.Season => Since17(t.Kind, p + ".if") && Ref(t, p, Seasons, "saison") && NoValue(t, p) && NoStep(t, p),   // V2.57
                        ConditionKind.Moon => Since20(t.Kind, p + ".if") && Ref(t, p, Moons, "état de la lune") && NoValue(t, p) && NoStep(t, p),   // V3.24.7
                        ConditionKind.CorruptionAtLeast or ConditionKind.CorruptionBelow =>
                            Since17(t.Kind, p + ".if") && NoId(t, p) && Value(t, p, 0, MaxCorruptedLands) && NoStep(t, p),
                        _ => Ref(t, p, _zone.Passages.Select(x => x.Id), "passage") && NoValue(t, p) && NoStep(t, p),
                    };
                    if (ok) list.Add(new StoryCondition(kind, t.Id ?? string.Empty, t.Value ?? 0, t.Step, null, conditionLane));
                }
                return list.Count == terms.Count ? list : null;
            }

            /// <summary>Sous-lot V1.9.7 : un effet <c>skipQuest</c> ne vise qu'une quête marquée <c>skippable</c>.</summary>
            private bool Skippable(TermData t, string p)
            {
                if (_skippable.Contains(t.Id!)) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"la quête « {t.Id} » n'est pas marquée « skippable » : elle ne se passe pas.");
                return false;
            }

            /// <param name="skip">Sous-lot V1.9.7 : l'effet <c>skipQuest</c> est permis (réponses de dialogue seulement : dans une quête, il se
            /// mêlerait à l'avancement de l'étape qui l'applique).</param>
            /// <param name="contest">Sous-lot V2.10 : l'effet <c>contest</c> est permis (réponses de dialogue seulement).</param>
            private List<StoryEffect>? EffectsOf(List<TermData?>? terms, string path, bool skip = false, bool contest = false)
            {
                if (terms is null) { TextsValidator.Missing(_r, path, "effets, éventuellement vide"); return null; }
                if (terms.Count > MaxTerms) { _r.Add(path, ValidationCode.LimitExceeded, $"au plus {MaxTerms} effets."); return null; }
                var list = new List<StoryEffect>();
                for (int i = 0; i < terms.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    if (terms[i] is not TermData t || t.Kind is null) { TextsValidator.Missing(_r, p + ".do", "nature de l'effet"); continue; }
                    if (!Effects.TryGetValue(t.Kind, out EffectKind kind))
                    {
                        _r.Add(p + ".do", ValidationCode.UnknownReference, $"effet inconnu « {t.Kind} » ; possibles : {string.Join(", ", Effects.Keys)}.");
                        continue;
                    }
                    if (!NoStep(t, p) || !NoNpc(t, p)) continue;
                    if (!LaneOk(t, p, kind == EffectKind.Contest || kind == EffectKind.Appoint, out string? effectLane)) continue;
                    if (kind == EffectKind.Present)   // concours de pâtisserie (schéma 15)
                    {
                        if (!Since15("present", p + ".do")) continue;
                        if (!contest) { _r.Add(p + ".do", ValidationCode.InvalidValue, "effet « present » permis seulement dans une réponse de dialogue."); continue; }
                        if (SignedItemRef(t, p) & ExactQualityRef(t, p) & NoValue(t, p))
                            list.Add(new StoryEffect(kind, t.Id!, 0, ExactQualities[t.Quality!]));
                        continue;
                    }
                    if (!NoQuality(t, p)) continue;
                    // Sous-lot V1.9.7 : skipQuest est nouveau en version 7.
                    if (kind == EffectKind.SkipQuest && _schema < Schema7)
                    {
                        _r.Add(p + ".do", ValidationCode.InvalidValue, $"effet « skipQuest » inconnu en version {_schema} du format : version {Schema7} demandée.");
                        continue;
                    }
                    if (kind == EffectKind.Reputation && !Since12("reputation", p + ".do")) continue;   // sous-lot V2.7
                    if (kind == EffectKind.Contest && !Since13("contest", p + ".do")) continue;   // sous-lot V2.10
                    if (kind == EffectKind.Appoint || kind == EffectKind.Celebrate)   // V3.25.2 (schéma 21)
                    {
                        if (!Since21(t.Kind, p + ".do")) continue;
                        if (!contest) { _r.Add(p + ".do", ValidationCode.InvalidValue, $"effet « {t.Kind} » permis seulement dans une réponse de dialogue."); continue; }
                        if (!(Ref(t, p, _festivals, "fête") && IsOccasion(t, p, true) && NoValue(t, p))) continue;
                        if (kind == EffectKind.Celebrate)
                        {
                            _celebrated.Add(t.Id!);
                            if (_occasions[t.Id!] is string done && IsFactId(done)) _factsSet.Add(done);
                        }
                        else if (effectLane is null) _appointed.Add(t.Id!);
                        _contestKeys.Add(effectLane is null ? t.Id! : t.Id + "." + effectLane);   // les jours retenus, dans story.festivals
                        list.Add(new StoryEffect(kind, t.Id!, 0, null, effectLane));
                        continue;
                    }
                    if (kind == EffectKind.Contest && !contest)
                    {
                        _r.Add(p + ".do", ValidationCode.InvalidValue, "effet « contest » permis seulement dans une réponse de dialogue.");
                        continue;
                    }
                    if (kind == EffectKind.SkipQuest && !skip)
                    {
                        _r.Add(p + ".do", ValidationCode.InvalidValue, "effet « skipQuest » permis seulement dans une réponse de dialogue.");
                        continue;
                    }
                    bool ok = kind switch
                    {
                        EffectKind.SetFact => Fact(t, p, needed: false) && NoValue(t, p) && NotMetFact(t, p),
                        EffectKind.Trust => Ref(t, p, _npcs, "PNJ") && Value(t, p, -MaxTrust, MaxTrust) && NonZero(t, p),
                        EffectKind.StartQuest => Ref(t, p, _quests.Keys, "quête") && NoValue(t, p),
                        EffectKind.SkipQuest => Ref(t, p, _quests.Keys, "quête") && NoValue(t, p) && Skippable(t, p),   // sous-lot V1.9.7
                        EffectKind.GiveItem or EffectKind.TakeItem => ItemRef(t, p) && Value(t, p, 1, MaxCount),
                        EffectKind.GiveXp => NoId(t, p) && Value(t, p, 1, MaxXp),
                        EffectKind.GiveMoney or EffectKind.TakeMoney => NoId(t, p) && Value(t, p, 1, MaxMoney),
                        EffectKind.GiveGuildPoints => NoId(t, p) && Value(t, p, 1, GuildRanks.MaxAward),   // sous-lot V1.7
                        EffectKind.OpenPassage => Ref(t, p, _zone.Passages.Select(x => x.Id), "passage") && NoValue(t, p),
                        EffectKind.Reputation => FactionRef(t, p) && Value(t, p, -Reputations.MaxEffect, Reputations.MaxEffect) && NonZero(t, p),   // sous-lot V2.7
                        EffectKind.Contest => Ref(t, p, _festivals, "fête") && Playable(t, p) && IsOccasion(t, p, false) && NoValue(t, p),   // sous-lot V2.10
                        _ => Ref(t, p, _discoveries, "découverte") && NoValue(t, p),
                    };
                    if (kind == EffectKind.SetFact && ok) _factsSet.Add(t.Id!);
                    if (ok && kind == EffectKind.Contest) _contestKeys.Add(effectLane is null ? t.Id! : t.Id + "." + effectLane);
                    if (ok) list.Add(new StoryEffect(kind, t.Id ?? string.Empty, t.Value ?? 0, null, effectLane));
                }
                return list.Count == terms.Count ? list : null;
            }

            private Objective? ObjectiveOf(TermData? t, string path)
            {
                if (t?.Kind is null) { TextsValidator.Missing(_r, path + ".kind", "nature de l'objectif"); return null; }
                if (!Objectives.TryGetValue(t.Kind, out ObjectiveKind kind))
                {
                    _r.Add(path + ".kind", ValidationCode.UnknownReference, $"objectif inconnu « {t.Kind} » ; possibles : {string.Join(", ", Objectives.Keys)}.");
                    return null;
                }
                if (!NoStep(t, path)) return null;
                if (kind != ObjectiveKind.Deliver && !NoNpc(t, path)) return null;
                // Sous-lot V1.9.3b : craftQuality est nouveau en version 5 ; seul cet objectif a une qualité.
                if (kind == ObjectiveKind.CraftQuality && _schema < Schema5)
                {
                    _r.Add(path + ".kind", ValidationCode.InvalidValue, $"objectif « craftQuality » inconnu en version {_schema} du format : version {Schema5} demandée.");
                    return null;
                }
                // Sous-lot V1.9.6 : practice est nouveau en version 6.
                if (kind == ObjectiveKind.Practice && _schema < Schema6)
                {
                    _r.Add(path + ".kind", ValidationCode.InvalidValue, $"objectif « practice » inconnu en version {_schema} du format : version {Schema6} demandée.");
                    return null;
                }
                // Sous-lot V2.6.1 : purify est nouveau en version 11.
                if (kind == ObjectiveKind.Purify && !Since11("purify", path + ".kind")) return null;
                if (kind != ObjectiveKind.CraftQuality && !NoQuality(t, path)) return null;
                if (!LaneOk(t, path, false, out _)) return null;   // schéma 16 : seuls contestOpen et contest ont une piste
                bool ok = kind switch
                {
                    ObjectiveKind.Purify => ScarredRift(t, path) && Value(t, path, 1, EdS.Data.Saves.SavedScar.MaxEntries),   // sous-lot V2.6.1
                    ObjectiveKind.Talk => Ref(t, path, _npcs, "PNJ") && NoValue(t, path),
                    ObjectiveKind.Deliver => ItemRef(t, path) && Value(t, path, 1, MaxCount) && NpcRef(t, path),
                    ObjectiveKind.DefeatFamily => Ref(t, path, LinkedZones().SelectMany(z => z.Populations).Select(x => x.Family), "famille de créatures") && Value(t, path, 1, MaxDefeat),
                    ObjectiveKind.Equipped => EquipmentRef(t, path) && NoValue(t, path),
                    ObjectiveKind.GuildRank => RankRef(t, path) && NoValue(t, path),   // sous-lot V1.7
                    ObjectiveKind.CraftQuality => QualityItemRef(t, path) & QualityRef(t, path) & Value(t, path, 1, MaxCount),   // sous-lot V1.9.3b
                    ObjectiveKind.Fact => Fact(t, path, needed: true) && NoValue(t, path),
                    ObjectiveKind.Reach => Ref(t, path, PlaceIds(), "lieu") && NoValue(t, path),
                    ObjectiveKind.Defeat => Ref(t, path, LinkedZones().SelectMany(z => z.Populations).Select(x => x.Creature), "population") && Value(t, path, 1, MaxDefeat),
                    ObjectiveKind.Collect => ItemRef(t, path) && Value(t, path, 1, MaxCount),
                    ObjectiveKind.Practice => Ref(t, path, PracticeActions, "geste") && Value(t, path, 1, MaxPractice),   // sous-lot V1.9.6
                    _ => Ref(t, path, _zone.Passages.Select(x => x.Id), "passage") && NoValue(t, path),
                };
                return ok ? new Objective(kind, t.Id!, t.Value ?? 1, t.Npc, kind == ObjectiveKind.CraftQuality ? Qualities[t.Quality!] : ItemQuality.Normal) : null;
            }

            private bool NotMetFact(TermData t, string p)
            {
                if (t.Id == CompanionRecruitedFact)
                {
                    _r.Add(p + ".id", ValidationCode.InvalidValue, $"fait « {t.Id} » réservé : il est appris par le cœur au recrutement du premier compagnon.");
                    return false;
                }
                if (t.Id != null && _occasions.ContainsValue(t.Id))
                {
                    _r.Add(p + ".id", ValidationCode.InvalidValue, $"fait « {t.Id} » réservé : il est appris par l'effet « celebrate » de sa fête d'occasion.");
                    return false;
                }
                if (t.Id is null || !t.Id.StartsWith(MetFactPrefix, StringComparison.Ordinal)) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"fait « {t.Id} » réservé : « {MetFactPrefix}… » est appris par le cœur au premier dialogue avec le PNJ.");
                return false;
            }

            private bool Fact(TermData t, string p, bool needed)
            {
                if (!IsFactId(t.Id)) { _r.Add(p + ".id", ValidationCode.InvalidValue, $"fait « {t.Id} » mal formé : « fact.… »."); return false; }
                if (needed) _factsNeeded.Add((t.Id!, p + ".id"));
                return true;
            }

            /// <summary>Revue Codex de la PR #174 (4e tour) : une fête du calendrier seulement ne se tient jamais au jeu : refusée dans une condition ou un effet.</summary>
            private bool Playable(TermData t, string p)
            {
                if (t.Id is null || !_calendarOnly.Contains(t.Id)) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"« {t.Id} » est une fête du calendrier seulement (affichée, jamais tenue au jeu).");
                return false;
            }

            private bool Ref(TermData t, string p, IEnumerable<string> known, string what)
            {
                if (t.Id is null) { TextsValidator.Missing(_r, p + ".id", what); return false; }
                if (known.Contains(t.Id)) return true;
                _r.Add(p + ".id", ValidationCode.UnknownReference, $"{what} inconnu(e) « {t.Id} ».");
                return false;
            }

            private bool QuestStepRef(TermData t, string p)
            {
                if (t.Step is null) { TextsValidator.Missing(_r, p + ".step", "étape de la quête"); return false; }
                if (_quests.TryGetValue(t.Id!, out List<string> steps) && steps.Contains(t.Step)) return true;
                _r.Add(p + ".step", ValidationCode.UnknownReference, $"étape inconnue « {t.Step} » de « {t.Id} ».");
                return false;
            }

            private bool ItemRef(TermData t, string p)
            {
                if (t.Id is null) { TextsValidator.Missing(_r, p + ".id", "objet"); return false; }
                if (_items.TryGetItem(t.Id, out _)) return true;
                _r.Add(p + ".id", ValidationCode.UnknownReference, $"objet inconnu « {t.Id} ».");
                return false;
            }

            /// <summary>Relecture de la PR #82 : avertit (sans refuser) d'une condition de niveau au-dessus du plafond actuel ; rend toujours vrai.</summary>
            private bool CapWarning(TermData t, string p)
            {
                if (LevelCap is int cap && t.Value > cap)
                    _r.AddWarning(p + ".value", ValidationCode.OutOfRange,
                        $"niveau {t.Value} au-dessus du plafond actuel ({cap}) : la condition ne peut pas être remplie tant que le plafond ne monte pas.");
                return true;
            }

            private bool Value(TermData t, string p, long min, long max)
            {
                if (t.Value is null) { TextsValidator.Missing(_r, p + ".value", $"entier de {min} à {max}"); return false; }
                if (t.Value >= min && t.Value <= max) return true;
                _r.Add(p + ".value", ValidationCode.OutOfRange, $"valeur hors de [{min}, {max}].");
                return false;
            }

            private bool NonZero(TermData t, string p)
            {
                if (t.Value != 0) return true;
                _r.Add(p + ".value", ValidationCode.InvalidValue, "changement nul.");
                return false;
            }

            private bool NoValue(TermData t, string p)
            {
                if (!t.Present.Contains("value") && t.Value is null) return true;   // revue Codex de la PR #46 : renseigné hors du lecteur JSON aussi
                _r.Add(p + ".value", ValidationCode.InvalidValue, "pas de valeur pour cette nature.");
                return false;
            }

            private bool NoId(TermData t, string p)
            {
                if (!t.Present.Contains("id") && t.Id is null) return true;   // revue Codex de la PR #46 : renseigné hors du lecteur JSON aussi
                _r.Add(p + ".id", ValidationCode.InvalidValue, "pas d'identifiant pour cette nature.");
                return false;
            }

            /// <summary>Sous-lot V1.6 : seul l'objectif deliver nomme un PNJ (<c>npc</c>).</summary>
            private bool NoNpc(TermData t, string p)
            {
                if (!t.Present.Contains("npc") && t.Npc is null) return true;
                _r.Add(p + ".npc", ValidationCode.InvalidValue, "seul l'objectif deliver nomme un PNJ.");
                return false;
            }

            /// <summary>Sous-lot V1.9.3b : seul l'objectif craftQuality a une qualité (<c>quality</c>).</summary>
            private bool NoQuality(TermData t, string p)
            {
                if (!t.Present.Contains("quality") && t.Quality is null) return true;
                _r.Add(p + ".quality", ValidationCode.InvalidValue, "seul l'objectif craftQuality a une qualité.");
                return false;
            }

            /// <summary>Sous-lot V1.9.3b : qualité minimale connue (« superior » ou « masterwork »).</summary>
            private bool QualityRef(TermData t, string p)
            {
                if (t.Quality is null) { TextsValidator.Missing(_r, p + ".quality", $"qualité minimale ({string.Join(", ", Qualities.Keys)})"); return false; }
                if (Qualities.ContainsKey(t.Quality)) return true;
                _r.Add(p + ".quality", ValidationCode.UnknownReference, $"qualité inconnue « {t.Quality} » ; possibles : {string.Join(", ", Qualities.Keys)}.");
                return false;
            }

            /// <summary>Sous-lot V1.9.3b : un objet qui prend une qualité de fabrication (équipement des places du combat, non nommé).</summary>
            private bool QualityItemRef(TermData t, string p)
            {
                if (!ItemRef(t, p)) return false;
                _items.TryGetItem(t.Id!, out ItemDefinition item);
                if (_items.TakesQuality(item)) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"« {t.Id} » ne prend pas de qualité de fabrication (un équipement des places du combat, non nommé).");
                return false;
            }

            private bool NpcRef(TermData t, string p)
            {
                if (t.Npc is null) { TextsValidator.Missing(_r, p + ".npc", "PNJ à qui livrer"); return false; }
                if (_npcs.Contains(t.Npc)) return true;
                _r.Add(p + ".npc", ValidationCode.UnknownReference, $"PNJ inconnu « {t.Npc} ».");
                return false;
            }

            /// <summary>Sous-lot V1.7 : un rang de la Guilde des aventuriers (« g » à « sss »).</summary>
            private bool RankRef(TermData t, string p)
            {
                if (t.Id is null) { TextsValidator.Missing(_r, p + ".id", "rang de la guilde (g, f, e…)"); return false; }
                if (GuildRanks.IsRank(t.Id)) return true;
                _r.Add(p + ".id", ValidationCode.UnknownReference, $"rang inconnu « {t.Id} » ; possibles : {GuildRanks.Known}.");
                return false;
            }

            private bool EquipmentRef(TermData t, string p)
            {
                if (!ItemRef(t, p)) return false;
                _items.TryGetItem(t.Id!, out ItemDefinition item);
                if (item.Slot != null) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"« {t.Id} » ne se porte pas (aucun emplacement).");
                return false;
            }

            /// <summary>Sous-lot V2.2 : la condition <c>weather</c> n'existe qu'à partir de la version 8 du format.</summary>
            /// <summary>Sous-lot V2.6.1 : <paramref name="what"/> (objectif <c>purify</c>, conditions de cicatrices) demande la version 11.</summary>
            private bool Since11(string what, string p)
            {
                if (_schema >= Schema11) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema11} demandée.");
                return false;
            }

            /// <summary>Sous-lot V2.7 : <paramref name="what"/> (réputation) demande la version 12.</summary>
            /// <summary>Sous-lot V2.10 : <paramref name="what"/> demande la version 13 (fêtes).</summary>
            /// <summary>Concours de pâtisserie : <paramref name="what"/> est connu depuis la version 15.</summary>
            /// <summary>
            /// V2.57 (schéma 17) : zones où un lieu ou une créature d'un objectif peut se trouver : la zone de l'histoire, puis, depuis la
            /// version 17, les zones qui lui sont reliées (intérieurs, dessous, Envers) ; avant, la zone de l'histoire seule.
            /// </summary>
            private IEnumerable<ZoneDefinition> LinkedZones() => _schema >= Schema17 ? new[] { _zone }.Concat(_interiors) : new[] { _zone };

            private IEnumerable<string> PlaceIds() => LinkedZones().SelectMany(z => z.Places).Select(x => x.Id).Distinct(StringComparer.Ordinal);

            private bool Since20(string what, string p)
            {
                if (_schema >= Schema20) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema20} demandée.");
                return false;
            }

            /// <summary>V3.25.2 : <paramref name="what"/> (fêtes d'occasion, places et journées selon des faits) demande la version 21.</summary>
            private bool Since21(string what, string p)
            {
                if (_schema >= CurrentSchemaVersion) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {CurrentSchemaVersion} demandée.");
                return false;
            }

            private bool Since17(string what, string p)
            {
                if (_schema >= Schema17) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema17} demandée.");
                return false;
            }

            private bool Since15(string what, string p)
            {
                if (_schema >= Schema15) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema15} demandée.");
                return false;
            }

            /// <summary>
            /// Schéma 16 : piste d'un concours (<c>lane</c>), seulement sur <c>contestOpen</c> et <c>contest</c> (<paramref name="allowed"/>),
            /// au format ; rend la piste (null sans piste) dans <paramref name="lane"/>.
            /// </summary>
            private bool LaneOk(TermData t, string p, bool allowed, out string? lane)
            {
                lane = null;
                if (!t.Present.Contains("lane") && t.Lane is null) return true;
                if (!allowed) { _r.Add(p + ".lane", ValidationCode.InvalidValue, "seuls « contestOpen », « contest » et « appoint » ont une piste (lane)."); return false; }
                if (_schema < Schema16)
                {
                    _r.Add(p + ".lane", ValidationCode.InvalidValue, $"« lane » inconnu en version {_schema} du format : version {Schema16} demandée.");
                    return false;
                }
                if (t.Lane is null || !LaneName.IsMatch(t.Lane)) { _r.Add(p + ".lane", ValidationCode.InvalidValue, "piste : [a-z0-9_], de 1 à 32 caractères."); return false; }
                // Revue Codex de la PR #189 : la clé « fête.piste » est gardée par la sauvegarde, qui n'en relit pas de plus longue.
                if (t.Id != null && t.Id.Length + 1 + t.Lane.Length > EdS.Data.Saves.SavedStory.MaxFestivalKeyLength)
                {
                    _r.Add(p + ".lane", ValidationCode.OutOfRange,
                        $"clé de concours « fête.piste » de {t.Id.Length + 1 + t.Lane.Length} caractères : au plus {EdS.Data.Saves.SavedStory.MaxFestivalKeyLength}.");
                    return false;
                }
                lane = t.Lane;
                return true;
            }

            /// <summary>Concours de pâtisserie : qualité exacte connue (« normal », « superior » ou « masterwork »), obligatoire.</summary>
            private bool ExactQualityRef(TermData t, string p)
            {
                if (t.Quality is null) { TextsValidator.Missing(_r, p + ".quality", $"qualité ({string.Join(", ", ExactQualities.Keys)})"); return false; }
                if (ExactQualities.ContainsKey(t.Quality)) return true;
                _r.Add(p + ".quality", ValidationCode.UnknownReference, $"qualité inconnue « {t.Quality} » ; possibles : {string.Join(", ", ExactQualities.Keys)}.");
                return false;
            }

            /// <summary>Concours de pâtisserie : une pâtisserie de concours du catalogue (objet de soin marqué <c>craftQuality</c>).</summary>
            private bool SignedItemRef(TermData t, string p)
            {
                if (!ItemRef(t, p)) return false;
                _items.TryGetItem(t.Id!, out ItemDefinition item);
                if (_items.SignsAlways(item)) return true;
                _r.Add(p + ".id", ValidationCode.InvalidValue, $"« {t.Id} » n'est pas une pâtisserie de concours (objet de soin marqué craftQuality).");
                return false;
            }

            private bool Since13(string what, string p)
            {
                if (_schema >= Schema13) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema13} demandée.");
                return false;
            }

            /// <summary>
            /// Sous-lot V2.10 (schéma 13) : fêtes d'un PNJ de passage : des fêtes connues, une fois chacune ; le PNJ vit dans la zone de
            /// l'histoire, sans emploi du temps (il vient pour la fête et repart). Absentes : liste vide. Null : erreur au rapport.
            /// </summary>
            private List<string>? NpcFestivals(NpcData n, string path)
            {
                var list = new List<string>();
                if (n.Festivals is null) return list;
                if (!Since13("festivals", path)) return null;
                bool ok = true;
                if (n.Festivals.Count < 1) { _r.Add(path, ValidationCode.OutOfRange, $"de 1 à {MaxFestivals} fêtes (absentes : toujours là)."); ok = false; }
                if (n.Zone != null) { _r.Add(path, ValidationCode.InvalidValue, "un PNJ de passage vient sur la place : pas dans un intérieur."); ok = false; }
                if (n.Schedule != null) { _r.Add(path, ValidationCode.InvalidValue, "un PNJ de passage n'a pas d'emploi du temps : il est à son étal pendant la fête."); ok = false; }
                for (int i = 0; i < n.Festivals.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    string? id = n.Festivals[i];
                    if (id is null || !_festivals.Contains(id)) { _r.Add(p, ValidationCode.UnknownReference, $"fête inconnue « {id} »."); ok = false; }
                    // Revue Codex de la PR #174 (5e tour) : un PNJ de passage à une fête du calendrier seulement ne viendrait jamais.
                    else if (_calendarOnly.Contains(id)) { _r.Add(p, ValidationCode.InvalidValue, $"« {id} » est une fête du calendrier seulement (affichée, jamais tenue au jeu)."); ok = false; }
                    else if (list.Contains(id)) { _r.Add(p, ValidationCode.DuplicateId, $"fête « {id} » déjà donnée."); ok = false; }
                    else list.Add(id);
                }
                return ok ? list : null;
            }

            /// <summary>
            /// Sous-lot V2.10 (schéma 13) : chaque fête (déclarée au premier passage) a son nom, soit un jour de la semaine (<c>weekday</c>, de 0
            /// à 6), soit une saison et un jour de la saison (<c>season</c>, <c>day</c> de 0 à 27), des heures <c>from</c> &lt; <c>to</c>
            /// « HH:MM » (la fête ne passe pas minuit), et ses invités : des PNJ connus (pas de passage), une fois chacun, à une place
            /// praticable de la zone de l'histoire (ceux d'un intérieur sortent pour la fête), avec une activité qui a son texte.
            /// </summary>
            private List<Festival> CheckFestivals(List<Npc> npcs)
            {
                var festivals = new List<Festival>();
                if (_d.Festivals is null || _schema < Schema13) return festivals;
                for (int i = 0; i < _d.Festivals.Count; i++)
                {
                    string path = $"$.data.festivals[{i}]";
                    if (_d.Festivals[i] is not FestivalData f) { TextsValidator.Missing(_r, path, "fête"); continue; }
                    bool ok = f.Id != null && _festivals.Contains(f.Id) && _d.Festivals.Take(i).All(x => x?.Id != f.Id);
                    ok &= Text(f.Name, path + ".name");
                    // Fêtes aux vraies dates (version 14) : fête du calendrier seulement (son contenu reste à écrire) : une date, un nom, rien
                    // d'autre ; elle s'affiche au calendrier et ne met pas le monde en fête (option prudente).
                    if (f.CalendarOnly == true)
                    {
                        string cp = path + ".calendarOnly";
                        if (_schema < Schema14)
                        { _r.Add(cp, ValidationCode.InvalidValue, $"« calendarOnly » inconnu en version {_schema} du format : version {Schema14} demandée."); continue; }
                        if (f.Weekday != null || f.Season != null || f.Day != null || f.From != null || f.To != null || f.Rounds != null || f.Occasion != null || (f.Guests != null && f.Guests.Count > 0))
                        { _r.Add(cp, ValidationCode.InvalidValue, "une fête du calendrier seulement n'a que son nom et sa date (ni weekday, season, day, from, to, rounds, ni invités)."); continue; }
                        if (f.Date is null) { TextsValidator.Missing(_r, path + ".date", "date réelle d'une fête du calendrier"); continue; }
                        if (!(CheckDate(f.Date, path + ".date") is (int cm, int cd, int cn)) || !ok) continue;
                        var only = new Festival(f.Id!, f.Name!, null, null, null, 0, 0, Array.Empty<FestivalGuest>()).WithDate(cm, cd, cn).AsCalendarOnly();
                        if (festivals.FirstOrDefault(other => other.HasDate && Festival.DatesOverlap(other, only)) is Festival over)
                        { _r.Add(path + ".date", ValidationCode.InvalidValue, $"« {only.Id} » chevauche « {over.Id} » dans l'année : une seule fête datée à la fois."); continue; }
                        festivals.Add(only);
                        continue;
                    }
                    int? season = null;
                    if (f.Occasion != null)   // V3.25.2 (schéma 21) : ni jour de la semaine, ni jour de l'année, ni date : un jour calme, quand on la demande
                    {
                        if (!Since21("occasion", path + ".occasion")) continue;
                        if (f.Weekday != null || f.Season != null || f.Day != null || f.Date != null || f.Rounds != null)
                        { _r.Add(path + ".occasion", ValidationCode.InvalidValue, "une fête d'occasion n'a ni weekday, ni season, ni day, ni date, ni rounds : son jour se calcule."); ok = false; }
                    }
                    else if (f.Weekday != null)
                    {
                        if (f.Season != null || f.Day != null)
                        { _r.Add(path + ".weekday", ValidationCode.InvalidValue, "soit « weekday » (chaque semaine), soit « season » et « day » (chaque année), pas les deux."); ok = false; }
                        else if (f.Weekday < 0 || f.Weekday >= WorldCalendar.DaysPerWeek)
                        { _r.Add(path + ".weekday", ValidationCode.OutOfRange, $"jour de la semaine hors de [0, {WorldCalendar.DaysPerWeek - 1}]."); ok = false; }
                    }
                    else
                    {
                        if (f.Season is null) { TextsValidator.Missing(_r, path + ".season", "saison (ou « weekday »)"); ok = false; }
                        else if (WorldCalendar.SeasonIndex(f.Season) < 0)
                        { _r.Add(path + ".season", ValidationCode.UnknownReference, $"saison inconnue « {f.Season} » ; possibles : {string.Join(", ", WorldCalendar.Seasons)}."); ok = false; }
                        else season = WorldCalendar.SeasonIndex(f.Season);
                        if (f.Day is null) { TextsValidator.Missing(_r, path + ".day", "jour de la saison"); ok = false; }
                        else if (f.Day < 0 || f.Day >= WorldCalendar.DaysPerSeason)
                        { _r.Add(path + ".day", ValidationCode.OutOfRange, $"jour de la saison hors de [0, {WorldCalendar.DaysPerSeason - 1}]."); ok = false; }
                    }
                    // Fêtes aux vraies dates (version 14) : date réelle facultative d'une fête annuelle.
                    int? month = null, startDay = null, days = null;
                    if (f.Date != null)
                    {
                        string dp = path + ".date";
                        if (_schema < Schema14)
                        { _r.Add(dp, ValidationCode.InvalidValue, $"« date » inconnue en version {_schema} du format : version {Schema14} demandée."); ok = false; }
                        else if (f.Weekday != null) { _r.Add(dp, ValidationCode.InvalidValue, "une date réelle seulement pour une fête annuelle (pas « weekday »)."); ok = false; }
                        else if (CheckDate(f.Date, dp) is (int m, int d, int n)) { month = m; startDay = d; days = n; }
                        else ok = false;
                    }
                    int from = -1, to = -1;
                    if (f.From is null) { TextsValidator.Missing(_r, path + ".from", "heure de début « HH:MM »"); ok = false; }
                    else if (!(MinuteOf(f.From) is int a)) { _r.Add(path + ".from", ValidationCode.InvalidValue, $"heure « {f.From} » mal formée : « HH:MM »."); ok = false; }
                    else from = a;
                    if (f.To is null) { TextsValidator.Missing(_r, path + ".to", "heure de fin « HH:MM »"); ok = false; }
                    else if (!(MinuteOf(f.To) is int b)) { _r.Add(path + ".to", ValidationCode.InvalidValue, $"heure « {f.To} » mal formée : « HH:MM »."); ok = false; }
                    else if (from >= 0 && b <= from) { _r.Add(path + ".to", ValidationCode.InvalidValue, "fin après le début attendue (une fête ne passe pas minuit)."); ok = false; }
                    else to = b;
                    FestivalOccasion? occasion = f.Occasion is null ? null : CheckOccasion(f, path + ".occasion", from, to);
                    if (f.Occasion != null && occasion is null) ok = false;
                    var guests = new List<FestivalGuest>();
                    if (f.Guests is null) { TextsValidator.Missing(_r, path + ".guests", "invités, éventuellement aucun"); ok = false; }
                    else
                    {
                        // V3.25.2 : un invité peut avoir plusieurs places (selon des faits) ; toujours au plus MaxFestivalGuests invités.
                        int people = f.Guests.Select(g => g?.Npc).Distinct().Count();
                        if ((_schema >= CurrentSchemaVersion ? people : f.Guests.Count) > MaxFestivalGuests)
                        { _r.Add(path + ".guests", ValidationCode.LimitExceeded, $"au plus {MaxFestivalGuests} invités."); ok = false; }
                        for (int k = 0; k < f.Guests.Count; k++)
                        {
                            string gp = $"{path}.guests[{k}]";
                            if (f.Guests[k] is not FestivalGuestData g) { TextsValidator.Missing(_r, gp, "invité"); ok = false; continue; }
                            bool gOk = true;
                            Npc? who = g.Npc is null ? null : npcs.FirstOrDefault(x => x.Id == g.Npc);
                            if (g.Npc is null) { TextsValidator.Missing(_r, gp + ".npc", "PNJ invité"); gOk = false; }
                            else if (!_npcs.Contains(g.Npc)) { _r.Add(gp + ".npc", ValidationCode.UnknownReference, $"PNJ inconnu « {g.Npc} »."); gOk = false; }
                            // V3.25.2 : une place après une place sans condition ne servirait jamais.
                            else if (f.Guests.Take(k).Any(x => x?.Npc == g.Npc && (_schema < CurrentSchemaVersion || (x!.Facts is null && x.NotFacts is null))))
                            { _r.Add(gp + ".npc", ValidationCode.DuplicateId, $"« {g.Npc} » déjà invité."); gOk = false; }
                            else if (who != null && who.Festivals.Count > 0)
                            { _r.Add(gp + ".npc", ValidationCode.InvalidValue, $"« {g.Npc} » est un PNJ de passage : il est déjà à son étal."); gOk = false; }
                            gOk &= Activity(g.Activity, gp + ".activity");
                            gOk &= Spot(g.Position, gp + ".position", _zone);
                            FactGate? when = FactGate.Always;
                            if (g.Facts != null && !Since21("facts", gp + ".facts")) when = null;
                            else if (g.NotFacts != null && !Since21("notFacts", gp + ".notFacts")) when = null;
                            else when = Gate(g.Facts, g.NotFacts, gp);
                            if (gOk && when != null) guests.Add(new FestivalGuest(g.Npc!, Point(g.Position!), g.Activity!, when));
                            else ok = false;
                        }
                    }
                    if (!ok) continue;
                    if (f.Rounds != null && (f.Rounds < 1 || f.Rounds > MaxRounds))
                    { _r.Add(path + ".rounds", ValidationCode.OutOfRange, $"tours de la rotation des concours hors de [1, {MaxRounds}]."); continue; }
                    var festival = new Festival(f.Id!, f.Name!, f.Weekday, season, f.Weekday is null ? f.Day : null, from, to, guests).WithRounds(f.Rounds ?? 1)
                        .WithOccasion(occasion)
                        .WithDate(month, startDay, days);
                    // Fêtes aux vraies dates : deux fêtes datées ne se chevauchent jamais (une fête par mois au plus, sur une année quelconque).
                    if (festival.HasDate && festivals.FirstOrDefault(other => other.HasDate && Festival.DatesOverlap(other, festival)) is Festival dated)
                    {
                        _r.Add(path + ".date", ValidationCode.InvalidValue, $"« {festival.Id} » chevauche « {dated.Id} » dans l'année : une seule fête datée à la fois.");
                        continue;
                    }
                    // Relecture de la PR #120 : deux fêtes ne se chevauchent jamais (même jour possible et heures croisées) : une seule fête à la fois.
                    if (festivals.FirstOrDefault(other => !other.CalendarOnly && SameDay(other, festival) && other.From < festival.To && festival.From < other.To) is Festival clash)   // revue Codex de la PR #174 : une fête du calendrier seulement n'a pas de jour du jeu
                    {
                        _r.Add(path + ".from", ValidationCode.InvalidValue,
                            $"« {festival.Id} » chevauche « {clash.Id} » (même jour possible, de {clash.From / 60:00}:{clash.From % 60:00} à {clash.To / 60:00}:{clash.To % 60:00}) : une seule fête à la fois.");
                        continue;
                    }
                    festivals.Add(festival);
                }
                return festivals;
            }

            /// <summary>Fêtes aux vraies dates : mois, jour (qui existe chaque année) et durée (de 7 à 14 jours) ; null si refusée.</summary>
            private (int, int, int)? CheckDate(FestivalDateData date, string dp)
            {
                bool ok = true;
                int month = 0, day = 0, days = 0;
                if (date.Month is null) { TextsValidator.Missing(_r, dp + ".month", "mois (1 à 12)"); ok = false; }
                else if (date.Month < 1 || date.Month > 12) { _r.Add(dp + ".month", ValidationCode.OutOfRange, "mois hors de [1, 12]."); ok = false; }
                else month = date.Month.Value;
                int last = month > 0 ? EdS.Domain.Time.CivilDate.DaysInMonth(2027, month) : 31;   // un jour qui existe chaque année (pas de 29 février)
                if (date.Day is null) { TextsValidator.Missing(_r, dp + ".day", "jour du mois"); ok = false; }
                else if (date.Day < 1 || date.Day > last) { _r.Add(dp + ".day", ValidationCode.OutOfRange, $"jour hors de [1, {last}] (il existe chaque année)."); ok = false; }
                else day = date.Day.Value;
                if (date.Days is null) { TextsValidator.Missing(_r, dp + ".days", "durée en jours réels"); ok = false; }
                else if (date.Days < MinFestivalDays || date.Days > MaxFestivalDays)
                { _r.Add(dp + ".days", ValidationCode.OutOfRange, $"durée hors de [{MinFestivalDays}, {MaxFestivalDays}] jours (une à deux semaines)."); ok = false; }
                else days = date.Days.Value;
                return ok ? (month, day, days) : ((int, int, int)?)null;
            }

            /// <summary>
            /// Sous-lot V2.10 : deux fêtes peuvent tomber le même jour. Une année compte 16 semaines exactement (112 jours) et une saison 4 :
            /// le jour de la semaine d'une fête annuelle est toujours <c>day % 7</c>.
            /// </summary>
            private static bool SameDay(Festival a, Festival b)
            {
                if (a.Occasion != null || b.Occasion != null) return false;   // V3.25.2 : une fête d'occasion passe avant les autres, son jour venu
                int WeekdayOf(Festival f) => f.Weekday ?? f.Day!.Value % WorldCalendar.DaysPerWeek;
                if (a.Weekday != null || b.Weekday != null) return WeekdayOf(a) == WeekdayOf(b);
                return a.Season == b.Season && a.Day == b.Day;
            }

            private bool Since12(string what, string p)
            {
                if (_schema >= Schema12) return true;
                _r.Add(p, ValidationCode.InvalidValue, $"« {what} » inconnu en version {_schema} du format : version {Schema12} demandée.");
                return false;
            }

            /// <summary>Sous-lot V2.7 : <c>id</c> est une faction.</summary>
            private bool FactionRef(TermData t, string p) => Ref(t, p, Reputations.Factions, "faction");

            /// <summary>Sous-lot V2.7 : <c>step</c> est un palier de réputation.</summary>
            private bool TierRef(TermData t, string p)
            {
                if (t.Step is null) { TextsValidator.Missing(_r, p + ".step", "palier de réputation"); return false; }
                if (Reputations.TierIndex(t.Step) >= 0) return true;
                _r.Add(p + ".step", ValidationCode.UnknownReference, $"palier inconnu « {t.Step} » ; possibles : {string.Join(", ", Reputations.Tiers)}.");
                return false;
            }

            /// <summary>
            /// Sous-lot V2.7 (schéma 12) : section <c>reputation</c> : factions connues, changements non nuls et bornés, une faction ne se lie
            /// pas à elle-même, gestes connus, populations ou familles de la zone, événements de la zone (réussite ou échec, au moins un),
            /// prix de chaque palier (tous, de <see cref="Reputations.MinPricePercent"/> à <see cref="Reputations.MaxPricePercent"/> %).
            /// </summary>
            private ReputationRules? CheckReputation(ReputationData r)
            {
                const string path = "$.data.reputation";
                if (!Since12("reputation", path)) return null;
                int errors = _r.TotalCount;
                List<ReputationChange>? Changes(List<KeyValuePair<string, int?>>? map, string p, int max, string? self = null)
                {
                    if (map is null) { TextsValidator.Missing(_r, p, "objet « faction : valeur »"); return null; }
                    if (map.Count == 0) { _r.Add(p, ValidationCode.OutOfRange, "au moins une faction."); return null; }
                    var list = new List<ReputationChange>();
                    foreach (KeyValuePair<string, int?> x in map)
                    {
                        string fp = p + "." + x.Key;
                        if (!Reputations.IsFaction(x.Key)) { _r.Add(fp, ValidationCode.UnknownReference, $"faction inconnue « {x.Key} » ; possibles : {string.Join(", ", Reputations.Factions)}."); continue; }
                        if (x.Key == self) { _r.Add(fp, ValidationCode.InvalidValue, "une faction ne se lie pas à elle-même."); continue; }
                        if (x.Value is not int v) { TextsValidator.Missing(_r, fp, "entier"); continue; }
                        if (v == 0 || v < -max || v > max) { _r.Add(fp, ValidationCode.OutOfRange, $"valeur hors de [−{max}, {max}] ou nulle."); continue; }
                        list.Add(new ReputationChange(x.Key, v));
                    }
                    // Ordre des factions (stable, quel que soit l'ordre du fichier).
                    return list.OrderBy(c => Reputations.Factions.ToList().IndexOf(c.Faction)).ToList();
                }
                Dictionary<string, IReadOnlyList<ReputationChange>> Map(List<KeyValuePair<string, List<KeyValuePair<string, int?>>?>>? map, string p, int max,
                    Func<string, bool> known, string what, bool link = false)
                {
                    var result = new Dictionary<string, IReadOnlyList<ReputationChange>>(StringComparer.Ordinal);
                    if (map is null) return result;
                    foreach (var x in map)
                    {
                        string kp = p + "." + x.Key;
                        if (!known(x.Key)) { _r.Add(kp, ValidationCode.UnknownReference, $"{what} inconnu(e) « {x.Key} »."); continue; }
                        if (Changes(x.Value, kp, max, link ? x.Key : null) is List<ReputationChange> c) result[x.Key] = c;
                    }
                    return result;
                }
                var links = Map(r.Links, path + ".links", Reputations.MaxLinkPercent, Reputations.IsFaction, "faction", link: true);
                var acts = Map(r.Acts, path + ".acts", Reputations.MaxAct, a => Reputations.Acts.Contains(a), "geste");
                var defeated = Map(r.Defeated, path + ".defeated", Reputations.MaxAct,
                    k => _zone.Populations.Any(x => x.Creature == k || x.Family == k), "population ou famille de créatures");
                var events = new Dictionary<string, (IReadOnlyList<ReputationChange>, IReadOnlyList<ReputationChange>)>(StringComparer.Ordinal);
                var missed = new Dictionary<string, IReadOnlyList<ReputationChange>>(StringComparer.Ordinal);
                if (r.Events != null)
                    foreach (var e in r.Events)
                    {
                        string ep = path + ".events." + e.Key;
                        if (!_zone.Events.Any(x => x.Id == e.Key)) { _r.Add(ep, ValidationCode.UnknownReference, $"événement du monde inconnu « {e.Key} »."); continue; }
                        if (e.Value is null) continue;
                        if (e.Value.Won is null && e.Value.Lost is null && e.Value.Missed is null) { TextsValidator.Missing(_r, ep, "won, lost ou missed"); continue; }
                        List<ReputationChange>? won = e.Value.Won is null ? new List<ReputationChange>() : Changes(e.Value.Won, ep + ".won", Reputations.MaxAct);
                        List<ReputationChange>? lost = e.Value.Lost is null ? new List<ReputationChange>() : Changes(e.Value.Lost, ep + ".lost", Reputations.MaxAct);
                        if (won != null && lost != null) events[e.Key] = (won, lost);
                        if (e.Value.Missed != null && Changes(e.Value.Missed, ep + ".missed", Reputations.MaxAct) is List<ReputationChange> m) missed[e.Key] = m;
                    }
                int[]? Percents(List<KeyValuePair<string, int?>>? map, string field)
                {
                    if (map is null) return null;
                    var result = new int[Reputations.Tiers.Count];
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, int?> x in map)
                    {
                        string pp = path + "." + field + "." + x.Key;
                        int tier = Reputations.TierIndex(x.Key);
                        if (tier < 0) { _r.Add(pp, ValidationCode.UnknownReference, $"palier inconnu « {x.Key} » ; possibles : {string.Join(", ", Reputations.Tiers)}."); continue; }
                        if (x.Value is not int v) { TextsValidator.Missing(_r, pp, "entier"); continue; }
                        if (v < Reputations.MinPricePercent || v > Reputations.MaxPricePercent)
                        { _r.Add(pp, ValidationCode.OutOfRange, $"prix hors de [{Reputations.MinPricePercent}, {Reputations.MaxPricePercent}] %."); continue; }
                        result[tier] = v;
                        seen.Add(x.Key);
                    }
                    foreach (string tier in Reputations.Tiers)
                        if (!seen.Contains(tier) && !_r.HasErrorAtOrAbove(path + "." + field + "." + tier)) TextsValidator.Missing(_r, path + "." + field + "." + tier, "prix de ce palier, en pour cent");
                    return result;
                }
                int[]? prices = Percents(r.Prices, "prices");
                int[]? sellPrices = Percents(r.SellPrices, "sellPrices");   // réponse de Damien du 7 novembre 2026 : la vente suit aussi
                // Réponses de Damien du 7 novembre 2026 : factions qui ne parlent plus à qui elles haïssent, couvre-feu, points sûrs secrets.
                var shun = new List<string>();
                if (r.Shun != null)
                    for (int i = 0; i < r.Shun.Count; i++)
                    {
                        string sp = $"{path}.shun[{i}]";
                        if (!Reputations.IsFaction(r.Shun[i])) _r.Add(sp, ValidationCode.UnknownReference, $"faction inconnue « {r.Shun[i]} ».");
                        else if (shun.Contains(r.Shun[i]!)) _r.Add(sp, ValidationCode.DuplicateId, $"faction « {r.Shun[i]} » déjà nommée.");
                        else shun.Add(r.Shun[i]!);
                    }
                ReputationCurfew? curfew = null;
                if (r.Curfew is ReputationCurfewData c)
                {
                    string cp = path + ".curfew";
                    bool cok = true;
                    if (!Reputations.IsFaction(c.Faction)) { _r.Add(cp + ".faction", ValidationCode.UnknownReference, $"faction inconnue « {c.Faction} »."); cok = false; }
                    if (c.Place is null || !_zone.Places.Any(x => x.Id == c.Place)) { _r.Add(cp + ".place", ValidationCode.UnknownReference, $"lieu inconnu « {c.Place} »."); cok = false; }
                    if (c.SafePoint is null || !_zone.SafePoints.Any(x => x.Id == c.SafePoint)) { _r.Add(cp + ".safePoint", ValidationCode.UnknownReference, $"point sûr inconnu « {c.SafePoint} »."); cok = false; }
                    if (c.Phases is null || c.Phases.Count == 0) { TextsValidator.Missing(_r, cp + ".phases", "moments du couvre-feu"); cok = false; }
                    else
                        for (int i = 0; i < c.Phases.Count; i++)
                            if (c.Phases[i] is null || !Phases.Contains(c.Phases[i]!))
                            { _r.Add($"{cp}.phases[{i}]", ValidationCode.UnknownReference, $"moment inconnu « {c.Phases[i]} » ; possibles : {string.Join(", ", Phases)}."); cok = false; }
                    if (cok) curfew = new ReputationCurfew(c.Faction!, c.Place!, c.Phases!.Select(x => x!).Distinct(StringComparer.Ordinal), c.SafePoint!);
                }
                var hidden = new List<(string, string)>();
                if (r.Hidden != null)
                    for (int i = 0; i < r.Hidden.Count; i++)
                    {
                        string hp = $"{path}.hidden[{i}]";
                        if (r.Hidden[i] is not ReputationHiddenData h) { TextsValidator.Missing(_r, hp, "point sûr et fait"); continue; }
                        bool hok = true;
                        if (h.SafePoint is null || !_zone.SafePoints.Any(x => x.Id == h.SafePoint)) { _r.Add(hp + ".safePoint", ValidationCode.UnknownReference, $"point sûr inconnu « {h.SafePoint} »."); hok = false; }
                        else if (h.SafePoint == _zone.Entry.Id || hidden.Any(x => x.Item1 == h.SafePoint) || h.SafePoint == curfew?.SafePoint)
                        { _r.Add(hp + ".safePoint", ValidationCode.InvalidValue, $"point sûr « {h.SafePoint} » : ni l'entrée, ni le couvre-feu, ni deux fois."); hok = false; }
                        if (!IsFactId(h.Fact)) { _r.Add(hp + ".fact", ValidationCode.InvalidValue, $"fait « {h.Fact} » mal formé : « fact.… »."); hok = false; }
                        else _factsNeeded.Add((h.Fact!, hp + ".fact"));
                        if (hok) hidden.Add((h.SafePoint!, h.Fact!));
                    }
                // Les noms des factions et des paliers sont des textes du jeu (l'interface les affiche).
                for (int i = 0; i < Reputations.Factions.Count; i++) Text(Reputations.FactionText(Reputations.Factions[i]), path);
                for (int i = 0; i < Reputations.Tiers.Count; i++) Text(Reputations.TierText(Reputations.Tiers[i]), path);
                if (_r.TotalCount != errors) return null;
                return new ReputationRules(links, acts, defeated, events, prices, sellPrices, missed, shun, curfew, hidden);
            }

            /// <summary>Sous-lot V2.6.1 : <c>id</c> est une faille à cicatrice de la zone de l'histoire.</summary>
            private bool ScarredRift(TermData t, string p) => Ref(t, p, _zone.Events.Where(e => e.Scar != null).Select(e => e.Id), "faille à cicatrice");

            private bool WeatherKnown(string p)
            {
                if (_schema >= Schema8) return true;
                _r.Add(p + ".if", ValidationCode.InvalidValue, $"condition « weather » inconnue en version {_schema} du format : version {Schema8} demandée.");
                return false;
            }

            /// <summary>
            /// Sous-lot V2.3 (schéma 9) : condition <c>activity</c> : <c>id</c> un PNJ qui a un emploi du temps, <c>step</c> une activité de son
            /// emploi du temps (créneau ou abri).
            /// </summary>
            private bool ActivityRef(TermData t, string p)
            {
                if (_schema < Schema9)
                {
                    _r.Add(p + ".if", ValidationCode.InvalidValue, $"condition « activity » inconnue en version {_schema} du format : version {Schema9} demandée.");
                    return false;
                }
                if (!Ref(t, p, _npcs, "PNJ")) return false;
                if (!_activities.TryGetValue(t.Id!, out HashSet<string> known))
                {
                    _r.Add(p + ".id", ValidationCode.InvalidValue, $"« {t.Id} » n'a pas d'emploi du temps.");
                    return false;
                }
                if (t.Step is null) { TextsValidator.Missing(_r, p + ".step", "activité de l'emploi du temps"); return false; }
                if (known.Contains(t.Step)) return true;
                _r.Add(p + ".step", ValidationCode.UnknownReference, $"activité inconnue « {t.Step} » de « {t.Id} » ; possibles : {string.Join(", ", known)}.");
                return false;
            }

            private bool NoStep(TermData t, string p)
            {
                if (!t.Present.Contains("step") && t.Step is null) return true;   // revue Codex de la PR #46 : renseigné hors du lecteur JSON aussi
                _r.Add(p + ".step", ValidationCode.InvalidValue, "seules les conditions questAt, activity, standing et standingAtLeast ont une étape.");
                return false;
            }

            private bool Text(string? key, string path)
            {
                if (key is null) { TextsValidator.Missing(_r, path, "clé de texte « text.… »"); return false; }
                if (_texts.Has(key)) return true;
                _r.Add(path, ValidationCode.UnknownReference, $"texte « {key} » absent des textes ({_texts.Language}).");
                return false;
            }

            private bool Inside(GroundVector p) => Inside(p, _zone);

            private static bool Inside(GroundVector p, ZoneDefinition zone)
            {
                CombatSpace s = zone.Setup.Space!;
                return p.X >= s.Min.X && p.X <= s.Max.X && p.Z >= s.Min.Z && p.Z <= s.Max.Z;
            }

            private static GroundVector Point(PointData p) => new GroundVector(p.X!.Value, p.Z!.Value);
        }
    }
}
