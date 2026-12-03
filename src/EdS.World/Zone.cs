using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>Genre d'événement consommable d'une zone (ARCHITECTURE_MONDE.md, section 6).</summary>
    public enum ZoneEventKind
    {
        /// <summary>Mort d'un combattant de la zone (une seule par vie ; la clé sert à n'attribuer une récompense qu'une fois).</summary>
        Death = 0,
    }

    /// <summary>
    /// Événement consommable : clé unique dans le monde (<c>zone.vallons/3/death/loup1</c> : zone, session, genre, combattant) ;
    /// <see cref="FirstTime"/> est faux si la clé figurait déjà au registre (sauvegarde rechargée, message en double).
    /// </summary>
    public sealed class ZoneEvent
    {
        public ZoneEventKind Kind { get; }
        public string Key { get; }
        public string Combatant { get; }
        public long Tick { get; }
        public bool FirstTime { get; }

        internal ZoneEvent(ZoneEventKind kind, string key, string combatant, long tick, bool firstTime)
        {
            Kind = kind;
            Key = key;
            Combatant = combatant;
            Tick = tick;
            FirstTime = firstTime;
        }
    }

    /// <summary>
    /// Rencontre en cours (ARCHITECTURE_MONDE.md, section 2) : des créatures engagées et les personnages qu'elles poursuivent, regroupés
    /// de proche en proche. Ce n'est pas un combat séparé : un regroupement que la zone suit pour ses règles (laisse, réinitialisation,
    /// crédit des actions : sous-lots suivants).
    /// </summary>
    public sealed class Encounter
    {
        /// <summary>Créatures engagées, vivantes et présentes, par identifiant.</summary>
        public IReadOnlyList<string> Creatures { get; }

        /// <summary>Personnages poursuivis, vivants et présents, par identifiant.</summary>
        public IReadOnlyList<string> Characters { get; }

        internal Encounter(IEnumerable<string> creatures, IEnumerable<string> characters)
        {
            Creatures = creatures.OrderBy(i => i, StringComparer.Ordinal).ToArray();
            Characters = characters.OrderBy(i => i, StringComparer.Ordinal).ToArray();
        }
    }

    /// <summary>
    /// Sous-lot 12.1 (ARCHITECTURE_MONDE.md, sections 4 à 6) : une session de zone, simulée par le moteur de combat en mode zone (pas de fin
    /// quand une équipe tombe). En solo, la zone tourne sur le poste. Elle tient le temps du monde (ticks de la zone ajoutés à ceux des
    /// sessions précédentes), fait entrer et sortir les personnages (arrivée pilotée et départ du moteur), relève les morts comme événements
    /// consommables à clé unique (registre gardé dans la sauvegarde) et regroupe les rencontres en cours. Déterministe : les mêmes entrées
    /// donnent la même zone, tick après tick.
    /// </summary>
    public sealed class Zone
    {
        private readonly CombatEngine _engine;
        private readonly HashSet<string> _consumed;
        private readonly HashSet<string> _dead = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Identifiant de la zone (« zone.vallons »).</summary>
        public string Id { get; }

        /// <summary>
        /// Sous-lot V2.26 : secteur de simulation de cette session (« s08_05 ») ; null pour la session d'une zone entière ou du secteur du cœur
        /// (clés d'avant : « zone.vallons/3/death/loup1 »). Un autre secteur ajoute son nom : « zone.vallons/s08_05/3/death/loup1 ».
        /// </summary>
        public string? Sector { get; }

        /// <summary>Numéro de cette session de zone (1 pour la première partie, puis à chaque reprise).</summary>
        public long Session { get; }

        /// <summary>Temps du monde au début de la session, en ticks.</summary>
        public long StartWorldTick { get; }

        public WorldClock Clock { get; }

        /// <summary>Moteur de la zone, pour l'affichage et le pilotage (pont temps réel) ; ne pas le faire avancer à côté de <see cref="Step"/>.</summary>
        public CombatEngine Engine => _engine;

        /// <summary>Simulation de départ de la session.</summary>
        /// <summary>
        /// Relecture indépendante de la PR #160 : décor de la session rangé une fois (espace immuable), pour la règle de place libre des
        /// arrivées (<see cref="SectorWorld.FreeSpotOf(Zone, EdS.Domain.Space.GroundVector, EdS.Domain.Numerics.Fixed, bool)"/>) : aucun
        /// index refait à chaque essai.
        /// </summary>
        internal EdS.Domain.Space.ObstacleIndex Walls => _walls ??= new EdS.Domain.Space.ObstacleIndex(
            Setup.Space!.Obstacles.Select(o => new EdS.Domain.Space.ConvexPolygon(o.Points)).ToArray());

        private EdS.Domain.Space.ObstacleIndex? _walls;

        public CombatSetup Setup { get; }

        /// <param name="setup">Simulation de la zone (<see cref="CombatSetup.Zone"/> vrai) ; validée par le moteur.</param>
        /// <param name="consumed">Événements déjà consommés (sauvegarde) : une mort de même clé n'est pas attribuée une seconde fois.</param>
        /// <param name="entering">Revue Codex de la PR #43 : personnages qui entrent avec la session (arrivée au tick 0, refusée si leur place est
        /// occupée) ; ils font partie de la simulation de départ, donc de l'en-tête du journal (identité de leur classe comprise).</param>
        /// <exception cref="ArgumentException">Identifiant de zone invalide, session ou temps hors bornes, ou combat fermé au lieu d'une zone.</exception>
        public Zone(string id, CombatSetup setup, long session, long startWorldTick, IEnumerable<string>? consumed = null, ICombatLog? log = null,
            WorldClock? clock = null, IEnumerable<CharacterSetup>? entering = null, string? sector = null)
        {
            // Sous-lot V2.26 : secteur de simulation (autre que celui du cœur, qui garde ses clés) : son nom entre dans les clés de mort.
            if (sector != null && !RegionCellNames.IsSectorName(sector)) throw new ArgumentException($"Nom de secteur « {sector} » invalide : « s<col>_<rang> » attendu.", nameof(sector));
            Sector = sector;
            if (!SaveValidator.IsZoneId(id)) throw new ArgumentException($"Identifiant de zone « {id} » invalide : « zone.<nom> » attendu.", nameof(id));
            if (setup is null) throw new ArgumentNullException(nameof(setup));
            if (entering != null) setup = setup.Completed(entering.Select(c => Arriving(c ?? throw new ArgumentNullException(nameof(entering)), 0)), Array.Empty<CombatCommand>());
            if (!setup.Zone) throw new ArgumentException("Une zone se simule en mode zone (scénario « zone »: true).", nameof(setup));
            if (session < 1 || session > SaveValidator.MaxWorldTick) throw new ArgumentOutOfRangeException(nameof(session));
            // Revue Codex de la PR #42 : la session entière doit tenir sous la borne des sauvegardes (sa durée réservée d'avance), sinon
            // sa sauvegarde finale serait refusée à la lecture.
            // Revue Codex de la PR #42 (4e tour) : une session de N ticks simule les ticks 0 à N-1 et avance le monde de N ticks exactement.
            long tickMs = setup.Combat.TickMilliseconds;
            long sessionTicks = checked((setup.DurationMs + tickMs - 1) / tickMs);
            if (startWorldTick < 0 || startWorldTick > SaveValidator.MaxWorldTick - sessionTicks)
                throw new ArgumentOutOfRangeException(nameof(startWorldTick), startWorldTick,
                    $"Temps du monde de départ hors de [0, {SaveValidator.MaxWorldTick - sessionTicks}] : la session ({sessionTicks} ticks au plus) doit tenir sous {SaveValidator.MaxWorldTick}.");
            Id = id;
            Setup = setup;
            Session = session;
            StartWorldTick = startWorldTick;
            _consumed = new HashSet<string>(consumed ?? Array.Empty<string>(), StringComparer.Ordinal);
            if (_consumed.Any(k => !SaveValidator.IsEventKey(k))) throw new ArgumentException("Clé d'événement consommé invalide.", nameof(consumed));
            // Revue Codex de la PR #42 (3e tour) : un registre au-delà de sa borne ne pourrait ni avancer ni être sauvegardé.
            if (_consumed.Count > SaveValidator.MaxConsumed)
                throw new ArgumentException($"{_consumed.Count} événements consommés, au plus {SaveValidator.MaxConsumed}.", nameof(consumed));
            // Revue Codex de la PR #42 (5e tour) : horloge et clés de mort vérifiées avant de créer le moteur, qui écrit déjà l'en-tête dans
            // le journal : une zone refusée n'y laisse rien.
            Clock = clock ?? new WorldClock(tickMs);
            if (Clock.TickMilliseconds != tickMs) throw new ArgumentException("Horloge du monde d'un autre tick que la zone.", nameof(clock));
            foreach (CombatantSetup combatant in setup.Combatants)
            {
                // Revue Codex de la PR #42 : la clé de mort de chaque combattant doit tenir dans le format des sauvegardes.
                if (!DeathKeyFits(combatant.Id))
                    throw new ArgumentException($"Clé de mort de « {combatant.Id} » trop longue ou hors du format des sauvegardes.", nameof(setup));
                _keyed.Add(combatant.Id);
            }
            _engine = new CombatEngine(setup, log ?? NullCombatLog.Instance);
            foreach (string combatant in _engine.CombatantIds)
                if (_engine.View(combatant).IsDead) _dead.Add(combatant);
        }

        private readonly HashSet<string> _keyed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Relecture de la PR #110 : combattants de passage (échos rôdeurs d'une cicatrice, qui reviennent sans fin sous une identité
        /// nouvelle) : leur mort est rendue comme une première fois, sans être inscrite au registre (qui resterait borné).
        /// </summary>
        private readonly HashSet<string> _transient = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Relecture de la PR #110 : la mort du combattant <paramref name="combatant"/> ne sera pas inscrite au registre.</summary>
        internal void Transient(string combatant) => _transient.Add(combatant ?? throw new ArgumentNullException(nameof(combatant)));

        internal bool IsTransient(string combatant) => _transient.Contains(combatant);

        /// <summary>
        /// Revue Codex de la PR #160 (2e tour) : <b>la</b> règle d'une mort qui inscrit une clé au registre : un combattant mortel (des PV) et
        /// pas transitoire (écho rôdeur). Le moteur de la session (<see cref="NewDeathPossible"/>, inscription des morts) et toutes les bornes du
        /// registre (sessions qui naissent, créatures emportées) passent par elle.
        /// </summary>
        internal static bool KeyedDeath(bool mortal, bool transient) => mortal && !transient;

        /// <summary>Revue Codex de la PR #160 (2e tour) : combattant de départ mortel (un personnage l'est toujours ; un assaillant, s'il a des PV).</summary>
        internal static bool Mortal(CombatantSetup combatant) => !(combatant is AssailantSetup a) || a.Health != null;

        /// <summary>La mort de ce combattant à ce tick ajouterait-elle une clé au registre ? (mortel, présent ou arrivant à ce tick, ni mort ni
        /// parti, clé pas encore inscrite)</summary>
        private bool NewDeathPossible(string combatant)
        {
            if (_dead.Contains(combatant)) return false;
            // V2.97 (village à 15 images/s) : la présence seule (PresenceOf), plus la vue entière de chaque combattant à chaque question.
            CombatantPresence view = _engine.PresenceOf(combatant);
            // Revue Codex de la PR #42 (5e tour) : présent, ou dont l'arrivée est due à ce tick ; une arrivée future ou refusée ne meurt pas ce tick.
            bool here = view.IsPresent || (!view.HasLeft && view.ArrivalTick == _engine.CurrentTick);
            return here && !view.HasLeft && KeyedDeath(view.Mortal, _transient.Contains(combatant)) && !_consumed.Contains(DeathKey(combatant));
        }

        /// <summary>Morts possibles parmi <paramref name="ids"/> (V2.97 : sans délégué fabriqué à chaque appel).</summary>
        private int NewDeathsAmong(IReadOnlyList<string> ids)
        {
            int n = 0;
            foreach (string combatant in ids)
                if (NewDeathPossible(combatant)) n++;
            return n;
        }

        /// <summary>Revue Codex de la PR #150 (9e tour) : morts qui ajouteraient une clé au prochain tick (0 si la session est terminée).</summary>
        public int NewDeathsPossible => _engine.IsFinished ? 0 : NewDeathsAmong(_engine.CombatantIds);

        /// <summary>V2.97 : clé de mort de chaque combattant (<see cref="EventKey"/>), fabriquée une fois par session.</summary>
        private string DeathKey(string combatant)
        {
            if (!_deathKeys.TryGetValue(combatant, out string? key))
            {
                key = EventKey(ZoneEventKind.Death, combatant);
                _deathKeys[combatant] = key;
            }
            return key;
        }

        private readonly Dictionary<string, string> _deathKeys = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Revue Codex de la PR #150 (9e tour) : clés au registre de la session (le sien, recopié à l'ouverture, plus les nouvelles).</summary>
        public int ConsumedCount => _consumed.Count;

        /// <summary>
        /// Revue Codex de la PR #150 (9e tour) : motif pour lequel <see cref="Step"/> refuserait le prochain tick à cause d'une clé de mort hors
        /// du format, ou null. Ne change rien.
        /// </summary>
        public string? KeyRefusal()
        {
            foreach (string combatant in _engine.CombatantIds)
                if (!_keyed.Contains(combatant) && !DeathKeyFits(combatant))
                    return $"Clé de mort de « {combatant} » trop longue ou hors du format des sauvegardes.";
            return null;
        }

        private bool DeathKeyFits(string combatant) => SaveValidator.IsEventKey(EventKey(ZoneEventKind.Death, combatant));

        /// <summary>Ticks déjà simulés dans cette session (le moteur ne compte plus après son dernier tick : il est compris ici).</summary>
        public long ElapsedTicks => _engine.IsFinished ? checked(_engine.CurrentTick + 1) : _engine.CurrentTick;

        /// <summary>Temps du monde courant, en ticks (début de session plus ticks déjà simulés).</summary>
        public long WorldTick => checked(StartWorldTick + ElapsedTicks);

        public WorldTime Time => Clock.At(WorldTick);

        /// <summary>La session est terminée (au bout de sa durée, ou arrêt de sécurité du moteur).</summary>
        public bool IsOver => _engine.IsFinished;

        /// <summary>Clés des événements consommés, dans l'ordre ordinal.</summary>
        /// <summary>Places encore libres au registre des événements (<see cref="SaveValidator.MaxConsumed"/>).</summary>
        public int RegistryRoom => SaveValidator.MaxConsumed - _consumed.Count;

        public IReadOnlyList<string> Consumed => _consumed.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        /// <summary>Clé d'un événement de cette session (« zone.vallons/3/death/loup1 »).</summary>
        public string EventKey(ZoneEventKind kind, string combatant) =>
            $"{Id}/{(Sector is null ? "" : Sector + "/")}{Session}/{(kind == ZoneEventKind.Death ? "death" : throw new ArgumentOutOfRangeException(nameof(kind)))}/{combatant}";

        /// <summary>
        /// Simule un tick de la zone et rend ses événements consommables, dans l'ordre des identifiants ; aucun si la session est terminée.
        /// Chaque mort est inscrite au registre : <see cref="ZoneEvent.FirstTime"/> dit si elle l'est pour la première fois.
        /// </summary>
        /// <exception cref="InvalidOperationException">Registre trop plein pour les morts possibles du tick, ou clé de mort d'un combattant arrivé
        /// hors du format ; rien n'a bougé.</exception>
        public IReadOnlyList<ZoneEvent> Step()
        {
            if (_engine.IsFinished) return Array.Empty<ZoneEvent>();
            // Revue Codex de la PR #42 : place réservée au registre avant le tick (chaque mort possible), et clé de mort
            // vérifiée pour un combattant arrivé par le moteur ; sinon rien ne bouge, et la sauvegarde reste possible.
            IReadOnlyList<string> ids = _engine.CombatantIds;
            foreach (string combatant in ids)
                if (!_keyed.Contains(combatant))
                {
                    if (!DeathKeyFits(combatant))
                        throw new InvalidOperationException($"Clé de mort de « {combatant} » trop longue ou hors du format des sauvegardes.");
                    _keyed.Add(combatant);
                }
            // Revue Codex de la PR #42 (3e tour) : seules les morts qui ajouteraient une clé comptent (combattant mortel, ni mort ni parti, clé
            // pas encore au registre : une session rechargée garde les clés de ses morts).
            if (checked(_consumed.Count + NewDeathsAmong(ids)) > SaveValidator.MaxConsumed)
                throw new InvalidOperationException($"Registre des événements presque plein ({_consumed.Count} sur {SaveValidator.MaxConsumed}) : plus de place pour les morts possibles de ce tick.");
            long tick = _engine.CurrentTick;
            _engine.Step();
            var events = new List<ZoneEvent>();
            foreach (string combatant in _engine.CombatantIds.OrderBy(i => i, StringComparer.Ordinal))
            {
                if (_dead.Contains(combatant) || !_engine.PresenceOf(combatant).IsDead) continue;
                _dead.Add(combatant);
                string key = DeathKey(combatant);
                events.Add(new ZoneEvent(ZoneEventKind.Death, key, combatant, tick, !KeyedDeath(true, _transient.Contains(combatant)) || _consumed.Add(key)));   // un combattant qui meurt est mortel
            }
            return events;
        }

        /// <summary>
        /// Fait entrer un personnage dans la zone au tick courant, à sa place (arrivée pilotée du moteur : refusée au début du tick si une
        /// emprise solide occupe la place, comme une arrivée du scénario).
        /// </summary>
        /// <exception cref="ArgumentException">Identifiant déjà pris, ou arrivée refusée par la validation (motif dans le message).</exception>
        /// <exception cref="InvalidOperationException">Session terminée.</exception>
        public void Enter(CharacterSetup character)
        {
            if (character is null) throw new ArgumentNullException(nameof(character));
            if (!DeathKeyFits(character.Id))
                throw new ArgumentException($"Clé de mort de « {character.Id} » trop longue ou hors du format des sauvegardes.", nameof(character));
            long now = checked(_engine.CurrentTick * _engine.TickMilliseconds);
            _engine.Join(Arriving(character, now));
        }

        /// <summary>Le personnage, arrivant à l'instant <paramref name="atMs"/>.</summary>
        /// <remarks>Relecture indépendante de la PR #150 : l'état emporté (<see cref="CombatantSetup.Carried"/>, passage d'un secteur) est gardé.</remarks>
        private static CharacterSetup Arriving(CharacterSetup c, long atMs) =>
            new CharacterSetup(c.Id, c.Team, c.Class, c.Build, c.Initiative, c.Placement, atMs, c.Gear, c.Consumables, c.Shield, c.Equipment, c.Carried, c.Mount);

        /// <summary>Fait sortir un combattant (commande <c>leave</c> au tick courant, effective en fin de tick).</summary>
        /// <exception cref="ArgumentException">Commande refusée par le pilote (combattant inconnu, plafond de commandes).</exception>
        public void Leave(string combatant) =>
            _engine.Submit(new CombatCommand(checked(_engine.CurrentTick * _engine.TickMilliseconds), combatant ?? throw new ArgumentNullException(nameof(combatant)),
                CombatAction.Leave));

        /// <summary>Inscrit un événement au registre ; faux s'il y figurait déjà (une seule attribution).</summary>
        /// <exception cref="InvalidOperationException">Registre plein (<see cref="SaveValidator.MaxConsumed"/>).</exception>
        public bool Consume(string key)
        {
            if (!SaveValidator.IsEventKey(key)) throw new ArgumentException($"Clé d'événement « {key} » invalide.", nameof(key));
            if (_consumed.Contains(key)) return false;
            if (_consumed.Count >= SaveValidator.MaxConsumed)
                throw new InvalidOperationException($"Registre des événements plein ({SaveValidator.MaxConsumed}).");
            return _consumed.Add(key);
        }

        public bool IsConsumed(string key) => _consumed.Contains(key);

        /// <summary>
        /// Rencontres en cours : chaque créature engagée, vivante et présente, est reliée à la cible qu'elle poursuit (vivante et présente) ;
        /// les rencontres sont les groupes ainsi reliés de proche en proche (deux créatures sur le même personnage sont dans la même).
        /// Ordre : par plus petit identifiant de créature.
        /// </summary>
        public IReadOnlyList<Encounter> Encounters()
        {
            var parent = new Dictionary<string, string>(StringComparer.Ordinal);
            string Find(string x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            void Union(string a, string b)
            {
                if (!parent.ContainsKey(a)) parent[a] = a;
                if (!parent.ContainsKey(b)) parent[b] = b;
                string ra = Find(a), rb = Find(b);
                if (ra != rb) parent[string.CompareOrdinal(ra, rb) < 0 ? rb : ra] = string.CompareOrdinal(ra, rb) < 0 ? ra : rb;
            }
            var views = _engine.CombatantIds.ToDictionary(i => i, i => _engine.View(i), StringComparer.Ordinal);
            bool Alive(CombatantView v) => v.IsPresent && !v.IsDead;
            foreach (CombatantView v in views.Values.OrderBy(v => v.Id, StringComparer.Ordinal))
            {
                if (v.Kind != CombatantKind.Assailant || !Alive(v) || !v.Engaged || v.CurrentTarget is not string target) continue;
                if (!views.TryGetValue(target, out CombatantView? t) || !Alive(t)) continue;
                Union(v.Id, target);
            }
            // V3.00 (essai sur le PC du 3 décembre 2026 : « Collection was modified » à chaque image dans Unity, un sanglier et le héros) :
            // Find raccourcit les chemins (il écrit dans parent) ; le runtime de Unity (Mono) refuse toute écriture dans un dictionnaire
            // pendant qu'on parcourt ses clés (.NET récent l'accepte quand la clé existe déjà) : les clés sont copiées avant le regroupement.
            return parent.Keys.ToList().GroupBy(Find, StringComparer.Ordinal)
                .Select(g => new Encounter(g.Where(i => views[i].Kind == CombatantKind.Assailant), g.Where(i => views[i].Kind == CombatantKind.Character)))
                .Where(e => e.Creatures.Count > 0)
                .OrderBy(e => e.Creatures[0], StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>Sauvegarde du monde à ce tick : zone, temps du monde, sessions jouées (celle-ci comprise), registre des événements.</summary>
        public WorldSave Save() => new WorldSave(Id, WorldTick, Session, _consumed);
    }
}
