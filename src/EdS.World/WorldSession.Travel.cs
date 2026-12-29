using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Characters;
using EdS.Data.Dungeons;
using EdS.Data.Saves;
using EdS.Data.Seasons;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>Motif d'un refus de voyage rapide (rien n'a changé).</summary>
    public enum TravelRefusal
    {
        None = 0,

        /// <summary>
        /// En plein combat pour le voyage (<see cref="WorldSession.InCombatForTravel"/>, V3.11.1) : un ennemi vivant à moins de
        /// <see cref="WorldSession.TravelCombatRange"/>, un ennemi engagé à moins de <see cref="WorldSession.CombatRange"/>, ou un ennemi
        /// engagé qui vise le personnage.
        /// </summary>
        InCombat = 1,

        /// <summary>Destination inconnue : zone ou point sûr absent des données, ou intérieur (on y entre par sa porte).</summary>
        UnknownPlace = 2,

        /// <summary>Point sûr pas encore découvert.</summary>
        NotDiscovered = 3,

        /// <summary>Personnage absent ou tombé, dialogue ouvert, ou reprise à faire.</summary>
        Unavailable = 4,

        /// <summary>La sauvegarde du départ a échoué (disque plein) : on reste où l'on est.</summary>
        SaveFailed = 5,

        /// <summary>
        /// Le personnage est déjà à ce point sûr (même zone, à <see cref="WorldSession.DiscoverRange"/>) : le voyage n'y mènerait nulle part
        /// et ne servirait qu'à rendre les PV (la halte est faite pour cela).
        /// </summary>
        AlreadyHere = 6,

        /// <summary>
        /// Décision de Damien du 13 novembre 2026, 19 h 51 (« Non 2 pardon ») : la destination n'a aucune place libre à 8 m (règle d'arrivée à
        /// un point sûr, <see cref="WorldSession.SafeArrival(WorldSave, ZoneDefinition, EdS.Data.Characters.CharacterProgression, string?, string?)"/>) :
        /// le voyage est refusé, le personnage ne bouge pas. Jugé au moment du voyage (la règle demande la session d'arrivée telle qu'elle
        /// s'ouvrirait), pas par <c>CanTravel</c>.
        /// </summary>
        Blocked = 7,
    }

    /// <summary>
    /// Sous-lot V1.1 : points sûrs découverts et voyage rapide. Un point sûr d'une zone du dehors est découvert quand le personnage, présent
    /// et vivant, s'en approche à <see cref="DiscoverRange"/> (celui où commence une session l'est d'emblée) ; sa clé
    /// (<see cref="ZoneDefinition.SafePointKey"/>) entre au registre du monde, gardé dans la sauvegarde. Le voyage rapide mène à un point sûr
    /// découvert, hors combat (<see cref="InCombatForTravel"/> depuis V3.11.1, moins stricte que la règle de la halte) ; il reprend le chemin d'une porte (sauvegarde,
    /// puis nouvelle session au point d'arrivée : <c>AdventureSession.Travel</c>). Gratuit dans la vague 1 (le prix éventuel sera un réglage).
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Distance d'un point sûr qui le fait découvrir (provisoire : celle de la halte).</summary>
        public static readonly Fixed DiscoverRange = Fixed.FromInt(5);

        /// <summary>En plein combat avec un ennemi vivant à moins de cette distance (règle de la halte et des talents, provisoire).</summary>
        public static readonly Fixed CombatRange = Fixed.FromInt(12);

        /// <summary>
        /// V3.11.1 (choix A2 de Damien, 9 décembre 2026) : pour le voyage rapide, un ennemi calme ne compte qu'à moins de cette distance
        /// (l'essai joué du 9 décembre : un loup calme à 9 m refusait le voyage depuis le filon du moulin).
        /// </summary>
        public static readonly Fixed TravelCombatRange = Fixed.FromInt(5);

        /// <summary>Le point sûr <paramref name="safePoint"/> de <paramref name="zone"/> est découvert (clé au registre du monde).</summary>
        /// <summary>Sous-lot V2.7 : fait qui révèle le point sûr secret <paramref name="safePoint"/> de la zone de l'histoire, ou null.</summary>
        private string? SecretFact(string safePoint)
        {
            if (Narrative is null || !InStoryZone) return null;
            foreach ((string id, string fact) in Narrative.Book.Reputation.Hidden)
                if (id == safePoint) return fact;
            return null;
        }

        /// <summary>Sous-lot V2.7 : le point sûr <paramref name="safePoint"/> est secret et pas encore révélé (ni carte, ni repos, ni retour).</summary>
        public bool IsSecret(string safePoint) => (SecretFact(safePoint) is string fact && !Narrative!.Knows(fact)) || AwaitsRebuildSafePoint(safePoint)
            || AwaitsHomeSafePoint(safePoint);   // V2.53.2 : le point sûr de la maison, seulement une fois achetée

        /// <summary>
        /// Sous-lot V2.7 (remarque de Codex sur la PR #116, tour 3) : le premier point sûr de la zone de la partie, dans l'ordre de la zone, à
        /// <paramref name="range"/> de <paramref name="position"/> (écart entre les centres) et pas secret : celui d'une halte et du retour ;
        /// null s'il n'y en a pas.
        /// </summary>
        public SafePoint? RestPointNear(GroundVector position, Fixed range)
        {
            if (Definition is null) return null;
            long limit = checked(range.Raw * range.Raw);
            foreach (SafePoint s in Definition.SafePoints)
            {
                long dx = checked(s.Position.X.Raw - position.X.Raw), dz = checked(s.Position.Z.Raw - position.Z.Raw);
                if (checked(dx * dx + dz * dz) <= limit && !IsSecret(s.Id)) return s;
            }
            return null;
        }

        /// <summary>
        /// Sous-lot V2.7 (réponse de Damien du 7 novembre 2026) : le couvre-feu tombe : la faction du couvre-feu hait le personnage, il est
        /// dans son lieu à l'un de ses moments, présent, vivant et hors combat ; le point sûr où il est reconduit, sinon null. V3.25.4 : jamais
        /// pendant la trêve d'une fête d'occasion (<see cref="FeastTruce"/>).
        /// </summary>
        public string? CurfewSafePoint
        {
            get
            {
                if (!(Narrative is Narrative n) || !(n.Book.Reputation.Curfew is ReputationCurfew c) || !InStoryZone || _defeated) return null;
                if (n.StandingIndex(c.Faction) != 0 || !c.Phases.Contains(Narrative.PhaseId(Zone.Time.Phase))) return null;
                if (!((INarrativeWorld)this).InPlace(c.Place) || InCombat || FeastTruce) return null;
                return c.SafePoint;
            }
        }

        // --- Reprise au dernier point sûr (sous-lot V2.28, PLAN_GRANDE_CARTE.md § 3 ; sauvegarde v19) ---------------------------------

        /// <summary>Distance d'un point sûr (écart entre les centres) qui en fait le point de reprise : celle de la halte et de la découverte.</summary>
        public static readonly Fixed RestRange = DiscoverRange;

        /// <summary>Point de reprise de la sauvegarde d'entrée, rendu tel quel par une session sans zone du monde.</summary>
        private readonly SavedResume? _savedResume;

        private string? _lastSafePoint;
        private SectorMap? _resumeSectors;

        /// <summary>
        /// Sous-lot V2.28 : point sûr de la zone de la partie où elle reprendra : celui où la session a commencé (entrée, halte, voyage ;
        /// arrivé par une porte : le plus proche d'elle, hors point secret), puis le dernier dont le personnage, présent et vivant, s'est
        /// approché à <see cref="RestRange"/> (<see cref="RestPointNear"/> : jamais un point secret pas encore révélé). Null sans zone du monde.
        /// </summary>
        public string? LastSafePoint => _lastSafePoint;

        /// <summary>
        /// Sous-lot V2.28 : point de reprise à sauvegarder : <see cref="LastSafePoint"/> et, pour une zone à région, le secteur de simulation
        /// qui possède sa place (<see cref="SectorMap.OwnerOf"/>). Sans zone du monde : celui de la sauvegarde d'entrée, inchangé.
        /// <para>V3.23.11 (décision de Damien du 15 décembre 2026, « Oui, place exacte », qui remplace la reprise au seul dernier point sûr du
        /// 13 novembre 2026) : avec la place exacte du personnage et son regard (<see cref="ResumePlace"/>) quand reprendre là est sûr ; sinon
        /// le point sûr seul, comme avant.</para>
        /// </summary>
        public SavedResume? Resume
        {
            get
            {
                if (Definition is null || _lastSafePoint is null) return _savedResume;
                SavedResumePosition? place = ResumePlace;
                if (Definition.Region is null || Definition.Setup.Space is null) return new SavedResume(_lastSafePoint, null, place);
                SafePoint point = Definition.SafePoints.First(s => s.Id == _lastSafePoint);
                _resumeSectors ??= SectorMap.For(Definition);
                return new SavedResume(_lastSafePoint, _resumeSectors.OwnerOf(point.Position), place);
            }
        }

        /// <summary>V3.23.11 : place exacte et regard où cette session a été ouverte par une reprise à la place (null : ouverte ailleurs).</summary>
        private SavedResumePosition? _openedAtPlace;

        /// <summary>
        /// V3.23.11 (décision de Damien du 15 décembre 2026, « Oui, place exacte ») : la place du personnage et son regard, à écrire dans la
        /// sauvegarde (<see cref="Resume"/>), ou null : la partie reprendra au point sûr. Null (reprendre là serait interdit ou dangereux, choix
        /// de V3.23.11) : zone sans espace ; personnage tombé, défait ou en plein combat (<see cref="InCombat"/> : ennemi à moins de 12 m, ou
        /// qui le vise à sa laisse) ; une manche de l'arène en cours (<see cref="ArenaNow"/>) ; le défi de la source en cours ; à la distance
        /// d'attention d'un piège de la zone, <b>armé ou désarmé</b> (revue Codex de la PR #383 : le chargement réarme tout piège,
        /// <see cref="NearTrap"/>). Pas encore entré dans la session (avant son premier tick) : la place où elle a
        /// été ouverte par une reprise à la place, s'il y en a une (une sauvegarde aussitôt après le chargement ne la perd pas). La monture n'est
        /// pas gardée (la partie reprend à pied) ; l'eau (glace fondue entre deux parties, marée) est jugée à la reprise
        /// (<see cref="ResumePlaceFree"/> : repli au point sûr).
        /// </summary>
        public SavedResumePosition? ResumePlace
        {
            get
            {
                if (Definition?.Setup.Space is null || IsDefeated) return null;
                CombatantView me = Zone.Engine.View(CombatantId);
                if (me.IsDead) return null;
                if (!me.IsPresent || !(me.Position is GroundVector at)) return Zone.Engine.CurrentTick == 0 ? _openedAtPlace : null;
                if (InCombat || ArenaNow != null || SourceChallengeUnderway) return null;
                if (NearTrap(_dungeons, Definition.Id, at)) return null;
                GroundVector facing = me.Facing is GroundVector f && (f.X.Raw != 0 || f.Z.Raw != 0)
                    && SavedResumePosition.IsFacingComponent(f.X) && SavedResumePosition.IsFacingComponent(f.Z) ? f : CombatantPlacement.DefaultFacing;
                if (!SavedResumePosition.InSpace(at.X) || !SavedResumePosition.InSpace(at.Z)) return null;
                return new SavedResumePosition(at, facing);
            }
        }

        /// <summary>
        /// Sous-lot V2.28 : met à jour <see cref="LastSafePoint"/> d'après la place du personnage (présent et vivant) ; rend vrai s'il a
        /// changé. Faite à chaque tick (<see cref="Step"/>) ; l'hôte la refait avant une halte (un fait appris hors d'un tick peut révéler un
        /// point sûr secret tout proche). Ne change rien d'autre.
        /// </summary>
        public bool TrackSafePoint()
        {
            if (Definition is null) return false;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p)) return false;
            if (!(RestPointNear(p, RestRange) is SafePoint near) || near.Id == _lastSafePoint) return false;
            _lastSafePoint = near.Id;
            return true;
        }

        /// <summary>
        /// Point sûr non secret le plus proche de <paramref name="position"/> (écart entre les centres ; à égalité, ordre ordinal des
        /// identifiants) ; l'entrée de la zone s'ils sont tous secrets.
        /// </summary>
        private string NearestSafePoint(GroundVector position)
        {
            SafePoint? best = null;
            long bestDistance = 0;
            foreach (SafePoint s in Definition!.SafePoints)
            {
                if (IsSecret(s.Id)) continue;
                long dx = checked(s.Position.X.Raw - position.X.Raw), dz = checked(s.Position.Z.Raw - position.Z.Raw);
                long distance = checked(dx * dx + dz * dz);
                if (best is null || distance < bestDistance || (distance == bestDistance && string.CompareOrdinal(s.Id, best.Id) < 0))
                {
                    best = s;
                    bestDistance = distance;
                }
            }
            return (best ?? Definition.Entry).Id;
        }

        /// <summary>
        /// Sous-lot V2.28 : point sûr de <paramref name="zone"/> où reprend la partie de <paramref name="save"/> (à passer à la session),
        /// ou null : l'entrée de la zone. Fonction pure. Le point de reprise de la sauvegarde vaut s'il est de cette zone, s'il existe encore
        /// dans ses données et s'il n'est pas un point secret que le personnage ne connaît pas (<paramref name="story"/>, dans la zone de
        /// l'histoire <paramref name="storyZone"/>) ; sinon l'entrée, sans erreur (des données ont changé depuis la sauvegarde). Le secteur
        /// sauvegardé n'est pas comparé : le point sûr fait foi, son secteur est recalculé à la sauvegarde suivante.
        /// </summary>
        public static string? ResumeSafePoint(WorldSave save, ZoneDefinition zone, StoryBook? story = null, string? storyZone = null)
        {
            if (save is null) throw new ArgumentNullException(nameof(save));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (!(save.Resume is SavedResume resume) || save.Zone != zone.Id || zone.SafePoints.All(s => s.Id != resume.SafePoint)) return null;
            if (story != null && zone.Id == (storyZone ?? zone.Id))
                foreach ((string id, string fact) in story.Reputation.Hidden)
                    if (id == resume.SafePoint && !(save.Character?.Story.Facts.Contains(fact) ?? false)) return null;
            return resume.SafePoint;
        }

        /// <summary>
        /// Sous-lot V2.28 (relecture indépendante de la PR #155) : arrivée d'une partie relancée, d'une halte ou d'une reprise après une
        /// défaite : le point sûr de reprise de la sauvegarde (<see cref="ResumeSafePoint"/>), par la règle d'arrivée à un point sûr
        /// (<see cref="SafeArrival(WorldSave, ZoneDefinition, CharacterProgression, string?, string?)"/>). Fonction pure : même sauvegarde et
        /// mêmes données, même arrivée. À passer à la session (<c>safePoint</c>, <c>place</c>).
        /// </summary>
        public static (string? SafePoint, GroundVector? Place) ResumeArrival(WorldSave save, ZoneDefinition zone, CharacterProgression progression,
            StoryBook? story = null, string? storyZone = null) => ResumeArrival(save, zone, progression, story, storyZone, SectorWorld.ArrivalRings);

        /// <summary>Anneaux de 0,5 m de la règle d'arrivée à un point sûr (16 : 8 m au plus), comme l'arrivée dans un secteur.</summary>
        public const int ArrivalRings = SectorWorld.ArrivalRings;

        /// <summary>La même règle sur <paramref name="rings"/> anneaux de 0,5 m (essais ; la partie en prend <see cref="ArrivalRings"/>).</summary>
        /// <param name="closed">V3.24.5 (revue Codex de la PR #409) : clés des passages que la crue ferme à l'arrivée (<see cref="FloodClosedKeys"/>).</param>
        public static (string? SafePoint, GroundVector? Place) ResumeArrival(WorldSave save, ZoneDefinition zone, CharacterProgression progression,
            StoryBook? story, string? storyZone, int rings, IEnumerable<string>? closed = null) =>
            SafeArrival(save, zone, progression, ResumeSafePoint(save, zone, story, storyZone), storyZone, rings, closed);

        /// <summary>
        /// V3.23.11 (sauvegarde v40, décision de Damien du 15 décembre 2026) : arrivée d'une partie relancée quand la sauvegarde porte une
        /// place exacte de reprise (<see cref="SavedResume.Position"/>). Fonction pure.
        /// <list type="number">
        /// <item>La place exacte, face au regard sauvegardé (<c>Facing</c> non nul), si le point sûr de reprise vaut
        /// (<see cref="ResumeSafePoint"/> : de cette zone, existant, pas un point secret inconnu) <b>et</b> si la place est franchissable telle
        /// quelle au début de la session (<see cref="ResumePlaceFree"/> : dans les bornes de l'espace, hors de tout obstacle, ni créature de
        /// départ ni première forme de chef dessus ; les passages saisonniers que la date ouvre comptent, <paramref name="seasonalOpen"/>)
        /// <b>et</b> hors de la distance d'attention de tout piège de la zone (<paramref name="dungeons"/>, <see cref="NearTrap"/> : revue Codex
        /// de la PR #383, le chargement réarme les pièges). Elle n'est jamais déplacée : une place qui ne va pas telle quelle ne vaut pas.</item>
        /// <item>Sinon la règle d'avant (<see cref="ResumeArrival(WorldSave, ZoneDefinition, CharacterProgression, StoryBook?, string?, int)"/>) :
        /// le point sûr, sa place libre la plus proche, ou l'entrée de la zone ; regard par défaut (<c>Facing</c> null). Sans erreur : une place
        /// hors de la zone, dans un mur ou sur l'eau ramène au point sûr (choix documenté de V3.23.11 : la sauvegarde reste lisible, la partie
        /// jamais bloquée).</item>
        /// </list>
        /// </summary>
        public static (string? SafePoint, GroundVector? Place, GroundVector? Facing) ResumeArrivalAt(WorldSave save, ZoneDefinition zone,
            CharacterProgression progression, StoryBook? story = null, string? storyZone = null, int rings = SectorWorld.ArrivalRings,
            IEnumerable<string>? seasonalOpen = null, DungeonBook? dungeons = null, IEnumerable<string>? closed = null)
        {
            if (save is null) throw new ArgumentNullException(nameof(save));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (progression is null) throw new ArgumentNullException(nameof(progression));
            string? safePoint = ResumeSafePoint(save, zone, story, storyZone);
            // V3.24.5 (revue Codex de la PR #409, P1) : un gué en crue est fermé pour la place exacte comme pour la session (repli au point sûr).
            List<string>? shut = closed?.ToList();
            if (safePoint != null && save.Resume?.Position is SavedResumePosition exact && ResumePlaceFree(save, zone, progression, exact.At, storyZone, seasonalOpen, dungeons, shut))
                return (safePoint, exact.At, exact.Facing);
            (string? at, GroundVector? place) = ResumeArrival(save, zone, progression, story, storyZone, rings, shut);
            return (at, place, null);
        }

        /// <summary>
        /// V3.23.11 : la place <paramref name="at"/> est franchissable telle quelle au début d'une session de <paramref name="zone"/> ouverte sur
        /// <paramref name="save"/> (même zone réglée au niveau du personnage, même décor à l'heure, au temps et à la saison de la sauvegarde,
        /// mêmes créatures de départ et premières formes des chefs) : l'emprise du personnage est dans les bornes de l'espace, ne touche aucun
        /// obstacle (murs, eau, passages fermés ; <paramref name="seasonalOpen"/> : clés des passages saisonniers que la date ouvre) ni aucune
        /// emprise solide posée au début ; ni à la distance d'attention d'un piège de la zone (<paramref name="dungeons"/>, <see cref="NearTrap"/>,
        /// armé ou non : revue Codex de la PR #383) ; ni enfermée (<see cref="Enclosed"/>, V3.23.13 : revue Codex de la PR #385, une place
        /// sauvegardée là où la cage de la garde a été posée depuis). Fonction pure. Une zone sans espace (combat abstrait) n'a pas de place
        /// exacte : faux.
        /// </summary>
        /// <param name="closed">V3.24.5 (revue Codex de la PR #409) : clés des passages que la crue ferme (<see cref="FloodClosedKeys"/>) : leurs
        /// obstacles restent, même ouverts pour de bon par une quête.</param>
        public static bool ResumePlaceFree(WorldSave save, ZoneDefinition zone, CharacterProgression progression, GroundVector at, string? storyZone = null,
            IEnumerable<string>? seasonalOpen = null, DungeonBook? dungeons = null, IEnumerable<string>? closed = null)
        {
            if (save is null) throw new ArgumentNullException(nameof(save));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (progression is null) throw new ArgumentNullException(nameof(progression));
            if (zone.Setup.Space is null || NearTrap(dungeons, zone.Id, at)) return false;
            ZoneDefinition played = ForPlayer(zone, save, progression, storyZone);
            CombatSetup setup = ZoneSetups.For(played, SessionKeysAt(save.Consumed.Concat(seasonalOpen ?? Array.Empty<string>()), closed), StartPhase(played, save),
                StartWeather(played, save, storyZone), StartSeason(played, save));
            List<CombatantSetup> forms = played.Bosses.Select(b => (CombatantSetup)b.Forms[0]).ToList();
            return FreeArrival(setup, forms, at, CharacterRadius, 0) == at
                && !Enclosed(setup.Space!, at, CharacterRadius, zone.SafePoints.Select(p => p.Position).Concat(zone.Doors.Select(d => d.Position)));
        }

        /// <summary>V3.24.5 : les clés d'une session qui s'ouvre (registre et passages saisonniers ouverts), sans les passages fermés par la crue.</summary>
        private static IEnumerable<string> SessionKeysAt(IEnumerable<string> keys, IEnumerable<string>? closed)
        {
            if (closed is null) return keys;
            var shut = new HashSet<string>(closed, StringComparer.Ordinal);
            return shut.Count == 0 ? keys : keys.Where(k => !shut.Contains(k)).ToList();
        }

        /// <summary>V3.23.13 : demi-côté (m) du carré exploré autour d'une place de reprise pour savoir si l'on peut en sortir.</summary>
        public const int EscapeReachMeters = 4;

        /// <summary>V3.23.13 : pas (unités de virgule fixe, 0,25 m) de la grille de cette exploration.</summary>
        private const long EscapeStep = 2_500;

        /// <summary>V3.23.13 : distance (0,5 m) sous laquelle une case explorée atteint un point sûr ou une porte (une sortie).</summary>
        private const long ExitReach = 5_000;

        /// <summary>
        /// V3.23.13 (revue Codex de la PR #385) : la place <paramref name="at"/> est enfermée : un personnage de rayon <paramref name="radius"/>
        /// posé là ne peut pas, en marchant, s'éloigner de <see cref="EscapeReachMeters"/> m (bord du carré exploré) parmi les obstacles de
        /// <paramref name="space"/> (les bornes de l'espace comptent comme un mur), ni atteindre l'une des <paramref name="exits"/> (à 0,5 m
        /// près : les points sûrs et les portes de la zone ; une pièce plus petite que le carré exploré, comme la forge, n'est pas une prison
        /// puisqu'on y atteint sa porte ou son point sûr). Exemple : dans la cage de la garde, fermée par quatre
        /// obstacles bas ; une place de reprise sauvegardée là (avant la cage, V3.23.11) ramène au point sûr. Recherche en largeur sur une
        /// grille de 0,25 m (33 × 33 cases, quatre voisins) : une case est libre si l'emprise du personnage n'y touche aucun obstacle ; les
        /// cases libres de part et d'autre d'un mur sont à plus d'un pas l'une de l'autre (elles sont chacune à un rayon du mur), la grille ne
        /// traverse donc pas un mur. Entiers seulement, fonction pure.
        /// </summary>
        internal static bool Enclosed(CombatSpace space, GroundVector at, Fixed radius, IEnumerable<GroundVector> exits)
        {
            if (space is null) throw new ArgumentNullException(nameof(space));
            if (exits is null) throw new ArgumentNullException(nameof(exits));
            List<GroundVector> near = exits.ToList();
            var index = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
            int half = checked((int)(EscapeReachMeters * Fixed.Scale / EscapeStep)), side = checked(2 * half + 1);
            long x0 = at.X.Raw, z0 = at.Z.Raw, r = radius.Raw;
            bool Free(int i, int j)
            {
                long x = checked(x0 + (i - half) * EscapeStep), z = checked(z0 + (j - half) * EscapeStep);
                if (x - r < space.Min.X.Raw || x + r > space.Max.X.Raw || z - r < space.Min.Z.Raw || z + r > space.Max.Z.Raw) return false;
                return !index.AnyOverlapsCircle(x, z, r);
            }
            var seen = new bool[side, side];
            var todo = new Queue<(int, int)>();
            seen[half, half] = true;
            todo.Enqueue((half, half));
            while (todo.Count > 0)
            {
                (int i, int j) = todo.Dequeue();
                if (i == 0 || j == 0 || i == side - 1 || j == side - 1) return false;   // au bord du carré : on en sort
                long cx = checked(x0 + (i - half) * EscapeStep), cz = checked(z0 + (j - half) * EscapeStep);
                foreach (GroundVector e in near)
                {
                    long dx = checked(e.X.Raw - cx), dz = checked(e.Z.Raw - cz);
                    if (Math.Abs(dx) <= ExitReach && Math.Abs(dz) <= ExitReach && checked(dx * dx + dz * dz) <= ExitReach * ExitReach) return false;   // un point sûr, une porte
                }
                foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ni = i + di, nj = j + dj;
                    if (seen[ni, nj]) continue;
                    seen[ni, nj] = true;
                    if (Free(ni, nj)) todo.Enqueue((ni, nj));
                }
            }
            return true;
        }

        /// <summary>
        /// V3.23.11 : clés des passages de <paramref name="zone"/> qui sont des passages des saisons et que la date <paramref name="civilUtcSeconds"/>
        /// ouvre (la glace du lac praticable), d'après <paramref name="seasons"/> ; vide sans l'un ou l'autre. Fonction pure (même règle que
        /// <see cref="PassageOpen"/>).
        /// </summary>
        public static IReadOnlyList<string> SeasonalOpenKeys(ZoneDefinition zone, SeasonBook? seasons, long? civilUtcSeconds)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (seasons is null || !(civilUtcSeconds is long utc)) return Array.Empty<string>();
            SeasonState state = SeasonCalendar.AtUtc(utc);
            return zone.Passages.Where(p => seasons.Passages.Any(s => s.Id == p.Id) && seasons.Passage(p.Id).IsOpen(state.Ice)).Select(p => zone.PassageKey(p.Id)).ToList();
        }

        /// <summary>
        /// Sous-lot V2.28b : règle d'arrivée à un point sûr, la même pour toute session qui s'y ouvre (jeu relancé, halte, reprise après une
        /// défaite, voyage rapide, couvre-feu, entrée de la zone). <paramref name="safePoint"/> null : l'entrée de la zone.
        /// <list type="number">
        /// <item>La place du point sûr si elle est libre au début de la session (<c>Place</c> null).</item>
        /// <item>Sinon la place libre la plus proche par la règle d'arrivée des secteurs (<see cref="SectorWorld.NearestFree"/> : anneaux de
        /// 0,5 m jusqu'à 8 m, ordre fixe).</item>
        /// <item>Sans aucune place libre autour de lui : l'entrée de la zone (<c>SafePoint</c> null), à sa place libre la plus proche.</item>
        /// <item>Sans aucune place libre autour de l'entrée non plus : l'entrée même (l'arrivée y sera refusée tant que la place est prise ;
        /// une reprise réessaie, comme avant).</item>
        /// </list>
        /// Sans erreur : une créature posée sur un point sûr ne bloque jamais une partie. Fonction pure.
        /// </summary>
        /// <exception cref="ArgumentException">Point sûr inconnu de la zone.</exception>
        public static (string? SafePoint, GroundVector? Place) SafeArrival(WorldSave save, ZoneDefinition zone, CharacterProgression progression,
            string? safePoint, string? storyZone = null) => SafeArrival(save, zone, progression, safePoint, storyZone, SectorWorld.ArrivalRings);

        /// <summary>La même règle sur <paramref name="rings"/> anneaux de 0,5 m (essais ; la partie en prend <see cref="ArrivalRings"/>).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Anneaux hors de [0, <see cref="ArrivalRings"/>].</exception>
        /// <param name="closed">V3.24.5 (revue Codex de la PR #409) : clés des passages que la crue ferme à l'arrivée (<see cref="FloodClosedKeys"/>) :
        /// une place libre près du point sûr n'est jamais prise dans un gué en crue.</param>
        public static (string? SafePoint, GroundVector? Place) SafeArrival(WorldSave save, ZoneDefinition zone, CharacterProgression progression,
            string? safePoint, string? storyZone, int rings, IEnumerable<string>? closed = null)
        {
            if (rings < 0 || rings > ArrivalRings) throw new ArgumentOutOfRangeException(nameof(rings), rings, $"Anneaux de la règle d'arrivée hors de [0, {ArrivalRings}].");
            if (save is null) throw new ArgumentNullException(nameof(save));
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (progression is null) throw new ArgumentNullException(nameof(progression));
            SafePoint point = safePoint is null ? zone.Entry
                : zone.SafePoints.FirstOrDefault(p => p.Id == safePoint) ?? throw new ArgumentException($"Point sûr « {safePoint} » inconnu de {zone.Id}.", nameof(safePoint));
            // La session telle qu'elle s'ouvrira : même zone réglée au niveau du personnage, même décor, mêmes créatures de départ.
            ZoneDefinition played = ForPlayer(zone, save, progression, storyZone);
            CombatSetup setup = ZoneSetups.For(played, SessionKeysAt(save.Consumed, closed), StartPhase(played, save), StartWeather(played, save, storyZone), StartSeason(played, save));
            List<CombatantSetup> forms = played.Bosses.Select(b => (CombatantSetup)b.Forms[0]).ToList();
            GroundVector? Near(GroundVector at) => FreeArrival(setup, forms, at, CharacterRadius, rings) is GroundVector free && free != at ? free : (GroundVector?)null;
            if (FreeArrival(setup, forms, point.Position, CharacterRadius, rings) != null) return (safePoint, Near(point.Position));
            return (null, Near(zone.Entry.Position));
        }

        /// <summary>
        /// Place libre la plus proche de <paramref name="at"/> au premier tick de <paramref name="setup"/> pour une emprise de
        /// <paramref name="radius"/> : dans l'espace, hors du décor, sans chevaucher une emprise solide posée au début (créatures de départ,
        /// celles qui arrivent au premier tick : elles passent avant le personnage ; <paramref name="alsoArriving"/> : premières formes des
        /// chefs). Par excès : une créature dont l'arrivée serait elle-même refusée compte quand même. Null s'il n'y en a aucune.
        /// </summary>
        internal static GroundVector? FreeArrival(CombatSetup setup, IEnumerable<CombatantSetup> alsoArriving, GroundVector at, Fixed radius,
            int rings = SectorWorld.ArrivalRings)
        {
            if (setup is null) throw new ArgumentNullException(nameof(setup));
            if (!(setup.Space is CombatSpace space)) return at;
            var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
            List<CombatantPlacement> others = setup.Combatants.Where(c => c.ArrivalMs is null || c.ArrivalMs == 0).Concat(alsoArriving ?? Array.Empty<CombatantSetup>())
                .Where(c => c.Placement != null && setup.Combat.AreSolid(true, radius, c is CharacterSetup, c.Placement.Radius)).Select(c => c.Placement!).ToList();
            long r = radius.Raw;
            bool Free(long x, long z) =>
                x - r >= space.Min.X.Raw && x + r <= space.Max.X.Raw && z - r >= space.Min.Z.Raw && z + r <= space.Max.Z.Raw
                && !walls.AnyOverlapsCircle(x, z, r)
                && !others.Any(q => Planar.CirclesOverlap(x, z, r, q.Position.X.Raw, q.Position.Z.Raw, q.Radius.Raw));
            return SectorWorld.NearestFree(at, Free, rings);
        }

        public bool IsDiscovered(ZoneDefinition zone, string safePoint) =>
            Registered((zone ?? throw new ArgumentNullException(nameof(zone))).SafePointKey(safePoint ?? throw new ArgumentNullException(nameof(safePoint))));

        /// <summary>
        /// Inscrit la découverte d'un point sûr de la zone de la partie (une zone du dehors) ; faux s'il l'était déjà, si la zone est un
        /// intérieur, ou si le registre n'a plus la place des morts possibles d'un tick en plus de cette clé (la découverte attend).
        /// </summary>
        private bool Discover(string safePoint)
        {
            if (Definition is null || Definition.Indoor) return false;
            string key = Definition.SafePointKey(safePoint);
            if (Registered(key) || RegistryRoom <= DeathReserve) return false;
            return Zone.Consume(key);
        }

        /// <summary>Points sûrs approchés à ce tick (personnage présent et vivant), découverts pour de bon.</summary>
        private void DiscoverSafePoints(List<StoryEvent> events)
        {
            if (Definition is null || Definition.Indoor) return;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p)) return;
            foreach (SafePoint s in Definition.SafePoints)
            {
                if (AwaitsRebuildSafePoint(s.Id)) continue;   // V2.43.2b : point sûr d'un lieu pas encore reconstruit
                // Sous-lot V2.7 : un point sûr secret (le passage des bandits) ne se découvre qu'avec le fait qui le révèle, où que l'on soit.
                if (SecretFact(s.Id) is string fact)
                {
                    if (Narrative != null && Narrative.Knows(fact) && Discover(s.Id)) events.Add(new StoryEvent(StoryEventKind.SafePointDiscovered, s.Id));
                    continue;
                }
                if (!ZonePopulations.Beyond(p, Fixed.Zero, s.Position, Fixed.Zero, DiscoverRange) && Discover(s.Id))
                    events.Add(new StoryEvent(StoryEventKind.SafePointDiscovered, s.Id));
            }
        }

        /// <summary>
        /// Le personnage est en plein combat : absent ou tombé, un ennemi vivant et présent à moins de <see cref="CombatRange"/> (écart entre
        /// les centres), ou un ennemi engagé qui le vise, où qu'il soit (un archer qui tire de loin).
        /// <para>Revue Codex de la PR #104 (tour 3) : une bête paisible qui fuit (cerf, lièvre) ne compte jamais ; un ennemi engagé qui le vise
        /// ne compte qu'à sa laisse (écart entre les bords, comme la laisse du monde) : au-delà, il n'est plus en combat avec lui (un loup de la
        /// brume engagé qui part à la levée, une bête restée loin). Une créature sans population (une forme de chef) compte où qu'elle soit,
        /// comme avant.</para>
        /// </summary>
        public bool InCombat => Threatened(CombatRange, CombatRange);

        /// <summary>
        /// V3.11.1 (choix A2 de Damien, 9 décembre 2026) : en plein combat pour le voyage rapide. Seuls les ennemis engagés (comme
        /// <see cref="InCombat"/> : à moins de <see cref="CombatRange"/>, ou qui visent le personnage à leur laisse) et ceux à moins de
        /// <see cref="TravelCombatRange"/> l'empêchent ; un ennemi calme plus loin, non (moins stricte que la halte). La halte, les talents et le reste gardent
        /// <see cref="InCombat"/>.
        /// </summary>
        public bool InCombatForTravel => Threatened(TravelCombatRange, CombatRange);

        /// <summary>
        /// V3.14 (choix de Damien du 10 décembre 2026) : en plein combat pour changer d'équipement (sac, fiche) : même règle que le voyage
        /// rapide (<see cref="InCombatForTravel"/>) ; un ennemi calme ne compte qu'à moins de <see cref="TravelCombatRange"/>. La halte, les
        /// talents et le reste gardent <see cref="InCombat"/>.
        /// </summary>
        public bool InCombatForGear => InCombatForTravel;

        /// <summary>
        /// V3.14 (essai joué du 10 décembre 2026) : qui tient le personnage en plein combat pour l'équipement, pour le journal du jeu :
        /// « absent ou tombé », ou l'identifiant de l'ennemi, engagé ou calme, et l'écart entre les centres (m) ; null hors combat.
        /// </summary>
        public string? GearCombatHolder => Threat(TravelCombatRange, CombatRange);

        /// <summary>
        /// Règle commune de <see cref="InCombat"/> et <see cref="InCombatForTravel"/> : absent ou tombé ; un ennemi engagé qui vise le
        /// personnage, à sa laisse ; un ennemi vivant à moins de <paramref name="engagedRange"/> s'il est engagé, de
        /// <paramref name="calmRange"/> sinon (écart entre les centres). Une bête qui fuit ne compte jamais.
        /// </summary>
        private bool Threatened(Fixed calmRange, Fixed engagedRange) => FindThreat(calmRange, engagedRange, true, out _, out _, out _);

        /// <summary>
        /// V3.14 : règle de <see cref="Threatened"/>, avec ce qui tient le combat : « absent ou tombé », ou l'identifiant du premier ennemi
        /// qui compte (ordre stable du moteur), engagé ou calme, et l'écart entre les centres ; null hors combat.
        /// </summary>
        private string? Threat(Fixed calmRange, Fixed engagedRange, bool calmCounts = true) =>
            !FindThreat(calmRange, engagedRange, calmCounts, out string? id, out string state, out long d2) ? null : id is null ? state : Holder(id, state, d2);

        /// <summary>
        /// La règle elle-même, sans construire de texte (relecture indépendante de la PR #422 : elle est lue à chaque image) : vrai en plein
        /// combat ; <paramref name="id"/> : l'ennemi qui compte (null : le personnage est absent ou tombé), <paramref name="state"/> : ce
        /// qu'il fait, <paramref name="d2"/> : le carré de l'écart (-1 : sans place).
        /// </summary>
        private bool FindThreat(Fixed calmRange, Fixed engagedRange, bool calmCounts, out string? id, out string state, out long d2)
        {
            id = null;
            state = "absent ou tombé";
            d2 = -1;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p)) return true;
            long calm = checked(calmRange.Raw * calmRange.Raw), engaged = checked(engagedRange.Raw * engagedRange.Raw);
            foreach (string other in Zone.Engine.CombatantIds)
            {
                if (other == CombatantId) continue;
                CombatantView v = Zone.Engine.View(other);
                if (v.Team == me.Team || !v.IsPresent || v.IsDead) continue;
                if (v.Flees) continue;   // revue Codex de la PR #104 (tour 3) : un cerf ou un lièvre n'est pas un combat
                if (EdS.Data.Dungeons.DungeonValidator.IsTrapTeam(v.Team)) continue;   // V3.21 : un piège n'est pas un combat (on le désarme, on l'évite)
                d2 = v.Position is GroundVector q ? checked((q.X.Raw - p.X.Raw) * (q.X.Raw - p.X.Raw) + (q.Z.Raw - p.Z.Raw) * (q.Z.Raw - p.Z.Raw)) : -1;
                if (v.Engaged && v.CurrentTarget == CombatantId && WithinLeash(v, me)) { id = other; state = "engagé, le vise"; return true; }
                // V3.16 : pour le repos (calmCounts faux), un ennemi calme ne compte jamais, à toute distance.
                if (d2 >= 0 && (v.Engaged || calmCounts) && d2 <= (v.Engaged ? engaged : calm)) { id = other; state = v.Engaged ? "engagé" : "calme"; return true; }
            }
            return false;
        }

        /// <summary>V3.14 : « loup2 (engagé, le vise, à 14 m) » ; écart tronqué au mètre (journal du jeu seulement).</summary>
        private static string Holder(string id, string state, long squaredRaw) =>
            squaredRaw < 0 ? id + " (" + state + ")"
            : id + " (" + state + ", à " + (IntMath.Sqrt(squaredRaw) / Fixed.One.Raw).ToString(System.Globalization.CultureInfo.InvariantCulture) + " m)";

        /// <summary>
        /// Revue Codex de la PR #104 (tour 3) : <paramref name="creature"/> est à sa laisse du personnage (écart entre les bords) ; toujours
        /// vrai pour une créature sans population (forme de chef) ou sans place.
        /// </summary>
        private bool WithinLeash(CombatantView creature, CombatantView me)
        {
            if (!(PopulationOf(creature.Id) is Population population)) return true;
            if (!(creature.Position is GroundVector a && creature.Radius is Fixed ra && me.Position is GroundVector b && me.Radius is Fixed rb)) return true;
            return !ZonePopulations.Beyond(a, ra, b, rb, population.LeashRange);
        }

        /// <summary>
        /// Le personnage, présent et vivant, est au point sûr <paramref name="safePoint"/> de <paramref name="zone"/> : zone de la partie, à
        /// <see cref="DiscoverRange"/> du point (écart entre les centres). Faux pour un point inconnu ou une autre zone.
        /// </summary>
        public bool IsAt(ZoneDefinition zone, string safePoint)
        {
            if (zone is null || Definition is null || zone.Id != Definition.Id) return false;
            SafePoint? s = Definition.SafePoints.FirstOrDefault(x => x.Id == safePoint);
            if (s is null) return false;
            CombatantView me = Zone.Engine.View(CombatantId);
            return me.IsPresent && !me.IsDead && me.Position is GroundVector p && !ZonePopulations.Beyond(p, Fixed.Zero, s.Position, Fixed.Zero, DiscoverRange);
        }

        /// <summary>
        /// Le voyage rapide vers le point sûr <paramref name="safePoint"/> de <paramref name="zone"/> est possible maintenant : zone du dehors
        /// (ni intérieur, ni dessous : V2.45.2) et point sûr connus, découvert, personnage présent et vivant (sinon <see cref="TravelRefusal.Unavailable"/>), hors combat, pas déjà
        /// à ce point (<see cref="TravelRefusal.AlreadyHere"/>, relecture de la PR #72 : le voyage n'est pas une halte gratuite ; vient en
        /// dernier, car il ne concerne que cette destination).
        /// </summary>
        public TravelRefusal CanTravel(ZoneDefinition zone, string safePoint)
        {
            // V2.51 : le voyage rapide ne mène jamais dans l'Envers (on y entre par une faille), comme dans un dessous.
            if (zone is null || zone.Sheltered || zone.Envers || safePoint is null || zone.SafePoints.All(s => s.Id != safePoint)) return TravelRefusal.UnknownPlace;
            if (!IsDiscovered(zone, safePoint)) return TravelRefusal.NotDiscovered;
            if (_defeated || !Zone.Engine.View(CombatantId).IsPresent || Zone.Engine.View(CombatantId).IsDead) return TravelRefusal.Unavailable;
            if (InCombatForTravel) return TravelRefusal.InCombat;   // V3.11.1 (choix A2 de Damien)
            return IsAt(zone, safePoint) ? TravelRefusal.AlreadyHere : TravelRefusal.None;
        }
    }
}
