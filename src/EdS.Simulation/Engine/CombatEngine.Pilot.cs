using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Simulation.Engine
{
    /// <summary>Nature d'un combattant vue par un pilote (sous-lot 8.6).</summary>
    public enum CombatantKind
    {
        Character = 0,
        Dummy = 1,
        Assailant = 2,
    }

    /// <summary>
    /// Sous-lot V2.28b (3) : place d'un combattant pour l'affichage (<see cref="CombatEngine.PlaceAt"/>) : identité, camp, nature, présence,
    /// mort, et position orientation et emprise en dix-millièmes de mètre s'il a un corps dans l'espace. Valeur sans allocation.
    /// </summary>
    public readonly struct CombatantPlace
    {
        public CombatantPlace(string id, string team, CombatantKind kind, bool present, bool dead, bool placed, long x, long z, long facingX, long facingZ, long radius)
        {
            Id = id;
            Team = team;
            Kind = kind;
            IsPresent = present;
            IsDead = dead;
            HasBody = placed;
            X = x;
            Z = z;
            FacingX = facingX;
            FacingZ = facingZ;
            Radius = radius;
        }

        public string Id { get; }
        public string Team { get; }
        public CombatantKind Kind { get; }
        public bool IsPresent { get; }
        public bool IsDead { get; }
        public bool HasBody { get; }
        public long X { get; }
        public long Z { get; }
        public long FacingX { get; }
        public long FacingZ { get; }

        /// <summary>Rayon de l'emprise, en dix-millièmes de mètre (0 sans corps).</summary>
        public long Radius { get; }
    }

    /// <summary>
    /// V2.97 : présence et vie d'un combattant au début du tick courant (<see cref="CombatEngine.PresenceOf"/>), les champs de même nom
    /// que <see cref="CombatantView"/>, sans la vue entière.
    /// </summary>
    public readonly struct CombatantPresence
    {
        public CombatantPresence(bool isPresent, bool hasLeft, long? arrivalTick, bool mortal, bool isDead, string team, bool engaged,
            GroundVector? position, Fixed? radius)
        {
            IsPresent = isPresent;
            HasLeft = hasLeft;
            ArrivalTick = arrivalTick;
            Mortal = mortal;
            IsDead = isDead;
            Team = team;
            Engaged = engaged;
            Position = position;
            Radius = radius;
        }

        /// <summary>Comme <see cref="CombatantView.IsPresent"/>.</summary>
        public bool IsPresent { get; }

        /// <summary>Comme <see cref="CombatantView.HasLeft"/>.</summary>
        public bool HasLeft { get; }

        /// <summary>Comme <see cref="CombatantView.ArrivalTick"/>.</summary>
        public long? ArrivalTick { get; }

        /// <summary>A des PV (<see cref="CombatantView.MaxHealth"/> non nul).</summary>
        public bool Mortal { get; }

        /// <summary>Comme <see cref="CombatantView.IsDead"/>.</summary>
        public bool IsDead { get; }

        /// <summary>Comme <see cref="CombatantView.Team"/>.</summary>
        public string Team { get; }

        /// <summary>Comme <see cref="CombatantView.Engaged"/> (faux hors ennemi).</summary>
        public bool Engaged { get; }

        /// <summary>Comme <see cref="CombatantView.Position"/>.</summary>
        public GroundVector? Position { get; }

        /// <summary>Comme <see cref="CombatantView.Radius"/>.</summary>
        public Fixed? Radius { get; }
    }

    /// <summary>
    /// Sous-lot 8.6 : instantané en lecture seule d'un combattant au début du tick courant, avant ses expirations et ses commandes, pour
    /// un pilote de mesure (<c>EdS.Simulation.Pilot</c>). Une altération qui expire à ce tick n'y figure plus ; une fenêtre de parade qui
    /// se ferme à ce tick non plus. Aucune référence à l'état mutable du moteur n'est exposée.
    /// </summary>
    public sealed class CombatantView
    {
        public string Id { get; internal set; } = string.Empty;
        public string Team { get; internal set; } = string.Empty;
        public CombatantKind Kind { get; internal set; }
        public bool IsDead { get; internal set; }

        /// <summary>
        /// Sous-lot 11.4d : présent dans le combat (arrivé et pas parti). Un absent n'agit pas et n'est pas ciblé : un affichage ne le montre
        /// pas. <see cref="ArrivalTick"/> : tick d'arrivée attendu ou passé d'un combattant qui arrive en cours de route ; null sinon.
        /// </summary>
        public bool IsPresent { get; internal set; } = true;
        public long? ArrivalTick { get; internal set; }

        /// <summary>
        /// Revue Codex de la PR #159 (2e tour) : tick où l'arrivée en cours de route a effectivement eu lieu (fait du moteur, qu'il soit
        /// encore là, mort ou parti depuis) ; null tant qu'elle n'a pas eu lieu (en attente ou refusée) et pour un combattant de départ.
        /// Lecture seule : ne change ni la simulation, ni le journal, ni l'instantané (qui l'avaient déjà).
        /// </summary>
        public long? ArrivedTick { get; internal set; }
        public bool HasLeft { get; internal set; }

        /// <summary>PV ; null pour un mannequin ou un assaillant aux PV infinis.</summary>
        public long? Health { get; internal set; }
        public long? MaxHealth { get; internal set; }

        // Personnage seulement (valeurs neutres sinon).
        public CharacterSetup? Character { get; internal set; }
        public CombatantRules? Rules { get; internal set; }

        /// <summary>
        /// Sous-lot V1.8d : bonus d'équipement en vigueur au début du tick (celui de l'en-tête, puis du dernier bonus modifié accepté) ; null
        /// hors personnage.
        /// </summary>
        public Domain.Stats.GearBonus? Gear { get; internal set; }
        public long Endurance { get; internal set; }
        public long MaxEndurance { get; internal set; }
        public int Resonance { get; internal set; }
        public int RampartCharges { get; internal set; }
        public bool Guarding { get; internal set; }

        /// <summary>Fenêtre de parade encore ouverte à ce tick (elle se ferme à <c>ParryEndTick</c>).</summary>
        public bool ParryOpen { get; internal set; }
        public long ParryRecoveryUntilTick { get; internal set; }
        public long GlobalCooldownReadyTick { get; internal set; }
        public IReadOnlyDictionary<string, long> CooldownReadyTicks { get; internal set; } = new Dictionary<string, long>();

        /// <summary>Sous-lot 12.6 : charges restantes de chaque objet de soin emporté ; recharge partagée (tick de disponibilité).</summary>
        public IReadOnlyDictionary<string, int> ConsumableCharges { get; internal set; } = new Dictionary<string, int>();
        public long ConsumableReadyTick { get; internal set; }

        /// <summary>Compagnons : Éveillé d'un compagnon (null pour tout autre combattant).</summary>
        public string? CompanionOwner { get; internal set; }

        /// <summary>Compagnons : ordre en cours, sa cible (« cibler »), jauge de lien (0 à 100).</summary>
        public CompanionOrder? CompanionOrder { get; internal set; }
        public string? CompanionOrderTarget { get; internal set; }
        public int CompanionBond { get; internal set; }

        /// <summary>Compagnons : une attaque à deux est en cours jusqu'à ce tick exclu (fin de la récupération ; 0 sinon).</summary>
        public long DuoReadyTick { get; internal set; }

        /// <summary>
        /// Compagnons : une attaque à deux serait admise maintenant hors cible (jauge pleine, compagnon et Éveillé présents et libres, pas
        /// d'attaque à deux en cours, recharge globale de l'Éveillé passée) ; la portée de la cible reste jugée par le moteur.
        /// </summary>
        public bool DuoAvailable { get; internal set; }

        /// <summary>Esquive : tick à partir duquel une nouvelle esquive est possible (0 si jamais esquivé).</summary>
        public long DodgeReadyTick { get; internal set; }

        /// <summary>Esquive : invulnérable jusqu'à ce tick exclu (0 si jamais esquivé).</summary>
        public long InvulnerableUntilTick { get; internal set; }

        /// <summary>Esquive : bond en cours jusqu'à ce tick exclu (0 si jamais esquivé).</summary>
        public long DodgeEndTick { get; internal set; }

        /// <summary>Esquive : personnage présent et vivant d'un combat positionné, pas bloqué dans son déplacement (sans tenir compte de la garde, de la recharge ni de l'endurance).</summary>
        public bool CanDodge { get; internal set; }

        /// <summary>Sous-lot V2.28d (2) : en selle (vitesse de la monture, aucune action de combat).</summary>
        public bool Mounted { get; internal set; }

        /// <summary>Sous-lot F7 : réconforté par un plat de fête (marche à pied +10 %).</summary>
        public bool Comforted { get; internal set; }

        /// <summary>Sous-lot V2.44.2 : dans la neige hors des chemins (pas −10 %).</summary>
        public bool Snowbound { get; internal set; }

        /// <summary>V3.16 : au repos hors combat (les PV remontent à chaque seconde pleine) ; tick de la mise au repos, null hors repos.</summary>
        public long? RestedTick { get; internal set; }

        /// <summary>V3.16 : au repos hors combat.</summary>
        public bool Rested => RestedTick != null;

        /// <summary>Sous-lot V2.28d (2) : vitesse de la monture du personnage (m/s), null sans monture.</summary>
        public Fixed? MountSpeed { get; internal set; }

        /// <summary>
        /// Esquive (relecture indépendante de la PR #164) : une esquive serait admise à ce tick hors garde et hors mur : <see cref="CanDodge"/>,
        /// recharge passée et endurance suffisante (le mur, qui dépend de la direction, reste jugé par le moteur).
        /// </summary>
        public bool DodgeAvailable { get; internal set; }

        /// <summary>Compétences, garde et parade non bloquées par une altération encore active à ce tick ; faux pour un absent ou un mort.</summary>
        public bool CanCast { get; internal set; }
        public bool CanGuard { get; internal set; }
        public bool CanParry { get; internal set; }

        /// <summary>Altérations actives à ce tick (identifiants, ordre ordinal, sans doublon).</summary>
        public IReadOnlyList<string> States { get; internal set; } = Array.Empty<string>();

        // Assaillant seulement.
        public AssailantSetup? Assailant { get; internal set; }

        /// <summary>Tick du prochain tour programmé ; null s'il n'y en a plus avant la fin.</summary>
        public long? NextAttackTick { get; internal set; }
        public AssailantAttack? NextAttack { get; internal set; }

        /// <summary>Cible actuelle de ses attaques à cible unique (provocation la plus récente comprise).</summary>
        public string? CurrentTarget { get; internal set; }

        /// <summary>
        /// Sous-lot 12.1 : ennemi à comportement engagé (il poursuit sa cible) ; vrai aussi pour un assaillant sans comportement, qui attaque
        /// d'emblée ; faux pour un personnage ou un mannequin. Sert au monde pour reconnaître les rencontres en cours.
        /// </summary>
        public bool Engaged { get; internal set; }

        /// <summary>
        /// Sous-lot V2.4 (bêtes qui se battent) : un personnage l'a frappé (impact ou tick de DOT) dans cette vie. Le monde ne compte une
        /// créature vaincue (expérience, butin, objectifs) que si un personnage l'a frappée.
        /// </summary>
        public bool HurtByCharacter { get; internal set; }

        /// <summary>Relecture de la PR #104 : ennemi à comportement qui a remarqué un joueur (il le vise au-delà de sa distance d'engagement).</summary>
        public bool Noticed { get; internal set; }

        /// <summary>Sous-lot V2.4 : bête qui fuit (cerf, lièvre : comportement <c>flee</c>).</summary>
        public bool Flees { get; internal set; }

        /// <summary>
        /// Sous-lot V2.4.1 : ce que fait une bête qui erre (pas engagée) : <c>walk</c> (marche), <c>return</c> (rentre à sa place), <c>hop</c>
        /// (bond), <c>crouch</c> (entre deux bonds), <c>graze</c> (broute), <c>root</c> (fouille), <c>watch</c> (guette) ; null si elle n'erre
        /// pas (engagée, ou sans errance). Pour l'affichage (animations de marche et de broutage).
        /// </summary>
        public string? Wander { get; internal set; }

        /// <summary>Ses attaques sont bloquées à ce tick (contrôle actif).</summary>
        public bool AttacksBlocked { get; internal set; }

        // Sous-lot 11.4 : combat positionné seulement (null sinon).

        /// <summary>Centre de l'emprise au début du tick.</summary>
        public GroundVector? Position { get; internal set; }

        /// <summary>Orientation (vecteur unitaire à 10⁻⁴ près).</summary>
        public GroundVector? Facing { get; internal set; }

        /// <summary>Rayon de l'emprise au sol.</summary>
        public Fixed? Radius { get; internal set; }

        /// <summary>Direction de marche en cours (unitaire) ; null à l'arrêt.</summary>
        public GroundVector? MoveDirection { get; internal set; }

        /// <summary>Sous-lot 11.9 : marche en cours à reculons (l'orientation ne suit pas la marche) ; faux à l'arrêt.</summary>
        public bool MoveBackward { get; internal set; }

        /// <summary>Déplacement non bloqué par une altération encore active à ce tick (l'étourdissement immobilise) ; faux hors combat positionné.</summary>
        public bool CanMove { get; internal set; }

        /// <summary>
        /// V3.14 (relecture de la PR #344) : déplacement bloqué par une altération encore active à ce tick (étourdi, enraciné), pour tout
        /// combattant d'un combat positionné, même à comportement (au contraire de <see cref="CanMove"/>) ; faux hors combat positionné.
        /// </summary>
        public bool MovementBlocked { get; internal set; }

        /// <summary>Sous-lot 11.4c : cible sélectionnée (commande <c>select</c>), vers laquelle le personnage se tourne en garde ; null sinon.</summary>
        public string? SelectedTarget { get; internal set; }

        /// <summary>Tick de disponibilité d'une compétence (0 si jamais lancée).</summary>
        public long CooldownReadyTick(string skill) => CooldownReadyTicks.TryGetValue(skill, out long tick) ? tick : 0;

        /// <summary>
        /// Sous-lot 9.2 : compteurs du combat jusqu'au tick précédent (mêmes valeurs que <see cref="CombatantResult"/> en fin de combat) :
        /// l'affichage en tire ses retours (dégâts, blocage, parade, rupture, refus) par différence d'un tick à l'autre.
        /// </summary>
        public CombatantCounters Counters { get; internal set; } = new CombatantCounters();
    }

    /// <summary>Sous-lot 9.2 : compteurs d'un combattant en cours de combat (copie, aucune référence à l'état du moteur).</summary>
    /// <summary>V3.23 : dégâts d'une source à une cible pendant un tick (<see cref="CombatEngine.DealtLastTick"/>).</summary>
    public readonly struct DealtDamage
    {
        public DealtDamage(string source, string target, long amount)
        {
            Source = source;
            Target = target;
            Amount = amount;
        }

        public string Source { get; }
        public string Target { get; }
        public long Amount { get; }
    }

    /// <summary>V3.27.0 : ce qu'une cible a opposé à un impact (<see cref="CombatEngine.ImpactsLastTick"/>).</summary>
    public enum ImpactDefense
    {
        /// <summary>Rien, ou une défense que l'attaque n'admet pas (imparable, zone non gardable).</summary>
        None = 0,
        Guard = 1,

        /// <summary>Dans la fenêtre d'une parade réussie : le premier impact, récompensé, comme les suivants.</summary>
        Parry = 2,

        /// <summary>La garde a cédé sous cet impact.</summary>
        GuardBroken = 3,

        /// <summary>Une garde ou une parade admise par l'attaque, mais tenue de l'autre côté : le coup venait de derrière.</summary>
        Behind = 4,
    }

    /// <summary>V3.27.0 : un impact direct (coup, compétence, frappe de réaction) du dernier tick joué, blessant ou non.</summary>
    public readonly struct ImpactNote
    {
        public ImpactNote(string source, string target, long amount, ImpactDefense defense, bool critical, bool lethal, long? fromX, long? fromZ)
        {
            Source = source;
            Target = target;
            Amount = amount;
            Defense = defense;
            Critical = critical;
            Lethal = lethal;
            FromX = fromX;
            FromZ = fromZ;
        }

        public string Source { get; }
        public string Target { get; }

        /// <summary>Dégâts comptés à la source, boucliers compris ; 0 pour un impact entièrement réduit.</summary>
        public long Amount { get; }
        public ImpactDefense Defense { get; }
        public bool Critical { get; }

        /// <summary>Le premier effet qui amène la cible à zéro (cause mortelle du moteur) : ni un coup d'avant, ni un coup porté à un corps déjà tombé.</summary>
        public bool Lethal { get; }

        /// <summary>D'où vient le coup, au sol (valeurs brutes) : l'origine de la zone annoncée, sinon la place de l'auteur ; null sans espace.</summary>
        public long? FromX { get; }
        public long? FromZ { get; }
    }

    public sealed class CombatantCounters
    {
        public long DamageDealt { get; internal set; }
        public long DamageTaken { get; internal set; }
        public long DamageAbsorbed { get; internal set; }
        public long DamageMitigated { get; internal set; }
        public long Hits { get; internal set; }
        public long CriticalHits { get; internal set; }
        public long SkillsCast { get; internal set; }
        public long UltimatesCast { get; internal set; }
        public long CommandsRejected { get; internal set; }
        public long Blocks { get; internal set; }
        public long PerfectParries { get; internal set; }
        public long FailedParries { get; internal set; }
        public long GuardBreaks { get; internal set; }
    }

    public sealed partial class CombatEngine
    {
        private readonly Dictionary<(string Actor, long Tick), int> _commandsPerActorTick = new Dictionary<(string, long), int>();

        /// <summary>
        /// Commandes de <paramref name="actor"/> déjà admises pour le tick courant (celles du scénario comprises), à comparer au plafond par
        /// acteur : un client garde pour le tick suivant ce qui n'y tient plus (revue Codex de la PR #176). Lecture seule.
        /// </summary>
        public int CommandsThisTick(string actor) => actor != null && _commandsPerActorTick.TryGetValue((actor, CurrentTick), out int n) ? n : 0;
        private readonly List<CombatCommand> _submitted = new List<CombatCommand>();
        private int _commandCount;
        private long _initialEvents = -1;

        /// <summary>Identifiants des combattants, dans l'ordre du scénario.</summary>
        private readonly List<DealtDamage> _dealtThisTick = new List<DealtDamage>();

        /// <summary>V3.23 : note les dégâts de <paramref name="source"/> à <paramref name="target"/> (comptés dans ses dégâts infligés).</summary>
        private void NoteDealt(Fighter source, Fighter target, long amount)
        {
            if (amount > 0) _dealtThisTick.Add(new DealtDamage(source.Id, target.Id, amount));
        }

        /// <summary>
        /// V3.23 (revue Codex de la PR #370) : dégâts infligés pendant le dernier tick joué, par source et cible, dans l'ordre où ils ont été
        /// comptés dans <see cref="CombatantCounters.DamageDealt"/> (coups, compétences et ticks de DOT) : l'attribution exacte d'un coup à une
        /// cible, que les compteurs globaux ne donnent pas. Relevé d'observation seulement : rien dans le combat n'en dépend, il n'entre ni
        /// dans le journal ni dans l'instantané (vide après une reprise, jusqu'au tick suivant).
        /// </summary>
        public IReadOnlyList<DealtDamage> DealtLastTick => _dealtThisTick;

        private readonly List<ImpactNote> _impactsThisTick = new List<ImpactNote>();

        /// <summary>
        /// V3.27.0 (revue Codex de la PR #445) : impacts directs du dernier tick joué, dans l'ordre, chacun avec sa défense, son critique, son origine et s'il tue : les
        /// compteurs n'en donnent pas le détail (une parade réussie n'est comptée qu'une fois, pour tous les impacts de sa fenêtre). Ni les
        /// esquives, ni les dégâts qui durent. Relevé d'observation, comme <see cref="DealtLastTick"/> : ni journal, ni instantané.
        /// </summary>
        public IReadOnlyList<ImpactNote> ImpactsLastTick => _impactsThisTick;

        public IReadOnlyList<string> CombatantIds => _ids ??= Array.AsReadOnly(_fighters.Select(f => f.Id).ToArray());

        /// <summary>
        /// V2.97 (relecture indépendante de la PR #313) : la liste des identifiants n'est refaite qu'à l'arrivée d'un combattant (la
        /// simulation du monde la demande plusieurs fois par tick) ; en lecture seule, et une liste déjà donnée ne change jamais.
        /// </summary>
        private IReadOnlyList<string>? _ids;

        /// <summary>V2.97 : ce combat compte-t-il le combattant <paramref name="id"/> ?</summary>
        public bool HasCombatant(string id) => _byId.ContainsKey(id ?? throw new ArgumentNullException(nameof(id)));

        /// <summary>
        /// Sous-lot V2.28b (3) : nombre de combattants (arrivées comprises), pour <see cref="PlaceAt"/>. Lecture seule, sans allocation.
        /// </summary>
        public int CombatantCount => _fighters.Count;

        /// <summary>
        /// Sous-lot V2.28b (3) : place du combattant de rang <paramref name="index"/> (ordre du scénario, puis des arrivées) au début du tick
        /// courant, pour l'affichage des créatures d'autres secteurs à chaque tick. Lecture seule et sans allocation (au contraire de
        /// <see cref="View"/>) : ne change ni la simulation, ni le journal, ni l'instantané.
        /// </summary>
        public CombatantPlace PlaceAt(int index)
        {
            if (index < 0 || index >= _fighters.Count) throw new ArgumentOutOfRangeException(nameof(index));
            Fighter f = _fighters[index];
            CombatantKind kind = f.Character != null ? CombatantKind.Character : f.Assailant != null ? CombatantKind.Assailant : CombatantKind.Dummy;
            return f.Body is { } b
                ? new CombatantPlace(f.Id, f.Team, kind, !f.Absent, f.IsDead, true, b.X, b.Z, b.FacingX, b.FacingZ, b.Radius)
                : new CombatantPlace(f.Id, f.Team, kind, !f.Absent, f.IsDead, false, 0, 0, 0, 0, 0);
        }

        /// <summary>Durée du tick en millisecondes.</summary>
        public long TickMilliseconds => _tickMs;

        /// <summary>Description du combat simulé.</summary>
        public CombatSetup Setup => _setup;

        /// <summary>Sous-lot 8.6 : commandes soumises pendant la simulation (<see cref="Submit"/>), dans l'ordre de soumission.</summary>
        public IReadOnlyList<CombatCommand> SubmittedCommands => _submitted.AsReadOnly();

        /// <summary>
        /// Revue Codex de la PR #150 (4e tour) : vrai si une arrivée (<see cref="Join"/>) suivie de <paramref name="commands"/> commandes du
        /// tick courant pour ce nouveau combattant tient dans les budgets (combat.limits.maxCommands et maxPendingEvents) : l'appelant les
        /// réserve avant l'arrivée, pour un refus atomique. Ne change rien.
        /// </summary>
        public bool HasRoomToJoinWith(int commands)
        {
            if (commands < 0) throw new ArgumentOutOfRangeException(nameof(commands));
            if (IsFinished) return false;
            long initialEvents = _initialEvents >= 0 ? _initialEvents : _setup.InitialEventCount();
            long entries = checked(1L + commands);
            return checked(_commandCount + (long)commands) <= _rules.MaxCommands
                && commands <= _rules.MaxCommandsPerActorPerTick
                && checked(_queue.Count + entries) <= _rules.MaxPendingEvents
                && checked(initialEvents + _joined.Count + _submitted.Count + entries) <= _rules.MaxPendingEvents;
        }

        private void CountSubmitted(CombatCommand command)
        {
            var key = (command.Actor, command.AtMs / _tickMs);
            _commandsPerActorTick[key] = _commandsPerActorTick.TryGetValue(key, out int n) ? n + 1 : 1;
            _commandCount++;
        }

        /// <summary>
        /// V2.97 (village à 15 images/s : la simulation du monde fabriquait des centaines de vues complètes par tick pour savoir qui peut
        /// mourir) : ce que <see cref="View"/> dit de la présence et de la vie du combattant <paramref name="id"/>, sans fabriquer la vue
        /// (ni chercher la cible de chaque bête). Mêmes valeurs que les champs de même nom de la vue.
        /// </summary>
        public CombatantPresence PresenceOf(string id)
        {
            if (!_byId.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out Fighter? f))
                throw new ArgumentException($"Combattant inconnu : {id}.", nameof(id));
            return new CombatantPresence(!f.Absent, f.Presence == Presence.Left, f.Setup.ArrivalMs is long arrivalMs ? arrivalMs / _tickMs : (long?)null,
                f.MaxHealth != null, f.IsDead, f.Team, f.Assailant != null && (f.Behavior is null || f.Engaged),
                f.Body is { } body ? GroundVector.FromRaw(body.X, body.Z) : (GroundVector?)null, f.Body is { } b ? Fixed.FromRaw(b.Radius) : (Fixed?)null);
        }

        /// <summary>
        /// V2.97 : compteurs du combattant <paramref name="id"/> au début du tick courant, les mêmes que <see cref="CombatantView.Counters"/>,
        /// sans fabriquer la vue (relevé des retours à chaque tick).
        /// </summary>
        public CombatantCounters CountersOf(string id)
        {
            if (!_byId.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out Fighter? f))
                throw new ArgumentException($"Combattant inconnu : {id}.", nameof(id));
            return Counters(f);
        }

        private static CombatantCounters Counters(Fighter f) => new CombatantCounters
        {
            DamageDealt = f.Result.DamageDealt,
            DamageTaken = f.Result.DamageTaken,
            DamageAbsorbed = f.Result.DamageAbsorbed,
            DamageMitigated = f.Result.DamageMitigated,
            Hits = f.Result.Hits,
            CriticalHits = f.Result.CriticalHits,
            SkillsCast = f.Result.SkillsCast,
            UltimatesCast = f.Result.UltimatesCast,
            CommandsRejected = f.Result.CommandsRejected,
            Blocks = f.Result.Blocks,
            PerfectParries = f.Result.PerfectParries,
            FailedParries = f.Result.FailedParries,
            GuardBreaks = f.Result.GuardBreaks,
        };

        /// <summary>V2.97 : un état actif de <paramref name="f"/> bloque-t-il <paramref name="action"/> au tick <paramref name="tick"/> ?</summary>
        private static bool Blocked(Fighter f, StatusBlocks action, long tick)
        {
            foreach (StatusInstance s in f.Statuses.Values)
                if ((s.Definition.Blocks & action) != 0 && s.UntilTick > tick) return true;
            return false;
        }

        /// <summary>V2.97 : états actifs de <paramref name="f"/> au tick <paramref name="tick"/>, sans double, dans l'ordre ordinal.</summary>
        private static string[] ActiveStates(Fighter f, long tick)
        {
            List<string>? states = null;
            foreach (StatusInstance s in f.Statuses.Values)
                if (s.UntilTick > tick && !(states ??= new List<string>()).Contains(s.State)) states.Add(s.State);
            if (states is null) return Array.Empty<string>();
            states.Sort(StringComparer.Ordinal);
            return states.ToArray();
        }

        /// <summary>Vue en lecture seule d'un combattant au début du tick courant (sous-lot 8.6).</summary>
        public CombatantView View(string id)
        {
            if (!_byId.TryGetValue(id ?? throw new ArgumentNullException(nameof(id)), out Fighter? f))
                throw new ArgumentException($"Combattant inconnu : {id}.", nameof(id));
            long tick = CurrentTick;
            var view = new CombatantView
            {
                Id = f.Id,
                Team = f.Team,
                Kind = f.Character != null ? CombatantKind.Character : f.Assailant != null ? CombatantKind.Assailant : CombatantKind.Dummy,
                IsDead = f.IsDead,
                HurtByCharacter = f.HurtByCharacter,   // sous-lot V2.4
                Noticed = f.Noticed,
                IsPresent = !f.Absent,
                ArrivalTick = f.Setup.ArrivalMs is long arrivalMs ? arrivalMs / _tickMs : (long?)null,
                HasLeft = f.Presence == Presence.Left,
                ArrivedTick = f.ArrivedTick,
                Health = f.Health,
                MaxHealth = f.MaxHealth,
                States = ActiveStates(f, tick),
                Counters = Counters(f),
            };
            if (f.Character != null)
            {
                view.Character = f.Character;
                view.Rules = f.Rules;
                view.Gear = f.Gear;   // sous-lot V1.8d
                view.Endurance = f.Endurance;
                view.MaxEndurance = f.MaxEndurance;
                view.Resonance = f.Resonance;
                view.RampartCharges = f.RampartCharges;
                view.Guarding = f.Guarding;
                view.ParryOpen = f.ParryOpen && f.ParryEndTick > tick;
                view.ParryRecoveryUntilTick = f.ParryRecoveryUntilTick;
                view.GlobalCooldownReadyTick = f.GlobalCooldownReadyTick;
                view.CooldownReadyTicks = new Dictionary<string, long>(f.CooldownReadyTick, StringComparer.Ordinal);
                view.ConsumableCharges = new Dictionary<string, int>(f.ConsumableCharges, StringComparer.Ordinal);   // sous-lot 12.6
                view.ConsumableReadyTick = f.ConsumableReadyTick;
                // Revue Codex de la PR #32 (16e tour) : un absent (attendu, refusé, parti) ou un mort n'agit pas, comme pour CanMove.
                view.CanCast = !f.Out && !Blocked(f, StatusBlocks.Skills, tick);
                view.CanGuard = !f.Out && !Blocked(f, StatusBlocks.Guard, tick);
                view.CanParry = !f.Out && !Blocked(f, StatusBlocks.Parry, tick);
                if (f.DodgeStartTick is long dodged)   // esquive
                {
                    view.DodgeReadyTick = DodgeReadyTick(f);
                    view.InvulnerableUntilTick = checked(dodged + DodgeInvulnerableTicks);
                    view.DodgeEndTick = checked(dodged + DodgeDurationTicks);
                }
                view.CanDodge = !f.Out && _spatial && !Blocked(f, StatusBlocks.Movement, tick);
                view.DodgeAvailable = view.CanDodge && tick >= DodgeReadyTick(f) && f.Endurance >= _rules.DodgeEnduranceCost;
                view.Mounted = f.Mounted;   // sous-lot V2.28d (2)
                view.Comforted = f.Comforted;   // sous-lot F7
                view.Snowbound = f.Snowbound;   // sous-lot V2.44.2
                view.RestedTick = f.RestedTick;   // V3.16
                view.MountSpeed = f.Character?.Mount?.Speed;
                if (f.Mounted) view.CanCast = view.CanGuard = view.CanParry = view.CanDodge = view.DodgeAvailable = false;
            }
            if (f.Body is { } body)
            {
                view.Position = GroundVector.FromRaw(body.X, body.Z);
                view.Facing = GroundVector.FromRaw(body.FacingX, body.FacingZ);
                view.Radius = Fixed.FromRaw(body.Radius);
                view.MoveDirection = body.Moving ? GroundVector.FromRaw(body.DirectionX, body.DirectionZ) : (GroundVector?)null;
                view.MoveBackward = body.Moving && body.Backward;
                // Un mannequin ne marche pas ; revue Codex de la PR #33 (16e tour) : un ennemi à comportement non plus sur commande (move et stop
                // lui sont refusés : il marche seul).
                view.CanMove = !f.Out && (f.Character != null || f.Assailant != null) && f.Behavior is null && !Blocked(f, StatusBlocks.Movement, tick);
                view.MovementBlocked = !f.Out && Blocked(f, StatusBlocks.Movement, tick);   // V3.14
                view.SelectedTarget = body.Selected?.Id;
            }
            if (f.Assailant is { } assailant)
            {
                view.Assailant = assailant;
                view.NextAttackTick = f.NextAttackTick;
                view.NextAttack = assailant.Attacks[f.NextAttack];
                view.CurrentTarget = ViewTarget(f, tick);
                view.Engaged = f.Behavior is null || f.Engaged;
                view.Flees = f.Behavior?.Flee == true;
                view.Wander = WanderState(f, tick);   // sous-lot V2.4.1
                view.AttacksBlocked = Blocked(f, StatusBlocks.AssailantAttacks, tick);
            }
            if (f.Companion is { } companion)   // compagnons
            {
                view.CompanionOwner = companion.Owner.Id;
                view.CompanionOrder = companion.Order;
                view.CompanionOrderTarget = companion.OrderTarget?.Id;
                view.CompanionBond = companion.Bond;
                view.DuoReadyTick = companion.DuoReadyTick > tick ? companion.DuoReadyTick : 0;
                view.DuoAvailable = companion.Setup.Duo != null && companion.Bond >= CompanionSetup.DuoCost && tick >= companion.DuoReadyTick && !f.Out
                    && !companion.Owner.Out && BlockReason(f, StatusBlocks.AssailantAttacks) is null && BlockReason(companion.Owner, StatusBlocks.Skills) is null
                    && tick >= companion.Owner.GlobalCooldownReadyTick;
            }
            return view;
        }

        /// <summary>
        /// Cible des attaques à cible unique vue au début du tick (<see cref="SingleTarget"/> après les expirations du tick) : la source de
        /// la provocation active la plus récente, sinon la cible du scénario (null si l'assaillant n'a que des attaques de zone).
        /// </summary>
        private string? ViewTarget(Fighter assailant, long tick)
        {
            StatusInstance? taunt = null;
            foreach (StatusInstance status in assailant.Statuses.Values)
                if (status.Definition.IsTaunt && status.UntilTick > tick && (taunt is null || status.AppliedSeq > taunt.AppliedSeq)) taunt = status;
            if (taunt?.Source is { } source) return source;
            // Revue Codex de la PR #169 : la cible d'un compagnon suit son ordre, comme en combat (aucune sous « revenir »).
            if (assailant.Companion != null) return CompanionTarget(assailant)?.Id;
            AssailantSetup setup = assailant.Assailant!;
            // Sous-lot 11.5 : cible de scénario là et vivante, sinon l'ennemi le plus proche.
            if (setup.Behavior is null || (setup.Target != null && !_byId[setup.Target].Out)) return setup.Target;
            return Nearest(assailant)?.Id;
        }

        /// <summary>
        /// Sous-lot 8.6 : soumet une commande pour le tick courant, avant qu'il soit simulé (pilote de mesure). Elle est traitée exactement
        /// comme une commande du scénario de même rang : son numéro suit ceux du scénario puis des commandes déjà soumises, si bien qu'un
        /// combat rejoué avec le scénario complété de <see cref="SubmittedCommands"/> est identique. Mêmes plafonds d'admission que le
        /// scénario (commandes au total, par acteur et par tick, capacité de la file, événements initiaux du scénario complété) ; l'acteur
        /// et la cible doivent exister ; sous-lot 11.4a, un déplacement n'est admis que dans un combat positionné, avec une direction valide. Un
        /// refus ne modifie rien. Le majorant prudent de la file (correctif 7.2) n'est vérifié qu'au rejeu
        /// du scénario complété (<c>PilotedCombat</c>), qui refuse alors le combat entier.
        /// </summary>
        public void Submit(CombatCommand command) => SubmitAll(new[] { command ?? throw new ArgumentNullException(nameof(command)) });

        /// <summary>
        /// Sous-lot 9.2 (revue Codex de la PR #13) : soumet un groupe de commandes du tick courant, tout ou rien. Chacune est contrôlée
        /// comme par <see cref="Submit"/>, en comptant les précédentes du groupe ; si l'une est refusée, aucune n'est admise et rien ne
        /// change (par exemple quitter la garde pour lancer une compétence : la garde n'est pas quittée si le lancer ne peut pas l'être).
        /// </summary>
        public void SubmitAll(IReadOnlyList<CombatCommand> commands)
        {
            if (commands is null) throw new ArgumentNullException(nameof(commands));
            if (IsFinished) throw new InvalidOperationException("Combat terminé : plus aucune commande.");
            // Revue Codex de la PR #33 : calculé ici, retenu seulement si le groupe est admis (un refus ne change rien, instantané compris).
            long initialEvents = _initialEvents >= 0 ? _initialEvents : _setup.InitialEventCount();
            var groupPerActor = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < commands.Count; i++)
            {
                CombatCommand command = commands[i] ?? throw new ArgumentNullException(nameof(commands));
                if (!_byId.ContainsKey(command.Actor)) throw new ArgumentException($"Acteur inconnu : {command.Actor}.", nameof(commands));
                if (command.Target != null && !_byId.ContainsKey(command.Target)) throw new ArgumentException($"Cible inconnue : {command.Target}.", nameof(commands));
                if (command.AtMs % _tickMs != 0 || command.AtMs / _tickMs != CurrentTick)
                    throw new ArgumentException($"Commande à {command.AtMs} ms : seul le tick courant ({CurrentTick}) est admis.", nameof(commands));
                // Revue Codex de la PR #28 : mêmes contrôles de forme qu'une commande du scénario (CombatSetup.Validate), pour que le moteur
                // n'exécute jamais une commande que le scénario complété refuserait : action connue ; déplacement seulement dans un combat
                // positionné, avec une direction valide ; une direction seulement pour un déplacement.
                if (!Enum.IsDefined(typeof(CombatAction), command.Action))
                    throw new ArgumentException("Action inconnue.", nameof(commands));
                if ((command.Action == CombatAction.Move || command.Action == CombatAction.Stop) && _setup.Space is null)
                    throw new ArgumentException("Déplacement dans un combat sans espace (bloc space absent).", nameof(commands));
                // Revue Codex de la PR #33 : un ennemi qui a un comportement se déplace seul ; le scénario complété refuserait sa marche
                // pilotée (et l'intention autonome l'écraserait dans la même phase).
                if ((command.Action == CombatAction.Move || command.Action == CombatAction.Stop) && _byId[command.Actor].Behavior != null)
                    throw new ArgumentException("Un ennemi qui a un comportement se déplace seul (pas de move ni de stop).", nameof(commands));
                // Sous-lot 11.4c : sélection seulement dans un combat positionné ; une cible seulement pour une compétence ou une sélection.
                if (command.Action == CombatAction.Select && _setup.Space is null)
                    throw new ArgumentException("Sélection de cible dans un combat sans espace (bloc space absent).", nameof(commands));
                if (command.Target != null && command.Action != CombatAction.UseSkill && command.Action != CombatAction.Select
                    && command.Action != CombatAction.Order && command.Action != CombatAction.Duo)
                    throw new ArgumentException("Une garde, une parade ou un déplacement n'a pas de cible.", nameof(commands));
                // Compagnons : ordre et attaque à deux, mêmes contrôles que CombatSetup.Validate (le scénario complété reste valide).
                if (CombatSetup.CheckCompanionCommand(command, id => _byId.TryGetValue(id, out Fighter? known) ? known.Setup : null, _setup.Space != null)
                    is { Count: > 0 } companionProblems)
                    throw new ArgumentException($"Commande de compagnon refusée : {companionProblems[0].Message}", nameof(commands));
                if (command.Action == CombatAction.Dodge)
                {
                    // Esquive : mêmes contrôles que CombatSetup.Validate (le scénario complété reste valide).
                    if (command.Direction is { } dodgeDirection && !SpaceLimits.IsDirection(dodgeDirection))
                        throw new ArgumentException("Direction d'esquive : composantes dans [−1, 1], non toutes deux nulles.", nameof(commands));
                    if (_setup.Space is null) throw new ArgumentException("Esquive dans un combat sans espace (bloc space absent).", nameof(commands));
                    if (_byId[command.Actor].Character is null) throw new ArgumentException($"Esquive de « {command.Actor} », qui n'est pas un personnage.", nameof(commands));
                }
                else if (command.Action == CombatAction.Mount || command.Action == CombatAction.Dismount)
                {
                    // Sous-lot V2.28d (2) : mêmes contrôles que CombatSetup.Validate.
                    if (command.Direction != null) throw new ArgumentException("Seul un déplacement (move) ou une esquive (dodge) a une direction.", nameof(commands));
                    if (_setup.Space is null) throw new ArgumentException("Monture dans un combat sans espace (bloc space absent).", nameof(commands));
                    if (_byId[command.Actor].Character?.Mount is null) throw new ArgumentException($"« {command.Actor} » n'a pas de monture.", nameof(commands));
                }
                else if (command.Action == CombatAction.Comfort || command.Action == CombatAction.ComfortEnd)
                {
                    // Sous-lot F7 : mêmes contrôles que CombatSetup.Validate.
                    if (command.Direction != null) throw new ArgumentException("Seul un déplacement (move) ou une esquive (dodge) a une direction.", nameof(commands));
                    if (_setup.Space is null) throw new ArgumentException("Réconfort dans un combat sans espace (bloc space absent).", nameof(commands));
                    if (_byId[command.Actor].Character is null) throw new ArgumentException($"Réconfort de « {command.Actor} », qui n'est pas un personnage.", nameof(commands));
                }
                else if (command.Action == CombatAction.Snow || command.Action == CombatAction.SnowEnd)
                {
                    // Sous-lot V2.44.2 : mêmes contrôles que CombatSetup.Validate.
                    if (command.Direction != null) throw new ArgumentException("Seul un déplacement (move) ou une esquive (dodge) a une direction.", nameof(commands));
                    if (_setup.Space is null) throw new ArgumentException("Neige dans un combat sans espace (bloc space absent).", nameof(commands));
                    if (_byId[command.Actor].Character is null) throw new ArgumentException($"Neige pour « {command.Actor} », qui n'est pas un personnage.", nameof(commands));
                }
                else if (command.Action == CombatAction.Rest || command.Action == CombatAction.RestEnd)
                {
                    // V3.16 : mêmes contrôles que CombatSetup.Validate.
                    if (command.Direction != null) throw new ArgumentException("Seul un déplacement (move) ou une esquive (dodge) a une direction.", nameof(commands));
                    if (_setup.Space is null) throw new ArgumentException("Repos dans un combat sans espace (bloc space absent).", nameof(commands));
                    if (_byId[command.Actor].Character is null) throw new ArgumentException($"Repos de « {command.Actor} », qui n'est pas un personnage.", nameof(commands));
                }
                else if (command.Action == CombatAction.Move ? command.Direction is not { } direction || !SpaceLimits.IsDirection(direction) : command.Direction != null)
                    throw new ArgumentException(command.Action == CombatAction.Move
                        ? "Direction de déplacement : composantes dans [−1, 1], non toutes deux nulles."
                        : "Seul un déplacement (move) ou une esquive (dodge) a une direction.", nameof(commands));
                // Revue Codex de la PR #47 : même contrôle de l'objet d'un soin que CombatSetup.Validate, pour que le scénario complété reste
                // valide (rejeu, restauration) : un soin nomme un objet de soin emporté par son personnage ; seule cette commande nomme un objet.
                if (command.Action == CombatAction.Consume)
                {
                    if (command.Item is null) throw new ArgumentException("Soin (consume) sans objet.", nameof(commands));
                    if (!(_byId[command.Actor].Setup is CharacterSetup carrier && carrier.Consumables.Any(c => c.Id == command.Item)))
                        throw new ArgumentException($"Objet de soin « {command.Item} » absent de ce que « {command.Actor} » emporte.", nameof(commands));
                }
                else if (command.Item != null) throw new ArgumentException("Seul un soin (consume) nomme un objet.", nameof(commands));
                // Sous-lot V1.8d : un bonus modifié porte un bonus bien formé, pour un personnage ; seule cette commande en porte un. Le
                // précontrôle numérique du combat complété est vérifié plus bas, pour le groupe entier.
                if (command.Action == CombatAction.Gear)
                {
                    if (command.Gear is not { } gear) throw new ArgumentException("Bonus modifié (gear) sans bonus.", nameof(commands));
                    for (int k = 0; k < Domain.Stats.GearBonus.Fields.Count; k++)
                        if (gear[k] < 0 || gear[k] > Domain.Stats.GearBonus.MaxValue)
                            throw new ArgumentException($"Bonus modifié : {Domain.Stats.GearBonus.Fields[k]} {gear[k]} hors de [0, {Domain.Stats.GearBonus.MaxValue}].", nameof(commands));
                    if (_byId[command.Actor].Character is null)
                        throw new ArgumentException($"Bonus modifié de « {command.Actor} », qui n'est pas un personnage.", nameof(commands));
                }
                else if (command.Gear != null) throw new ArgumentException("Seul un bonus modifié (gear) porte un bonus d'équipement.", nameof(commands));
                int earlier = groupPerActor.TryGetValue(command.Actor, out int g) ? g : 0;
                int already = _commandsPerActorTick.TryGetValue((command.Actor, CurrentTick), out int n) ? n : 0;
                if (checked(already + earlier) >= _rules.MaxCommandsPerActorPerTick)
                    throw new InvalidOperationException($"Plus de {_rules.MaxCommandsPerActorPerTick} commandes de « {command.Actor} » au tick {CurrentTick}.");
                if (checked(_commandCount + i) >= _rules.MaxCommands)
                    throw new InvalidOperationException($"Plus de {_rules.MaxCommands} commandes (combat.limits.maxCommands).");
                // Revue Codex de la PR #10 : capacité de la file contrôlée avant toute modification. La file ne dépasse jamais sa capacité,
                // et le scénario complété garde un nombre d'événements initiaux admissible (une entrée par commande, comme à la construction).
                // Sous-lot 11.4d : le combat complété compte aussi une entrée par arrivée (Join).
                if (checked(_queue.Count + i) >= _rules.MaxPendingEvents || checked(initialEvents + _joined.Count + _submitted.Count + i + 1) > _rules.MaxPendingEvents)
                    throw new InvalidOperationException($"File pleine : capacité {_rules.MaxPendingEvents} (combat.limits.maxPendingEvents).");
                groupPerActor[command.Actor] = earlier + 1;
            }
            // Sous-lot V1.8d : un bonus modifié change les statistiques en cours de combat : le combat complété du groupe doit passer la
            // validation entière (précontrôle numérique sur l'enveloppe des bonus compris), comme une arrivée (Join) ; sinon rien ne change.
            if (commands.Any(c => c.Action == CombatAction.Gear))
            {
                IReadOnlyList<Domain.RuleViolation> violations = _setup.Completed(_joined, _submitted.Concat(commands)).Validate();
                if (violations.Count > 0)
                    throw new ArgumentException($"Bonus modifié refusé : {string.Join(" ; ", violations.Take(3).Select(v => $"{string.Join(", ", v.Fields)} : {v.Message}"))}", nameof(commands));
            }
            _initialEvents = initialEvents;
            foreach (CombatCommand command in commands)
            {
                CountSubmitted(command);
                // Hors traitement, comme les commandes du scénario mises en file à la construction : aucun budget du tick n'est consommé.
                _queue.Enqueue(CurrentTick, PhaseOf(command), new CommandItem { Index = _setup.Commands.Count + _submitted.Count, Command = command });
                if (_queue.Count > _peakPending) _peakPending = _queue.Count;
                _submitted.Add(command);
            }
        }
    }
}
