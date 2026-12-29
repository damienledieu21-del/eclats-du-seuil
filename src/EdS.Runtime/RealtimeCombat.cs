using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot 9.2 : pont temps réel entre un client (Unity) et le moteur déterministe. Le client avance le temps réel écoulé
    /// (<see cref="Advance"/>) ; le pont le découpe en ticks de 50 ms, soumet avant chaque tick les intentions du joueur saisies entre-temps
    /// (garde tenue, parade, compétence) et simule le tick. L'état à afficher vient des vues du moteur (<see cref="Player"/>,
    /// <see cref="Others"/>) et les retours (dégâts, blocage, parade…) de la différence des compteurs d'un tick à l'autre
    /// (<see cref="DrainFeedback"/>). Le moteur reste seul juge : une commande refusée l'est par lui, et le combat complété des commandes
    /// soumises (<see cref="CompletedSetup"/>) se rejoue à l'identique.
    /// </summary>
    public sealed class RealtimeCombat : ICombatClient, ICompanionCommands
    {
        /// <summary>
        /// Sous-lot V1.8 : places actives de la barre (0 à 7), autant que les règles en permettent au plus
        /// (<see cref="ProgressionRules.MaxActiveSlots"/>) ; avant, quatre. Réponse de Damien du 31 octobre 2026 : la 7e et la 8e (6 et 7)
        /// sont prêtes ici sans être ouvertes par les règles 0.15.0 (six places) : elles restent vides.
        /// </summary>
        public const int MaxActiveSlots = ProgressionRules.MaxActiveSlots;

        /// <summary>Emplacement de l'ultime dans <see cref="UseSlot"/>, après les actives (0 à 7) : 8 depuis le sous-lot V1.8 (4 avant).</summary>
        public const int UltimateSlot = MaxActiveSlots;

        /// <summary>Retours conservés au plus (les plus anciens sont abandonnés si le client ne les lit pas).</summary>
        public const int MaxPendingFeedback = FeedbackTracker.MaxPending;

        // Sous-lot V2.28b (2b) : simulation, moteur et identité du joueur changent à un passage de secteur ou au renouvellement d'une
        // session (Rebind) ; le pont, lui, reste le même objet (intentions, retours non lus, temps accumulé).
        private CombatSetup _setup;
        private CombatEngine _engine;
        private readonly long _tickMs;
        private readonly FeedbackTracker _feedback;
        private double _accumulated;
        private bool _guardHeld;
        private bool _parryRequested;
        private bool _dodgeRequested;   // esquive (décision de Damien du 14/11/2026)
        private int? _slotRequested;
        private long? _mountAtTick;   // sous-lot V2.28d (2b) : tick où la mise en selle part au moteur (montée en cours), null sinon
        private bool _dismountRequested;

        /// <summary>Sous-lot F7 : le monde veut le joueur réconforté (plat de fête, hors combat) : comfort ou comfortEnd part quand le moteur diffère.</summary>
        private bool _comfortWanted;

        // Sous-lot 11.6 : combat positionné. Décor (ligne de vue de l'affichage) ; marche voulue et cible sélectionnée (sous-lot 11.7 :
        // partagées avec la salle du serveur).
        private IReadOnlyList<ConvexPolygon>? _obstacles;
        private readonly MovementIntent _movement = new MovementIntent();
        private readonly TargetKeeper _targets = new TargetKeeper();

        // Sous-lot 12.8 : moteur tenu ailleurs (session de zone du monde), avancé par ce pas ; portée de choix de la cible.
        private readonly Action? _step;
        private readonly Fixed? _targetRange;

        // Sous-lot V2.28b (2b) : où joue le personnage après chaque pas (la session de son secteur et son identité), et si une session
        // terminée est renouvelée sans coupure par qui tient le moteur.
        private readonly Func<CombatBinding>? _follow;
        private readonly Func<bool>? _renews;

        /// <summary>Ticks simulés au plus par appel à <see cref="Advance"/> : une image très lente ne fait pas rattraper des secondes d'un coup.</summary>
        public int MaxTicksPerAdvance { get; set; } = 5;

        /// <summary>
        /// Partie interactive sans journal : le journal écrit au fil de la partie aurait un en-tête sans les commandes du joueur, donc
        /// impossible à rejouer (revue Codex de la PR #13). Le journal d'une partie terminée s'obtient par <see cref="WriteLog"/>.
        /// </summary>
        public RealtimeCombat(CombatSetup setup, string playerId)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            PlayerId = playerId ?? throw new ArgumentNullException(nameof(playerId));
            _engine = new CombatEngine(setup, NullCombatLog.Instance);
            if (_engine.View(playerId).Kind != CombatantKind.Character)
                throw new ArgumentException($"« {playerId} » n'est pas un personnage.", nameof(playerId));
            _tickMs = _engine.TickMilliseconds;
            _feedback = new FeedbackTracker(_engine);
            _obstacles = CombatDisplay.SightObstacles(setup.Space);   // sous-lot 11.9 : la vue (obstacles bas exclus)
            TargetId = FirstWanted();
        }

        /// <summary>
        /// Sous-lot 12.8 : pont sur un moteur tenu ailleurs : la session d'une zone du monde, dont <paramref name="step"/> simule un tick (le
        /// moteur, les populations, l'histoire). Les intentions du joueur sont soumises avant chaque pas, comme en séance d'entraînement. La
        /// cible se choisit parmi les ennemis en vue à <paramref name="targetRange"/> au plus, du plus proche au plus loin.
        /// </summary>
        /// <param name="setup">Simulation de la zone (aire, décor, règles) ; <paramref name="engine"/> doit la jouer.</param>
        /// <exception cref="ArgumentException">Le joueur n'est pas un personnage du moteur.</exception>
        public RealtimeCombat(CombatSetup setup, CombatEngine engine, string playerId, Action step, Fixed? targetRange)
            : this(setup, engine, playerId, step, targetRange, null, null)
        {
        }

        /// <summary>
        /// Sous-lot V2.28b (2b) : pont sur un moteur tenu ailleurs, qui peut changer à chaque pas. Après chaque pas, <paramref name="follow"/>
        /// dit où joue le personnage (simulation, moteur, identité) ; s'il a changé (passage d'un secteur à l'autre, session renouvelée), le
        /// pont se rebranche (<see cref="Rebind"/>). <paramref name="renews"/> : vrai si une session terminée est renouvelée au pas suivant ;
        /// le combat ne se termine alors pas avec elle (<see cref="IsFinished"/>).
        /// </summary>
        public RealtimeCombat(CombatSetup setup, CombatEngine engine, string playerId, Action step, Fixed? targetRange, Func<CombatBinding>? follow,
            Func<bool>? renews)
        {
            _follow = follow;
            _renews = renews;
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _step = step ?? throw new ArgumentNullException(nameof(step));
            PlayerId = playerId ?? throw new ArgumentNullException(nameof(playerId));
            if (!_engine.CombatantIds.Contains(playerId) || _engine.View(playerId).Kind != CombatantKind.Character)
                throw new ArgumentException($"« {playerId} » n'est pas un personnage.", nameof(playerId));
            if (targetRange is Fixed r && r.Raw <= 0) throw new ArgumentOutOfRangeException(nameof(targetRange));
            _targetRange = targetRange;
            _tickMs = _engine.TickMilliseconds;
            _feedback = new FeedbackTracker(_engine);
            _obstacles = CombatDisplay.SightObstacles(setup.Space);
            TargetId = FirstWanted();
        }

        /// <summary>Identité du joueur dans le moteur du moment (sous-lot V2.28b (2b) : elle peut changer à un passage).</summary>
        public string PlayerId { get; private set; }

        /// <summary>
        /// Sous-lot V2.28b (2b) : rebranchements faits depuis la création du pont (un de plus à chaque passage de secteur ou session
        /// renouvelée) ; l'affichage refait ses corps quand il change (identités et créatures d'un autre moteur).
        /// </summary>
        public int Rebinds { get; private set; }

        /// <summary>
        /// Cible des compétences à cible ennemie unique : un ennemi vivant et, dans un combat positionné, en vue du joueur ; null s'il n'y en
        /// a aucun. Une cible qui passe derrière le décor est remplacée par le premier ennemi en vue (ou par aucune) ; sous-lot 11.9, après
        /// un court délai (<see cref="TargetKeeper"/>).
        /// </summary>
        public string? TargetId { get; private set; }

        /// <summary>
        /// V2.95 (essai joué du 2 décembre 2026, défaut 14) : raison probable du refus de la dernière compétence demandée (« trop loin… »),
        /// pour compléter un « Refusé » du moteur ; null si rien ne l'explique d'avance. Affichage seulement.
        /// </summary>
        public string? RefusalHint => _refusalHint != null && _engine.CurrentTick - _refusalHintTick <= RefusalHintTicks ? _refusalHint : null;

        /// <summary>
        /// Revue Codex de la PR #311 : l'indication ne vaut que pour le refus qui suit la demande de compétence (au plus
        /// <see cref="RefusalHintTicks"/> ticks après) : un refus plus tard (esquive contre un mur…) n'en hérite pas.
        /// </summary>
        public const long RefusalHintTicks = 3;

        private string? _refusalHint;
        private long _refusalHintTick;

        /// <summary>
        /// Revue Codex de la PR #311 (2e remarque) : l'indication est figée dans le refus du joueur au moment où il est collecté (à chaque
        /// tick simulé), pas relue à l'affichage : une image qui rattrape plusieurs ticks ne la perd plus.
        /// </summary>
        private string? RejectedDetail(string id) => id == PlayerId ? RefusalHint : null;

        /// <summary>
        /// Combat terminé : moteur terminé (durée atteinte ou une équipe vaincue). Sous-lot V2.28b (2b) : pas tant qu'une session terminée est
        /// renouvelée au pas suivant (le personnage y continue sans coupure).
        /// </summary>
        public bool IsFinished => _engine.IsFinished && !(_renews?.Invoke() ?? false);

        /// <summary>Résultat du combat une fois terminé (durée atteinte ou une équipe vaincue).</summary>
        public CombatResult? Result => _engine.Result;

        /// <summary>Prochain tick à simuler ; temps de combat écoulé = <c>Tick × TickSeconds</c>.</summary>
        public long Tick => _engine.CurrentTick;

        public double TickSeconds => _tickMs / 1000.0;

        public long DurationMs => _setup.DurationMs;

        /// <summary>Fraction (0 à 1) du tick en cours déjà écoulée, pour interpoler l'affichage entre deux ticks.</summary>
        public double TickProgress => Math.Min(1.0, _accumulated / TickSeconds);

        /// <summary>Commandes soumises au moteur depuis le début, dans l'ordre (le scénario de départ n'en a aucune pour le joueur).</summary>
        public IReadOnlyList<CombatCommand> SubmittedCommands => _engine.SubmittedCommands;

        /// <summary>Le combat de départ complété des commandes soumises : un scénario ordinaire, qui se rejoue à l'identique.</summary>
        public CombatSetup CompletedSetup() => _engine.CompletedSetup();   // sous-lot 11.4d : arrivées comprises

        /// <summary>
        /// Journal rejouable de la partie terminée : le combat complété (<see cref="CompletedSetup"/>) est simulé de nouveau dans
        /// <paramref name="log"/>, en-tête compris, et son résultat (identique à <see cref="Result"/>) est rendu. Refusé avant la fin : le
        /// reste du combat n'aurait pas les commandes à venir du joueur.
        /// </summary>
        public CombatResult WriteLog(ICombatLog log)
        {
            if (log is null) throw new ArgumentNullException(nameof(log));
            if (!IsFinished) throw new InvalidOperationException("Partie en cours : le journal s'écrit une fois le combat terminé.");
            return CombatEngine.Run(CompletedSetup(), log);
        }

        // --- Intentions du joueur, appliquées au prochain tick --------------------------------------------------------------

        /// <summary>Garde tenue (bouton maintenu) ou relâchée ; la garde est reprise au tick qui suit un lancer tant qu'elle est tenue.</summary>
        public void SetGuard(bool held) => _guardHeld = held;

        public bool GuardHeld => _guardHeld;

        /// <summary>Sous-lot 11.6 : aire et décor du combat ; null sans espace.</summary>
        public CombatSpace? Space => _setup.Space;

        /// <summary>
        /// Sous-lot 11.6 : direction de marche voulue (repère du sol), ramenée à un cap de <see cref="MoveInput"/> ; sous la zone morte,
        /// arrêt. Au prochain tick, le pont envoie <c>move</c> seulement si la marche du moteur n'est pas déjà ce cap, et <c>stop</c>
        /// seulement quand un cap tenu est relâché et que le personnage marche encore (revue Codex de la PR #34 : une commande du scénario
        /// qui a changé la marche est corrigée tant que le joueur tient un cap ; sans saisie, elle garde la main). Sans espace, sans effet.
        /// </summary>
        /// <remarks>Sous-lot 11.9 : <paramref name="backward"/>, à reculons (le personnage garde son orientation).</remarks>
        public void SetMove(double x, double z, bool backward = false)
        {
            int? heading = MoveInput.Heading(x, z);
            _movement.Wished = _setup.Space is null ? null : heading;
            _movement.Backward = _movement.Wished != null && backward;
        }

        /// <summary>Cap de marche voulu (null : arrêt), pour les essais et l'affichage.</summary>
        public int? WishedHeading => _movement.Wished;

        /// <summary>Sous-lot 11.6 : attaques annoncées en cours (formes au sol verrouillées, impact à venir), lecture seule.</summary>
        public IReadOnlyList<AnnouncedAttack> Announced() => _engine.Announced();

        /// <summary>Sous-lot 11.7 : joué seul, rien n'est prédit (le moteur tourne sur place).</summary>
        public (double X, double Z)? PredictedPosition() => null;

        /// <summary>Parade parfaite au prochain tick.</summary>
        public void Parry()
        {
            _parryRequested = true;
            _refusalHint = null;
        }

        /// <summary>
        /// Esquive au prochain tick (décision de Damien du 14 novembre 2026) : bond dans la direction de marche voulue (le joystick), ou vers
        /// l'arrière s'il est au repos ; la garde tenue est quittée pour bondir, puis reprise. Le moteur reste seul juge (endurance, recharge, mur).
        /// </summary>
        public void Dodge()
        {
            _dodgeRequested = true;
            _refusalHint = null;
        }

        /// <summary>Sous-lot V2.28d (2b) : durée de la montée (décision de Damien du 15 novembre 2026 : « monter prend 1 seconde »).</summary>
        public const long MountDelayMs = 1000;

        /// <summary>Sous-lot V2.28d (2b) : le personnage a une monture dans ce combat (positionné, hors des intérieurs).</summary>
        public bool HasMount => _engine.View(PlayerId).MountSpeed != null;

        /// <summary>Sous-lot V2.28d (2b) : le personnage est en selle.</summary>
        public bool Mounted => _engine.View(PlayerId).Mounted;

        /// <summary>Sous-lot F7 : le joueur est réconforté dans le moteur (marche à pied +10 %).</summary>
        public bool Comforted => _engine.View(PlayerId).Comforted;

        /// <summary>V3.16 : le joueur se repose dans le moteur (hors combat, ses PV remontent à chaque seconde pleine).</summary>
        public bool Rested => _engine.View(PlayerId).Rested;

        /// <summary>Sous-lot V2.28d (2b) : montée en cours (la seconde n'est pas écoulée).</summary>
        public bool Mounting => _mountAtTick != null;

        /// <summary>
        /// Sous-lot V2.28d (2b) : appelle la monture et monte en selle en <see cref="MountDelayMs"/> (1 s), immobile. Règle de la montée (la
        /// plus simple, choisie par Claude, décision de Damien du 15 novembre 2026) : le joueur doit être à l'arrêt ; marcher, garder, parer,
        /// esquiver ou lancer une compétence pendant la seconde l'annule. <b>Un coup reçu ne l'annule pas</b> : au bout de la seconde, la
        /// commande <c>mount</c> part au moteur, qui reste seul juge (ennemi à moins de 12 m, contrôle, mort : refus, sans mise en selle).
        /// Rend false, avec un retour <see cref="FeedbackKind.Unavailable"/>, sans monture, en selle, montée déjà en cours ou en marche.
        /// </summary>
        public bool CallMount()
        {
            CombatantView me = _engine.View(PlayerId);
            string? why = me.MountSpeed is null ? "pas de monture ici" : me.Mounted ? "déjà en selle" : _mountAtTick != null ? "montée en cours"
                : _movement.Wished != null ? "arrête-toi pour monter" : null;   // V2.99 : tutoiement, comme le reste du jeu
            if (why != null)
            {
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, why));
                return false;
            }
            _dismountRequested = false;
            _mountAtTick = checked(_engine.CurrentTick + (MountDelayMs + _tickMs - 1) / _tickMs);
            return true;
        }

        /// <summary>Sous-lot V2.28d (2b) : descend de selle et renvoie la monture au prochain tick (immédiat) ; annule une montée en cours.</summary>
        public void SendMountAway()
        {
            if (_mountAtTick != null)
            {
                _mountAtTick = null;
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, "montée annulée"));   // relecture de la PR #184
                return;
            }
            _dismountRequested = _engine.View(PlayerId).Mounted;   // relecture de la PR #184 : seulement en selle
        }

        // --- Compagnons -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Compagnons : commandes demandées pour le prochain tick (ordre et attaque à deux), dans l'ordre des demandes. Revue Codex de la PR
        /// #176 : une demande qui ne trouve pas de place au tick (plafond de commandes par acteur) attend le tick suivant, jamais perdue sans
        /// retour ; la file est bornée (<see cref="MaxCompanionRequests"/>) : au-delà, la demande est refusée tout de suite (faux).
        /// </summary>
        private readonly List<CombatCommand> _companionRequests = new List<CombatCommand>();

        /// <summary>Demandes de compagnon en attente au plus (deux compagnons, quelques ordres d'avance).</summary>
        public const int MaxCompanionRequests = 8;

        /// <summary>Demandes de compagnon en attente d'une place au tick.</summary>
        public int PendingCompanionRequests => _companionRequests.Count;

        /// <summary>Compagnons du joueur (vue au début du prochain tick), dans l'ordre des identifiants.</summary>
        /// <remarks>Revue Codex de la PR #370 : sans les compagnons partis (mercenaire renvoyé, troupe laissée dans un autre secteur) ni ceux
        /// dont l'arrivée a été refusée : ils ne reçoivent plus d'ordre, le panneau, le HUD et la sélection ne les montrent plus. Un compagnon
        /// tombé reste (« hors combat »), un compagnon attendu aussi.</remarks>
        public IReadOnlyList<CompanionState> Companions() => _engine.CombatantIds.OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => _engine.View(id))
            .Where(v => v.CompanionOwner == PlayerId && !v.HasLeft && (v.IsPresent || v.IsDead || !(v.ArrivalTick is long due) || due >= _engine.CurrentTick))
            .Select(v => new CompanionState(v)).ToArray();

        /// <summary>Ordre simple à un compagnon du joueur au prochain tick ; « cibler » vise la cible sélectionnée (faux sans elle).</summary>
        public bool Order(string companion, CompanionOrder order)
        {
            CompanionState? c = Companions().FirstOrDefault(x => x.Id == companion);
            if (c is null || c.Down) return false;
            string? target = order == CompanionOrder.Target ? TargetId : null;
            if (order == CompanionOrder.Target && target is null) return false;
            if (_companionRequests.Count >= MaxCompanionRequests) return false;
            _companionRequests.Add(CombatCommand.GiveOrder(0, PlayerId, companion, order, target));
            return true;
        }

        /// <summary>Attaque à deux au prochain tick sur la cible sélectionnée ; faux sans cible ou sans attaque à deux admissible (vue).</summary>
        public bool Duo(string companion)
        {
            CompanionState? c = Companions().FirstOrDefault(x => x.Id == companion);
            if (c is null || !c.DuoReady || TargetId is null) return false;
            if (_companionRequests.Count >= MaxCompanionRequests) return false;
            _companionRequests.Add(CombatCommand.DuoAttack(0, PlayerId, companion, TargetId));
            return true;
        }

        /// <summary>
        /// Compétence d'un emplacement du build (0 à 7 : actives, <see cref="UltimateSlot"/> : ultime) au prochain tick. Un emplacement vide
        /// ou une compétence visiblement indisponible (recharge, ressources, contrôle) donne un retour <see cref="FeedbackKind.Unavailable"/>
        /// sans commande ; le reste est soumis au moteur, qui reste seul juge (un refus donne <see cref="FeedbackKind.Rejected"/>). Seule la
        /// dernière demande d'un tick compte : une demande refusée ici annule aussi la précédente (revue Codex de la PR #13).
        /// </summary>
        public bool UseSlot(int slot)
        {
            _slotRequested = null;
            SkillSlot? info = Player().Slots.FirstOrDefault(s => s.Slot == slot);
            if (info is null)
            {
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, "emplacement vide"));
                return false;
            }
            if (info.Unavailable != null)
            {
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, $"{info.Name} : {info.Unavailable}"));
                return false;
            }
            _slotRequested = slot;
            // V2.95 (défaut 14) : raison probable d'un refus à venir (affichage seulement ; la commande part quand même).
            CombatantView me = _engine.View(PlayerId);
            _refusalHint = TargetId != null ? CombatHints.TooFar(me, _engine.View(TargetId), IntentionPlanner.SkillAt(me, slot)) : null;
            _refusalHintTick = _engine.CurrentTick;
            return true;
        }

        /// <summary>Cible suivante parmi les ennemis vivants en vue (ordre des combattants du scénario ; sous-lot 12.8 : avec une portée, du plus proche au plus loin).</summary>
        public void NextTarget()
        {
            List<OtherState> enemies = Enemies().ToList();
            if (enemies.Count == 0)
            {
                TargetId = null;
                return;
            }
            int index = enemies.FindIndex(e => e.Id == TargetId);
            TargetId = enemies[(index + 1) % enemies.Count].Id;
            _targets.Chose(TargetId);   // V3.00 : choisie par le joueur, gardée même calme et loin
        }

        public void SelectTarget(string id)
        {
            if (!Enemies().Any(e => e.Id == id)) throw new ArgumentException($"« {id} » n'est pas un ennemi vivant en vue.", nameof(id));
            TargetId = id;
            _targets.Chose(id);
        }

        /// <summary>
        /// V3.00 (défaut 21) : la première cible que le jeu choisit de lui-même : sans portée (séance, réseau), le premier ennemi en vue ; avec
        /// une portée (zone du monde), le plus proche qui est engagé ou à la portée de calme (<see cref="TargetKeeper.Wanted"/>).
        /// </summary>
        private string? FirstWanted() => _targetRange == null ? Enemies().FirstOrDefault()?.Id
            : Enemies().FirstOrDefault(e => TargetKeeper.Wanted(_engine, PlayerId, e))?.Id;

        // --- Temps --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Avance de <paramref name="seconds"/> secondes de temps réel : simule les ticks échus (au plus <see cref="MaxTicksPerAdvance"/>,
        /// le surplus est abandonné) et rend leur nombre. Un temps négatif ou non fini est refusé.
        /// </summary>
        public int Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (IsFinished) return 0;
            _accumulated += seconds;
            int steps = 0;
            while (_accumulated >= TickSeconds && !IsFinished)
            {
                if (steps >= MaxTicksPerAdvance)
                {
                    _accumulated = 0;
                    break;
                }
                StepOnce();
                _accumulated -= TickSeconds;
                steps++;
            }
            if (IsFinished) _accumulated = 0;
            return steps;
        }

        /// <summary>Simule exactement un tick, intentions comprises (tests, pas à pas).</summary>
        public void StepOnce()
        {
            if (IsFinished) return;
            // Sous-lot V2.28b (2b) : une session terminée qui va être renouvelée ne reçoit plus de commande ; les intentions restent tenues
            // (garde, marche) et partent dans la session nouvelle.
            if (!_engine.IsFinished) SubmitIntentions();
            if (_step != null) _step();   // sous-lot 12.8 : session de zone
            else _engine.Step();
            if (_follow != null)
            {
                CombatBinding now = _follow();
                if (!ReferenceEquals(now.Engine, _engine) || now.PlayerId != PlayerId) Rebind(now);
            }
            _feedback.Collect(_engine, RejectedDetail);
            TargetId = _targets.Keep(_engine, PlayerId, _obstacles, TargetId, _targetRange);   // sous-lot 11.9 : cible perdue remplacée après un court délai
        }

        /// <summary>
        /// Sous-lot V2.28b (2b) : rebranche le pont sur le moteur où joue désormais le personnage, dans l'ordre : relever, propager, remplacer.
        /// 1. Relever : les retours du dernier tick de l'ancien moteur (dégâts, blocage, parade, morts) sont collectés avant de le quitter.
        /// 2. Propager : garde tenue, marche voulue (le moteur d'arrivée a reçu la marche en cours), retours non lus et temps accumulé restent ;
        ///    la sélection de la cible ne passe pas (les identités des créatures sont celles d'un autre moteur) : la cible repart du plus
        ///    proche ennemi en vue, sans délai de cible perdue.
        /// 3. Remplacer : simulation, moteur, identité, décor de la vue, références des compteurs (rien n'est compté deux fois).
        /// </summary>
        private void Rebind(CombatBinding to)
        {
            if (to.Setup is null || to.Engine is null || to.PlayerId is null) throw new InvalidOperationException("Rebranchement incomplet.");
            if (to.Engine.TickMilliseconds != _tickMs) throw new InvalidOperationException($"Tick de {to.Engine.TickMilliseconds} ms au lieu de {_tickMs} ms.");
            _feedback.Collect(_engine, RejectedDetail);
            if (!CombatDisplay.SameSpace(to.Setup.Space, _setup.Space)) _obstacles = CombatDisplay.SightObstacles(to.Setup.Space);
            _setup = to.Setup;
            _engine = to.Engine;
            PlayerId = to.PlayerId;
            _feedback.Reset(_engine);
            // Relecture indépendante de la PR #158 : le combattant d'arrivée est toujours nouveau ; ses compteurs partent de zéro. Après un
            // renouvellement, il a déjà joué son premier tick quand le pont se rebranche : ce qu'il y a reçu ou fait est rendu.
            _feedback.Forget(PlayerId);
            _targets.Reset();
            TargetId = null;
            _mountAtTick = null;   // sous-lot V2.28d (2b) : une montée ne passe pas d'une session à l'autre (le joueur la relance)
            _dismountRequested = false;
            _restAskedTick = null;   // V3.16 (relecture indépendante de la PR #362) : un moteur nouveau, un rest de plus si le monde le veut
            _restRefusedCause = null;
            Rebinds = checked(Rebinds + 1);
        }

        private void SubmitIntentions()
        {
            CombatantView me = _engine.View(PlayerId);
            // Relecture indépendante de la PR #158 : personnage pas encore là (arrivée d'un passage au tick qui vient, attente d'une place) :
            // le moteur ne prend aucune commande de lui ; les demandes ponctuelles (compétence, parade) sont gardées pour le premier tick où il
            // est présent, au lieu d'être perdues sans retour. Une demande plus récente remplace l'ancienne, comme avant.
            if (!me.IsPresent && !me.IsDead) return;
            int used = MountIntentions(me);
            used += ComfortIntentions(me);   // sous-lot F7
            used += SnowIntentions(me);   // sous-lot V2.44.2
            used += RestIntentions(me, used);   // V3.16 : repos hors combat
            IReadOnlyList<CombatCommand[]> groups = IntentionPlanner.Plan(me, checked(_engine.CurrentTick * _tickMs), _guardHeld, _parryRequested,
                _slotRequested, TargetFor, _dodgeRequested && _setup.Space != null, _movement.Wished is int wished ? MoveInput.Direction(wished) : (GroundVector?)null);
            _slotRequested = null;
            _parryRequested = false;
            _dodgeRequested = false;
            foreach (CombatCommand[] group in groups)
                if (TrySubmit(group)) used += group.Length;
            // Compagnons : ordres et attaques à deux demandés, chacun seul (un refus n'empêche pas les autres), dans la place qui reste au tick ;
            // ceux qui n'y tiennent pas attendent le tick suivant, dans le même ordre (revue Codex de la PR #176).
            long now = checked(_engine.CurrentTick * _tickMs);
            int handled = 0;
            foreach (CombatCommand request in _companionRequests)
            {
                // Place au tick lue dans le moteur : les commandes du scénario au même tick comptent aussi.
                if (Math.Max(used, _engine.CommandsThisTick(PlayerId)) >= _setup.Combat.MaxCommandsPerActorPerTick) break;
                handled++;
                CombatCommand command = request.Action == CombatAction.Duo
                    ? CombatCommand.DuoAttack(now, request.Actor, request.Companion!, request.Target!)
                    : CombatCommand.GiveOrder(now, request.Actor, request.Companion!, request.Order!.Value, request.Target);
                try
                {
                    _engine.SubmitAll(new[] { command });
                    used++;
                }
                catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
                {
                    AddFeedback(new CombatFeedback(FeedbackKind.Rejected, PlayerId, 0, e.Message));
                }
            }
            _companionRequests.RemoveRange(0, handled);
            // Sous-lot 11.6 : marche et cible sélectionnée (le personnage en garde se tourne vers elle), seulement quand elles diffèrent de
            // celles du moteur (revue Codex de la PR #34 : une commande du scénario peut les avoir changées depuis le dernier envoi), dans la
            // place qui reste au tick (plafond de commandes par acteur) : sinon elles partent au tick suivant. Une cible perdue de vue sans
            // remplaçante est désélectionnée (sélection vide) : la garde ne se tourne pas vers un ennemi caché.
            _movement.Submit(me, _setup.Space != null, checked(_engine.CurrentTick * _tickMs), TargetId, Math.Max(0, _setup.Combat.MaxCommandsPerActorPerTick - Math.Max(used, _engine.CommandsThisTick(PlayerId))), TrySubmit);
        }

        /// <summary>
        /// Sous-lot F7 : réconfort d'un plat de fête voulu par le monde (<see cref="WorldSession.ComfortWanted"/>, hors combat, 60 minutes de
        /// jeu). Rien à faire dans un combat sans espace.
        /// </summary>
        public void SetComfort(bool wanted) => _comfortWanted = wanted && _setup.Space != null;

        /// <summary>
        /// Revue Codex de la PR #223 : la source du réconfort voulu, lue <b>avant chaque tick simulé</b> (null : la valeur posée par
        /// <see cref="SetComfort"/>). Un lot de plusieurs ticks (<see cref="Advance"/>) suit ainsi l'entrée en combat ou la fin du réconfort au
        /// tick près, de façon déterministe (le monde avance d'un tick entre deux lectures).
        /// </summary>
        public Func<bool>? ComfortSource { get; set; }

        /// <summary>
        /// Sous-lot V2.44.2 (décision de Damien du 20 novembre 2026) : la neige voulue par le monde (<c>WorldSession.SnowWanted</c> : hors
        /// combat, dans la neige, hors des chemins), lue avant chaque tick simulé ; null : jamais de neige.
        /// </summary>
        public Func<bool>? SnowSource { get; set; }

        /// <summary>Sous-lot V2.44.2 : envoie snow ou snowEnd quand le moteur diffère de ce que veut le monde. Rend le nombre de commandes soumises.</summary>
        private int SnowIntentions(CombatantView me)
        {
            bool wanted = SnowSource != null && _setup.Space != null && SnowSource();
            if (me.IsDead || me.Snowbound == wanted || _setup.Space is null) return 0;
            long atMs = checked(_engine.CurrentTick * _tickMs);
            return TrySubmit(new[] { new CombatCommand(atMs, PlayerId, wanted ? CombatAction.Snow : CombatAction.SnowEnd) }) ? 1 : 0;
        }

        /// <summary>
        /// V3.16 (décision de Damien du 11 décembre 2026) : le repos voulu par le monde (<c>WorldSession.RestWanted</c> : vivant, blessé,
        /// hors combat depuis <c>combat.rest.delayMs</c>), lu avant chaque tick simulé ; null : jamais de repos.
        /// </summary>
        public Func<bool>? RestSource { get; set; }

        // V3.16, relecture indépendante de la PR #362 : garde-fou du repos refusé. Tick où le dernier rest est parti (à confirmer au tick
        // suivant) et cause retenue d'un refus (null : rien de retenu).
        private long? _restAskedTick;
        private int? _restRefusedCause;

        /// <summary>
        /// V3.16 : envoie rest ou restEnd quand le moteur diffère de ce que veut le monde. Rend le nombre de commandes soumises.
        /// Relecture indépendante de la PR #362 : un rest refusé (par le moteur : personnage absent ou mort au moment des commandes, combat
        /// sans espace ou acteur qui n'est pas un personnage ; ou à la soumission : plafond total de commandes, file pleine) n'est pas renvoyé
        /// à chaque tick : il ne repart que quand la cause change (<see cref="RestCause"/> : présence, mort ; ou rebranchement) ou quand le monde
        /// cesse de le vouloir puis le veut de nouveau. Le plafond de commandes du tick n'est pas un refus : rest attend le tick suivant.
        /// </summary>
        private int RestIntentions(CombatantView me, int used)
        {
            bool wanted = RestSource != null && _setup.Space != null && RestSource();
            int cause = RestCause(me);
            // Le rest parti au tick précédent n'a pas pris (le moteur ne dit pas « au repos ») : refusé, sa cause est retenue. Un écart de
            // plus d'un tick (personnage absent entre deux, rebranchement) ne prouve rien : la cause a changé entre-temps.
            if (_restAskedTick is long asked)
            {
                _restAskedTick = null;
                if (!me.Rested && _engine.CurrentTick == checked(asked + 1)) _restRefusedCause = cause;
            }
            if (!wanted || _restRefusedCause != cause) _restRefusedCause = null;
            if (me.IsDead || me.Rested == wanted || _setup.Space is null) return 0;
            if (wanted && _restRefusedCause != null) return 0;
            if (Math.Max(used, _engine.CommandsThisTick(PlayerId)) >= _setup.Combat.MaxCommandsPerActorPerTick) return 0;
            long atMs = checked(_engine.CurrentTick * _tickMs);
            if (!TrySubmit(new[] { new CombatCommand(atMs, PlayerId, wanted ? CombatAction.Rest : CombatAction.RestEnd) }))
            {
                if (wanted) _restRefusedCause = cause;
                return 0;
            }
            if (wanted) _restAskedTick = _engine.CurrentTick;
            return 1;
        }

        /// <summary>
        /// Relecture indépendante de la PR #362 : ce qui fait refuser un repos tant que ça ne change pas : présence et vie (le rebranchement
        /// sur un autre moteur efface la cause retenue). Un entier : rien n'est alloué à chaque tick.
        /// </summary>
        private static int RestCause(CombatantView me) => (me.IsPresent ? 1 : 0) | (me.IsDead ? 2 : 0);

        /// <summary>Relecture indépendante de la PR #362 : un rest refusé est-il retenu (pas renvoyé tant que sa cause dure) ? Pour les tests.</summary>
        public bool RestHeld => _restRefusedCause != null;

        /// <summary>Sous-lot F7 : envoie comfort ou comfortEnd quand le moteur diffère de ce que veut le monde. Rend le nombre de commandes soumises.</summary>
        private int ComfortIntentions(CombatantView me)
        {
            if (ComfortSource != null) _comfortWanted = ComfortSource() && _setup.Space != null;
            if (me.IsDead || me.Comforted == _comfortWanted || _setup.Space is null) return 0;
            long atMs = checked(_engine.CurrentTick * _tickMs);
            return TrySubmit(new[] { new CombatCommand(atMs, PlayerId, _comfortWanted ? CombatAction.Comfort : CombatAction.ComfortEnd) }) ? 1 : 0;
        }

        /// <summary>
        /// Sous-lot V2.28d (2b) : montée et descente. Une action ou une marche demandée annule la montée (retour « montée annulée ») ; la
        /// seconde écoulée, <c>mount</c> part au moteur. Rend le nombre de commandes soumises.
        /// </summary>
        private int MountIntentions(CombatantView me)
        {
            long atMs = checked(_engine.CurrentTick * _tickMs);
            if (_dismountRequested)
            {
                _dismountRequested = false;
                if (me.Mounted && TrySubmit(new[] { new CombatCommand(atMs, PlayerId, CombatAction.Dismount) })) return 1;
                return 0;
            }
            if (!(_mountAtTick is long at)) return 0;
            if (me.IsDead || me.Mounted)
            {
                _mountAtTick = null;
                return 0;
            }
            if (_movement.Wished != null || _guardHeld || _parryRequested || _dodgeRequested || _slotRequested != null)
            {
                _mountAtTick = null;
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, "montée annulée"));
                return 0;
            }
            if (_engine.CurrentTick < at) return 0;
            _mountAtTick = null;
            // Relecture indépendante de la PR #184 : les refus les plus courants du moteur sont dits avec leur motif (le moteur reste juge).
            if (MountBlocked(me) is string why)
            {
                AddFeedback(new CombatFeedback(FeedbackKind.Unavailable, PlayerId, 0, why));
                return 0;
            }
            return TrySubmit(new[] { new CombatCommand(atMs, PlayerId, CombatAction.Mount) }) ? 1 : 0;
        }

        /// <summary>
        /// Motif lisible d'un refus de la mise en selle par le moteur (même règle : contrôle qui empêche de bouger, ennemi vivant et présent à
        /// moins de <see cref="CombatRules.MountSafeDistance"/>, écart entre les centres), ou null.
        /// </summary>
        private string? MountBlocked(CombatantView me)
        {
            if (!me.CanMove) return "impossible de monter : vous ne pouvez pas bouger";
            if (!(me.Position is GroundVector p)) return null;
            long safe = _setup.Combat.MountSafeDistance.Raw;
            foreach (string id in _engine.CombatantIds)
            {
                CombatantView other = _engine.View(id);
                if (other.Team == me.Team || other.IsDead || !other.IsPresent || !(other.Position is GroundVector q)) continue;
                long dx = checked(q.X.Raw - p.X.Raw), dz = checked(q.Z.Raw - p.Z.Raw);
                if (checked(dx * dx + dz * dz) < checked(safe * safe)) return "impossible de monter : un ennemi est trop proche";
            }
            return null;
        }

        /// <summary>Soumet un groupe tout ou rien ; plafond de commandes ou file pleine : abandonné en entier, le combat continue.</summary>
        private bool TrySubmit(CombatCommand[] group)
        {
            try
            {
                _engine.SubmitAll(group);
                return true;
            }
            catch (InvalidOperationException e)
            {
                AddFeedback(new CombatFeedback(FeedbackKind.Rejected, PlayerId, 0, e.Message));
                return false;
            }
        }

        private string? TargetFor(SkillDefinition skill)
        {
            switch (skill.Combat!.Targeting)
            {
                case SkillTargeting.Enemy:
                    return TargetId;
                case SkillTargeting.Ally:
                    return PlayerId;   // entraînement en solo : soutien sur soi
                default:
                    return null;
            }
        }

        // --- Retours ------------------------------------------------------------------------------------------------------

        private void AddFeedback(CombatFeedback feedback) => _feedback.Add(feedback);

        /// <summary>Retours apparus depuis le dernier appel, dans l'ordre ; la liste interne est vidée.</summary>
        public IReadOnlyList<CombatFeedback> DrainFeedback() => _feedback.Drain();

        /// <summary>V3.27.0 : coups portés depuis le dernier appel (affichage).</summary>
        public void DrainImpacts(List<Impact> into) => _feedback.DrainImpacts(into);

        // --- État à afficher ----------------------------------------------------------------------------------------------

        /// <summary>État du joueur au début du prochain tick.</summary>
        public PlayerState Player() => CombatDisplay.Player(_engine, _setup.Combat, PlayerId, TargetId);

        /// <summary>Les autres combattants (ennemis et alliés), dans l'ordre du scénario ; leur télégraphie s'écoule en continu dans le tick en cours (<see cref="TickProgress"/>).</summary>
        public IReadOnlyList<OtherState> Others() => CombatDisplay.Others(_engine, PlayerId, 0, TickProgress * TickSeconds, _obstacles);

        private IEnumerable<OtherState> Enemies() => CombatDisplay.NearbyEnemies(_engine, PlayerId, _obstacles, _targetRange);
    }

    /// <summary>
    /// Sous-lot V2.28b (2b) : où joue le personnage d'un pont temps réel (<see cref="RealtimeCombat"/>) : simulation de sa session, moteur
    /// qui la joue, identité qu'il y porte.
    /// </summary>
    public readonly struct CombatBinding
    {
        public CombatBinding(CombatSetup setup, CombatEngine engine, string playerId)
        {
            Setup = setup;
            Engine = engine;
            PlayerId = playerId;
        }

        public CombatSetup Setup { get; }
        public CombatEngine Engine { get; }
        public string PlayerId { get; }
    }
}
