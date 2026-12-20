using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>Grand Solitaire : étape de l'événement.</summary>
    public enum WorldBossStage
    {
        /// <summary>Signes avant l'apparition (sol, ciel, animaux) ; le boss n'est pas encore là.</summary>
        Signs = 0,

        /// <summary>Il erre d'un emplacement à l'autre ; le compte à rebours court depuis l'apparition.</summary>
        Roaming = 1,

        /// <summary>La cible villageoise est annoncée (à 50 minutes) ; il erre encore.</summary>
        Announced = 2,

        /// <summary>Assaut (à 60 minutes) : il rejoint sa cible à pied, puis charge ses objectifs l'un après l'autre.</summary>
        Assault = 3,

        /// <summary>Les joueurs l'ont vaincu.</summary>
        Defeated = 4,

        /// <summary>Il a réussi son assaut ; il quitte le lieu par sa route.</summary>
        Victorious = 5,

        /// <summary>Parti (après sa victoire) : l'événement est clos.</summary>
        Gone = 6,
    }

    /// <summary>Grand Solitaire : signe d'arrivée du moment (dossier, p. 16).</summary>
    public enum WorldBossSign
    {
        None = 0,

        /// <summary>De T−180 à T−120 s : la terre réagit.</summary>
        Ground = 1,

        /// <summary>De T−120 à T−45 s : le ciel se refroidit.</summary>
        Sky = 2,

        /// <summary>De T−45 à 0 s : les animaux quittent la route.</summary>
        Animals = 3,
    }

    public enum WorldBossOutcome
    {
        None = 0,
        PlayersWon = 1,
        BossWon = 2,
    }

    /// <summary>Grand Solitaire : ce qui compte dans la participation (dégâts, soin, protection, objectifs ; pas le dernier coup seul).</summary>
    public enum WorldBossContribution
    {
        Damage = 0,
        Healing = 1,
        Protection = 2,
        Objective = 3,
    }

    /// <summary>
    /// Grand Solitaire : mémoire du vainqueur, gardée d'une apparition à l'autre. <see cref="Raged"/> : il a réussi son dernier assaut ; à la
    /// prochaine apparition, il commence enragé à 100 % de vie, sans bonus de dégâts permanent. Une victoire des joueurs clôt ce cycle.
    /// En solo, elle tient dans une ligne du registre des événements (<see cref="ToEvent"/>, <see cref="FromEvent"/>) : réussites des
    /// joueurs, victoires du boss, dernière occurrence (numéro de fenêtre) et son issue ; aucun format ne change.
    /// </summary>
    public readonly struct WorldBossMemory : IEquatable<WorldBossMemory>
    {
        public long PlayerWins { get; }
        public long BossWins { get; }

        /// <summary>Fenêtre de la dernière occurrence réglée, -1 si aucune.</summary>
        public long LastWindow { get; }

        public WorldBossOutcome LastOutcome { get; }

        public bool Raged => LastOutcome == WorldBossOutcome.BossWon;

        public WorldBossMemory(long playerWins, long bossWins, long lastWindow, WorldBossOutcome lastOutcome)
        {
            if (playerWins < 0 || playerWins > SavedEvent.MaxCount) throw new ArgumentOutOfRangeException(nameof(playerWins));
            if (bossWins < 0 || bossWins > SavedEvent.MaxCount) throw new ArgumentOutOfRangeException(nameof(bossWins));
            if (lastWindow < -1 || lastWindow > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(lastWindow));
            if (lastOutcome != WorldBossOutcome.None && lastWindow < 0) throw new ArgumentException("Une issue sans occurrence.", nameof(lastOutcome));
            PlayerWins = playerWins;
            BossWins = bossWins;
            LastWindow = lastWindow;
            LastOutcome = lastOutcome;
        }

        public static WorldBossMemory None => new WorldBossMemory(0, 0, -1, WorldBossOutcome.None);

        /// <summary>Mémoire après l'issue <paramref name="outcome"/> de l'occurrence de la fenêtre <paramref name="window"/> (réglée une seule fois).</summary>
        public WorldBossMemory After(long window, WorldBossOutcome outcome)
        {
            if (outcome == WorldBossOutcome.None) throw new ArgumentException("Aucune issue.", nameof(outcome));
            if (window <= LastWindow) return this;   // déjà réglée (ou plus ancienne) : rien ne change
            return new WorldBossMemory(outcome == WorldBossOutcome.PlayersWon ? checked(PlayerWins + 1) : PlayerWins,
                outcome == WorldBossOutcome.BossWon ? checked(BossWins + 1) : BossWins, window, outcome);
        }

        public SavedEvent ToEvent(string key) => new SavedEvent(key, PlayerWins, BossWins, LastWindow,
            LastOutcome == WorldBossOutcome.PlayersWon ? EventOutcome.Won : LastOutcome == WorldBossOutcome.BossWon ? EventOutcome.Lost : EventOutcome.None);

        public static WorldBossMemory FromEvent(SavedEvent? e) => e is null ? None : new WorldBossMemory(e.Won, e.Lost, e.Last,
            e.Outcome == EventOutcome.Won ? WorldBossOutcome.PlayersWon : e.Outcome == EventOutcome.Lost ? WorldBossOutcome.BossWon : WorldBossOutcome.None);

        public bool Equals(WorldBossMemory o) => PlayerWins == o.PlayerWins && BossWins == o.BossWins && LastWindow == o.LastWindow && LastOutcome == o.LastOutcome;
        public override bool Equals(object? obj) => obj is WorldBossMemory m && Equals(m);
        public override int GetHashCode() => unchecked((int)(PlayerWins * 31 + BossWins * 7 + LastWindow) ^ (int)LastOutcome);
    }

    /// <summary>Grand Solitaire : une occurrence planifiée : sa fenêtre et le début de ses signes (temps serveur, ms).</summary>
    public readonly struct WorldBossOccurrence
    {
        public long Window { get; }
        public long SignsStartMs { get; }

        internal WorldBossOccurrence(long window, long signsStartMs)
        {
            Window = window;
            SignsStartMs = signsStartMs;
        }
    }

    /// <summary>
    /// Grand Solitaire : planification déterministe en <b>temps serveur</b> (ms fournies par le serveur, jamais lues d'une horloge) : le
    /// temps est pris par fenêtres de <see cref="WorldBossDefinition.WindowMinutes"/> ; dans chaque fenêtre, une chance
    /// (<see cref="WorldBossDefinition.ChancePercent"/>) et un début tiré pour que signes, limite et assaut tiennent dans la fenêtre, par un
    /// <c>Pcg32</c> initialisé par la clé de la fenêtre.
    /// </summary>
    public static class WorldBossSchedule
    {
        public static long WindowMs(WorldBossDefinition boss) => checked(boss.WindowMinutes * 60_000L);

        public static long WindowOf(WorldBossDefinition boss, long serverMs)
        {
            if (serverMs < 0) throw new ArgumentOutOfRangeException(nameof(serverMs));
            return serverMs / WindowMs(boss);
        }

        /// <summary>
        /// Durée la plus longue d'une occurrence : signes, limite, puis l'assaut entier, marche comprise (<see cref="WorldBossDefinition.AssaultMs"/>,
        /// relecture indépendante de la PR #171).
        /// </summary>
        public static long LongestMs(WorldBossDefinition boss) => checked(boss.SignsMs + boss.LimitMs + boss.AssaultMs);

        public static WorldBossOccurrence? InWindow(WorldBossDefinition boss, long window)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (window < 0) throw new ArgumentOutOfRangeException(nameof(window));
            var random = new Pcg32(Loot.Fnv1a($"worldboss:{boss.Id}:{window}"), Loot.Fnv1a("worldboss:" + boss.Id));
            if (!random.RollBasisPoints(boss.ChancePercent * 100)) return null;
            long room = WindowMs(boss) - LongestMs(boss);   // positif : vérifié par le validateur
            // Début sur la seconde entière (grille du temps serveur de l'événement).
            long offset = (long)(((ulong)random.NextUInt() << 32 | random.NextUInt()) % (ulong)(room / WorldBossEvent.StepMs + 1)) * WorldBossEvent.StepMs;
            return new WorldBossOccurrence(window, checked(window * WindowMs(boss) + offset));
        }
    }

    /// <summary>
    /// Grand Solitaire (relecture indépendante de la PR #171) : état complet d'un événement, pour le reprendre tel quel (serveur relancé,
    /// session renouvelée) : temps, étape, issue, place, emplacement et cible, chemin, objectifs, vie, phase, joueurs, participation et les
    /// trois flux <c>Pcg32</c> (emplacement, errance, cible). Valeur immuable, en mémoire : son format de fichier viendra avec le serveur du monde.
    /// </summary>
    public sealed class WorldBossSnapshot
    {
        public long Window { get; }
        public long SignsStartMs { get; }
        public WorldBossMemory Memory { get; }
        public long NowMs { get; }
        public long GridMs { get; }
        public WorldBossStage Stage { get; }
        public WorldBossOutcome Outcome { get; }
        public string Site { get; }
        public GroundVector Position { get; }
        public string? Target { get; }
        public IReadOnlyList<GroundVector> Path { get; }
        public int ObjectivesDestroyed { get; }
        public long ObjectiveSince { get; }
        public long Health { get; }
        public long MaxHealth { get; }
        public int Plate { get; }
        public int Players { get; }

        /// <summary>Monde partagé (faux : mode solo).</summary>
        public bool Shared { get; }

        /// <summary>Engagé dans le moteur (sa forme y combat).</summary>
        public bool Engaged { get; }
        public IReadOnlyList<KeyValuePair<string, long>> Contributions { get; }

        /// <summary>V3.23.12 : dégâts portés par chaque joueur lui-même (sans ses compagnons).</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Own { get; }
        public Pcg32State SiteStream { get; }
        public Pcg32State RoamStream { get; }
        public Pcg32State TargetStream { get; }

        /// <summary>V3.23 (sauvegarde v39) : état relu d'une sauvegarde (<see cref="WorldBossSaves.FromSaved"/>).</summary>
        internal WorldBossSnapshot(SavedWorldBossOccurrence o)
        {
            Window = o.Window;
            SignsStartMs = o.SignsStartMs;
            Memory = new WorldBossMemory(o.MemoryWins, o.MemoryLosses, o.MemoryLastWindow, (WorldBossOutcome)o.MemoryOutcome);
            NowMs = o.NowMs;
            GridMs = o.GridMs;
            Stage = (WorldBossStage)o.Stage;
            Outcome = (WorldBossOutcome)o.Outcome;
            Site = o.Site;
            Position = GroundVector.FromRaw(o.X, o.Z);
            Target = o.Target;
            Path = o.Path.Select(p => GroundVector.FromRaw(p.Key, p.Value)).ToList().AsReadOnly();
            ObjectivesDestroyed = o.Destroyed;
            ObjectiveSince = o.ObjectiveSince;
            Health = o.Health;
            MaxHealth = o.MaxHealth;
            Plate = o.Plate;
            Players = o.Players;
            Shared = o.Shared;
            Engaged = false;   // la forme est restée dans la session d'avant : il reprend sa marche
            Contributions = o.Contributions;
            Own = o.Own;   // V3.23.12 : vide pour une ligne de version 40 ou antérieure (dégâts du héros inconnus : comptés nuls)
            SiteStream = new Pcg32State(o.Streams[0].Key, o.Streams[0].Value);
            RoamStream = new Pcg32State(o.Streams[1].Key, o.Streams[1].Value);
            TargetStream = new Pcg32State(o.Streams[2].Key, o.Streams[2].Value);
        }

        internal WorldBossSnapshot(WorldBossEvent e, long gridMs, IReadOnlyList<GroundVector> path, long objectiveSince, int plate, Pcg32State site,
            Pcg32State roam, Pcg32State target)
        {
            Window = e.Window;
            SignsStartMs = e.SignsStartMs;
            Memory = e.Memory;
            NowMs = e.NowMs;
            GridMs = gridMs;
            Stage = e.Stage;
            Outcome = e.Outcome;
            Site = e.Site.Id;
            Position = e.Position;
            Target = e.Target?.Id;
            Path = path.ToList().AsReadOnly();
            ObjectivesDestroyed = e.ObjectivesDestroyed;
            ObjectiveSince = objectiveSince;
            Health = e.Health;
            MaxHealth = e.MaxHealth;
            Plate = plate;
            Players = e.Players;
            Shared = e.Shared;
            Engaged = e.Engaged;
            Contributions = e.Contributions;
            Own = e.Own;
            SiteStream = site;
            RoamStream = roam;
            TargetStream = target;
        }
    }

    /// <summary>
    /// Grand Solitaire : l'événement d'une occurrence, en temps serveur (ms fournies de l'extérieur). Règles retenues : apparition à un
    /// emplacement admissible tiré au sort, loin des joueurs, après <see cref="WorldBossDefinition.SignsMs"/> de signes ; compte à rebours de
    /// <see cref="WorldBossDefinition.LimitMs"/> depuis l'apparition physique, que rien ne remet à zéro (pas même le combat) ; cible
    /// villageoise annoncée à <see cref="WorldBossDefinition.AnnounceMs"/> ; à la limite, assaut : il rejoint sa cible à pied (jamais de
    /// téléportation : chaque pas reste dans sa vitesse), puis charge ses objectifs l'un après l'autre ; trois phases selon sa vie (sauf
    /// mémoire du vainqueur : enragé d'emblée, à 100 % de vie, sans bonus de dégâts) ; vie selon les joueurs (jamais les compagnons), figée
    /// au début de chaque phase. Tout est entier et déterministe. Relecture indépendante de la PR #171 : le monde avance sur une grille
    /// absolue d'une seconde de temps serveur (<see cref="StepMs"/>), quelle que soit la cadence des appels ; trois flux <c>Pcg32</c> séparés
    /// (emplacement, errance, cible) ; état restaurable (<see cref="Capture"/>, <see cref="Restore"/>).
    /// </summary>
    public sealed class WorldBossEvent
    {
        /// <summary>Pas de la grille du temps serveur de l'événement (ms).</summary>
        public const long StepMs = 1000;

        private readonly WorldBossDefinition _boss;
        private readonly Pcg32 _siteRandom, _roamRandom, _targetRandom;
        private readonly Dictionary<string, long> _contributions = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _own = new Dictionary<string, long>(StringComparer.Ordinal);   // V3.23.12
        private readonly List<GroundVector> _path = new List<GroundVector>();
        private int _players;
        private int _plate;

        /// <summary>
        /// Décision de Damien du 15 novembre 2026 : monde partagé (vrai) ou mode solo (faux : la vie compte pour un seul joueur,
        /// <see cref="WorldBossDefinition.SoloHealth"/>, tant que le monde n'est pas partagé).
        /// </summary>
        public bool Shared { get; }
        private long _objectiveSince = -1;
        private long _gridMs;

        public WorldBossDefinition Boss => _boss;
        public long Window { get; }
        public WorldBossMemory Memory { get; }

        /// <summary>Temps serveur du début des signes, de l'apparition physique (T0), de l'annonce et de la limite (ms).</summary>
        public long SignsStartMs { get; }
        public long AppearMs => checked(SignsStartMs + _boss.SignsMs);
        public long AnnounceAtMs => checked(AppearMs + _boss.AnnounceMs);
        public long LimitAtMs => checked(AppearMs + _boss.LimitMs);

        public long NowMs { get; private set; }
        public WorldBossStage Stage { get; private set; }
        public WorldBossOutcome Outcome { get; private set; }

        /// <summary>Emplacement d'apparition : provisoire pendant les signes (direction), revérifié à l'apparition.</summary>
        public WorldBossSite Site { get; private set; }

        public GroundVector Position { get; private set; }

        /// <summary>Cible villageoise, choisie avant le terme et annoncée à 50 minutes ; null avant.</summary>
        public WorldBossTarget? Target { get; private set; }

        public int ObjectivesDestroyed { get; private set; }
        public long Health { get; private set; }
        public long MaxHealth { get; private set; }

        /// <summary>Aucun bonus de dégâts permanent, même après des victoires du boss (mémoire du vainqueur) : toujours 100 %.</summary>
        public int DamagePercent => 100;

        private static Pcg32 Stream(WorldBossDefinition boss, long window, string name) =>
            new Pcg32(Loot.Fnv1a($"worldboss:{boss.Id}:{window}:{name}"), Loot.Fnv1a($"worldboss-{name}:{boss.Id}"));

        /// <exception cref="ArgumentException">Mémoire d'une occurrence égale ou postérieure à celle-ci (relecture de la PR #171).</exception>
        public WorldBossEvent(WorldBossDefinition boss, WorldBossMemory memory, WorldBossOccurrence occurrence, IReadOnlyList<GroundVector> playersAtSigns)
            : this(boss, memory, occurrence, playersAtSigns, shared: true)
        {
        }

        /// <param name="shared">Monde partagé ; faux en mode solo (la vie compte pour un seul joueur, décision de Damien du 15 novembre 2026).</param>
        public WorldBossEvent(WorldBossDefinition boss, WorldBossMemory memory, WorldBossOccurrence occurrence, IReadOnlyList<GroundVector> playersAtSigns,
            bool shared)
        {
            Shared = shared;
            _boss = boss ?? throw new ArgumentNullException(nameof(boss));
            if (playersAtSigns is null) throw new ArgumentNullException(nameof(playersAtSigns));
            if (memory.LastWindow >= occurrence.Window)
                throw new ArgumentException($"Mémoire de la fenêtre {memory.LastWindow}, pas antérieure à cette occurrence ({occurrence.Window}).", nameof(memory));
            Memory = memory;
            Window = occurrence.Window;
            SignsStartMs = occurrence.SignsStartMs;
            NowMs = SignsStartMs;
            _gridMs = SignsStartMs - SignsStartMs % StepMs;
            _siteRandom = Stream(boss, Window, "site");
            _roamRandom = Stream(boss, Window, "roam");
            _targetRandom = Stream(boss, Window, "target");
            Site = ChooseSite(boss, playersAtSigns, _siteRandom);
            Position = Site.Position;
            Stage = WorldBossStage.Signs;
        }

        private WorldBossEvent(WorldBossDefinition boss, WorldBossSnapshot s)
        {
            _boss = boss;
            Shared = s.Shared;
            Engaged = s.Engaged;
            Memory = s.Memory;
            Window = s.Window;
            SignsStartMs = s.SignsStartMs;
            NowMs = s.NowMs;
            _gridMs = s.GridMs;
            Stage = s.Stage;
            Outcome = s.Outcome;
            Site = boss.Sites.FirstOrDefault(x => x.Id == s.Site) ?? throw new ArgumentException($"Emplacement « {s.Site} » inconnu.", nameof(s));
            Position = s.Position;
            Target = s.Target is null ? null : boss.Target(s.Target);
            _path.AddRange(s.Path);
            ObjectivesDestroyed = s.ObjectivesDestroyed;
            _objectiveSince = s.ObjectiveSince;
            Health = s.Health;
            MaxHealth = s.MaxHealth;
            _plate = s.Plate;
            _players = s.Players;
            foreach (KeyValuePair<string, long> c in s.Contributions) _contributions[c.Key] = c.Value;
            foreach (KeyValuePair<string, long> c in s.Own) _own[c.Key] = c.Value;
            _siteRandom = Pcg32.Restore(s.SiteStream);
            _roamRandom = Pcg32.Restore(s.RoamStream);
            _targetRandom = Pcg32.Restore(s.TargetStream);
        }

        /// <summary>État complet, pour reprendre l'événement tel quel (<see cref="Restore"/>).</summary>
        public WorldBossSnapshot Capture() => new WorldBossSnapshot(this, _gridMs, _path, _objectiveSince, _plate, _siteRandom.Capture(),
            _roamRandom.Capture(), _targetRandom.Capture());

        /// <summary>Reprend un événement capturé (même définition) : il continue exactement comme l'original.</summary>
        public static WorldBossEvent Restore(WorldBossDefinition boss, WorldBossSnapshot snapshot)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            return new WorldBossEvent(boss, snapshot);
        }

        private static long Nearest(WorldBossSite s, IReadOnlyList<GroundVector> players) => players.Count == 0 ? long.MaxValue
            : players.Min(p => Planar.LengthSquared(checked(p.X.Raw - s.Position.X.Raw), checked(p.Z.Raw - s.Position.Z.Raw)));

        private static bool Crowded(WorldBossDefinition boss, WorldBossSite s, IReadOnlyList<GroundVector> players) =>
            Nearest(s, players) <= checked(boss.Clearance.Raw * boss.Clearance.Raw);

        /// <summary>
        /// Emplacement d'apparition : tiré au sort parmi les admissibles qui n'ont aucun joueur à moins de <see cref="WorldBossDefinition.Clearance"/>
        /// ; s'il n'y en a aucun, celui dont le joueur le plus proche est le plus loin (premier dans l'ordre des données en cas d'égalité).
        /// </summary>
        public static WorldBossSite ChooseSite(WorldBossDefinition boss, IReadOnlyList<GroundVector> players, Pcg32 random)
        {
            var free = boss.Sites.Where(s => !Crowded(boss, s, players)).ToList();
            if (free.Count > 0) return free[(int)random.NextBounded((uint)free.Count)];
            long best = boss.Sites.Max(s => Nearest(s, players));
            return boss.Sites.First(s => Nearest(s, players) == best);
        }

        /// <summary>Signe d'arrivée du moment (aucun hors des signes).</summary>
        public WorldBossSign Sign
        {
            get
            {
                if (Stage != WorldBossStage.Signs) return WorldBossSign.None;
                long left = AppearMs - NowMs;
                // Mêmes parts que le dossier (180, 120 et 45 s), à l'échelle de la durée des signes.
                if (left > _boss.SignsMs * 120 / 180) return WorldBossSign.Ground;
                if (left > _boss.SignsMs * 45 / 180) return WorldBossSign.Sky;
                return WorldBossSign.Animals;
            }
        }

        /// <summary>Temps restant avant l'assaut (0 une fois l'assaut lancé), ou la limite entière pendant les signes.</summary>
        public long RemainingMs => Stage == WorldBossStage.Signs ? _boss.LimitMs : Math.Max(0, LimitAtMs - NowMs);

        public bool IsPresent => Stage >= WorldBossStage.Roaming && Stage <= WorldBossStage.Victorious && Stage != WorldBossStage.Defeated;

        /// <summary>Le boss peut être combattu (présent, pas encore vaincu ni vainqueur).</summary>
        public bool IsFightable => Stage >= WorldBossStage.Roaming && Stage <= WorldBossStage.Assault;

        /// <summary>Phase selon la vie seulement : elle règle les ouvertures des plaques (0 : calme…).</summary>
        public int PlatePhase => _plate;

        /// <summary>Phase de comportement : celle de la vie, ou la dernière (enragé) si le boss revient vainqueur.</summary>
        public int Phase => Memory.Raged ? _boss.Phases.Count - 1 : _plate;

        public WorldBossPhase PhaseNow => _boss.Phases[Phase];

        /// <summary>Attaques de la phase de comportement.</summary>
        public IReadOnlyList<string> Attacks => PhaseNow.Attacks;

        /// <summary>
        /// Joueurs actifs de l'événement (les compagnons ne comptent jamais). La vie suit ce nombre au début de chaque phase (dans les
        /// bornes des données), pas en cours de phase.
        /// </summary>
        public void SetPlayers(int players)
        {
            if (players < 0 || players > 10_000) throw new ArgumentOutOfRangeException(nameof(players));
            _players = players;
        }

        public int Players => _players;

        /// <summary>
        /// Grand Solitaire, 2e partie : sa forme combat dans le moteur ; sa place est alors celle de la forme (<see cref="Follow"/>), et il ne
        /// marche plus de lui-même. Le compte à rebours continue (le combat ne le remet jamais à zéro) ; à l'assaut, il se dégage.
        /// </summary>
        public bool Engaged { get; private set; }

        /// <summary>
        /// Engage le boss dans le moteur (pendant l'errance, après l'annonce, et depuis V3.23 pendant l'assaut : sa forme suit alors sa route
        /// d'assaut dans le moteur, comportement « route » du moteur 0.38.0).
        /// </summary>
        /// <exception cref="InvalidOperationException">Ni en errance, ni annoncé, ni à l'assaut.</exception>
        public void Engage()
        {
            if (Stage != WorldBossStage.Roaming && Stage != WorldBossStage.Announced && Stage != WorldBossStage.Assault)
                throw new InvalidOperationException("Le boss ne s'engage qu'avant la fin de son assaut.");
            Engaged = true;
        }

        /// <summary>V3.23 : distance à laquelle la forme qui suit sa route d'assaut dans le moteur a atteint un point du chemin (2 m).</summary>
        public static readonly Fixed AssaultReach = Fixed.FromInt(2);

        /// <summary>
        /// Place de la forme dans le moteur, qui fait foi tant que le boss est engagé (elle s'y déplace à sa vitesse). V3.23 : pendant
        /// l'assaut, chaque point du chemin atteint (à <see cref="AssaultReach"/>) est passé, comme par sa marche hors du combat : arrivé
        /// devant un objectif, il prépare sa charge (le compte des objectifs reste celui du temps serveur).
        /// </summary>
        /// <exception cref="InvalidOperationException">Boss pas engagé.</exception>
        public void Follow(GroundVector position)
        {
            if (!Engaged) throw new InvalidOperationException("Le boss n'est pas engagé.");
            Position = position;
            if (Stage != WorldBossStage.Assault) return;
            long reach = AssaultReach.Raw;
            while (_path.Count > 0 && Planar.WithinDistance(position.X.Raw, position.Z.Raw, _path[0].X.Raw, _path[0].Z.Raw, reach)) _path.RemoveAt(0);
        }

        /// <summary>
        /// V3.23 : points de la marche d'assaut qui restent, dans l'ordre (chemin du moment, puis les objectifs suivants de la cible) ; vide
        /// hors de l'assaut. Le dernier point du chemin est l'objectif visé ; <c>true</c> marque un objectif (la forme y attend sa charge).
        /// </summary>
        public IReadOnlyList<(GroundVector At, bool Objective)> AssaultAhead()
        {
            var ahead = new List<(GroundVector, bool)>();
            if (Stage != WorldBossStage.Assault || Target is null) return ahead;
            for (int k = 0; k < _path.Count; k++) ahead.Add((_path[k], k == _path.Count - 1));
            if (_path.Count == 0 && ObjectivesDestroyed < Target.Objectives.Count) ahead.Add((Target.Objectives[ObjectivesDestroyed].Position, true));
            for (int k = ObjectivesDestroyed + 1; k < Target.Objectives.Count; k++) ahead.Add((Target.Objectives[k].Position, true));
            return ahead;
        }

        /// <summary>Dégage le boss du moteur : il reprend sa marche depuis sa place (vers un autre emplacement, ou le long de sa route d'assaut).</summary>
        public void Disengage()
        {
            if (!Engaged) return;
            Engaged = false;
            if (Stage == WorldBossStage.Roaming || Stage == WorldBossStage.Announced)
            {
                _path.Clear();
                PickNextSite();
            }
        }

        /// <summary>
        /// Avance l'événement jusqu'au temps serveur <paramref name="serverMs"/> (jamais en arrière : refusé, rien ne change). Le monde
        /// avance par secondes entières de temps serveur (grille absolue) : le résultat ne dépend pas de la cadence des appels. Le boss marche
        /// à sa vitesse vers sa destination ; il ne saute jamais. <paramref name="players"/> : places des joueurs, utilisées à l'apparition
        /// pour revérifier que personne n'est sur le point d'émergence (relecture de la PR #171) ; null : celles des signes.
        /// </summary>
        public void Advance(long serverMs, IReadOnlyList<GroundVector>? players = null)
        {
            if (serverMs < NowMs) throw new ArgumentOutOfRangeException(nameof(serverMs), serverMs, "le temps serveur ne recule pas.");
            while (checked(_gridMs + StepMs) <= serverMs && Stage != WorldBossStage.Gone && Stage != WorldBossStage.Defeated)
            {
                _gridMs += StepMs;
                Walk();
                Settle(players);
            }
            NowMs = serverMs;
        }

        /// <summary>Vie maximale du moment : selon les joueurs actifs dans le monde partagé, celle d'un seul joueur en mode solo.</summary>
        private long MaxHealthNow => Shared ? _boss.MaxHealthFor(_players) : _boss.SoloHealth;

        private void Settle(IReadOnlyList<GroundVector>? players)
        {
            long t = _gridMs;
            if (Stage == WorldBossStage.Signs && t >= AppearMs)
            {
                // Personne sur le point d'émergence : sinon, nouveau tirage (même flux, donc déterministe) parmi les emplacements libres.
                if (players != null && Crowded(_boss, Site, players)) Site = ChooseSite(_boss, players, _siteRandom);
                Position = Site.Position;
                Stage = WorldBossStage.Roaming;
                MaxHealth = MaxHealthNow;
                Health = MaxHealth;   // mémoire du vainqueur : enragé d'emblée, mais à 100 % de vie
                _plate = 0;
                PickNextSite();
            }
            if (Stage == WorldBossStage.Roaming && t >= AnnounceAtMs)
            {
                Target = _boss.Targets[(int)_targetRandom.NextBounded((uint)_boss.Targets.Count)];
                Stage = WorldBossStage.Announced;
            }
            if (Stage == WorldBossStage.Announced && t >= LimitAtMs)
            {
                Stage = WorldBossStage.Assault;
                Engaged = false;   // l'assaut le dégage du combat : il marche vers sa cible
                _path.Clear();
                _path.AddRange(Target!.Route);
                _path.Add(Target.Objectives[0].Position);
            }
            if ((Stage == WorldBossStage.Roaming || Stage == WorldBossStage.Announced) && _path.Count == 0) PickNextSite();
            if (Stage == WorldBossStage.Assault && _path.Count == 0)
            {
                if (_objectiveSince < 0) _objectiveSince = t;   // arrivé devant l'objectif : il prépare sa charge
                else if (t >= checked(_objectiveSince + _boss.ObjectiveMs))
                {
                    ObjectivesDestroyed++;
                    _objectiveSince = -1;
                    if (ObjectivesDestroyed >= Target!.Objectives.Count)
                    {
                        Stage = WorldBossStage.Victorious;
                        Outcome = WorldBossOutcome.BossWon;
                        // Il quitte le lieu par sa route, à rebours.
                        _path.AddRange(Target.Route.Reverse());
                    }
                    else _path.Add(Target.Objectives[ObjectivesDestroyed].Position);
                }
            }
            if (Stage == WorldBossStage.Victorious && _path.Count == 0) Stage = WorldBossStage.Gone;
        }

        private void PickNextSite()
        {
            var others = _boss.Sites.Where(s => s.Position != Position).ToList();
            if (others.Count == 0) return;   // un seul emplacement : il reste sur place
            _path.Add(others[(int)_roamRandom.NextBounded((uint)others.Count)].Position);
        }

        /// <summary>Marche d'un pas de la grille le long du chemin, à sa vitesse ; le reste du pas continue vers le point suivant.</summary>
        private void Walk()
        {
            if (!IsPresent || Engaged) return;
            long budget = checked(_boss.WalkSpeed.Raw * StepMs / 1000);   // unités brutes
            while (budget > 0 && _path.Count > 0)
            {
                GroundVector to = _path[0];
                long dx = checked(to.X.Raw - Position.X.Raw), dz = checked(to.Z.Raw - Position.Z.Raw);
                long dist = IntMath.Sqrt(Planar.LengthSquared(dx, dz));
                if (dist <= budget)
                {
                    Position = to;
                    budget -= dist;
                    _path.RemoveAt(0);
                }
                else
                {
                    Planar.TryResize(dx, dz, budget, out long sx, out long sz);
                    Position = GroundVector.FromRaw(checked(Position.X.Raw + sx), checked(Position.Z.Raw + sz));
                    budget = 0;
                }
            }
        }

        /// <summary>
        /// Coup porté au boss par le joueur <paramref name="player"/> (participation comptée). Refusé (rien ne change) hors combat : pas encore
        /// là, déjà vaincu, ou vainqueur. À 0 PV, les joueurs ont gagné, même pendant l'assaut.
        /// </summary>
        public bool Damage(string player, long amount) => Damage(player, amount, amount);   // V3.23.12 : coup du joueur lui-même

        /// <summary>
        /// V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer ») : comme <see cref="Damage(string, long)"/> (où tout
        /// est porté par le joueur lui-même), dont seulement <paramref name="own"/> (au plus <paramref name="amount"/>) porté par le joueur
        /// lui-même, le reste par ses compagnons : compté à part
        /// (<see cref="OwnDamage"/>), dans la limite de la vie qui restait.
        /// </summary>
        public bool Damage(string player, long amount, long own)
        {
            if (player is null) throw new ArgumentNullException(nameof(player));
            if (own < 0 || own > amount) throw new ArgumentOutOfRangeException(nameof(own));
            return Hurt(player, amount, own);
        }

        /// <summary>
        /// V3.23 (revue Codex de la PR #370) : blessure sans participation comptée (vie perdue par la forme sous des coups qui ne sont ni du
        /// personnage ni de ses compagnons) ; mêmes règles que <see cref="Damage"/> pour la vie, les phases et la défaite.
        /// </summary>
        public bool Wound(long amount) => Hurt(null, amount, 0);

        private bool Hurt(string? player, long amount, long own)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsFightable) return false;
            long dealt = Math.Min(amount, Health);
            if (player != null && own > 0) _own[player] = checked((_own.TryGetValue(player, out long o) ? o : 0) + Math.Min(own, dealt));
            if (player != null) Contribute(player, WorldBossContribution.Damage, dealt);   // relecture de la PR #171 : la participation d'abord, puis la vie
            Health -= dealt;
            if (Health == 0)
            {
                Stage = WorldBossStage.Defeated;
                Outcome = WorldBossOutcome.PlayersWon;
                return true;
            }
            int plate = PlateOf(Health, MaxHealth);
            if (plate != _plate)
            {
                // Début d'une phase : la vie maximale suit le nombre de joueurs présents, la part de vie restante est gardée.
                long max = MaxHealthNow;
                Health = Math.Max(1, IntMath.MulDiv(Health, max, MaxHealth, RoundingMode.Floor));
                MaxHealth = max;
                _plate = plate;
            }
            return true;
        }

        private int PlateOf(long health, long max)
        {
            int phase = 0;
            for (int i = 1; i < _boss.Phases.Count; i++)
                if (checked(health * 100) <= checked(max * _boss.Phases[i].FromPercent)) phase = i;
            return phase;
        }

        /// <summary>Soin, protection ou objectif accompli : comptés dans la participation comme les dégâts (pendant le combat seulement).</summary>
        public bool Contribute(string player, WorldBossContribution kind, long amount)
        {
            if (player is null) throw new ArgumentNullException(nameof(player));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsFightable) return false;
            _contributions[player] = checked((_contributions.TryGetValue(player, out long c) ? c : 0) + amount);
            return true;
        }

        /// <summary>Participation de chaque joueur, triée par identifiant.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Contributions => _contributions.OrderBy(c => c.Key, StringComparer.Ordinal).ToList();

        /// <summary>V3.23.12 : dégâts portés par chaque joueur lui-même (sans ses compagnons), triés par identifiant.</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Own => _own.OrderBy(c => c.Key, StringComparer.Ordinal).ToList();

        /// <summary>V3.23.12 : dégâts portés au boss par <paramref name="player"/> lui-même pendant cette occurrence.</summary>
        public long OwnDamage(string player) => player != null && _own.TryGetValue(player, out long o) ? o : 0;

        /// <summary>V3.23.12 : vie perdue par le boss pendant cette occurrence (sa vie maximale du moment moins sa vie).</summary>
        /// <remarks>Suppose une vie maximale constante (solo : un joueur) ; dans le monde partagé, rééchelonnée à chaque phase, à revoir.</remarks>
        public long DamageTaken => checked(MaxHealth - Health);

        /// <summary>Mémoire après cette occurrence (inchangée tant qu'elle n'a pas d'issue).</summary>
        public WorldBossMemory MemoryAfter => Outcome == WorldBossOutcome.None ? Memory : Memory.After(Window, Outcome);

        /// <summary>
        /// Annonce au sol d'une attaque de la phase, lancée maintenant depuis la place du boss, tournée selon <paramref name="facing"/> (non
        /// nul) ; pour des éclats retombants, une marque par cible de <paramref name="targets"/>, au plus le nombre du moment (de 3 à 8
        /// selon les joueurs), jamais une sous chaque joueur.
        /// </summary>
        public WorldBossTelegraph Telegraph(string attack, GroundVector facing, IReadOnlyList<GroundVector> targets)
        {
            if (!IsFightable) throw new InvalidOperationException("Le boss ne combat pas.");
            if (!Attacks.Contains(attack)) throw new ArgumentException($"Attaque « {attack} » hors de la phase.", nameof(attack));
            return WorldBossTelegraph.Build(_boss, _boss.Attack(attack), NowMs, Position, facing, targets, _players);
        }
    }

    /// <summary>
    /// Grand Solitaire : annonce d'une attaque au sol (dossier, p. 24) : début, verrouillage (l'axe ou la position se fige), impact (et
    /// impacts décalés des disques), fin de la reprise d'appui ; zones au sol. Les durées sont les mêmes de 5 à 100 joueurs ; seul le
    /// nombre de marques des éclats change (de <c>countMin</c> à <c>countMax</c>).
    /// </summary>
    public sealed class WorldBossTelegraph
    {
        public WorldBossAttack Attack { get; }
        public long StartMs { get; }
        public long LockAtMs { get; }
        public long ImpactAtMs { get; }
        public long EndMs { get; }
        public GroundVector Origin { get; }

        /// <summary>Axe unitaire brut (longueur <see cref="Planar.Unit"/>).</summary>
        public long AxisX { get; }
        public long AxisZ { get; }

        /// <summary>Centres des disques (éclats, piétinement), dans l'ordre de leurs impacts ; vide pour les autres formes.</summary>
        public IReadOnlyList<GroundVector> Circles { get; }

        private WorldBossTelegraph(WorldBossAttack attack, long start, GroundVector origin, long ax, long az, IReadOnlyList<GroundVector> circles)
        {
            Attack = attack;
            StartMs = start;
            ImpactAtMs = checked(start + attack.AnnounceMs);
            LockAtMs = checked(ImpactAtMs - attack.LockMs);
            EndMs = checked(ImpactAtMs + attack.StaggerMs * Math.Max(0, circles.Count - 1) + attack.RecoveryMs);
            Origin = origin;
            AxisX = ax;
            AxisZ = az;
            Circles = circles;
        }

        /// <summary>Nombre de disques pour <paramref name="players"/> joueurs : de <c>countMin</c> (5 joueurs) à <c>countMax</c> (100), en ligne droite.</summary>
        public static int CircleCount(WorldBossDefinition boss, WorldBossAttack attack, int players)
        {
            int n = Math.Min(boss.MaxPlayers, Math.Max(boss.MinPlayers, players));
            if (boss.MaxPlayers == boss.MinPlayers) return attack.CountMax;
            return attack.CountMin + (attack.CountMax - attack.CountMin) * (n - boss.MinPlayers) / (boss.MaxPlayers - boss.MinPlayers);
        }

        internal static WorldBossTelegraph Build(WorldBossDefinition boss, WorldBossAttack attack, long now, GroundVector origin, GroundVector facing,
            IReadOnlyList<GroundVector> targets, int players)
        {
            if (targets is null) throw new ArgumentNullException(nameof(targets));
            if (!Planar.TryNormalize(facing.X.Raw, facing.Z.Raw, out long ax, out long az)) throw new ArgumentException("Direction nulle.", nameof(facing));
            var circles = new List<GroundVector>();
            if (attack.Shape == WorldBossShape.Circles)
            {
                int count = CircleCount(boss, attack, players);
                if (attack.Anchor == CircleAnchor.Targets) circles.AddRange(targets.Take(count));
                else
                {
                    // Sous les sabots avant : devant le boss (son rayon), répartis de part et d'autre de son axe.
                    long forward = boss.Radius.Raw, side = boss.Radius.Raw / 2;
                    for (int i = 0; i < count; i++)
                    {
                        long offset = count == 1 ? 0 : checked(side * (2 * i - (count - 1)) / (count - 1));
                        circles.Add(GroundVector.FromRaw(checked(origin.X.Raw + ax * forward / Planar.Unit - az * offset / Planar.Unit),
                            checked(origin.Z.Raw + az * forward / Planar.Unit + ax * offset / Planar.Unit)));
                    }
                }
            }
            return new WorldBossTelegraph(attack, now, origin, ax, az, circles);
        }

        /// <summary>L'emprise (centre <paramref name="point"/>, rayon <paramref name="radius"/>) touche-t-elle la zone de l'attaque (frontière comprise) ?</summary>
        public bool Touches(GroundVector point, Fixed radius)
        {
            long px = point.X.Raw, pz = point.Z.Raw, r = radius.Raw;
            switch (Attack.Shape)
            {
                case WorldBossShape.Cone:
                    return new AttackZone(AttackShape.Cone, Origin.X.Raw, Origin.Z.Raw, AxisX, AxisZ, Attack.Range.Raw, Attack.Angle).Touches(px, pz, r);
                case WorldBossShape.Line:
                    return new AttackZone(AttackShape.Line, Origin.X.Raw, Origin.Z.Raw, AxisX, AxisZ, Attack.Range.Raw, 0, Attack.Width.Raw / 2).Touches(px, pz, r);
                case WorldBossShape.Ring:
                {
                    // Dans l'anneau : le bord extérieur atteint, et l'emprise pas entièrement dans la zone sûre du centre.
                    long dx = checked(px - Origin.X.Raw), dz = checked(pz - Origin.Z.Raw);
                    long d2 = Planar.LengthSquared(dx, dz);
                    long outer = checked(Attack.Outer.Raw + r), inner = Attack.Inner.Raw - r;
                    return d2 <= checked(outer * outer) && (inner <= 0 || d2 >= checked(inner * inner));
                }
                default:
                    return Circles.Any(c => Planar.WithinDistance(c.X.Raw, c.Z.Raw, px, pz, checked(Attack.Radius.Raw + r)));
            }
        }
    }

    /// <summary>
    /// Grand Solitaire : compagnons pendant l'événement (décision de Damien du 14 novembre 2026, 23 h 45) : chaque joueur garde au plus
    /// <see cref="WorldBossDefinition.CompanionsInCombat"/> compagnon au combat (le premier de sa liste) ; les autres attendent au point de
    /// repli. Les compagnons ne comptent jamais parmi les joueurs.
    /// </summary>
    public static class WorldBossCompanions
    {
        public static (IReadOnlyList<string> InCombat, IReadOnlyList<string> AtFallback) Assign(WorldBossDefinition boss, IReadOnlyList<string> companions)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (companions is null) throw new ArgumentNullException(nameof(companions));
            return (companions.Take(boss.CompanionsInCombat).ToList(), companions.Skip(boss.CompanionsInCombat).ToList());
        }
    }

    /// <summary>Grand Solitaire : butin d'un joueur après une victoire des joueurs.</summary>
    public sealed class WorldBossAward
    {
        public string Player { get; }
        public IReadOnlyList<string> Items { get; }

        internal WorldBossAward(string player, IReadOnlyList<string> items)
        {
            Player = player;
            Items = items;
        }
    }

    /// <summary>
    /// Grand Solitaire : butin (dossier, p. 26 à 32) après une victoire des joueurs, pour chaque joueur qui a participé utilement (dégâts,
    /// soin, protection, objectifs ; jamais réservé au dernier coup) : trophée et apparence à sa première victoire éligible ; monture
    /// très rare, tirée à chaque victoire (points de base), par un <c>Pcg32</c> initialisé par la clé (boss, fenêtre, joueur).
    /// </summary>
    public static class WorldBossSpoils
    {
        /// <param name="priorWins">Victoires éligibles déjà obtenues par le joueur (registre).</param>
        public static IReadOnlyList<WorldBossAward> Award(WorldBossEvent e, Func<string, long> priorWins)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (priorWins is null) throw new ArgumentNullException(nameof(priorWins));
            var awards = new List<WorldBossAward>();
            if (e.Outcome != WorldBossOutcome.PlayersWon) return awards;
            WorldBossLoot loot = e.Boss.Loot;
            foreach (KeyValuePair<string, long> c in e.Contributions)
            {
                // V3.23.12 : la règle des 10 % (Eligible) vaut pour la partie solo (règlement de WorldSession) ; dans le monde partagé, la
                // participation utile des données (dégâts, soin, protection, objectifs) reste la règle, à revoir avec le serveur du monde.
                if (c.Value <= 0) continue;
                awards.Add(For(e.Boss, e.Window, c.Key, priorWins(c.Key)));
            }
            return awards;
        }

        /// <summary>
        /// V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer » ; essai en jeu du même jour : Gaspard avait abattu le
        /// boss seul, le héros immobile, et le personnage avait tout reçu) : part minimale (en %) de la vie perdue par le boss que le joueur doit
        /// lui avoir ôtée <b>lui-même</b> (sans ses compagnons) pour son butin (victoire, titre, haut fait, trophée, objets).
        /// </summary>
        public const int MinOwnSharePercent = 10;

        /// <summary>
        /// V3.23.12 : en solo, le joueur <paramref name="player"/> a-t-il droit au butin de cette occurrence ? Victoire des joueurs, et ses propres
        /// dégâts (<see cref="WorldBossEvent.OwnDamage"/>) font au moins <see cref="MinOwnSharePercent"/> % de la vie perdue par le boss
        /// (<see cref="WorldBossEvent.DamageTaken"/>), jamais zéro. Suppose la vie maximale du solo (constante) : à revoir pour le monde partagé.
        /// </summary>
        public static bool Eligible(WorldBossEvent e, string player)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (player is null) throw new ArgumentNullException(nameof(player));
            long own = e.OwnDamage(player);
            return e.Outcome == WorldBossOutcome.PlayersWon && own > 0 && checked(own * 100) >= checked(e.DamageTaken * MinOwnSharePercent);
        }

        /// <summary>
        /// Butin du joueur <paramref name="player"/> pour une victoire de la fenêtre <paramref name="window"/>, ses victoires éligibles d'avant
        /// étant <paramref name="priorWins"/> (le même que dans <see cref="Award"/> : il se recalcule tel quel, par exemple pour un butin dû).
        /// Décision de Damien du 15 novembre 2026 : l'apparence était donnée à la première victoire, « en attendant sa quête » ; V3.23.27 : sa
        /// quête de mémoire la donne (<c>quest.v32327.memoire_du_solitaire</c>) : la première victoire donne le trophée (et la monture, à sa
        /// chance), et ouvre la quête. Une partie qui a déjà reçu l'apparence la garde.
        /// </summary>
        public static WorldBossAward For(WorldBossDefinition boss, long window, string player, long priorWins)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (player is null) throw new ArgumentNullException(nameof(player));
            WorldBossLoot loot = boss.Loot;
            var items = new List<string>();
            if (priorWins == 0) items.Add(loot.Trophy);   // V3.23.27 : l'apparence vient de la quête de mémoire
            var random = new Pcg32(Loot.Fnv1a($"worldboss:{boss.Id}:{window}:{player}"), Loot.Fnv1a("worldboss-loot:" + boss.Id));
            if (random.RollBasisPoints(loot.MountChanceBasisPoints)) items.Add(loot.Mount);
            return new WorldBossAward(player, items);
        }
    }

    /// <summary>
    /// V3.23 (sauvegarde v39) : passage entre une occurrence en cours et sa ligne de sauvegarde. La reprise vérifie l'accord avec la définition
    /// (emplacement, cible, objectifs, phase, étape) ; sinon null : l'occurrence est rejouée depuis ses signes, comme avant la version 39.
    /// </summary>
    public static class WorldBossSaves
    {
        public static SavedWorldBossOccurrence ToSaved(WorldBossEvent e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            WorldBossSnapshot s = e.Capture();
            return new SavedWorldBossOccurrence(e.Boss.Id, s.Window, s.SignsStartMs, s.Memory.PlayerWins, s.Memory.BossWins, s.Memory.LastWindow, (int)s.Memory.LastOutcome,
                s.NowMs, s.GridMs, (int)s.Stage, (int)s.Outcome, s.Site, s.Position.X.Raw, s.Position.Z.Raw, s.Target,
                s.Path.Select(p => new KeyValuePair<long, long>(p.X.Raw, p.Z.Raw)), s.ObjectivesDestroyed, s.ObjectiveSince, s.Health, s.MaxHealth, s.Plate,
                s.Players, s.Shared, s.Contributions,
                new[] { s.SiteStream, s.RoamStream, s.TargetStream }.Select(r => new KeyValuePair<ulong, ulong>(r.State, r.Increment)), s.Own);
        }

        /// <summary>
        /// Revue Codex de la PR #370 : la ligne sauvegardée <paramref name="o"/> décrit-elle un état que l'événement de <paramref name="boss"/>
        /// peut atteindre ? null si oui ; sinon « champ : motif » (chemin relatif à l'occurrence). En plus des invariants sans le livre
        /// (<see cref="SavedWorldBossOccurrence.Inconsistency"/>), ceux du livre :
        /// <list type="bullet">
        /// <item>boss, emplacement et cible connus ; plaque d'une phase du boss ; mémoire d'une fenêtre passée ;</item>
        /// <item>signes dans leur fenêtre, échéances représentables ; étape selon la grille : signes avant l'apparition (ou la grille de
        /// départ), errance de l'apparition à l'annonce, annonce jusqu'à la limite, assaut, victoire et départ à partir de la limite, vaincu à
        /// partir de l'apparition (sans cible avant l'annonce, avec elle après) ;</item>
        /// <item>vie maximale : celle d'un joueur en solo, celle d'un nombre de joueurs des données en monde partagé ; plaque au plus celle de
        /// la vie (elle ne recule jamais, l'arrondi du rééchelonnage peut la devancer) ;</item>
        /// <item>objectifs détruits : moins que ceux de la cible pendant l'assaut (et vaincu), tous à la victoire et au départ ;</item>
        /// <item>chemin : en errance et annoncé (ou vaincu avant la limite), au plus un point, un emplacement ; à l'assaut (ou vaincu après la
        /// limite), la fin de la route d'assaut puis le premier objectif sans objectif détruit, au plus l'objectif visé ensuite ; à la
        /// victoire, la fin de la route à rebours ;</item>
        /// <item>charge commencée : à la limite ou après, et sa préparation pas encore finie à la grille.</item>
        /// </list>
        /// </summary>
        public static string? Problem(WorldBossDefinition boss, SavedWorldBossOccurrence o)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (o is null) throw new ArgumentNullException(nameof(o));
            if (o.Boss != boss.Id) return "boss : autre boss.";
            if (o.Inconsistency() is { } bad) return $"{bad.Field} : {bad.Message}";
            if (boss.Sites.All(x => x.Id != o.Site)) return "site : emplacement inconnu.";
            if (o.Plate >= boss.Phases.Count) return "plate : plaque au-delà des phases du boss.";
            WorldBossTarget? target = o.Target is null ? null : boss.Targets.FirstOrDefault(t => t.Id == o.Target);
            if (o.Target != null && target is null) return "target : cible inconnue.";
            if (o.MemoryLastWindow >= o.Window) return "memory[2] : mémoire d'une fenêtre qui n'est pas passée.";
            if (o.MemoryOutcome != 0 && o.MemoryLastWindow < 0) return "memory[3] : issue sans fenêtre.";
            long appear, announce, limit;
            try
            {
                long windowMs = WorldBossSchedule.WindowMs(boss), windowStart = checked(o.Window * windowMs);
                if (o.SignsStartMs < windowStart || o.SignsStartMs >= checked(windowStart + windowMs)) return "signsStartMs : signes hors de leur fenêtre.";
                appear = checked(o.SignsStartMs + boss.SignsMs);
                announce = checked(appear + boss.AnnounceMs);
                limit = checked(appear + boss.LimitMs);
                _ = checked(Math.Max(o.NowMs, limit) + boss.ObjectiveMs + StepMsOf);
            }
            catch (OverflowException)
            {
                return "signsStartMs : échéances non représentables.";
            }
            var stage = (WorldBossStage)o.Stage;
            long grid = o.GridMs, start = o.SignsStartMs - o.SignsStartMs % StepMsOf;
            bool timely = stage switch
            {
                WorldBossStage.Signs => grid < appear || grid == start,
                WorldBossStage.Roaming => grid >= appear && grid < announce,
                WorldBossStage.Announced => grid >= announce && grid < limit,
                WorldBossStage.Defeated => grid >= appear,
                _ => grid >= limit,
            };
            if (!timely) return "stage : étape incohérente avec le temps de la grille.";
            if (stage == WorldBossStage.Defeated && (grid >= announce) != (target != null)) return "target : cible d'un boss vaincu incohérente avec l'annonce.";
            if (stage != WorldBossStage.Signs)
            {
                bool health = o.Shared ? o.MaxHealth >= boss.MaxHealthFor(0) && o.MaxHealth <= boss.MaxHealthFor(boss.MaxPlayers) : o.MaxHealth == boss.SoloHealth;
                if (!health) return "maxHealth : vie maximale qu'aucun nombre de joueurs ne donne.";
                if (o.Health > 0 && o.Plate > PlateOf(boss, o.Health, o.MaxHealth)) return "plate : plaque au-delà de celle de la vie.";
            }
            bool assaultTime = stage == WorldBossStage.Assault || (stage == WorldBossStage.Defeated && grid >= limit);
            int objectives = target?.Objectives.Count ?? 0;
            if (assaultTime && o.Destroyed >= objectives) return "destroyed : plus aucun objectif pendant l'assaut.";
            if ((stage == WorldBossStage.Victorious || stage == WorldBossStage.Gone) && o.Destroyed != objectives) return "destroyed : victoire sans tous les objectifs.";
            var path = o.Path.Select(q => GroundVector.FromRaw(q.Key, q.Value)).ToList();
            static bool Suffix(IReadOnlyList<GroundVector> part, IReadOnlyList<GroundVector> whole) =>
                part.Count <= whole.Count && part.Select((p, k) => p == whole[whole.Count - part.Count + k]).All(x => x);
            bool pathOk;
            if (stage == WorldBossStage.Signs || stage == WorldBossStage.Gone) pathOk = path.Count == 0;
            else if (stage == WorldBossStage.Victorious) pathOk = Suffix(path, target!.Route.Reverse().ToList());
            else if (assaultTime)
                pathOk = o.Destroyed == 0
                    ? Suffix(path, target!.Route.Concat(new[] { target.Objectives[0].Position }).ToList())
                    : Suffix(path, new[] { target!.Objectives[o.Destroyed].Position });
            else pathOk = path.Count <= 1 && path.All(q => boss.Sites.Any(x => x.Position == q));
            if (!pathOk) return "path : chemin que l'événement ne peut pas suivre.";
            if (o.ObjectiveSince >= 0 && (o.ObjectiveSince < limit || grid >= checked(o.ObjectiveSince + boss.ObjectiveMs)))
                return "objectiveSince : charge hors de l'assaut ou déjà finie.";
            return null;
        }

        private const long StepMsOf = WorldBossEvent.StepMs;

        private static int PlateOf(WorldBossDefinition boss, long health, long max)
        {
            int phase = 0;
            for (int i = 1; i < boss.Phases.Count; i++)
                if (checked(health * 100) <= checked(max * boss.Phases[i].FromPercent)) phase = i;
            return phase;
        }

        /// <summary>Événement repris d'une ligne sauvegardée ; null si elle ne décrit pas un état atteignable (<see cref="Problem"/>) : rejouée depuis ses signes.</summary>
        public static WorldBossEvent? FromSaved(WorldBossDefinition boss, SavedWorldBossOccurrence o)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (o is null || Problem(boss, o) != null) return null;
            try
            {
                return WorldBossEvent.Restore(boss, new WorldBossSnapshot(o));
            }
            catch (Exception x) when (x is ArgumentException || x is InvalidOperationException || x is OverflowException)
            {
                return null;
            }
        }
    }
}
