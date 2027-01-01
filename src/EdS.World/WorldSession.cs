using System;
using EdS.Domain.Time;
using System.Collections.Generic;
using System.Linq;
using EdS.Data;
using EdS.Data.Characters;
using EdS.Data.Classes;
using EdS.Data.Crafting;
using EdS.Data.Guild;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Seasons;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Stats;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>Le personnage a gagné de l'expérience (créature vaincue), et peut-être un ou plusieurs niveaux.</summary>
    public sealed class ExperienceGained
    {
        /// <summary>Événement à l'origine du gain (mort d'une créature).</summary>
        public ZoneEvent Source { get; }
        public long Xp { get; }
        public int LevelBefore { get; }
        public int LevelAfter { get; }
        public bool LeveledUp => LevelAfter > LevelBefore;

        internal ExperienceGained(ZoneEvent source, long xp, int before, int after)
        {
            Source = source;
            Xp = xp;
            LevelBefore = before;
            LevelAfter = after;
        }
    }

    /// <summary>Sous-lot 12.3 : butin d'une créature vaincue, rangé dans l'inventaire ou perdu faute de place.</summary>
    public sealed class LootGained
    {
        /// <summary>Événement à l'origine du butin (mort d'une créature).</summary>
        public ZoneEvent Source { get; }
        public string Item { get; }
        public int Count { get; }

        /// <summary>Rangé dans l'inventaire ; faux : inventaire plein, le butin est perdu (rien n'est rangé en partie).</summary>
        public bool Kept { get; }

        /// <summary>Sous-lot V1.3 : propriétés tirées de l'objet tombé (vide pour un objet de base ou nommé).</summary>
        public IReadOnlyList<RolledProperty> Properties { get; }

        internal LootGained(ZoneEvent source, string item, int count, bool kept, IReadOnlyList<RolledProperty>? properties = null)
        {
            Source = source;
            Item = item;
            Count = count;
            Kept = kept;
            Properties = properties ?? Array.Empty<RolledProperty>();
        }
    }

    /// <summary>
    /// Ce qu'un tick de la partie a rapporté au personnage, ce qui a changé dans les populations de la zone (sous-lot 12.4) et dans son
    /// histoire (sous-lot 12.5 : quêtes, faits, découvertes).
    /// </summary>
    public sealed class SessionStep
    {
        public static readonly SessionStep Empty = new SessionStep(Array.Empty<ExperienceGained>(), Array.Empty<LootGained>(), Array.Empty<PopulationEvent>(),
            Array.Empty<StoryEvent>());

        public IReadOnlyList<ExperienceGained> Experience { get; }
        public IReadOnlyList<LootGained> Loot { get; }
        public IReadOnlyList<PopulationEvent> Population { get; }
        public IReadOnlyList<StoryEvent> Story { get; }

        /// <summary>Sous-lot 12.7 : formes du chef arrivées, victoire.</summary>
        public IReadOnlyList<BossEvent> Boss { get; }

        /// <summary>Sous-lot 12.7 : récompenses de la première victoire sur le chef, données à ce tick.</summary>
        public IReadOnlyList<(string Item, int Count)> Rewards { get; }

        /// <summary>Sous-lot 12.7 : le personnage est tombé à ce tick (défaite : la partie reprend au point sûr, sans perte).</summary>
        public bool Defeated { get; }

        /// <summary>Sous-lot V1.4 : usure appliquée à ce tick (fin d'un combat), ou null.</summary>
        public WearReport? Wear { get; }

        /// <summary>Sous-lot V1.8c : bonus finis à ce tick (dans l'ordre des places), qui ont quitté leur place.</summary>
        public IReadOnlyList<BoonExpired> BoonsExpired { get; }

        /// <summary>Sous-lot V2.5 : annonces des événements du monde à ce tick (annonce, départ, vague, issue, récompense).</summary>
        public IReadOnlyList<WorldEventNotice> Events { get; }

        public bool IsEmpty => Experience.Count == 0 && Loot.Count == 0 && Population.Count == 0 && Story.Count == 0 && Boss.Count == 0 && Rewards.Count == 0 && !Defeated
            && Wear is null && BoonsExpired.Count == 0 && Events.Count == 0;

        internal SessionStep(IReadOnlyList<ExperienceGained> experience, IReadOnlyList<LootGained> loot, IReadOnlyList<PopulationEvent> population,
            IReadOnlyList<StoryEvent> story, IReadOnlyList<BossEvent>? boss = null, IReadOnlyList<(string, int)>? rewards = null, bool defeated = false,
            WearReport? wear = null, IReadOnlyList<BoonExpired>? boonsExpired = null, IReadOnlyList<WorldEventNotice>? events = null)
        {
            Events = events ?? Array.Empty<WorldEventNotice>();
            BoonsExpired = boonsExpired ?? Array.Empty<BoonExpired>();
            Wear = wear;
            Experience = experience;
            Loot = loot;
            Population = population;
            Story = story;
            Boss = boss ?? Array.Empty<BossEvent>();
            Rewards = rewards ?? Array.Empty<(string, int)>();
            Defeated = defeated;
        }
    }

    /// <summary>
    /// Sous-lot 12.2 : une partie en solo. Elle reprend la sauvegarde (temps du monde, registre, personnage), ouvre une session de la zone
    /// (session suivante), y fait entrer le personnage et lui donne l'expérience des créatures vaincues : à chaque mort de créature consommée
    /// pour la première fois pendant que le personnage est présent et vivant, <see cref="CharacterProgression.KillXp"/> de ses PV maximaux.
    /// Un niveau gagné prend effet à la prochaine entrée dans une zone (le combat en cours garde le build d'entrée). Rien d'autre que la
    /// sauvegarde ne survit à la session. Sous-lot 12.3 : la partie tient l'inventaire et l'équipement du personnage ; une créature vaincue
    /// dans les mêmes conditions donne aussi le butin de sa table (tiré par la clé de sa mort, donc une seule fois). Le personnage entre avec
    /// le bonus de son équipement ; un changement d'équipement prend effet, comme un niveau, à la prochaine entrée.
    /// </summary>
    public sealed partial class WorldSession : INarrativeWorld
    {
        private readonly CharacterProgression _progression;
        private SavedCharacter _character;

        /// <summary>
        /// Sous-lot V2.26 (sauvegarde v18, revue Codex de la PR #151) : sessions des secteurs de la sauvegarde ; la partie solo (une seule
        /// session de zone) ne les change pas mais les rend à chaque sauvegarde.
        /// </summary>
        private readonly IReadOnlyDictionary<string, long> _sectors;

        /// <summary>Essai réaliste 6 : classe du personnage et règles de progression (jugement des talents choisis en route).</summary>
        private readonly ClassDefinition? _class;
        private readonly ProgressionRules _rules;

        /// <summary>V3.17 : règles des statistiques (puissance du personnage, pour le petit bonus du bestiaire).</summary>
        private readonly EdS.Domain.Stats.StatRules? _statRules;

        /// <summary>
        /// Session de zone où se trouve le personnage. Sous-lot V2.28b (2) : sur une aire à plusieurs secteurs, celle du secteur où il est ;
        /// elle change à chaque passage (<see cref="Passages"/>).
        /// </summary>
        public Zone Zone { get; private set; }

        /// <summary>
        /// Sous-lot V2.28b (2) : identité du personnage dans la session où il est : la sienne, ou <c>&lt;personnage&gt;_p&lt;n&gt;</c> quand il
        /// revient dans une session où la sienne a déjà servi (<see cref="SectorWorld.CombatantOf"/>).
        /// </summary>
        public string CombatantId => _combatantId ?? _character.Id;

        private string? _combatantId;

        /// <summary>Sous-lot V2.28b (2) : passages d'un secteur à l'autre faits par le personnage depuis le début de la session.</summary>
        public int Passages { get; private set; }

        /// <summary>
        /// Sous-lot V2.28b (2b) : sessions de son secteur renouvelées sous le personnage (session terminée : durée atteinte ou budget du
        /// moteur dépassé) depuis le début de la partie, sans coupure (<see cref="RenewsSessions"/>).
        /// </summary>
        public int Renewals { get; private set; }

        /// <summary>
        /// Sous-lot V2.28b (2b) : une session terminée est renouvelée sans coupure : l'hôte des secteurs ouvre la suivante au même tick du
        /// monde, le personnage y arrive avec son état et la partie le suit. Seulement sur l'hôte et pour une zone sans événement du monde
        /// (liés à leur session jusqu'à la suite du V2.28b (2c)) ; sinon, comme avant, la partie reprend au dernier point sûr. Sous-lot V2.28b
        /// (2c) : les chefs n'empêchent plus le renouvellement, y compris dans une zone au seul secteur du cœur (changement de comportement :
        /// avant, elle reprenait au dernier point sûr) ; leur combat y continue tel quel (décision de Damien du 14 novembre 2026, « AAA », 2).
        /// </summary>
        /// <remarks>
        /// Relecture indépendante de la PR #158 : pas quand l'hôte refuserait le tick du renouvellement (registre du monde trop plein pour la
        /// session nouvelle) : la session terminée mène alors à la reprise au dernier point sûr, comme avant, et plus à un tick refusé (une
        /// exception) à chaque tick.
        /// </remarks>
        public bool RenewsSessions => _host != null && _renews && !(Zone.IsOver && _host.NextTickRegistryNeed > SaveValidator.MaxConsumed);

        private readonly bool _renews;

        /// <summary>
        /// Sous-lot V2.28b (2b) : diagnostic d'un passage refusé pour de bon par l'hôte des secteurs (arrivée invalide) : le personnage n'a
        /// plus de combattant et ne sera plus replacé ; la partie doit reprendre au dernier point sûr. Null sinon (et hors de l'hôte).
        /// </summary>
        public string? SectorRefusal => _host?.RefusalOrNull(_character.Id);

        /// <summary>Sous-lot V2.28b (2b) : secteur de la session suivie (<see cref="Zone"/>), pour distinguer un passage d'un renouvellement.</summary>
        private string? _zoneSector;

        /// <summary>Sous-lot V2.28b (2) : secteur de simulation où se trouve le personnage (null hors de l'hôte des secteurs).</summary>
        public string? Sector => _host?.SectorOf(_character.Id);

        /// <summary>Sous-lot V2.28c : secteur du cœur (là où l'on entre), ou null hors de l'hôte.</summary>
        public string? HomeSector => _host?.Map.HomeSector;

        /// <summary>Sous-lot V2.28c : rectangle (bornes brutes, sans la marge) du secteur <paramref name="sector"/>, ou null hors de l'hôte.</summary>
        public (long MinX, long MinZ, long MaxX, long MaxZ)? SectorRect(string sector) => _host?.Map.Rect(sector);

        /// <summary>V3.05 (6e partie) : secteur d'un point de la région (le plus proche hors de la région) ; null sans région.</summary>
        public string? SectorAt(GroundVector p) => _host?.Map.SectorOf(p);

        /// <summary>
        /// Sous-lot V2.28b (2) : l'événement <paramref name="key"/> est-il au registre du monde ? Sur l'hôte des secteurs : le registre du
        /// monde et celui de chaque session ouverte (une découverte faite dans un secteur vaut dans les autres) ; sinon celui de la session.
        /// </summary>
        public bool Registered(string key) => _host?.IsConsumed(key) ?? Zone.IsConsumed(key);

        /// <summary>
        /// Sous-lot V2.28b (2) : place restante au registre. Sur l'hôte des secteurs, d'après la borne du registre du monde entier
        /// (<see cref="SectorWorld.RegistryRoom"/>), jamais d'après la seule recopie de la session où est le personnage.
        /// </summary>
        public int RegistryRoom => _host is null ? Zone.RegistryRoom : (int)Math.Min(Zone.RegistryRoom, _host.RegistryRoom);

        /// <summary>
        /// Relecture indépendante de la PR #157 : réserve du registre pour les morts possibles d'un tick, la même pour toute inscription faite
        /// par la partie (compétences données, découverte d'un point sûr, nuit d'une créature rare, récompenses d'un chef) : les combattants
        /// de la session, ou ceux de toutes les sessions ouvertes sur l'hôte des secteurs (la borne du tick du monde les compte tous). Avec le
        /// seul secteur du cœur, c'est exactement la réserve d'avant. Revue Codex de la PR #252 (3e tour) : avec les formes du défi de la
        /// source pas encore en jeu (place réservée à son arrivée).
        /// </summary>
        internal int DeathReserve => checked((_host?.OpenCombatants ?? Zone.Engine.CombatantIds.Count) + SourceFormsToCome);

        /// <summary>Internes, pour les tests : l'hôte des secteurs de la partie.</summary>
        internal SectorWorld? Host => _host;

        /// <summary>
        /// Revue Codex de la PR #157 (2e tour) : le nœud de récolte est-il prêt ? Les échéances des nœuds sont en ticks du <b>monde</b>
        /// (<see cref="Zone.WorldTick"/>), l'horloge commune à toutes les sessions de secteur : une session qui repart de zéro (secteur rouvert,
        /// passage) ne les décale pas.
        /// </summary>
        public bool IsNodeReady(string node) => (Workshop ?? throw new InvalidOperationException("Partie sans métiers.")).IsReady(node, Zone.WorldTick)
            && NodeInSeason(node);   // saisons : un nœud hors de sa saison n'est jamais prêt

        /// <summary>Sous-lot V2.28b (2) : population d'une créature, dans le secteur où elle vit.</summary>
        private Population? PopulationOf(string combatant) => _host != null ? _host.PopulationOf(combatant) : _populations?.Of(combatant);

        /// <summary>Personnage tel qu'il sera sauvegardé (expérience à jour).</summary>
        public SavedCharacter Character => _character;

        /// <summary>
        /// Sous-lot V2.28d (2b) : le personnage peut appeler sa monture dans cette session (il en a une, combat positionné, pas un intérieur).
        /// Une monture donnée en cours de session (fin du chapitre 1) répond dès la prochaine entrée dans une zone.
        /// </summary>
        public bool CanCallMount => Zone.Engine.View(CombatantId).MountSpeed != null;

        /// <summary>
        /// Relecture indépendante de la PR #184 : le personnage a une monture, même si elle n'est pas encore dans cette session (donnée à la
        /// fin du chapitre 1 pendant la session : elle le rejoint à la prochaine entrée dans une zone, halte comprise).
        /// </summary>
        public bool OwnsMount => _character.Mount != null || Narrative?.IsDone(PlayerCharacters.HorseQuest) == true;

        /// <summary>Niveau du personnage d'après son expérience (celui de son entrée dans la zone peut être plus bas).</summary>
        public int Level => _progression.LevelFor(_character.Xp);

        /// <summary>Niveau avec lequel il est entré dans la zone (son build de combat).</summary>
        public int EnteredLevel { get; }

        /// <summary>Essai réaliste 6 : build du personnage à son niveau actuel (d'après son expérience), talents et compétences gardés.</summary>
        public CharacterBuild Build => PlayerCharacters.Build(_character, _progression);

        /// <summary>Essai réaliste 6 : classe du personnage.</summary>
        public ClassDefinition Class => _class ?? throw new InvalidOperationException("Classe du personnage absente des données.");

        /// <summary>Essai réaliste 6 : règles de progression des builds (points de talent, seuil du majeur).</summary>
        public ProgressionRules ProgressionRules => _rules;

        /// <summary>
        /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : l'arbre des talents, « je ne peux pas l'ouvrir ») : nouveaux rangs de talent
        /// du personnage, jugés à son niveau actuel par le validateur unique des builds. Admis, ils sont gardés (sauvegarde) et prennent effet
        /// à la prochaine entrée dans une zone, comme un niveau gagné ou un équipement changé (le combat en cours garde le build d'entrée) ;
        /// refusés, rien ne change et le premier motif est rendu.
        /// </summary>
        public BuildViolation? SetTalents(IReadOnlyDictionary<string, int> ranks)
        {
            if (ranks is null) throw new ArgumentNullException(nameof(ranks));
            SavedCharacter candidate = _character.WithTalents(ranks);
            BuildViolation? why = BuildValidator.Validate(PlayerCharacters.Build(candidate, _progression), Class, _rules).FirstOrDefault();
            if (why is null) _character = candidate;
            return why;
        }

        /// <summary>
        /// Sous-lot V1.5 (écran des compétences, décision de Damien : changer ses compétences « partout hors combat ») : nouvelle barre du
        /// personnage, jugée à son niveau actuel par <see cref="PlayerCharacters.CheckSkills"/> (places ouvertes, compétences apprises,
        /// validateur unique des builds ; une place peut rester vide). Admise, elle est gardée (sauvegarde) et prend effet à la prochaine
        /// entrée dans une zone, comme les talents (le combat en cours garde le build d'entrée) ; refusée, rien ne change et le premier motif
        /// est rendu.
        /// </summary>
        /// <exception cref="ArgumentException">Une liste contient null.</exception>
        public BuildViolation? SetSkills(IReadOnlyList<string> actives, string? ultimate, IReadOnlyList<string> passives)
        {
            if (actives is null) throw new ArgumentNullException(nameof(actives));
            if (passives is null) throw new ArgumentNullException(nameof(passives));
            BuildViolation? why = PlayerCharacters.CheckSkills(_character, actives, ultimate, passives, _progression, Class, _rules);
            if (why is null)
            {
                // Réponse de Damien du 30 octobre 2026 (une place peut rester vide) : le joueur a changé la barre de la prochaine halte, où
                // les compétences gagnées en route sont déjà placées ; elles sont données pour de bon, et la halte ne remet pas celle qu'il
                // vient de retirer.
                // Relecture indépendante de la PR #74 : tout ou rien. Sans la place de toutes les clés au registre, le changement entier est
                // refusé (sinon une compétence retirée reviendrait à la halte et serait annoncée de nouveau).
                PlayerCharacters.Learn(_character, _progression, _rules, Registered, out _, out IReadOnlyList<SkillUnlock> handed);
                if (!CanGive(Keys(handed)))
                    return new BuildViolation(BuildViolationCode.RegistryFull, "skills",
                        "Le registre du monde est plein : ce changement de compétences ne peut pas être gardé.");
                _character = _character.WithSkills(actives, ultimate, passives);
                Give(Keys(handed));
            }
            return why;
        }

        /// <summary>Clés <see cref="SkillUnlock.GivenKey"/> de <paramref name="handed"/>.</summary>
        private static IEnumerable<string> Keys(IEnumerable<SkillUnlock> handed) => handed.Select(u => u.GivenKey);

        /// <summary>Clés de <paramref name="keys"/> pas encore au registre, sans doublon.</summary>
        private List<string> ToGive(IEnumerable<string> keys) =>
            keys.Distinct(StringComparer.Ordinal).Where(k => !Registered(k)).ToList();

        /// <summary>
        /// Le registre a la place de toutes les clés à donner, en gardant celle des morts possibles d'un tick (la règle de la découverte d'un
        /// point sûr) ; vrai s'il n'y a rien à donner.
        /// </summary>
        private bool CanGive(IEnumerable<string> keys)
        {
            int count = ToGive(keys).Count;
            return count == 0 || RegistryRoom - count >= DeathReserve;
        }

        /// <summary>
        /// Inscrit au registre du monde les compétences données (<see cref="SkillUnlock.GivenKey"/>), <b>toutes ou aucune</b> (relecture
        /// indépendante de la PR #74) : seulement s'il reste au registre, après elles, la place des morts possibles d'un tick ; sinon rien
        /// n'est inscrit (à l'entrée, elles seront données à une halte suivante ; un changement de barre est refusé avant, par
        /// <see cref="CanGive"/>). Rend vrai si tout est inscrit.
        /// </summary>
        private bool Give(IEnumerable<string> keys)
        {
            if (!CanGive(keys)) return false;
            foreach (string key in ToGive(keys)) Zone.Consume(key);
            return true;
        }

        /// <summary>
        /// Clés à inscrire à l'entrée de cette session (<see cref="Give"/>), quand la session est prête : compétences données par la halte,
        /// et pour une sauvegarde d'avant V1.8, les compétences déjà connues (données sans être placées) et <see cref="PlayerCharacters.PlacesKey"/>.
        /// Toutes ou aucune : sans la place au registre, la migration recommence au chargement suivant.
        /// </summary>
        private readonly IReadOnlyList<string> _keysAtEntry;

        /// <summary>
        /// Inscrit les clés de l'entrée (<see cref="Give"/>, toutes ou aucune). Remarque de Codex sur la PR #82 : si la conversion d'avant V1.8
        /// a été faite et que tout n'a pas pu être inscrit, la clé <see cref="PlayerCharacters.PlacesKey"/> l'est seule (la place en a été
        /// vérifiée avant la conversion) : la conversion n'est jamais refaite.
        /// </summary>
        private void GiveAtEntry()
        {
            if (!Give(_keysAtEntry) && _migrating && !Registered(PlayerCharacters.PlacesKey) && RegistryRoom > 0)
                Zone.Consume(PlayerCharacters.PlacesKey);
        }

        /// <summary>Remarque de Codex sur la PR #82 : l'expérience d'une sauvegarde d'avant V1.8 a été convertie à cette entrée.</summary>
        public bool XpMigrated { get; }

        /// <summary>Remarque de Codex sur la PR #82 : compétences retirées de la barre à l'entrée (build devenu invalide), dans la réserve.</summary>
        public IReadOnlyList<string> RemovedSkills { get; } = Array.Empty<string>();

        /// <summary>Remarque de Codex sur la PR #82 : points de talent rendus à l'entrée (dépense devenue invalide).</summary>
        public int RefundedTalentPoints { get; }

        /// <summary>Cette entrée applique la conversion d'avant V1.8 : <see cref="PlayerCharacters.PlacesKey"/> doit être inscrite.</summary>
        private readonly bool _migrating;

        /// <summary>
        /// Place à garder libre au registre pour convertir une sauvegarde d'avant V1.8 : ses clés (compétences, <see cref="PlayerCharacters.PlacesKey"/>),
        /// les morts possibles d'un tick (combattants de la zone, chefs et vies suivantes compris, avec une large marge) et la découverte.
        /// </summary>
        private static int MigrationRoom(int combatants) => checked(combatants * 2 + 256);

        /// <summary>
        /// Remarque de Codex sur la PR #83 : expérience que le personnage de <paramref name="save"/> garde à l'entrée, après la conversion d'une
        /// sauvegarde d'avant V1.8 (<see cref="PlayerCharacters.MigrateXp"/>), et si cette conversion a lieu (<paramref name="migrating"/>) :
        /// clé <see cref="PlayerCharacters.PlacesKey"/> absente et registre assez grand pour elle (<see cref="MigrationRoom"/>, avec les
        /// <paramref name="combatants"/> de la zone). Une seule règle pour le réglage de la zone (<see cref="ForPlayer"/>) et l'entrée du
        /// personnage : les créatures sont réglées au niveau qu'il garde vraiment.
        /// </summary>
        private static long RetainedXp(WorldSave save, SavedCharacter character, CharacterProgression progression, int combatants, out bool migrating)
        {
            migrating = !save.Consumed.Contains(PlayerCharacters.PlacesKey)
                && SaveValidator.MaxConsumed - save.Consumed.Count >= MigrationRoom(combatants);
            return migrating ? PlayerCharacters.MigrateXp(character.Xp, progression) : character.Xp;
        }

        /// <summary>
        /// Relecture indépendante de la PR #82 : compétences qu'une sauvegarde d'avant V1.8 connaissait déjà, inscrites comme données sans être
        /// placées au premier chargement (<see cref="PlayerCharacters.KnownBeforePlaces"/>) ; vide pour une sauvegarde de V1.8.
        /// </summary>
        public IReadOnlyList<SkillUnlock> KnownBefore { get; }

        /// <summary>
        /// Sous-lot V1.5 : le personnage tel qu'il entrera dans la prochaine session : les compétences gagnées depuis cette entrée déjà
        /// équipées dans les places libres (<see cref="PlayerCharacters.Learn"/>, sans rien changer ici). C'est la barre que montre et
        /// que modifie l'écran des compétences.
        /// </summary>
        public SavedCharacter NextEntry => PlayerCharacters.Learn(_character, _progression, _rules, Registered, out _, out _);

        /// <summary>Sous-lot 12.9b : compétences gagnées et équipées à l'entrée dans cette session (niveau atteint depuis la précédente).</summary>
        public IReadOnlyList<SkillUnlock> Learned { get; }

        /// <param name="zoneSetup">Simulation de la zone (mode zone).</param>
        /// <param name="save">Sauvegarde reprise ; son personnage doit exister (sinon : <see cref="PlayerCharacters.Create"/> d'abord).</param>
        /// <param name="placement">Place d'entrée du personnage dans la zone.</param>
        /// <exception cref="ArgumentException">Sauvegarde sans personnage, d'une autre zone, ou build invalide à son niveau.</exception>
        /// <param name="items">Catalogue des objets (inventaire, équipement, butin).</param>
        /// <param name="lootTables">Table de butin de chaque créature de la zone, par identifiant de combattant ; une créature absente ne donne
        /// rien.</param>
        public WorldSession(WorldSave save, CombatSetup zoneSetup, GameData data, CharacterProgression progression, ItemCatalog items,
            CombatantPlacement placement, IReadOnlyDictionary<string, string>? lootTables = null, ICombatLog? log = null)
            : this(save, zoneSetup, data, progression, items, placement, lootTables, log, true)
        {
            GiveAtEntry();
        }

        private WorldSession(WorldSave save, CombatSetup zoneSetup, GameData data, CharacterProgression progression, ItemCatalog items,
            CombatantPlacement placement, IReadOnlyDictionary<string, string>? lootTables, ICombatLog? log, bool _, ZoneDefinition? hosted = null,
            string? storyZone = null, IReadOnlyList<string>? caughtUp = null, (SeasonBook Book, SeasonState State, long Utc)? seasonsAtStart = null)
        {
            _items = items;
            // V3.23.11 : contenu saisonnier et date connus dès l'ouverture (avant l'hôte des secteurs : la glace ouverte dès la première session).
            if (seasonsAtStart is (SeasonBook book, SeasonState state, long utc))
            {
                _seasons = book;
                _civilSeason = state;
                // V3.24.5 : la date projetée sur les jours du monde (crue des gués) dès la première session.
                CivilUtcSeconds = utc;
                _civilTick = save?.WorldTick ?? 0;
            }
            if (save is null) throw new ArgumentNullException(nameof(save));
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            if (items is null) throw new ArgumentNullException(nameof(items));
            _character = save.Character ?? throw new ArgumentException("Sauvegarde sans personnage : le créer d'abord.", nameof(save));
            _sectors = save.Sectors;   // revue Codex de la PR #151 : gardées telles quelles, rendues à la sauvegarde
            _savedResume = save.Resume;   // sous-lot V2.28 : gardé tel quel par une session sans zone du monde
            // Relecture de la PR #72 : bourse dans ses bornes (déjà vérifiée à la construction du personnage ; le contrat de la partie est
            // dit ici aussi, la bourse affichée ne peut pas sortir de [0, Coins.Max]).
            if (!Coins.IsValid(_character.Money)) throw new ArgumentException($"Bourse hors de [0, {Coins.Max}] cuivre.", nameof(save));
            // Sous-lot 12.9b : un niveau prend effet à l'entrée, avec les compétences qu'il fait gagner (gardées dans la sauvegarde).
            if (data is null) throw new ArgumentNullException(nameof(data));
            // Réponse de Damien du 30 octobre 2026 : une compétence déjà donnée (clé au registre) n'est plus placée d'office.
            var given = new HashSet<string>(save.Consumed, StringComparer.Ordinal);
            // Remarque de Codex sur la PR #82 : au premier chargement d'une sauvegarde d'avant V1.8 (sans PlayerCharacters.PlacesKey),
            // l'expérience est convertie aux nouveaux seuils (le personnage garde son ancien niveau), une seule fois : la clé est inscrite avec
            // les compétences à l'entrée. Seulement si le registre a largement la place de cette clé (sinon elle ne serait pas gardée et la
            // conversion serait refaite) ; sinon l'expérience reste telle quelle et la barre est réparée plus bas.
            long retained = RetainedXp(save, _character, _progression, zoneSetup.Combatants.Count, out bool migrating);
            if (migrating)
            {
                XpMigrated = retained != _character.Xp;
                _character = _character.WithXp(retained);
            }
            // Relecture indépendante de la PR #82 : au premier chargement d'une sauvegarde d'avant V1.8, ce que le personnage connaissait déjà
            // est donné sans être placé (Provocation, en réserve avec les anciennes règles, ne remplit pas une place vidée par le joueur).
            KnownBefore = PlayerCharacters.KnownBeforePlaces(_character, _progression, given.Contains);
            foreach (SkillUnlock known in KnownBefore) given.Add(known.GivenKey);
            _character = PlayerCharacters.Learn(_character, _progression, data.Rules.Progression, given.Contains, out IReadOnlyList<SkillUnlock> learned,
                out IReadOnlyList<SkillUnlock> handedAtEntry);
            var keysAtEntry = Keys(KnownBefore).Concat(Keys(handedAtEntry)).ToList();
            if (migrating) keysAtEntry.Add(PlayerCharacters.PlacesKey);
            _keysAtEntry = keysAtEntry;
            _migrating = migrating;
            Learned = learned;
            _rules = data.Rules.Progression;
            _statRules = data.Rules.Stats;   // V3.17 : bonus du bestiaire, part de la puissance du personnage
            _class = data.TryGetClass(_character.ClassId, out LoadedClass loaded) ? loaded.Definition : null;   // absente : refusée à l'entrée (Setup)
            // Remarque de Codex sur la PR #82 : le chargement ne lève jamais pour un build devenu invalide (niveau plus bas, talents en trop) :
            // la barre et les talents sont réparés de façon déterministe, et c'est annoncé.
            if (_class != null)
            {
                _character = PlayerCharacters.RepairBuild(_character, _progression, _class, _rules, out IReadOnlyList<string> removed, out int refunded);
                RemovedSkills = removed;
                RefundedTalentPoints = refunded;
            }
            _lootTables = new Dictionary<string, LootTable>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in lootTables ?? new Dictionary<string, string>())
                _lootTables[entry.Key] = items.TryGetLoot(entry.Value, out LootTable table) ? table
                    : throw new ArgumentException($"Table de butin « {entry.Value} » ({entry.Key}) absente du catalogue.", nameof(lootTables));
            Inventory = Inventory.From(_character, items, Level, out IReadOnlyList<string> adjusted);
            // Sous-lot V1.8c : bonus actifs accordés au catalogue actuel (comme les propriétés tirées), après elles dans le compte rendu.
            _boons = SettleBoons(_character.Boons, items, out IReadOnlyList<string> boonNotes);
            Adjusted = boonNotes.Count == 0 ? adjusted : adjusted.Concat(boonNotes).ToList();   // relecture de la PR #78 : propriétés tirées accordées au catalogue actuel
            // Sous-lot V1.2 : les places obligatoires vides sont remplies : l'Éclat du Seuil, et pour le Bastion un bouclier (le sien s'il en a
            // un dans l'inventaire, sinon l'écu de départ). Relecture de la PR #75 : à chaque chargement, pas seulement pour une sauvegarde mise
            // à jour depuis une version antérieure (une sauvegarde de version 7 aux places obligatoires vides est réparée elle aussi).
            // FillRequired est idempotente : sans place obligatoire vide, elle ne change rien et rend une liste vide.
            Restored = Inventory.FillRequired(Level);
            // Sous-lot 12.6 : objets de soin emportés au combat, au plus une pile de chacun (recharge partagée). V2.96 (essai joué du
            // 2 décembre 2026, défaut 15 : « P ne fait rien ») : chaque objet de soin du catalogue part avec une pile de charges possibles, et
            // l'on ne boit que ce que le sac contient (Drink) : un objet gagné pendant la session (acheté, fabriqué, reçu) se boit tout de
            // suite, et plus seulement à la session suivante. Les copies présentes à l'ouverture restent réservées, comme avant.
            // Le moteur en prend au plus CombatSetup.MaxConsumables sortes : celles du sac d'abord, puis les autres du soin le plus fort au
            // plus faible (les potions avant les vivres), dans l'ordre des identifiants.
            var carried = new List<ConsumableSetup>();
            ClampMade();   // V3.24.6 (relecture de la PR #408) : les pièces de ta main bornées au sac avant la réserve du combat
            var kinds = items.Items.Where(i => i.Type == ItemType.Consumable).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
            foreach (ItemDefinition potion in kinds.Where(k => BaseCopies(k.Id) > 0)
                .Concat(kinds.Where(k => BaseCopies(k.Id) == 0).OrderByDescending(k => k.Heal).ThenBy(k => k.Id, StringComparer.Ordinal))
                .Take(CombatSetup.MaxConsumables))
            {
                carried.Add(new ConsumableSetup(potion.Id, potion.Heal, potion.Stack, potion.CooldownMs));
                _carried[potion.Id] = potion.Stack;
                // Concours de pâtisserie : une pâtisserie de sa main (signée) se garde pour le juge : elle ne part pas au combat, seules
                // les copies sans marque (achetées) sont emportées ; elle reste donc toujours libre d'être présentée.
                // Revue Codex de la PR #186 : même règle que la réserve (copies de base seulement : ni marquée, ni de qualité).
                // V3.24.6 : de même, les pièces de ta main destinées à l'étal (comptées sans marque, qualité normale) ne partent pas au combat :
                // elles restent libres d'être posées ou livrées (elles se boivent toujours, comme toute copie du sac).
                int count = Math.Min(Math.Max(0, BaseCopies(potion.Id) - _character.Stalls.MadeOf(potion.Id, ItemQuality.Normal)), potion.Stack);
                if (count > 0) Inventory.Reserve(potion.Id, count);   // revue Codex de la PR #47 : emportés, ils ne se retirent plus de l'inventaire avant d'être bus
            }
            // Sous-lot V1.8c : les bonus actifs s'ajoutent au bonus de l'équipement, dans la limite du combat (BoonGear).
            EnteredBoons = ActiveBoons;
            // Sous-lot V1.8d : bonus de l'équipement porté à l'entrée, base fixe de la session à laquelle s'ajoutent les bonus actifs.
            _entryEquipmentGear = Inventory.Gear();
            // Sous-lot V2.28d (2b) : le cheval est donné à la fin du chapitre 1 (sauvegarde d'avant comprise) ; il suit le personnage dans
            // un combat positionné hors des intérieurs (on n'entre pas à cheval dans une maison).
            _character = PlayerCharacters.GiveHorse(_character, _character.Story);
            CharacterSetup setup = PlayerCharacters.Setup(_character, progression, data, placement, gear: BoonGear(_entryEquipmentGear, items, EnteredBoons), consumables: carried,
                shield: Inventory.ShieldFor(data.Rules.Combat),   // sous-lot V1.2 : garde du bouclier porté ; V1.4 : jamais meilleure s'il est usé à zéro
                equipment: Inventory.Effects(),   // sous-lot V1.3 : effets des objets nommés et des ensembles
                withMount: zoneSetup.Space != null && hosted?.Sheltered != true);   // V2.45.2 : ni dans une pièce ni dans un dessous
            // Revue Codex de la PR #43 : le personnage entre avec la session, dans sa simulation de départ (en-tête du journal compris).
            // Sous-lot V2.28b : la session d'une zone à région est tenue par l'hôte des secteurs (HostFor) ; le personnage entre de même avec
            // la session de son secteur, qui est alors exactement celle de la zone.
            _host = hosted is null ? null : HostFor(hosted, save, storyZone, log, caughtUp);
            if (_host != null) _host.Hurried = HurriedPopulation;   // V2.96 (défaut 8) : le loup du réveil revient vite
            // Revue Codex de la PR #206 : les passages saisonniers de la zone (même identifiant qu'un passage des saisons : la glace du lac)
            // sont ouverts dans chaque session de secteur qui s'ouvre pendant que la saison les ouvre (WorldSession.PassageOpen).
            if (_host != null && hosted != null)
            {
                _host.SeasonalPassages = () => SeasonalPassageKeys(hosted);
                // V3.24.5 : un gué en crue reste fermé (jour du monde de l'hôte : la session de la partie n'existe pas encore à la première ouverture).
                var floodClock = new WorldClock(hosted.Setup.Combat.TickMilliseconds);
                string floodWeather = storyZone ?? hosted.Id;
                _host.ClosedPassages = tick => FloodedPassageKeys(hosted, floodClock.At(tick).Day, floodWeather, floodClock);
                _host.SeasonRelocate = (at, radius) => OffSeasonalStrip(hosted, _seasons, at, radius);
            }
            if (_host != null)
            {
                _host.EnterAtStart(setup);
                _zoneSector = _host.SectorOf(setup.Id)!;
                Zone = _host.SectorZone(_zoneSector)!;
                _renews = true;   // sous-lot V2.28b (2c) : chefs et événements du monde continuent dans la session nouvelle (OpenedSector)
            }
            else Zone = new Zone(save.Zone, zoneSetup, checked(save.Sessions + 1), save.WorldTick, save.Consumed, log, entering: new[] { setup });
            EnteredLevel = setup.Build.Level;
            // Sous-lot V1.4 : point de départ du relevé des dégâts reçus, et pièces portées à l'entrée (celles du combat de cette session).
            _lastTaken = Zone.Engine.View(CombatantId).Counters.DamageTaken;
            List<string> entryPlaces = Inventory.Places().Where(p => Inventory.WornInstanceAt(p) is { } x && items.Wears(items.Item(x.Item))).ToList();
            _entryPieces = entryPlaces.Select(p => Inventory.WornInstanceAt(p)!).ToList();   // les instances mêmes (suivi par identité)
            EnteredGear = setup.Gear;
            _combatGear = setup.Gear;   // sous-lot V1.8d : bonus du combat, changé ensuite par les bonus modifiés
            EnteredEffects = setup.Equipment;
        }

        private readonly Dictionary<string, LootTable> _lootTables;

        /// <summary>Sous-lot 12.6 : charges de chaque objet de soin emporté (réservées dans l'inventaire), telles qu'usées jusqu'ici.</summary>
        private readonly Dictionary<string, int> _carried = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Sous-lot 12.6 : récolte, fabrication et expérience des métiers (null sans métiers chargés).</summary>
        public Workshop? Workshop { get; }

        /// <summary>
        /// Boit un objet de soin emporté (commande <c>consume</c> au tick courant, appliquée au prochain tick ; le moteur la refuse au besoin :
        /// charges épuisées, recharge partagée, PV pleins, étourdi). L'inventaire perd l'objet quand le moteur l'a bu.
        /// </summary>
        /// <exception cref="ArgumentException">Objet non emporté, ou commande refusée par le pilote.</exception>
        public void Drink(string item)
        {
            if (item is null || !_carried.ContainsKey(item)) throw new ArgumentException($"Objet de soin « {item} » non emporté.", nameof(item));
            // V3.24.4 : « Sans soins » (course héroïque) : ni potion ni plat, partout tant qu'elle dure ; refusé sans rien changer.
            if (HealingForbidden) throw new InvalidOperationException("Sans soins : ni potion ni plat pendant cette course héroïque.");
            // V2.96 (défaut 15) : seulement ce que le sac contient (copies de base), réservé à l'ouverture ou gagné depuis.
            if (BaseCopies(item) < 1) throw new InvalidOperationException($"Plus de « {item} » dans le sac.");
            Zone.Engine.Submit(CombatCommand.Use(checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds), CombatantId, item));
        }

        /// <summary>Sous-lot 12.6 : récolte un nœud à portée (3 m), s'il a repoussé et que l'objet tient.</summary>
        public CraftRefusal Gather(string node, out CraftEvent? done)
        {
            Workshop w = Workshop ?? throw new InvalidOperationException("Partie sans métiers.");
            // Saisons : un nœud saisonnier hors de sa saison (ou sans date fournie) refuse, sans rien changer.
            if (node != null && w.Book.Nodes.Any(n => n.Id == node) && !NodeInSeason(node)) { done = null; return CraftRefusal.OutOfSeason; }
            // V3.23.27 (métiers, version 5) : un nœud d'une autre zone (donjon) n'est jamais à portée d'ici, quelle que soit sa place.
            if (node != null && w.Book.Nodes.FirstOrDefault(n => n.Id == node) is GatheringNode g && !NodeHere(g)) { done = null; return CraftRefusal.NotHere; }
            // V3.23.27 : la place du personnage dans la zone en cours (un nœud d'un donjon se récolte dans son donjon ; un nœud de la zone de
            // l'histoire, seulement là, comme avant : NodeHere l'a vérifié).
            CombatantView me = Zone.Engine.View(CombatantId);
            GroundVector? at = me.IsPresent && !me.IsDead ? me.Position : null;
            SavedStalls made = ClampedStalls();   // V3.24.6 : les pièces de ta main bornées au sac d'avant la récolte (gardé seulement si elle réussit)
            CraftRefusal gathered = w.Gather(node!, Zone.WorldTick, Zone.Engine.TickMilliseconds, at, Inventory, out done);
            if (gathered == CraftRefusal.None && done != null)
            {
                KeepMade(made);
                StallMade(done, signed: false);   // V3.24.6 : une récolte est de ta main
            }
            return gathered;
        }

        /// <summary>Sous-lot 12.6 : fabrique une recette dans son atelier (lieu de la zone) ; une recette à qualité attend ses frappes (V1.4).</summary>
        public CraftRefusal Craft(string recipe, out CraftEvent? done) => Craft(recipe, null, out done);

        /// <summary>
        /// Sous-lot V1.4 : fabrique une recette dans son atelier, avec les notes des frappes du petit jeu de forge pour une recette à qualité
        /// (<see cref="Workshop.Craft"/>). Le tirage se fait sur la clé stable (recette, jour du monde, compteur des fabrications du
        /// personnage) ; chaque tentative, réussie ou ratée, fait avancer le compteur (gardé dans la sauvegarde).
        /// </summary>
        public CraftRefusal Craft(string recipe, ForgeStrikes? strikes, out CraftEvent? done)
        {
            Workshop workshop = Workshop ?? throw new InvalidOperationException("Partie sans métiers.");
            Recipe? r = workshop.Book.Recipes.FirstOrDefault(x => x.Id == recipe);
            bool inTown = r != null && AtWorkshop(r.Place);   // V3.13 : la forge couverte vaut la forge
            bool atHome = !inTown && r != null && HomeWorkshopFor(r);   // V2.53.2 : l'atelier de la maison, plus lent
            if (atHome && Zone.WorldTick < _homeCraftReadyTick) { done = null; return CraftRefusal.HomeTooSoon; }
            if (r != null && !RecipeInSeason(r)) { done = null; return CraftRefusal.RecipeOutOfSeason; }   // V3.23.27 : recette de saison, rien ne change
            SavedStalls made = ClampedStalls();   // V3.24.6 : les pièces de ta main bornées au sac d'avant la fabrication (gardé si elle réussit)
            CraftRefusal refusal = workshop.Craft(recipe, inTown || atHome, Inventory, strikes, _character.Id, Zone.Time.Day,
                _character.Crafts, out done);
            if (refusal == CraftRefusal.None) KeepMade(made);
            if (refusal == CraftRefusal.None) _character = _character.WithCrafts(Math.Min(SavedCharacter.MaxCrafts, checked(_character.Crafts + 1)));
            // V3.24.6 : une fabrication réussie est de ta main (une pièce signée porte déjà sa marque).
            if (refusal == CraftRefusal.None && done is { Kind: CraftEventKind.Crafted }) StallMade(done, signed: r!.Signed || done.Quality == ItemQuality.Masterwork);
            if (refusal == CraftRefusal.None && atHome) _homeCraftReadyTick = checked(Zone.WorldTick + HomeRules.WorkshopDelayTicks);
            return refusal;
        }

        /// <summary>Sous-lot 12.8 : refus qu'aurait la fabrication de <paramref name="recipe"/> maintenant (rien ne change).</summary>
        public CraftRefusal CanCraft(string recipe)
        {
            Workshop workshop = Workshop ?? throw new InvalidOperationException("Partie sans métiers.");
            Recipe? r = workshop.Book.Recipes.FirstOrDefault(x => x.Id == recipe);
            bool inTown = r != null && AtWorkshop(r.Place);   // V3.13 : la forge couverte vaut la forge
            bool atHome = !inTown && r != null && HomeWorkshopFor(r);   // V2.53.2 : l'atelier de la maison
            if (atHome && Zone.WorldTick < _homeCraftReadyTick) return CraftRefusal.HomeTooSoon;
            if (r != null && !RecipeInSeason(r)) return CraftRefusal.RecipeOutOfSeason;   // V3.23.27 : recette de saison
            return workshop.Check(recipe, inTown || atHome, Inventory);
        }

        /// <summary>V2.96 : copies de base (ni marquées, ni de qualité) de <paramref name="item"/> dans le sac, réservées ou non.</summary>
        public int BaseCopies(string item) => Inventory.Stacks.Where(st => st.Item == item && !st.IsUnique).Sum(st => st.Count);

        /// <summary>
        /// V2.96 (défaut 15) : objets de soin que le personnage peut boire maintenant : une charge au moteur et au moins une copie dans le
        /// sac, dans l'ordre des identifiants.
        /// </summary>
        public IReadOnlyList<string> Drinkable()
        {
            if (HealingForbidden) return Array.Empty<string>();   // V3.24.4 : « Sans soins »
            IReadOnlyDictionary<string, int> charges = Zone.Engine.View(CombatantId).ConsumableCharges;
            return charges.Where(c => c.Value > 0 && BaseCopies(c.Key) > 0).Select(c => c.Key).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        /// <summary>Retire de l'inventaire les objets de soin que le moteur a bus depuis le dernier relevé.</summary>
        private void SyncConsumables()
        {
            if (_carried.Count == 0) return;
            CombatantView me = Zone.Engine.View(CombatantId);
            foreach (string id in _carried.Keys.ToArray())
            {
                int now = me.ConsumableCharges.TryGetValue(id, out int left) ? left : _carried[id];
                int drunk = _carried[id] - now;
                if (drunk <= 0) continue;
                // V2.96 (défaut 15) : les copies réservées à l'ouverture d'abord, puis celles gagnées pendant la session (jamais plus que le sac).
                int reserved = Math.Min(drunk, Inventory.Reserved(id));
                if (reserved > 0) Inventory.UseReserved(id, reserved);
                int rest = Math.Min(drunk - reserved, Inventory.BaseAvailable(id));
                if (rest > 0) Inventory.Remove(id, rest);
                _carried[id] = now;
                Narrative?.Practiced("drink", drunk);   // sous-lot V1.9.6 : objectif « practice » du tutoriel
            }
        }
        private readonly ItemCatalog _items;
        private readonly ZonePopulations? _populations;

        /// <summary>
        /// Sous-lot V2.28b (PLAN_GRANDE_CARTE.md § 2.3, « en solo, la partie joue le rôle de l'hôte ») : hôte des secteurs qui tient la
        /// session d'une zone à région ; null pour une zone sans région (un intérieur), une session sans zone du monde, ou une aire qui ne
        /// tient pas dans le secteur du cœur (pas encore : le passage du personnage d'un secteur à l'autre vient ensuite).
        /// </summary>
        private readonly SectorWorld? _host;

        // Relecture indépendante de la PR #156 : ce que le tick en cours rapporte entre la session et ses populations (AfterZone), et de quoi
        // appeler l'hôte sans rien allouer à chaque tick.
        private bool _tickWasPresent;
        private IReadOnlyList<BoonExpired> _tickExpired = Array.Empty<BoonExpired>();
        private IReadOnlyList<ExperienceGained> _tickGains = Array.Empty<ExperienceGained>();
        private IReadOnlyList<LootGained> _tickLoot = Array.Empty<LootGained>();
        private readonly List<(string Sector, PopulationEvent Event)> _tickPopulations = new List<(string Sector, PopulationEvent Event)>();
        private Action<string, IReadOnlyList<ZoneEvent>>? _afterZone;
        private Func<string, int>? _reserved;

        private bool _tickDone;

        /// <summary>
        /// Sous-lot V2.28b (2c) : session et identité où le personnage joue le tick en cours (celles du début du tick, ou de la session
        /// renouvelée suivie dès AfterSector) ; un passage décidé à la fin du tick ne les change pas.
        /// </summary>
        private Zone? _tickZone;
        private string? _tickId;

        /// <summary>
        /// Sous-lot V2.28b (2) : après le tick d'une session de secteur, avant ses populations. Celle du personnage : objets de soin, bonus,
        /// récompenses (<see cref="AfterZone"/>, une fois par tick). Une autre : seulement la nuit d'une créature rare tombée là (il ne peut
        /// l'avoir frappée : il n'est pas dans cette session).
        /// </summary>
        internal void AfterSector(string sector, IReadOnlyList<ZoneEvent> events)
        {
            if (!_tickDone && sector == _host!.SectorOf(_character.Id))
            {
                _tickDone = true;
                // Revue Codex de la PR #158 (1er tour) : la session du personnage a pu changer pendant ce tick de l'hôte, avant le pas des
                // sessions (session renouvelée, arrivée après une attente ou une reprise) : la partie le suit d'abord, pour que objets de soin,
                // bonus et récompenses de ce tick lisent la session et le combattant où il est, pas une session périmée. Un passage, lui, se
                // décide après le pas des sessions : il est suivi après le tick de l'hôte (Step).
                Follow();
                _tickZone = Zone;
                _tickId = CombatantId;
                AfterZone(events);
                return;
            }
            // Revue Codex de la PR #157 (1er tour) : le tick d'un événement est relatif à la session de son secteur ; il est converti en tick du
            // monde avec la session de ce secteur-là, jamais avec celle du personnage.
            if (!(_host!.SectorZone(sector) is Zone there)) return;
            foreach (ZoneEvent e in events)
                if (e.Kind == ZoneEventKind.Death && e.FirstTime && _host.PopulationOf(e.Combatant) is Population rare && rare.Summoned)
                    NightDefeated(rare, checked(there.StartWorldTick + e.Tick));
        }

        /// <summary>
        /// Sous-lot V2.28b (2) : après un tick de l'hôte, suit le personnage dans la session de son secteur. À un passage (session ou identité
        /// nouvelle), les compteurs relevés sur son combattant (dégâts reçus pour l'usure, gestes pour le tutoriel) repartent de ceux du
        /// combattant d'arrivée : rien n'est compté deux fois ni perdu.
        /// </summary>
        private void Follow()
        {
            // Relecture indépendante de la PR #157 : en attente d'une place, en reprise d'un passage, refusé pour de bon ou mort dans une session
            // terminée, le personnage n'a pas de combattant à suivre : la partie garde sa dernière session et sa dernière identité (vues de
            // son combattant parti), sans lever ; elle le retrouve au tick où l'hôte le replace.
            if (_heldForTest) return;
            if (!_host!.IsFollowed(_character.Id) || !(_host.SectorOf(_character.Id) is string sector) || !(_host.SectorZone(sector) is Zone zone)) return;
            string id = _host.CombatantOf(_character.Id);
            if (ReferenceEquals(zone, Zone) && id == CombatantId) return;
            // Sous-lot V2.28b (2b) : même secteur, autre session : la session du secteur a été renouvelée (au plus une fois par tick).
            bool renewed = sector == _zoneSector && !ReferenceEquals(zone, Zone);
            // Revue Codex de la PR #157 (1er tour) : une seule passe, dans l'ordre : relever, propager, puis remplacer.
            // 1. Relever : ce que le combattant sortant a reçu et fait depuis le dernier relevé (son dernier tick compris : dégâts pour
            //    l'usure, coups, blocages et parades pour le tutoriel) n'est pas encore compté ; c'est gardé comme écart.
            CombatantCounters gone = Zone.Engine.View(CombatantId).Counters;
            // 2. Remplacer : session et identité du combattant d'arrivée.
            Zone = zone;
            _combatantId = id;
            _zoneSector = sector;
            if (renewed) Renewals = checked(Renewals + 1);
            else Passages = checked(Passages + 1);
            CombatantView arriving = zone.Engine.View(id);
            // Les relevés repartent de zéro pour le combattant d'arrivée (toujours un combattant nouveau, compteurs à zéro à son arrivée),
            // moins les écarts du sortant : TrackWear et Practice les comptent au même tick.
            // Sous-lot V2.28b (2b) : de zéro, et plus de ses compteurs du moment. Au passage, l'arrivée est programmée au tick suivant et ses
            // compteurs sont encore à zéro (même résultat qu'avant) ; au renouvellement, il arrive au début du tick, qui est déjà joué quand
            // la partie le suit : ce qu'il a reçu ou fait à ce premier tick serait sinon perdu.
            (_lastTaken, _hitsSeen, _blocksSeen, _parriesSeen) = Rebased((gone.DamageTaken, gone.Hits, gone.Blocks, gone.PerfectParries),
                (0, 0, 0, 0), (_lastTaken, _hitsSeen, _blocksSeen, _parriesSeen));
            // 3. Propager le bonus d'équipement voulu : l'hôte a placé le combattant d'arrivée avec le bonus du sortant ; si un bonus a expiré
            //    (ou changé) quand le sortant n'était plus là pour le recevoir, la synchronisation reste en attente et s'applique à l'arrivant.
            if (arriving.Gear is GearBonus carried) _combatGear = carried;
            if (!CombatGear.Equals(_combatGear)) _gearPending = true;
        }

        /// <summary>
        /// Revue Codex de la PR #157 (1er tour) : relevés (dégâts reçus pour l'usure, coups, blocages, parades pour le tutoriel) repris du
        /// combattant d'arrivée <paramref name="arriving"/>, moins ce que le sortant <paramref name="gone"/> a reçu et fait depuis le dernier
        /// relevé <paramref name="seen"/> (son dernier tick compris) : le prochain relevé compte ces écarts une fois, avec ceux de l'arrivant.
        /// Fonction pure.
        /// </summary>
        internal static (long Taken, long Hits, long Blocks, long Parries) Rebased((long Taken, long Hits, long Blocks, long Parries) gone,
            (long Taken, long Hits, long Blocks, long Parries) arriving, (long Taken, long Hits, long Blocks, long Parries) seen) =>
            (checked(arriving.Taken - Math.Max(0, gone.Taken - seen.Taken)), checked(arriving.Hits - (gone.Hits - seen.Hits)),
             checked(arriving.Blocks - (gone.Blocks - seen.Blocks)), checked(arriving.Parries - (gone.Parries - seen.Parries)));

        /// <summary>Après le tick de la session, avant ses populations : objets de soin, bonus actifs, récompenses des morts du tick.</summary>
        private void AfterZone(IReadOnlyList<ZoneEvent> events)
        {
            SyncConsumables();
            // Sous-lot V1.8c : le temps des bonus actifs baisse d'un tick ; un bonus fini quitte sa place à ce tick précis.
            _tickExpired = TickBoons();
            // Sous-lot V1.8d : effet immédiat : un bonus fini quitte le combat au tick suivant, le premier qu'il ne couvre plus (bonus modifié
            // soumis maintenant, appliqué au début de ce tick) ; un bonus modifié encore refusé par le pilote est retenté.
            if (_tickExpired.Count > 0 || _gearPending) SyncCombatGear();
            if (events.Count > 0)
            {
                Reward(events, _tickWasPresent, out IReadOnlyList<ExperienceGained> gains, out IReadOnlyList<LootGained> loot);
                _tickGains = gains;
                _tickLoot = loot;
            }
        }

        /// <summary>Sous-lot V2.28b : la session est tenue par l'hôte des secteurs (zone à région dont l'aire tient dans le secteur du cœur).</summary>
        public bool OnSectors => _host != null;

        /// <summary>
        /// Sous-lot V2.28b (3) : version des secteurs ouverts de l'hôte (<see cref="SectorWorld.OpenVersion"/>) ; 0 hors de l'hôte. Lecture
        /// seule, pour l'affichage de tous les secteurs ouverts.
        /// </summary>
        public long SectorsVersion => _host?.OpenVersion ?? 0;

        /// <summary>
        /// Sous-lot V2.28b (3) (relecture indépendante de la PR #162) : tick du monde de l'hôte des secteurs (<see cref="SectorWorld.WorldTick"/>),
        /// qui avance même quand le personnage attend une place et que sa dernière session est fermée ; hors de l'hôte, celui de la session.
        /// Lecture seule.
        /// </summary>
        public long SectorsTick => _host?.WorldTick ?? Zone.WorldTick;

        /// <summary>
        /// Sous-lot V2.28b (3) : secteurs ouverts et leur session, dans l'ordre des noms (<see cref="SectorWorld.CopyOpen"/>) ; hors de
        /// l'hôte, la seule session de la partie, sans nom de secteur (chaîne vide). Lecture seule : ne change rien à la partie.
        /// </summary>
        public void OpenSectorZones(List<string> names, List<Zone> zones)
        {
            if (names is null) throw new ArgumentNullException(nameof(names));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (_host != null)
            {
                _host.CopyOpen(names, zones);
                return;
            }
            names.Clear();
            zones.Clear();
            names.Add(string.Empty);
            zones.Add(Zone);
        }

        /// <summary>
        /// Sous-lot V2.28b (3) : aire entière de la zone (tous les secteurs, telle que l'hôte l'a tirée à son ouverture) quand elle déborde du
        /// secteur du cœur ; null sinon (session de zone, ou aire qui tient dans le cœur : le décor reste celui de la session). Lecture seule :
        /// le décor et la carte de tous les secteurs ouverts.
        /// </summary>
        public CombatSpace? AreaSpace => _host != null && !_host.Map.HomeHoldsArea ? _host.Map.Area.Space : null;

        /// <summary>
        /// Sous-lot V2.28b : hôte des secteurs de <paramref name="zone"/> pour cette partie, ou null (zone sans région ou sans espace, aire
        /// plus grande que le secteur du cœur). Même simulation que la session d'une zone : même aire au début (heure et temps du monde),
        /// même session, même registre, mêmes créatures voulues.
        /// </summary>
        /// <param name="caughtUp">Revue Codex de la PR #205 : passages rattrapés (<see cref="CaughtUpPassages"/>) : l'hôte et chacun de ses
        /// secteurs les tiennent ouverts dès la première session (leurs clés rejoignent le registre de départ).</param>
        private SectorWorld? HostFor(ZoneDefinition zone, WorldSave save, string? storyZone, ICombatLog? log, IReadOnlyList<string>? caughtUp = null)
        {
            if (zone.Region is null || zone.Setup.Space is null) return null;
            // Sous-lot V2.28b (2c) : une aire à plusieurs secteurs est tenue par l'hôte, chefs et événements du monde compris (chacun lié au
            // secteur de son lieu : OpenedSector, WorldEvents).
            bool single = SectorMap.For(zone).HomeHoldsArea;
            var clock = new WorldClock(zone.Setup.Combat.TickMilliseconds);
            string weatherZone = storyZone ?? zone.Id;
            // L'aire du cœur seul garde exactement la session d'avant (sessions des secteurs rendues telles quelles) ; une aire à plusieurs
            // secteurs reprend la dernière session de chaque secteur : une réouverture prend la suivante.
            IEnumerable<string> consumed = caughtUp is null || caughtUp.Count == 0 ? save.Consumed : save.Consumed.Concat(caughtUp.Select(zone.PassageKey)).ToList();
            return SectorWorld.For(zone, save.WorldTick, checked(save.Sessions + 1), consumed, single ? null : save.Sectors,
                log is null ? (Func<string, long, ICombatLog>?)null : (sector, session) => log,
                (population, worldTick) => Wanted(population, checked(worldTick - Zone.StartWorldTick)),
                tick => (clock.At(tick).Phase, WorldWeather.At(weatherZone, clock.At(tick)).Kind),
                tick => _civilSeason?.Season ?? (Season)WorldCalendar.SeasonIndexOf(clock.At(tick).Day));   // sous-lot V2.44.2 : créatures de saison
        }

        /// <summary>Sous-lot 12.4 : zone du monde de la partie (null pour une partie sur une simulation donnée).</summary>
        public ZoneDefinition? Definition { get; }

        /// <summary>Rayon de l'emprise d'un personnage qui entre par un point sûr (provisoire, celui des scénarios).</summary>
        public static readonly Fixed CharacterRadius = ZoneValidator.CharacterRadius;

        /// <summary>
        /// Sous-lot 12.4 : partie dans une zone du monde. La session de zone part de sa simulation, passages ouverts retirés
        /// (<see cref="ZoneSetups"/>) ; le personnage entre au point sûr d'entrée ; les populations réapparaissent et tiennent leur laisse ;
        /// chaque créature donne le butin de sa population.
        /// </summary>
        /// <exception cref="ArgumentException">Sauvegarde d'une autre zone, sans personnage, ou incohérente avec le catalogue.</exception>
        /// <param name="story">Sous-lot 12.5 : histoire de la zone (PNJ, dialogues, quêtes) ; sans elle, l'état narratif sauvegardé est gardé tel quel.</param>
        /// <param name="crafting">Sous-lot 12.6 : métiers, recettes et nœuds de récolte ; sans eux, l'expérience des métiers sauvegardée est gardée.</param>
        /// <param name="safePoint">Sous-lot 12.8 : point sûr où le personnage entre (halte, reprise après une défaite) ; null : l'entrée de la zone.</param>
        /// <param name="door">Intérieurs : porte de la zone par où le personnage arrive (venant d'une autre zone) ; null : le point sûr. Pas
        /// les deux à la fois.</param>
        /// <param name="storyZone">Intérieurs : zone où vivent les PNJ de l'histoire, ses lieux et les nœuds et ateliers des métiers (celle
        /// contre laquelle ils ont été validés) ; null : cette zone. Ailleurs (un intérieur), le personnage n'y est pas : on n'y parle à aucun
        /// PNJ, on n'y atteint aucun lieu de l'histoire, on n'y récolte ni n'y fabrique ; le reste de l'histoire (faits, objets, journal) suit.</param>
        /// <param name="market">Sous-lot V1.1 : marchands et lots rachetables (la même instance d'une session à l'autre) ; demande l'histoire
        /// (les marchands sont ses PNJ). Null : partie sans commerce.</param>
        /// <param name="guild">Sous-lot V1.7 : la Guilde des aventuriers (rangs, contrats, épreuves) ; demande l'histoire (sa maîtresse est un
        /// PNJ). Null : partie sans guilde (une carte sauvegardée est gardée telle quelle).</param>
        /// <param name="place">Sous-lot V2.28 : place d'arrivée d'une partie relancée quand celle du point sûr est prise
        /// (<see cref="ResumeArrival(WorldSave, ZoneDefinition, CharacterProgression, StoryBook?, string?)"/>), à 8 m au plus de lui ; null :
        /// la place du point sûr. Jamais avec une porte.</param>
        /// <param name="facing">V3.23.11 : sens du regard du personnage à l'arrivée (null : vers le nord, comme avant).</param>
        /// <param name="exactPlace">V3.23.11 (sauvegarde v40) : <paramref name="place"/> est la place exacte de reprise de la sauvegarde
        /// (<see cref="ResumeArrivalAt"/>), déjà jugée libre : elle n'a pas à rester à 8 m du point sûr. Demande une place.</param>
        /// <param name="seasons">V3.23.11 : contenu saisonnier connu dès l'ouverture, avec <paramref name="civilUtcSeconds"/> : les passages
        /// saisonniers que la date ouvre (la glace du lac) le sont dès la première session de secteur (sinon au tick d'après la date fournie,
        /// comme avant). Les deux ou aucun.</param>
        /// <param name="civilUtcSeconds">V3.23.11 : date réelle connue dès l'ouverture (instant UTC, secondes), avec <paramref name="seasons"/>.</param>
        public WorldSession(WorldSave save, ZoneDefinition zone, GameData data, CharacterProgression progression, ItemCatalog items, StoryBook? story = null,
            CraftingBook? crafting = null, ICombatLog? log = null, string? safePoint = null, string? door = null, string? storyZone = null, Market? market = null,
            GuildBook? guild = null, GroundVector? place = null, GroundVector? facing = null, bool exactPlace = false, SeasonBook? seasons = null,
            long? civilUtcSeconds = null)
            : this(save ?? throw new ArgumentNullException(nameof(save)),
                // Sous-lot V1.8 (zones en mélange) : la zone telle que le personnage la trouve à son niveau d'entrée (créatures, chefs),
                // calculée une seule fois (relecture de la PR #83).
                ForPlayer(zone ?? throw new ArgumentNullException(nameof(zone)), save, progression, storyZone), data, progression, items, story, crafting, log, safePoint,
                door, storyZone, market, guild, scaled: true, place, facing, exactPlace, seasons, civilUtcSeconds)
        {
        }

        /// <summary>Forme de la session pour une zone déjà réglée au niveau du personnage (<paramref name="zone"/>, <see cref="ForPlayer"/>).</summary>
        private WorldSession(WorldSave save, ZoneDefinition zone, GameData data, CharacterProgression progression, ItemCatalog items, StoryBook? story,
            CraftingBook? crafting, ICombatLog? log, string? safePoint, string? door, string? storyZone, Market? market, GuildBook? guild, bool scaled,
            GroundVector? place = null, GroundVector? facing = null, bool exactPlace = false, SeasonBook? seasons = null, long? civilUtcSeconds = null)
            : this(save, ZoneSetups.For(zone, save.Consumed.Concat(CaughtUpPassages(save, zone, story, storyZone).Select(zone.PassageKey)), StartPhase(zone, save), StartWeather(zone, save, storyZone), StartSeason(zone, save)), data, progression, items,
                new CombatantPlacement(EntryOf(zone, safePoint, door, place, exactPlace), CharacterRadius, facing),
                null, log, CheckZone(save, zone, story, crafting, market, guild), zone, storyZone, CaughtUpPassages(save, zone, story, storyZone), SeasonsAtStart(seasons, civilUtcSeconds))
        {
            Definition = zone;
            if (exactPlace && place is GroundVector exactAt) _openedAtPlace = new SavedResumePosition(exactAt, facing ?? CombatantPlacement.DefaultFacing);   // V3.23.11
            _storyZone = storyZone ?? zone.Id;
            // Sous-lot V2.28b : sur l'hôte des secteurs, les vies des populations sont celles du secteur du personnage (les mêmes, dans le même ordre).
            _populations = _host?.PopulationsIn(_host.SectorOf(_character.Id)!) ?? new ZonePopulations(zone, StartPhase(zone, save), StartWeather(zone, save, storyZone), StartSeason(zone, save));
            if (story != null) Narrative = new Narrative(story, _character.Story, this, guild);
            // Sous-lot V2.31 : une sauvegarde d'avant qu'une quête terminée n'ouvre un passage de plus (le pont suspendu, ouvert avec les gués
            // de la vallée) l'ouvre en reprenant ; son obstacle est déjà retiré de la session (ZoneSetups ci-dessus).
            foreach (string passage in CaughtUpPassages(save, zone, story, storyZone)) OpenPassage(passage);
            StartExploration();   // sous-lot V2.29 (2) : brouillard de carte de la région
            NoteRecruitedCompanions();   // compagnons : une troupe déjà recrutée apprend son fait (sauvegarde d'avant la quête de lien)
            if (crafting != null) Workshop = new Workshop(crafting, _character.Professions);
            Market = market;
            // Sous-lot 12.7 : le chef arrive avec la session (sa première forme).
            // Sous-lot V1.6 : les autres chefs aussi (le chef des bandits), chacun avec sa première forme.
            // Sous-lot V2.28b (2c) : sur l'hôte des secteurs, chaque chef vit dans le secteur de sa première forme ; seuls ceux du secteur où
            // entre le personnage arrivent maintenant, les autres avec la première session de leur secteur (OpenedSector).
            foreach (Boss boss in zone.Bosses)
            {
                string? sector = _host?.Map.OwnerOf(boss.Forms[0].Placement!.Position);
                if (sector != null && sector != _zoneSector) continue;
                var fight = new BossFight(boss) { Sector = sector, Session = Zone };
                // Revue Codex de la PR #159 (4e tour) : une première forme refusée (liée à une cible absente de la session, place prise) laisse
                // ce chef absent de la session, comme à l'ouverture d'un secteur ; la partie s'ouvre quand même.
                try
                {
                    _bossStarts.Add(fight.Start(Zone.Engine));
                }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                {
                    fight.Session = null;
                }
                _fights.Add(fight);
                if (ReferenceEquals(boss, zone.Boss)) _boss = fight;
            }
            // Sous-lot V1.1 : le point sûr où commence la session (entrée, halte, reprise, voyage) est découvert d'emblée. Après l'arrivée du
            // chef : sa première forme compte alors parmi les combattants, et la découverte lui laisse la place de sa mort dans le registre.
            if (door is null) Discover(safePoint ?? zone.Entry.Id);
            // Sous-lot V2.28 : la reprise part du point sûr où commence la session ; arrivé par une porte, du point sûr le plus proche d'elle.
            _lastSafePoint = door is null ? safePoint ?? zone.Entry.Id : NearestSafePoint(zone.DoorOf(door)!.Position);
            // Compétences données à l'entrée (réponse de Damien du 30 octobre 2026), après le chef comme la découverte.
            GiveAtEntry();
            // Sous-lot V2.5 : événements du monde de la zone (registre du personnage, sauvegarde v13).
            OpenEvents();
            // Sous-lot V2.28b (2c) : chefs et événements du monde arrivent ou continuent avec chaque session qui naît sur l'hôte.
            // Décision de Damien du 23 novembre 2026 : aussi sans chef ni événement : le gardien de la source peut en devenir un en cours de partie.
            if (_host != null)
                _host.OnOpened(OpenedSector, JoinsAtBirth);
        }

        /// <summary>
        /// Sous-lot V1.8 (sujet 4, zones en mélange) : <paramref name="zone"/> réglée pour le niveau du personnage de la sauvegarde
        /// (<see cref="ZoneDefinition.ForLevel"/>) ; telle quelle sans personnage ni réglage. Remarque de Codex sur la PR #83 : le niveau est
        /// celui que le personnage garde à l'entrée, après la conversion d'une sauvegarde d'avant V1.8 (<see cref="RetainedXp"/>, même règle
        /// et même condition de place au registre que l'entrée ; la mise à l'échelle ne change pas le nombre de combattants).
        /// </summary>
        private static ZoneDefinition ForPlayer(ZoneDefinition zone, WorldSave save, CharacterProgression progression, string? storyZone)
        {
            if (save.Character is not SavedCharacter c || progression is null) return zone;
            int combatants = ZoneSetups.For(zone, save.Consumed, StartPhase(zone, save), StartWeather(zone, save, storyZone), StartSeason(zone, save)).Combatants.Count;
            long xp = RetainedXp(save, c, progression, combatants, out _);
            return zone.ForLevel(progression.LevelFor(xp));
        }

        /// <summary>
        /// Sous-lot V2.1 : moment de la journée au début de la session (heure de la sauvegarde, horloge du monde de la zone) : les créatures
        /// qui ont leurs heures (<see cref="Population.Hours"/>) ne sont là d'emblée qu'à leurs heures.
        /// </summary>
        /// <summary>
        /// Sous-lot V2.4 : temps au début de la session (celui de la zone de l'histoire, comme les répliques et l'affichage) : les créatures qui
        /// ont leur temps (<see cref="Population.Weather"/>, la brume) ne sont là d'emblée que par ce temps.
        /// </summary>
        private static WeatherKind StartWeather(ZoneDefinition zone, WorldSave save, string? storyZone) =>
            WorldWeather.At(storyZone ?? zone.Id, new WorldClock(zone.Setup.Combat.TickMilliseconds).At(save.WorldTick)).Kind;

        /// <summary>
        /// Sous-lot V2.44.2 : saison au début de la session, celle du calendrier du jeu (la date réelle arrive après, par
        /// <see cref="SetCivilTime"/> : une créature de saison qui n'est plus voulue s'en va alors au calme, celle qui l'est arrive).
        /// </summary>
        private static Season StartSeason(ZoneDefinition zone, WorldSave save) =>
            (Season)WorldCalendar.SeasonIndexOf(new WorldClock(zone.Setup.Combat.TickMilliseconds).At(save.WorldTick).Day);

        private static DayPhase StartPhase(ZoneDefinition zone, WorldSave save) =>
            new WorldClock((zone ?? throw new ArgumentNullException(nameof(zone))).Setup.Combat.TickMilliseconds).At((save ?? throw new ArgumentNullException(nameof(save))).WorldTick).Phase;

        private BossFight? _boss;
        private readonly List<BossFight> _fights = new List<BossFight>();

        /// <summary>
        /// Sous-lot V2.28b (2c) : une session vient de naître dans <paramref name="sector"/> (ouverture, réouverture, renouvellement), avant son
        /// premier tick : les chefs de ce secteur y commencent un combat nouveau, à leur première forme (comme à une halte) ; une récompense
        /// en attente (victoire déjà acquise, sac ou registre plein) est gardée. Appelé par l'hôte des secteurs ; ne lève pas : une première
        /// forme refusée par le moteur (place prise) laisse ce chef absent de cette session.
        /// </summary>
        /// <remarks>
        /// Décision de Damien du 14 novembre 2026 (« AAA », 2) : une session renouvelée (<paramref name="renewedFrom"/>, la session terminée
        /// qu'elle remplace) ne recommence pas le combat : il y continue tel quel (<see cref="BossFight.Continue"/> : forme, phase, place et PV
        /// emportés ; un chef vaincu le reste). Seule une vraie ouverture ou réouverture du secteur le recommence à la première forme.
        /// </remarks>
        private void OpenedSector(string sector, Zone zone, Zone? renewedFrom)
        {
            // Relecture indépendante de la PR #159 : en deux temps. D'abord les combats nouveaux, préparés sur la session qui naît (seule
            // touchée : si quelque chose lève, l'hôte, qui appelle ce rappel avant toute mutation, la jette et rien n'a changé) ; ensuite
            // seulement la partie les adopte, sans rien qui puisse lever.
            Boss? main = Definition?.Boss;
            var prepared = new List<(int At, Boss Boss, BossFight Fight, BossEvent? Started)>();
            foreach (Boss b in Chiefs)
            {
                if (_host!.Map.OwnerOf(b.Forms[0].Placement!.Position) != sector) continue;
                int at = _fights.FindIndex(f => ReferenceEquals(f.Boss, b));
                BossFight? old = at >= 0 ? _fights[at] : null;
                BossFight fight;
                if (renewedFrom != null && old != null && ReferenceEquals(old.Session, renewedFrom))
                {
                    fight = BossFight.Continue(old, renewedFrom.Engine, zone);   // l'événement Carried vient à l'arrivée effective
                    fight.Sector = sector;
                    fight.Session = zone;
                    prepared.Add((at, b, fight, null));
                }
                else
                {
                    fight = new BossFight(b) { Sector = sector, Session = zone, RewardPending = old?.RewardPending ?? false, RewardAnnounced = old?.RewardAnnounced ?? false };
                    BossEvent? started = null;
                    try
                    {
                        started = fight.Start(zone.Engine);
                    }
                    catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                    {
                        fight.Session = null;   // arrivée refusée par le moteur (place prise) : absent de cette session, sa récompense en attente reste
                    }
                    prepared.Add((at, b, fight, started));
                }
            }
            // Sous-lot V2.28b (2c) : créatures d'événement et échos rôdeurs de ce secteur emportés dans la session renouvelée (préparés de même).
            Action? adoptEvents = renewedFrom != null ? _events?.Renew(sector, zone, renewedFrom) : null;
            adoptEvents?.Invoke();
            foreach ((int at, Boss b, BossFight fight, BossEvent? started) in prepared)
            {
                if (started != null) _bossStarts.Add(started);
                if (at >= 0) _fights[at] = fight;
                else _fights.Insert(Math.Min(_fights.Count, IndexOfBoss(b)), fight);
                if (ReferenceEquals(b, main)) _boss = fight;
            }
        }

        /// <summary>
        /// Relecture indépendante de la PR #159 : chefs qui arrivent dans la session qui naît dans <paramref name="sector"/> (borne exacte du
        /// registre) : au renouvellement, ceux dont la forme du moment est là et vivante (emportée) ; à une ouverture, tous ceux du secteur
        /// (première forme). Une forme à venir arrive après le tick : elle compte au tick suivant.
        /// </summary>
        private int JoinsAtBirth(string sector)
        {
            Zone? renewing = _host!.SectorZone(sector) is Zone z && z.IsOver ? z : null;
            int n = 0;
            foreach (Boss b in Chiefs)
            {
                if (_host.Map.OwnerOf(b.Forms[0].Placement!.Position) != sector) continue;
                if (renewing is null) { n++; continue; }
                BossFight? f = _fights.FirstOrDefault(x => ReferenceEquals(x.Boss, b));
                if (f is null || !ReferenceEquals(f.Session, renewing)) { n++; continue; }   // pas de combat dans cette session : il recommence
                if (f.IsDefeated) continue;
                // Revue Codex de la PR #159 (3e tour) : une forme emportée pas encore arrivée l'est de nouveau, dès la session suivante (Continue).
                if (f.IsCarrying) { n++; continue; }
                if (!renewing.Engine.CombatantIds.Contains(f.CurrentForm)) continue;   // forme à venir : elle arrive après le tick
                CombatantView v = renewing.Engine.View(f.CurrentForm);
                if (v.IsPresent && !v.IsDead) n++;
            }
            // Sous-lot V2.28b (2c) : et les créatures d'événement et échos rôdeurs que la session renouvelée reprend.
            if (renewing != null && _events != null) n = checked(n + _events.JoinsAtBirth(sector, renewing));
            return n;
        }

        /// <summary>Essais : la session du secteur du personnage est renouvelée au prochain tick, comme pour un gel ou une fonte.</summary>
        internal void SeasonRenewForTest() => _host!.SeasonRenewForTest(_zoneSector!);

        /// <summary>
        /// Pour les essais : la forme du moment du chef <paramref name="boss"/> quitte sa session et devient une forme emportée en attente,
        /// à sa place, sans nouvel essai avant <paramref name="ticks"/> ticks (sinon au renouvellement : <see cref="BossFight.Continue"/>).
        /// </summary>
        internal void PendChiefForTest(string boss, long ticks)
        {
            BossFight f = _fights.Single(x => x.Boss.Id == boss);
            Zone z = f.Session!;
            CombatantView v = z.Engine.View(f.CurrentForm);
            z.Leave(f.CurrentForm);
            f.CarryForTest(new CombatantPlacement(v.Position!.Value, v.Radius!.Value, v.Facing), checked(z.Engine.CurrentTick + ticks));
        }

        /// <summary>Rang du chef dans la zone : les combats restent dans l'ordre des chefs (ordre stable des événements).</summary>
        private int IndexOfBoss(Boss b)
        {
            List<Boss> chiefs = Chiefs.ToList();
            int rank = Rank(chiefs, b), i = 0;
            while (i < _fights.Count && Rank(chiefs, _fights[i].Boss) < rank) i++;
            return i;
        }

        /// <summary>Rang d'un chef ; un combat qui n'en porte plus (gardien d'un défi réglé, gardé pour sa récompense) vient après eux.</summary>
        private static int Rank(List<Boss> chiefs, Boss b)
        {
            int k = chiefs.IndexOf(b);
            return k < 0 ? chiefs.Count : k;
        }

        /// <summary>
        /// Chefs de la zone : ceux de la définition, puis, décision de Damien du 23 novembre 2026, le gardien de la source pendant un défi
        /// lancé (interrupteur <see cref="_sourceBoss"/>) : il arrive, se renouvelle, compte au registre et rend sa récompense comme eux.
        /// </summary>
        private IEnumerable<Boss> Chiefs
        {
            get
            {
                foreach (Boss b in Definition!.Bosses) yield return b;
                if (_sourceBoss != null) yield return _sourceBoss;
            }
        }

        /// <summary>
        /// Sous-lot V2.28b (2c) : le combat se joue-t-il encore ? Sa session est celle qui tient son secteur (hors de l'hôte : celle du
        /// personnage) ; une session fermée ou remplacée le laisse en sommeil jusqu'au combat suivant.
        /// </summary>
        private bool Live(BossFight f) =>
            f.Session is Zone z && (f.Sector is null ? ReferenceEquals(z, Zone) : _host!.SectorZone(f.Sector) is Zone now && ReferenceEquals(now, z));
        private readonly List<BossEvent> _bossStarts = new List<BossEvent>();
        private bool _defeated;

        /// <summary>Sous-lot V1.6 : forme en cours de chaque chef de la zone (le chef, puis les autres), pour l'affichage.</summary>
        public IReadOnlyList<string> BossForms => _fights.Select(f => f.CurrentForm).ToList();

        /// <summary>Sous-lot V1.6 : le combattant est une forme d'un chef (y compris revenue sous une nouvelle identité).</summary>
        public bool IsBossForm(string combatant) => _fights.Any(f => f.CurrentForm == combatant || f.Boss.Forms.Any(x => x.Id == combatant));

        /// <summary>Sous-lot 12.7 : forme en cours du chef (combattant), ou null sans chef.</summary>
        public string? BossForm => _boss?.CurrentForm;

        /// <summary>Sous-lot 12.7 : le chef a été vaincu dans cette session.</summary>
        public bool BossDefeated => _boss?.IsDefeated ?? false;

        /// <summary>
        /// Sous-lot 12.7 (cadrage Q8) : le personnage est tombé. La session ne lui rapporte plus rien ; la partie reprend au point sûr, PV pleins,
        /// par une nouvelle session ouverte sur <see cref="Save"/> : rien de ce qui est acquis n'est perdu (niveau, expérience, objets, métiers,
        /// étapes de quête) ; seuls les objets de soin bus manquent.
        /// </summary>
        public bool IsDefeated => _defeated;

        /// <summary>Sous-lot 12.5 : histoire du personnage (null sans histoire chargée).</summary>
        public Narrative? Narrative { get; }

        /// <summary>Parle à un PNJ (à portée, personnage présent et vivant).</summary>
        /// <exception cref="InvalidOperationException">Partie sans histoire.</exception>
        /// <remarks>
        /// Sous-lot V2.3.1 : le PNJ finit la conversation avant de partir : tant que ce dialogue reste ouvert, il garde la zone, la place et
        /// l'activité qu'il avait quand on lui a parlé (<see cref="NpcZone"/>, <see cref="NpcSlot"/>), même si son créneau change entre-temps ;
        /// il rejoint le créneau en cours dès que le dialogue se ferme. Rien n'est sauvegardé (un dialogue ouvert ne l'est pas non plus).
        /// </remarks>
        public DialogueRefusal Talk(string npc, out DialogueView? view)
        {
            Narrative story = Narrative ?? throw new InvalidOperationException("Partie sans histoire.");
            Npc? who = npc != null && story.Book.HasNpc(npc) ? story.Book.Npc(npc) : null;
            // V3.23.10 (revue Codex de la PR #381) : un PNJ qui suit la troupe garde la zone où il est vraiment (celle du personnage).
            (string? Zone, (string Activity, GroundVector Position)? Slot)? before = who is null ? null
                : (TroopPlaceOf(who) != null ? TroopZone : ZoneNow(who), SlotNow(who));
            bool door = who != null && NpcBehindDoor(who);   // jugé avant que le dialogue ne le retienne
            DialogueRefusal refusal = story.Talk(npc!, out view);
            if (refusal == DialogueRefusal.None && who != null && before is { } b && story.OpenNpc == who.Id)
                _held = new Held(who.Id, story.Opened, b.Zone, b.Slot);
            if (refusal == DialogueRefusal.None)
                _doorWords = door && view != null && _moon!.WordsOf(who!.Id) is string words ? (story.Opened, view.Node, new DoorWords(words, story.OpenedOnGreeting)) : ((long, string, DoorWords)?)null;
            return refusal;
        }

        /// <summary>Sous-lot V2.3.1 : ce que garde le PNJ d'un dialogue ouvert (voir <see cref="Talk"/>).</summary>
        private sealed class Held
        {
            public readonly string Npc;
            public readonly long Dialogue;
            public readonly string? Zone;
            public readonly (string Activity, GroundVector Position)? Slot;

            public Held(string npc, long dialogue, string? zone, (string Activity, GroundVector Position)? slot)
            {
                Npc = npc;
                Dialogue = dialogue;
                Zone = zone;
                Slot = slot;
            }
        }

        private Held? _held;

        /// <summary>V3.23.10 : zone d'un PNJ qui suit la troupe : celle du personnage (null : la zone de l'histoire, convention de <see cref="NpcZone"/>).</summary>
        private string? TroopZone => Definition is null || Definition.Id == _storyZone ? null : Definition.Id;

        /// <summary>Sous-lot V2.3.1 : ce que garde <paramref name="npc"/>, si son dialogue (ouvert par <see cref="Talk"/>) l'est encore.</summary>
        private Held? HeldBy(Npc npc) =>
            _held is { } h && h.Npc == npc.Id && Narrative is { } story && story.OpenNpc == npc.Id && story.Opened == h.Dialogue ? h : null;

        /// <summary>Choisit une réponse du dialogue ouvert ; rend les événements de ses effets (rien en cas de refus).</summary>
        public DialogueRefusal Choose(int index, out DialogueView? next, out IReadOnlyList<StoryEvent> events)
        {
            // V3.24.6 (revue Codex de la PR #408) : les pièces de ta main bornées au sac d'avant la réponse, gardé seulement si elle est
            // acceptée (une pièce reçue d'un dialogue ne retrouve pas une marque perdue ; un refus ne change rien).
            SavedStalls made = ClampedStalls();
            var list = new List<StoryEvent>();
            DialogueRefusal refusal = (Narrative ?? throw new InvalidOperationException("Partie sans histoire.")).Choose(index, list, out next);
            events = list;
            if (refusal == DialogueRefusal.None) KeepMade(made);
            return refusal;
        }

        /// <summary>
        /// Sous-lot V1.6 : choisit la récompense de rang <paramref name="index"/> d'une quête qui l'attend (<see cref="Narrative.ChooseReward"/>) ;
        /// rend les événements (rien en cas de refus).
        /// </summary>
        public DialogueRefusal ChooseReward(string quest, int index, out IReadOnlyList<StoryEvent> events)
        {
            var list = new List<StoryEvent>();
            DialogueRefusal refusal = (Narrative ?? throw new InvalidOperationException("Partie sans histoire.")).ChooseReward(quest, index, list);
            events = list;
            return refusal;
        }

        /// <summary>Sous-lot V1.6 : suit une quête en cours (son objectif sur la carte), ou plus aucune (null).</summary>
        public bool Track(string? quest) => (Narrative ?? throw new InvalidOperationException("Partie sans histoire.")).Track(quest);

        // --- Monde vu par l'histoire (INarrativeWorld) ---

        void INarrativeWorld.GiveXp(long xp) => _character = _character.WithXp(Math.Min(SaveValidator.MaxXp, checked(_character.Xp + xp)));

        DayPhase INarrativeWorld.Phase => Zone.Time.Phase;

        WeatherKind INarrativeWorld.Weather => Weather.Kind;

        /// <summary>
        /// Sous-lot V2.2 (météo) : le temps qu'il fait dehors, dans la zone de l'histoire (dans un intérieur aussi : on entend la pluie sur le
        /// toit), recalculé de l'heure du monde (<see cref="WorldWeather"/>) : rien n'est sauvegardé, une partie rechargée a le même temps.
        /// </summary>
        public WeatherState Weather => WorldWeather.At(_storyZone ?? Zone.Id, Zone.Time);

        int INarrativeWorld.PassageRoom => RegistryRoom;

        GroundVector? INarrativeWorld.PlayerPosition
        {
            get
            {
                // Intérieurs : hors de la zone de l'histoire (un intérieur), les PNJ, lieux, nœuds et ateliers ne sont pas là.
                if (!InStoryZone) return null;
                CombatantView me = Zone.Engine.View(CombatantId);
                return me.IsPresent && !me.IsDead ? me.Position : null;
            }
        }

        /// <summary>
        /// Sous-lot V1.6 : position du personnage présent et vivant dans la zone <paramref name="zone"/> (null : la zone de l'histoire) ; les
        /// PNJ des intérieurs parlent quand on est dans leur pièce.
        /// </summary>
        GroundVector? INarrativeWorld.PlayerPositionIn(string? zone)
        {
            if (zone is null) return ((INarrativeWorld)this).PlayerPosition;
            if (Definition is null || Definition.Id != zone) return null;
            CombatantView me = Zone.Engine.View(CombatantId);
            return me.IsPresent && !me.IsDead ? me.Position : null;
        }

        /// <summary>
        /// Sous-lot V2.1 (jour et nuit qui changent le monde) : place du PNJ <paramref name="npc"/> à l'heure du monde. La nuit (de 22 h à 5 h),
        /// un PNJ qui a une place de nuit dans sa zone (<see cref="ZoneDefinition.NightSpots"/>) se tient devant sa porte : on lui parle là, ses
        /// quêtes, livraisons et boutique restent joignables ; sinon (le jour, ou sans place de nuit), sa place de l'histoire.
        /// </summary>
        /// <remarks>
        /// Sous-lot V2.3 (villageois qui suivent leur journée) : un PNJ qui a un emploi du temps (<see cref="Npc.Schedule"/>) est à la place de
        /// son créneau en cours, à toute heure (sa place de nuit de la zone ne sert plus) ; sous une vraie pluie, à l'abri du créneau s'il en a
        /// un (<see cref="NpcSlot"/>). Tout est recalculé de l'heure du monde et du temps : rien n'est sauvegardé.
        /// </remarks>
        public GroundVector NpcPosition(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            // V3.23.10 : un PNJ qui suit la troupe est là où est le corps de son compagnon (Gaspard actif : un seul Gaspard à l'écran).
            if (TroopPlaceOf(npc) is GroundVector withTroop) return withTroop;
            // Sous-lot V2.5 : pendant une attaque, les villageois du lieu sont au refuge (la cloche a sonné).
            if (RefugeOf(npc.Id) is GroundVector refuge && (NpcZone(npc) ?? _storyZone) == Definition?.Id) return refuge;
            if (NpcSlot(npc) is { } slot) return slot.Position;
            if (Definition is null || Zone.Time.Phase != DayPhase.Night || (npc.Zone ?? _storyZone) != Definition.Id) return npc.Position;
            return Definition.NightSpotOf(npc.Id) ?? npc.Position;
        }

        GroundVector INarrativeWorld.NpcPosition(Npc npc) => NpcPosition(npc);

        /// <summary>
        /// Sous-lot V2.3.1 (PNJ qui changent de lieu) : zone où se tient le PNJ <paramref name="npc"/> à l'heure du monde : celle de son
        /// créneau en cours (<see cref="Npc.ZoneAt"/> ; même convention que <see cref="Npc.Zone"/>, null : la zone de l'histoire). Un PNJ
        /// n'est jamais à deux endroits : il est dans cette zone, à <see cref="NpcPosition"/>, et nulle part ailleurs ; on lui parle, on lui
        /// livre et on commerce avec lui là. Pendant un dialogue ouvert avec lui, la zone d'alors (<see cref="Talk"/>). Recalculé de l'heure :
        /// rien n'est sauvegardé.
        /// </summary>
        public string? NpcZone(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            // V3.23.10 : un PNJ qui suit la troupe est dans la zone du personnage (null : la zone de l'histoire), dialogue ouvert compris
            // (revue Codex de la PR #381 : la zone gardée à l'ouverture était celle de son poste, et les choix étaient refusés « trop loin »).
            if (TroopPlaceOf(npc) != null) return TroopZone;
            if (HeldBy(npc) is { } held) return held.Zone;
            return ZoneNow(npc);
        }

        string? INarrativeWorld.NpcZone(Npc npc) => NpcZone(npc);

        /// <summary>Sous-lot V2.3.1 : zone du créneau en cours, sans tenir compte d'un dialogue ouvert.</summary>
        /// <remarks>Sous-lot V2.10 : pendant une fête, un invité est sur la place (la zone de l'histoire).</remarks>
        private string? ZoneNow(Npc npc) => GuestNow(npc) != null ? null : npc.ZoneAt(Zone.Time.Minute, Knowing);

        /// <summary>Sous-lot V2.3.1 : le PNJ se tient dans la zone ouverte (celle du personnage).</summary>
        /// <remarks>Sous-lot V2.10 : un PNJ de passage hors de sa fête n'est nulle part (<see cref="NpcAway"/>).</remarks>
        public bool NpcHere(Npc npc) => (NpcZone(npc) ?? _storyZone) == (Definition?.Id ?? _storyZone) && !NpcAway(npc);

        /// <summary>
        /// Sous-lot V2.3 : activité et place du PNJ <paramref name="npc"/> d'après son emploi du temps, à l'heure du monde ; sous une vraie
        /// pluie (averse ou orage, <see cref="Shelters"/> : une pluie fine ne chasse personne), l'abri du créneau s'il en a un. Null : pas
        /// d'emploi du temps.
        /// </summary>
        public (string Activity, GroundVector Position)? NpcSlot(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            // Sous-lot V2.10 : un invité d'une fête a une place de fête, même sans emploi du temps.
            // Correctifs du 21 décembre 2026 : ni un PNJ sans emploi du temps qui rentre pour la Nuit Rouge.
            if (npc.Schedule.Count == 0 && GuestNow(npc) is null && RedNightHome(npc) is null && !(HeldBy(npc) is { Slot: { } })) return null;
            // Sous-lot V2.5 : pendant une attaque, au refuge (activité « refuge »), quel que soit le créneau.
            if (RefugeOf(npc.Id) is GroundVector refuge && (NpcZone(npc) ?? _storyZone) == Definition?.Id) return (RefugeActivity, refuge);
            // Sous-lot V2.3.1 : pendant un dialogue ouvert avec lui, la place et l'activité d'alors.
            if (HeldBy(npc) is { } held) return held.Slot;
            return SlotNow(npc);
        }

        /// <summary>Sous-lot V2.3 : créneau en cours (ou son abri sous une vraie pluie), sans refuge ni dialogue ouvert.</summary>
        private (string Activity, GroundVector Position)? SlotNow(Npc npc)
        {
            // Correctifs du 21 décembre 2026 (« les villageois rentrent, derrière leur porte », V3.24.7) : la Nuit Rouge passe avant la fête, la
            // pluie et l'emploi du temps.
            if (RedNightHome(npc) is GroundVector home) return (RedNightActivity, home);
            // Sous-lot V2.10 : pendant une fête, l'invité est à sa place de fête (par tous les temps : on danse sous la pluie).
            if (GuestNow(npc) is FestivalGuest guest) return (guest.Activity, guest.Position);
            if (!(npc.SlotAt(Zone.Time.Minute, Knowing) is ScheduleSlot slot)) return null;
            if (slot.Rain is SchedulePlace shelter && Shelters(Weather.Kind)) return (shelter.Activity, shelter.Position);
            return (slot.Activity, slot.Position);
        }

        /// <summary>Sous-lot V2.5 : activité d'un villageois réfugié pendant une attaque (texte « text.activity.refuge »).</summary>
        public const string RefugeActivity = "refuge";

        /// <summary>Sous-lot V2.3 : activité du PNJ à cette heure (null : pas d'emploi du temps).</summary>
        public string? NpcActivity(Npc npc) => NpcSlot(npc)?.Activity;

        string? INarrativeWorld.NpcActivity(Npc npc) => NpcActivity(npc);

        /// <summary>Sous-lot V2.3 : temps qui fait s'abriter les PNJ qui ont un abri (averse et orage).</summary>
        public static bool Shelters(WeatherKind kind) => kind == WeatherKind.Shower || kind == WeatherKind.Storm;

        int INarrativeWorld.Level => Level;

        int INarrativeWorld.LevelWith(long xp) => _progression.LevelFor(Math.Min(SaveValidator.MaxXp, checked(_character.Xp + Math.Max(0, xp))));

        bool INarrativeWorld.IsEquipped(string item) => Inventory.Equipped.Values.Contains(item);

        /// <remarks>
        /// V2.57 (histoire en schéma 17) : un lieu de la zone où se tient le personnage, qu'elle soit celle de l'histoire ou une zone reliée (un
        /// dessous, l'Envers) ; les identifiants des lieux sont uniques d'une zone à l'autre (vérifié par les tests des données).
        /// </remarks>
        bool INarrativeWorld.InPlace(string place)
        {
            if (Definition is null) return false;
            CombatantView me = Zone.Engine.View(CombatantId);
            return me.IsPresent && !me.IsDead && me.Position is GroundVector p && Definition.PlacesAt(p).Any(x => x.Id == place);
        }

        /// <summary>
        /// V3.13 (défaut 2 de l'essai joué du 9 décembre 2026, soir) : le personnage, présent et vivant, est à l'atelier <paramref name="place"/>
        /// (lieu des recettes et des réparations) : dans ce lieu, ou dans une pièce d'intérieur qui le vaut (<see cref="WorkshopRooms"/>, la
        /// forge couverte de Maëlle pour la forge).
        /// </summary>
        public bool AtWorkshop(string place)
        {
            if (((INarrativeWorld)this).InPlace(place)) return true;
            if (Definition is null) return false;
            CombatantView me = Zone.Engine.View(CombatantId);
            return me.IsPresent && !me.IsDead && me.Position is GroundVector p && Definition.PlacesAt(p).Any(x => WorkshopRooms.Serves(x.Id, place));
        }

        /// <summary>Intérieurs : zone de l'histoire et des métiers (null pour une partie sur une simulation donnée).</summary>
        private readonly string? _storyZone;

        /// <summary>
        /// Intérieurs : le personnage est dans la zone de l'histoire (celle de ses PNJ, de ses lieux, des nœuds et des ateliers) ; faux dans
        /// un intérieur. Toujours vrai pour une partie sur une simulation donnée.
        /// </summary>
        public bool InStoryZone => Definition is null || Definition.Id == _storyZone;

        /// <summary>V3.23.27 (métiers, version 5) : le nœud <paramref name="node"/> est posé dans la zone en cours (la zone de l'histoire, ou un donjon pour un nœud qui la nomme).</summary>
        public bool NodeHere(GatheringNode node) => (node ?? throw new ArgumentNullException(nameof(node))).IsIn(Definition?.Id, _storyZone ?? Definition?.Id ?? string.Empty);

        /// <summary>Place d'entrée : la porte demandée, sinon le point sûr demandé, sinon l'entrée de la zone.</summary>
        /// <summary>V3.23.11 : contenu saisonnier et saison réelle d'une date connue dès l'ouverture (les deux ou aucun).</summary>
        /// <exception cref="ArgumentException">L'un sans l'autre.</exception>
        private static (SeasonBook, SeasonState, long)? SeasonsAtStart(SeasonBook? seasons, long? civilUtcSeconds)
        {
            if (seasons is null && civilUtcSeconds is null) return null;
            if (seasons is null || !(civilUtcSeconds is long utc)) throw new ArgumentException("Contenu saisonnier et date à l'ouverture : les deux ou aucun.", nameof(seasons));
            return (seasons, SeasonCalendar.AtUtc(utc), utc);
        }

        private static GroundVector EntryOf(ZoneDefinition zone, string? safePoint, string? door, GroundVector? place = null, bool exactPlace = false)
        {
            if (door != null)
            {
                if (safePoint != null) throw new ArgumentException("Entrée par une porte ou par un point sûr, pas les deux.", nameof(door));
                if (place != null) throw new ArgumentException("Une place d'arrivée va avec un point sûr, pas avec une porte.", nameof(place));
                return (zone.DoorOf(door) ?? throw new ArgumentException($"Porte « {door} » inconnue de {zone.Id}.", nameof(door))).Position;
            }
            GroundVector at = (safePoint is null ? zone.Entry
                : zone.SafePoints.FirstOrDefault(p => p.Id == safePoint) ?? throw new ArgumentException($"Point sûr « {safePoint} » inconnu de {zone.Id}.", nameof(safePoint))).Position;
            // V3.23.11 (sauvegarde v40) : la place exacte de reprise, jugée libre par ResumeArrivalAt, vaut où qu'elle soit dans la zone.
            if (exactPlace) return place ?? throw new ArgumentException("Une place exacte de reprise demande une place.", nameof(place));
            if (!(place is GroundVector near)) return at;
            // Sous-lot V2.28 : une place d'arrivée reste dans les anneaux de la règle d'arrivée autour du point sûr (8 m), jamais ailleurs.
            long reach = checked(SectorWorld.ArrivalRings * Fixed.Scale / 2), dx = checked(near.X.Raw - at.X.Raw), dz = checked(near.Z.Raw - at.Z.Raw);
            if (checked(dx * dx + dz * dz) > checked(reach * reach)) throw new ArgumentException("Place d'arrivée à plus de 8 m du point sûr.", nameof(place));
            return near;
        }

        /// <summary>
        /// Contrôles faits avant l'ouverture de la zone (aucun journal écrit pour une session refusée) : sauvegarde de cette zone, état narratif
        /// et expérience des métiers qui vont avec l'histoire et les métiers chargés (revue Codex de la PR #47).
        /// </summary>
        private static bool CheckZone(WorldSave save, ZoneDefinition zone, StoryBook? story, CraftingBook? crafting, Market? market, GuildBook? guild = null)
        {
            if (save.Zone != zone.Id) throw new ArgumentException($"Sauvegarde de la zone « {save.Zone} », pas de « {zone.Id} ».", nameof(save));
            // Sous-lot V1.7 : la maîtresse de guilde est un PNJ de l'histoire.
            if (guild != null && (story is null || !story.HasNpc(guild.Npc))) throw new ArgumentException("Guilde sans l'histoire de sa maîtresse.", nameof(guild));
            // Sous-lot V1.1 : les marchands sont des PNJ de l'histoire.
            if (market != null && (story is null || market.Book.Merchants.Any(m => !story.HasNpc(m.Npc))))
                throw new ArgumentException("Commerce sans l'histoire de ses PNJ.", nameof(market));
            if (save.Character is SavedCharacter c)
            {
                // Sous-lot 12.7 : le chef arrive avec la session sous l'identité de sa forme ; un personnage qui la porte rendrait son arrivée
                // impossible (refusé ici, avant l'ouverture de la zone).
                if (zone.Bosses.Any(x => x.Forms.Any(f => f.Id == c.Id)))
                    throw new ArgumentException($"Personnage « {c.Id} » : identité d'une forme du chef de {zone.Id}.", nameof(save));
                if (story != null) Narrative.CheckSaved(story, c.Story, guild);
                if (crafting != null) Workshop.CheckSaved(crafting, c.Professions);
            }
            CheckRepairMerchants(crafting, market);   // sous-lot V1.4
            return true;
        }

        /// <summary>Table de butin d'une créature : celle donnée à l'ouverture, sinon celle de sa population.</summary>
        private LootTable? LootFor(string combatant)
        {
            if (_lootTables.TryGetValue(combatant, out LootTable table)) return table;
            // Sous-lot 12.7 : la dernière forme du chef donne son butin.
            // Sous-lot V2.28b (2c) : seulement un chef de la session du personnage (les identités d'une autre session ne sont pas les siennes).
            foreach (BossFight f in _fights)
                if (ReferenceEquals(f.Session, Zone) && f.Boss.Loot is string bossLoot && f.IsFinalForm(combatant) && _items.TryGetLoot(bossLoot, out LootTable bossTable))
                    return bossTable;
            // Sous-lot V2.5 : une créature d'événement donne le butin de la population dont elle prend le modèle.
            return PopulationOfCombatant(combatant) is { Loot: string id } && _items.TryGetLoot(id, out LootTable found) ? found : null;
        }

        /// <summary>
        /// Sous-lot V2.31 (décision de Damien du 16 novembre 2026 : le pont suspendu, vrai troisième passage sur la rivière) : passages que les
        /// effets d'une quête terminée (les siens et ceux de ses étapes, V2.40 : la passerelle des Ronces à la fin du chapitre 1) ouvrent et que la sauvegarde n'a pas encore (sauvegarde d'avant l'ajout de l'effet) ; vide sans histoire,
        /// sans personnage ou pour une autre zone que celle de l'histoire. Les passages ne se referment jamais : les rouvrir ne change rien d'autre.
        /// </summary>
        internal static IReadOnlyList<string> CaughtUpPassages(WorldSave save, ZoneDefinition zone, StoryBook? story, string? storyZone)
        {
            if (story is null || save.Character is not { } hero || (storyZone ?? zone.Id) != zone.Id) return Array.Empty<string>();
            var consumed = new HashSet<string>(save.Consumed, StringComparer.Ordinal);
            return story.Quests
                .Where(q => hero.Story.Quests.TryGetValue(q.Id, out QuestProgress? p) && p.Step == QuestProgress.Done)
                .SelectMany(q => q.Effects.Concat(q.Steps.SelectMany(s => s.Effects)))   // V2.40 : les étapes aussi (fin du chapitre 1)
                .Where(e => e.Kind == EffectKind.OpenPassage && zone.Passages.Any(p => p.Id == e.Id) && !consumed.Contains(zone.PassageKey(e.Id)))
                .Select(e => e.Id).Distinct(StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Sous-lot 12.4 : ouvre pour de bon un passage de la zone (raccourci du moulin) : sa clé entre au registre du monde, gardé dans la
        /// sauvegarde. L'obstacle disparaît à la session suivante. Faux s'il était déjà ouvert.
        /// </summary>
        /// <exception cref="InvalidOperationException">Partie sans zone du monde.</exception>
        /// <exception cref="ArgumentException">Passage inconnu de la zone.</exception>
        public bool OpenPassage(string passage)
        {
            ZoneDefinition zone = Definition ?? throw new InvalidOperationException("Partie sans zone du monde.");
            if (zone.Passages.All(p => p.Id != passage)) throw new ArgumentException($"Passage « {passage} » inconnu de {zone.Id}.", nameof(passage));
            return Zone.Consume(zone.PassageKey(passage));
        }

        public bool IsPassageOpen(string passage) => Definition is { } zone && Registered(zone.PassageKey(passage));

        /// <summary>
        /// Revue Codex de la PR #206 : clés des passages de <paramref name="zone"/> qui sont aussi des passages des saisons et que la saison
        /// ouvre maintenant (glace du lac praticable) ; vide sans saisons ou sans date civile.
        /// </summary>
        internal IEnumerable<string> SeasonalPassageKeys(ZoneDefinition zone) =>
            _seasons is null ? Array.Empty<string>()
                : zone.Passages.Where(p => _seasons.Passages.Any(s => s.Id == p.Id) && PassageOpen(p.Id)).Select(p => zone.PassageKey(p.Id)).ToList();

        /// <summary>Vie en cours d'une population (<c>loup1</c>, puis <c>loup1_v2</c>…).</summary>
        public string CurrentCreature(string population) =>
            _host != null ? _host.CurrentOf(population) : (_populations ?? throw new InvalidOperationException("Partie sans zone du monde.")).CurrentOf(population);

        /// <summary>
        /// Sous-lot V2.9.1 (revue Codex de la PR #115) : <paramref name="combatant"/> est-il une vie revenue après la mort de la précédente ?
        /// Faux pour une première arrivée, une laisse, un retour à ses heures sans mort, et sans zone du monde. Affichage seulement.
        /// </summary>
        public bool ReturnedFromDeath(string combatant) => _host != null ? _host.ReturnedFromDeath(combatant) : _populations != null && _populations.ReturnedFromDeath(combatant);

        /// <summary>Sous-lot 12.3 : inventaire et équipement du personnage (changements effectifs à la prochaine entrée).</summary>
        public Inventory Inventory { get; }

        /// <summary>Bonus d'équipement avec lequel il est entré dans la zone.</summary>
        public GearBonus EnteredGear { get; }

        /// <summary>Sous-lot V1.3 : effets de l'équipement porté à l'entrée (objets nommés, paliers d'ensemble), ceux du combat de cette session.</summary>
        public IReadOnlyList<EquipmentEffect> EnteredEffects { get; }

        /// <summary>
        /// Sous-lot V1.2 : objets mis aux places obligatoires vides à l'entrée (sauvegarde d'une version antérieure, ou de version 7 aux places
        /// obligatoires vides) ; vide sinon.
        /// </summary>
        public IReadOnlyList<string> Restored { get; }

        /// <summary>
        /// Relecture de la PR #78 : compte rendu des propriétés tirées accordées au catalogue actuel à l'entrée (valeur ramenée dans ses
        /// bornes, propriété inconnue retirée : <see cref="EdS.Data.Items.ItemCatalog.Settle"/>), dans l'ordre du sac puis des places ; vide
        /// si rien n'a changé. Les changements vont à la prochaine sauvegarde.
        /// </summary>
        public IReadOnlyList<string> Adjusted { get; }

        /// <summary>Sous-lot V1.2 : garde du bouclier avec lequel il est entré dans la zone (null : celle des règles).</summary>
        public ShieldGuard? EnteredShield => Zone.Engine.View(CombatantId).Rules?.Shield;

        /// <summary>
        /// Porte l'équipement de la place <paramref name="place"/> de l'inventaire, au niveau actuel du personnage, à la place où il va
        /// (<see cref="Inventory.PlaceFor"/>). Sous-lot V1.2 : hors combat seulement ; V3.14 (choix de Damien du 10 décembre 2026) : la règle du
        /// voyage (<see cref="InCombatForGear"/>) ; sinon <see cref="InventoryRefusal.InCombat"/> et rien ne change.
        /// </summary>
        public InventoryRefusal Equip(int place) => InCombatForGear ? InventoryRefusal.InCombat : Inventory.Equip(place, Level);

        /// <summary>Sous-lot V1.2 : porte l'objet de la place <paramref name="place"/> à la place d'équipement <paramref name="slot"/>, hors combat.</summary>
        public InventoryRefusal EquipTo(int place, string slot) => InCombatForGear ? InventoryRefusal.InCombat : Inventory.EquipTo(place, slot, Level);

        /// <summary>Sous-lot V1.2 : ôte l'objet porté à <paramref name="slot"/>, hors combat (jamais d'une place obligatoire).</summary>
        public InventoryRefusal Unequip(string slot) => InCombatForGear ? InventoryRefusal.InCombat : Inventory.Unequip(slot);

        /// <summary>Sous-lot V1.2 : échange deux places d'une même sorte (les anneaux, les reliques), hors combat.</summary>
        public InventoryRefusal Swap(string first, string second) => InCombatForGear ? InventoryRefusal.InCombat : Inventory.Swap(first, second);

        /// <summary>Simule un tick ; rend l'expérience et le butin gagnés à ce tick (créatures vaincues).</summary>
        public SessionStep Step()
        {
            // Revue Codex de la PR #43 : un départ prend effet en fin de tick, après les morts : la présence se juge aussi au début du tick.
            _tickWasPresent = Zone.Engine.View(CombatantId).IsPresent;
            _tickZone = Zone;
            _tickId = CombatantId;
            _tickExpired = Array.Empty<BoonExpired>();
            _tickGains = Array.Empty<ExperienceGained>();
            _tickLoot = Array.Empty<LootGained>();
            // Revue Codex de la PR #45 : les populations après les récompenses (les morts du tick sont déjà attribuées) ; leurs opérations
            // refusées par le moteur sont retentées au tick suivant, sans faire échouer celui-ci.
            IReadOnlyList<PopulationEvent> population;
            if (_host != null && (!Zone.IsOver || RenewsSessions))
            {
                // Sous-lot V2.28b : le tick est celui de l'hôte des secteurs (même ordre : session, récompenses, populations).
                // Sous-lot V2.28b (2b) : une session terminée est renouvelée par l'hôte à ce tick et la partie suit le personnage dans la
                // suivante (Follow), si la zone n'a pas d'événement du monde (RenewsSessions ; les combats de chefs y continuent tels quels,
                // OpenedSector) ; sinon la partie la reprend au dernier point sûr, comme avant.
                // Relecture indépendante de la PR #156 : délégués et liste gardés d'un tick à l'autre (rien n'est alloué pour appeler l'hôte).
                _tickPopulations.Clear();
                _tickDone = false;
                WatchFlood();   // V3.24.5 : la crue monte ou baisse avec le jour du monde (gués fermés ou rouverts)
                RenewSeasonalSessions();   // revue Codex de la PR #206 : gel ou fonte en direct
                _host.Step(null, _tickPopulations, _afterZone ??= AfterSector, _reserved ??= ReservedIn);
                if (!_tickDone) AfterZone(Array.Empty<ZoneEvent>());   // le personnage n'est dans aucun secteur simulé (reprise d'un passage)
                Follow();
                if (_tickPopulations.Count == 0) population = Array.Empty<PopulationEvent>();
                else
                {
                    var list = new List<PopulationEvent>(_tickPopulations.Count);
                    foreach ((string _, PopulationEvent e) in _tickPopulations) list.Add(e);
                    population = list;
                }
            }
            else
            {
                AfterZone(Zone.Step());
                population = _populations?.Step(Zone, ReservedPlaces, Wanted, HurriedPopulation) ?? Array.Empty<PopulationEvent>();
            }
            bool wasPresent = _tickWasPresent;
            IReadOnlyList<BoonExpired> expired = _tickExpired;
            IReadOnlyList<ExperienceGained> gains = _tickGains;
            IReadOnlyList<LootGained> loot = _tickLoot;
            var story = new List<StoryEvent>();
            // Sous-lot V2.5 : les événements du monde après les populations (même règle de place : réserve des quêtes, places des chefs).
            IReadOnlyList<WorldEventNotice> worldEvents = StepEvents(story);
            StepWorldBosses();   // Grand Solitaire (2e partie) : les boss du monde, en temps serveur fourni par l'hôte
            StepCompanions();   // V3.23 : la troupe suit le personnage (entrée, changement de secteur, tombés, lien)
            CombatantView me = Zone.Engine.View(CombatantId);
            // Sous-lot 12.7 : le chef (formes, victoire, récompenses une seule fois) et la défaite.
            var boss = new List<BossEvent>();
            boss.AddRange(_bossStarts);
            _bossStarts.Clear();
            var rewards = new List<(string, int)>();
            foreach (BossFight fight in _fights)
            {
                // Sous-lot V2.28b (2c) : chaque combat avance dans la session de son secteur ; une session fermée ou remplacée le laisse en
                // sommeil (le suivant commencera avec la session nouvelle).
                IReadOnlyList<BossEvent> stepped = Live(fight) ? fight.Step(fight.Session!) : Array.Empty<BossEvent>();
                foreach (BossEvent b in stepped)
                {
                    boss.Add(b);
                    // Victoire avec le personnage présent et vivant ; la première seulement est récompensée.
                    // Revue Codex de la PR #48 (4e tour) : même présence que pour l'expérience : un départ prend effet en fin de tick, après
                    // les morts ; le personnage présent au début du tick et vivant compte.
                    // Sous-lot V2.28b (2c) : présent dans la session du chef, celle où il a joué ce tick (avant un passage décidé à la fin).
                    CombatantView there = ReferenceEquals(fight.Session, _tickZone) ? _tickZone!.Engine.View(_tickId!) : me;
                    bool here = ReferenceEquals(fight.Session, _tickZone) && !there.IsDead && (there.IsPresent || (there.HasLeft && wasPresent));
                    if (b.Kind == BossEventKind.Defeated && here && !Registered(Definition!.VictoryKeyOf(fight.Boss))) fight.RewardPending = true;
                    if (b.Kind == BossEventKind.Defeated && ReferenceEquals(fight.Boss, _sourceBoss)) _sourceWonHere = here;   // relecture de la PR #252
                    if (b.Kind == BossEventKind.Defeated && here) ChiefDown(fight.Boss.Id);   // V3.21 : réveil renforcé vaincu
                }
                if (fight.RewardPending) GiveBossRewards(fight, rewards, story);
            }
            bool defeated = false;
            if (!_defeated && me.IsDead)
            {
                _defeated = true;
                defeated = true;
            }
            StepHeroic(defeated);   // V3.24.4 : chrono de la course héroïque ; une défaite l'arrête
            // Sous-lot V1.4 : dégâts reçus, et usure de l'équipement porté à la fin d'un combat (hors du moteur).
            WearReport? wear = TrackWear(defeated);
            // Sous-lot V1.1 : points sûrs approchés, découverts pour de bon (voyage rapide).
            DiscoverSafePoints(story);
            // Sous-lot V2.28 : dernier point sûr approché, où la partie reprendra (sauvegarde v19).
            TrackSafePoint();
            // Sous-lot V1.9.6 : gestes du joueur depuis le tick précédent (coups portés, coups bloqués, parades parfaites), pour le tutoriel.
            Practice(me);
            // V3.16 : temps hors combat du personnage (repos : les PV remontent lentement hors combat).
            TrackRest(me);
            // Sous-lot V2.29 (2) : cases vues et points de vue, avant les quêtes (une découverte peut servir de condition).
            Explore(story);
            // Lieux reconstruits (sous-lot V2.43.1) : découvertes faites et paliers complets, avant les quêtes (un fait de chantier peut servir de condition).
            StepRebuilds(story);
            // Sous-lot V2.42.1 : corruption qui s'étend et recule (annonces des terres gagnées, plus fortes, reculées ou purifiées).
            StepCorruption();
            // V3.19 : exploration récompensée (bête d'une chasse vaincue, rang d'explorateur), annoncée au tick suivant.
            StepDiscoveries();
            // V3.21 : pièges (marée, attention), réveil renforcé vaincu, annonces des donjons.
            StepDungeons(story);
            StepRares();   // V3.22 : annonces des rares nommées
            StepArena();   // V3.22 : la manche en cours de l'arène du camp
            // Sous-lot 12.5 : quêtes, découvertes et confiance, après les récompenses (objectifs « vaincre »), les populations et le chef.
            Narrative?.Step(story);
            // V3.17 : bonus contre la cible du bestiaire, trophées et hauts faits (après les quêtes : un fait appris compte dès ce tick).
            StepCollections();
            // V3.24.2 : chronique du Bourg (après les quêtes et les collections : un fait appris compte dès ce tick).
            StepChronicle();
            // V3.24.6 : échoppes d'artisan (clients du jour, commis en ton absence, commande perdue).
            StepStalls();
            StepGrandOrders();   // V3.25.3 : le village complète une grande commande
            return gains.Count == 0 && loot.Count == 0 && population.Count == 0 && story.Count == 0 && boss.Count == 0 && rewards.Count == 0 && !defeated && wear is null
                && expired.Count == 0 && worldEvents.Count == 0
                ? SessionStep.Empty : new SessionStep(gains, loot, population, story, boss, rewards, defeated, wear, expired, worldEvents);
        }

        /// <summary>
        /// Réponses de Damien du 31 octobre 2026 : une créature rare de la nuit est voulue dans la zone au tick <paramref name="tick"/> de la
        /// session quand une quête ou un contrat en cours la demande (elle vient alors à coup sûr, comme avant, après son signe), ou la nuit,
        /// si le tirage de cette nuit la fait venir et qu'elle n'y a pas encore été vaincue.
        /// </summary>
        /// <summary>
        /// Revue Codex de la PR #99 : la créature de <paramref name="population"/> est-elle attendue dans la zone maintenant (même règle que son
        /// apparition : à ses heures, sa nuit rare tirée, ou demandée par une quête) ? Toujours vrai pour une créature sans heures ni nuit.
        /// Sert au guidage (l'étoile d'un objectif de famille vise une créature qu'on peut trouver).
        /// </summary>
        public bool IsAvailable(Population population)
        {
            if (population is null) throw new ArgumentNullException(nameof(population));
            if (!population.Timed && !population.Summoned) return true;
            return Wanted(population, Zone.Engine.CurrentTick);
        }

        /// <summary>
        /// V2.96 (essai joué du 2 décembre 2026, défaut 8 : « le loup du réveil, tué avant son étape : Odile dit toujours qu'il est derrière
        /// le moulin ») : les loups du moulin (<see cref="OpeningWolves"/>), sur qui l'ouverture fait faire ses gestes (frapper, se garder,
        /// parer), reviennent après <see cref="ZonePopulations.HurriedRespawnMs"/> tant qu'une quête attend l'un de ces gestes ; ensuite,
        /// leur délai ordinaire.
        /// </summary>
        private bool HurriedPopulation(Population population) =>
            Array.IndexOf(OpeningWolves, population.Creature) >= 0 && Narrative is Narrative n
            && (n.WantsPractice("strike") || n.WantsPractice("guard") || n.WantsPractice("parry"));

        /// <summary>V2.96 (défaut 8) : les loups du moulin, contre la haie du nord (place « moulin » des Vallons).</summary>
        public static readonly string[] OpeningWolves = { "loup1", "loup2" };

        private bool Wanted(Population population, long tick)
        {
            if (population.Rare != null) return RareWanted(population, tick);   // V3.22 : créature rare nommée (catalogue des rares)
            if (population.Timed)
            {
                // Sous-lot V2.1 : une créature qui a ses heures est là à ses heures ; une quête ou un contrat en cours qui la demande, elle
                // précisément (objectif « vaincre » sur son identifiant), la fait venir à toute heure, comme le loup blanc. Un objectif de
                // famille ne la force pas : les autres bêtes de sa famille sont là.
                // Sous-lot V2.4 : une créature qui a son temps (la brume) n'est là que par ce temps (et à ses heures, si elle en a).
                if (Narrative?.Hunts(population.Creature, string.Empty) == true) return true;
                WorldTime time = Zone.Clock.At(checked(Zone.StartWorldTick + tick));
                // V3.21 (revue Codex de la PR #368) : une chasse à la tanière (V3.19) réclame sa bête, mais seulement à ses heures : le fantôme
                // du frère Gaucelin, tanière trouvée, ne reste pas (ni ne revient) en plein jour. Son temps et sa saison ne la retiennent pas.
                if (population.Hours is PopulationHours hours && !hours.IsActive((int)time.Phase)) return false;
                // V3.24.7 : une créature de la Nuit Rouge ne vient que les nuits de lune fendue (à ses heures).
                if (population.RedNight) return RedNightAt(time);
                if (HuntWants(population.Creature)) return true;   // V3.19 : chasse à la tanière
                // Sous-lot V2.44.2 (décision de Damien du 20 novembre 2026) : une créature de saison n'est là qu'en sa saison (les ours hibernent).
                if (population.Seasons is PopulationSeasons seasons && !seasons.IsActive((Season)SeasonIndex)) return false;
                // V3.23.26 (décision de Damien du 19 décembre 2026) : un Écho de la brume ne vient que les jours où le tirage du jour, au
                // taux de la saison, le fait venir (et par la brume, comme les autres créatures à temps).
                if (population.MistEcho != null && MoonEchoesOut(time)) return true;   // V3.24.7 : la Nuit Rouge, tous les Échos sortent
                if (population.MistEcho != null && !MistEchoComes(population, time)) return false;
                return population.Weather is not PopulationWeather weather || WeatherFits(weather, time);
            }
            return NightWanted(population, tick);
        }

        /// <summary>Sous-lot V2.4 : dernier temps calculé (jour, minute du monde) : il ne change qu'une fois par minute du monde.</summary>
        private (long Day, int Minute, WeatherKind Kind)? _weatherSeen;

        /// <summary>
        /// Sous-lot V2.4 (zones en schéma 9) : le temps du monde à <paramref name="time"/> (celui de la zone de l'histoire, comme les répliques
        /// des villageois et l'affichage) est-il l'un de ceux de <paramref name="weather"/> ?
        /// </summary>
        private bool WeatherFits(PopulationWeather weather, WorldTime time) => ZonePopulations.Fits(weather, WeatherKindAt(time));

        /// <summary>V3.22 : le temps du monde à <paramref name="time"/> (celui de la zone de l'histoire), gardé une minute du monde.</summary>
        private WeatherKind WeatherKindAt(WorldTime time)
        {
            if (!(_weatherSeen is { } seen && seen.Day == time.Day && seen.Minute == time.Minute))
                _weatherSeen = seen = (time.Day, time.Minute, WorldWeather.At(_storyZone ?? Zone.Id, time).Kind);
            return seen.Kind;
        }

        private bool NightWanted(Population population, long tick)
        {
            if (Narrative?.Hunts(population.Creature, population.Family) == true || HuntWants(population.Creature)) return true;   // V3.19 : chasse à la tanière
            if (!(NightCreatures.NightOf(Zone.Clock.At(checked(Zone.StartWorldTick + tick))) is long night)) return false;
            return !Registered(NightCreatures.Key(Zone.Id, night, population.Creature)) && NightCreatures.Appears(Zone.Id, night, population);
        }

        /// <summary>
        /// Réponses du 31 octobre 2026 : une créature rare de la nuit vaincue la nuit garde la clé de cette nuit au registre du monde (elle ne
        /// revient pas avant la nuit suivante, même après une halte). Le registre garde la place des morts possibles d'un tick : sans elle, la
        /// clé n'est pas gardée (la créature pourra revenir cette nuit-là).
        /// </summary>
        /// <param name="worldTick">Revue Codex de la PR #157 (1er tour) : tick du <b>monde</b> de la mort (celui de la session de son secteur,
        /// converti par l'appelant).</param>
        internal void NightDefeated(Population population, long worldTick)
        {
            if (population.Rare != null)
            {
                RareFell(population, worldTick);   // V3.22 : la rare nommée ne revient pas avant sa prochaine occasion
                return;
            }
            if (population.Night is null || !(NightCreatures.NightOf(Zone.Clock.At(worldTick)) is long night)) return;
            if (RegistryRoom - 1 >= DeathReserve) Zone.Consume(NightCreatures.Key(Zone.Id, night, population.Creature));
        }

        /// <summary>Expérience et butin des morts du tick (premières attributions), rangés dans le personnage et l'inventaire.</summary>
        private void Reward(IReadOnlyList<ZoneEvent> events, bool wasPresent, out IReadOnlyList<ExperienceGained> experience, out IReadOnlyList<LootGained> rolls)
        {
            CombatantView me = Zone.Engine.View(CombatantId);
            bool here = !me.IsDead && (me.IsPresent || (me.HasLeft && wasPresent));
            var gains = new List<ExperienceGained>();
            var loot = new List<LootGained>();
            foreach (ZoneEvent e in events)
            {
                if (e.Kind != ZoneEventKind.Death || !e.FirstTime || e.Combatant == CombatantId) continue;
                CombatantView creature = Zone.Engine.View(e.Combatant);
                if (creature.Kind != CombatantKind.Assailant || creature.MaxHealth is not long maxHealth) continue;
                if (IsWorldBossForm(e.Combatant)) continue;   // Grand Solitaire : son butin est celui de l'événement, jamais une expérience de créature
                if (IsArenaFighter(e.Combatant)) continue;   // V3.22 : un combattant de l'arène ne rapporte que la récompense de l'épreuve
                if (PopulationOf(e.Combatant) is Population rare) NightDefeated(rare, checked(Zone.StartWorldTick + e.Tick));   // réponses du 31 octobre 2026
                // Le personnage doit être là, et vivant, quand la créature tombe (solo : il est seul à pouvoir l'avoir vaincue).
                // Sous-lot V2.4 (bêtes qui se battent) : et il doit l'avoir frappée ; une bête tuée par d'autres bêtes ne compte pas (ni
                // expérience, ni butin, ni objectif « vaincre »).
                if (!here || !creature.HurtByCharacter) continue;
                int before = Level;
                // Revue Codex de la PR #43 : seule l'expérience réellement ajoutée (sous le plafond) est annoncée ; rien au plafond.
                long total = Math.Min(SaveValidator.MaxXp, checked(_character.Xp + _progression.KillXp(maxHealth)));
                long xp = total - _character.Xp;
                if (xp > 0)
                {
                    _character = _character.WithXp(total);
                    gains.Add(new ExperienceGained(e, xp, before, Level));
                }
                // Sous-lot 12.3 : butin de sa table, rangé en entier ou perdu (inventaire plein).
                // Sous-lot V1.3 : un équipement qui en tire reçoit ses propriétés, tirées par la même clé (flux propre à l'objet et à son rang
                // dans la table : relecture de la PR #78, les propriétés d'un objet ne dépendent pas des autres objets tombés).
                if (LootFor(e.Combatant) is LootTable table)
                {
                    IReadOnlyList<LootRoll> rolled = Loot.Roll(table, e.Key);
                    for (int r = 0; r < rolled.Count; r++)
                    {
                        ItemStack stack = ItemRolls.Roll(_items, rolled[r].Item, rolled[r].Count, e.Key, rolled[r].Rank);
                        loot.Add(new LootGained(e, stack.Item, stack.Count, Inventory.Add(stack) == InventoryRefusal.None, stack.Properties));
                    }
                }
                // Sous-lot 12.5 : compte pour les objectifs « vaincre » de sa population.
                // Sous-lot V2.5 : une créature d'événement compte pour sa famille (contrats), jamais comme la créature de son modèle (le
                // meneur des bandits d'une quête reste à vaincre lui-même).
                Population? population = PopulationOf(e.Combatant);
                Population? eventModel = population is null ? _events?.Of(e.Combatant) : null;
                Narrative?.Defeated(population?.Creature ?? e.Combatant, population?.Family ?? eventModel?.Family);
                // V3.17 : compte pour le bestiaire (espèce de la population, ou du modèle d'une créature d'événement).
                CountVictory(population ?? eventModel, e.Combatant);
                HuntDefeated(population?.Creature ?? e.Combatant);   // V3.19 : la bête d'une chasse dont la tanière est trouvée
                if (population != null) RareDefeated(population.Creature);   // V3.22 : première victoire sur une rare nommée (son fait)
                // Lieux reconstruits (sous-lot V2.43.1) : compte pour les besoins de combat des chantiers où se tient le personnage.
                RebuildDefeat();
            }
            experience = gains;
            rolls = loot;
        }

        /// <summary>
        /// Récompenses de la première victoire, en entier ou pas du tout : si elles ne tiennent pas, elles attendent une place (annoncé une
        /// fois) ; données, la clé de victoire entre au registre du monde et le fait du chef est appris.
        /// </summary>
        private void GiveBossRewards(BossFight fight, List<(string, int)> given, List<StoryEvent> story)
        {
            Boss b = fight.Boss;
            string key = Definition!.VictoryKeyOf(b);
            Inventory trial = Inventory.Clone();
            // Même règle que la revue Codex de la PR #46 : la clé de victoire réserve sa place au registre avant toute mutation (registre
            // plein : les récompenses attendent, comme un inventaire plein).
            // Relecture de la PR #76 : même règle que les autres clés du registre : la clé de victoire et les morts possibles d'un tick.
            bool room = RegistryRoom - 1 >= DeathReserve;
            foreach ((string item, int count) in b.Rewards)
                if (!room || trial.Add(item, count) != InventoryRefusal.None)
                {
                    if (!fight.RewardAnnounced)
                    {
                        fight.RewardAnnounced = true;
                        story.Add(new StoryEvent(StoryEventKind.RewardBlocked, key));
                    }
                    return;
                }
            Inventory.CopyFrom(trial);
            Zone.Consume(key);
            given.AddRange(b.Rewards);
            if (Narrative != null) Narrative.Learn(b.Fact, story);
            else _pendingFacts.Add(b.Fact);
            fight.RewardPending = false;
        }

        /// <summary>Sous-lot V1.9.6 : compteurs du moteur déjà comptés pour les objectifs « practice » (coups, blocages, parades parfaites).</summary>
        private long _hitsSeen, _blocksSeen, _parriesSeen;

        private void Practice(CombatantView me)
        {
            CombatantCounters c = me.Counters;
            if (Narrative != null)
            {
                Narrative.Practiced("strike", c.Hits - _hitsSeen);
                Narrative.Practiced("guard", c.Blocks - _blocksSeen);
                Narrative.Practiced("parry", c.PerfectParries - _parriesSeen);
                // Relecture indépendante de la PR #94 : une étape « boire » ne se bloque jamais. Sans plus aucun objet de soin (bus avant
                // l'étape, vendus), le geste ne peut plus être demandé : l'étape est remplie.
                if (Narrative.WantsPractice("drink") && !HasHealing()) Narrative.Practiced("drink", StoryValidator.MaxPractice);
            }
            _hitsSeen = c.Hits;
            _blocksSeen = c.Blocks;
            _parriesSeen = c.PerfectParries;
        }

        /// <summary>
        /// Relecture de la PR #94 : il reste un objet de soin à boire. V2.96 (défaut 15) : le sac seul en décide (les charges du moteur ne
        /// sont plus que des charges possibles).
        /// </summary>
        private bool HasHealing() =>
            // Relecture indépendante de la PR #186 : une pâtisserie marquée ne se boit pas au combat : elle ne compte pas.
            Inventory.Stacks.Any(s => s.SignedBy == null && _items.Item(s.Item) is { Type: ItemType.Consumable } i && i.Heal > 0);

        /// <summary>Sous-lot V1.9.6 : scène à jouer (voir <see cref="Scene"/>), ou null.</summary>
        public Scene? PendingScene => Narrative?.PendingScene;

        /// <summary>
        /// Sous-lot V1.9.6 : passe la scène à jouer <paramref name="scene"/> (son fait de fin est appris, annoncé au tick suivant) ; faux, sans
        /// rien changer, si elle n'est pas à jouer.
        /// </summary>
        public bool SkipScene(string scene) => Narrative?.SkipScene(scene) ?? false;

        /// <summary>
        /// Sous-lot V1.9.6 : la porte <paramref name="door"/> de cette zone mène à la zone d'une scène qui n'est pas à jouer : elle reste fermée.
        /// Une porte qui ne mène pas à une scène n'est jamais fermée ainsi.
        /// </summary>
        public bool SceneDoorClosed(Door door)
        {
            if (door is null) throw new ArgumentNullException(nameof(door));
            if (Narrative is null || !(Narrative.Book.SceneIn(door.To) is Scene scene)) return false;
            return !ReferenceEquals(Narrative.PendingScene, scene);
        }

        /// <summary>Faits du chef appris sans histoire chargée : gardés pour la sauvegarde.</summary>
        private readonly List<string> _pendingFacts = new List<string>();

        /// <summary>Sauvegarde à ce tick : monde de la zone et personnage à jour.</summary>
        public WorldSave Save()
        {
            WorldSave world = Zone.Save();
            // Sous-lot V1.4 : les dégâts déjà reçus dans le combat en cours comptent dans l'usure sauvegardée (halte, reprise, sortie).
            SavedCharacter character = InventoryToSave().SaveInto(_character);
            // V3.24.6 (revue Codex de la PR #408) : les pièces de ta main écrites bornées au sac (sans rien changer à la partie).
            SavedStalls stalls = ClampedStalls();
            if (!ReferenceEquals(stalls, _character.Stalls)) character = character.WithStalls(stalls);
            if (_stallScene != null) character = WithStallSceneSettled(character);   // V3.30.0 : un marchandage en cours s'écrit vendu au prix affiché
            if (Narrative != null) character = character.WithStory(Narrative.ToSaved());
            else if (_pendingFacts.Count > 0)
                character = character.WithStory(new SavedStory(character.Story.Facts.Concat(_pendingFacts), character.Story.Quests, character.Story.Trust,
                    character.Story.Discoveries, character.Story.Tracked, character.Story.Guild, character.Story.Hunted, character.Story.Reputation,
                    character.Story.Festivals));
            if (Workshop != null) character = character.WithProfessions(Workshop.Professions);
            character = character.WithBoons(ActiveBoons);   // sous-lot V1.8c : bonus actifs et temps qui leur reste, tel quel
            if (Market != null) character = character.WithStock(StockToSave(character.Stock));   // sous-lot V2.10 : les lignes revenues à rien ne sont plus écrites
            character = PlayerCharacters.GiveHorse(character, character.Story);   // sous-lot V2.28d (2b) : le cheval, donné à la fin du chapitre 1
            character = WithExploration(character);   // sous-lot V2.29 (2) : cases vues de la région
            character = WithWorldBossOccurrences(character);   // V3.23 (sauvegarde v39) : occurrences en cours des boss du monde
            character = WithHeroicTicks(character);   // V3.24.4 (sauvegarde v45) : le chrono de la course héroïque, couru dans cette session
            // Sous-lot V2.28b (2) : sur une aire à plusieurs secteurs, la sauvegarde est celle du monde : session du monde, registre du monde et
            // de chaque session ouverte, dernière session de chaque secteur.
            if (_host != null && !_host.Map.HomeHoldsArea)
                return new WorldSave(world.Zone, world.WorldTick, _host.Session, _host.Consumed, character, sectors: _host.SectorSessions, resume: Resume);
            return new WorldSave(world.Zone, world.WorldTick, world.Sessions, world.Consumed, character, sectors: _sectors, resume: Resume);
        }
    }
}
