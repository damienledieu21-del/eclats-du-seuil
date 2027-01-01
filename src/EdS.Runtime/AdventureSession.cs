using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EdS.Data;
using EdS.Data.Characters;
using EdS.Data.Classes;
using EdS.Data.Crafting;
using EdS.Data.Fishing;
using EdS.Data.Guild;
using EdS.Data.Caravans;
using EdS.Data.Corruption;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Allies;
using EdS.Data.Arena;
using EdS.Data.Rares;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Merchants;
using EdS.Data.Saves;
using EdS.Data.Feasts;
using EdS.Data.Chronicle;
using EdS.Data.Rumors;
using EdS.Data.Stalls;
using EdS.Data.Collections;
using EdS.Data.Homes;
using EdS.Data.Rebuilds;
using EdS.Data.Validation;
using EdS.Data.Seasons;
using EdS.Data.Story;
using EdS.Data.WorldBosses;
using EdS.Data.Zones;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Simulation.Engine;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>Essai réaliste 7 : lieu et combat autour du personnage, pour la musique et les ambiances (voir <see cref="AdventureSession.Mood"/>).</summary>
    public readonly struct AdventureMood
    {
        public AdventureMood(bool inVillage, bool fighting, bool bossEngaged, double riverDistance, bool indoors = false, double night = 0, double rain = 0,
            AmbiencePlace places = AmbiencePlace.None, double minute = 720, double forgeDistance = double.PositiveInfinity)
        {
            Places = places;
            Minute = double.IsNaN(minute) ? 720 : minute;
            ForgeDistance = double.IsNaN(forgeDistance) ? double.PositiveInfinity : forgeDistance;
            Night = double.IsNaN(night) ? 0 : Math.Max(0, Math.Min(1, night));
            Rain = double.IsNaN(rain) ? 0 : Math.Max(0, Math.Min(1, rain));
            InVillage = inVillage;
            Fighting = fighting;
            BossEngaged = bossEngaged;
            RiverDistance = riverDistance;
            Indoors = indoors;
        }

        public bool InVillage { get; }

        /// <summary>Intérieurs : le personnage est dans un intérieur (ni vent, ni oiseaux, ni rivière).</summary>
        public bool Indoors { get; }
        public bool Fighting { get; }
        public bool BossEngaged { get; }

        /// <summary>Distance au lit de la rivière (mètres) ; NaN sans rivière.</summary>
        public double RiverDistance { get; }

        /// <summary>Sous-lot V2.1 : part de nuit (0 le jour, 1 la nuit ; <see cref="DayCycle.NightShare"/>) : les oiseaux se taisent, la nuit chante.</summary>
        public double Night { get; }

        /// <summary>Sous-lot V2.2 : pluie (0 à 1 ; <see cref="WeatherState.Rain"/>) : la nappe de pluie la suit, les oiseaux se taisent.</summary>
        public double Rain { get; }

        /// <summary>
        /// Relecture de la PR #101 : la même ambiance avec la pluie <paramref name="rain"/> (celle qui est montrée : le temps forcé par le menu
        /// d'essai compris), pour que la nappe de pluie suive ce qu'on voit.
        /// </summary>
        public AdventureMood WithRain(double rain) => new AdventureMood(InVillage, Fighting, BossEngaged, RiverDistance, Indoors, Night, rain, Places, Minute, ForgeDistance);

        /// <summary>Sous-lot V2.9 (2e vague) : lieux qui ont leur ambiance autour du personnage (bourg, camp, champs, forêt, auberge, Seuil).</summary>
        public AmbiencePlace Places { get; }

        /// <summary>Sous-lot V2.9 (2e vague) : minute du jour du monde (marché le matin, taverne le soir, forge le jour).</summary>
        public double Minute { get; }

        /// <summary>Sous-lot V2.9 (2e vague) : distance (m) au lieu « forge » (0 dedans) ; +∞ sans forge dans la zone (jamais NaN).</summary>
        public double ForgeDistance { get; }
    }

    /// <summary>Un PNJ, un nœud de récolte ou un point sûr à montrer dans la zone (nom déjà traduit).</summary>
    public sealed class WorldMarker
    {
        public string Id { get; }
        public string Name { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>Nœud de récolte : métier ; null pour un PNJ ou un point sûr.</summary>
        public string? Profession { get; }

        /// <summary>Nœud de récolte prêt (repoussé) ; toujours vrai pour un PNJ ou un point sûr.</summary>
        public bool Ready { get; }

        /// <summary>
        /// Sous-lot V2.3.1 (PNJ qui changent de lieu, <see cref="AdventureSession.NpcStage"/>) : le PNJ est dans la zone ; faux s'il est
        /// ailleurs (sa place est alors la porte par où il est sorti, ou par où il reviendra). Toujours vrai pour le reste.
        /// </summary>
        public bool Present { get; }

        /// <summary>
        /// Correctifs du 21 décembre 2026 : PNJ rentré chez lui pour la Nuit Rouge (<see cref="WorldSession.NpcBehindDoor"/>) : l'affichage le
        /// fait marcher jusqu'à sa porte, puis cache son corps et garde son nom sur la porte (on lui parle à travers).
        /// </summary>
        public bool BehindDoor { get; }

        internal WorldMarker(string id, string name, GroundVector position, string? profession = null, bool ready = true, bool present = true, bool behindDoor = false)
        {
            Id = id;
            Name = name;
            X = position.X.Raw / 10000.0;
            Z = position.Z.Raw / 10000.0;
            Profession = profession;
            Ready = ready;
            Present = present;
            BehindDoor = behindDoor;
        }
    }

    /// <summary>
    /// Une quête du journal : nom, étape en cours (texte), avancement (« 2/3 ») ou accomplie. Sous-lot V1.6 : identifiant, onglet (principale
    /// ou secondaire), suivie ou non, et récompenses au choix en attente (noms traduits, dans l'ordre de <see cref="AdventureSession.ChooseReward"/>).
    /// </summary>
    public sealed class JournalEntry
    {
        public string Name { get; }
        public string? Step { get; }
        public string? Progress { get; }
        public bool Done { get; }

        /// <summary>Sous-lot V1.6 : identifiant de la quête (pour <see cref="AdventureSession.Track"/> et <see cref="AdventureSession.ChooseReward"/>).</summary>
        public string Id { get; }

        /// <summary>Sous-lot V1.6 : onglet du journal.</summary>
        public QuestCategory Category { get; }

        /// <summary>Sous-lot V1.6 : la quête est suivie (son objectif sur la carte).</summary>
        public bool Tracked { get; }

        /// <summary>Sous-lot V1.6 : récompenses à choisir (« 3 × Potion de soin ») ; vide sans choix en attente.</summary>
        public IReadOnlyList<string> RewardChoices { get; }

        public bool ChoosingReward => RewardChoices.Count > 0;

        /// <summary>V3.14.5 (essai complet du 10 décembre 2026, défaut 11) : finie parce que passée (« Je sais me battre »), pas accomplie.</summary>
        public bool Skipped { get; }

        internal JournalEntry(string name, string? step, string? progress, bool done, string id = "", QuestCategory category = QuestCategory.Main,
            bool tracked = false, IReadOnlyList<string>? rewardChoices = null, bool skipped = false)
        {
            Skipped = done && skipped;
            Name = name;
            Step = step;
            Progress = progress;
            Done = done;
            Id = id;
            Category = category;
            Tracked = tracked;
            RewardChoices = rewardChoices ?? Array.Empty<string>();
        }
    }

    /// <summary>Une recette telle que l'atelier la montre : nom, métier, niveau, entrées (avec ce que l'on a), produit, faisable ici.</summary>
    public sealed class RecipeEntry
    {
        public string Id { get; }
        public string Name { get; }
        public string Profession { get; }
        public int RequiredLevel { get; }
        public string Inputs { get; }
        public string Output { get; }

        /// <summary>Refus qu'aurait la fabrication maintenant (<see cref="CraftRefusal.None"/> : faisable).</summary>
        public CraftRefusal Refusal { get; }

        /// <summary>Sous-lot V1.4 : recette à qualité : elle se fait par le petit jeu de forge (<see cref="AdventureSession.Forge"/>).</summary>
        public bool Quality { get; }

        /// <summary>Sous-lot V1.4 : niveaux de métier qui manquent (0 : le niveau suffit) ; au-dessus de son niveau, la recette peut rater.</summary>
        public int LevelGap { get; }

        /// <summary>Sous-lot V1.4 : chance de rater sans adresse, et avec des frappes parfaites (pour cent ; 0 quand le niveau suffit).</summary>
        public (int Worst, int Best) Fail { get; }

        /// <summary>
        /// V3.14.5 (essai complet du 10 décembre 2026, défaut 13 : « tous les meubles ont l'icône du coffre ») : l'objet fabriqué et son icône
        /// peinte, pour que l'atelier montre le produit plutôt que l'icône du métier.
        /// </summary>
        public string OutputItem { get; }

        /// <summary>V3.14.5 : icône peinte de l'objet fabriqué (nom de fichier sans extension) ; vide si inconnue.</summary>
        public string OutputIcon { get; }

        internal RecipeEntry(string id, string name, string profession, int level, string inputs, string output, CraftRefusal refusal, bool quality = false,
            int levelGap = 0, (int, int) fail = default, string outputItem = "", string outputIcon = "")
        {
            OutputItem = outputItem;
            OutputIcon = outputIcon;
            Quality = quality;
            LevelGap = levelGap;
            Fail = fail;
            Id = id;
            Name = name;
            Profession = profession;
            RequiredLevel = level;
            Inputs = inputs;
            Output = output;
            Refusal = refusal;
        }
    }

    /// <summary>
    /// Sous-lot 12.8 : l'aventure en solo dans une zone du monde, pour un client temps réel (Unity). Elle charge les données du monde
    /// (zone, objets, progression, histoire, métiers, textes), reprend la sauvegarde (ou crée le personnage), ouvre une session de zone
    /// (<see cref="WorldSession"/>) et la fait jouer par le pont temps réel (<see cref="RealtimeCombat"/>, sur le moteur de la session). Elle
    /// traduit ce que la session rapporte (expérience, butin, quêtes, chef, défaite…) en messages par clés de texte (cadrage Q37), offre les
    /// actions hors combat (parler, récolter, fabriquer, s'équiper, boire) et sauvegarde : au plus toutes les <see cref="AutosaveSeconds"/>
    /// quand quelque chose a changé, à la halte et à la demande. Une halte (près d'un point sûr, sans ennemi proche) ou une reprise après
    /// une défaite ouvre une nouvelle session à ce point sûr : PV pleins, niveau, équipement et passages ouverts pris en compte. Le cœur reste
    /// seul juge : cette classe ne calcule aucune règle.
    /// </summary>
    public sealed partial class AdventureSession
    {
        public const string PlayerId = "bastion";
        public const string PlayerClass = "class.bastion";
        /// <summary>Zone de départ, celle de l'histoire et des métiers (ses PNJ, ses lieux, ses nœuds et ses ateliers).</summary>
        public const string ZoneId = "zone.vallons";

        /// <summary>Sous-lot V1.9.6 : potions de soin d'un nouveau personnage (l'étape « boire » de l'ouverture).</summary>
        public const string OpeningPotion = "item.potion_de_soin";
        public const int OpeningPotions = 2;

        /// <summary>Intérieurs : distance d'une porte pour la passer (provisoire).</summary>
        public static readonly Fixed DoorRange = Fixed.FromInt(2);

        /// <summary>Portée de choix de la cible (provisoire) : les ennemis en vue à 20 m au plus, du plus proche au plus loin.</summary>
        public static readonly Fixed TargetRange = Fixed.FromInt(20);

        /// <summary>Distance d'un point sûr pour y faire halte (provisoire).</summary>
        public static readonly Fixed RestRange = WorldSession.RestRange;

        /// <summary>Pas de halte avec un ennemi vivant à moins de cette distance (provisoire).</summary>
        public static readonly Fixed RestSafety = Fixed.FromInt(12);

        /// <summary>Écart minimal entre deux sauvegardes automatiques, en secondes de temps réel.</summary>
        public const double AutosaveSeconds = 5;

        /// <summary>Messages gardés au plus en attente d'affichage.</summary>
        public const int MaxMessages = 32;

        private readonly GameData _data;
        private readonly CharacterProgression _progression;
        private readonly ItemCatalog _items;
        /// <summary>Intérieurs : zone où se trouve le personnage (la zone de départ, ou un intérieur).</summary>
        private ZoneDefinition _zone;

        /// <summary>Intérieurs : zones reliées par des portes, la zone de départ (<see cref="ZoneId"/>) en premier.</summary>
        private readonly IReadOnlyList<ZoneDefinition> _zones;
        private readonly StoryBook _story;
        private readonly CraftingBook _crafting;
        private readonly SeasonBook? _seasons;   // saisons : contenu saisonnier (null : aucun)
        private readonly FeastBook? _feasts;   // les 12 fêtes d'Orsédia (null : aucune)
        private readonly RebuildBook? _rebuilds;   // lieux reconstruits (null : aucun)
        private readonly CaravanBook? _caravans;   // sous-lot V2.41.1 : caravanes (null : aucune)
        private readonly CorruptionBook? _corruption;   // sous-lot V2.42.1 : corruption (null : aucune)
        private readonly HomeBook? _home;   // maison du joueur (null : aucune)
        private IReadOnlyList<WorldBossEvent?>? _bossCarry;   // occurrences en cours gardées pendant un passage hors de la zone de départ
        private readonly WorldBossBook? _worldBosses;   // Grand Solitaire, 2e partie : boss du monde de la zone de départ (null : aucun)
        private readonly FishingBook? _fishingBook;   // pêche et carnet (null : aucune)
        private long? _civilUtc;   // saisons : dernier instant UTC fourni par l'hôte (ou le serveur)
        private readonly List<string> _messages = new List<string>();
        private readonly Dictionary<string, int> _drunk = new Dictionary<string, int>(StringComparer.Ordinal);
        private bool _dirty;
        private bool _strandedAnnounced;
        private double _sinceSave;

        public TextCatalog Texts { get; }
        public string SavePath { get; }
        public WorldSession World { get; private set; } = null!;
        public RealtimeCombat Combat { get; private set; } = null!;

        /// <summary>Nombre de sessions ouvertes par cette aventure (une de plus à chaque halte ou reprise).</summary>
        public int Opened { get; private set; }

        /// <summary>La sauvegarde trouvée était illisible (ainsi que sa copie) : nouvelle partie, motif dans <see cref="SaveProblem"/>.</summary>
        public string? SaveProblem { get; }

        /// <summary>La sauvegarde vient d'une version plus récente du jeu (<see cref="SaveReadResult.FromNewer"/>).</summary>
        public bool SaveFromNewer { get; }

        /// <summary>
        /// V3.23.11 (sauvegarde v40) : regard du personnage quand la partie chargée a repris à la place exacte de la sauvegarde (là où l'on
        /// avait quitté, ou une sauvegarde d'essai) ; null : reprise au point sûr. L'interface y tourne la caméra derrière lui, une fois, au chargement.
        /// </summary>
        public GroundVector? ResumedAtPlace { get; }

        /// <summary>Sous-lot V2.16 : vrai pour une vraie nouvelle partie (aucune sauvegarde lue) : le jeu propose alors le créateur de personnage.</summary>
        public bool IsNewGame { get; }

        private AdventureSession(GameData data, CharacterProgression progression, ItemCatalog items, IReadOnlyList<ZoneDefinition> zones, TextCatalog texts,
            StoryBook story, CraftingBook crafting, MerchantBook merchants, GuildBook guild, string savePath, int arrivalRings, SeasonBook? seasons = null,
            WorldBossBook? worldBosses = null, FishingBook? fishing = null, FeastBook? feasts = null, RebuildBook? rebuilds = null,
            HomeBook? home = null, CaravanBook? caravans = null, CorruptionBook? corruption = null, CollectionsBook? collections = null,
            ExplorationBook? exploration = null, DungeonBook? dungeons = null, RaresBook? rares = null, ArenaBook? arena = null, long? civilAtLoad = null)
        {
            if (civilAtLoad is long civilNow) SeasonCalendar.AtUtc(civilNow);   // V3.23.11 : instant hors bornes refusé avant toute mise en jeu
            _civilUtc = civilAtLoad;   // V3.23.11 : date réelle connue dès le chargement (LoadAt)
            _dungeonBook = dungeons;   // V3.21 : donjons au max (pièges, portes fermées, réveil renforcé)
            _rares = rares;   // V3.22 : créatures rares nommées
            _arena = arena;   // V3.22 : arène du camp (sauvegarde v38)
            _collectionsBook = collections;   // V3.17 : collections (sauvegarde v34)
            _corruption = corruption;
            _exploration = exploration;   // V3.19 : exploration récompensée
            _feasts = feasts;
            _rebuilds = rebuilds;
            _caravans = caravans;
            _home = home;
            _worldBosses = worldBosses;
            _fishingBook = fishing;
            if (arrivalRings < 0 || arrivalRings > WorldSession.ArrivalRings)
                throw new ArgumentOutOfRangeException(nameof(arrivalRings), arrivalRings, $"Anneaux de la règle d'arrivée hors de [0, {WorldSession.ArrivalRings}].");
            _arrivalRings = arrivalRings;
            _market = new Market(merchants);   // sous-lot V1.1 : une seule instance, d'une session à l'autre (lots rachetables)
            _guild = guild;   // sous-lot V1.7
            _data = data;
            _progression = progression;
            _items = items;
            _zones = zones;
            ZoneDefinition start = zones[0];
            Texts = texts;
            _story = story;
            _crafting = crafting;
            _seasons = seasons;
            SavePath = savePath;
            SaveReadResult read = SaveStore.Read(savePath);
            SaveProblem = read.Problem;
            SaveFromNewer = read.FromNewer;
            IsNewGame = read.Save is null;   // sous-lot V2.16 : le créateur de personnage s'ouvre à la création du héros
            // Sous-lot V1.2 : un nouveau personnage porte son équipement de départ (l'Éclat du Seuil ; pour le Bastion, l'épée et l'écu).
            // Sous-lot V1.9.6 : il commence l'ouverture (le réveil, tutoriel), avec deux potions de soin pour son étape « boire » (emportées dès
            // la première session) ; une partie déjà commencée n'y est jamais renvoyée. Relecture indépendante de la PR #94 : seulement pour
            // une vraie nouvelle partie (aucune sauvegarde) ; une sauvegarde valide sans personnage (monde déjà joué) reçoit un personnage
            // neuf sans l'ouverture ni les potions.
            SavedCharacter Fresh(bool opening)
            {
                SavedCharacter c = PlayerCharacters.Create(PlayerId, PlayerClass, progression);
                if (opening && story.HasQuest(StoryConversions.Opening))
                    c = c.WithStory(StoryConversions.NewGame(story))
                        .WithItems(new[] { new ItemStack(OpeningPotion, OpeningPotions) }, new Dictionary<string, string>(StringComparer.Ordinal));
                return Inventory.Outfit(c, items);
            }
            WorldSave save = read.Save ?? new WorldSave(start.Id, 0, 0, Array.Empty<string>(), Fresh(true));
            if (save.Character is null) save = new WorldSave(save.Zone, save.WorldTick, save.Sessions, save.Consumed, Fresh(false), sectors: save.Sectors, resume: save.Resume);
            // Intérieurs : la partie reprend dans la zone de la sauvegarde ; une zone que les données ne relient plus reprend à l'entrée de la
            // zone de départ (le point de reprise, qui était de l'autre zone, n'est pas gardé).
            _zone = zones.FirstOrDefault(z => z.Id == save.Zone) ?? start;
            if (_zone.Id != save.Zone) save = new WorldSave(_zone.Id, save.WorldTick, save.Sessions, save.Consumed, save.Character, save.Migrated, sectors: save.Sectors);
            // Sous-lot V2.28 (PLAN_GRANDE_CARTE.md § 3 ; sauvegarde v19) : la partie reprend au dernier point sûr approché (resume), s'il
            // existe encore dans la zone et n'est pas un point secret inconnu du personnage ; sinon à l'entrée de la zone, comme avant.
            // Relecture indépendante de la PR #155 : si une créature occupe ce point sûr au début de la session, la place libre la plus proche
            // (règle d'arrivée des secteurs), sinon l'entrée de la zone : une sauvegarde ne reste jamais bloquée sur un point sûr occupé.
            // Lieux reconstruits (relecture indépendante de la PR #221) : des chantiers gardés hors du catalogue (lieu ou palier retiré) sont
            // une erreur de chargement, avec chemin et code, comme une donnée refusée ; jamais une exception brute à la mise en jeu.
            if (_rebuilds != null)
            {
                var rebuildReport = new ValidationReport();
                RebuildRules.Check(save.Character!.Rebuilds, _rebuilds, rebuildReport, "$.data.character.rebuilds");
                if (!rebuildReport.IsValid) throw new InvalidDataException($"Sauvegarde refusée (lieux reconstruits) : {rebuildReport}");
            }
            // Maison du joueur (sous-lot V2.53.1) : de même, une maison gardée hors du catalogue est une erreur de chargement.
            if (_home != null && save.Character?.Home is SavedHome savedHome)
            {
                var homeReport = new ValidationReport();
                HomeRules.Check(savedHome, _home, items, save.Character!.Feasts, homeReport, "$.data.character.home");
                if (!homeReport.IsValid) throw new InvalidDataException($"Sauvegarde refusée (maison du joueur) : {homeReport}");
            }
            // V3.23.11 (sauvegarde v40, décision de Damien du 15 décembre 2026) : une place exacte de reprise (outil des sauvegardes d'essai)
            // passe avant le point sûr si elle est franchissable telle quelle au début de la session, face au regard sauvegardé ; sinon la
            // règle d'avant. Avec la date réelle connue au chargement (LoadAt), les passages saisonniers qu'elle ouvre (la glace du lac)
            // comptent pour la place et sont ouverts dès la première session.
            IReadOnlyList<string> seasonal = WorldSession.SeasonalOpenKeys(_zone, seasons, _civilUtc);
            (string? resumeAt, GroundVector? resumePlace, GroundVector? resumeFacing) =
                WorldSession.ResumeArrivalAt(save, _zone, progression, story, ZoneId, _arrivalRings, seasonal, _dungeonBook,   // revue Codex de la PR #383 : pièges réarmés
                    // V3.24.5 (revue Codex de la PR #409, P1) : les gués en crue ce jour-là sont fermés pour la place de reprise comme pour la
                    // session (une place dans le gué se replie sur le point sûr).
                    WorldSession.FloodClosedKeys(_zone, seasons, _civilUtc, save.WorldTick, ZoneId));
            ResumedAtPlace = resumeFacing;
            // Revue Codex de la PR #383 (901ee7b) : le repère de la sauvegarde automatique est la place où la partie reprend (exacte, d'arrivée
            // ou le point sûr) : marcher 10 m avant la première sauvegarde la refait.
            _writtenPlace = resumePlace ?? (resumeAt is string resumedPoint ? _zone.SafePoints.First(sp => sp.Id == resumedPoint).Position : _zone.Entry.Position);
            Commit(new WorldSession(save, Dungeoned(Corrupted(_zone, save), save), _data, _progression, _items, _story, _crafting, null, resumeAt, null, ZoneId,
                _market, _guild, resumePlace, resumeFacing, resumeFacing != null,
                // Relecture indépendante de la PR #383 : sans contenu saisonnier (données d'essai réduites, pas de seasons.json), la date seule
                // n'ouvre rien : ni l'un ni l'autre, comme Load (aucune exception).
                seasons != null && _civilUtc != null ? seasons : null, seasons != null ? _civilUtc : null));
            Say(read.Save is null ? "text.ui.new_game" : read.FromBackup ? "text.ui.loaded_backup" : "text.ui.loaded");
            // Sous-lot V1.9.6 : une nouvelle partie dit d'emblée la première étape de l'ouverture (le réveil).
            if (read.Save is null && World.Narrative?.CurrentStep(StoryConversions.Opening) is QuestStep first) Say("text.ui.quest_step", Text(first.Text));
            AnnounceLearned();
        }

        /// <summary>
        /// Charge le monde de <paramref name="dataDirectory"/> (<c>data/v0</c>) et <paramref name="scenariosDirectory"/>, et reprend la
        /// sauvegarde <paramref name="savePath"/>. Absente : nouvelle partie. Illisible (<see cref="SaveProblem"/>) : la session est préparée comme
        /// une nouvelle partie sans rien écrire, et c'est à l'hôte de ne pas la jouer (<see cref="AdventureRefusal.RequireReadableSave"/>), sans quoi
        /// sa première sauvegarde remplacerait le fichier. Données refusées, ou sauvegarde que les données ne permettent pas de reprendre :
        /// <see cref="InvalidDataException"/> (préfixe <see cref="AdventureRefusal.SavePrefix"/> pour la sauvegarde).
        /// </summary>
        public static AdventureSession Load(string dataDirectory, string scenariosDirectory, string savePath) =>
            Load(dataDirectory, scenariosDirectory, savePath, WorldSession.ArrivalRings);

        /// <summary>
        /// Relecture indépendante de la PR #156 : la même aventure avec une règle d'arrivée à un point sûr de <paramref name="arrivalRings"/>
        /// anneaux de 0,5 m (de 0 à <see cref="WorldSession.ArrivalRings"/>, la valeur du jeu), pour les essais du dernier recours (aucune
        /// place libre autour du point sûr).
        /// </summary>
        public static AdventureSession Load(string dataDirectory, string scenariosDirectory, string savePath, int arrivalRings) =>
            Load(dataDirectory, scenariosDirectory, savePath, arrivalRings, null);

        /// <summary>
        /// V3.23.11 : la même aventure, la date réelle (instant UTC <paramref name="civilUtcSeconds"/>, secondes, fourni par l'hôte) connue dès
        /// le chargement : les passages saisonniers qu'elle ouvre (la glace du lac, l'hiver) le sont dès la première session, et une place
        /// exacte de reprise posée sur eux (sauvegarde d'essai « glace ») est franchissable. Sans elle (<see cref="Load(string, string, string)"/>),
        /// la date arrive avec <see cref="SetCivilTime"/>, comme avant.
        /// </summary>
        public static AdventureSession LoadAt(string dataDirectory, string scenariosDirectory, string savePath, long civilUtcSeconds) =>
            Load(dataDirectory, scenariosDirectory, savePath, WorldSession.ArrivalRings, civilUtcSeconds);

        private static AdventureSession Load(string dataDirectory, string scenariosDirectory, string savePath, int arrivalRings, long? civilUtcSeconds)
        {
            if (savePath is null) throw new ArgumentNullException(nameof(savePath));
            GameDataLoadResult loaded = GameDataLoader.Load(dataDirectory);
            GameData data = loaded.Data ?? throw new InvalidDataException("Données refusées : " + string.Join(" ; ", loaded.Failures.Select(f => $"{f.Path} : {f.Report}")));
            CharacterProgression progression = Need(ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(dataDirectory), data).Progression, "progression",
                () => ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(dataDirectory), data).Report);
            ItemCatalogLoadResult items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(dataDirectory), data);
            ItemCatalog catalog = Need(items.Catalog, "objets", () => items.Report);
            // Intérieurs : la zone de départ et toutes celles où mènent ses portes, de proche en proche ; les portes se répondent.
            WorldZonesLoadResult zones = ZoneJsonReader.ReadLinked(dataDirectory, ZoneId, scenariosDirectory, data, catalog);
            if (!zones.IsValid) throw new InvalidDataException($"Données du monde refusées (zone {zones.Zone}) : {zones.Report}");
            ZoneDefinition definition = zones.Zones[0];
            TextsLoadResult texts = StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(dataDirectory));
            TextCatalog catalogTexts = Need(texts.Texts, "textes", () => texts.Report);
            // Sous-lot V1.6 : les PNJ des intérieurs vivent dans les zones reliées par des portes.
            // Lieux reconstruits (revue Codex de la PR #221) : l'histoire et les marchands connaissent les faits des chantiers.
            string rebuildsPath = RebuildJsonReader.PathIn(dataDirectory);
            StoryLoadResult story = StoryJsonReader.ReadStoryFile(StoryJsonReader.StoryPathIn(dataDirectory), catalogTexts, definition, catalog,
                zones.Zones.Skip(1).ToList(), progression.LevelCap, RebuildJsonReader.DeclaredFacts(rebuildsPath)
                    // V3.22 : les faits des rares nommées et de l'arène (premières victoires) peuvent servir de conditions à l'histoire.
                    .Concat(RaresJsonReader.DeclaredFacts(RaresJsonReader.PathIn(dataDirectory))).Concat(ArenaJsonReader.DeclaredFacts(ArenaJsonReader.PathIn(dataDirectory)))
                    .Concat(StallsJsonReader.DeclaredFacts(StallsJsonReader.PathIn(dataDirectory)))   // V3.25.3 : les pièces d'une grande commande
                    .ToList());
            // V3.23.27 (métiers, version 5) : les nœuds des donjons sont vérifiés dans l'aire de leur zone reliée.
            CraftingLoadResult crafting = CraftingJsonReader.ReadFile(CraftingJsonReader.PathIn(dataDirectory), catalogTexts, definition, catalog, zones.Zones.Skip(1).ToList());
            StoryBook storyBook = Need(story.Story, "histoire", () => story.Report);
            // Sous-lot V1.1 : marchands et valeur des objets.
            MerchantsLoadResult merchants = MerchantJsonReader.ReadFile(MerchantJsonReader.PathIn(dataDirectory), catalogTexts, storyBook, catalog);
            MerchantBook merchantBook = Need(merchants.Book, "marchands", () => merchants.Report);
            // Sous-lot V1.7 : la Guilde des aventuriers (rangs, contrats, épreuves, portes, boutique).
            GuildLoadResult guild = GuildJsonReader.ReadFile(GuildJsonReader.PathIn(dataDirectory), catalogTexts, storyBook, definition, zones.Zones, catalog, merchantBook, skipUnlinkedRares: true);   // V3.22 : avis de chasse des zones reliées
            CraftingBook craftingBook = Need(crafting.Book, "métiers", () => crafting.Report);
            // Saisons : le contenu saisonnier (nœuds de saison, Échos de la brume, lac gelé et île).
            // Fichier absent (données d'essai réduites) : aucun contenu saisonnier, passages fermés (option prudente) ; présent, il doit être valide.
            string seasonsPath = SeasonJsonReader.PathIn(dataDirectory);
            SeasonLoadResult? seasons = File.Exists(seasonsPath) ? SeasonJsonReader.ReadFile(seasonsPath, definition, craftingBook, catalog) : null;   // revue Codex de la PR #229 : nœuds de la vigne vérifiés
            // Grand Solitaire, 2e partie : les boss du monde (fichier absent, données d'essai réduites : aucun ; présent, il doit être valide).
            string bossesPath = WorldBossJsonReader.PathIn(dataDirectory);
            WorldBossLoadResult? worldBosses = File.Exists(bossesPath) ? WorldBossJsonReader.ReadFile(bossesPath, catalogTexts, definition, catalog, scenariosDirectory, data) : null;
            if (worldBosses != null) Need(worldBosses.Book, "boss du monde", () => worldBosses.Report);
            // Pêche et carnet : facultative de même (données d'essai réduites) ; présente, elle doit être valide.
            string fishingPath = FishingJsonReader.PathIn(dataDirectory);
            FishingLoadResult? fishing = File.Exists(fishingPath) ? FishingJsonReader.ReadFile(fishingPath, catalogTexts, definition, catalog) : null;
            // Les 12 fêtes d'Orsédia : facultatives de même (données d'essai réduites) ; présentes, elles doivent être valides.
            string feastsPath = FeastJsonReader.PathIn(dataDirectory);
            FeastLoadResult? feasts = File.Exists(feastsPath) ? FeastJsonReader.ReadFile(feastsPath, storyBook, catalogTexts) : null;
            // Lieux reconstruits (sous-lot V2.43.1) : facultatifs de même (données d'essai réduites) ; présents, ils doivent être valides.
            RebuildLoadResult? rebuilds = File.Exists(rebuildsPath) ? RebuildJsonReader.ReadFile(rebuildsPath, definition, catalog, storyBook) : null;
            // Maison du joueur (sous-lot V2.53.1) : facultative de même ; présente, elle doit être valide (zones reliées, objets, fêtes).
            string homePath = HomeJsonReader.PathIn(dataDirectory);
            HomeLoadResult? home = File.Exists(homePath) ? HomeJsonReader.ReadFile(homePath, zones.Zones, catalog, feasts?.Book) : null;
            // Sous-lot V2.44.2 : les créatures de saison (ours qui hibernent, loups de l'hiver) ne sont là qu'en leurs saisons.
            IReadOnlyList<ZoneDefinition> played = zones.Zones;
            if (seasons?.Book is SeasonBook seasonBook && seasonBook.ChangesZone)   // V3.23.26 : et les Échos de la brume
            {
                var list = played.ToList();
                list[0] = seasonBook.ApplyTo(list[0]);
                played = list;
            }
            // Sous-lot V2.41.1 : caravanes et attaques des bandits (fichier absent, données d'essai réduites : aucune ; présent, il doit être
            // valide). Leurs attaques deviennent des événements du monde de la zone de départ.
            string caravansPath = CaravanJsonReader.PathIn(dataDirectory);
            CaravanBook? caravanBook = null;
            if (File.Exists(caravansPath))
            {
                CaravanLoadResult caravans = CaravanJsonReader.ReadFile(caravansPath, definition, catalog);
                caravanBook = Need(caravans.Book, "caravanes", () => caravans.Report);
                played = WithCaravans(played, caravanBook);
            }
            // V3.24.7 : nuits de lune fendue (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), contre la zone de
            // départ (ses créatures de la Nuit Rouge, ses failles de la lune parmi ses événements), les objets, les marchands et les textes.
            string moonPath = MoonJsonReader.PathIn(dataDirectory);
            EdS.Data.Moon.MoonBook? moonBook = null;
            if (File.Exists(moonPath))
            {
                EdS.Data.Moon.MoonLoadResult moon = MoonJsonReader.ReadFile(moonPath, played[0], catalog, merchantBook, catalogTexts, storyBook);   // les PNJ de ses portes sont ceux de l'histoire
                moonBook = Need(moon.Book, "lune fendue", () => moon.Report);
                played = WithMoon(played, moonBook);
            }
            // Sous-lot V2.42.1 : corruption qui s'étend et recule (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide).
            string corruptionPath = CorruptionJsonReader.PathIn(dataDirectory);
            CorruptionLoadResult? corruption = File.Exists(corruptionPath) ? CorruptionJsonReader.ReadFile(corruptionPath, definition, catalog, scenariosDirectory, data) : null;   // V2.42.3 : formes du gardien
            // V3.17 : collections (bestiaire, hauts faits, titres, livres, trophées) ; facultatives de même, valides si présentes. Les quêtes et
            // les métiers des hauts faits ne sont pas exigés ici : une histoire réduite (données d'essai) n'en rend pas la partie illisible, le
            // haut fait reste seulement hors d'atteinte ; les tests les vérifient contre l'histoire et les métiers livrés.
            string collectionsPath = CollectionsJsonReader.PathIn(dataDirectory);
            CollectionsLoadResult? collections = File.Exists(collectionsPath) ? CollectionsJsonReader.ReadFile(collectionsPath, catalogTexts, catalog, home: home?.Book) : null;
            // V3.19 : exploration récompensée (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), contre les
            // zones reliées, les objets et les textes. Une découverte d'une zone que les portes ne relient pas (données d'essai réduites : une
            // porte retirée) est laissée de côté, avec celles qui la requièrent ; les données livrées sont vérifiées entières par leurs tests.
            string explorationPath = ExplorationJsonReader.PathIn(dataDirectory);
            ExplorationLoadResult? exploration = File.Exists(explorationPath)
                ? ExplorationJsonReader.ReadFile(explorationPath, zones.Zones, catalog, catalogTexts, skipUnlinked: true) : null;
            // V3.23 (chantier 29) : la troupe des compagnons entre dans les sessions (fichier absent, données d'essai réduites : aucun
            // compagnon ne combat ; présent, il doit être valide, contre l'histoire).
            string companionsPath = CompanionJsonReader.PathIn(dataDirectory);
            CompanionLoadResult? companions = File.Exists(companionsPath) ? CompanionJsonReader.ReadFile(companionsPath, storyBook) : null;
            CompanionCatalog? companionCatalog = companions is null ? null : Need(companions.Catalog, "compagnons", () => companions.Report);
            // V3.21 : donjons au max (fichier absent, données d'essai réduites : aucun ; présent, il doit être valide), contre les zones reliées,
            // les scénarios des pièges, les objets, les textes et l'exploration ; ce qui est dans une zone non reliée est laissé de côté.
            string dungeonsPath = DungeonJsonReader.PathIn(dataDirectory);
            DungeonLoadResult? dungeons = File.Exists(dungeonsPath)
                ? DungeonJsonReader.ReadFile(dungeonsPath, zones.Zones, catalog, catalogTexts, scenariosDirectory, data, exploration?.Book, skipUnlinked: true) : null;
            GuildBook guildBook = Need(guild.Book, "guilde", () => guild.Report);
            // V3.22 : créatures rares nommées (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), contre les zones
            // reliées (une rare d'une zone non reliée est laissée de côté), les textes et la guilde (avis de chasse, points de la première victoire).
            string raresPath = RaresJsonReader.PathIn(dataDirectory);
            RaresLoadResult? rares = File.Exists(raresPath) ? RaresJsonReader.ReadFile(raresPath, zones.Zones, catalogTexts, guildBook, skipUnlinked: true, progression.LevelCap) : null;
            // V3.22 : arène du camp (fichier absent, ou zone de l'arène bien déclarée mais non reliée dans des données d'essai réduites :
            // aucune ; sinon valide). Revue Codex de la PR #372 : un fichier dont la zone manque, est mal typée ou illisible est lu et
            // refusé au chemin précis (« $.data.zone »), jamais ignoré.
            string arenaPath = ArenaJsonReader.PathIn(dataDirectory);
            ArenaLoadResult? arena = File.Exists(arenaPath) && !(ArenaZoneOf(arenaPath) is string arenaZone && zones.Zones.All(z => z.Id != arenaZone))
                ? ArenaJsonReader.ReadFile(arenaPath, zones.Zones, catalog, storyBook, catalogTexts, scenariosDirectory, data, progression.LevelCap) : null;
            AdventureSession BuildSession(string path)
            {
                var session = new AdventureSession(data, progression, catalog, played, catalogTexts, storyBook, craftingBook,
                    merchantBook, guildBook, path, arrivalRings,
                    seasons is null ? null : Need(seasons.Book, "saisons", () => seasons.Report), worldBosses?.Book is WorldBossBook wb ? wb : null,
                    fishing is null ? null : Need(fishing.Book, "pêche", () => fishing.Report),
                    feasts is null ? null : Need(feasts.Book, "fêtes", () => feasts.Report),
                    rebuilds is null ? null : Need(rebuilds.Book, "lieux reconstruits", () => rebuilds.Report),
                    home is null ? null : Need(home.Book, "maison du joueur", () => home.Report), caravanBook,
                    corruption is null ? null : Need(corruption.Book, "corruption", () => corruption.Report),
                    collections is null ? null : Need(collections.Book, "collections", () => collections.Report),
                    exploration is null ? null : Need(exploration.Book, "exploration", () => exploration.Report),
                    dungeons is null ? null : Need(dungeons.Book, "donjons", () => dungeons.Report),
                    rares is null ? null : Need(rares.Book, "rares nommées", () => rares.Report),
                    arena is null ? null : Need(arena.Book, "arène du camp", () => arena.Report), civilUtcSeconds);
                if (companionCatalog != null) session.UseCompanionCatalog(companionCatalog);
                // V3.24.2 : chronique du Bourg (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), contre les zones
                // reliées, les textes et l'histoire.
                string chroniclePath = ChronicleJsonReader.PathIn(dataDirectory);
                if (File.Exists(chroniclePath))
                {
                    ChronicleLoadResult chronicle = ChronicleJsonReader.ReadFile(chroniclePath, zones.Zones, catalogTexts, storyBook, collections?.Book);
                    session.UseChronicleBook(Need(chronicle.Book, "chronique du Bourg", () => chronicle.Report));
                }
                // V3.24.6 : échoppes d'artisan (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), contre les zones
                // reliées, les textes, l'histoire (commis, fêtes), les objets, les métiers (pièces de ta main) et les fêtes d'Orsédia (activités).
                string stallsPath = StallsJsonReader.PathIn(dataDirectory);
                if (File.Exists(stallsPath))
                {
                    StallsLoadResult stalls = StallsJsonReader.ReadFile(stallsPath, zones.Zones, new StallsReferences
                    {
                        Texts = catalogTexts, Story = storyBook, Items = catalog, Crafting = craftingBook, Feasts = feasts?.Book,
                        WorldFacts = File.Exists(rebuildsPath) ? storyBook.WorldFacts : null,   // V3.24.6c : les maisons reconstruites (sans chantiers, données d'essai réduites : non vérifiées)
                        Fishing = fishing?.Book,   // V3.24.6d : un poisson pêché est de ta main
                    });
                    session.UseStallsBook(Need(stalls.Book, "échoppes", () => stalls.Report));
                }
                if (moonBook != null) session.UseMoonBook(moonBook);   // V3.24.7 : nuits de lune fendue
                // V3.30.1 : rumeurs (fichier absent, données d'essai réduites : aucune ; présent, il doit être valide), et leurs textes à part.
                string rumorsPath = RumorsJsonReader.PathIn(dataDirectory);
                if (File.Exists(rumorsPath))
                {
                    TextsLoadResult rumorTexts = StoryJsonReader.ReadTextsFile(RumorsJsonReader.TextsPathIn(dataDirectory));
                    RumorsLoadResult rumors = RumorsJsonReader.ReadFile(rumorsPath, new RumorsReferences
                    {
                        Zone = played.FirstOrDefault(z => z.Places.Any(p => p.Id == "ville_du_bourg")), Zones = played, Texts = rumorTexts.Texts, Story = storyBook,
                        Chronicle = session.ChronicleBook, Exploration = exploration?.Book, Rares = rares?.Book,
                    });
                    session.UseRumorsBook(Need(rumors.Book, "rumeurs", () => rumors.Report), Need(rumorTexts.Texts, "textes des rumeurs", () => rumorTexts.Report));
                }
                return session;
            }

            try
            {
                return BuildSession(savePath);
            }
            catch (Exception e) when (!(e is IOException || e is UnauthorizedAccessException)
                && (File.Exists(savePath) || File.Exists(SaveStore.BackupPath(savePath))))
            {
                // La sauvegarde est-elle en cause (objet, quête… que ces données ne connaissent pas) ? Oui si la même ouverture réussit sans elle
                // (un chemin où il n'y a rien ; ouvrir n'écrit rien). Sinon ce sont les données, et l'erreur d'origine remonte.
                if (e.Message.StartsWith(AdventureRefusal.SavePrefix, StringComparison.Ordinal)) throw;
                bool saveInCause;
                try
                {
                    BuildSession(savePath + ".absente");
                    saveInCause = true;
                }
                catch (Exception)
                {
                    saveInCause = false;
                }
                if (!saveInCause) throw;
                throw new InvalidDataException(AdventureRefusal.SavePrefix + " : " + e.Message, e);
            }
        }

        /// <summary>
        /// Sous-lot V2.41.1 : les zones reliées <paramref name="zones"/>, les attaques des caravanes ajoutées aux événements de la zone de
        /// départ (la première). Relecture de la PR #240 : le registre d'un personnage borne les événements à issue de <b>toutes</b> les
        /// zones reliées, attaques comprises (le validateur des caravanes ne compte que la zone de départ) : un dépassement est refusé
        /// (<see cref="InvalidDataException"/>).
        /// </summary>
        public static IReadOnlyList<ZoneDefinition> WithCaravans(IReadOnlyList<ZoneDefinition> zones, CaravanBook book)
        {
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (zones.Count == 0) throw new ArgumentException("Aucune zone.", nameof(zones));
            var list = zones.ToList();
            list[0] = book.ApplyTo(list[0]);
            ValidationReport registry = ZoneValidator.CheckEventRegistry(list);
            Need(registry.IsValid ? book : null, "caravanes", () => registry);
            return list;
        }

        /// <summary>
        /// V3.24.7 : les zones reliées <paramref name="zones"/>, la zone du catalogue de la lune avec ses créatures de la Nuit Rouge et ses
        /// failles de la lune ; le registre des événements d'un personnage (toutes les zones reliées) doit les garder, sinon refus
        /// (<see cref="InvalidDataException"/>).
        /// </summary>
        public static IReadOnlyList<ZoneDefinition> WithMoon(IReadOnlyList<ZoneDefinition> zones, EdS.Data.Moon.MoonBook book)
        {
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (book is null) throw new ArgumentNullException(nameof(book));
            var list = zones.ToList();
            int at = list.FindIndex(z => z.Id == book.ZoneId);
            if (at < 0) throw new ArgumentException($"Zone {book.ZoneId} du catalogue de la lune absente des zones reliées.", nameof(zones));
            list[at] = book.ApplyTo(list[at]);
            ValidationReport registry = ZoneValidator.CheckEventRegistry(list);
            Need(registry.IsValid ? book : null, "lune fendue", () => registry);
            return list;
        }

        /// <summary>V3.22 : zone de l'arène d'après son fichier (sans le valider), ou null (absente, mal typée ou fichier illisible : la lecture
        /// complète dira l'erreur).</summary>
        private static string? ArenaZoneOf(string path) => ArenaJsonReader.ZoneOf(path);

        private static T Need<T>(T? value, string what, Func<object> report) where T : class =>
            value ?? throw new InvalidDataException($"Données du monde refusées ({what}) : {report()}");

        /// <summary>
        /// Ouvre une session de la zone en cours sur <paramref name="save"/>, au point sûr <paramref name="safePoint"/> (null : l'entrée), ou à la
        /// porte <paramref name="door"/> (intérieurs). L'histoire et les métiers restent ceux de la zone de départ.
        /// </summary>
        private void Open(WorldSave save, string? safePoint, string? door = null, GroundVector? place = null) => Commit(Build(save, _zone, safePoint, door, place));

        /// <summary>Session de <paramref name="zone"/> prête à jouer, sans rien changer à l'aventure (<see cref="Commit"/> la met en jeu).</summary>
        /// <remarks>V3.24.5 (revue Codex de la PR #409, P1) : contenu saisonnier et date (projetée comme <see cref="Commit"/>) dès la construction,
        /// comme au chargement : la première session s'ouvre avec les passages de la saison et les gués en crue déjà fermés (halte, voyage
        /// rapide, sortie d'intérieur, réveil).</remarks>
        private WorldSession Build(WorldSave save, ZoneDefinition zone, string? safePoint, string? door, GroundVector? place = null)
        {
            long? civil = _seasons != null ? CivilTimeFor() : null;
            return new WorldSession(save, Dungeoned(Corrupted(zone, save), save), _data, _progression, _items, _story, _crafting, null, safePoint, door, ZoneId,
                _market, _guild, place, null, false, civil != null ? _seasons : null, civil);
        }

        /// <summary>
        /// V3.24.5 (revue Codex de la PR #409, P1) : gués que la crue ferme à l'arrivée dans <paramref name="zone"/> sur <paramref name="save"/>
        /// (date projetée comme <see cref="Commit"/>) : la place d'arrivée près d'un point sûr se juge avec eux.
        /// </summary>
        private IReadOnlyList<string> ClosedAt(WorldSave save, ZoneDefinition zone) =>
            WorldSession.FloodClosedKeys(zone, _seasons, _seasons != null ? CivilTimeFor() : null, save.WorldTick, ZoneId);

        /// <summary>
        /// Saisons : chaque session nouvelle reçoit le contenu saisonnier et les catalogues de l'aventure. V3.05 (3e partie) : à part de
        /// <see cref="Commit"/>, pour la session d'arrivée de <see cref="ArrivalMap"/> (rien n'est changé dans l'aventure).
        /// </summary>
        private void UseBooks(WorldSession world)
        {
            world.UseSeasons(_seasons);
            world.UseFeasts(_feasts);   // les 12 fêtes d'Orsédia (sauvegarde v27)
            world.UseCorruption(_corruption);   // sous-lot V2.42.1 : corruption (sauvegarde v32 ; le catalogue ne vaut que dans sa zone)
            world.UseExploration(_exploration);   // V3.19 : exploration récompensée (sauvegarde v35 ; chaque découverte vaut dans sa zone)
            UseDungeonBook(world);   // V3.21 : pièges de la zone (avant le premier tick), portes fermées, réveil renforcé (sauvegarde v37)
            world.UseRares(_rares);   // V3.22 : créatures rares nommées (chaque rare vaut dans sa zone)
            world.UseArena(_arena);   // V3.22 : arène du camp (sauvegarde v38 ; elle ne vaut que dans sa zone)
            world.UseCaravans(_caravans);   // sous-lot V2.41.1 : caravanes (leurs attaques sont déjà des événements de la zone de départ)
            world.UseRebuilds(_rebuilds);   // lieux reconstruits (sauvegarde v28 ; le catalogue ne vaut que dans sa zone)
            world.UseHome(_home);   // maison du joueur (sauvegarde v29)
            world.UseFishing(_fishingBook);   // pêche et carnet (une ligne à l'eau ne passe pas d'une session à l'autre)
            world.UseCollections(_collectionsBook);   // V3.17 : collections (sauvegarde v34)
            world.UseChronicle(_chronicleBook);   // V3.24.2 : chronique du Bourg (sauvegarde v43)
            world.UseStalls(_stallsBook);   // V3.24.6 : échoppes d'artisan (sauvegarde v46)
            world.UseMoon(_moonBook);   // V3.24.7 : nuits de lune fendue (rien de sauvegardé)
        }

        /// <summary>
        /// Relecture indépendante de la PR #178 : l'instant fourni par l'hôte est projeté par les ticks de la session qui se termine
        /// (arrondi à la seconde au-dessus), pour que le temps serveur de la nouvelle ne recule pas sous celui d'une occurrence reprise ; null
        /// sans instant fourni. Rien n'est changé (<see cref="Commit"/> le garde).
        /// </summary>
        private long? CivilTimeFor()
        {
            long? projected = World?.ServerMs is long ms ? (ms + 999) / 1000 : (long?)null;
            return _civilUtc is long utc ? (_worldBosses != null && projected is long p && p > utc ? p : utc) : (long?)null;
        }

        private void Commit(WorldSession world)
        {
            UseBooks(world);
            // Grand Solitaire, 2e partie : les boss du monde vivent dans la zone de départ (leurs données y sont validées) ; une occurrence en
            // cours continue d'une session à l'autre de cette zone.
            // Relecture indépendante de la PR #178 : elle continue aussi à travers un intérieur (boulangerie, auberge…) : gardée à la sortie
            // de la zone de départ, reprise au retour.
            if (World?.WorldBosses != null) _bossCarry = World.WorldBossEvents;
            if (_worldBosses != null && world.Definition?.Id == _zones[0].Id)
            {
                world.UseWorldBosses(_worldBosses, _bossCarry);
                _bossCarry = null;
            }
            // Relecture indépendante de la PR #178 : l'instant fourni par l'hôte est projeté par les ticks de la session qui se termine
            // (arrondi à la seconde au-dessus), pour que le temps serveur de la nouvelle ne recule pas sous celui d'une occurrence reprise.
            if (CivilTimeFor() is long civil)
            {
                _civilUtc = civil;
                world.SetCivilTime(civil);
            }
            if (_companionCatalog != null) world.UseCompanions(_companionCatalog);   // V3.23 : la troupe suit le personnage dans chaque session
            // V3.24.7 (relecture indépendante de la PR #416) : le verdict de la nuit en cours (lune fendue ou non) suit le personnage jusqu'à
            // l'aube (hors sauvegarde : seul un rechargement l'efface).
            if (World != null) world.CarryMoonNight(World.MoonNightKept);
            if (World != null) world.CarryOccasionDays(World.OccasionDaysKept);   // V3.25.2 : et le jour de la noce jugé aujourd'hui
            if (World != null) world.CarryComfort(World.ComfortUntilMinute);   // sous-lot F7 : le réconfort d'un plat suit le personnage (hors sauvegarde)
            // V2.53.2 (relecture indépendante de la PR #230) : l'attente de l'atelier de la maison suit le personnage d'une session à l'autre
            // (porte, retour à la maison, halte) ; hors sauvegarde (décision de Damien du 20 novembre 2026) : seul un rechargement l'efface.
            if (World != null) world.CarryHomeCraft(World.HomeCraftReadyTick);
            World = world;
            _explored = -1;   // sous-lot V2.29 (2) : nouvelle session, relevé repris
            // Relecture de la PR #72 : toute nouvelle session (porte, voyage, halte, reprise) ferme la boutique de l'ancienne.
            Shop = null;
            GuildOpen = false;   // sous-lot V1.7 : et le tableau de la guilde
            CloseFeastStall();   // sous-lot F4 : et l'étal de fête
            // Sous-lot V2.28b (2b) : le pont suit le personnage d'une session à l'autre (passage de secteur, session renouvelée) : moteur et
            // identité du moment (world.CombatantId, et plus PlayerId : au retour dans une session où il a déjà servi, il est bastion_p<n>).
            Combat = new RealtimeCombat(world.Zone.Setup, world.Zone.Engine, world.CombatantId, () => Collect(world, world.Step()), TargetRange,
                () => new CombatBinding(world.Zone.Setup, world.Zone.Engine, world.CombatantId), () => world.RenewsSessions);
            _trackedSafePoint = world.LastSafePoint;   // sous-lot V2.28 : point de reprise de la session nouvelle (déjà écrit ou à écrire par qui l'ouvre)
            _drunk.Clear();
            _strandedAnnounced = false;
            foreach (KeyValuePair<string, int> c in world.Zone.Engine.View(world.CombatantId).ConsumableCharges) _drunk[c.Key] = c.Value;
            Opened = checked(Opened + 1);
            if (world.Learned.Count > 0) _dirty = true;   // sous-lot 12.9b : les compétences gagnées vont à la prochaine sauvegarde
            if (world.Restored.Count > 0) _dirty = true;   // sous-lot V1.2 : places obligatoires remplies, à garder
            if (world.Adjusted.Count > 0) _dirty = true;   // relecture de la PR #78 : propriétés accordées au catalogue, à garder
            // Remarque de Codex sur la PR #82 : expérience convertie, barre ou talents réparés : à garder.
            if (world.XpMigrated || world.RemovedSkills.Count > 0 || world.RefundedTalentPoints > 0) _dirty = true;
        }

        /// <summary>Sous-lot 12.9b : annonce les compétences gagnées à l'ouverture de la session, avec leur touche.</summary>
        private void AnnounceLearned()
        {
            // Sous-lot V1.2 : places obligatoires remplies à la reprise d'une ancienne sauvegarde (Éclat du Seuil, bouclier du Bastion).
            if (World.Restored.Count > 0) Say("text.ui.inventory.restored", string.Join(", ", World.Restored.Select(ItemName)));
            // Relecture de la PR #78 : propriétés tirées accordées au catalogue actuel (bornes réglées, propriété retirée).
            if (World.Adjusted.Count > 0) Say("text.ui.inventory.adjusted", string.Join(" ", World.Adjusted));
            // Remarque de Codex sur la PR #82 : barre ou talents devenus invalides, réparés au chargement.
            if (World.RemovedSkills.Count > 0) Say("text.ui.skills.repaired", string.Join(", ", World.RemovedSkills.Select(SkillName)));
            if (World.RefundedTalentPoints > 0) Say("text.ui.talents.refunded", World.RefundedTalentPoints.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (SkillUnlock u in World.Learned)
                if (u.Kind == SkillKind.Ultimate) Say("text.ui.ultimate_learned", SkillName(u.Skill));
                else if (u.Kind == SkillKind.Active)
                    Say("text.ui.skill_learned", SkillName(u.Skill), World.Character.ActiveSkills.ToList().IndexOf(u.Skill) + 1);
                else Say("text.ui.passive_learned", SkillName(u.Skill));
        }

        private string SkillName(string skill) =>
            _data.TryGetClass(PlayerClass, out LoadedClass c) && c.Definition.TryGetSkill(skill, out SkillDefinition d) ? d.Name : skill;

        // --- Temps et messages -------------------------------------------------------------------------------------------

        /// <summary>
        /// Avance de <paramref name="seconds"/> secondes de temps réel (le pont simule les ticks échus) ; sauvegarde si quelque chose a changé
        /// et que la dernière sauvegarde date d'au moins <see cref="AutosaveSeconds"/>. Rend le nombre de ticks simulés.
        /// </summary>
        private int _explored = -1;   // sous-lot V2.29 (2) : cases vues au dernier pas (−1 : pas encore relevé)

        public int Advance(double seconds)
        {
            // Remarque de Codex sur la PR #84 : le temps des bonus actifs baisse à chaque tick simulé sans autre événement ; il est gardé à la
            // cadence de la sauvegarde automatique (pas à chaque tick), pour qu'une reprise après un arrêt brutal ne rende pas un temps ancien.
            bool boons = !MustContinue && (World.BoonAt(BoonKind.Meal) != null || World.BoonAt(BoonKind.Elixir) != null || World.BoonAt(BoonKind.Weapon) != null);
            AnnounceStranded();   // sous-lot V2.28b (2b) : un refus survenu hors d'un tick est dit aussi
            if (Dialogue is null) (_provostPage, _provostFirst) = (ProvostPage.Main, 0);   // V3.24.6d : dialogue refermé (en s'éloignant) : le prévôt reprend au début
            // Sous-lot F7 : réconfort d'un plat de fête, hors combat (monde) ; revue Codex de la PR #223 : relu avant chaque tick du lot.
            Combat.ComfortSource = () => World.ComfortWanted;
            Combat.SnowSource = () => World.SnowWanted;   // sous-lot V2.44.2 : la neige ralentit hors des chemins, hors combat
            Combat.RestSource = () => World.RestWanted;   // V3.16 : les PV remontent lentement hors combat
            int steps = MustContinue ? 0 : Combat.Advance(seconds);
            if (steps > 0) EnforceCurfew();   // sous-lot V2.7 : la garde qui hait le personnage le chasse du bourg la nuit
            // Pêche et carnet : la touche s'annonce une fois.
            if (World.IsBiting && !_biteAnnounced) { _biteAnnounced = true; BitesAnnounced++; Say("text.ui.fishing.bite"); }
            // V3.23.5 (essai en jeu du 14 décembre 2026) : la fenêtre passée sans ferrer, le poisson a filé : dit une fois, sans attendre F.
            if (World.BitePassed && !_goneAnnounced) { _goneAnnounced = true; Say("text.ui.fishing.gone"); }
            if (steps > 0) AnnounceFishingContest();   // V3.23 : concours de pêche du lac
            if (steps > 0) GreetRivals();   // V3.23.10 : un rival du concours dit sa réplique quand on passe près de lui
            if (boons && steps > 0) _dirty = true;
            // Sous-lot V2.29 (2), relecture de la PR #185 : de nouvelles cases vues vont à la prochaine sauvegarde automatique.
            int explored = World.Explored?.Count ?? 0;
            if (explored != _explored)
            {
                if (_explored >= 0) _dirty = true;
                _explored = explored;
            }
            _sinceSave += seconds;
            // Revue Codex de la PR #49 : la défaite ne perd rien (cadrage Q8) : les acquis d'avant la chute se sauvegardent encore
            // (World.Save garde l'expérience, les objets, l'histoire ; jamais les PV du combat).
            // V3.23.11 (décision de Damien du 15 décembre 2026, « Oui, place exacte ») : la place du personnage s'écrit dans la sauvegarde ;
            // marcher loin de la dernière place écrite (10 m) compte comme un changement : un arrêt brutal reprend près de là où il était.
            if (!_dirty && _sinceSave >= AutosaveSeconds && Moved()) _dirty = true;
            if (_dirty && _sinceSave >= AutosaveSeconds)
            {
                // Un disque plein ou inaccessible ne coupe pas la partie : le motif s'affiche et l'essai reprend 5 s plus tard.
                try
                {
                    Save();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
                {
                    _sinceSave = 0;
                    Say("text.ui.save_failed", e.Message);
                }
            }
            TrackSafePoint();
            return steps;
        }

        /// <summary>Messages apparus depuis le dernier appel (déjà traduits), dans l'ordre ; la file est vidée.</summary>
        public IReadOnlyList<string> DrainMessages()
        {
            string[] drained = _messages.ToArray();
            _messages.Clear();
            return drained;
        }

        /// <summary>
        /// Essai réaliste 7 : quêtes accomplies annoncées depuis l'ouverture de l'aventure (la petite fanfare de l'interface suit ce
        /// compteur). Affichage seulement.
        /// </summary>
        public int QuestsAnnounced { get; private set; }

        /// <summary>Essai réaliste 7 : butins et objets reçus annoncés depuis l'ouverture de l'aventure (le bruit des pièces). Affichage seulement.</summary>
        public int LootAnnounced { get; private set; }

        /// <summary>
        /// V2.99 (défaut 25 de l'essai du 3 décembre 2026 : « herbe récoltée, aucun message visible », l'annonce partant parmi d'autres en
        /// 3 secondes) : récoltes faites depuis l'ouverture de l'aventure ; l'interface écrit la dernière (<see cref="LastGather"/>) au-dessus
        /// du personnage. Affichage seulement.
        /// </summary>
        public int GathersAnnounced { get; private set; }

        /// <summary>V2.99 : la dernière récolte, « +1 Herbe de l'aube » (vide avant la première).</summary>
        public string LastGather { get; private set; } = "";

        private void Say(string key, params object[] args)
        {
            if (key == "text.ui.quest_done") QuestsAnnounced++;
            if (key == "text.ui.loot" || key == "text.ui.item_given" || CoinKeys.Contains(key)) LootAnnounced++;   // sous-lot V1.1 : les pièces aussi
            string text = Texts.Get(key);
            if (args.Length > 0) text = string.Format(CultureInfo.InvariantCulture, text, args);
            if (_messages.Count >= MaxMessages) _messages.RemoveAt(0);
            _messages.Add(text);
        }

        /// <summary>V3.23.10 : un message déjà traduit (le juge du concours).</summary>
        private void SayText(string text)
        {
            if (_messages.Count >= MaxMessages) _messages.RemoveAt(0);
            _messages.Add(text);
        }

        /// <summary>Texte d'une clé, sinon la clé elle-même (texte manquant visible).</summary>
        public string Text(string key) => Texts.Get(key);

        /// <summary>
        /// Sous-lot V1.9.9 : clé du message d'une nouvelle forme du chef <paramref name="boss"/> : la sienne (« text.ui.boss_phase.{chef} »,
        /// par exemple les Voix de la Rupture qui sortent de l'écho), sinon le message commun (« text.ui.boss_phase », « {0} se relève, plus redoutable encore ! », {0} : le nom du chef).
        /// </summary>
        public string BossPhaseText(string boss)
        {
            string own = "text.ui.boss_phase." + boss;
            return Texts.Has(own) ? own : "text.ui.boss_phase";
        }

        private string ItemName(string item) => _items.Items.FirstOrDefault(i => i.Id == item)?.Name ?? item;

        private bool _biteAnnounced;
        private bool _goneAnnounced;

        /// <summary>
        /// V3.23.5 (essai en jeu du 14 décembre 2026 : « F : ferrer ! » jamais vu, la fenêtre dure 1,5 s) : touches annoncées depuis
        /// l'ouverture de l'aventure ; l'interface écrit « Ça mord ! » en grand au-dessus du personnage, avec un son. Affichage seulement.
        /// </summary>
        public int BitesAnnounced { get; private set; }

        /// <summary>Pêche et carnet : poste de pêche à portée (zone de l'histoire seulement), ou null.</summary>
        public FishingSpot? FishingSpotInReach => World.InStoryZone ? World.FishingSpotNear(Me) : null;

        /// <summary>Pêche et carnet : lance la ligne depuis <paramref name="spot"/> ; un message le dit (ou dit le refus).</summary>
        public bool CastLine(FishingSpot spot)
        {
            long before = World.Zone.WorldTick;
            FishingRefusal refusal = World.Cast(spot.Id);
            if (refusal == FishingRefusal.None)
            {
                _biteAnnounced = false;
                _goneAnnounced = false;
                _dirty = true;
                _castWaitTicks = World.BiteTick is long bite ? bite - before : 0;   // V3.23 : l'âge de la ligne, pour l'animation du lancer
                Say("text.ui.fishing.cast", Text(spot.Name));
            }
            else if (refusal == FishingRefusal.NoBait) Say("text.ui.fishing.nobait");   // décision de Damien du 15 novembre 2026 : un appât par lancer
            else if (refusal == FishingRefusal.Closed) SayClosedSpot();   // V3.23 : la glace du lac n'est pas praticable
            return refusal == FishingRefusal.None;
        }

        /// <summary>Pêche et carnet : ramène la ligne (l'appât est perdu) ; un message le dit.</summary>
        public bool CancelLine()
        {
            if (World.CancelCast() != FishingRefusal.None) return false;
            _dirty = true;
            Say("text.ui.fishing.cancel");
            return true;
        }

        /// <summary>Pêche et carnet : ferre ; un message dit la prise (et un record), le lancer perdu, ou le sac plein.</summary>
        public bool StrikeLine()
        {
            LastCastSpot = World.CastSpot?.Id;
            FishingRefusal refusal = World.Strike(out FishingOutcome outcome, out FishingCatch? caught);
            if (refusal == FishingRefusal.Full) { Say("text.ui.fishing.full"); return false; }
            if (refusal != FishingRefusal.None) return false;
            _dirty = true;
            if (caught != null)
            {
                LastCatchTick = World.Zone.WorldTick;   // V3.23 : le poisson sort de l'eau (Unity)
                LastCatchItem = caught.Fish;
                Say("text.ui.fishing.caught", ItemName(caught.Fish), caught.Cm.ToString(CultureInfo.InvariantCulture));
                // V3.23 : une prise au concours du lac se dit avec la meilleure du jour.
                if (World.FishingContestNow is FishingContestView contest && contest.Open && contest.BestCm > 0 && contest.Contest.Spots.Contains(LastCastSpot ?? ""))
                    Say("text.ui.fishing.contest.catch", caught.Cm.ToString(CultureInfo.InvariantCulture), contest.BestCm.ToString(CultureInfo.InvariantCulture));
                if (caught.Record && World.Fishing.Of(caught.Fish) is SavedCatch line && line.Count > 1) Say("text.ui.fishing.record", ItemName(caught.Fish));
                return true;
            }
            Say(outcome == FishingOutcome.TooEarly ? "text.ui.fishing.tooearly" : "text.ui.fishing.toolate");
            return false;
        }

        /// <summary>V3.23 : tick du monde de la dernière prise (-1 : aucune) et son espèce, pour le poisson qui sort de l'eau dans Unity.</summary>
        public long LastCatchTick { get; private set; } = -1;

        public string? LastCatchItem { get; private set; }

        /// <summary>V3.23 : poste du dernier ferrage (prise au concours).</summary>
        private string? LastCastSpot;

        /// <summary>Pêche et carnet : le carnet des prises (nom de l'espèce, prises, plus grande en cm), rangé par objet.</summary>
        public IReadOnlyList<(string Name, long Count, int BestCm)> FishingLog() =>
            World.Fishing.Log.Select(c => (ItemName(c.Fish), c.Count, c.BestCm)).ToList();

        /// <summary>Annonce une fois l'arrivée refusée (ou, sous-lot V2.28b (2b), le passage de secteur refusé pour de bon).</summary>
        private void AnnounceStranded()
        {
            if (!Stranded || _strandedAnnounced) return;
            _strandedAnnounced = true;
            Say(World.SectorRefusal != null ? "text.ui.sector_refused" : "text.ui.stranded");
        }

        /// <summary>Traduit ce qu'un tick de la session rapporte.</summary>
        private void Collect(WorldSession world, SessionStep step)
        {
            if (!ReferenceEquals(world, World)) return;
            DrinkMessages();
            AnnounceStranded();
            foreach (CorruptionNotice n in world.CorruptionNotices) CorruptionNoticeSaid(n);   // sous-lot V2.42.1 (même sans autre nouvelle)
            CollectionMessages(world);   // V3.17 : bestiaire, hauts faits, trophées (même sans autre nouvelle)
            ChronicleMessages(world);   // V3.24.2 : chronique du Bourg (même sans autre nouvelle)
            RumorsObserve(world, step.Defeated);   // V3.30.1 : ce dont on parlera (bêtes battues, revers, faits datés du jour)
            MeteoMessages(world);   // V3.24.5 : la crue qui monte ou baisse, un gué en crue tout près, la foudre sur les pierres levées
            StallMessages(world);   // V3.24.6 : ventes à l'étal, ventes du commis, commandes (même sans autre nouvelle)
            MoonMessages(world);   // V3.24.7 : la veille, la Nuit Rouge qui commence et qui finit (même sans autre nouvelle)
            foreach (DiscoveryNotice n in world.DiscoveryNotices) DiscoveryNoticeSaid(n);   // V3.19 : bête d'une chasse vaincue, rang d'explorateur
            foreach (DungeonNotice n in world.DungeonNotices) DungeonNoticeSaid(n);   // V3.21 : pièges, marée, réveil renforcé
            WorldBossMessages(world);
            foreach (string joined in world.CompanionsJoined)   // V3.23 : Gaspard, Cendre ou Brisecanne rejoint la troupe
            {
                _dirty = true;
                Say("text.ui.v323.companion.joined", _companionCatalog?.Companions.FirstOrDefault(c => c.Id == joined)?.Name ?? joined);
            }
            foreach (string stranded in world.CompanionsStranded)   // V3.23.3 : trop d'essais manqués, il ne vient pas dans ce lieu
                Say("text.ui.v3233.companion.stranded", _companionCatalog?.Companions.FirstOrDefault(c => c.Id == stranded)?.Name ?? stranded);   // V3.23 : Grand Solitaire (signes, assaut, objectifs brisés, points faibles…), même sans autre nouvelle
            foreach (RareNotice n in world.RareNotices) RareNoticeSaid(n);   // V3.22 : victoire sur une rare nommée
            foreach (ArenaNotice n in world.ArenaNotices) ArenaNoticeSaid(n);   // V3.22 : arène du camp
            if (step.IsEmpty) return;
            _dirty = true;
            foreach (ExperienceGained g in step.Experience)
            {
                Say("text.ui.xp", g.Xp);
                if (!g.LeveledUp) continue;
                Say("text.ui.level", g.LevelAfter);
                // Sous-lot 12.9b : ce que ce niveau fera gagner à la prochaine halte. Réponse de Damien du 30 octobre 2026 : une compétence
                // sans place à ce niveau est apprise tout de suite, dans la réserve (le joueur la place avec l'écran des compétences).
                foreach (SkillUnlock u in _progression.ForClass(PlayerClass).SkillUnlocks)
                    if (u.Level > g.LevelBefore && u.Level <= g.LevelAfter) Say(u.WithPlace ? "text.ui.skill_soon" : "text.ui.skill_reserve", SkillName(u.Skill));
            }
            foreach (LootGained l in step.Loot) Say(l.Kept ? "text.ui.loot" : "text.ui.loot_lost", ItemName(l.Item), l.Count);
            foreach (BossEvent b in step.Boss)
            {
                if (b.Kind == BossEventKind.FormArrived && b.Phase > 0) Say(BossPhaseText(b.Boss), DisplayNames.Of(b.Boss));   // le message commun nomme le chef
                else if (b.Kind == BossEventKind.Defeated) Say(Texts.Has("text.ui.boss_defeated." + b.Boss) ? "text.ui.boss_defeated." + b.Boss : "text.ui.boss_defeated");   // V2.42.3 : texte propre à un chef s'il en a un
            }
            foreach ((string item, int count) in step.Rewards) Say("text.ui.reward", ItemName(item), count);
            // Réponses de Damien du 31 octobre 2026 : le signe d'une créature rare de la nuit (« Un hurlement glacé monte du pré… »).
            foreach (PopulationEvent p in step.Population)
                if (p.Kind == PopulationEventKind.Sign) Say(p.Creature);
            foreach (StoryEvent e in step.Story) Story(e);
            foreach (WorldEventNotice n in step.Events) EventNotice(n);   // sous-lot V2.5 : événements du monde
            if (step.Defeated) Say("text.ui.defeated");
            // Sous-lot V1.4 : une pièce usée à zéro par ce combat ne donne plus ses bonus (à réparer).
            if (step.Wear is WearReport wear && wear.WornOut.Count > 0) Say("text.ui.worn_out", string.Join(", ", wear.WornOut.Select(ItemName)));
            // Sous-lot V1.8c : un bonus fini quitte sa place (sauvegardé : la place libre est gardée).
            foreach (BoonExpired b in step.BoonsExpired)
            {
                _dirty = true;
                Say("text.ui.boon.expired", ItemName(b.Item));
            }
        }

        private void Story(StoryEvent e)
        {
            switch (e.Kind)
            {
                case StoryEventKind.QuestStarted:
                    Say("text.ui.quest_started", Text(_story.Quest(e.Id).Name));
                    break;
                case StoryEventKind.StepCompleted:
                    // V2.99 (défaut 8 de l'essai du 3 décembre 2026) : l'étape suivante du réveil est dans sa bulle (avec son signal) ; l'annonce
                    // « Journal : … » s'écrivait par-dessus la bulle et la scène, en double.
                    if (e.Id != StoryConversions.Opening && World.Narrative?.CurrentStep(e.Id) is QuestStep next) Say("text.ui.quest_step", Text(next.Text));
                    break;
                case StoryEventKind.QuestCompleted:
                    Say("text.ui.quest_done", Text(_story.Quest(e.Id).Name));
                    break;
                case StoryEventKind.QuestSkipped:   // sous-lot V1.9.7
                    Say("text.ui.quest_skipped", Text(_story.Quest(e.Id).Name));
                    break;
                case StoryEventKind.Discovered:
                {
                    // Revue Codex de la PR #94 : une découverte dont le texte est le repli d'une scène à jouer (le souvenir de la Rupture) ne
                    // s'affiche pas à l'annonce : la scène est proposée, et ce texte ne vient qu'en la passant. Elle reste au journal.
                    string text = _story.Discoveries.First(d => d.Id == e.Id).Text;
                    if (World.PendingScene is Scene pending && pending.Text == text) break;
                    Say("text.ui.discovered", Text(text));
                    break;
                }
                case StoryEventKind.TrustChanged:
                    Say(e.Value > 0 ? "text.ui.trust_up" : "text.ui.trust_down", Text(_story.Npc(e.Id).Name));
                    break;
                case StoryEventKind.PassageOpened:
                    Say("text.ui.passage");
                    break;
                case StoryEventKind.ItemGiven:
                    Say("text.ui.item_given", ItemName(e.Id), e.Value);
                    break;
                case StoryEventKind.ItemTaken:
                    Say("text.ui.item_taken", ItemName(e.Id), e.Value);
                    break;
                case StoryEventKind.ItemPresented:   // concours de pâtisserie : la pâtisserie de sa main, présentée au juge
                    Say("text.ui.item_presented", ItemName(e.Id));
                    // Pâtisseries de Firmin : la pièce présentée, au modèle de son niveau de réussite, reste sur l'étal du juge ce jour-là.
                    if (FirminPastries.QualityOf(e.Step) is ItemQuality presented && FirminPastries.Model(e.Id, presented, true) is string code)
                        _presented = (code, World.Zone.Time.Day);
                    break;
                case StoryEventKind.XpGiven:
                    Say("text.ui.xp", e.Value);
                    break;
                case StoryEventKind.RewardBlocked:
                    Say("text.ui.reward_blocked");
                    break;
                case StoryEventKind.PurseFull:   // relecture de la PR #72 : la bourse, pas le sac
                    Say("text.ui.reward_purse_full");
                    break;
                case StoryEventKind.MoneyGiven:   // sous-lot V1.1
                    Say("text.ui.money_given", MoneyText(e.Value));
                    break;
                // Sous-lot V1.6.
                case StoryEventKind.ObjectiveDone:   // relecture de la PR #76 : parler à ou livrer à un PNJ
                    // V2.99 (essai sur le PC du 3 décembre 2026) : au réveil, la bulle d'étape passe à la suivante ; pas de « Fait : » qui
                    // recopierait tout le paragraphe de l'étape au milieu de l'écran.
                    if (e.Id != StoryConversions.Opening && _story.Quest(e.Id).Steps.FirstOrDefault(st => st.Id == e.Step) is QuestStep done)
                        Say("text.ui.objective_done", Text(done.Text));
                    break;
                case StoryEventKind.MoneyTaken:
                    Say("text.ui.money_taken", MoneyText(e.Value));
                    break;
                case StoryEventKind.MoneyShort:
                    Say("text.ui.reward_money_short");
                    break;
                case StoryEventKind.QuestLocked:
                    Say("text.ui.reward_quest_locked");
                    break;
                case StoryEventKind.RewardToChoose:
                    Say("text.ui.reward_to_choose", Text(_story.Quest(e.Id).Name));
                    break;
                // Sous-lot V1.7 : la Guilde des aventuriers.
                case StoryEventKind.GuildJoined:
                case StoryEventKind.GuildPoints:
                case StoryEventKind.GuildPromoted:
                case StoryEventKind.ContractTaken:
                case StoryEventKind.ContractAbandoned:
                case StoryEventKind.ContractDone:
                case StoryEventKind.TitleShown:
                case StoryEventKind.ContractExpired:   // réponses du 31 octobre 2026
                case StoryEventKind.GuildReputation:
                    GuildMessage(e);
                    break;
                case StoryEventKind.StandingChanged:   // sous-lot V2.7 : un nouveau palier de réputation
                    ReputationMessage(e);
                    break;
                case StoryEventKind.FeastCoins:   // sous-lot F4 : gains de fête (activité ou concours de l'histoire)
                case StoryEventKind.FeastWalletFull:
                case StoryEventKind.FeastWon:
                case StoryEventKind.FeastCountersFull:
                    FeastMessage(e);
                    break;
                case StoryEventKind.SafePointDiscovered:   // sous-lot V1.1 : le voyage rapide y mène désormais
                    Say("text.ui.safe_point_found", _zone.SafePoints.FirstOrDefault(sp => sp.Id == e.Id)?.Name ?? e.Id);
                    break;
            }
        }

        /// <summary>Objets de soin bus depuis le dernier tick (charges du moteur).</summary>
        private void DrinkMessages()
        {
            if (_drunk.Count == 0) return;
            IReadOnlyDictionary<string, int> now = World.Zone.Engine.View(World.CombatantId).ConsumableCharges;
            foreach (string id in _drunk.Keys.ToArray())
            {
                int left = now.TryGetValue(id, out int n) ? n : _drunk[id];
                if (left < _drunk[id])
                {
                    Say("text.ui.drunk", ItemName(id), _items.Item(id).Heal);
                    _dirty = true;
                    // V2.56.1 (revue Codex de la PR #234) : la pâtisserie passe dans la main du héros (HeldPastries) seulement quand le
                    // moteur a vraiment retiré une charge, pas quand la commande est soumise (PV pleins, étourdi, à cheval, recharge).
                    Eaten = id;
                    Meals = unchecked(Meals + 1);
                }
                _drunk[id] = left;
            }
        }

        // --- Actions hors combat ---------------------------------------------------------------------------------------

        private GroundVector? Me
        {
            get
            {
                CombatantView me = World.Zone.Engine.View(World.CombatantId);
                return me.IsPresent && !me.IsDead ? me.Position : null;
            }
        }

        private static long Distance2(GroundVector a, GroundVector b)
        {
            long dx = checked(b.X.Raw - a.X.Raw), dz = checked(b.Z.Raw - a.Z.Raw);
            return checked(dx * dx + dz * dz);
        }

        private static bool Within(GroundVector a, GroundVector b, Fixed range) => Distance2(a, b) <= checked(range.Raw * range.Raw);

        /// <summary>
        /// PNJ à qui parler parmi ceux à portée, ou null. Sous-lot V1.6 : ceux de la zone où l'on est (dehors, ou dans un intérieur :
        /// l'aubergiste, le prêtre, l'habitant). V3.23.16 (essai du 18 décembre 2026 : F parlait à Mâchefer dans sa cage, puis à Gaspard, au
        /// lieu du capitaine que le héros regardait) : plus le plus proche, mais le choix de <see cref="Interlocutors.Choose"/> : un PNJ qui
        /// suit la troupe en dernier quand un autre est à portée (sauf attendu par l'étape de la quête montrée), puis celui que le héros regarde, puis celui que la quête attend, puis le plus
        /// proche.
        /// </summary>
        public Npc? NpcInReach => TalkNow().Npc;

        private Npc? FindNpcInReach(TroopSilence silence)
        {
            if (!(Me is GroundVector p)) return null;
            List<Npc>? near = null;
            foreach (Npc n in HereNpcs)
                if (Within(p, World.NpcPosition(n), Narrative.TalkRange) && !Quiet(n, silence)) (near ??= new List<Npc>()).Add(n);
            if (near is null) return null;
            if (near.Count == 1) return near[0];
            string? followed = FollowedTalkTarget();
            var candidates = new List<InterlocutorCandidate>(near.Count);
            foreach (Npc n in near)
                candidates.Add(new InterlocutorCandidate(n.Id, World.NpcPosition(n), World.NpcWithTroop(n),
                    n.Id == followed ? 0 : World.Narrative?.StepAwaits(n.Id) == true ? 1 : 2));
            string? chosen = Interlocutors.Choose(candidates, p, World.Zone.Engine.View(World.CombatantId).Facing);
            return near.First(n => n.Id == chosen);
        }

        /// <summary>
        /// V3.23.10 (essai en jeu du 15 décembre 2026 : deux Gaspard au feu de camp) : un PNJ qui suit la troupe (Gaspard compagnon actif,
        /// <see cref="WorldSession.CompanionNpcs"/>) est toujours à deux pas : il ne prend la touche F avant le reste (récolte, pêche, portes,
        /// fouille) que s'il a une quête à finir ou une quête principale à donner (<see cref="Narrative.HasQuestBusiness"/>) ; sinon on lui parle
        /// par F quand rien d'autre n'est à portée (<see cref="TroopNpcInReach"/>). Essai du 21 décembre 2026 : jamais quand la troupe se tait
        /// (<see cref="Silence"/>), quête ou non.
        /// </summary>
        private bool Quiet(Npc npc, TroopSilence silence) => World.NpcWithTroop(npc) && (silence != TroopSilence.None || World.Narrative?.HasQuestBusiness(npc.Id) != true);

        /// <summary>
        /// Essai du 21 décembre 2026 (seau plein, un sanglier qui charge : F ouvrait le dialogue de Gaspard) : la touche d'action ne parle
        /// jamais à un PNJ qui suit la troupe en plein combat (un ennemi engagé, ou calme mais tout près : la règle du voyage rapide), le seau
        /// à la main, ou pendant une course héroïque, dans son donjon. Relecture indépendante de la PR #422 : hors du donjon, on lui parle (la
        /// course peut rester lancée des heures ; ce silence sert la touche d'action, ce n'est pas une règle de la course). Un PNJ à son poste
        /// n'est pas concerné.
        /// </summary>
        public TroopSilence Silence => TalkNow().Silence;

        /// <summary>
        /// Relecture indépendante de la PR #422 : pourquoi le PNJ de la troupe, à deux pas et qui a une quête pour le héros, ne répond pas
        /// (« Pas en plein combat : … ») ; null s'il répond, ou s'il n'a rien à dire. La même ligne à l'indication et à la touche.
        /// </summary>
        public string? TroopSilenceText => TalkNow().Why;

        /// <summary>
        /// À qui parle la touche d'action, gardé pour un tick (lu plusieurs fois par image) ; refait si l'histoire ou la troupe change entre
        /// deux ticks, et autour de chaque appui (<see cref="ForgetNearest"/>).
        /// </summary>
        private (TroopSilence Silence, Npc? Npc, Npc? Troop, string? Why) TalkNow()
        {
            long tick = World.Zone.Engine.CurrentTick, revision = World.Narrative?.Revision ?? 0;
            if (ReferenceEquals(_talk.World, World) && _talk.Tick == tick && _talk.Revision == revision && ReferenceEquals(_talk.Troop, World.Companions)) return _talk.Now;
            TroopSilence silence = World.InCombatForTravel ? TroopSilence.Combat : World.CarriesBucket ? TroopSilence.Bucket
                : World.HeroicHere ? TroopSilence.Heroic : TroopSilence.None;
            Npc? troop = FindTroopNpc();
            string? why = silence != TroopSilence.None && troop != null && World.Narrative?.HasQuestBusiness(troop.Id) == true
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, Text(silence switch
                {
                    TroopSilence.Combat => "text.ui.talk.troop.combat",
                    TroopSilence.Bucket => "text.ui.talk.troop.bucket",
                    _ => "text.ui.talk.troop.heroic",
                }), FrenchText.To(Text(troop.Name))) : null;
            var now = (silence, FindNpcInReach(silence), silence == TroopSilence.None ? troop : null, why);
            _talk = (World, tick, revision, World.Companions, now);
            return now;
        }

        private (WorldSession? World, long Tick, long Revision, object? Troop, (TroopSilence Silence, Npc? Npc, Npc? Troop, string? Why) Now) _talk;

        /// <summary>
        /// V3.23.10 : PNJ qui suit la troupe, à portée de parole, à qui F parle quand rien d'autre n'est à portée ; null sinon, ou quand la
        /// troupe se tait (<see cref="Silence"/>).
        /// </summary>
        public Npc? TroopNpcInReach => TalkNow().Troop;

        private Npc? FindTroopNpc() => Me is GroundVector p
            ? HereNpcs.Where(n => World.NpcWithTroop(n) && Within(p, World.NpcPosition(n), Narrative.TalkRange))
                .OrderBy(n => Distance2(p, World.NpcPosition(n))).FirstOrDefault() : null;

        /// <summary>
        /// Essai du 1er décembre 2026 (tutoriel : F passait la porte du moulin au lieu de parler à Odile, à 5 m) : dehors, PNJ que la quête
        /// suivie attend (« parle à… »), à moins de <see cref="QuestTalkNear"/> mais hors de portée de parole ; null sinon, dans un intérieur,
        /// ou une fois l'avis donné pour ce PNJ (relecture indépendante : un second F passe la porte, jamais d'impasse).
        /// </summary>
        public Npc? QuestNpcNearby
        {
            get
            {
                if (!World.InStoryZone || !(Me is GroundVector p) || World.Narrative is null) return null;
                // V3.14.3 : la quête montrée (sans quête suivie aussi) ; son PNJ attendu, lu une seule fois.
                string? awaited = FollowedTalkTarget();
                if (_closerSaidFor != null && _closerSaidFor != awaited) _closerSaidFor = null;
                if (awaited is null) return null;
                Npc? best = null;
                long bestD = long.MaxValue;
                foreach (Npc n in HereNpcs)
                {
                    if (n.Id == _closerSaidFor || n.Id != awaited) continue;
                    if (World.NpcWithTroop(n) && Silence != TroopSilence.None) continue;   // essai du 21 décembre 2026
                    GroundVector at = World.NpcPosition(n);
                    if (!Within(p, at, QuestTalkNear) || Within(p, at, Narrative.TalkRange)) continue;
                    long d = Distance2(p, at);
                    if (d < bestD) (best, bestD) = (n, d);
                }
                return best;
            }
        }

        /// <summary>
        /// Distance (m) sous laquelle un PNJ attendu par la quête suivie prend la touche F avant une porte (essai du 1er décembre 2026).
        /// V3.14.6 : 8 → 11 m ; le moulin, poussé vers la rivière (sa roue dans le courant), a sa porte à 9 m de la place de jour d'Odile :
        /// à portée de la porte (<see cref="DoorRange"/>, 2 m), le personnage en est à 11 m au plus. V3.14.7 : 11 → 12,5 m ; la porte passe
        /// sur la façade sud, (2 ; 5,2), à 10,24 m de la place de jour d'Odile (−8 ; 3) : à portée de la porte, 12,24 m au plus.
        /// </summary>
        public static readonly Fixed QuestTalkNear = Fixed.FromRatio(25, 2);

        /// <summary>PNJ dont l'avis « approche-toi » a déjà été donné (le F suivant passe la porte).</summary>
        private string? _closerSaidFor;

        /// <summary>
        /// Sous-lot V1.6 : PNJ de la zone en cours (ceux de l'histoire dehors, ceux de la pièce dans un intérieur). Sous-lot V2.3.1 : ceux qui
        /// s'y tiennent à cette heure (un PNJ qui change de lieu n'est que dans la zone de son créneau en cours).
        /// </summary>
        private IEnumerable<Npc> HereNpcs => _story.VisitorsOf(HereKey).Concat(TroopNpcsVisiting).Where(World.NpcHere);

        /// <summary>
        /// V3.23.10 (relecture indépendante de la PR #381) : les PNJ qui suivent la troupe (Gaspard compagnon actif) sont là où va la troupe,
        /// même dans un lieu où ils ne passent jamais d'eux-mêmes (un intérieur, un dessous) : ils s'ajoutent aux visiteurs de la zone.
        /// </summary>
        private IEnumerable<Npc> TroopNpcsVisiting => WorldSession.CompanionNpcs.Where(c => _story.HasNpc(c.Npc)).Select(c => _story.Npc(c.Npc))
            .Where(n => World.NpcWithTroop(n) && !_story.VisitorsOf(HereKey).Contains(n));

        /// <summary>Sous-lot V2.3.1 : PNJ qui vivent dans la zone en cours (leurs étals y sont), où qu'ils soient à cette heure.</summary>
        private IEnumerable<Npc> HomeNpcs => _story.NpcsIn(HereKey);

        /// <summary>Sous-lot V2.3.1 : la zone en cours, dans la convention de l'histoire (null : la zone de l'histoire).</summary>
        private string? HereKey => World.InStoryZone ? null : _zone.Id;

        /// <summary>Nœud de récolte prêt le plus proche à portée, ou null.</summary>
        public GatheringNode? NodeInReach => NodeWithin(Workshop.GatherRange);

        /// <summary>
        /// V2.95 (essai joué du 2 décembre 2026, défaut 16 : « F : récolter » affiché, puis « rien à récolter ici ») : nœud de l'invite, à
        /// <see cref="GatherPromptMargin"/> en deçà de la portée de récolte : l'invite ne paraît que si F récoltera encore après un pas de plus
        /// (le monde vérifie la portée au moment de l'appui).
        /// </summary>
        public GatheringNode? NodeForPrompt => NodeWithin(Workshop.GatherRange - GatherPromptMargin);

        /// <summary>V2.95 : marge (0,5 m) entre l'invite de récolte et la portée réelle.</summary>
        public static readonly Fixed GatherPromptMargin = Fixed.FromRatio(1, 2);

        private GatheringNode? NodeWithin(Fixed range) => Me is GroundVector p
            ? _crafting.Nodes.Where(n => World.NodeHere(n) && Within(p, n.Position, range) && World.IsNodeReady(n.Id))   // V3.23.27 : les nœuds de la zone en cours (donjons compris)
                .OrderBy(n => Distance2(p, n.Position)).FirstOrDefault() : null;

        /// <summary>
        /// Interagit avec ce qui est à portée : parle au PNJ le plus proche, sinon récolte le nœud le plus proche. Rend faux s'il n'y a
        /// rien à portée (un message le dit).
        /// </summary>
        public bool Interact()
        {
            ForgetNearest();   // ce que lit l'appui est neuf, et ce qu'il a changé se voit aussitôt
            bool done = Act();
            ForgetNearest();
            return done;
        }

        private bool Act()
        {
            if (World.IsDefeated) return false;
            if (RiftInReach != null) return CloseRift();   // sous-lot V2.5 : la faille du Seuil passe avant tout
            if (ScarInReach != null) return PurifyScar();   // sous-lot V2.6 : puis le cœur d'une cicatrice
            if (AltarInReach != null) return PurifyAltar();   // sous-lot V2.42.1 : puis l'autel d'une terre corrompue
            if (SourceInReach) return ChallengeSource();   // sous-lot V2.42.3 : puis le défi de la source, au cercle des pierres levées
            // V3.24.5 : puis le champ qui brûle (puiser, jeter le seau, faucher) et les épaves de la crue (fouiller), même touche.
            if (FireInReach) return ActOnFire();
            if (WreckInReach != null) return SearchWreck();
            // Revue Codex de la PR #243 (P1) : puis un coffre de la quête de reprise au fort (avant portes et PNJ ; la touche d'action).
            if (ChestInReach != null) return TakeChest();
            // V2.52a : puis un secret de la zone (coffre ou stèle de l'Envers), même touche.
            if (SecretInReach != null) return OpenSecret();
            // V3.19 : puis l'exploration récompensée (trésor, pierre gravée, élément d'une énigme, trace d'une piste) ; V3.21 : un piège à
            // désarmer (mécanisme, levier), le sceau de l'Érance, la pierre de l'Héroïque ; même touche. Essai du 21 décembre 2026 : entre
            // eux, le plus proche (NearestAction), comme l'indication.
            if (NearestAction is ActionTarget near) return near.IsDiscovery ? InteractDiscovery() : InteractDungeon();
            // V3.23 : puis un objectif brisé par le Grand Solitaire, à réparer (palissade, porte, auvent), même touche.
            if (WorldBossDamageInReach != null) return RepairWorldBossDamage();
            // Revue Codex de la PR #209 (P1) : dans un intérieur, la porte à portée passe avant un PNJ plus loin qu'elle (Odile dans la petite
            // salle du moulin est à portée de ses deux portes) : on sort toujours d'une pièce, on parle en s'approchant du PNJ.
            if (DoorFirst)
            {
                // Relecture indépendante de la PR #421 : dehors, la Nuit Rouge, l'avis « approche-toi » d'une quête passe avant la porte, comme dit
                // l'indication (DoorHint) ; une fois, comme plus bas (jamais null que dehors : dans un intérieur, rien ne change).
                if (QuestNpcNearby is Npc awaited)
                {
                    _closerSaidFor = awaited.Id;
                    Say("text.ui.talk.closer", FrenchText.Inside(FrenchText.Of(Text(awaited.Name))));
                    return false;
                }
                return UseDoor();
            }
            // V3.24.2 : le panneau de la chronique du Bourg, sur la place (aucun PNJ plus près : on parle d'abord).
            if (NpcInReach is null && ChronicleBoardInReach) return ReadChronicle();
            // V3.24.6 : l'étal de son échoppe, au marché du Bourg (aucun PNJ plus près : on parle d'abord).
            if (NpcInReach is null && StallHere != null) return OpenStall();
            if (NpcInReach is Npc npc)
            {
                // Sous-lot V1.1 : parler à un marchand ouvre sa boutique (même touche que les autres PNJ). Relecture de la PR #72 : boutique
                // fermée (heure de fermeture), le marchand le dit et reste un PNJ comme les autres (son dialogue de l'histoire).
                // Revue Codex de la PR #135 : un employé d'une boutique (Lucie, Tiphaine, Jeannot) sert au comptoir comme le marchand.
                Merchant? staffShop = World.MerchantOf(npc.Id) is null ? ShopOfStaff(npc) : null;
                if (staffShop != null && World.CanTrade(staffShop.Id) == TradeRefusal.None)
                {
                    bool opened = OpenShop(staffShop.Id);
                    if (opened) _shopStaff = npc.Id;
                    return opened;
                }
                if (World.MerchantOf(npc.Id) is Merchant merchant)
                {
                    TradeRefusal shop = World.CanTrade(merchant.Id);
                    if (shop == TradeRefusal.None) return OpenShop(merchant.Id);
                    // Sous-lot V2.14 : une vraie boutique dit pourquoi elle est fermée et quand elle rouvre.
                    if (shop == TradeRefusal.Closed && ClosedText(merchant.Id) is string closed) Say("text.v214.shop.closed", closed);
                    else if (shop == TradeRefusal.Closed) Say("text.ui.trade.closed");
                    if (shop == TradeRefusal.RankTooLow) Say("text.ui.trade.ranktoolow");   // sous-lot V1.7 : la réserve de la guilde
                    if (shop == TradeRefusal.Shunned) Say("text.ui.trade.shunned");   // sous-lot V2.7 : haï de sa faction
                }
                // Sous-lot V1.7 : parler à la maîtresse de guilde ouvre son tableau (inscription, contrats, épreuve).
                if (IsGuildmistress(npc.Id)) return OpenGuild();
                if (IsArenaMaster(npc.Id)) return OpenArena();   // V3.22 : le maître de l'arène ouvre ses épreuves
                return TalkTo(npc);
            }
            // Pêche et carnet : à un poste de pêche, la même touche lance la ligne, puis ferre. Relecture indépendante de la PR #181 : loin du
            // poste, la ligne est ramenée (avec un message), puis la touche sert au reste (récolte, comptoir, portes).
            if (World.CastSpot != null)
            {
                if (World.CastInReach) return StrikeLine();
                CancelLine();
            }
            // V3.23 : au juge du concours du lac, après la fin, la touche demande le prix.
            if (World.InStoryZone && World.NearContestJudge && World.FishingContestNow is FishingContestView contest && contest.Over && !contest.Claimed && contest.BestCm > 0)
                return ClaimFishingContest();
            // V3.23.10 : à la table du juge, le jour du concours, sans prix à demander : il dit où en est le concours.
            if (JudgeNote() is string judge)
            {
                SayText(judge);
                return false;
            }
            if (FishingSpotInReach is FishingSpot spot && NodeInReach is null) return CastLine(spot);
            if (NodeInReach is GatheringNode node)
            {
                CraftRefusal refusal = World.Gather(node.Id, out CraftEvent? done);
                if (done != null) Crafted(done);
                else Refused(refusal);
                return refusal == CraftRefusal.None;
            }
            // Sous-lot V2.14 : au comptoir d'une boutique (son intérieur), le patron ou le commis sert ; fermée, la boutique dit pourquoi.
            if (CounterInReach is Merchant counter)
            {
                TradeRefusal shop = World.CanTrade(counter.Id);
                if (shop == TradeRefusal.None) return OpenShop(counter.Id);
                if (shop == TradeRefusal.Closed && ClosedText(counter.Id) is string closed) Say("text.v214.shop.closed", closed);
                else Refused(shop);
                return false;
            }
            // Essai du 1er décembre 2026 : une quête attend qu'on parle à un PNJ tout proche : F le dit au lieu de passer une porte ou de dire
            // « personne ici ».
            if (DoorInReach != null && QuestNpcNearby is Npc wanted)
            {
                _closerSaidFor = wanted.Id;
                Say("text.ui.talk.closer", FrenchText.Inside(FrenchText.Of(Text(wanted.Name))));   // V2.95 : « d'Odile » ; V2.99 : « d'Odile, la meunière, »
                return false;
            }
            if (DoorInReach != null) return UseDoor();
            // Revue Codex de la PR #99 : la nuit, à l'étal d'un marchand fermé qui est rentré devant sa porte (hors de portée), la boutique dit
            // qu'elle est fermée et où il est, au lieu de « rien ici ».
            if (ClosedStallInReach is Npc keeper)
            {
                Say("text.ui.trade.closed_home", Text(keeper.Name));
                return false;
            }
            // Sous-lot V2.3 : de jour, à l'étal d'un marchand parti ailleurs (son emploi du temps : la taverne, le repas…), la boutique dit où
            // il est (on lui achète là-bas).
            // Relecture indépendante de la PR #103 : seulement une boutique ouverte ; sinon la vraie raison (rang, pas encore ouverte).
            if (AwayStallInReach is Npc away && World.NpcActivity(away) is string activity && World.MerchantOf(away.Id) is Merchant awayShop)
            {
                TradeRefusal status = World.TradeStatus(awayShop.Id);
                if (status == TradeRefusal.None) Say("text.ui.trade.away", Text(away.Name), Text(ActivityText(activity)));
                else if (status == TradeRefusal.RankTooLow) Say("text.ui.trade.ranktoolow");
                else Say("text.ui.trade.notyetopen");
                return false;
            }
            // Essai du 1er décembre 2026 : « personne à qui parler » à 5 m d'Odile ; la quête suivie l'attend : on dit de s'approcher.
            if (QuestNpcNearby is Npc waiting)
            {
                Say("text.ui.talk.closer", FrenchText.Inside(FrenchText.Of(Text(waiting.Name))));
                return false;
            }
            // V3.19 : rien à portée : on fouille les environs (un trésor caché tout près se montre) ; une carte au trésor de cette zone dans le
            // sac, on creuse.
            bool found = SearchOrDig(out bool tried);
            if (tried) return found;
            // V3.23.10 : rien d'autre à portée : F parle au PNJ qui suit la troupe (Gaspard compagnon), s'il est à deux pas.
            if (TroopNpcInReach is Npc buddy) return TalkTo(buddy);
            // Relecture indépendante de la PR #422 : il est là, une quête l'attend, mais il se tait : dire pourquoi.
            if (TroopSilenceText is string why)
            {
                SayText(why);
                return false;
            }
            Say("text.ui.nothing_here");
            return false;
        }

        /// <summary>Ouvre le dialogue de l'histoire de <paramref name="npc"/> (à portée) ; un refus se dit.</summary>
        private bool TalkTo(Npc npc)
        {
            DialogueRefusal refusal = World.Talk(npc.Id, out _);
            // Relecture de la PR #76 : un PNJ sans rien à dire, mais à qui l'on vient de parler ou de livrer pour une quête : l'objectif
            // rempli s'annonce (au tick suivant), pas « rien à dire ».
            if (refusal == DialogueRefusal.NothingToSay && World.Narrative?.LastTalkFilled > 0) return true;
            if (refusal == DialogueRefusal.NothingToSay) Say("text.ui.nothing_to_say", Text(npc.Name));
            if (refusal == DialogueRefusal.Shunned) Say("text.ui.shunned", Text(npc.Name));   // sous-lot V2.7 : la garde ne lui parle plus
            if (refusal == DialogueRefusal.None && World.Narrative?.LastTalkCold == true) Say("text.ui.shunned.story", Text(npc.Name));   // mais l'histoire continue
            return refusal == DialogueRefusal.None;
        }

        /// <summary>
        /// V3.14.3 (essai joué du 10 décembre 2026 : « F : commercer avec Renart », mais F ouvrait son dialogue, son étal étant fermé avant son
        /// aveu) : la touche F ouvre-t-elle la boutique de <paramref name="npc"/> (marchand ou employé, boutique ouverte), comme le fait
        /// <see cref="Interact"/> ? Faux : elle ouvre son dialogue (ou le tableau de la guilde, pour la maîtresse).
        /// </summary>
        public bool OpensShop(Npc npc)
        {
            if (npc is null) return false;
            Merchant? staffShop = World.MerchantOf(npc.Id) is null ? ShopOfStaff(npc) : null;
            if (staffShop != null) return World.CanTrade(staffShop.Id) == TradeRefusal.None;
            return World.MerchantOf(npc.Id) is Merchant merchant && World.CanTrade(merchant.Id) == TradeRefusal.None;
        }

        /// <summary>V3.14.3 : la quête montrée (<see cref="Followed"/>) attend qu'on parle à <paramref name="npc"/> (l'invite de la touche F le rappelle).</summary>
        public bool AwaitsTalk(Npc npc) => npc != null && FollowedAwaitsTalk(npc.Id);

        /// <summary>
        /// V3.14.3 (essai joué du 10 décembre 2026, chapitre 2) : l'étape en cours de la quête montrée sous la petite carte (<see cref="Followed"/> :
        /// la quête suivie, sinon la première principale en cours) demande de parler à <paramref name="npc"/>. Une quête principale finie qui en
        /// commence une autre (Gaspard et le bourg d'Aube) ne laisse aucune quête suivie : la suivante est montrée, et compte ici.
        /// </summary>
        private bool FollowedAwaitsTalk(string npc) => npc != null && npc == FollowedTalkTarget();

        /// <summary>V3.26.1 : PNJ utile à l'étape de la quête montrée (parler, livrer, apprendre, ouvrir un passage), ou null : son nom reste affiché quand l'interface s'efface.</summary>
        public string? AwaitedNpc =>
            World.Narrative is { } story && Followed is JournalEntry q && !q.Done && story.CurrentStep(q.Id) is QuestStep step ? NpcOf(step)?.Id : null;

        /// <summary>V3.14.3 : PNJ à qui l'étape en cours de la quête montrée demande de parler, ou null (lu une fois par appel, pas par PNJ).</summary>
        private string? FollowedTalkTarget() =>
            World.Narrative is { } story && Followed is JournalEntry q && !q.Done && !q.ChoosingReward
            && story.CurrentStep(q.Id) is { Objective: { Kind: ObjectiveKind.Talk } o } ? o.Id : null;

        /// <summary>
        /// Revue Codex de la PR #135 : boutique dont <paramref name="npc"/> est un employé : un PNJ qui ne tient pas de boutique lui-même et
        /// vit dans l'intérieur d'une boutique (Lucie à l'épicerie, Tiphaine à l'herboristerie, Jeannot à la mercerie) ; null sinon.
        /// </summary>
        public Merchant? ShopOfStaff(Npc npc) =>
            npc?.Zone is string zone && World.Market is EdS.World.Market market && World.MerchantOf(npc.Id) is null
                ? market.Book.Merchants.FirstOrDefault(m => m.Shop?.Zone == zone)
                : null;

        /// <summary>Revue Codex de la PR #135 : employé qui a ouvert la boutique (le bouton « Parler » lui parle), ou null.</summary>
        private string? _shopStaff;

        /// <summary>Sous-lot V2.14 : boutique dont le comptoir (dans cet intérieur) est à portée, ou null.</summary>
        public Merchant? CounterInReach => Me is GroundVector p && World.Market is EdS.World.Market market
            ? market.Book.Merchants.Where(m => m.Shop?.Zone == _zone.Id && Within(p, m.Shop!.Counter, Narrative.TalkRange))
                .OrderBy(m => Distance2(p, m.Shop!.Counter)).FirstOrDefault()
            : null;

        /// <summary>
        /// Sous-lot V2.1 (revue Codex de la PR #99) : marchand dont l'étal (sa place de l'histoire) est à portée alors que lui n'y est pas (la
        /// nuit, devant sa porte) et que sa boutique est fermée à cette heure ; null sinon.
        /// </summary>
        public Npc? ClosedStallInReach => Me is GroundVector p
            ? HomeNpcs.Where(n => Within(p, n.Position, Narrative.TalkRange) && !(World.NpcHere(n) && Within(p, World.NpcPosition(n), Narrative.TalkRange))
                    && World.MerchantOf(n.Id) is Merchant m && World.CanTrade(m.Id) == TradeRefusal.Closed)
                .OrderBy(n => Distance2(p, n.Position)).FirstOrDefault()
            : null;

        /// <summary>
        /// Sous-lot V2.3 : marchand dont l'étal est à portée alors que lui est vraiment ailleurs (hors de portée) d'après son emploi du temps,
        /// et dont la boutique n'est pas fermée à cette heure (fermée : <see cref="ClosedStallInReach"/>) ; null sinon.
        /// </summary>
        public Npc? AwayStallInReach => Me is GroundVector p
            ? HomeNpcs.Where(n => Within(p, n.Position, Narrative.TalkRange) && !(World.NpcHere(n) && Within(p, World.NpcPosition(n), Narrative.TalkRange))
                    && World.NpcActivity(n) != null && !World.AwaitsRebuild(n.Id)   // V2.43.2b : pas d'étal pour un lieu pas encore reconstruit
                    && World.MerchantOf(n.Id) is Merchant m && World.TradeStatus(m.Id) != TradeRefusal.Closed)
                .OrderBy(n => Distance2(p, n.Position)).FirstOrDefault()
            : null;

        /// <summary>Sous-lot V2.3 : clé du texte d'une activité de l'emploi du temps (« au fournil », « à la taverne »…).</summary>
        public static string ActivityText(string activity) => StoryValidator.ActivityTextPrefix + activity;

        /// <summary>
        /// Sous-lot V2.3 : ce que fait le PNJ <paramref name="npc"/> à cette heure, en mots (« au fournil ») ; null s'il n'a pas d'emploi du
        /// temps. Pour l'étiquette au-dessus de lui.
        /// </summary>
        public string? ActivityOf(string npc) =>
            World.Narrative is { } story && story.Book.HasNpc(npc) && World.NpcActivity(story.Book.Npc(npc)) is string activity ? Text(ActivityText(activity)) : null;

        // --- Portes (intérieurs) ----------------------------------------------------------------------------------------

        /// <summary>
        /// Intérieurs (choix de Damien du 28 octobre 2026 : « on fait la façon 1 ») : porte de la zone à <see cref="DoorRange"/> du personnage
        /// vivant (la plus proche), ou null.
        /// </summary>
        public Door? DoorInReach => Me is GroundVector p && !World.IsDefeated
            ? VisibleDoors.Where(d => Within(p, d.Position, DoorRange)).OrderBy(d => Distance2(p, d.Position)).ThenBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault()
            : null;

        /// <summary>
        /// Revue Codex de la PR #209 (P1) : dans un intérieur, une porte à portée plus proche que le PNJ à portée (ou sans PNJ à portée) passe
        /// avant lui (touche F, action tactile, indication à l'écran). Dehors, l'ordre d'avant ne change pas.
        /// </summary>
        /// <remarks>
        /// Relecture indépendante de la PR #421 : dehors, une exception : la Nuit Rouge, un PNJ rentré derrière sa porte
        /// (<see cref="WorldSession.NpcBehindDoor"/>), à deux pas d'une porte d'intérieur, prenait la touche presque partout devant elle (l'auberge,
        /// seule ouverte cette nuit-là). Une porte à portée qui se passe (<see cref="DoorPassable"/>) et au moins aussi proche que lui passe avant.
        /// </remarks>
        public bool DoorFirst
        {
            get
            {
                if (!(Me is GroundVector p) || !(DoorInReach is Door door)) return false;
                Npc? npc = NpcInReach;
                if (!World.InStoryZone) return npc is null || Distance2(p, door.Position) < Distance2(p, World.NpcPosition(npc));
                return npc != null && World.NpcBehindDoor(npc) && DoorPassable(door) && Distance2(p, door.Position) <= Distance2(p, World.NpcPosition(npc));
            }
        }

        /// <summary>
        /// La porte à portée se passe : personnage vivant, aucun ennemi vivant à moins de <see cref="RestSafety"/> (on ne fuit pas un combat
        /// par une porte, même règle que la halte), aucun dialogue ouvert.
        /// </summary>
        /// <summary>
        /// Relecture indépendante de la PR #226 : l'indication à l'écran devant la porte à portée : « porte fermée » pour la porte d'un lieu pas
        /// encore reconstruit, « passer la porte » sinon (null : pas de porte à portée).
        /// </summary>
        public string? DoorHint => DoorInReach is not Door door ? null
            : QuestNpcNearby is Npc wanted ? string.Format(Text("text.ui.talk.closer_hint"), FrenchText.Inside(FrenchText.Of(Text(wanted.Name))))   // essai du 1er décembre 2026
            : string.Format(Text(World.LockedDoor(door.Id) != null ? "text.ui.v321.door_locked_hint"
                : World.DoorAwaitsRebuild(door.Id) ? "text.ui.rebuild.door_closed_hint"
                : World.DoorAwaitsHome(door.Id) ? "text.ui.home.door_closed_hint" : WaterHintKey(World.DoorWaterPass(door.Id), door.Kind)), door.Name,
                Seconds(door.Water?.DiveMs ?? 0), Seconds(World.BreathMs));

        /// <summary>
        /// V2.50.1 : clé de l'indication devant une porte, selon son eau (à sec : « passer la porte »). V3.14.5 (essai complet du 10 décembre
        /// 2026, défaut 15) : à sec, selon le genre de la porte (« passer la faille », « prendre l'escalier », « descendre le puits »,
        /// « passer la trappe »).
        /// </summary>
        public static string WaterHintKey(WaterPass pass, DoorKind kind = DoorKind.Door) => pass switch
        {
            WaterPass.Dive => "text.ui.tide.dive_hint",
            WaterPass.Drowned => "text.ui.tide.drowned_hint",
            WaterPass.NoBreath => "text.ui.tide.no_breath_hint",
            _ => kind switch
            {
                DoorKind.Rift => "text.ui.door_hint.faille",
                DoorKind.Stairs => "text.ui.door_hint.escalier",
                DoorKind.Shaft => "text.ui.door_hint.puits",
                DoorKind.Hatch => "text.ui.door_hint.trappe",
                _ => "text.ui.door_hint",
            },
        };

        /// <summary>V2.50.1 : secondes entières d'une durée en millisecondes (arrondi à l'inférieur).</summary>
        private static long Seconds(long ms) => ms / 1000;

        /// <summary>
        /// V2.50.1 (grottes noyées du lac) : la marée, en mots (« Marée basse : elle monte dans 1 h 20 »), dans une zone qui a une porte
        /// d'eau ; null ailleurs. Quand le lac est gelé, la marée reste basse.
        /// </summary>
        public string? TideHint
        {
            get
            {
                if (!_zone.Doors.Any(d => d.Water != null)) return null;
                bool low = World.Tide == TideLevel.Low;
                if (!(World.TideTurnsIn is int minutes)) return Text("text.ui.tide.frozen");
                return string.Format(Text(low ? "text.ui.tide.low" : "text.ui.tide.high"), minutes / 60, (minutes % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// V3.23.14 (relecture indépendante de la PR #386) : la porte <paramref name="door"/> n'est fermée par rien qui ne dépende pas du moment
        /// (rang de la guilde, énigme, lieu pas reconstruit, maison pas achetée, passage noyé sans souffle) : les refus de <see cref="UseDoor"/>
        /// avant tout passage. Les conditions du moment (combat, dialogue) n'y entrent pas.
        /// </summary>
        public bool DoorPassable(Door door)
        {
            if (door is null) throw new ArgumentNullException(nameof(door));
            if (World.DoorNeedsRank(door.Id) != null || World.LockedDoor(door.Id) != null || World.DoorAwaitsRebuild(door.Id) || World.DoorAwaitsHome(door.Id)) return false;
            WaterPass water = World.DoorWaterPass(door.Id);
            return water != WaterPass.Drowned && water != WaterPass.NoBreath;
        }

        public bool CanUseDoor => DoorInReach != null && Dialogue is null && !MustContinue
            && !CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, RestSafety).Any();

        /// <summary>
        /// Passe la porte à portée : la partie est sauvegardée dans la zone où elle mène, puis une session de cette zone s'ouvre, le personnage
        /// arrivant à la porte qui ramène ici (PV pleins ; niveau, équipement et talents pris en compte, comme à une halte). Rend faux, sans
        /// rien changer, si la porte ne se passe pas (<see cref="CanUseDoor"/> ; un message dit pourquoi) ou si la sauvegarde échoue (disque
        /// plein : le motif s'affiche).
        /// </summary>
        public bool UseDoor()
        {
            if (!(DoorInReach is Door door)) return false;
            if (!CanUseDoor)
            {
                Say("text.ui.door_blocked");
                return false;
            }
            // Sous-lot V1.7 : une porte gardée par un rang de la guilde (les archives de la guilde au rang F).
            if (World.DoorNeedsRank(door.Id) is string rank)
            {
                Say("text.ui.guild.door_rank", RankName(rank));
                return false;
            }
            // V3.21 : une porte fermée par une énigme (raccourci, salle secrète) reste fermée tant qu'elle n'est pas résolue.
            if (World.LockedDoor(door.Id) is DoorLock locked)
            {
                Say(locked.Text);
                return false;
            }
            // V2.43.4 : la porte de l'intérieur d'un lieu pas encore reconstruit reste fermée.
            if (World.DoorAwaitsRebuild(door.Id))
            {
                Say("text.ui.rebuild.door_closed");
                return false;
            }
            // V2.53.2 : la porte de la maison du joueur reste fermée tant qu'elle n'est pas achetée.
            if (World.DoorAwaitsHome(door.Id))
            {
                Say("text.ui.home.door_closed");
                return false;
            }
            // V2.50.1 (grottes noyées du lac) : un passage noyé à cette marée se passe en plongée si le souffle suffit ; sinon il est refusé
            // avant de plonger, sans rien changer (option recommandée à Damien : ni perte de PV ni défaite).
            WaterPass water = World.DoorWaterPass(door.Id);
            if (water == WaterPass.Drowned)
            {
                Say("text.ui.tide.drowned", door.Name);
                return false;
            }
            if (water == WaterPass.NoBreath)
            {
                Say("text.ui.tide.no_breath", Seconds(door.Water!.DiveMs!.Value), Seconds(World.BreathMs));
                return false;
            }
            // Sous-lot V1.9.6 : la sortie d'une scène la quitte (texte du retour si elle est finie).
            if (InScene) return LeaveScene();
            if (!Pass(door)) return false;
            if (water == WaterPass.Dive)
            {
                Dives++;   // V2.54 : la plongée s'entend
                Say("text.ui.tide.dove", Seconds(door.Water!.DiveMs!.Value));
            }
            return true;
        }

        /// <summary>V2.54 (passe son) : passages noyés franchis en plongée depuis le début de la session (affichage seulement ; non sauvegardé).</summary>
        public int Dives { get; private set; }

        /// <summary>Portes qui se montrent et se passent à pied : toutes, sauf celles qui mènent à une scène (sous-lot V1.9.6).</summary>
        private IEnumerable<Door> VisibleDoors => _zone.Doors.Where(d => _story.SceneIn(d.To) is null
            && !(IsSecretDoor(d) && World.LockedDoor(d.Id) != null));   // V3.21 : une porte secrète fermée par une énigme ne se voit ni ne se passe

        /// <summary>
        /// Passe <paramref name="door"/> (sans contrôle de portée) : la partie est sauvegardée dans la zone où elle mène, puis une session de
        /// cette zone s'ouvre à la porte qui ramène ici. Faux, sans rien changer, si la sauvegarde échoue.
        /// </summary>
        private bool Pass(Door door)
        {
            string from = _zone.Id;
            ZoneDefinition target = _zones.First(z => z.Id == door.To);
            WorldSave here = World.Save();
            var moved = new WorldSave(target.Id, here.WorldTick, here.Sessions, here.Consumed, here.Character, sectors: here.Sectors);
            Door arrival = target.DoorOf(door.ToDoor)!;
            // Relecture indépendante : la session d'arrivée est construite avant d'écrire quoi que ce soit ; puis la sauvegarde ; l'aventure ne
            // change qu'une fois les deux réussies.
            WorldSession next = Build(moved, target, null, arrival.Id);
            // Sous-lot V2.28 : la reprise (défaite, fin de session, relance du jeu) se fait au point sûr de la zone d'arrivée le plus proche de
            // la porte (WorldSession.LastSafePoint), écrit dans la sauvegarde.
            moved = moved.WithResume(next.Resume);
            try
            {
                Write(moved);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                Say("text.ui.save_failed", e.Message);
                return false;
            }
            _zone = target;
            Commit(next);
            // Sous-lot V1.9.6 : entrer dans une scène ou en sortir ne s'annonce pas comme une porte.
            if (_story.SceneIn(target.Id) is null && _story.SceneIn(from) is null) Say("text.ui.door_entered", target.Name);
            AnnounceLearned();
            return true;
        }

        /// <summary>
        /// V3.13 (défaut 1 de l'essai joué du 9 décembre 2026, soir : 12,8 s d'écran de chargement au voyage qui suit la pose de la ferrure) :
        /// un passage de la zone est ouvert au registre du monde mais son obstacle est encore dans l'espace de la session (il ne disparaît
        /// qu'à la session suivante : halte, voyage, reprise) : la carte suivante change, son sol et son herbe sont à préparer d'avance
        /// (<see cref="HaltMap"/>).
        /// </summary>
        public bool PassageAwaitsHalt => PassagesAwaitingHalt.Count > 0;

        /// <summary>
        /// V3.13 : passages de <see cref="PassageAwaitsHalt"/>, dans l'ordre de la zone (revue Codex de la PR #343, 2e tour : la préparation se
        /// refait quand un autre passage s'ouvre dans la même session). Vide dans une pièce ou une scène (comme <see cref="HaltMap"/>).
        /// </summary>
        public IReadOnlyList<string> PassagesAwaitingHalt =>
            _zone.Indoor || _story.SceneIn(_zone.Id) is not null   // relecture indépendante : comme HaltMap (rien à préparer sinon)
            // Revue Codex de la PR #343 (P2) : l'aire entière (un passage ouvert loin du secteur simulé change aussi la carte), sinon l'espace
            // de la session.
            || !((World.AreaSpace ?? World.Zone.Setup.Space) is CombatSpace space)
                ? Array.Empty<string>()
                : _zone.Passages.Where(p => World.IsPassageOpen(p.Id) && space.Obstacles.Any(o => o.Id == p.Obstacle)).Select(p => p.Id).ToList();

        /// <summary>
        /// V3.13 (relecture indépendante) : place (mètres) du dernier point sûr, où la session suivante s'ouvrira (les cases du sol de la
        /// halte préparée s'y font) ; null sans point sûr connu.
        /// </summary>
        public (double X, double Z)? HaltPoint() =>
            _zone.SafePoints.FirstOrDefault(s => s.Id == World.LastSafePoint) is SafePoint sp ? (Meters(sp.Position.X), Meters(sp.Position.Z)) : null;

        /// <summary>
        /// V3.13 : carte de la prochaine session dans cette zone, ouverte au dernier point sûr (comme une halte ou une reprise : passages ouverts
        /// pris en compte), telle que <see cref="Map"/> la donnera, pour préparer son sol pendant qu'on joue encore. Null dans une scène ou une
        /// pièce. Rien ne change dans l'aventure (comme <see cref="ArrivalMap"/>) ; une halte ailleurs ne fait que manquer la préparation.
        /// </summary>
        public AdventureMap? HaltMap()
        {
            if (_story.SceneIn(_zone.Id) is not null || _zone.Indoor) return null;
            WorldSave save = World.Save();
            (string? at, GroundVector? place) = WorldSession.SafeArrival(save, _zone, _progression, World.LastSafePoint, ZoneId, _arrivalRings, ClosedAt(save, _zone));
            return PreviewMap(_zone, Build(save, _zone, at, null, place));
        }

        /// <summary>
        /// Carte d'une session construite à part (<paramref name="next"/>, dans <paramref name="zone"/>), sans rien garder dans l'aventure :
        /// saisons, instant civil et lieux reconstruits comme <see cref="Commit"/> ; seule la carte d'une copie de l'aventure est lue.
        /// </summary>
        private AdventureMap PreviewMap(ZoneDefinition zone, WorldSession next)
        {
            UseBooks(next);
            if (CivilTimeFor() is long civil) next.SetCivilTime(civil);
            var preview = (AdventureSession)MemberwiseClone();
            preview._zone = zone;
            preview.World = next;
            preview._map = null;
            preview._mapSession = -1;
            preview._mapSpace = null;
            preview._mapSector = null;
            preview._regionMap = null;
            preview._regionSession = -1;
            preview._regionSpace = null;
            return preview.Map;
        }

        /// <summary>
        /// V3.05 (3e partie) : carte de la zone derrière la porte <paramref name="doorId"/> de la zone en cours, telle que <see cref="Map"/> la
        /// donnera une fois la porte passée (fenêtre du secteur d'arrivée comprise), pour préparer son sol pendant que le personnage
        /// s'approche. Null pour une porte inconnue, une scène, ou une zone à l'abri (pièce, dessous : pas de sol à préparer). Rien ne
        /// change dans l'aventure : la session d'arrivée est construite à part (comme <see cref="Pass"/> le fait avant d'écrire), sur la
        /// partie telle qu'elle est maintenant, puis oubliée ; la porte passée plus tard refait la sienne. Une carte un peu différente à
        /// l'arrivée (le monde a avancé) ne fait que manquer le sol préparé (clé de la carte).
        /// </summary>
        public AdventureMap? ArrivalMap(string doorId)
        {
            if (doorId is null) throw new ArgumentNullException(nameof(doorId));
            if (!DoorPrepares(doorId)) return null;
            Door door = _zone.DoorOf(doorId)!;
            ZoneDefinition target = _zones.First(z => z.Id == door.To);
            Door arrival = target.DoorOf(door.ToDoor)!;
            WorldSave here = World.Save();
            var moved = new WorldSave(target.Id, here.WorldTick, here.Sessions, here.Consumed, here.Character, sectors: here.Sectors);
            WorldSession next = Build(moved, target, null, arrival.Id);
            // Relecture indépendante de la PR #324 : comme Commit (saisons et instant civil : le lac gelé change la carte ; lieux
            // reconstruits), sans rien garder dans l'aventure ; les boss du monde ne touchent pas la carte. V3.13 : PreviewMap.
            return PreviewMap(target, next);
        }

        /// <summary>
        /// V3.14.2 (essai joué du 10 décembre 2026) : <see cref="ArrivalMap"/> donnerait-elle une carte pour <paramref name="doorId"/>, sans
        /// la construire ? Faux pour une porte inconnue, une scène (ici ou derrière), une pièce ou une porte d'arrivée absente : la porte de
        /// la forge et celle de l'intérieur du moulin, à 14 et 16 m de la place du village, n'ont rien à préparer.
        /// </summary>
        public bool DoorPrepares(string doorId)
        {
            if (doorId is null) throw new ArgumentNullException(nameof(doorId));
            Door? door = _zone.DoorOf(doorId);
            if (door is null || _story.SceneIn(door.To) is not null || _story.SceneIn(_zone.Id) is not null) return false;
            ZoneDefinition? target = _zones.FirstOrDefault(z => z.Id == door.To);
            // V3.05 (8e partie) : un dessous aussi (son décor se construit caché pendant l'approche) ; pas une pièce.
            return target is not null && !target.Indoor && target.DoorOf(door.ToDoor) is not null;
        }

        /// <summary>
        /// V3.05 (8e partie) (relecture indépendante de la PR #329) : place (mètres) de la porte d'arrivée derrière la porte
        /// <paramref name="doorId"/> de la zone en cours, là où le personnage paraîtra (les cases du sol d'un décor préparé s'y font) ;
        /// null sans porte ou sans arrivée.
        /// </summary>
        public (double X, double Z)? ArrivalPoint(string doorId)
        {
            if (doorId is null) throw new ArgumentNullException(nameof(doorId));
            Door? door = _zone.DoorOf(doorId);
            ZoneDefinition? target = door is null ? null : _zones.FirstOrDefault(z => z.Id == door.To);
            Door? arrival = door is null ? null : target?.DoorOf(door.ToDoor);
            return arrival is null ? null : (Meters(arrival.Position.X), Meters(arrival.Position.Z));
        }

        // --- Scènes jouées (sous-lot V1.9.6) ------------------------------------------------------------------------------

        /// <summary>
        /// Scène à jouer (le souvenir de la Rupture, après la meute), quand on est dehors ; null sinon. L'interface la propose : la jouer
        /// (<see cref="EnterScene"/>) ou la passer (<see cref="SkipScene"/> : le texte de repli s'affiche).
        /// </summary>
        public Scene? PendingScene => World.InStoryZone ? World.PendingScene : null;

        /// <summary>Scène qu'on joue en ce moment (la zone en cours est la sienne), ou null.</summary>
        public Scene? CurrentScene => _story.SceneIn(_zone.Id);

        public bool InScene => CurrentScene != null;

        /// <summary>
        /// V2.86 (essai du 1er décembre 2026 : au réveil, aide, créateur, bulle d'étape et quête suivie se superposaient, le texte du réveil
        /// deux fois) : la bulle d'étape de l'ouverture est à l'écran ; le HUD cache alors l'aide et la quête suivie qui la répète.
        /// </summary>
        public bool OpeningStepShown => Dialogue is null && !InScene && World.Narrative?.CurrentStep(StoryConversions.Opening) != null;

        /// <summary>Nom à l'écran du personnage pendant la scène (« Galeran »), ou null hors d'une scène.</summary>
        public string? SceneActor => CurrentScene is Scene s ? Text(s.Actor) : null;

        /// <summary>La scène en cours est finie (son fait de fin appris : le chef de la scène vaincu) : l'interface peut la quitter (<see cref="LeaveScene"/>).</summary>
        public bool SceneFinished => CurrentScene is Scene s && World.Narrative?.Knows(s.End) == true;

        /// <summary>
        /// Entre dans la scène à jouer : comme une porte (sauvegarde dans la zone de la scène, PV pleins), sans être à côté. Refusé, sans rien
        /// changer, s'il n'y a pas de scène à jouer, pendant un dialogue, après une défaite ou avec un ennemi vivant à moins de
        /// <see cref="RestSafety"/> (message « porte bloquée »).
        /// </summary>
        public bool EnterScene()
        {
            if (!(PendingScene is Scene scene)) return false;
            if (World.IsDefeated || Dialogue != null || MustContinue || CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, RestSafety).Any())
            {
                Say("text.ui.door_blocked");
                return false;
            }
            Door door = _zone.Doors.First(d => d.To == scene.Zone);
            return Pass(door);
        }

        /// <summary>
        /// Passe la scène à jouer, dehors ou pendant qu'on la joue : son fait de fin est appris (comme jouée), son texte de repli s'affiche ;
        /// pendant la scène, on la quitte aussitôt. Faux s'il n'y a rien à passer.
        /// </summary>
        public bool SkipScene()
        {
            Scene? scene = CurrentScene ?? PendingScene;
            if (scene is null || World.Narrative is null || World.Narrative.Knows(scene.End)) return false;
            // Revue Codex de la PR #94 : pendant la scène, on en sort d'abord ; si la sortie échoue (sauvegarde impossible), rien n'a changé
            // et l'on peut réessayer. Le fait de fin est appris ensuite, dehors (sauvegardé par la sauvegarde automatique suivante).
            if (InScene && !LeaveScene(quiet: true)) return false;
            if (!World.SkipScene(scene.Id)) return false;
            _dirty = true;
            Say("text.ui.discovered", Text(scene.Text));
            return true;
        }

        /// <summary>
        /// Quitte la scène en cours par sa sortie (même pendant un combat : le souvenir s'arrête), vers l'endroit d'où l'on y est entré ; le
        /// texte du retour s'affiche si elle est finie (sinon elle reste à jouer). Faux hors d'une scène ou si la sauvegarde échoue.
        /// </summary>
        public bool LeaveScene() => LeaveScene(quiet: false);

        private bool LeaveScene(bool quiet)
        {
            if (!(CurrentScene is Scene scene)) return false;
            bool done = World.Narrative?.Knows(scene.End) == true;
            Door exit = _zone.Doors.First(d => d.To == ZoneId);
            if (!Pass(exit)) return false;
            if (done && !quiet) Say("text.ui.discovered", Text(scene.Back));
            return true;
        }

        /// <summary>Intérieurs : la zone en cours est un intérieur.</summary>
        public bool Indoors => _zone.Indoor;

        /// <summary>Chantier V2.46 : la zone en cours est un dessous (grotte, mine…), jamais un intérieur.</summary>
        public bool Underground => _zone.Underground;

        /// <summary>
        /// Chantier V2.46 : la zone en cours est à l'abri (intérieur ou dessous) : ni pluie, ni neige, ni glace à l'affichage (la pluie restait
        /// affichée dans un dessous, noté au V2.45.2).
        /// </summary>
        public bool Sheltered => _zone.Sheltered;

        /// <summary>Sous-lot V2.53 : l'écran de chargement peint du lieu où est le personnage (le village à défaut). Affichage seulement.</summary>
        public LoadingScreen LoadingHere() =>
            // Sous-lot F6 : pendant une fête d'Orsédia (dehors, dans la zone de l'histoire), l'image d'ambiance de la fête et son accroche.
            !Indoors && World.InStoryZone && World.FeastNow is EdS.Data.Feasts.Feast feast ? LoadingScreens.ForFeast(feast.Number, feast.Motto) : LoadingScreens.For(_zone, Me);

        /// <summary>Intérieurs : identifiant de la zone en cours (« zone.vallons », « zone.auberge »).</summary>
        public string CurrentZone => _zone.Id;

        /// <summary>Intérieurs : portes de la zone en cours (nom de ce qu'il y a derrière), pour les montrer.</summary>
        public IReadOnlyList<WorldMarker> Doors() => VisibleDoors.Where(d => !SecretHidden(d)).Select(d => new WorldMarker(d.Id, d.Name, d.Position)).ToList();

        /// <summary>V2.99 : distance (m) en deçà de laquelle une porte du même nom qu'un atelier porte seule l'étiquette (défaut 16).</summary>
        public const double NamedDoorReach = 15.0;

        /// <summary>
        /// V2.99 (défaut 16 de l'essai du 3 décembre 2026 : deux « MOULIN » côte à côte) : une porte de <paramref name="doors"/> porte-t-elle le même nom
        /// que <paramref name="workshop"/>, à moins de <see cref="NamedDoorReach"/> m ? Son étiquette suffit alors.
        /// </summary>
        public static bool SameAsNearDoor(WorldMarker workshop, IEnumerable<WorldMarker> doors)
        {
            if (workshop is null) throw new ArgumentNullException(nameof(workshop));
            foreach (WorldMarker d in doors ?? Array.Empty<WorldMarker>())
            {
                if (!string.Equals(d.Name, workshop.Name, StringComparison.Ordinal)) continue;
                double dx = d.X - workshop.X, dz = d.Z - workshop.Z;
                if (dx * dx + dz * dz < NamedDoorReach * NamedDoorReach) return true;
            }
            return false;
        }

        /// <summary>
        /// V2.48.1 : une porte secrète (identifiant « secret_… », la dalle descellée de la chapelle) n'a ni étiquette ni repère sur la carte tant
        /// que le point d'arrivée de la zone où elle mène n'est pas découvert : on la trouve en fouillant (à portée, elle se passe comme une autre).
        /// </summary>
        public static bool IsSecretDoor(Door door) => (door ?? throw new ArgumentNullException(nameof(door))).Id.StartsWith(SecretDoorPrefix, StringComparison.Ordinal);

        /// <summary>V2.48.1 : début de l'identifiant d'une porte secrète.</summary>
        public const string SecretDoorPrefix = "secret_";

        /// <summary>V2.48.1 : la porte secrète <paramref name="door"/> est encore cachée (sa zone d'arrivée jamais atteinte) ; faux pour une autre porte.</summary>
        public bool SecretHidden(Door door) =>
            IsSecretDoor(door) && !(_zones.FirstOrDefault(z => z.Id == door.To) is ZoneDefinition target && World.IsDiscovered(target, target.Entry.Id));

        /// <summary>Dialogue ouvert (clés de texte), ou null.</summary>
        public DialogueView? Dialogue => World.Narrative?.Open;

        /// <summary>Nom du PNJ du dialogue ouvert, ou null.</summary>
        public string? DialogueNpc => Dialogue is DialogueView d ? Text(_story.Npc(d.Npc).Name) : null;

        /// <summary>
        /// Ce que dit le PNJ (traduit), ou null sans dialogue ouvert. Décision de Damien du 22 décembre 2026 : derrière sa porte, la Nuit Rouge, sa
        /// phrase de cette nuit remplace son accueil, ou se met au-dessus d'un texte qui compte (<see cref="WorldSession.DoorWords"/>).
        /// Une réplique du moment ne cache jamais une quête à prendre ou à rendre : elle est au-dessus du texte (<see cref="DialogueView.Below"/>).
        /// </summary>
        public string? DialogueText => !(Dialogue is DialogueView d) ? null
            : TopicText is string news ? news   // V3.30.1 : « Quoi de neuf ? »
            : CeremonyDuringRun ? Text(d.Text) + "\n" + Text(CeremonyRunText)   // V3.25.6 : prévenu, jamais empêché
            : !(World.DoorWords is DoorWords door) ? (d.Below is string below ? Text(d.Text) + "\n" + Text(below) : Text(d.Text))
            : door.InsteadOfGreeting ? Text(door.Text) : Text(door.Text) + "\n" + Text(d.Below ?? d.Text);   // derrière la porte : deux paragraphes au plus

        /// <summary>Une phrase est au-dessus du texte du PNJ (deux paragraphes) : la fenêtre du dialogue prend deux lignes de plus.</summary>
        public bool DialogueTextTaller => DialogueText?.IndexOf('\n') >= 0;

        /// <summary>
        /// Réponses proposées (traduites), dans l'ordre de <see cref="Choose"/>. Réponses du 31 octobre 2026 : une réponse de livraison dit ce
        /// qui est livré (« Voici : Peau de loup ×3. »).
        /// </summary>
        public IReadOnlyList<string> DialogueAnswers => ProvostMenu is IReadOnlyList<(string Label, Func<DialogueRefusal> Do)> menu
            ? menu.Select(m => m.Label).ToList()   // V3.24.6d : le prévôt du marché, six réponses au plus, « Au revoir » en dernier
            : TopicMenu is IReadOnlyList<(string Label, Func<DialogueRefusal> Do)> news ? news.Select(m => m.Label).ToList()   // V3.30.1
            : Dialogue is DialogueView d
            ? WithTopic(d.Options.Select(o => o.Item is string item ? string.Format(CultureInfo.InvariantCulture, Text(o.Text), o.Count, ItemName(item)) : Text(o.Text))
                .Concat(CardAnswers).Concat(FeastAnswers).Concat(HomeAnswers).ToList())   // V2.32 : les mises des Trois Feux ; F4 : l'étal et les activités de fête
            : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>
        /// Choisit la réponse de rang <paramref name="index"/> parmi celles proposées (<see cref="DialogueAnswers"/>). Revue Codex de la PR #49 :
        /// le rang affiché se traduit en indice réel de la réponse dans le nœud (une réponse dont les conditions manquent n'est pas affichée).
        /// </summary>
        public DialogueRefusal Choose(int index)
        {
            if (!(Dialogue is DialogueView open) || index < 0) return DialogueRefusal.NoSuchChoice;
            if (ProvostMenu is IReadOnlyList<(string Label, Func<DialogueRefusal> Do)> menu)   // V3.24.6d : ses menus (louer, registre, commande croisée)
                return index < menu.Count ? menu[index].Do() : DialogueRefusal.NoSuchChoice;
            if (TopicMenu is IReadOnlyList<(string Label, Func<DialogueRefusal> Do)> news)   // V3.30.1 : les nouvelles en cours
                return index < news.Count ? news[index].Do() : DialogueRefusal.NoSuchChoice;
            if (index >= open.Options.Count)
            {
                // Sous-lot V2.32 : une réponse de cartes ; sous-lot F4 : puis une réponse de fête (étal du forain, activité d'un invité).
                int cards = CardAnswers.Count, feasts = FeastAnswers.Count, home = HomeAnswers.Count, extra = index - open.Options.Count;
                // V2.53.2 : puis une réponse de la maison (maître d'œuvre : acheter, agrandir).
                return extra < cards ? ChooseCards(extra) : extra < cards + feasts ? ChooseFeast(extra - cards)
                    : extra < cards + feasts + home ? ChooseHome(extra - cards - feasts)
                    : extra == cards + feasts + home && TopicOffered(index) ? Did(() => OpenTopic(0)) : DialogueRefusal.NoSuchChoice;   // V3.30.1 : « Quoi de neuf ? »
            }
            return ChooseOption(open.Options[index]);
        }

        /// <summary>Choisit une réponse de l'histoire (nœud ouvert) ; le motif s'affiche si c'est refusé.</summary>
        private DialogueRefusal ChooseOption(DialogueOption option)
        {
            DialogueRefusal refusal = World.Choose(option.Index, out _, out IReadOnlyList<StoryEvent> events);
            foreach (StoryEvent e in events) Story(e);
            if (events.Count > 0) _dirty = true;
            if (refusal == DialogueRefusal.NoRoom) Say("text.ui.no_room");
            else if (refusal == DialogueRefusal.PurseFull) Say("text.ui.purse_full");
            else if (refusal == DialogueRefusal.NotEnoughMoney) Say("text.ui.not_enough_money");   // sous-lot V1.6
            else if (refusal == DialogueRefusal.Locked) Say("text.ui.quest_locked");
            else if (refusal == DialogueRefusal.NothingToPresent) Say("text.ui.nothing_to_present");   // concours de pâtisserie
            else if (refusal == DialogueRefusal.TooFar) Say("text.ui.too_far");
            return refusal;
        }

        public void CloseDialogue()
        {
            (_provostPage, _provostFirst) = (ProvostPage.Main, 0);
            World.Narrative?.Close();
        }

        /// <summary>V2.56.1 : dernier objet de soin bu ou mangé, confirmé par le moteur (charge retirée), null avant le premier ; affichage seulement.</summary>
        public string? Eaten { get; private set; }

        /// <summary>V2.56.1 : nombre d'objets de soin pris depuis l'ouverture de la session (un de plus à chaque charge retirée par le moteur : l'affichage repère la suivante).</summary>
        public int Meals { get; private set; }

        /// <summary>
        /// Boit l'objet de soin emporté qui soigne le moins parmi ceux qui ont encore des charges (le moteur peut refuser : PV pleins,
        /// recharge, étourdi). Rend faux s'il n'y en a aucun.
        /// </summary>
        public bool Drink()
        {
            // V2.96 (défaut 15) : ce que le sac contient vraiment (un objet gagné pendant la session compris) ; PV pleins : rien à boire.
            if (World.HealingForbidden)   // V3.24.4 : « Sans soins » (course héroïque) : ni potion ni plat dans le donjon
            {
                Say("text.ui.v3244.heroic.no_heal");
                return false;
            }
            string? best = World.Drinkable().OrderBy(id => _items.Item(id).Heal).ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();
            if (best is null)
            {
                Say("text.ui.no_potion");
                return false;
            }
            CombatantView me = World.Zone.Engine.View(World.CombatantId);
            if (me.Health >= me.MaxHealth)
            {
                Say("text.ui.potion_full");
                return false;
            }
            // V3.16 (défaut 10 de l'essai joué du 10 décembre 2026, soir : « P appuyée à 65 PV juste avant la chute : le sac montrait encore
            // 2 potions après la reprise ») : le moteur refusait la potion sans rien dire (recharge partagée de 20 s après la précédente,
            // étourdi, à cheval, déjà tombé) ; elle n'était donc pas bue, et restait au sac. Le motif s'affiche désormais.
            long tick = World.Zone.Engine.CurrentTick;
            if (me.IsDead || !me.IsPresent) return false;
            if (me.ConsumableReadyTick > tick)
            {
                double seconds = Math.Ceiling((me.ConsumableReadyTick - tick) * World.Zone.Engine.TickMilliseconds / 1000.0);
                Say("text.ui.potion_cooldown", seconds.ToString("0", CultureInfo.InvariantCulture));
                return false;
            }
            if (me.Mounted || !me.CanCast)
            {
                Say("text.ui.potion_not_now");
                return false;
            }
            try
            {
                World.Drink(best);   // Eaten et Meals suivent la consommation confirmée par le moteur (DrinkMessages)
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
            {
                Say("text.ui.refused", e.Message);
                return false;
            }
        }

        /// <summary>
        /// Recettes de l'atelier, avec ce qu'il faut et le refus qu'aurait leur fabrication maintenant. Revue Codex de la PR #183 : celles de
        /// l'atelier où se tient le personnage d'abord (four de Firmin, feu de camp, forge…), puis les autres, chacune dans l'ordre du catalogue.
        /// </summary>
        public IReadOnlyList<RecipeEntry> Recipes()
        {
            var list = new List<RecipeEntry>();
            foreach (Recipe r in _crafting.Recipes)
            {
                string inputs = string.Join(", ", r.Inputs.Select(i => $"{ItemName(i.Item)} {World.Inventory.Count(i.Item)}/{i.Count}"));
                CraftRefusal refusal = World.CanCraft(r.Id);
                Workshop shop = World.Workshop!;
                list.Add(new RecipeEntry(r.Id, Text(r.Name), Text(_crafting.Professions.First(p => p.Id == r.Profession).Name), r.RequiredLevel, inputs,
                    // Relecture indépendante de la PR #80 : sans petit jeu, l'adresse ne change rien (le meilleur cas est le pire).
                    $"{ItemName(r.Output.Item)} ×{r.Output.Count}", refusal, r.Quality, shop.LevelGap(r),
                    (shop.Chances(r, 0).Fail, r.Quality ? shop.Chances(r, 100).Fail : shop.Chances(r, 0).Fail),
                    r.Output.Item, _items.Items.FirstOrDefault(i => i.Id == r.Output.Item)?.Icon ?? ""));
            }
            return list.Where(e => e.Refusal != CraftRefusal.NotHere).Concat(list.Where(e => e.Refusal == CraftRefusal.NotHere)).ToList();
        }

        /// <summary>
        /// V2.99 (défaut 27 de l'essai du 3 décembre 2026 : « Il te manque des matériaux » pour l'épée de garde et le casque, au-dessus du niveau
        /// de forge, « Niveau de métier insuffisant » pour les gantelets) : état d'une recette dans l'atelier. Une recette se tente jusqu'à quelques
        /// niveaux au-dessus du sien, au risque de rater : ce risque se dit aussi quand il manque des matériaux (« Il te manque des matériaux.
        /// Au-dessus de ton niveau : 30 % de risque de rater. ») ; trop haut, le niveau seul.
        /// </summary>
        public string RecipeState(RecipeEntry r)
        {
            if (r is null) throw new ArgumentNullException(nameof(r));
            string state = Text("text.ui.craft." + r.Refusal.ToString().ToLowerInvariant());
            if (r.LevelGap <= 0 || (r.Refusal != CraftRefusal.None && r.Refusal != CraftRefusal.NotEnough && r.Refusal != CraftRefusal.Full)) return state;
            string risk = r.Quality ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.craft_risky"), r.Fail.Worst, r.Fail.Best)
                : string.Format(CultureInfo.InvariantCulture, Text("text.ui.craft_risky_plain"), r.Fail.Worst);
            return r.Refusal == CraftRefusal.None ? risk : state + " " + risk;
        }

        /// <summary>Fabrique une recette ; un message dit le résultat ou le refus.</summary>
        public CraftRefusal Craft(string recipe)
        {
            CraftRefusal refusal = World.Craft(recipe, out CraftEvent? done);
            if (done != null) Crafted(done);
            else Refused(refusal);
            return refusal;
        }

        private void Crafted(CraftEvent done)
        {
            _dirty = true;
            string profession = Text(_crafting.Professions.First(p => p.Id == done.Profession).Name);
            // Sous-lot V1.4 : une recette ratée rend une partie des matériaux ; une réussite à qualité dit sa qualité.
            if (done.Kind == CraftEventKind.Failed)
            {
                Say("text.ui.craft_failed", ItemName(done.Item), done.Refunded.Count == 0 ? Text("text.ui.craft_nothing_back")
                    : string.Join(", ", done.Refunded.Select(x => $"{ItemName(x.Item)} ×{x.Count}")));
                return;
            }
            if (done.Kind == CraftEventKind.Crafted && done.Quality != ItemQuality.Normal)
                Say(done.Quality == ItemQuality.Masterwork ? "text.ui.crafted_masterwork" : "text.ui.crafted_superior", ItemName(done.Item));
            Say(done.Kind == CraftEventKind.Gathered ? "text.ui.gathered" : "text.ui.crafted", ItemName(done.Item), done.Count, done.Xp, profession);
            if (done.Kind == CraftEventKind.Gathered)
            {
                LastGather = "+" + done.Count.ToString(CultureInfo.InvariantCulture) + " " + ItemName(done.Item);
                GathersAnnounced++;
            }
            if (done.LeveledUp) Say("text.ui.profession_level", profession, done.LevelAfter);
        }

        private void Refused(CraftRefusal refusal) => Say("text.ui.craft." + refusal.ToString().ToLowerInvariant());

        /// <summary>
        /// V2.99 (défaut 26 de l'essai du 3 décembre 2026 : « Pomme du verger » sans aucune ligne d'usage) : ce qu'on fabrique avec l'objet
        /// <paramref name="item"/> (ingrédient, matériau), dans l'ordre du catalogue des recettes, trois au plus : « Sert à faire : Chausson aux
        /// pommes, Tarte renversée aux pommes » ; null s'il n'entre dans aucune recette.
        /// </summary>
        public string? MaterialUse(string item)
        {
            var made = new List<string>();
            foreach (Recipe r in _crafting.Recipes)
            {
                if (!r.Inputs.Any(i => i.Item == item)) continue;
                string name = ItemName(r.Output.Item);
                if (!made.Contains(name)) made.Add(name);
            }
            if (made.Count == 0) return null;
            return string.Format(CultureInfo.InvariantCulture, Text("text.ui.material_use"), string.Join(", ", made.Take(3)) + (made.Count > 3 ? "…" : ""));
        }

        /// <summary>Métiers : nom traduit, niveau et expérience.</summary>
        public IReadOnlyList<(string Name, int Level, long Xp)> Professions() =>
            _crafting.Professions.Select(p => (Text(p.Name), World.Workshop!.Level(p.Id), World.Workshop.Xp(p.Id))).ToList();

        /// <summary>
        /// Sous-lot V1.8c : consomme l'objet de bonus de la place <paramref name="place"/> du sac (plat, élixir, huile ou pierre d'arme ;
        /// <see cref="WorldSession.UseBoon(string, out SavedBoon?)"/>) : hors combat, il occupe sa place de bonus (effet immédiat, sous-lot V1.8d), en
        /// remplaçant le bonus de la même place ; un message dit le résultat ou le refus.
        /// </summary>
        public BoonRefusal UseBoon(int place)
        {
            if (place < 0 || place >= World.Inventory.Stacks.Count)
            {
                Say("text.ui.boon.nothingthere");
                return BoonRefusal.NothingThere;
            }
            string item = World.Inventory.Stacks[place].Item;
            BoonRefusal refusal = World.UseBoon(item, out SavedBoon? replaced);
            if (refusal != BoonRefusal.None)
            {
                Say("text.ui.boon." + refusal.ToString().ToLowerInvariant());
                return refusal;
            }
            _dirty = true;
            SavedBoon now = World.BoonAt(_items.Item(item).Boon!.Value)!;
            int minutes = now.Ticks / BoonKinds.TicksPerMinute;
            if (replaced != null) Say("text.ui.boon.replaced", ItemName(item), minutes, ItemName(replaced.Item));
            else Say("text.ui.boon.used", ItemName(item), minutes);
            return refusal;
        }

        /// <summary>Porte l'objet de la place <paramref name="place"/> (effet à la prochaine halte).</summary>
        public InventoryRefusal Equip(int place)
        {
            InventoryRefusal refusal = World.Equip(place);
            if (refusal == InventoryRefusal.None)
            {
                _dirty = true;
                Say("text.ui.equipped");
            }
            else Say("text.ui.inventory." + refusal.ToString().ToLowerInvariant());
            return refusal;
        }

        /// <summary>
        /// Retire l'objet porté à l'emplacement <paramref name="slot"/> (effet à la prochaine halte). Sous-lot V1.2 : hors combat, et jamais
        /// d'une place obligatoire (l'Éclat du Seuil, le bouclier du Bastion).
        /// </summary>
        public InventoryRefusal Unequip(string slot) => Done(World.Unequip(slot), "text.ui.unequipped");

        /// <summary>Sous-lot V1.2 : porte l'objet de la place <paramref name="place"/> du sac à la place d'équipement <paramref name="slot"/>.</summary>
        public InventoryRefusal EquipTo(int place, string slot) => Done(World.EquipTo(place, slot), "text.ui.equipped");

        /// <summary>Sous-lot V1.2 : échange deux places d'une même sorte (les anneaux, les reliques).</summary>
        public InventoryRefusal Swap(string first, string second) => Done(World.Swap(first, second), "text.ui.inventory.swapped");

        /// <summary>Sous-lot V1.2 : range le sac (sans condition : rien ne change au combat) ; gardé à la prochaine sauvegarde.</summary>
        public void SortInventory(InventorySort order)
        {
            World.Inventory.Sort(order);
            _dirty = true;
            Say("text.ui.inventory.sorted");
        }

        /// <summary>Sous-lot V1.2 : places du sac qui passent le filtre, au niveau actuel du personnage.</summary>
        public IReadOnlyList<int> InventoryPlaces(InventoryFilter filter) => World.Inventory.Filter(filter, World.Level);

        /// <summary>
        /// Sous-lot V1.2 : comparaison de l'objet <paramref name="item"/> avec ce qui est porté à sa place (null s'il ne se porte pas) ;
        /// <paramref name="wornPlace"/> : la place où il est porté, s'il l'est.
        /// </summary>
        public ItemComparison? Compare(string item, string? wornPlace = null) => ItemComparison.For(World.Inventory, item, wornPlace);

        /// <summary>
        /// Sous-lot V1.3 : comparaison de l'instance de la place <paramref name="bagPlace"/> du sac (propriétés tirées comprises), ou de l'objet
        /// porté à <paramref name="wornPlace"/> ; null s'il n'y a rien à comparer.
        /// </summary>
        public ItemComparison? CompareInstance(int bagPlace, string? wornPlace = null)
        {
            if (wornPlace != null)
                return World.Inventory.WornInstanceAt(wornPlace) is { } worn ? ItemComparison.For(World.Inventory, worn, wornPlace) : null;
            return bagPlace >= 0 && bagPlace < World.Inventory.Stacks.Count ? ItemComparison.For(World.Inventory, World.Inventory.Stacks[bagPlace]) : null;
        }

        private InventoryRefusal Done(InventoryRefusal refusal, string done)
        {
            if (refusal == InventoryRefusal.None)
            {
                _dirty = true;
                Say(done);
            }
            else Say("text.ui.inventory." + refusal.ToString().ToLowerInvariant());
            return refusal;
        }

        public ItemDefinition Item(string id) => _items.Item(id);

        /// <summary>
        /// Essai réaliste 6 : expérience cumulée du niveau actuel et du suivant (null au plafond de niveau : sous-lot V1.8), pour la barre de
        /// l'écran du personnage.
        /// </summary>
        public (long From, long? To) LevelXp
        {
            get
            {
                int level = World.Level;
                return (_progression.XpToLevel[level - 1], level < _progression.LevelCap ? _progression.XpToLevel[level] : (long?)null);
            }
        }

        /// <summary>Essai réaliste 6 : PV et endurance maximaux du personnage dans la session (bonus d'équipement compris).</summary>
        public (long Health, long Endurance) Maxima
        {
            get
            {
                CombatantView me = World.Zone.Engine.View(World.CombatantId);
                return (me.MaxHealth ?? 0, me.MaxEndurance);
            }
        }

        // --- Talents (essai réaliste 6) ---------------------------------------------------------------------------------

        /// <summary>
        /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : l'arbre des talents, « je ne peux pas l'ouvrir ») : éditeur des talents du
        /// personnage à son niveau actuel (les points d'un niveau gagné en route se placent tout de suite).
        /// </summary>
        public TalentEditor CreateTalentEditor() => new TalentEditor(World.Build, World.Class, World.ProgressionRules);

        /// <summary>
        /// Les talents se changent hors combat (MONDE.md) : faux tant qu'un ennemi vivant est à moins de <see cref="RestSafety"/>, que le
        /// personnage est tombé ou qu'un dialogue est ouvert.
        /// </summary>
        public bool CanChangeTalents => !World.IsDefeated && Dialogue is null
            && !CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, RestSafety).Any();

        /// <summary>
        /// Garde les talents de <paramref name="build"/> (jugés à son niveau par le validateur des builds) ; effet à la prochaine halte,
        /// comme l'équipement. Rend null si c'est fait ; sinon rien ne change et le motif est rendu (et dit) : en plein combat
        /// (<see cref="CanChangeTalents"/>), ou premier refus du validateur.
        /// </summary>
        public string? SetTalents(CharacterBuild build)
        {
            if (build is null) throw new ArgumentNullException(nameof(build));
            if (!CanChangeTalents)
            {
                Say("text.ui.talents.in_combat");
                return Text("text.ui.talents.in_combat");
            }
            BuildViolation? why = World.SetTalents(build.TalentRanks);
            if (why != null) return why.Message;
            _dirty = true;
            Say("text.ui.talents.saved");
            return null;
        }

        // --- Compétences (sous-lot V1.5) ---------------------------------------------------------------------------------

        /// <summary>
        /// Sous-lot V1.5 (décision de Damien : changer ses compétences « partout hors combat ») : faux tant que le personnage est tombé, qu'un
        /// dialogue est ouvert, qu'un ennemi vivant est à moins de <see cref="RestSafety"/> (la règle des talents et de la halte), ou qu'un
        /// ennemi engagé le vise, où qu'il soit (un archer qui tire de loin). Écrit à part de <see cref="CanChangeTalents"/> : les talents
        /// iront chez le maître de classe (cadrage Q21, 29 octobre 2026), les compétences restent « partout hors combat ».
        /// </summary>
        public bool CanChangeSkills => SkillsLockKey is null;

        /// <summary>
        /// Sous-lot V1.5 (relecture indépendante de la PR #71) : pourquoi les compétences ne se changent pas maintenant, un motif juste par
        /// cas (tombé, dialogue ouvert, ennemi proche ou engagé) ; null si elles se changent (<see cref="CanChangeSkills"/>).
        /// </summary>
        public string? SkillsLocked => SkillsLockKey is string key ? Text(key) : null;

        private string? SkillsLockKey =>
            World.IsDefeated ? "text.ui.skills.defeated"
            : Dialogue != null ? "text.ui.skills.in_dialogue"
            : CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, RestSafety).Any() || EngagedOnMe ? "text.ui.skills.in_combat"
            : null;

        /// <summary>Sous-lot V1.5 : un ennemi présent, vivant et engagé (<see cref="CombatantView.Engaged"/>) vise le personnage.</summary>
        private bool EngagedOnMe
        {
            get
            {
                CombatEngine engine = World.Zone.Engine;
                string me = World.CombatantId;
                string team = engine.View(me).Team;
                foreach (string id in engine.CombatantIds)
                {
                    if (id == me) continue;
                    CombatantView v = engine.View(id);
                    if (v.Team != team && v.IsPresent && !v.IsDead && v.Engaged && v.CurrentTarget == me && !DungeonValidator.IsTrapTeam(v.Team)) return true;   // V3.21 : un piège n'engage pas
                }
                return false;
            }
        }

        /// <summary>
        /// Sous-lot V1.5 : l'écran des compétences : la barre telle qu'elle sera à la prochaine halte (<see cref="WorldSession.NextEntry"/>),
        /// ses places ouvertes et fermées, les compétences apprises et celles à venir (descriptions : textes <c>text.skill.…</c>).
        /// </summary>
        public SkillBook Skills() => SkillBook.For(World.NextEntry, _progression, World.Class, World.ProgressionRules, SkillsLocked,
            id => Texts.Has(SkillTextKey(id)) ? Text(SkillTextKey(id)) : "");

        /// <summary>Clé de la description d'une compétence : <c>text.skill.</c> suivi de la fin de son identifiant.</summary>
        public static string SkillTextKey(string skill) =>
            "text.skill." + (skill ?? throw new ArgumentNullException(nameof(skill))).Substring(skill.LastIndexOf('.') + 1);

        /// <summary>
        /// Sous-lot V1.5 : garde la barre <paramref name="actives"/>, <paramref name="ultimate"/>, <paramref name="passives"/>, jugée par
        /// <see cref="WorldSession.SetSkills"/> ; effet à la prochaine halte, comme les talents. Rend null si c'est fait, ou s'il n'y a rien à
        /// changer (la barre de la prochaine halte, <see cref="WorldSession.NextEntry"/> : rien n'est écrit ni dit, et une compétence gagnée
        /// en route reste annoncée à la halte) ; sinon rien ne change et le motif est rendu : <see cref="SkillsLocked"/> (dit aussi dans
        /// les messages), ou premier refus.
        /// </summary>
        public string? SetSkills(IReadOnlyList<string> actives, string? ultimate, IReadOnlyList<string> passives)
        {
            if (actives is null) throw new ArgumentNullException(nameof(actives));
            if (passives is null) throw new ArgumentNullException(nameof(passives));
            if (Locked() is string locked) return locked;
            if (new SkillBar(actives, ultimate, passives).SameAs(SkillBar.Of(World.NextEntry))) return null;   // rien à changer, ni à garder
            BuildViolation? why = World.SetSkills(actives, ultimate, passives);
            if (why != null) return why.Code == BuildViolationCode.RegistryFull ? Text("text.ui.skills.registry_full") : why.Message;
            _dirty = true;
            Say("text.ui.skills.saved");
            return null;
        }

        /// <summary>
        /// Sous-lot V1.5 : met <paramref name="skill"/> à la place <paramref name="index"/> de la sorte <paramref name="kind"/> (0 pour
        /// l'ultime), sur la barre de la prochaine halte (<see cref="SkillBar.Place"/> : échange avec une compétence déjà dans la barre, sinon
        /// celle de la place retourne en réserve). Même jugement que <see cref="SetSkills"/>, et une place fermée est refusée avec le niveau
        /// qui l'ouvre. Rend null si c'est fait (ou s'il n'y a rien à changer : rien n'est écrit ni dit), sinon le motif ; rien ne change.
        /// </summary>
        public string? PlaceSkill(SkillKind kind, int index, string skill)
        {
            if (skill is null) throw new ArgumentNullException(nameof(skill));
            if (index < 0 || (kind == SkillKind.Ultimate && index != 0)) throw new ArgumentOutOfRangeException(nameof(index), index, "Rang de place impossible.");
            return Change(bar => bar.Place(kind, index, skill), kind, index);
        }

        /// <summary>
        /// Sous-lot V1.5 : retire la compétence de la place <paramref name="index"/> de la sorte <paramref name="kind"/> (les suivantes
        /// avancent) ; elle retourne dans la réserve. Une place peut rester vide (réponse de Damien du 30 octobre 2026) ; même jugement que
        /// <see cref="SetSkills"/>.
        /// </summary>
        public string? RemoveSkill(SkillKind kind, int index)
        {
            if (index < 0 || (kind == SkillKind.Ultimate && index != 0)) throw new ArgumentOutOfRangeException(nameof(index), index, "Rang de place impossible.");
            return Change(bar => bar.Remove(kind, index), kind, index);
        }

        private string? Change(Func<SkillBar, SkillBar> change, SkillKind kind, int index)
        {
            if (Locked() is string locked) return locked;
            if (PlayerCharacters.ClosedPlace(kind, index, World.Level, World.ProgressionRules) is BuildViolation closed) return closed.Message;
            SkillBar after = change(SkillBar.Of(World.NextEntry));
            return SetSkills(after.Actives, after.Ultimate, after.Passives);
        }

        /// <summary>Motif de <see cref="SkillsLocked"/>, dit aussi dans les messages ; null si les compétences se changent.</summary>
        private string? Locked()
        {
            if (!(SkillsLockKey is string key)) return null;
            Say(key);
            return Text(key);
        }

        // --- Journal, carte ---------------------------------------------------------------------------------------------

        /// <summary>
        /// Quêtes commencées : en cours d'abord (étape et avancement, ou récompense à choisir), puis accomplies. Sous-lot V1.6 : celles d'un
        /// onglet seulement (<paramref name="category"/>), ou toutes (null).
        /// </summary>
        public IReadOnlyList<JournalEntry> Journal(QuestCategory? category = null)
        {
            Narrative? n = World.Narrative;
            if (n is null) return Array.Empty<JournalEntry>();
            // Relecture de la PR #76 : le journal se recalcule seulement quand l'histoire change (l'interface le lit à chaque image).
            string? day = OccasionDayText(n);   // V3.25.4 : le jour des noces approche sans que l'histoire change
            if (!(ReferenceEquals(_journalOf, n) && _journalRevision == n.Revision && _journalDay == day)) _journal.Clear();
            _journalOf = n;
            _journalRevision = n.Revision;
            _journalDay = day;
            if (_journal.TryGetValue(category?.ToString() ?? "", out IReadOnlyList<JournalEntry> cached)) return cached;
            IReadOnlyList<JournalEntry> built = BuildJournal(n, category);
            _journal[category?.ToString() ?? ""] = built;
            return built;
        }

        private Narrative? _journalOf;
        private long _journalRevision = -1;
        private string? _journalDay;

        /// <summary>
        /// V3.25.4 (« un grand mariage au village ») : quand a lieu la fête d'occasion qu'une étape en cours attend (« C'est dans 2 jours. »), lu dans
        /// <see cref="WorldSession.OccasionDay"/> à chaque fois, jamais retenu : le jour peut changer si la fête est remise. Null : aucune.
        /// </summary>
        private string? OccasionDayText(Narrative n)
        {
            foreach (Festival f in _story.Occasions)
                if (!n.Knows(f.Occasion!.Done) && OccasionStep(n, f) && World.OccasionDay(f.Id) is long day)
                {
                    long wait = day - World.Zone.Time.Day;
                    if (wait == 0) return Text(World.Zone.Time.Minute < f.Occasion.CeremonyTo ? "text.v3254.jour.aujourdhui" : "text.v3254.jour.remis");
                    return wait == 1 ? Text("text.v3254.jour.demain") : string.Format(CultureInfo.InvariantCulture, Text("text.v3254.jour.dans"), wait);
                }
            return null;
        }

        /// <summary>Une quête en cours en est à l'étape qui attend la célébration de <paramref name="f"/>.</summary>
        private bool OccasionStep(Narrative n, Festival f) => _story.Quests.Any(q => n.IsActive(q.Id) && n.CurrentStep(q.Id) is QuestStep s && Awaits(s, f));

        private static bool Awaits(QuestStep step, Festival f) => step.Objective.Kind == ObjectiveKind.Fact && step.Objective.Id == f.Occasion!.Done;
        private readonly Dictionary<string, IReadOnlyList<JournalEntry>> _journal = new Dictionary<string, IReadOnlyList<JournalEntry>>(StringComparer.Ordinal);

        /// <summary>Relecture de la PR #76 : un onglet a une quête qui attend le choix de sa récompense (un repère sur l'onglet).</summary>
        public bool RewardWaiting(QuestCategory category) => Journal(category).Any(q => q.ChoosingReward);

        private IReadOnlyList<JournalEntry> BuildJournal(Narrative n, QuestCategory? category)
        {
            var list = new List<JournalEntry>();
            IEnumerable<Quest> quests = _story.Quests.Where(q => category is null || q.Category == category);
            foreach (Quest q in quests.Where(q => n.IsActive(q.Id)))
            {
                bool tracked = n.Tracked == q.Id;
                if (n.IsChoosingReward(q.Id))
                {
                    list.Add(new JournalEntry(Text(q.Name), Text("text.ui.journal.choose_reward"), null, false, q.Id, q.Category, tracked,
                        q.RewardChoices.Select(c => c.Count > 1 ? $"{c.Count} × {ItemName(c.Item)}" : ItemName(c.Item)).ToList()));
                    continue;
                }
                QuestStep step = n.CurrentStep(q.Id)!;
                string? progress = step.Objective.Value > 1 && step.Objective.Kind != ObjectiveKind.Deliver ? $"{n.Progress(q.Id)}/{step.Objective.Value}" : null;
                string text = Text(step.Text);
                if (_journalDay != null && _story.Occasions.Any(f => Awaits(step, f))) text += " " + _journalDay;   // V3.25.4 : « C'est demain. »
                list.Add(new JournalEntry(Text(q.Name), text, progress, false, q.Id, q.Category, tracked));
            }
            foreach (Quest q in quests.Where(q => n.IsDone(q.Id)))
                list.Add(new JournalEntry(Text(q.Name), null, null, true, q.Id, q.Category, skipped: n.IsSkipped(q.Id)));
            return list;
        }

        /// <summary>
        /// Sous-lot V1.6 : quête montrée sous la petite carte et dont l'objectif est sur la carte : la quête suivie, sinon la première en cours
        /// (principales d'abord) ; null sans quête en cours.
        /// </summary>
        public JournalEntry? Followed
        {
            get
            {
                IReadOnlyList<JournalEntry> all = Journal();
                return all.FirstOrDefault(q => q.Tracked) ?? all.FirstOrDefault(q => !q.Done && q.Category == QuestCategory.Main) ?? all.FirstOrDefault(q => !q.Done);
            }
        }

        /// <summary>Sous-lot V1.6 : suit la quête en cours <paramref name="quest"/> (ou plus aucune : null) ; faux si elle n'est pas en cours.</summary>
        public bool Track(string? quest)
        {
            if (World.Narrative is null || !World.Track(quest)) return false;
            _dirty = true;
            return true;
        }

        /// <summary>
        /// Sous-lot V1.6 : choisit la récompense de rang <paramref name="index"/> d'une quête qui l'attend (<see cref="JournalEntry.RewardChoices"/>) ;
        /// un sac plein refuse sans rien changer (un message le dit).
        /// </summary>
        public DialogueRefusal ChooseReward(string quest, int index)
        {
            if (World.Narrative is null) return DialogueRefusal.Locked;
            DialogueRefusal refusal = World.ChooseReward(quest, index, out IReadOnlyList<StoryEvent> events);
            foreach (StoryEvent e in events) Story(e);
            if (events.Count > 0) _dirty = true;
            if (refusal == DialogueRefusal.NoRoom) Say("text.ui.no_room");
            return refusal;
        }

        /// <summary>Découvertes faites, dans l'ordre de l'histoire (textes traduits).</summary>
        public IReadOnlyList<string> Discoveries()
        {
            Narrative? n = World.Narrative;
            return n is null ? Array.Empty<string>() : _story.Discoveries.Where(d => n.Discoveries.Contains(d.Id)).Select(d => Text(d.Text)).ToList();
        }

        /// <summary>PNJ de la zone en cours (sous-lot V1.6 : dans un intérieur, ceux de la pièce).</summary>
        /// <remarks>Sous-lot V2.1 : à leur place de l'heure (la nuit, devant leur porte pour ceux qui rentrent chez eux).</remarks>
        public IReadOnlyList<WorldMarker> Npcs() => HereNpcs.Select(n => new WorldMarker(n.Id, Text(n.Name), World.NpcPosition(n))).ToList();

        /// <summary>
        /// Relecture de la PR #99 : les PNJ de la zone à leur place de jour (celle de l'histoire), quelle que soit l'heure : l'affichage y
        /// prend leur place et leur pose de jour, même pour une partie chargée la nuit.
        /// </summary>
        public IReadOnlyList<WorldMarker> NpcsByDay() => _story.VisitorsOf(HereKey).Select(n => new WorldMarker(n.Id, Text(n.Name), DayPlace(n))).ToList();

        /// <summary>
        /// Sous-lot V2.3.1 : place de jour du PNJ <paramref name="npc"/> dans la zone en cours : sa place de l'histoire s'il y vit, sinon celle
        /// de son premier créneau ici (un visiteur : Firmin dans la salle de l'auberge) ; revue Codex de la PR #120 (tour 6) : un invité de fête
        /// qu'aucun créneau ne mène ici, sa place de sa première fête.
        /// </summary>
        private GroundVector DayPlace(Npc npc) =>
            npc.Zone == HereKey ? npc.Position : npc.AllSlots.FirstOrDefault(s => s.Zone == HereKey)?.Position
                ?? (HereKey is null ? _story.FirstInvitation(npc.Id)?.Position : null) ?? npc.Position;

        /// <summary>
        /// Sous-lot V2.3.1 (PNJ qui changent de lieu) : tous les PNJ qui passent dans la zone en cours à un moment de la journée (ceux qui y
        /// vivent et leurs visiteurs), pour l'affichage : présents (<see cref="WorldMarker.Present"/>), à leur place de l'heure ; absents, à la
        /// porte par où ils sont partis (ou reviendront) vers la zone où ils se tiennent. L'affichage fait marcher un PNJ jusqu'à la porte, le
        /// cache, puis le montre à la porte de l'autre côté et le fait marcher jusqu'à sa place. Le cœur ne connaît que <see cref="Npcs"/>.
        /// </summary>
        public IReadOnlyList<WorldMarker> NpcStage() => _story.VisitorsOf(HereKey)
            // V3.23.10 : un PNJ qui suit la troupe n'a pas de corps de PNJ (celui du compagnon le montre) : caché à sa place de jour.
            .Select(n => World.NpcWithTroop(n) ? new WorldMarker(n.Id, Text(n.Name), DayPlace(n), present: false)
                : World.NpcHere(n) ? new WorldMarker(n.Id, Text(n.Name), World.NpcPosition(n), behindDoor: World.NpcBehindDoor(n))
                : new WorldMarker(n.Id, Text(n.Name), DoorToward(World.NpcZone(n)), present: false))
            .ToList();

        /// <summary>
        /// Sous-lot V2.3.1 : porte de la zone en cours vers la zone <paramref name="zone"/> (null : celle de l'histoire) ; sinon, depuis un
        /// intérieur, la porte vers la zone de l'histoire (on y passe toujours) ; sinon l'entrée de la zone.
        /// </summary>
        public GroundVector DoorToward(string? zone)
        {
            string target = zone ?? ZoneId;
            Door? door = _zone.Doors.FirstOrDefault(d => d.To == target) ?? FirstDoorOnWay(target)
                ?? (World.InStoryZone ? null : _zone.Doors.FirstOrDefault(d => d.To == ZoneId));
            return door?.Position ?? _zone.Entry.Position;
        }

        /// <summary>
        /// Lot C (décision de Damien du 17 novembre 2026 : PNJ dans une pièce derrière une pièce) : première porte de la zone en cours sur le
        /// plus court chemin de portes vers <paramref name="target"/> (parcours en largeur sur les zones reliées, dans l'ordre des portes) ;
        /// null s'il n'y en a pas.
        /// </summary>
        private Door? FirstDoorOnWay(string target)
        {
            var first = new Dictionary<string, Door>(StringComparer.Ordinal);
            var queue = new Queue<ZoneDefinition>();
            var seen = new HashSet<string>(StringComparer.Ordinal) { _zone.Id };
            foreach (Door d in _zone.Doors)
                if (seen.Add(d.To) && _zones.FirstOrDefault(z => z.Id == d.To) is ZoneDefinition z0) { first[d.To] = d; queue.Enqueue(z0); }
            while (queue.Count > 0)
            {
                ZoneDefinition at = queue.Dequeue();
                if (at.Id == target) return first[at.Id];
                foreach (Door d in at.Doors)
                    if (seen.Add(d.To) && _zones.FirstOrDefault(z => z.Id == d.To) is ZoneDefinition next) { first[d.To] = first[at.Id]; queue.Enqueue(next); }
            }
            return null;
        }

        /// <summary>Nœuds de récolte de la zone en cours (V3.23.27 : la zone de l'histoire, ou un donjon pour les nœuds qui le nomment).</summary>
        /// <remarks>
        /// Saisons (revue Codex de la PR #168) : tous les nœuds, de saison ou non, toujours dans le même ordre (l'affichage les crée une fois) ;
        /// un nœud hors de sa saison est absent (<see cref="WorldMarker.Present"/> faux) et jamais prêt, il revient quand sa saison arrive.
        /// </remarks>
        public IReadOnlyList<WorldMarker> Nodes() =>   // V3.23.27 : nœuds de la zone en cours (celle de l'histoire, ou un donjon pour ses nœuds)
            _crafting.Nodes.Where(World.NodeHere).Select(n => new WorldMarker(n.Id, ItemName(n.Item), n.Position, n.Profession, World.IsNodeReady(n.Id), World.NodeInSeason(n.Id))).ToList();

        public IReadOnlyList<WorldMarker> SafePoints() => _zone.SafePoints.Where(s => !World.IsSecret(s.Id)).Select(s => new WorldMarker(s.Id, s.Name, s.Position)).ToList();   // V2.7 : la planque secrète reste cachée

        /// <summary>
        /// Essai du 12.9 (Damien, 25 octobre 2026) : ateliers où l'on fabrique (lieux des recettes, la forge de Maëlle), au centre de leur lieu,
        /// pour qu'on les voie dans la zone.
        /// </summary>
        public IReadOnlyList<WorldMarker> Workshops() => !World.InStoryZone ? Array.Empty<WorldMarker>() : (IReadOnlyList<WorldMarker>)_crafting.Recipes.Select(r => r.Place).Distinct(StringComparer.Ordinal)
            .Select(id => _zone.Places.FirstOrDefault(p => p.Id == id)).Where(p => p != null)
            .Select(p => new WorldMarker(p!.Id, p.Name, new GroundVector(Fixed.FromRaw((p.Min.X.Raw + p.Max.X.Raw) / 2), Fixed.FromRaw((p.Min.Z.Raw + p.Max.Z.Raw) / 2))))
            .ToList();

        // --- Carte (sous-lot 12.9d) -------------------------------------------------------------------------------------

        private AdventureMap? _map;
        private int _mapSession = -1;
        private CombatSpace? _mapSpace;
        private WalkPaths? _paths;
        private int _pathsSession = -1;
        private CombatSpace? _pathsSpace;
        private System.Threading.Tasks.Task<WalkPaths>? _pathsTask;
        private CombatSpace? _pathsTaskSpace;

        /// <summary>
        /// V3.06 (essai joué du 8 décembre 2026 : 0,2 à 0,27 s d'une image à la reprise d'une partie et après une chute) : comme
        /// <see cref="Paths"/>, sans attendre : une grille à refaire se calcule sur un fil de calcul (l'espace de la zone n'est que lu), null
        /// en attendant (les PNJ marchent alors en ligne droite, puis reprennent leur trajet). Mêmes trajets ensuite.
        /// </summary>
        public WalkPaths? PathsReady
        {
            get
            {
                CombatSpace? space = World.Zone.Setup.Space;
                // Relecture indépendante de la PR #330 : une nouvelle session sur le même espace (chute, halte) garde la grille, qui vaut
                // toujours.
                if (_paths != null && CombatDisplay.SameSpace(_pathsSpace, space))
                {
                    _pathsSession = Opened;
                    return _paths;
                }
                if (space is null) return null;
                if (_pathsTask != null && ReferenceEquals(_pathsTaskSpace, space))
                {
                    if (!_pathsTask.IsCompleted) return null;
                    System.Threading.Tasks.Task<WalkPaths> done = _pathsTask;
                    _pathsTask = null;
                    if (done.Status != System.Threading.Tasks.TaskStatus.RanToCompletion) return Paths;   // en échec : sur ce fil, comme avant
                    _paths = done.Result;
                    _pathsSession = Opened;
                    _pathsSpace = space;
                    return _paths;
                }
                // La grille des marcheurs (construite d'ordinaire à la première recherche, sur le fil du jeu) aussi : ce jeu de trajets n'est
                // encore vu de personne d'autre.
                _pathsTask = System.Threading.Tasks.Task.Run(() =>
                {
                    var paths = new WalkPaths(space);
                    paths.Navigator.Grid(paths.Radius);
                    return paths;
                });
                _pathsTaskSpace = space;
                return null;
            }
        }

        /// <summary>
        /// Sous-lot V2.8 (recherche de chemin) : trajets des PNJ et des passants de la zone ouverte (ils contournent son décor) ; recalculés
        /// à chaque nouvelle session, comme la carte.
        /// </summary>
        public WalkPaths Paths
        {
            get
            {
                // Sous-lot V2.28b (2b) : et quand l'espace de la session du moment change (passage de secteur) ; relecture indépendante de la
                // PR #158 : pas pour une session renouvelée sur le même espace (la grille de navigation est coûteuse).
                if (_paths is null || _pathsSession != Opened || !CombatDisplay.SameSpace(_pathsSpace, World.Zone.Setup.Space))
                {
                    _paths = new WalkPaths(World.Zone.Setup.Space ?? throw new InvalidOperationException("Zone sans espace."));
                    _pathsSession = Opened;
                    _pathsSpace = World.Zone.Setup.Space;
                }
                return _paths;
            }
        }

        /// <summary>
        /// V2.43.3 : clé de l'état des chantiers de la zone en jeu (« lieu:état:paliers » de chaque lieu) : la vue refait le décor des
        /// chantiers quand elle change. Vide sans catalogue des chantiers dans cette zone.
        /// </summary>
        public string RebuildDecorKey
        {
            get
            {
                if (!(World.RebuildBook is RebuildBook book) || book.ZoneId != _zone.Id) return string.Empty;
                var parts = new List<string>(book.Sites.Count);
                foreach (RebuildSite site in book.Sites)
                    parts.Add(site.Id + ":" + (int)World.RebuildPhaseOf(site.Id) + ":" + (World.RebuildState.Of(site.Id)?.Stage ?? 0));
                return string.Join(";", parts);
            }
        }

        /// <summary>V2.43.3 : obstacles que le grand décor des lieux remplace (la vue ne les dessine plus), selon l'état des lieux.</summary>
        public IReadOnlyList<string> RebuildCovered() => RebuildCovers().Select(c => c.Obstacle).ToList();

        /// <summary>
        /// Revue Codex de la PR #225 : chaque obstacle remplacé et la pièce qui le remplace ; la vue ne cache l'obstacle que si cette pièce a
        /// bien été posée (modèle au catalogue).
        /// </summary>
        public IReadOnlyList<(string Obstacle, string Piece)> RebuildCovers()
        {
            if (!(World.RebuildBook is RebuildBook book) || book.ZoneId != _zone.Id) return Array.Empty<(string, string)>();
            var covers = new List<(string, string)>();
            foreach (RebuildSite site in book.Sites)
            {
                var landmark = RebuildDecor.Landmark(site, World.RebuildPhaseOf(site.Id), RegionMap.Whole.Obstacles);
                if (landmark.Covered is string id && landmark.Spots.Count > 0) covers.Add((id, landmark.Spots[0].Piece));
            }
            return covers;
        }

        /// <summary>
        /// V2.43.3 : décor des chantiers de la zone en jeu, selon l'état de chaque lieu (<see cref="RebuildDecor"/>), posé sur l'aire entière
        /// (obstacles de l'aire, pas seulement ceux de la fenêtre). Vide sans catalogue des chantiers dans cette zone.
        /// </summary>
        public IReadOnlyList<DecorSpot> RebuildSpots()
        {
            if (!(World.RebuildBook is RebuildBook book) || book.ZoneId != _zone.Id) return Array.Empty<DecorSpot>();
            // Relecture indépendante de la PR #225 : comme le décor des fêtes : obstacles de l'aire entière, rues et chemins, portes, PNJ
            // (places de jour et de pluie), invités, points sûrs, et les accessoires du Bourg fortifié.
            AdventureMap map = RegionMap.Whole;
            var obstacles = FeastObstacles();
            var doors = map.Doors.Select(d => (d.X, d.Z)).ToList();
            var avoid = FeastAvoid().ToList();
            foreach (BourgPiece b in map.Bourg.Pieces)
                if (!BourgModels.IsGround(b.Piece) && b.Covers is null) avoid.Add((b.X, b.Z));
            var spots = new List<DecorSpot>();
            foreach (RebuildSite site in book.Sites)
            {
                // 20 novembre 2026 : d'abord le grand décor du lieu (pont, tour, dortoir, moulin), que les petites pièces évitent.
                RebuildPhase phase = World.RebuildPhaseOf(site.Id);
                IReadOnlyList<DecorSpot> landmark = RebuildDecor.Landmark(site, phase, map.Obstacles).Spots;
                spots.AddRange(landmark);
                spots.AddRange(RebuildDecor.Layout(site, phase, World.RebuildState.Of(site.Id)?.Stage ?? 0, obstacles, map.Roads, doors, avoid,
                    landmark.Select(RebuildDecor.BoxOf).ToList()));
                // V2.96 (décision de Damien du 3 décembre 2026) : des ruines devant chaque porte fermée du lieu qui n'est celle d'aucun bâtiment.
                if (phase == RebuildPhase.Rebuilt) continue;
                foreach (string id in site.RebuiltDoors)
                    foreach (MapDoor door in map.Doors)
                        if (door.Id == id && door.Building is null) spots.AddRange(RebuildDecor.DoorRuins(site, door.X, door.Z));
            }
            return spots;
        }

        /// <summary>
        /// V2.25.2 : le passage dont <paramref name="obstacle"/> est la porte est-il ouvert pour de bon (registre du monde) ? Vrai dès que
        /// la quête l'ouvre, avant même que l'obstacle disparaisse (à la session suivante) : la barrière du moulin s'ouvre alors.
        /// </summary>
        public bool GateOpen(string obstacle)
        {
            foreach (var p in _zone.Passages)
                if (p.Obstacle == obstacle) return World.IsPassageOpen(p.Id);
            return false;
        }

        /// <summary>
        /// Sous-lot 12.9d : carte de la zone pour la session ouverte (décor de son espace : une porte ouverte n'y est plus ; lieux nommés).
        /// Recalculée à chaque nouvelle session. Sous-lot V2.28b (3) : une zone à plusieurs secteurs a la carte et le décor de son aire entière
        /// (gardés d'un passage à l'autre). Sous-lot V2.28c : une aire plus grande qu'une fenêtre (<see cref="AdventureMap.WindowMeters"/>,
        /// la surface étendue des Vallons) a la carte et le décor d'une <b>fenêtre</b> autour du secteur du personnage (son carré et
        /// <see cref="AdventureMap.WindowMarginMeters"/> m autour, coupés à l'aire : la session du secteur, marge comprise, y tient) ; elle
        /// change quand il passe dans un autre secteur (mini-carte repeinte et décor refait à ce moment-là, coût borné). La carte de l'aire
        /// entière : <see cref="RegionMap"/>.
        /// </summary>
        public AdventureMap Map
        {
            get
            {
                CombatSpace? area = World.AreaSpace;
                CombatSpace space = area ?? World.Zone.Setup.Space ?? throw new InvalidOperationException("Zone sans espace.");
                string? sector = area != null && AdventureMap.Wide(area) ? WindowSector() : null;
                if (_map is null || _mapSession != Opened || _mapSector != sector || !CombatDisplay.SameSpace(_mapSpace, space))   // sous-lot V2.28b (2b) : comme Paths
                {
                    if (sector != null && World.SectorRect(sector) is { } rect)
                    {
                        _map = BuildMap(AdventureMap.WindowOf(space, rect));
                        _map.Whole = WholeMap(space);   // relief et ombrage d'après l'aire entière : sans couture d'une fenêtre à l'autre
                    }
                    else
                    {
                        _map = BuildMap(space);
                        sector = null;   // relecture de la PR #166 : aucun secteur gardé sans fenêtre
                    }
                    _mapSession = Opened;
                    _mapSpace = space;
                    _mapSector = sector;
                    MapChanges++;
                }
                return _map;
            }
        }

        /// <summary>
        /// Sous-lot V2.28c : carte de l'aire entière (la grande carte), égale à <see cref="Map"/> tant que l'aire tient dans une fenêtre. Son
        /// image reste bornée (<see cref="MapPainter.Size"/> : au plus 2 048 pixels de côté).
        /// </summary>
        public AdventureMap RegionMap
        {
            get
            {
                AdventureMap map = Map;
                return _mapSector is null ? map : WholeMap(_mapSpace!);
            }
        }

        private AdventureMap WholeMap(CombatSpace space)
        {
            if (_regionMap is null || _regionSession != Opened || !CombatDisplay.SameSpace(_regionSpace, space))
            {
                _regionMap = BuildMap(space);
                _regionMap.KeepClear = CountrysideClear();   // V3.29.2 : ce dont la rase campagne s'écarte
                _regionSession = Opened;
                _regionSpace = space;
            }
            return _regionMap;
        }

        private string? _mapSector;

        /// <summary>
        /// Revue Codex de la PR #166 (1er tour) : nombre de cartes faites (une nouvelle session, une nouvelle fenêtre). L'affichage refait son
        /// décor quand il change, même sans rebranchement du moteur (la fenêtre change passé l'hystérésis, après le passage).
        /// </summary>
        public int MapChanges { get; private set; }

        /// <summary>V3.05 (6e partie) : secteur de la fenêtre de la carte en cours (null : pas de fenêtre).</summary>
        public string? MapSector => Map is not null ? _mapSector : null;

        /// <summary>
        /// V3.05 (6e partie) : secteur de la fenêtre que la carte prendrait avec le personnage en (<paramref name="x"/>, <paramref name="z"/>)
        /// (m) ; null hors d'une grande aire.
        /// </summary>
        public string? WindowSectorAt(double x, double z)
        {
            CombatSpace? area = World.AreaSpace;
            if (area is null || !AdventureMap.Wide(area)) return null;
            string? sector = World.SectorAt(new GroundVector(Fixed.FromRaw(checked((long)Math.Round(x * 10000))), Fixed.FromRaw(checked((long)Math.Round(z * 10000)))));
            return sector != null && World.SectorRect(sector) is not null ? sector : null;
        }

        /// <summary>
        /// V3.05 (6e partie) : carte de la fenêtre du secteur <paramref name="sector"/> de l'aire en cours, telle que <see cref="Map"/> la
        /// donnerait le personnage entré dans ce secteur (même session) : pour préparer son sol en marchant vers elle. Rien ne change dans
        /// l'aventure (la carte en cours reste gardée). Null hors d'une grande aire ; un secteur inconnu est refusé (ArgumentException).
        /// </summary>
        public AdventureMap? WindowMap(string sector)
        {
            if (sector is null) throw new ArgumentNullException(nameof(sector));
            CombatSpace? area = World.AreaSpace;
            if (area is null || !AdventureMap.Wide(area) || World.SectorRect(sector) is not { } rect) return null;
            AdventureMap map = BuildMap(AdventureMap.WindowOf(area, rect));
            map.Whole = WholeMap(area);
            return map;
        }

        /// <summary>
        /// Sous-lot V2.28c : secteur de la fenêtre de la carte. Relecture indépendante de la PR #166 : celui de la fenêtre en cours n'est
        /// gardé que dans la même session (après un voyage, une halte ou une reprise, il est recalculé) ; hystérésis : il reste tant que le
        /// personnage est à moins de <see cref="AdventureMap.WindowKeepMeters"/> m de son carré (passé dans le secteur voisin, la fenêtre ne
        /// change qu'une fois le personnage bien avancé). Sans secteur (reprise d'un passage), celui de la fenêtre, sinon celui du cœur.
        /// </summary>
        private string? WindowSector()
        {
            string? kept = _mapSession == Opened ? _mapSector : null;
            string? sector = World.Sector ?? kept ?? World.HomeSector;
            if (kept != null && sector != kept && Me is GroundVector me && World.SectorRect(kept) is { } k
                && AdventureMap.Within(k, me, AdventureMap.WindowKeepMeters)) sector = kept;
            return sector != null && World.SectorRect(sector) is not null ? sector : null;
        }
        private AdventureMap? _regionMap;
        private int _regionSession = -1;
        private CombatSpace? _regionSpace;

        private AdventureMap BuildMap(CombatSpace space) =>
            new AdventureMap(space,
                        _zone.Places.Select(p => new MapPlace(p.Id, p.Name, Meters(p.Min.X), Meters(p.Min.Z), Meters(p.Max.X), Meters(p.Max.Z),
                            PlaceLevels.StartOf(_zone, p))),   // V3.16 : niveau de départ du lieu, montré sur la carte
                        Roads(Reflected),   // V2.51 : dans l'Envers, les routes de la surface (cases en reflet)
                        // Vallons agrandis : là où l'on s'arrête (PNJ, points sûrs, ateliers, nœuds de récolte) reste dégagé des champs.
                        Npcs().Select(n => (n.X, n.Z)).Concat(SafePoints().Select(s => (s.X, s.Z))).Concat(Workshops().Select(w => (w.X, w.Z)))
                            .Concat(Nodes().Select(n => (n.X, n.Z))).Concat(Doors().Select(d => (d.X, d.Z))),
                        VisibleDoors.Select(d => new MapDoor(d.Id, d.Name, d.Building, Meters(d.Position.X), Meters(d.Position.Z),
                            _zones.Any(z => z.Id == d.To && !z.Sheltered), d.Kind, d.Water)), _zone.Indoor,   // V2.47.2 : et son genre (ascenseur, échelles) ; V2.50.1b : son eau
                        // Sous-lot V1.6 : les PNJ qui parlent dans une pièce y ont leur corps (décor des intérieurs).
                        // Sous-lot V2.3.1 : et ceux qui y passent dans la journée (leur corps attend à la porte, caché, quand ils sont ailleurs).
                        _zone.Indoor ? NpcStage().Select(n => (n.Id, n.X, n.Z)) : null,
                        // V2.25.2 : la porte du moulin, fermée ou ouverte (sa barrière reste dans le décor).
                        _zone.Passages.Select(p => _zone.Setup.Space?.Obstacles.FirstOrDefault(o => o.Id == p.Obstacle)).Where(o => o != null)!,
                        // Sous-lot V2.27 : la grille de la région (chargement du terrain par cases), pas pour un intérieur.
                        _zone.Indoor ? null : _zone.Region,
                        // Chantier V2.46 : un dessous (la grotte de la cascade) est dessiné en grotte, à l'abri.
                        _zone.Underground,
                        // V2.51 : l'Envers, reflet de la région (ses routes sont celles de la surface, voir Roads).
                        _zone.Envers,
                        // V2.52b : les secrets de la zone (coffres, stèles), dessinés dans le décor.
                        _zone.Secrets.Select(x => new MapSecret(x.Id, x.Kind, Meters(x.Position.X), Meters(x.Position.Z))),
                        // V3.05 (8e partie) (relecture indépendante de la PR #329) : le relief aplani aux places qui ne changent pas avec l'heure
                        // (PNJ à leur place de jour) : une zone revisitée à une autre heure garde son relief, qui peut être repris.
                        NpcsByDay().Select(n => (n.X, n.Z)).Concat(SafePoints().Select(s => (s.X, s.Z))).Concat(Workshops().Select(w => (w.X, w.Z)))
                            .Concat(Nodes().Select(n => (n.X, n.Z))).Concat(Doors().Select(d => (d.X, d.Z)))
                            // Essai du 23 décembre 2026 (« des cylindres orange flottent à droite de l'étal ») : le Bourg est en pente là où sont les
                            // échoppes ; le sol montait de 0,8 m à côté de la boulangerie et enterrait son panier : seuls les pains dépassaient.
                            // Chaque étal a son replat, comme les PNJ et les ateliers.
                            .Concat(_stallsBook is null ? Enumerable.Empty<(double, double)>()
                                : _stallsBook.Stalls.Where(s => s.Zone == _zone.Id).Select(s => (Meters(s.At.X), Meters(s.At.Z)))),
                        _stallsBook is null ? null : new StallGround(_stallsBook.Stalls.Where(s => s.Zone == _zone.Id)));

        private static double Meters(Fixed f) => f.Raw / 10000.0;

        /// <summary>V2.51 : la zone de la surface que la zone en cours reflète (dans l'Envers), sinon la zone en cours.</summary>
        private ZoneDefinition Reflected => _zone.Mirror is ZoneMirror m ? _zones.FirstOrDefault(z => z.Id == m.Of) ?? _zone : _zone;

        /// <summary>
        /// Interface V2.1 : position du personnage en mètres pour centrer la mini-carte à chaque image, sans construire la liste des repères
        /// (<see cref="MapMarkers"/>, rafraîchie moins souvent par l'affichage). Faux si le personnage n'est pas sur le terrain.
        /// </summary>
        public bool TryPlayerPosition(out double x, out double z)
        {
            if (Me is GroundVector me)
            {
                x = Meters(me.X);
                z = Meters(me.Z);
                return true;
            }
            x = z = 0;
            return false;
        }

        /// <summary>Vallons agrandis : routes de la zone, en mètres, pour la carte peinte et le décor.</summary>
        public static IReadOnlyList<StyleRoad> Roads(ZoneDefinition zone) =>
            (zone ?? throw new ArgumentNullException(nameof(zone))).Roads
                .Select(r => new StyleRoad(r.Id, r.Points.Select(p => (Meters(p.X), Meters(p.Z))).ToList(), Meters(r.Width), r.Kind == RoadKind.Cobble)).ToList();

        /// <summary>
        /// Sous-lot 12.9d : repères fixes de la carte : PNJ, points sûrs, ateliers, nœuds de récolte, puis le personnage (s'il est dans la zone)
        /// et l'objectif de l'étape en cours (<see cref="Objective"/>).
        /// </summary>
        public IReadOnlyList<MapMarker> MapMarkers()
        {
            var list = new List<MapMarker>();
            list.AddRange(Npcs().Select(n => new MapMarker(MapMarkerKind.Npc, n.Name, n.X, n.Z)));
            list.AddRange(SafePoints().Select(s => new MapMarker(MapMarkerKind.SafePoint, s.Name, s.X, s.Z)));
            list.AddRange(Workshops().Select(w => new MapMarker(MapMarkerKind.Workshop, w.Name, w.X, w.Z)));
            list.AddRange(Nodes().Where(n => n.Present).Select(n => new MapMarker(MapMarkerKind.Node, n.Name, n.X, n.Z)));   // saisons (revue Codex de la PR #168) : pas les nœuds hors saison
            list.AddRange(Doors().Select(d => new MapMarker(MapMarkerKind.Door, d.Name, d.X, d.Z)));
            if (Me is GroundVector me) list.Add(new MapMarker(MapMarkerKind.Player, Text("text.ui.map.you"), Meters(me.X), Meters(me.Z)));
            if (Objective is MapMarker objective) list.Add(objective);
            if (Destination is MapMarker destination) list.Add(destination);
            list.AddRange(WorldBossMarkers());   // V3.23.12
            return list;
        }

        /// <summary>V2.99 : point sûr du Bourg d'Aube (les Vallons), lieu à trouver tant qu'il n'est pas découvert.</summary>
        public const string TownSafePoint = "place_du_bourg";

        /// <summary>
        /// V2.99 (décision de Damien du 3 décembre 2026, défaut 22 de l'essai du même jour : « le Bourg, à 1 km à l'ouest, est introuvable à pied
        /// en début de partie ») : tant que le point sûr du Bourg d'Aube n'est pas découvert, son repère (nom du lieu « bourg » de la région, sinon
        /// celui du point sûr), montré sur la boussole et sur les cartes à travers le brouillard. Null dans un intérieur, dans une zone sans ce
        /// point sûr, ou une fois le Bourg découvert.
        /// </summary>
        public MapMarker? Destination
        {
            get
            {
                if (Indoors || !(_zone.SafePoints.FirstOrDefault(p => p.Id == TownSafePoint) is SafePoint town) || World.IsDiscovered(_zone, town.Id)) return null;
                string name = RegionMap.Places.FirstOrDefault(p => p.Id == "bourg")?.Name ?? town.Name;
                return new MapMarker(MapMarkerKind.Destination, name, Meters(town.Position.X), Meters(town.Position.Z));
            }
        }

        /// <summary>
        /// Sous-lot 12.9d : où mène l'étape en cours de la quête suivie (sous-lot V1.6 : <see cref="Followed"/>), d'après les données : lieu à
        /// atteindre (son centre), créature à vaincre (sa place ; la plus proche de sa famille), PNJ à qui parler ou livrer, fait appris d'un PNJ
        /// (le PNJ dont une réponse l'apprend) ou par la victoire sur un chef (sa première forme), passage ouvert par un PNJ. Un PNJ d'une autre
        /// zone (un intérieur) : la porte qui y mène ; dans un intérieur, la porte de sortie. Null sans étape, ou sans lieu connu.
        /// </summary>
        public MapMarker? Objective
        {
            get
            {
                Narrative? n = World.Narrative;
                if (n is null || !(Followed is JournalEntry followed) || !(n.CurrentStep(followed.Id) is QuestStep step)) return null;
                string label = Text("text.ui.map.objective");
                MapMarker At(GroundVector p) => new MapMarker(MapMarkerKind.Objective, label, Meters(p.X), Meters(p.Z));
                var o = step.Objective;
                Npc? npc = NpcOf(step);   // PNJ visé, où qu'il vive
                // V3.06 (essai joué du 8 décembre 2026 : l'étoile montrait Maëlle alors qu'il fallait d'abord du minerai à la carrière) : ce
                // qu'il faut d'abord se procurer pour l'étape (objet à livrer, ferrure à poser…) : l'étoile mène à sa source.
                if (World.InStoryZone && FirstNeed(o) is MapMarker need) return need;
                // Sous-lot V2.3.1 : là où le PNJ se tient à cette heure (il change de lieu dans sa journée).
                string? npcZone = npc is null ? null : World.NpcZone(npc);
                if (npc != null && npcZone == HereKey) return At(World.NpcPosition(npc));
                // Intérieurs : le PNJ est dans une pièce dont une porte est ici ; sinon, dans une pièce, la porte de sortie.
                if (npcZone != null && _zone.Doors.FirstOrDefault(d => d.To == npcZone) is Door toNpc) return At(toNpc.Position);
                // Sous-lot V1.7 : une pièce derrière une autre (les archives, derrière la guilde) : la porte de la pièce qui y mène.
                if (npcZone != null && _zone.Doors.FirstOrDefault(d => _zones.FirstOrDefault(z => z.Id == d.To)?.Doors.Any(x => x.To == npcZone) == true) is Door via)
                    return At(via.Position);
                if (!World.InStoryZone)
                {
                    // Relecture de la PR #79 : un rang de guilde à atteindre n'est nulle part (pas d'étoile sur la porte).
                    if (o.Kind == ObjectiveKind.Collect || o.Kind == ObjectiveKind.Equipped || o.Kind == ObjectiveKind.GuildRank || o.Kind == ObjectiveKind.CraftQuality || _zone.Doors.Count == 0) return null;
                    return At(_zone.Doors[0].Position);
                }
                switch (o.Kind)
                {
                    case ObjectiveKind.Reach when _zone.Places.FirstOrDefault(p => p.Id == o.Id) is Place place:
                        return new MapMarker(MapMarkerKind.Objective, label, (Meters(place.Min.X) + Meters(place.Max.X)) / 2, (Meters(place.Min.Z) + Meters(place.Max.Z)) / 2);
                    case ObjectiveKind.Defeat when _zone.Populations.FirstOrDefault(p => p.Creature == o.Id)?.Template.Placement is CombatantPlacement at:
                        return At(at.Position);
                    case ObjectiveKind.DefeatFamily:
                        GroundVector from = Me ?? _zone.Entry.Position;
                        // Revue Codex de la PR #99 : la plus proche parmi celles qu'on peut trouver à cette heure (pas un loup de la nuit en plein
                        // jour) ; aucune : la plus proche de toutes.
                        CombatantPlacement? Nearest(IEnumerable<Population> among) => among.Select(p => p.Template.Placement)
                            .Where(x => x != null).OrderBy(x => Distance2(from, x!.Position)).FirstOrDefault();
                        var family = _zone.Populations.Where(p => p.Family == o.Id).ToList();
                        CombatantPlacement? nearest = Nearest(family.Where(p => World.IsAvailable(p))) ?? Nearest(family);
                        return nearest is null ? null : At(nearest.Position);
                    case ObjectiveKind.Fact when _zone.Bosses.FirstOrDefault(b => b.Fact == o.Id) is { } boss && boss.Forms[0].Placement is CombatantPlacement chef:
                        return At(chef.Position);
                    case ObjectiveKind.Collect:
                        // V3.06 : un objet à récolter ou à fabriquer : sa source la plus proche.
                        return SourceOf(o.Id, o.Value, 0);
                    case ObjectiveKind.Practice when o.Id != "drink":
                        // V2.99 (défaut 7 de l'essai du 3 décembre 2026 : « aucun loup trouvé derrière le moulin ») : les gestes du réveil se font
                        // sur les loups du moulin : le plus proche en vie, sinon sa place.
                        return OpeningWolf() is GroundVector wolf ? At(wolf) : null;
                    case ObjectiveKind.Purify:
                        // Sous-lot V2.6.1 : la cicatrice de cette faille la plus proche ; aucune : pas d'étoile (la quête attend la prochaine).
                        GroundVector me = Me ?? _zone.Entry.Position;
                        ScarView? scar = World.Scars.Where(v => v.Event.Id == o.Id).OrderBy(v => Distance2(me, v.Position)).ThenBy(v => v.Key, StringComparer.Ordinal).FirstOrDefault();
                        return scar is null ? null : At(scar.Position);
                }
                return null;
            }
        }

        /// <summary>PNJ que vise l'étape <paramref name="step"/> (lui parler, lui livrer, apprendre de lui, passer grâce à lui), où qu'il vive ; null sinon.</summary>
        private Npc? NpcOf(QuestStep step)
        {
            var o = step.Objective;
            return o.Kind switch
            {
                ObjectiveKind.Talk => _story.Npc(o.Id),
                ObjectiveKind.Deliver => _story.Npc(o.Npc!),
                // V3.25.4 : une pièce d'une grande commande : le prévôt du marché ; une fête d'occasion à célébrer : qui la célèbre.
                ObjectiveKind.Fact => NpcWith(EffectKind.SetFact, o.Id) ?? GrandPartNpc(o.Id)
                    ?? (_story.Occasions.FirstOrDefault(f => f.Occasion!.Done == o.Id) is Festival feast ? NpcWith(EffectKind.Celebrate, feast.Id) : null),
                ObjectiveKind.Passage => NpcWith(EffectKind.OpenPassage, o.Id),
                _ => null,
            };
        }

        /// <summary>
        /// V3.06 : ce qui manque d'abord pour l'étape <paramref name="o"/> (les objets que le PNJ prend : livraison, ou réponse qui ouvre le
        /// passage) : où se le procurer ; null si rien ne manque, ou sans source connue ici.
        /// </summary>
        private MapMarker? FirstNeed(Objective o)
        {
            IEnumerable<StoryEffect> takes = o.Kind == ObjectiveKind.Deliver ? o.Delivery
                : o.Kind == ObjectiveKind.Passage ? PassageEffects(o.Id)
                : Enumerable.Empty<StoryEffect>();
            foreach (StoryEffect e in takes)
                if (e.Kind == EffectKind.TakeItem && SourceOf(e.Id, e.Value, 0) is MapMarker source) return source;
            return null;
        }

        /// <summary>
        /// V3.11 (essai joué du 9 décembre 2026, défaut 7 : « le journal ne compte pas les minerais ») : ce qu'il faut réunir pour l'étape en
        /// cours de la quête <paramref name="quest"/> (objets que le PNJ prend : livraison, ou réponse qui ouvre le passage), compté dans le
        /// sac : « Ferrure 0/1 · Minerai de fer 2/3 ». Pour un objet qui se fabrique et qui manque, les composants de sa première recette,
        /// un seul niveau. Null sans rien à réunir. Lu à chaque ouverture du journal (le sac
        /// change sans que l'histoire change).
        /// </summary>
        public string? StepNeeds(string quest)
        {
            Narrative? n = World.Narrative;
            if (n is null || quest is null || !n.IsActive(quest) || n.IsChoosingReward(quest) || !(n.CurrentStep(quest) is QuestStep step)) return null;
            Objective o = step.Objective;
            IEnumerable<StoryEffect> takes = o.Kind == ObjectiveKind.Deliver ? o.Delivery
                : o.Kind == ObjectiveKind.Passage ? PassageEffects(o.Id)
                : Enumerable.Empty<StoryEffect>();
            var parts = new List<string>();
            foreach (StoryEffect e in takes)
            {
                if (e.Kind != EffectKind.TakeItem || e.Value <= 0) continue;
                long have = World.Inventory.Available(e.Id);
                parts.Add(ItemName(e.Id) + " " + Math.Min(have, e.Value) + "/" + e.Value);
                if (have >= e.Value) continue;
                // Relecture indépendante de la PR V3.11 : la première recette de l'objet, où que l'on soit (le compte ne change pas en
                // entrant dans une maison).
                Recipe? recipe = _crafting.Recipes.FirstOrDefault(r => r.Output.Item == e.Id && r.Output.Count > 0);
                if (recipe is null) continue;
                long missing = e.Value - have;
                long crafts = missing / recipe.Output.Count + (missing % recipe.Output.Count == 0 ? 0 : 1);
                foreach ((string input, int count) in recipe.Inputs)
                {
                    if (count <= 0) continue;
                    long need = crafts > long.MaxValue / count ? long.MaxValue : count * crafts;
                    parts.Add(ItemName(input) + " " + Math.Min(World.Inventory.Available(input), need) + "/" + need);
                }
            }
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        /// <summary>
        /// V3.06 (relecture indépendante de la PR #330 : l'étoile est relue à chaque image) : effets de la réponse qui ouvre le passage
        /// <paramref name="passage"/> (cherchée une fois dans les dialogues), vide sans elle.
        /// </summary>
        private IReadOnlyList<StoryEffect> PassageEffects(string passage)
        {
            if (!_passageEffects.TryGetValue(passage, out IReadOnlyList<StoryEffect>? effects))
                _passageEffects[passage] = effects = _story.Dialogues.SelectMany(d => d.Nodes).SelectMany(n => n.Choices)
                    .FirstOrDefault(c => c.Effects.Any(e => e.Kind == EffectKind.OpenPassage && e.Id == passage))?.Effects ?? Array.Empty<StoryEffect>();
            return effects;
        }

        private readonly Dictionary<string, IReadOnlyList<StoryEffect>> _passageEffects = new Dictionary<string, IReadOnlyList<StoryEffect>>(StringComparer.Ordinal);

        /// <summary>
        /// V3.06 : où se procurer ce qui manque pour avoir <paramref name="count"/> <paramref name="item"/> : le nœud de récolte de l'objet le
        /// plus proche (de saison, prêt de préférence) ; pour un objet qui se fabrique, la source de ce qui manque de ses composants, puis
        /// l'atelier de la recette. Null si le sac en a assez, ou sans source dans la zone.
        /// </summary>
        /// <remarks>Revue Codex de la PR #330 : les quantités se multiplient d'une recette à l'autre ; elles sont bornées (jamais de dépassement).</remarks>
        private MapMarker? SourceOf(string item, long count, int depth)
        {
            int have = World.Inventory.Available(item);   // relecture indépendante de la PR #330 : comme la livraison (ni réservés, ni gardés)
            if (have >= count || depth > 3 || !World.InStoryZone) return null;
            string label = Text("text.ui.map.objective");
            GroundVector from = Me ?? _zone.Entry.Position;
            GatheringNode? node = _crafting.Nodes.Where(n => n.Item == item && World.NodeHere(n) && World.NodeInSeason(n.Id))
                .OrderBy(n => World.IsNodeReady(n.Id) ? 0 : 1).ThenBy(n => Distance2(from, n.Position)).ThenBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
            if (node != null) return new MapMarker(MapMarkerKind.Objective, label, Meters(node.Position.X), Meters(node.Position.Z));
            // Relecture indépendante de la PR #330 : la première recette de l'objet dont l'atelier est dans cette zone.
            foreach (Recipe recipe in _crafting.Recipes.Where(r => r.Output.Item == item && r.Output.Count > 0))
            {
                if (!(_zone.Places.FirstOrDefault(p => p.Id == recipe.Place) is Place place)) continue;
                long crafts = (count - have) / recipe.Output.Count + ((count - have) % recipe.Output.Count == 0 ? 0 : 1);
                foreach ((string input, int n) in recipe.Inputs)
                    if (SourceOf(input, n <= 0 ? 0 : crafts > long.MaxValue / n ? long.MaxValue : n * crafts, depth + 1) is MapMarker part) return part;
                return new MapMarker(MapMarkerKind.Objective, label, (Meters(place.Min.X) + Meters(place.Max.X)) / 2, (Meters(place.Min.Z) + Meters(place.Max.Z)) / 2);
            }
            return null;
        }

        /// <summary>
        /// V2.99 (défaut 7) : place du loup du moulin (<see cref="WorldSession.OpeningWolves"/>) le plus proche du personnage : sa vie en cours
        /// là où elle est, sinon (morte, pas encore revenue) la place de sa population. Null sans ces loups dans la zone.
        /// </summary>
        private GroundVector? OpeningWolf()
        {
            GroundVector from = Me ?? _zone.Entry.Position;
            IReadOnlyList<string> fighters = World.Zone.Engine.CombatantIds;
            GroundVector? best = null;
            long bestDistance = long.MaxValue;
            foreach (Population p in _zone.Populations)
            {
                if (Array.IndexOf(WorldSession.OpeningWolves, p.Creature) < 0) continue;
                GroundVector? at = p.Template.Placement?.Position;
                string life = World.CurrentCreature(p.Creature);
                if (fighters.Contains(life) && World.Zone.Engine.View(life) is CombatantView v && v.IsPresent && !v.IsDead && v.Position is GroundVector live) at = live;
                if (!(at is GroundVector place)) continue;
                long d = Distance2(from, place);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = place;
                }
            }
            return best;
        }

        /// <summary>Premier PNJ (ordre de l'histoire) dont une réponse de dialogue a l'effet <paramref name="kind"/> sur <paramref name="id"/>.</summary>
        private Npc? NpcWith(EffectKind kind, string id) => _story.Npcs.FirstOrDefault(npc =>
            _story.Dialogues.FirstOrDefault(d => d.Id == npc.Dialogue) is Dialogue dialogue
            && dialogue.Nodes.Any(node => node.Choices.Any(c => c.Effects.Any(e => e.Kind == kind && e.Id == id))));

        /// <summary>V3.25.4 : le prévôt du marché, si <paramref name="fact"/> est celui d'une pièce d'une grande commande ; sinon null.</summary>
        private Npc? GrandPartNpc(string fact) =>
            _stallsBook is EdS.Data.Stalls.StallsBook b && b.Provost is string who && b.GrandOrders.Any(g => g.Parts.Any(p => p.Fact == fact)) ? _story.Npc(who) : null;

        /// <summary>Atelier où se trouve le personnage (nom), ou null.</summary>
        public string? WorkshopHere => Me is GroundVector p && World.InStoryZone
            && _zone.PlacesAt(p).FirstOrDefault(place => _crafting.Recipes.Any(r => r.Place == place.Id)) is Place here ? here.Name : null;

        /// <summary>Lieu où se trouve le personnage (nom), ou le nom de la zone.</summary>
        public string PlaceName => Me is GroundVector p && _zone.PlacesAt(p).FirstOrDefault() is Place place ? place.Name : _zone.Name;

        /// <summary>
        /// Sous-lot V1.8 (zones en mélange) : niveau minimum du lieu où se trouve le personnage, et niveau de ses créatures pour lui (le niveau
        /// d'entrée de la session : le minimum du lieu, ou le sien moins le réglage de facilité s'il est plus fort) ; null sans réglage (un
        /// intérieur, une zone sans mélange).
        /// </summary>
        public (int Min, int Creatures)? PlaceLevel =>
            Me is GroundVector p && _zone.Scaling is ZoneScaling s
                ? (_zone.MinLevelAt(p), s.CreatureLevel(_zone.MinLevelAt(p), World.EnteredLevel))
                : ((int, int)?)null;

        /// <summary>
        /// Sous-lot V1.8 : nom du lieu et son niveau pour l'affichage. V3.16 (décision de Damien du 11 décembre 2026, défaut 19 de l'essai
        /// complet du 10 décembre) : le niveau de départ du lieu (« Village · niveau 1+ »), et non plus celui de ses créatures pour ce
        /// personnage (qui s'ajustent toujours à lui : un héros de niveau 25 lisait « niveau 23 » partout, le village compris).
        /// </summary>
        public string PlaceLabel => PlaceLevel is (int min, int _) ? PlaceLevels.Label(Text("text.ui.place_level"), PlaceName, min) : PlaceName;

        /// <summary>Essai réaliste 6 : nom de la zone (« Vallons d'Aube »), sous le nom du lieu près de la petite carte.</summary>
        public string ZoneName => _zone.Name;

        /// <summary>
        /// Heure du monde affichée sous la boussole (« jour 1, 08 h 30 »). V2.95 (essai joué du 2 décembre 2026, défaut 33 : « jour 0 » dans une nouvelle partie) :
        /// les jours se comptent à partir de 1 pour le joueur ; le temps du monde (et ses journaux) reste compté à partir de 0.
        /// </summary>
        public string TimeOfDay
        {
            get
            {
                WorldTime t = World.Zone.Time;
                return string.Format(CultureInfo.InvariantCulture, "jour {0}, {1:00} h {2:00}", t.Day + 1, t.Minute / 60, t.Minute % 60);
            }
        }

        /// <summary>
        /// Sous-lot V2.10 (demande du 8 novembre 2026) : saison des tenues des villageois, celle du calendrier du jeu (affichage seulement ;
        /// le cœur reste maître du temps du monde).
        /// </summary>
        public WardrobeSeason WardrobeSeason => (WardrobeSeason)World.SeasonIndex;   // saisons : la saison réelle quand l'hôte fournit la date

        /// <summary>
        /// Saisons (décision de Damien du 15 novembre 2026 : le serveur fait foi) : l'hôte (ou le serveur) fournit l'instant UTC
        /// <paramref name="unixSeconds"/> ; le cœur n'en lit jamais. Gardé pour les sessions suivantes (portes, voyages, reprises).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Instant hors bornes : rien ne change.</exception>
        public void SetCivilTime(long unixSeconds)
        {
            World.SetCivilTime(unixSeconds);
            _civilUtc = unixSeconds;
        }

        /// <summary>Saisons : état de la saison réelle (transition, glace) pour le rendu, ou null sans date fournie.</summary>
        public SeasonState? CivilSeason => World.CivilSeason;

        /// <summary>V3.27.1 : la saison des Vallons, même vue d'une pièce, d'un dessous ou de l'Envers : la carte peinte du dehors en prend la teinte.</summary>
        public SeasonLook SeasonOutside =>
            World.CivilSeason is SeasonState s ? SeasonLook.Of(s).WithSnow(World.Seasons?.Snow, World.CivilDay) : SeasonLook.Steady(World.SeasonIndex);

        /// <summary>Saisons : paramètres de rendu de la saison (teinte, neige, glace), affichage seulement.</summary>
        public SeasonLook SeasonShown
        {
            get
            {
                // V2.51b : l'Envers n'a pas de saisons (un automne mort figé) ; V2.44.3 : ni neige ni glace dans une pièce ; V2.45.2 : ni dans
                // un dessous. V3.23.17 : une seule règle avec le réseau (SeasonLook.Displayed).
                SeasonLook look = SeasonOutside;
                return SeasonLook.Displayed(look, World.Definition?.Envers == true, World.Definition?.Sheltered == true);
            }
        }

        /// <summary>Sous-lot V2.10 : une fête bat son plein (les villageois sortent leurs beaux habits).</summary>
        public bool Festive => World.Festival != null;

        /// <summary>Sous-lot V2.10 : saison et jour de la saison (« automne, jour 8 de la saison »).</summary>
        public string CalendarText => string.Format(CultureInfo.InvariantCulture, Text("text.ui.calendar"), Text("text.ui.season." + World.Season),
            World.CivilSeason is SeasonState civil ? civil.Day + 1 : EdS.Data.Story.WorldCalendar.DayOfSeason(World.Zone.Time.Day) + 1);

        /// <summary>
        /// Sous-lot V2.10 : la fête pour l'affichage : en cours (« Fête au bourg : la fête des moissons. »), sinon celle du jour et ses heures,
        /// sinon null.
        /// </summary>
        public string? FestivalText
        {
            get
            {
                if (World.Festival is EdS.Data.Story.Festival now) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.festival.now"), Text(now.Name));
                if (!(World.FestivalToday is EdS.Data.Story.Festival today) || World.Zone.Time.Minute >= today.To)
                    // Fêtes aux vraies dates : la fête du calendrier du moment, dont le contenu reste à écrire, montre seulement son nom.
                    return World.CalendarFestival is EdS.Data.Story.Festival season && season.CalendarOnly
                        ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.festival.calendar"), Text(season.Name)) : null;
                string Hour(int m) => $"{m / 60:00} h {m % 60:00}";
                return string.Format(CultureInfo.InvariantCulture, Text("text.ui.festival.today"), Text(today.Name), Hour(today.From), Hour(today.To));
            }
        }

        /// <summary>Essai réaliste 7 : portée où le Gardien vivant donne sa musique (mètres).</summary>
        public static readonly Fixed BossMusicRange = Fixed.FromInt(25);

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : musique et ambiances) : ce qu'écoutent la musique et les nappes
        /// d'ambiance de l'essai de style. Village : un lieu habité (village, bourg, hameau : <see cref="TownRules.Inhabited"/>) ; combat : un
        /// ennemi vivant à moins de <see cref="RestSafety"/> (la règle de la halte) ; Gardien : une de ses formes vivante à moins de
        /// <see cref="BossMusicRange"/> ; rivière : distance à l'eau (obstacles « riviere… », lac compris ; mètres, 0 dedans, NaN sans eau).
        /// Affichage seulement : rien ne change dans le monde.
        /// </summary>
        /// <summary>Relecture de la PR #114 : contour d'une eau en mètres, fait une fois par obstacle (pas à chaque lecture de l'ambiance).</summary>
        private readonly Dictionary<SpaceObstacle, IReadOnlyList<(double X, double Z)>> _waterShapes = new Dictionary<SpaceObstacle, IReadOnlyList<(double X, double Z)>>();

        private IReadOnlyList<(double X, double Z)> WaterShape(SpaceObstacle water)
        {
            if (_waterShapes.TryGetValue(water, out IReadOnlyList<(double X, double Z)>? shape)) return shape;
            var points = new List<(double X, double Z)>(water.Points.Count);
            foreach (GroundVector q in water.Points) points.Add((q.X.Raw / 10000.0, q.Z.Raw / 10000.0));
            _waterShapes[water] = points;
            return points;
        }

        private readonly List<string> _soundPlaces = new List<string>();

        /// <summary>Revue de la PR #267 : le personnage marche dans l'eau (gué, déversoir), relu par <see cref="SoundBiomeHere"/>.</summary>
        public bool WadingHere { get; private set; }

        /// <summary>
        /// V2.54 (passe son) : le milieu sonore où se trouve le personnage (<see cref="SoundRules.BiomeOf"/>) d'après la zone et les lieux qui
        /// le contiennent ; <paramref name="places"/> : les ambiances de lieu de <see cref="Mood"/>. Affichage seulement.
        /// </summary>
        public SoundBiome SoundBiomeHere(AmbiencePlace places)
        {
            _soundPlaces.Clear();
            if (Me is GroundVector p)
                foreach (Place pl in _zone.Places)
                    if (pl.Contains(p)) _soundPlaces.Add(pl.Id);
            WadingHere = SoundRules.IsWading(_soundPlaces);   // revue de la PR #267 : gués, déversoir
            return SoundRules.BiomeOf(_zone.Id, _zone.Indoor, _zone.Underground, _zone.Envers, places, _soundPlaces);
        }

        public AdventureMood Mood()
        {
            if (!(Me is GroundVector p) || World.IsDefeated) return new AdventureMood(false, false, false, double.NaN);
            // Vallons agrandis : le bourg et le hameau sont habités comme le village.
            // Relecture de la PR #114 : sans LINQ (quatre fois par seconde) : un seul tour des lieux pour le village, les ambiances (V2.9) et
            // la distance à la forge de Maëlle (+∞ sans forge dans la zone).
            double x = p.X.Raw / 10000.0, z = p.Z.Raw / 10000.0;
            bool village = _zone.Indoor;
            AmbiencePlace places = StyleRules.PlaceAmbience((string?)null, _zone.Id, _zone.Indoor);
            if (_zone.Envers) places |= AmbiencePlace.Threshold;   // V2.51b : dans l'Envers, la musique du Seuil
            double forge = double.PositiveInfinity;
            foreach (Place pl in _zone.Places)
            {
                if (pl.Contains(p))
                {
                    village |= TownRules.Inhabited(pl.Id);
                    places |= StyleRules.PlaceAmbience(pl.Id);
                }
                if (pl.Id.StartsWith("forge", StringComparison.Ordinal))
                    forge = Math.Min(forge, StyleRules.RectDistance(x, z, pl.Min.X.Raw / 10000.0, pl.Min.Z.Raw / 10000.0, pl.Max.X.Raw / 10000.0, pl.Max.Z.Raw / 10000.0));
            }
            // Relecture de l'essai 7 : une seule recherche (la plus large), puis la distance de chaque ennemi trouvé.
            bool fighting = false, boss = false;
            long rest2 = checked(RestSafety.Raw * RestSafety.Raw);
            foreach (OtherState o in CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, BossMusicRange))
            {
                if (o.View.Position is GroundVector q)
                {
                    long dx = checked(q.X.Raw - p.X.Raw), dz = checked(q.Z.Raw - p.Z.Raw);
                    if (checked(dx * dx + dz * dz) <= rest2) fighting = true;
                }
                if (IsBoss(o.Id)) boss = true;
                if (boss && fighting) break;
            }
            // Vallons agrandis : la distance à l'eau elle-même (bras de la rivière et lac, obstacles « riviere… »), et non plus au seul lieu
            // « riviere » du village : la rivière s'entend sur toute sa longueur.
            double river = double.NaN;
            foreach (SpaceObstacle water in World.Zone.Setup.Space?.Obstacles ?? Array.Empty<SpaceObstacle>())
            {
                if (!water.Id.StartsWith("riviere", StringComparison.Ordinal)) continue;
                double d = Math.Max(0, -StyleRules.InsideDistance(x, z, WaterShape(water)));
                river = double.IsNaN(river) ? d : Math.Min(river, d);
            }
            double minute = WorldMinute();
            // V3.25.5 : la noce ne s'entend qu'après les vœux : le banquet en grande musique, puis le bal.
            WeddingScene? wedding = WeddingNow;
            if (World.Festival != null && (wedding is null || wedding.Moment == WeddingMoment.Party)) places |= AmbiencePlace.Festival;   // sous-lot V2.10 : la fête s'entend
            if (StyleRules.IsFeast(World.Festival?.Id) || (wedding != null && WeddingLooks.Banquet(wedding, minute))) places |= AmbiencePlace.Feast;
            // V2.45.2 : un dessous est à l'abri comme une pièce (l'affichage n'y montre ni pluie ni ciel), sans être habité comme le village.
            // V2.46 (relecture) : sous terre, la pluie ne s'entend pas non plus (l'ambiance n'a pas de vent à couper).
            double rain = _zone.Underground ? 0 : Weather().Rain / (double)WorldWeather.Scale;
            return new AdventureMood(village, fighting, boss, river, _zone.Sheltered, DayCycle.NightShare(minute), rain,
                places, minute, forge);
        }

        /// <summary>
        /// Sous-lot V2.1 : minute du jour du monde, avec sa fraction ; <paramref name="partialTick"/> (0 à 1) avance d'une part de tick (le
        /// temps écoulé à l'écran depuis le dernier tick) pour que le soleil glisse sans à-coups.
        /// </summary>
        public double WorldMinute(double partialTick = 0) => DayCycle.ExactMinute(World.Zone.Clock, World.Zone.WorldTick, partialTick);

        /// <summary>Sous-lot V2.1 : lumière du monde à l'heure de la partie (nuit bleue et lisible, lanternes, transitions douces).</summary>
        public DayLight Light(double partialTick = 0) => DayCycle.At(WorldMinute(partialTick));

        /// <summary>Sous-lot V2.1 : c'est la nuit du monde (22 h à 5 h) : villageois rentrés, bêtes de la nuit dehors.</summary>
        public bool IsNight => World.Zone.Time.Phase == DayPhase.Night;

        private long _weatherMinute = -1;
        private WeatherState _weather;

        /// <summary>
        /// Sous-lot V2.2 (météo) : le temps qu'il fait dans la zone de l'histoire (<see cref="WorldSession.Weather"/>), relu seulement quand la
        /// minute du monde change (7,5 s de jeu) : aucun calcul ni allocation à chaque image.
        /// </summary>
        public WeatherState Weather()
        {
            WorldTime time = World.Zone.Time;
            long key = time.Day * WorldClock.MinutesPerDay + time.Minute;
            if (key != _weatherMinute)
            {
                _weather = World.Weather;
                _weatherMinute = key;
            }
            // V2.51b : dans l'Envers, le temps des Vallons montré à sa façon (rien ne tombe) ; les cendres et les éclairs suivent SurfaceWeather.
            return _zone.Envers ? WeatherCycle.Typical(EnversLook.ShownWeather(_weather.Kind)) : _weather;
        }

        /// <summary>V2.51b : le temps de la surface (celui des Vallons), même dans l'Envers, pour ses cendres et ses éclairs.</summary>
        public WeatherKind SurfaceWeather
        {
            get
            {
                Weather();
                return _weather.Kind;
            }
        }

        /// <summary>V2.51b : la partie est dans l'Envers (lumière, ciel, matériaux sombres, cendres, bourdon).</summary>
        public bool InEnvers => _zone.Envers;

        /// <summary>Sous-lot V2.2 : ce que le temps change à l'affichage, à l'heure de la partie (<see cref="WeatherCycle.Look"/>).</summary>
        public WeatherLook WeatherLook(double partialTick = 0) => WeatherCycle.Look(Weather(), Light(partialTick));

        /// <summary>Formes du chef de la zone (pour l'affichage).</summary>
        /// <remarks>Sous-lot V1.6 : tous les chefs de la zone (le chef des bandits aussi), y compris une forme revenue sous une nouvelle identité
        /// (revue Codex de la PR #48).</remarks>
        public bool IsBoss(string combatant) => World.IsBossForm(combatant);

        // --- Halte, reprise, sauvegarde ---------------------------------------------------------------------------------

        /// <summary>
        /// Sous-lot V2.28 : le dernier point sûr approché est tenu par la session (<see cref="WorldSession.LastSafePoint"/>) et écrit dans la
        /// sauvegarde (v19) ; un changement est à sauvegarder (la partie relancée reprendra là).
        /// </summary>
        private void TrackSafePoint()
        {
            string? before = _trackedSafePoint;
            World.TrackSafePoint();
            _trackedSafePoint = World.LastSafePoint;
            if (before != null && before != _trackedSafePoint) _dirty = true;
        }

        /// <summary>Dernier point de reprise vu par l'aventure dans la session en cours (null : pas encore regardé).</summary>
        private string? _trackedSafePoint;

        /// <summary>Anneaux de 0,5 m de la règle d'arrivée à un point sûr (<see cref="WorldSession.ArrivalRings"/> dans le jeu).</summary>
        private readonly int _arrivalRings;

        /// <summary>Point sûr où la partie reprendra (le dernier approché, sinon celui où la session a commencé).</summary>
        public string LastSafePoint => _zone.SafePoints.First(s => s.Id == World.LastSafePoint).Name;

        /// <summary>
        /// Halte possible : personnage vivant à <see cref="RestRange"/> d'un point sûr, aucun ennemi vivant à moins de
        /// <see cref="RestSafety"/>, aucun dialogue ouvert.
        /// </summary>
        public bool CanRest => !World.IsDefeated && Me is GroundVector p && World.RestPointNear(p, RestRange) != null   // V2.7 : jamais la planque secrète avant le sentier
            && !CombatDisplay.NearbyEnemies(World.Zone.Engine, World.CombatantId, null, RestSafety).Any() && Dialogue is null;

        /// <summary>
        /// L'arrivée du personnage a été refusée (une créature occupait le point sûr) : il n'est pas dans la zone ; une reprise réessaie.
        /// </summary>
        public bool Stranded
        {
            get
            {
                // Sous-lot V2.28b (2b) : ou un passage de secteur refusé pour de bon : plus de combattant, la reprise au dernier point sûr.
                if (World.SectorRefusal != null) return true;
                CombatantView me = World.Zone.Engine.View(World.CombatantId);
                return !me.IsPresent && !me.HasLeft && me.ArrivalTick is long t && t < World.Zone.Engine.CurrentTick;
            }
        }

        /// <summary>Il faut reprendre : défaite, arrivée refusée, ou fin de la session (durée maximale atteinte).</summary>
        public bool MustContinue => World.IsDefeated || Stranded || Combat.IsFinished;

        /// <summary>
        /// Halte au point sûr proche : sauvegarde, puis nouvelle session à ce point sûr (PV pleins ; niveau, équipement, passages ouverts
        /// pris en compte). Rend faux si la halte n'est pas possible (<see cref="CanRest"/>).
        /// </summary>
        public bool Rest()
        {
            if (!CanRest) return false;
            if (World.HealingForbidden)   // V3.24.4 : « Sans soins » (course héroïque) : pas de halte (PV pleins) tant que la course dure
            {
                Say("text.ui.v3244.heroic.no_rest");
                return false;
            }
            TrackSafePoint();
            World.CampCompanions();   // V3.23 : à la halte, les compagnons tombés se relèvent (lien d'une halte)
            Reopen("text.ui.rested");
            return true;
        }

        /// <summary>Reprise après une défaite ou une fin de session : nouvelle session au dernier point sûr. Rend faux s'il n'y a pas lieu.</summary>
        public bool Continue()
        {
            if (!MustContinue) return false;
            Reopen("text.ui.continued");
            return true;
        }

        private void Reopen(string message)
        {
            WorldSave save = World.Save();
            Write(save);
            // Sous-lot V2.28b : même règle d'arrivée que le jeu relancé (place libre la plus proche si le point sûr est occupé, sinon l'entrée).
            // Relecture indépendante de la PR #156 : le point de reprise est celui que la session tient (toujours un point sûr de sa zone),
            // passé tel quel à la règle : rien ne le remplace en silence par l'entrée ; seule la règle d'arrivée peut y mener (aucune place libre).
            (string? at, GroundVector? place) = WorldSession.SafeArrival(save, _zone, _progression, World.LastSafePoint, ZoneId, _arrivalRings, ClosedAt(save, _zone));
            Open(save, at, null, place);
            Say(message, LastSafePoint);
            AnnounceLearned();
        }

        /// <summary>Sauvegarde l'état actuel (écriture atomique, copie de secours gardée).</summary>
        /// <exception cref="IOException">Disque plein ou inaccessible (de même <see cref="UnauthorizedAccessException"/>).</exception>
        public void Save() => Write(World.Save());

        /// <summary>V3.23.11 : place exacte écrite à la dernière sauvegarde (null : aucune, reprise au point sûr).</summary>
        private GroundVector? _writtenPlace;

        /// <summary>V3.23.11 : distance (m) à la dernière place écrite au-delà de laquelle la sauvegarde automatique se refait.</summary>
        public const int MovedMeters = 10;

        /// <summary>
        /// V3.23.11 : le personnage, présent et vivant, est à plus de <see cref="MovedMeters"/> de la dernière place écrite (sans place écrite :
        /// de la première place vue depuis, prise pour repère ; rien ne se réécrit sans qu'il ait marché).
        /// </summary>
        private bool Moved()
        {
            if (!(Me is GroundVector p)) return false;
            if (!(_writtenPlace is GroundVector w))
            {
                _writtenPlace = p;
                return false;
            }
            long dx = checked(p.X.Raw - w.X.Raw), dz = checked(p.Z.Raw - w.Z.Raw), m = (long)MovedMeters * Fixed.Scale;
            return checked(dx * dx + dz * dz) > checked(m * m);
        }

        private void Write(WorldSave save)
        {
            // Revue Codex de la PR #383 (901ee7b) : sans place écrite (combat, piège…), le repère est la place du héros au moment de l'écriture.
            _writtenPlace = save.Resume?.Position?.At ?? Me;
            string? folder = Path.GetDirectoryName(SavePath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            SaveStore.Write(SavePath, save);
            _dirty = false;
            _sinceSave = 0;
        }
    }
}
