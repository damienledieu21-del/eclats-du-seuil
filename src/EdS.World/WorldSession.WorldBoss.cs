using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.WorldBosses;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>Grand Solitaire (2e partie) : ce qui vient d'arriver à un boss du monde pendant un pas de la partie.</summary>
    public enum WorldBossNoticeKind
    {
        /// <summary>Les signes commencent (sol, puis ciel, puis animaux) : il arrive dans <see cref="WorldBossDefinition.SignsMs"/>.</summary>
        Signs = 0,

        /// <summary>Il est apparu physiquement (le compte à rebours commence).</summary>
        Appeared = 1,

        /// <summary>Sa cible villageoise est annoncée.</summary>
        TargetAnnounced = 2,

        /// <summary>Le compte à rebours est fini : assaut, il marche vers sa cible.</summary>
        Assault = 3,

        /// <summary>Un objectif de sa cible est détruit.</summary>
        ObjectiveDestroyed = 4,

        /// <summary>Les joueurs l'ont vaincu.</summary>
        Defeated = 5,

        /// <summary>Il a réussi son assaut (mémoire du vainqueur : il reviendra enragé).</summary>
        Victorious = 6,

        /// <summary>Il est reparti (après sa victoire) : l'occurrence est finie.</summary>
        Gone = 7,

        /// <summary>Le butin de la victoire est donné au personnage.</summary>
        Rewarded = 8,

        /// <summary>Sa forme entre dans le moteur : le combat commence (ou reprend), dans la phase du moment.</summary>
        Engaged = 9,

        /// <summary>Changement de phase : la forme de la phase suivante prend la place de la précédente, avec la vie restante.</summary>
        PhaseChanged = 10,

        /// <summary>Il se dégage du combat (personnage loin, absent ou vaincu ; assaut) et reprend sa marche.</summary>
        Disengaged = 11,

        /// <summary>V3.23 : un point faible s'ouvre après l'attaque qui le découvre (<see cref="WorldBossNotice.Items"/> : son identifiant).</summary>
        WeakPointOpened = 12,

        /// <summary>V3.23 : coup porté au point faible ouvert, du bon côté (<see cref="WorldBossNotice.Items"/> : identifiant, dégâts en plus).</summary>
        WeakPointHit = 13,

        /// <summary>
        /// V3.23.5 (essai en jeu du 14 décembre 2026 : « aucun avis visible pendant les signes ») : le signe d'arrivée change pendant les
        /// signes (le ciel se refroidit, puis les animaux quittent la route ; <see cref="WorldBossNotice.Items"/> : « sky » ou « animals »).
        /// Le premier signe (la terre) est dit par <see cref="Signs"/>, qui porte « ground » (ou le signe du moment, pour une occurrence
        /// trouvée en cours de signes).
        /// </summary>
        SignChanged = 14,

        /// <summary>
        /// V3.23.12 (décision de Damien du 15 décembre 2026) : vaincu, mais le personnage ne l'a pas assez frappé lui-même : aucun butin
        /// (<see cref="WorldBossNotice.Items"/> : sa part en %, la part demandée en %).
        /// </summary>
        NotEarned = 15,
    }

    public sealed class WorldBossNotice
    {
        public WorldBossNoticeKind Kind { get; }
        public string Boss { get; }
        public long Window { get; }

        /// <summary>Objets donnés (<see cref="WorldBossNoticeKind.Rewarded"/>), vide sinon.</summary>
        public IReadOnlyList<string> Items { get; }

        internal WorldBossNotice(WorldBossNoticeKind kind, string boss, long window, IReadOnlyList<string>? items = null)
        {
            Kind = kind;
            Boss = boss;
            Window = window;
            Items = items ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Grand Solitaire (2e partie, décisions de Damien du 15 novembre 2026) : les boss du monde dans la partie solo. Le temps serveur est
    /// celui que fournit l'hôte ou le serveur (<see cref="SetCivilTime"/>, projeté par les ticks du monde depuis), jamais une horloge lue par
    /// le cœur ; sans date fournie, aucun boss du monde (option prudente). Fenêtres de 6 h, une chance sur deux (données) ; mode solo : sa vie
    /// compte pour un seul joueur tant que le monde n'est pas partagé ; mémoire du vainqueur dans une ligne du registre des événements de la
    /// sauvegarde (aucun format ne change) ; butin de la victoire (trophée et apparence à la première, en attendant la quête de l'apparence),
    /// dû et redonné au pas suivant si le sac est plein.
    /// </summary>
    public sealed partial class WorldSession
    {
        private WorldBossBook? _worldBosses;
        private WorldBossEvent?[] _worldBossEvents = Array.Empty<WorldBossEvent?>();
        private IReadOnlyList<WorldBossNotice> _worldBossNotices = Array.Empty<WorldBossNotice>();

        /// <summary>Forme de chaque boss dans le moteur : identité, session, vie lue au dernier pas, phase jouée ; null hors combat.</summary>
        private sealed class BossFormSlot
        {
            public string Id = "";
            public Zone Session = null!;
            public long Health;
            public int Phase;

            /// <summary>Changement de phase en cours : l'ancienne forme part à ce tick, la suivante arrive au pas suivant à cette place.</summary>
            public CombatantPlacement? Swap;

            /// <summary>V3.23 : forme entrée pendant l'assaut (elle suit sa route d'assaut dans le moteur).</summary>
            public bool Assault;

            /// <summary>V3.23 : points faibles : dernier tick d'effet de l'attaque qui les découvre (annonce vue), fin de leur ouverture.</summary>
            public readonly Dictionary<string, long> WeakDue = new Dictionary<string, long>(StringComparer.Ordinal);
            public readonly Dictionary<string, long> WeakUntil = new Dictionary<string, long>(StringComparer.Ordinal);

            /// <summary>V3.23 : dégâts infligés par le personnage lus au dernier pas (pour le bonus d'un point faible).</summary>
        }

        private BossFormSlot?[] _worldBossForms = Array.Empty<BossFormSlot?>();

        // V3.23.12 : tick du monde du dernier coup porté au boss par le personnage lui-même (−1 : aucun) ; points faibles déjà dits
        // (« boss/fenêtre/point »), pour ne pas redire une ouverture à un personnage qui ne frappe pas. Relecture indépendante de la PR #384 :
        // bornés à la venue en cours de chaque boss (vidés à sa fin et au début de la suivante) : au plus boss × points faibles.
        private long _worldBossHeroHitTick = -1;
        private readonly HashSet<string> _worldBossWeakSaid = new HashSet<string>(StringComparer.Ordinal);

        private void ForgetWeakSaid(string boss) => _worldBossWeakSaid.RemoveWhere(k => k.StartsWith(boss + "/", StringComparison.Ordinal));

        /// <summary>Pour les essais : points faibles déjà dits (bornés à la venue en cours).</summary>
        internal int WeakSaidCountForTest => _worldBossWeakSaid.Count;

        /// <summary>V3.23.12 : délai (ticks du monde, 15 s) pendant lequel un personnage qui a frappé le boss est « au combat » pour les avis.</summary>
        private bool HeroFoughtRecently => _worldBossHeroHitTick >= 0 && checked(Zone.WorldTick - _worldBossHeroHitTick) * Zone.Clock.TickMilliseconds <= 15_000;

        /// <summary>
        /// V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer ») : le personnage a-t-il frappé lui-même le boss
        /// <paramref name="boss"/> pendant son occurrence en cours ? Tant que non, ses compagnons attendent au point de repli (aucun ne le
        /// combat, même attaqué : un héros absent ne gagne jamais).
        /// </summary>
        /// <summary>
        /// Pour les essais d'avant la V3.23.12 (un compagnon au combat, l'autre au repli) : le personnage porte lui-même <paramref name="amount"/>
        /// au boss engagé (la vie de l'événement, pas celle de la forme), comme son premier coup.
        /// </summary>
        internal void HeroStrikeForTest(string boss, long amount = 1)
        {
            WorldBossEvent e = _worldBossEvents[WorldBossIndex(boss)] ?? throw new InvalidOperationException("Aucune occurrence.");
            e.Damage(CombatantId, amount, amount);
        }

        public bool HeroStruckWorldBoss(string boss) => _worldBossEvents[WorldBossIndex(boss)] is WorldBossEvent e && e.OwnDamage(CombatantId) > 0;

        // Revue Codex de la PR #178 (2e tour) : formes oubliées dont l'arrivée était encore en attente (un départ ne se soumet qu'à un
        // combattant présent) ; elles quittent leur session dès qu'elles y sont arrivées. Au plus une par entrée de forme (bornée).
        private readonly List<(Zone Session, string Id)> _worldBossDoomed = new List<(Zone Session, string Id)>();

        /// <summary>Retire la forme <paramref name="id"/> de <paramref name="session"/> : départ si elle est là, plus tard si son arrivée est en attente.</summary>
        private void Dismiss(Zone session, string id)
        {
            if (session.IsOver) return;
            CombatantView v = session.Engine.View(id);
            if (v.IsPresent && !v.IsDead) session.Leave(id);
            else if (!v.IsPresent && !v.IsDead && !v.HasLeft && _worldBossDoomed.Count < checked(MaxWorldBossJoins * 4)) _worldBossDoomed.Add((session, id));
        }

        /// <summary>Fait partir les formes oubliées arrivées depuis ; oublie celles dont la session est finie, mortes ou parties.</summary>
        private void DismissDoomed()
        {
            for (int k = _worldBossDoomed.Count - 1; k >= 0; k--)
            {
                (Zone session, string id) = _worldBossDoomed[k];
                if (session.IsOver) { _worldBossDoomed.RemoveAt(k); continue; }
                CombatantView v = session.Engine.View(id);
                if (v.IsDead || v.HasLeft) _worldBossDoomed.RemoveAt(k);
                else if (v.IsPresent) { session.Leave(id); _worldBossDoomed.RemoveAt(k); }
                else if (!(v.ArrivalTick is long due) || due < session.Engine.CurrentTick) _worldBossDoomed.RemoveAt(k);   // arrivée refusée : rien à retirer
            }
        }
        private bool[] _worldBossUnsaved = Array.Empty<bool>();

        /// <summary>
        /// Relecture indépendante de la PR #178 : entrées de formes de boss du monde au plus par session de zone (engagement, changement de
        /// phase) : chaque entrée prend une identité de combattant à la session, bornée par le moteur ; au-delà, le boss ne s'y engage plus
        /// (il le fera dans la session suivante). Il ne s'engage pas non plus s'il ne reste pas assez d'identités pour les places réservées
        /// (chefs, événements) et la réserve des quêtes.
        /// </summary>
        public const int MaxWorldBossJoins = 16;

        private Zone? _worldBossJoinZone;
        private int _worldBossJoinCount;

        /// <summary>Pour les essais : entrées de formes déjà faites dans la session du personnage.</summary>
        internal void SetWorldBossJoinsForTest(int joins)
        {
            _worldBossJoinZone = Zone;
            _worldBossJoinCount = joins;
        }
        /// <summary>Pour les essais : la partie passe dans une autre session alors que l'ancienne reste ouverte (passage de secteur sur l'hôte).</summary>
        internal void PassToForTest(Zone other)
        {
            Zone = other;
            _heldForTest = true;   // l'hôte garde le personnage dans l'ancien secteur : la partie ne l'y suit plus
        }

        private bool _heldForTest;

        /// <summary>Pour les essais (revue Codex de la PR #370) : ouvre tous les points faibles de la forme du boss pendant <paramref name="ticks"/> ticks.</summary>
        internal void OpenWeakPointsForTest(string boss, long ticks)
        {
            BossFormSlot f = _worldBossForms[WorldBossIndex(boss)] ?? throw new InvalidOperationException("Aucune forme.");
            foreach (WorldBossWeakPoint w in _worldBossEvents[WorldBossIndex(boss)]!.Boss.WeakPoints)
                f.WeakUntil[w.Id] = checked(f.Session.Engine.CurrentTick + ticks);
        }

        /// <summary>Pour les essais : points faibles encore ouverts de la forme du boss.</summary>
        internal IReadOnlyList<string> OpenWeakPointsForTest(string boss) =>
            _worldBossForms[WorldBossIndex(boss)] is BossFormSlot f ? f.WeakUntil.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList() : (IReadOnlyList<string>)Array.Empty<string>();

        private readonly HashSet<string> _worldBossFormIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Distance du personnage au boss sous laquelle sa forme entre dans le moteur (celle du point d'émergence, 30 m).</summary>
        public static Fixed EngageDistance(WorldBossDefinition boss) => boss.Clearance;

        /// <summary>Distance au-delà de laquelle il se dégage (le double).</summary>
        public static Fixed LeashDistance(WorldBossDefinition boss) => Fixed.FromRaw(checked(boss.Clearance.Raw * 2));

        /// <summary>Le combattant est une forme d'un boss du monde (ni expérience ni butin de créature à sa mort : son butin est celui de l'événement).</summary>
        public bool IsWorldBossForm(string combatant) => _worldBossFormIds.Contains(combatant);

        /// <summary>Identité de la forme du boss <paramref name="boss"/> dans le moteur, ou null hors combat.</summary>
        public string? WorldBossForm(string boss) => _worldBossForms[WorldBossIndex(boss)]?.Id;

        /// <summary>
        /// Met en jeu les boss du monde de <paramref name="book"/> (validé contre la zone de cette partie : ses emplacements et ses cibles
        /// sont dans son aire). Une seule fois par partie.
        /// </summary>
        /// <exception cref="InvalidOperationException">Boss du monde déjà en jeu, ou partie sans définition de zone.</exception>
        public void UseWorldBosses(WorldBossBook book) => UseWorldBosses(book, null);

        /// <summary>
        /// Comme <see cref="UseWorldBosses(WorldBossBook)"/>, en reprenant les occurrences en cours <paramref name="carried"/> d'une session
        /// précédente de la même partie (<see cref="WorldBossEvents"/> : passage, porte, halte, même livre) : elles continuent telles quelles
        /// (vie, participation, place), dégagées du moteur (leur forme est restée dans l'ancienne session).
        /// </summary>
        /// <exception cref="ArgumentException">Occurrences d'un autre nombre de boss que le livre.</exception>
        public void UseWorldBosses(WorldBossBook book, IReadOnlyList<WorldBossEvent?>? carried)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (_worldBosses != null) throw new InvalidOperationException("Boss du monde déjà en jeu.");
            if (Definition is null) throw new InvalidOperationException("Partie sans définition de zone : aucun boss du monde.");
            if (carried != null && (carried.Count != book.Bosses.Count || carried.Where((e, k) => e != null && !ReferenceEquals(e.Boss, book.Bosses[k])).Any()))
                throw new ArgumentException("Occurrences d'un autre livre de boss du monde.", nameof(carried));
            _worldBosses = book;
            _worldBossEvents = new WorldBossEvent?[book.Bosses.Count];
            _worldBossForms = new BossFormSlot?[book.Bosses.Count];
            _worldBossUnsaved = new bool[book.Bosses.Count];
            for (int k = 0; carried != null && k < carried.Count; k++)
            {
                carried[k]?.Disengage();
                _worldBossEvents[k] = carried[k];
            }
            // V3.23 (sauvegarde v39) : première session de la partie : les occurrences en cours reprennent telles que sauvegardées (vie,
            // participation, place, chemin) ; une ligne qui ne s'accorde plus avec le livre est ignorée (rejouée depuis ses signes).
            for (int k = 0; carried is null && k < book.Bosses.Count; k++)
                if (_character.WorldBosses.Occurrences.FirstOrDefault(o => o.Boss == book.Bosses[k].Id) is SavedWorldBossOccurrence saved)
                    _worldBossEvents[k] = WorldBossSaves.FromSaved(book.Bosses[k], saved);
            KeepEarnedAppearance();
        }

        /// <summary>V3.23.27 : identifiant du Grand Solitaire, dont la quête de mémoire donne l'apparence.</summary>
        public const string GrandSolitaire = "grand_solitaire";

        /// <summary>
        /// V3.23.27 (compatibilité des sauvegardes, aucun format ne change) : une partie dont la première victoire sur le Grand Solitaire a été
        /// payée avant la V3.23.27 a reçu l'apparence avec le trophée (l'ancienne règle) : elle la garde, et la quête de mémoire ne s'ouvre pas
        /// pour elle (le fait <see cref="StoryValidator.GrandSolitaireAppearanceKeptFact"/>). Reconnue à sa ligne du registre : une victoire au
        /// moins, sans le fait de la première victoire de la nouvelle règle, et pas la première victoire dont le butin est encore dû (celle-là
        /// sera payée selon la nouvelle règle : trophée, puis la quête). Rien n'est retiré.
        /// </summary>
        private void KeepEarnedAppearance()
        {
            if (_worldBosses is null || Definition is null || !_worldBosses.Bosses.Any(b => b.Id == GrandSolitaire)) return;
            SavedEvent? entry = _character.Events.FirstOrDefault(x => x.Id == WorldBossKey(GrandSolitaire));
            // Butin dû de la première victoire (Won = 1) : payé selon la nouvelle règle. Butin dû d'une victoire suivante (Won >= 2) : la première,
            // payée avant, a donné l'apparence (relecture indépendante de la PR #400).
            if (entry is null || entry.Won < 1 || entry.Owed && entry.Won == 1 || KnowsWorldFact(StoryValidator.GrandSolitaireWonFact)) return;
            LearnWorldFact(StoryValidator.GrandSolitaireAppearanceKeptFact);
            LearnWorldFact(StoryValidator.GrandSolitaireWonFact);
        }

        private bool KnowsWorldFact(string fact) => Narrative?.Knows(fact) ?? (_character.Story.Facts.Contains(fact) || _pendingFacts.Contains(fact));

        /// <summary>V3.23.27 : le monde apprend un fait à l'histoire (en attente sans histoire, gardé par la sauvegarde), une seule fois.</summary>
        private void LearnWorldFact(string fact)
        {
            if (KnowsWorldFact(fact)) return;
            if (Narrative != null) Narrative.LearnQueued(fact);
            else _pendingFacts.Add(fact);
        }

        /// <summary>V3.23 (sauvegarde v39) : le personnage avec les occurrences en cours de cette session (inchangé sans boss du monde en jeu).</summary>
        private SavedCharacter WithWorldBossOccurrences(SavedCharacter character)
        {
            if (_worldBosses is null) return character;
            var occurrences = _worldBossEvents.Where(e => e != null).Select(e => WorldBossSaves.ToSaved(e!)).ToList();
            return character.WithWorldBosses(character.WorldBosses.WithOccurrences(occurrences));
        }

        /// <summary>Occurrences en cours de chaque boss (dans l'ordre du livre), à reprendre dans la session suivante de la partie.</summary>
        public IReadOnlyList<WorldBossEvent?> WorldBossEvents => _worldBossEvents;

        /// <summary>Boss du monde en jeu, ou null.</summary>
        public WorldBossBook? WorldBosses => _worldBosses;

        /// <summary>
        /// Temps serveur du moment (ms) : l'instant fourni par l'hôte, projeté par les ticks du monde depuis ; null sans date fournie.
        /// </summary>
        public long? ServerMs => CivilUtcSeconds is long utc
            ? checked(utc * 1000 + (Zone.WorldTick - (_serverUtc == utc ? _serverTick : Zone.WorldTick)) * Zone.Clock.TickMilliseconds)
            : (long?)null;

        // Instant fourni par l'hôte vu au dernier pas des boss du monde, et le tick du monde où il l'a été (ancre de la projection).
        private long? _serverUtc;
        private long _serverTick;

        /// <summary>Occurrence en cours du boss du monde <paramref name="boss"/> (des signes à son départ), ou null.</summary>
        /// <exception cref="ArgumentException">Boss inconnu.</exception>
        public WorldBossEvent? WorldBossNow(string boss)
        {
            WorldBossEvent? e = _worldBossEvents[WorldBossIndex(boss)];
            // Finie (vaincu ou reparti), elle reste gardée jusqu'à la fin de sa fenêtre (sans revenir), mais n'est plus en cours.
            return e != null && (e.Stage == WorldBossStage.Gone || e.Stage == WorldBossStage.Defeated) ? null : e;
        }

        /// <summary>Ce qui est arrivé aux boss du monde au dernier pas.</summary>
        public IReadOnlyList<WorldBossNotice> WorldBossNotices => _worldBossNotices;

        /// <summary>Clé de la ligne du registre des événements qui garde la mémoire du boss (« zone.…/worldboss.… »).</summary>
        public string WorldBossKey(string boss) => $"{Definition!.Id}/worldboss.{_worldBosses!.Bosses[WorldBossIndex(boss)].Id}";

        /// <summary>Mémoire du vainqueur du boss <paramref name="boss"/>, lue du registre (aucune : <see cref="WorldBossMemory.None"/>).</summary>
        public WorldBossMemory WorldBossMemoryOf(string boss)
        {
            string key = WorldBossKey(boss);
            return WorldBossMemory.FromEvent(_character.Events.FirstOrDefault(e => e.Id == key));
        }

        private int WorldBossIndex(string boss)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            if (_worldBosses is null) throw new ArgumentException("Aucun boss du monde en jeu.", nameof(boss));
            for (int i = 0; i < _worldBosses.Bosses.Count; i++) if (_worldBosses.Bosses[i].Id == boss) return i;
            throw new ArgumentException($"Boss du monde « {boss} » inconnu.", nameof(boss));
        }

        /// <summary>Places des joueurs (le personnage, s'il est là et vivant).</summary>
        private IReadOnlyList<GroundVector> WorldBossPlayers()
        {
            var me = Zone.Engine.View(CombatantId);
            return me.IsPresent && !me.IsDead && me.Position is GroundVector p ? new[] { p } : Array.Empty<GroundVector>();
        }

        /// <summary>Un pas des boss du monde (après les événements du monde). Ne lève pas pour une raison de jeu.</summary>
        private void StepWorldBosses()
        {
            if (CivilUtcSeconds is long utc && _serverUtc != utc)
            {
                _serverUtc = utc;
                _serverTick = Zone.WorldTick;
            }
            if (_worldBosses is null || !(ServerMs is long now))
            {
                _worldBossNotices = Array.Empty<WorldBossNotice>();
                return;
            }
            DismissDoomed();
            List<WorldBossNotice>? notices = null;
            IReadOnlyList<GroundVector>? players = null;
            for (int i = 0; i < _worldBosses.Bosses.Count; i++)
            {
                WorldBossDefinition b = _worldBosses.Bosses[i];
                string key = WorldBossKey(b.Id);
                SavedEvent? entry = _character.Events.FirstOrDefault(e => e.Id == key);
                WorldBossMemory memory = WorldBossMemory.FromEvent(entry);
                // Butin dû (sac plein à la victoire) : redonné dès qu'il y a la place.
                if (entry != null && entry.Owed) GiveWorldBossSpoils(b, key, entry, ref notices);
                WorldBossEvent? e = _worldBossEvents[i];
                if (e != null && e.Outcome != WorldBossOutcome.None && (e.Stage == WorldBossStage.Gone || e.Stage == WorldBossStage.Defeated))
                {
                    // Occurrence finie : son issue est réglée une seule fois (relecture indépendante de la PR #178 : un butin dû d'avant n'est
                    // jamais écrasé, le règlement attend qu'il soit donné) ; elle reste là, sans revenir, jusqu'à la fin de sa fenêtre, même si
                    // le registre plein n'a pas pu garder son issue.
                    if (memory.LastWindow < e.Window && !_worldBossUnsaved[i] && SettleWorldBoss(b, key, e, ref notices) == false) continue;
                    if (WorldBossSchedule.WindowOf(b, now) <= e.Window) continue;
                    _worldBossEvents[i] = null;   // sa fenêtre est passée : l'occurrence suivante peut venir dès ce pas
                    ForgetWeakSaid(b.Id);   // relecture indépendante de la PR #384 : points faibles dits, seulement pour la venue en cours
                    _worldBossUnsaved[i] = false;
                    e = null;
                    memory = WorldBossMemory.FromEvent(_character.Events.FirstOrDefault(x => x.Id == key));
                }
                if (e is null)
                {
                    long window = WorldBossSchedule.WindowOf(b, now);
                    if (memory.LastWindow >= window || !(WorldBossSchedule.InWindow(b, window) is WorldBossOccurrence occ)) continue;
                    if (now < occ.SignsStartMs || now >= checked(occ.SignsStartMs + WorldBossSchedule.LongestMs(b))) continue;
                    players ??= WorldBossPlayers();
                    ForgetWeakSaid(b.Id);
                    e = new WorldBossEvent(b, memory, occ, players, shared: false);
                    e.SetPlayers(1);
                    _worldBossEvents[i] = e;
                    (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.Signs, b.Id, e.Window, new[] { SignKey(e.Sign) }));
                }
                // Le temps serveur ne recule jamais pour l'événement : une horloge reculée par l'hôte le laisse en attente.
                if (now < e.NowMs) continue;
                WorldBossStage before = e.Stage;
                WorldBossSign signBefore = e.Sign;
                int destroyed = e.ObjectivesDestroyed;
                players ??= WorldBossPlayers();
                // Grand Solitaire, 2e partie : le combat dans le moteur d'abord (dégâts du tick, place de la forme), puis le temps serveur.
                FightWorldBoss(i, e, ref notices);
                e.Advance(now, players);
                // V3.23 : à l'assaut, une forme entrée avant (sans route) laisse la place à la forme qui suit sa route d'assaut, au pas suivant.
                if (e.Stage == WorldBossStage.Assault && _worldBossForms[i] is BossFormSlot early && !early.Assault && early.Swap is null)
                    ToAssault(i, e, early);
                else if (e.Stage > WorldBossStage.Assault && _worldBossForms[i] != null) Release(i, e, ref notices);
                // V3.23.5 : chaque nouveau signe d'arrivée (ciel, animaux) est dit, pas seulement le premier.
                if (e.Sign != WorldBossSign.None && e.Sign != signBefore)
                    (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.SignChanged, b.Id, e.Window, new[] { SignKey(e.Sign) }));
                Noticed(e, before, destroyed, ref notices);
                for (int k = destroyed; k < e.ObjectivesDestroyed && e.Target != null; k++)   // V3.23 : dégâts laissés au village, à réparer
                    _character = _character.WithWorldBosses(_character.WorldBosses.WithDamage(new SavedWorldBossDamage(b.Id, e.Target.Id, e.Target.Objectives[k].Id)));
                if ((e.Stage == WorldBossStage.Gone || e.Stage == WorldBossStage.Defeated) && _worldBossForms[i] != null) Release(i, e, ref notices);
                if (e.Outcome != WorldBossOutcome.None && memory.LastWindow < e.Window) SettleWorldBoss(b, key, e, ref notices);
            }
            _worldBossNotices = (IReadOnlyList<WorldBossNotice>?)notices ?? Array.Empty<WorldBossNotice>();
        }

        /// <summary>V3.23.5 : nom d'un signe d'arrivée dans les avis (« ground », « sky », « animals » ; vide hors des signes).</summary>
        public static string SignKey(WorldBossSign sign) => sign switch
        {
            WorldBossSign.Ground => "ground",
            WorldBossSign.Sky => "sky",
            WorldBossSign.Animals => "animals",
            _ => "",
        };

        /// <summary>
        /// Combat dans le moteur (boss à formes, schéma 2) : les dégâts que sa forme a reçus depuis le dernier pas comptent pour l'événement
        /// (participation du personnage) ; sa place suit la forme ; à un changement de phase, la forme suivante prend sa place avec la vie
        /// restante ; il se dégage si le personnage est loin, absent ou vaincu, ou si la session de la forme n'est plus celle du personnage ;
        /// il s'engage quand le personnage s'approche (avant l'assaut). Une arrivée refusée par le moteur (place prise) est retentée au pas suivant.
        /// </summary>
        private void FightWorldBoss(int i, WorldBossEvent e, ref List<WorldBossNotice>? notices)
        {
            WorldBossDefinition b = e.Boss;
            if (!b.Fightable) return;
            CombatantView me = Zone.Engine.View(CombatantId);
            bool heroHere = me.IsPresent && !me.IsDead && me.Position is GroundVector;
            if (_worldBossForms[i] is BossFormSlot f)
            {
                if (!ReferenceEquals(f.Session, Zone) || f.Session.IsOver)
                {
                    // Session remplacée ou finie (passage, renouvellement) : il reprend sa marche d'où il était. Revue Codex de la PR #178 :
                    // l'ancien secteur peut rester ouvert et simulé (SectorWorld.Step) ; la forme le quitte avant d'être oubliée.
                    _worldBossForms[i] = null;
                    if (f.Swap is null) Dismiss(f.Session, f.Id);
                    e.Disengage();
                    Add(ref notices, WorldBossNoticeKind.Disengaged, e);
                    return;
                }
                if (f.Swap is CombatantPlacement swap)
                {
                    // Revue Codex de la PR #178 (2e tour) : les dégâts reçus par l'ancienne forme pendant son départ comptent (un coup mortel
                    // compris) avant de décider de la suivante.
                    CombatantView gone = f.Session.Engine.View(f.Id);
                    // Relecture indépendante de la PR #384 : la part du personnage lui-même est bornée à ses propres coups du tick (un coup de
                    // compagnon pendant le départ compte dans sa participation, pas dans ses dégâts propres).
                    if (gone.Health is long last && last < f.Health && e.IsFightable)
                        e.Damage(CombatantId, f.Health - last, OwnShare(f.Session.Engine.DealtLastTick, f.Id, CombatantId, f.Health - last));
                    _worldBossForms[i] = null;
                    bool toAssault = f.Assault && f.Phase == e.Phase;
                    if (e.IsFightable && JoinForm(i, e, swap))
                    {
                        if (!e.Engaged) e.Engage();   // l'assaut l'avait dégagé : la forme qui suit sa route reprend le combat
                        if (!toAssault) Add(ref notices, WorldBossNoticeKind.PhaseChanged, e);
                    }
                    else { e.Disengage(); Add(ref notices, WorldBossNoticeKind.Disengaged, e); }
                    return;
                }
                CombatantView v = f.Session.Engine.View(f.Id);
                if (!v.IsPresent && !v.IsDead && !v.HasLeft)
                {
                    // Arrivée à venir, ou refusée par le moteur au moment d'arriver (place prise) : on attend, ou l'on se dégage et réessaie.
                    if (v.ArrivalTick is long due && due >= f.Session.Engine.CurrentTick) return;
                    _worldBossForms[i] = null;
                    e.Disengage();
                    Add(ref notices, WorldBossNoticeKind.Disengaged, e);
                    return;
                }
                long drop = v.Health is long hp && hp < f.Health ? f.Health - hp : 0;
                // Revue Codex de la PR #370 : la participation du personnage est ce que lui et ses compagnons ont infligé à cette forme pendant
                // le tick (relevé du moteur, source et cible) ; le reste de la vie perdue (autre joueur de la session, autre créature) blesse
                // l'événement sans être compté au personnage.
                if (drop > 0 && e.IsFightable)
                {
                    long mine = Math.Min(drop, DealtTo(f, includeCompanions: true));
                    // V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer ») : la part portée par le personnage
                    // lui-même est comptée à part (butin : au moins 10 % de la vie perdue ; compagnons au combat après son premier coup).
                    long own = OwnShare(f.Session.Engine.DealtLastTick, f.Id, CombatantId, mine);
                    if (own > 0) _worldBossHeroHitTick = Zone.WorldTick;
                    if (mine > 0) e.Damage(CombatantId, mine, own);
                    // V3.23.5 (relecture indépendante de la PR #377) : seuls les coups d'autres joueurs (et de leurs compagnons) blessent
                    // l'événement sans participation ; ceux d'une créature n'y comptent jamais (le moteur 0.39.0 les empêche déjà : la forme est
                    // à l'écart des bêtes).
                    long others = Math.Min(drop - mine, ByOtherPlayers(f));
                    if (others > 0 && e.IsFightable) e.Wound(others);
                }
                if (v.Health is long now) f.Health = now;
                WeakPoints(i, e, f, v, me, drop, ref notices);
                if (v.Position is GroundVector at && e.Engaged) e.Follow(at);
                if (!e.IsFightable) return;   // vaincu : la forme quitte le moteur après le pas du temps serveur
                bool far = !heroHere || !(v.Position is GroundVector p) || !Near(me.Position!.Value, p, LeashDistance(b));
                if (v.IsDead || v.HasLeft || far)
                {
                    Release(i, e, ref notices);
                    return;
                }
                if (e.Phase != f.Phase)
                {
                    // Changement de phase : la forme suivante, à la même place, avec la vie restante.
                    CombatantPlacement place = new CombatantPlacement(v.Position!.Value, v.Radius ?? b.Radius, v.Facing);
                    // Le départ prend effet en fin de tick : la forme suivante entre au pas suivant, à la place libérée.
                    f.Session.Leave(f.Id);
                    f.Swap = place;
                }
                return;
            }
            if (!e.IsFightable || e.Stage > WorldBossStage.Assault || !heroHere || Zone.IsOver) return;
            if (_host != null && _host.Map.OwnerOf(e.Position) != _zoneSector) return;   // sur l'hôte des secteurs : dans le secteur du personnage
            if (!Near(me.Position!.Value, e.Position, EngageDistance(b))) return;
            // Place libre la plus proche de la sienne (règle d'arrivée : sa marche en ligne droite peut longer un obstacle).
            if (!(SectorWorld.FreeSpotOf(Zone, e.Position, b.Radius, character: false) is GroundVector free)) return;
            var spot = new CombatantPlacement(free, b.Radius, Facing(free, me.Position!.Value));
            if (!JoinForm(i, e, spot)) return;
            e.Engage();
            e.Follow(free);
            Add(ref notices, WorldBossNoticeKind.Engaged, e);
        }

        /// <summary>Fait entrer la forme de la phase du moment, vie maximale et restante de l'événement ; faux si le moteur la refuse (rien ne change).</summary>
        private bool JoinForm(int i, WorldBossEvent e, CombatantPlacement place)
        {
            if (!ReferenceEquals(_worldBossJoinZone, Zone))
            {
                _worldBossJoinZone = Zone;
                _worldBossJoinCount = 0;
            }
            if (_worldBossJoinCount >= MaxWorldBossJoins
                || Zone.Engine.IdentitiesLeft <= checked(ReservedPlaces + ZonePopulations.QuestReserve + 1)) return false;
            AssailantSetup t = e.PhaseNow.Form!;
            // V3.23 (moteur 0.38.0) : pendant l'assaut, la forme suit sa route d'assaut (chemin, puis chaque objectif où elle prépare sa
            // charge), sans la quitter pour poursuivre ; les points hors de l'aire de la session sont coupés (elle s'arrête au dernier).
            bool assault = e.Stage == WorldBossStage.Assault;
            AssailantBehavior? behavior = t.Behavior;
            if (assault && behavior != null) behavior = behavior.WithRoute(AssaultRoute(e.AssaultAhead(), Zone.Engine.Setup.Space, e.Boss.ObjectiveMs, place.Position));
            // Revue Codex de la PR #178 : la vitesse propre de la forme (données) est gardée à chaque placement.
            place = new CombatantPlacement(place.Position, place.Radius, place.Facing, t.Placement?.Speed);
            string id = t.Id;
            for (int n = 2; Zone.Engine.CombatantIds.Contains(id); n++) id = $"{t.Id}_v{n}";
            // V3.23.5 (essai en jeu du 14 décembre 2026 : boss à 1 PV sur 2 400 sans un coup du héros ; moteur 0.39.0) : la forme est toujours
            // « à l'écart des bêtes » (aucun combat avec les créatures, quelles que soient les équipes de la session ; elle n'entraîne pas la
            // meute de son équipe) ; les compagnons ne lui font que la part des données (50 %, décision de Damien du 14 décembre 2026).
            var form = new AssailantSetup(id, t.Team, t.Armor, t.MagicResistance, null, t.FirstAttackMs, t.IntervalMs, t.Attacks, t.Initiative, t.StatusResistance,
                t.Triggers, e.MaxHealth, place, checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds), behavior,
                e.Health < e.MaxHealth ? new CarriedState(health: e.Health) : null, companionDamagePercent: t.CompanionDamagePercent, aloof: true);
            try
            {
                Zone.Engine.Join(form);
            }
            catch (Exception x) when (x is ArgumentException || x is InvalidOperationException)
            {
                return false;   // place prise, file pleine : refus atomique, nouvel essai au pas suivant
            }
            Zone.Transient(id);   // aucune clé de mort au registre : l'issue est celle de l'événement
            _worldBossFormIds.Add(id);
            _worldBossJoinCount++;
            _worldBossForms[i] = new BossFormSlot
            {
                Id = id, Session = Zone, Health = e.Health, Phase = e.Phase, Assault = assault,
            };
            return true;
        }

        /// <summary>La forme quitte le moteur (si elle y est encore) et le boss reprend sa marche.</summary>
        private void Release(int i, WorldBossEvent e, ref List<WorldBossNotice>? notices)
        {
            if (!(_worldBossForms[i] is BossFormSlot f)) return;
            _worldBossForms[i] = null;
            if (f.Swap is null && ReferenceEquals(f.Session, Zone)) Dismiss(f.Session, f.Id);
            bool was = e.Engaged;
            e.Disengage();
            if (was || e.IsFightable) Add(ref notices, WorldBossNoticeKind.Disengaged, e);
        }

        /// <summary>V3.23 : la forme entrée avant l'assaut part ; celle qui suit la route d'assaut prend sa place au pas suivant (même vie).</summary>
        private void ToAssault(int i, WorldBossEvent e, BossFormSlot f)
        {
            CombatantView v = f.Session.Engine.View(f.Id);
            if (!ReferenceEquals(f.Session, Zone) || !v.IsPresent || v.IsDead || !(v.Position is GroundVector at))
            {
                List<WorldBossNotice>? none = null;
                Release(i, e, ref none);
                return;
            }
            f.Session.Leave(f.Id);
            f.Swap = new CombatantPlacement(at, v.Radius ?? e.Boss.Radius, v.Facing);
            f.Assault = true;
        }

        /// <summary>
        /// V3.23 : route d'assaut de la forme : points qui restent (<paramref name="ahead"/>), attente de la préparation de la charge
        /// (<paramref name="objectiveMs"/>) à chaque objectif, coupée au premier point hors de l'aire <paramref name="space"/>. Revue Codex de la
        /// PR #370 : une route coupée dès son premier point (prochaine étape dans un autre secteur) n'est jamais vide (une route vide rendrait
        /// à la forme sa poursuite du personnage) : elle tient en un seul point, sa place <paramref name="stopAt"/>, où la forme reste arrêtée
        /// à la coupure, tournée vers sa cible (route finie : moteur inchangé).
        /// </summary>
        internal static IReadOnlyList<RoutePoint> AssaultRoute(IEnumerable<(GroundVector At, bool Objective)> ahead, CombatSpace? space, long objectiveMs, GroundVector stopAt)
        {
            var route = new List<RoutePoint>();
            foreach ((GroundVector at, bool objective) in ahead)
            {
                if (route.Count >= RoutePoint.MaxPoints) break;
                if (space != null && (at.X < space.Min.X || at.X > space.Max.X || at.Z < space.Min.Z || at.Z > space.Max.Z)) break;
                route.Add(new RoutePoint(at, objective ? objectiveMs : 0));
            }
            if (route.Count == 0) route.Add(new RoutePoint(stopAt, 0));
            return route;
        }

        /// <summary>
        /// Revue Codex de la PR #370 : dégâts infligés à la forme <paramref name="f"/> pendant le dernier tick de sa session par le personnage
        /// (et ses compagnons si <paramref name="includeCompanions"/>), d'après le relevé du moteur (source et cible de chaque coup).
        /// </summary>
        private long DealtTo(BossFormSlot f, bool includeCompanions)
        {
            CombatEngine engine = f.Session.Engine;
            return DealtTo(engine.DealtLastTick, f.Id, CombatantId,
                includeCompanions ? id => engine.HasCombatant(id) ? engine.View(id).CompanionOwner : null : (Func<string, string?>?)null);
        }

        /// <summary>
        /// V3.23.5 : dégâts infligés à la forme <paramref name="f"/> pendant le dernier tick par d'autres joueurs que le personnage ou par leurs
        /// compagnons (relevé du moteur) ; jamais ceux d'une créature.
        /// </summary>
        private long ByOtherPlayers(BossFormSlot f)
        {
            CombatEngine engine = f.Session.Engine;
            long total = 0;
            foreach (DealtDamage d in engine.DealtLastTick)
            {
                if (d.Target != f.Id || d.Source == CombatantId || !engine.HasCombatant(d.Source)) continue;
                CombatantView v = engine.View(d.Source);
                if ((v.Kind == CombatantKind.Character || v.CompanionOwner != null) && v.CompanionOwner != CombatantId) total = checked(total + d.Amount);
            }
            return total;
        }

        /// <summary>
        /// V3.23.12 (relecture indépendante de la PR #384) : part de <paramref name="credited"/> (vie perdue créditée au personnage) portée par
        /// <paramref name="hero"/> lui-même à la forme <paramref name="form"/> pendant le tick du relevé <paramref name="dealt"/> (jamais ses
        /// compagnons), au plus <paramref name="credited"/>. Même règle au pas normal et au départ d'une forme (changement de phase).
        /// </summary>
        internal static long OwnShare(IEnumerable<DealtDamage> dealt, string form, string hero, long credited) =>
            Math.Max(0, Math.Min(credited, DealtTo(dealt, form, hero, null)));

        /// <summary>Dégâts du relevé <paramref name="dealt"/> infligés à <paramref name="target"/> par <paramref name="hero"/> (ou par un compagnon dont <paramref name="ownerOf"/> le donne pour Éveillé).</summary>
        internal static long DealtTo(IEnumerable<DealtDamage> dealt, string target, string hero, Func<string, string?>? ownerOf)
        {
            long total = 0;
            foreach (DealtDamage d in dealt)
                if (d.Target == target && (d.Source == hero || (ownerOf != null && ownerOf(d.Source) == hero))) total = checked(total + d.Amount);
            return total;
        }

        /// <summary>
        /// V3.23 : points faibles (données du boss, schéma 3). Après l'impact de l'attaque qui le découvre (vue dans les annonces du moteur),
        /// un point faible reste ouvert <see cref="WorldBossWeakPoint.OpenMs"/> ; un coup du personnage porté de son côté (face, flanc ou dos,
        /// selon l'orientation de la forme) pendant l'ouverture inflige en plus <see cref="WorldBossWeakPoint.BonusPercent"/> % de ses dégâts
        /// à l'événement (participation comprise). Revue Codex de la PR #370 : les dégâts du coup sont ceux que le personnage lui-même a infligés
        /// à cette forme pendant le tick (<see cref="CombatEngine.DealtLastTick"/>, source et cible), bornés par ce qu'elle a perdu ; jamais
        /// déduits des compteurs globaux (un coup sur une autre créature pendant qu'un compagnon blesse la forme ne déclenche rien).
        /// </summary>
        private void WeakPoints(int i, WorldBossEvent e, BossFormSlot f, CombatantView v, CombatantView me, long drop, ref List<WorldBossNotice>? notices)
        {
            IReadOnlyList<WorldBossWeakPoint> weak = e.Boss.WeakPoints;
            long dealt = DealtTo(f, includeCompanions: false);
            if (weak.Count == 0) return;
            CombatEngine engine = f.Session.Engine;
            long tick = engine.CurrentTick;
            IReadOnlyList<AnnouncedAttack> announced = engine.Announced();
            foreach (WorldBossWeakPoint w in weak)
            {
                foreach (AnnouncedAttack a in announced)
                    if (a.Actor == f.Id && a.Attack == w.After)
                        f.WeakDue[w.Id] = f.WeakDue.TryGetValue(w.Id, out long due) ? Math.Max(due, a.LastTick) : a.LastTick;
                if (f.WeakDue.TryGetValue(w.Id, out long last) && tick > last && !announced.Any(a => a.Actor == f.Id && a.Attack == w.After))
                {
                    f.WeakDue.Remove(w.Id);
                    f.WeakUntil[w.Id] = checked(tick + w.OpenMs / engine.TickMilliseconds);
                    // V3.23.12 (essai en jeu du 15 décembre 2026 : « Point faible : la plaque de l'échine ! » redit toutes les 6 s pendant que
                    // personne ne frappait) : dit la première fois de l'occurrence, puis seulement si le personnage a frappé le boss lui-même
                    // dans les 15 dernières secondes ; la lueur dorée, elle, se montre à chaque ouverture.
                    if (_worldBossWeakSaid.Add(e.Boss.Id + "/" + e.Window + "/" + w.Id) || HeroFoughtRecently)
                        (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.WeakPointOpened, e.Boss.Id, e.Window, new[] { w.Id }));
                }
            }
            long hit = Math.Min(dealt, drop);
            if (hit <= 0 || !e.IsFightable || !(v.Position is GroundVector at) || !(me.Position is GroundVector hero)) return;
            WeakPointArc side = SideOf(at, v.Facing, hero);
            foreach (WorldBossWeakPoint w in weak)
            {
                if (!f.WeakUntil.TryGetValue(w.Id, out long until) || tick > until || w.Arc != side) continue;
                long bonus = IntMath.MulDiv(hit, w.BonusPercent, 100, RoundingMode.Floor);
                if (bonus <= 0) continue;
                f.WeakUntil.Remove(w.Id);   // un coup par ouverture
                e.Damage(CombatantId, bonus, bonus);   // V3.23.12 : le bonus vient d'un coup du personnage lui-même
                (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.WeakPointHit, e.Boss.Id, e.Window,
                    new[] { w.Id, bonus.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
                if (!e.IsFightable) return;
            }
        }

        /// <summary>
        /// V3.23 : côté d'où frappe <paramref name="hero"/> par rapport à la forme en <paramref name="at"/>, tournée vers
        /// <paramref name="facing"/> : face (à moins de 60° de son regard), dos (à moins de 60° de l'arrière), flanc sinon.
        /// </summary>
        public static WeakPointArc SideOf(GroundVector at, GroundVector? facing, GroundVector hero)
        {
            long dx = checked(hero.X.Raw - at.X.Raw), dz = checked(hero.Z.Raw - at.Z.Raw);
            if (!(facing is GroundVector look) || (dx == 0 && dz == 0)) return WeakPointArc.Front;
            long fx = look.X.Raw, fz = look.Z.Raw;
            long lf = IntMath.Sqrt(Planar.LengthSquared(fx, fz)), ld = IntMath.Sqrt(Planar.LengthSquared(dx, dz));
            if (lf == 0) return WeakPointArc.Front;
            long dot = checked(fx * dx + fz * dz), half = checked(lf * ld);
            if (checked(dot * 2) >= half) return WeakPointArc.Front;
            if (checked(dot * 2) <= -half) return WeakPointArc.Rear;
            return WeakPointArc.Flank;
        }

        /// <summary>V3.23 : points faibles ouverts de la forme du boss en ce moment (affichage : lueur du côté à frapper).</summary>
        public IReadOnlyList<WorldBossWeakPoint> WorldBossWeakOpen(string boss)
        {
            int i = WorldBossIndex(boss);
            if (!(_worldBossForms[i] is BossFormSlot f) || !(_worldBossEvents[i] is WorldBossEvent e)) return Array.Empty<WorldBossWeakPoint>();
            long tick = f.Session.Engine.CurrentTick;
            return e.Boss.WeakPoints.Where(w => f.WeakUntil.TryGetValue(w.Id, out long until) && tick <= until).ToList();
        }

        private static void Add(ref List<WorldBossNotice>? notices, WorldBossNoticeKind kind, WorldBossEvent e) =>
            (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(kind, e.Boss.Id, e.Window));

        private static bool Near(GroundVector a, GroundVector b, Fixed distance) =>
            Planar.LengthSquared(checked(a.X.Raw - b.X.Raw), checked(a.Z.Raw - b.Z.Raw)) <= checked(distance.Raw * distance.Raw);

        private static GroundVector Facing(GroundVector from, GroundVector to)
        {
            long dx = checked(to.X.Raw - from.X.Raw), dz = checked(to.Z.Raw - from.Z.Raw);
            return Planar.TryNormalize(dx, dz, out long ax, out long az) ? GroundVector.FromRaw(ax, az) : new GroundVector(Fixed.One, Fixed.Zero);
        }

        private static void Noticed(WorldBossEvent e, WorldBossStage before, int destroyed, ref List<WorldBossNotice>? notices)
        {
            string id = e.Boss.Id;
            var list = notices ??= new List<WorldBossNotice>();
            void Add(WorldBossNoticeKind k) => list.Add(new WorldBossNotice(k, id, e.Window));
            // Dans l'ordre des étapes (un seul pas peut en franchir plusieurs, par exemple après une longue absence).
            if (before < WorldBossStage.Roaming && e.Stage >= WorldBossStage.Roaming && e.Stage != WorldBossStage.Defeated) Add(WorldBossNoticeKind.Appeared);
            if (before < WorldBossStage.Announced && e.Target != null) Add(WorldBossNoticeKind.TargetAnnounced);
            if (before < WorldBossStage.Assault && e.Stage >= WorldBossStage.Assault && e.Stage != WorldBossStage.Defeated) Add(WorldBossNoticeKind.Assault);
            for (int k = destroyed; k < e.ObjectivesDestroyed; k++) Add(WorldBossNoticeKind.ObjectiveDestroyed);
            if (before != WorldBossStage.Defeated && e.Stage == WorldBossStage.Defeated) Add(WorldBossNoticeKind.Defeated);
            if (before < WorldBossStage.Victorious && (e.Stage == WorldBossStage.Victorious || e.Stage == WorldBossStage.Gone)) Add(WorldBossNoticeKind.Victorious);
            if (before != WorldBossStage.Gone && e.Stage == WorldBossStage.Gone) Add(WorldBossNoticeKind.Gone);
            if (list.Count == 0) notices = null;
        }

        /// <summary>
        /// Issue de l'occurrence réglée une seule fois : mémoire du vainqueur dans le registre ; victoire des joueurs avec le personnage parmi
        /// les participants : butin (dû si le sac est plein). Rend vrai si c'est réglé ; faux si un butin dû d'une victoire d'avant attend
        /// encore sa place (relecture indépendante de la PR #178 : il n'est jamais écrasé ; le règlement est retenté au pas suivant) ; null si
        /// le registre est plein (l'issue n'est pas gardée ; l'occurrence ne revient pas dans sa fenêtre).
        /// </summary>
        private bool? SettleWorldBoss(WorldBossDefinition b, string key, WorldBossEvent e, ref List<WorldBossNotice>? notices)
        {
            SavedEvent? entry = _character.Events.FirstOrDefault(x => x.Id == key);
            if (entry != null && entry.Owed) return false;
            if (entry is null && _character.Events.Count >= SavedEvent.MaxEntries)
            {
                _worldBossUnsaved[Array.IndexOf(_worldBossEvents, e)] = true;
                return null;
            }
            WorldBossMemory before = WorldBossMemory.FromEvent(entry);
            WorldBossMemory after = before.After(e.Window, e.Outcome);
            // V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer ») : butin (victoire, titre, haut fait, trophée,
            // objets) seulement si le personnage a ôté lui-même au moins 10 % de la vie perdue par le boss (WorldBossSpoils.Eligible). Une
            // victoire sans lui n'est pas comptée parmi ses victoires (le butin de la première victoire reste à gagner) ; l'occurrence est
            // réglée quand même (elle ne revient pas).
            bool earned = WorldBossSpoils.Eligible(e, CombatantId);
            if (e.Outcome == WorldBossOutcome.PlayersWon && !earned)
            {
                after = new WorldBossMemory(before.PlayerWins, before.BossWins, e.Window, WorldBossOutcome.PlayersWon);
                long taken = e.DamageTaken, own = e.OwnDamage(CombatantId);
                long percent = taken > 0 ? IntMath.MulDiv(own, 100, taken, RoundingMode.Floor) : 0;
                (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.NotEarned, b.Id, e.Window,
                    new[] { percent.ToString(System.Globalization.CultureInfo.InvariantCulture), WorldBossSpoils.MinOwnSharePercent.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
            }
            SavedEvent saved = after.ToEvent(key);
            if (earned) saved = new SavedEvent(key, saved.Won, saved.Lost, saved.Last, saved.Outcome, owed: true, lostDay: saved.LostDay, recovered: saved.Recovered, recoveredOnce: saved.RecoveredOnce);
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != key).Concat(new[] { saved }));
            if (earned) GiveWorldBossSpoils(b, key, saved, ref notices);
            return true;
        }

        /// <summary>
        /// Donne le butin dû de la dernière victoire (recalculé tel quel : fenêtre, personnage, victoires d'avant) ; tout ou rien : si un
        /// objet ne rentre pas, rien n'est donné et le butin reste dû.
        /// </summary>
        private void GiveWorldBossSpoils(WorldBossDefinition b, string key, SavedEvent entry, ref List<WorldBossNotice>? notices)
        {
            WorldBossAward award = WorldBossSpoils.For(b, entry.Last, CombatantId, checked(entry.Won - 1));
            var given = new List<string>();
            foreach (string item in award.Items)
            {
                if (Inventory.Add(item, 1) == InventoryRefusal.None) { given.Add(item); continue; }
                foreach (string back in given) Inventory.Remove(back, 1);
                return;
            }
            var paid = new SavedEvent(key, entry.Won, entry.Lost, entry.Last, entry.Outcome, lostDay: entry.LostDay, recovered: entry.Recovered, recoveredOnce: entry.RecoveredOnce);
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != key).Concat(new[] { paid }));
            // V3.23.27 : une victoire payée ouvre la quête de mémoire du Grand Solitaire (qui donne son apparence) ; relecture indépendante de la
            // PR #400 : aussi quand le butin de la première victoire, resté dû, est payé après une victoire suivante (Won >= 2). Une seule fois
            // (LearnWorldFact ne réapprend pas un fait connu).
            if (b.Id == GrandSolitaire && entry.Won >= 1) LearnWorldFact(StoryValidator.GrandSolitaireWonFact);
            (notices ??= new List<WorldBossNotice>()).Add(new WorldBossNotice(WorldBossNoticeKind.Rewarded, b.Id, entry.Last, given));
        }
    }
}
